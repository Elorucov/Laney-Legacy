using Elorucov.Laney.Services.Common;
using Microsoft.Graphics.Canvas.Effects;
using System;
using System.Collections.Generic;
using System.Numerics;
using Windows.Foundation.Metadata;
using Windows.UI;
using Windows.UI.Composition;
using Windows.UI.Xaml;
using Windows.UI.Xaml.Hosting;

namespace Elorucov.Laney.Services.UI {
    public enum BlurEdge { Top, Bottom }

    public sealed class ProgressiveBlur : IDisposable {
        private readonly FrameworkElement _host;
        private readonly ContainerVisual _root;

        private ProgressiveBlur(FrameworkElement host, BlurEdge edge, int layers, float maxBlur) {
            _host = host;
            var compositor = ElementCompositionPreview.GetElementVisual(host).Compositor;

            _root = compositor.CreateContainerVisual();
            _root.Clip = compositor.CreateInsetClip();

            for (int i = 0; i < layers; i++) {
                float radius = maxBlur * (i + 1) / layers;
                _root.Children.InsertAtTop(CreateLayer(compositor, edge, i, layers, radius));
            }

            ElementCompositionPreview.SetElementChildVisual(host, _root);

            host.SizeChanged += OnSizeChanged;
            UpdateSize();
        }

        public static ProgressiveBlur Attach(FrameworkElement host, BlurEdge edge,
                                             int layers = 5, float maxBlur = 24f)
            => new ProgressiveBlur(host, edge, layers, maxBlur);

        private static SpriteVisual CreateLayer(Compositor c, BlurEdge edge,
                                                int index, int count, float radius) {
            // Backdrop + Gaussian blur
            var blur = new GaussianBlurEffect {
                Name = "Blur",
                BlurAmount = radius,
                BorderMode = EffectBorderMode.Hard,
                Optimization = EffectOptimization.Speed,
                Source = new CompositionEffectSourceParameter("backdrop")
            };

            var blurBrush = c.CreateEffectFactory(blur).CreateBrush();
            blurBrush.SetSourceParameter("backdrop", c.CreateBackdropBrush());

            // Gradient mask
            var gradient = c.CreateLinearGradientBrush();
            gradient.StartPoint = new Vector2(0, 0);
            gradient.EndPoint = new Vector2(0, 1);

            // d = distance from the outer edge (0 — edge of the screen, 1 — boundary with the content).
            // Layer i is fully visible up to d1 and fades out gradually toward d0 (transition width = 1/count).
            float d1 = 1f - (index + 1f) / count;
            float d0 = 1f - (float)index / count;

            var stops = new List<(float d, byte a)>
            {
                (0f, 255), (d1, 255), (d0, 0), (1f, 0)
            };

            if (edge == BlurEdge.Bottom) {
                stops.Reverse();
                for (int k = 0; k < stops.Count; k++)
                    stops[k] = (1f - stops[k].d, stops[k].a);
            }

            float last = -1f;
            foreach (var (d, a) in stops) {
                if (d <= last + 1e-4f) continue;   // skip duplicate offsets
                gradient.ColorStops.Add(c.CreateColorGradientStop(d, Color.FromArgb(a, 0, 0, 0)));
                last = d;
            }

            // Mask, the blur is visible only where the gradient's alpha > 0
            var mask = c.CreateMaskBrush();
            mask.Source = blurBrush;
            mask.Mask = gradient;

            var sprite = c.CreateSpriteVisual();
            sprite.Brush = mask;
            sprite.RelativeSizeAdjustment = Vector2.One;   // entire container
            return sprite;
        }

        private void OnSizeChanged(object sender, SizeChangedEventArgs e) => UpdateSize();

        private void UpdateSize() {
            _root.Size = new Vector2((float)_host.ActualWidth, (float)_host.ActualHeight);
        }

        public void Dispose() {
            _host.SizeChanged -= OnSizeChanged;
            ElementCompositionPreview.SetElementChildVisual(_host, null);
            _root.Dispose();
        }

        public static bool IsSupported => ApiInformation.IsApiContractPresent("Windows.Foundation.UniversalApiContract", 5);
    }
}
