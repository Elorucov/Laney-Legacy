using Microsoft.Graphics.Canvas;
using Microsoft.Graphics.Canvas.Effects;
using System;
using Windows.System.Power;
using Windows.UI;
using Windows.UI.Composition;
using Windows.UI.Core;
using Windows.UI.ViewManagement;
using Windows.UI.Xaml;
using Windows.UI.Xaml.Media;

namespace Elorucov.Laney.Brushes {

    /// <summary>
    /// Brush with blur without acrylic material
    /// </summary>
    public sealed class BackdropBrush : XamlCompositionBrushBase {
        private const string BlurAmountParam = "Blur.BlurAmount";
        private const string TintColorParam = "Tint.Color";

        private bool _isConnected;
        private CoreDispatcher _dispatcher;
        private UISettings _uiSettings;
        private CompositionEffectBrush _effectBrush;

        #region Dependency properties

        public static readonly DependencyProperty TintColorProperty =
            DependencyProperty.Register(
                nameof(TintColor), typeof(Color), typeof(BackdropBrush),
                new PropertyMetadata(Colors.Transparent, OnTintChanged));

        public static readonly DependencyProperty TintOpacityProperty =
            DependencyProperty.Register(
                nameof(TintOpacity), typeof(double), typeof(BackdropBrush),
                new PropertyMetadata(1.0, OnTintChanged));

        public static readonly DependencyProperty BlurAmountProperty =
            DependencyProperty.Register(
                nameof(BlurAmount), typeof(double), typeof(BackdropBrush),
                new PropertyMetadata(24.0, OnBlurAmountChanged));

        public Color TintColor {
            get => (Color)GetValue(TintColorProperty);
            set => SetValue(TintColorProperty, value);
        }

        public double TintOpacity {
            get => (double)GetValue(TintOpacityProperty);
            set => SetValue(TintOpacityProperty, value);
        }

        public double BlurAmount {
            get => (double)GetValue(BlurAmountProperty);
            set => SetValue(BlurAmountProperty, value);
        }

        private static void OnTintChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
            => ((BackdropBrush)d).UpdateTint();

        private static void OnBlurAmountChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
            => ((BackdropBrush)d).UpdateBlurAmount();

        #endregion

        #region XamlCompositionBrushBase

        protected override void OnConnected() {
            base.OnConnected();
            if (_isConnected)
                return;

            _isConnected = true;
            _dispatcher = Window.Current.Dispatcher;

            _uiSettings = new UISettings();
            _uiSettings.AdvancedEffectsEnabledChanged += OnAdvancedEffectsEnabledChanged;
            PowerManager.EnergySaverStatusChanged += OnEnergySaverStatusChanged;

            RebuildBrush();
        }

        protected override void OnDisconnected() {
            if (_isConnected) {
                _isConnected = false;

                _uiSettings.AdvancedEffectsEnabledChanged -= OnAdvancedEffectsEnabledChanged;
                PowerManager.EnergySaverStatusChanged -= OnEnergySaverStatusChanged;
                _uiSettings = null;
                _dispatcher = null;

                ReleaseBrush();
            }

            base.OnDisconnected();
        }

        #endregion

        #region System state

        private bool ShouldUseFallback =>
            _uiSettings == null
            || !_uiSettings.AdvancedEffectsEnabled
            || PowerManager.EnergySaverStatus == EnergySaverStatus.On;

        private void OnAdvancedEffectsEnabledChanged(UISettings sender, object args) => RebuildOnUIThread();

        private void OnEnergySaverStatusChanged(object sender, object args) => RebuildOnUIThread();

        private async void RebuildOnUIThread() {
            var dispatcher = _dispatcher;
            if (dispatcher == null)
                return;

            await dispatcher.RunAsync(CoreDispatcherPriority.Normal, () => {
                if (_isConnected) RebuildBrush();
            });
        }

        #endregion

        #region Brush building

        private void RebuildBrush() {
            if (!_isConnected) return;

            ReleaseBrush();

            if (ShouldUseFallback) return;

            _effectBrush = CreateEffectBrush();
            CompositionBrush = _effectBrush;
        }

        private void ReleaseBrush() {
            // "dropping" brush (for drawing fallback color), then dispose.
            var brush = CompositionBrush;
            CompositionBrush = null;
            brush?.Dispose();
            _effectBrush = null;
        }

        private CompositionEffectBrush CreateEffectBrush() {
            var compositor = Window.Current.Compositor;

            var blur = new GaussianBlurEffect {
                Name = "Blur",
                BlurAmount = (float)BlurAmount,
                BorderMode = EffectBorderMode.Hard,
                Source = new CompositionEffectSourceParameter("backdrop")
            };

            var tint = new ColorSourceEffect {
                Name = "Tint",
                Color = GetEffectiveTintColor()
            };

            var composite = new CompositeEffect {
                Mode = CanvasComposite.SourceOver,
                Sources = { blur, tint }
            };

            var factory = compositor.CreateEffectFactory(
                composite,
                new[] { BlurAmountParam, TintColorParam });

            var brush = factory.CreateBrush();
            brush.SetSourceParameter("backdrop", compositor.CreateBackdropBrush());

            return brush;
        }

        private void UpdateTint()
            => _effectBrush?.Properties.InsertColor(TintColorParam, GetEffectiveTintColor());

        private void UpdateBlurAmount()
            => _effectBrush?.Properties.InsertScalar(BlurAmountParam, (float)BlurAmount);

        private Color GetEffectiveTintColor() {
            double opacity = Math.Max(0.0, Math.Min(1.0, TintOpacity));
            var color = TintColor;
            color.A = (byte)Math.Round(color.A * opacity);
            return color;
        }

        #endregion
    }
}