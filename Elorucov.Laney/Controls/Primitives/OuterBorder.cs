using System;
using Windows.UI.Xaml;
using Windows.UI.Xaml.Controls;
using Windows.UI.Xaml.Shapes;

// The Templated Control item template is documented at https://go.microsoft.com/fwlink/?LinkId=234235

namespace Elorucov.Laney.Controls.Primitives {

    // Этот контрол необходим для отрисовки фона с рамкой _поверх_ фона для win 10 старее 17763.

    public sealed class OuterBorder : Control {

        long _rid, _bid = 0;

        #region Properties

#pragma warning disable CS0108 // Member hides inherited member; missing new keyword

        public static readonly DependencyProperty ShapeRadiusProperty =
            DependencyProperty.Register(nameof(ShapeRadius), typeof(double), typeof(OuterBorder), new PropertyMetadata(0.0));

        public double ShapeRadius {
            get { return (double)GetValue(ShapeRadiusProperty); }
            set { SetValue(ShapeRadiusProperty, value); }
        }

#pragma warning restore CS0108 // Member hides inherited member; missing new keyword

        #endregion

        public OuterBorder() {
            DefaultStyleKey = typeof(OuterBorder);
            _rid = RegisterPropertyChangedCallback(ShapeRadiusProperty, (o, p) => UpdateCornerRadius((double)o.GetValue(p)));
            _bid = RegisterPropertyChangedCallback(BorderThicknessProperty, (o, p) => UpdateBorderThickness((Thickness)o.GetValue(p)));

            Unloaded += OuterBorder_Unloaded;
        }

        private void OuterBorder_Unloaded(object sender, RoutedEventArgs e) {
            Unloaded -= OuterBorder_Unloaded;
            UnregisterPropertyChangedCallback(ShapeRadiusProperty, _rid);
            UnregisterPropertyChangedCallback(BorderThicknessProperty, _bid);
        }

        #region Template elements

        bool _loaded = false;
        Rectangle MainRectangle;
        Rectangle StrokeRectangle;

        protected override void OnApplyTemplate() {
            base.OnApplyTemplate();

            MainRectangle = (Rectangle)GetTemplateChild(nameof(MainRectangle));
            StrokeRectangle = (Rectangle)GetTemplateChild(nameof(StrokeRectangle));

            _loaded = true;

            UpdateCornerRadius(ShapeRadius);
            UpdateBorderThickness(BorderThickness);
        }

        #endregion

        private void UpdateCornerRadius(double r) {
            if (!_loaded) return;

            MainRectangle.RadiusX = r;
            MainRectangle.RadiusY = r;
            StrokeRectangle.RadiusX = r;
            StrokeRectangle.RadiusY = r;
        }

        private void UpdateBorderThickness(Thickness t) {
            if (!_loaded) return;

            double max = Math.Max(t.Left, t.Top);
            max = Math.Max(max, t.Right);
            max = Math.Max(max, t.Bottom);

            StrokeRectangle.StrokeThickness = max;
        }
    }
}
