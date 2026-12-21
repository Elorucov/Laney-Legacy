using Elorucov.Laney.Brushes;
using Elorucov.Laney.Controls;
using Elorucov.Laney.Models;
using Elorucov.Laney.Models.UI;
using Elorucov.Laney.Services.Common;
using Elorucov.Laney.Services.Logger;
using Newtonsoft.Json;
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Numerics;
using System.Threading.Tasks;
using Windows.Foundation;
using Windows.Foundation.Metadata;
using Windows.Storage;
using Windows.UI;
using Windows.UI.Composition;
using Windows.UI.Xaml;
using Windows.UI.Xaml.Controls;
using Windows.UI.Xaml.Documents;
using Windows.UI.Xaml.Hosting;
using Windows.UI.Xaml.Markup;
using Windows.UI.Xaml.Media;
using Windows.UI.Xaml.Shapes;
using Windows.Web.Http;
using Windows.Web.Http.Filters;

namespace Elorucov.Laney.Services.UI {
    public class ChatThemeService {
        private static bool IsGradientSupported {
            get {
                return ApiInformation.IsApiContractPresent("Windows.Foundation.UniversalApiContract", 5) && !AppParameters.CTEForceSolidColor;
            }
        }

        #region Storage

        public const string LegoPrebuildSimpleStyle = "lego_laney_simple";
        public const string LegoFallbackStyleForOldStyles = "lego_sky";
        public const string ChatThemesCacheFolder = "ChatThemesCache";
        private const string ChatStylesLegacyTempFileName = "chat_styles.json";
        private const string ChatStylesLegoTempFileName = "chat_styles_lego.json";
        private static ChatStylesConfig _config = null;

        private static string ChatStylesTempFileName => App.LegoStyleEnabled ? ChatStylesLegoTempFileName : ChatStylesLegacyTempFileName;

        public static List<Appearance> Appearances { get { return _config?.Appearances; } }
        public static List<Background> Backgrounds { get { return _config?.Backgrounds; } }
        public static List<ChatStyle> PrebuiltStyles { get; private set; } = new List<ChatStyle>();

        public static async Task InitThemes() {
            await Task.Factory.StartNew(async () => {
                await GetThemesFromServer();
            }).ConfigureAwait(false);
        }

        public static async Task LoadLocalThemes() {
            try {
                Stopwatch sw = Stopwatch.StartNew();
                Log.Info($"ChatThemeService.LoadLocalThemes: checking cached themes...");
                string content = await GetCachedThemes();

                if (string.IsNullOrEmpty(content)) {
                    Log.Info($"ChatThemeService.LoadLocalThemes: loading preinstalled themes");
                    string source = App.LegoStyleEnabled ? "ms-appx:///Assets/ChatBackgrounds/default_lego.json" : "ms-appx:///Assets/ChatBackgrounds/default.json";
                    StorageFile file = await StorageFile.GetFileFromApplicationUriAsync(new Uri(source));
                    content = File.ReadAllText(file.Path);
                }
                ParseThemes(content);

                sw.Stop();
                Log.Info($"ChatThemeService.LoadLocalThemes: backgrounds = {_config.Backgrounds.Count}, appearances = {_config.Appearances.Count}, styles = {_config.Styles.Count}, loaded in {sw.ElapsedMilliseconds} ms.");
            } catch (Exception ex) {
                Log.Error($"ChatThemeService.LoadLocalThemes: cannot load local themes! 0x{ex.HResult.ToString("x8")}: {ex.Message}");
            }
        }

        private static async Task GetThemesFromServer() {
            Log.Info($"ChatThemeService.GetThemesFromServer: starting...");
            Stopwatch sw = Stopwatch.StartNew();

            try {
                HttpBaseProtocolFilter filter = new HttpBaseProtocolFilter();
                filter.CacheControl.ReadBehavior = HttpCacheReadBehavior.MostRecent;
                HttpClient hc = new HttpClient(filter);
                var response = await hc.GetAsync(new Uri(AppParameters.ChatThemesListSource));
                string content = await response.Content.ReadAsStringAsync();
                ParseThemes(content);
                await SaveThemesToCache(content);
                Log.Info($"ChatThemeService.GetThemesFromServer: backgrounds = {_config.Backgrounds.Count}, appearances = {_config.Appearances.Count}, styles = {_config.Styles.Count}, loaded from {AppParameters.ChatThemesListSource} in {sw.ElapsedMilliseconds} ms.");
            } catch (Exception ex) {
                Log.Error($"ChatThemeService.GetThemesFromServer: failed to getting themes from server! 0x{ex.HResult.ToString("x8")}: {ex.Message}.");
            }
            sw.Stop();
        }

        private static void ParseThemes(string content) {
            try {
                _config = JsonConvert.DeserializeObject<ChatStylesConfig>(content);
                PrebuiltStyles.Clear();

                if (App.LegoStyleEnabled) {
                    // Add simple theme with gradient background
                    string appearanceId = _config.Styles.FirstOrDefault(a => a.Id == LegoFallbackStyleForOldStyles).AppearanceId;
                    Appearance appearance = _config.Appearances.FirstOrDefault(a => a.Id == appearanceId);
                    Background background = new Background {
                        Id = LegoPrebuildSimpleStyle,
                        Light = new BackgroundSources {
                            Type = "vector",
                            Vector = new VectorBackground {
                                Gradient = new Gradient {
                                    Colors = new List<string> { "#63739E", "#B7C7D9" },
                                    Angle = 135
                                }
                            }
                        },
                        Dark = new BackgroundSources {
                            Type = "vector",
                            Vector = new VectorBackground {
                                Gradient = new Gradient {
                                    Colors = new List<string> { "#1B2133", "#252C3A" },
                                    Angle = 135
                                }
                            }
                        }
                    };
                    Backgrounds.Insert(0, background);
                    PrebuiltStyles.Add(new ChatStyle(LegoPrebuildSimpleStyle, Locale.Get("sa_style_lego_simple"), appearance, background));
                }

                _config.Styles.Sort((o, n) => o.Sort.CompareTo(n.Sort));

                foreach (var style in _config.Styles) {
                    Appearance appearance = _config.Appearances.FirstOrDefault(a => a.Id == style.AppearanceId);
                    Background background = _config.Backgrounds.FirstOrDefault(b => b.Id == style.BackgroundId);
                    string name = _config.Names[Locale.Get("lang")].Where(l => l.Id == style.Id).Select(l => l.Value).FirstOrDefault();
                    PrebuiltStyles.Add(new ChatStyle(style.Id, string.IsNullOrEmpty(name) ? style.Id : name, appearance, background));
                }
            } catch (Exception ex) {
                Log.Error($"ChatThemeService.ParseThemes: failed to parse themes json! 0x{ex.HResult.ToString("x8")}: {ex.Message}");
            }
        }

        private static async Task<string> GetCachedThemes() {
            try {
                StorageFolder ctf = await ApplicationData.Current.LocalFolder.CreateFolderAsync(ChatThemesCacheFolder, CreationCollisionOption.OpenIfExists);
                return File.ReadAllText($"{ctf.Path}\\{ChatStylesTempFileName}");
            } catch (FileNotFoundException) {
                Log.Warn($"ChatThemeService.GetCachedThemes: cached themes file is not found.");
            } catch (Exception ex) {
                Log.Error($"ChatThemeService.GetCachedThemes: cannot open cached themes file! 0x{ex.HResult.ToString("x8")}: {ex.Message}");
            }
            return null;
        }

        private static async Task SaveThemesToCache(string content) {
            try {
                StorageFolder ctf = await ApplicationData.Current.LocalFolder.CreateFolderAsync(ChatThemesCacheFolder, CreationCollisionOption.OpenIfExists);
                File.WriteAllText($"{ctf.Path}\\{ChatStylesTempFileName}", content);
            } catch (Exception ex) {
                Log.Error($"ChatThemeService.SaveThemesToCache: cannot save cached themes file! 0x{ex.HResult.ToString("x8")}: {ex.Message}");
            }
        }

        #endregion

        public static ChatStyle GetCurrentChatTheme(ViewModel.ConversationViewModel cvm = null) {
            if (ViewManagement.GetWindowType() != WindowType.Main) return null;
            if (AppParameters.CTEIgnoreChatTheme) return GetThemeBasedFromUserSettings();

            if (cvm == null) cvm = Pages.ConversationView.Current?.ViewModel;
            string styleId = cvm?.Style;
            if (string.IsNullOrEmpty(styleId) || styleId == "settings_demo") styleId = AppParameters.CTEStyle;

            if (string.IsNullOrEmpty(styleId) || styleId == "user") {
                return GetThemeBasedFromUserSettings();
            } else {
                if (PrebuiltStyles == null) return null;
                ChatStyle theme = PrebuiltStyles.FirstOrDefault(s => s.Id == styleId);
                return theme != null ? theme : GetThemeBasedFromUserSettings();
            }
        }

        public static ChatStyle GetThemeBasedFromUserSettings() {
            if (!string.IsNullOrEmpty(AppParameters.CTEStyle)) {
                ChatStyle preinstalled = PrebuiltStyles.FirstOrDefault(t => t.Id == AppParameters.CTEStyle);
                if (preinstalled != null) return preinstalled;
            }

            Appearance appearance = null;
            Background background = null;

            if (App.LegoStyleEnabled) {
                // Нужно заюзать дефолтные фон и цвета лего
                var defaultStyle = PrebuiltStyles.FirstOrDefault(t => t.Id == LegoFallbackStyleForOldStyles);
                appearance = defaultStyle.Appearance;
                background = defaultStyle.Background;
            }

            string bkgnd = AppParameters.ChatBackground;
            if (!string.IsNullOrEmpty(bkgnd)) {
                if (bkgnd.StartsWith($"ms-appdata:///Local/{ChatThemesCacheFolder}/")) {
                    var bs = new BackgroundSources {
                        Type = "raster",
                        Raster = new BackgroundSource {
                            Url = bkgnd,
                        }
                    };

                    background = new Background {
                        Id = "user",
                        Light = bs,
                        Dark = bs
                    };
                } else {
                    background = Backgrounds?.Where(b => b?.Id == bkgnd).FirstOrDefault();
                }
            }

            string color = AppParameters.CTEAccent;
            if (!string.IsNullOrEmpty(color)) {
                appearance = Appearances?.Where(a => a?.Id == color).FirstOrDefault();
            } else if (App.LegoStyleEnabled && AppParameters.LegoOverlayColor != null) {
                Color customColor = AppParameters.LegoOverlayColor.Value;
                appearance = new Appearance {
                    Id = "user",
                    Light = new AppearanceColors {
                        AccentColor = $"#{customColor.R:X2}{customColor.G:X2}{customColor.B:X2}",
                        OverlayTint = $"#{customColor.R:X2}{customColor.G:X2}{customColor.B:X2}"
                    },
                    Dark = new AppearanceColors {
                        AccentColor = $"#{customColor.R:X2}{customColor.G:X2}{customColor.B:X2}",
                        OverlayTint = $"#{customColor.R:X2}{customColor.G:X2}{customColor.B:X2}"
                    }
                };
            }

            if (appearance != null || background != null) {
                return new ChatStyle("user", Locale.Get("custom"), appearance, background);
            }
            return null;
        }

        public static object GetLocalizedStyleName(string style) {
            string name = _config.Names[Locale.Get("lang")].Where(l => l.Id == style).Select(l => l.Value).FirstOrDefault();
            return string.IsNullOrEmpty(name) ? style : name;
        }

        #region Message ui theme & gradient

        private static Dictionary<Shape, ScrollViewer> RegisteredShapes = new Dictionary<Shape, ScrollViewer>();
        private static List<FrameworkElement> RegisteredIncomingMessageBubbles = new List<FrameworkElement>();
        private static Dictionary<FrameworkElement, FrameworkElement> RegisteredOutgoingMessageBubbles = new Dictionary<FrameworkElement, FrameworkElement>();
        private static List<ChatBackgroundControl> RegisteredBackgroundElements = new List<ChatBackgroundControl>();
        private static List<FrameworkElement> RegisteredChatRootElements = new List<FrameworkElement>();
        private static Dictionary<Hyperlink, bool> RegisteredLinks = new Dictionary<Hyperlink, bool>();
        private static Dictionary<Hyperlink, FrameworkElement> RegisteredLinksParents = new Dictionary<Hyperlink, FrameworkElement>();

        private class GradientState {
            public CompositionLinearGradientBrush Brush;
            public double Angle;
            public Vector2 Position, Size, Area;
        }

        private static Dictionary<Shape, GradientState> GradientStates = new Dictionary<Shape, GradientState>();

        private static void Track(FrameworkElement element, System.Action add, System.Action remove) {
            element.Loaded += (a, b) => add();
            element.Unloaded += (a, b) => remove();
            add();
        }

        public static void RegisterForGradientBackground(Shape shape, ScrollViewer scroll) {
            if (RegisteredShapes.ContainsKey(shape)) return;

            scroll.LayoutUpdated -= Scroll_LayoutUpdated;
            scroll.LayoutUpdated += Scroll_LayoutUpdated;
            scroll.ViewChanged -= Scroll_ViewChanged;
            scroll.ViewChanged += Scroll_ViewChanged;

            shape.SizeChanged += Shape_SizeChanged;
            Track(shape, () => {
                RegisteredShapes[shape] = scroll;
                SetupGradientBackground(shape, scroll);
            }, () => {
                RegisteredShapes.Remove(shape);
                GradientStates.Remove(shape);
            });
        }

        public static void RegisterOutgoingBubbleUI(FrameworkElement element, FrameworkElement backgroundElement = null) {
            if (RegisteredOutgoingMessageBubbles.ContainsKey(element)) return;
            Track(element, () => {
                RegisteredOutgoingMessageBubbles[element] = backgroundElement;
                SetupOutgoingBubbles(element, backgroundElement);
            }, () => RegisteredOutgoingMessageBubbles.Remove(element));
        }

        public static void RegisterBackgroundElement(ChatBackgroundControl element) {
            if (RegisteredBackgroundElements.Contains(element)) return;
            Track(element, () => {
                if (RegisteredBackgroundElements.Contains(element)) return;
                RegisteredBackgroundElements.Add(element);
                SetupBackground(element);
            }, () => RegisteredBackgroundElements.Remove(element));
        }

        public static void RegisterChatRootElement(FrameworkElement element) {
            if (RegisteredChatRootElements.Contains(element)) return;
            Track(element, () => {
                if (RegisteredChatRootElements.Contains(element)) return;
                RegisteredChatRootElements.Add(element);

                if (App.LegoStyleEnabled) {
                    SetThemeStylesLego(element);
                } else {
                    SetThemeStylesLegacy(element);
                }
            }, () => RegisteredChatRootElements.Remove(element));
        }

        public static void RegisterLink(FrameworkElement parent, Hyperlink link, bool isForOutgoing) {
            if (RegisteredLinks.ContainsKey(link)) return;
            Track(parent, () => {
                RegisteredLinks[link] = isForOutgoing;
                RegisteredLinksParents[link] = parent;
                SetupLink(link, isForOutgoing);
            }, () => {
                RegisteredLinks.Remove(link);
                RegisteredLinksParents.Remove(link);
            });
        }

        public static void UpdateTheme() {
            foreach (var oel in RegisteredOutgoingMessageBubbles) {
                SetupOutgoingBubbles(oel.Key, oel.Value);
            }

            foreach (var rs in RegisteredShapes) {
                SetupGradientBackground(rs.Key, rs.Value);
            }

            foreach (var b in RegisteredBackgroundElements) {
                SetupBackground(b);
            }

            foreach (var l in RegisteredLinks) {
                SetupLink(l.Key, l.Value);
            }

            foreach (var r in RegisteredChatRootElements) {
                if (App.LegoStyleEnabled) {
                    SetThemeStylesLego(r);
                } else {
                    SetThemeStylesLegacy(r);
                }
            }
        }


        #region Outgoing bubbles

        private class OutgoingBackground {
            public Brush Original;    // оригинальный фон из разметки
            public Brush Applied;     // фон из стилей
        }

        private static readonly System.Runtime.CompilerServices.ConditionalWeakTable<FrameworkElement, OutgoingBackground> OutgoingBackgrounds
            = new System.Runtime.CompilerServices.ConditionalWeakTable<FrameworkElement, OutgoingBackground>();

        private static void SetupOutgoingBubbles(FrameworkElement el, FrameworkElement backgroundElement) {
            try {
                bool legoEnabled = App.LegoStyleEnabled;
                bool isUserSettings = el.DataContext is LMessage msg && msg.PeerId == Int64.MaxValue;
                var theme = !isUserSettings ? GetCurrentChatTheme() : GetThemeBasedFromUserSettings();
                bool isDark = Theme.IsDarkTheme();
                var appearance = isDark ? theme?.Appearance?.Dark : theme?.Appearance?.Light;

                // Для стандартной темы в светлом режиме тёмное оформление не применяем.
                bool useCte = appearance?.BubbleGradient?.Colors?.Count > 0
                    && !(theme.Appearance.Id == "mable" && !isDark);

                SetOutgoingBubbleTheme(el, useCte, legoEnabled);
                if (legoEnabled && backgroundElement != null) {
                    SetOutgoingBubbleBackground(backgroundElement, useCte, appearance?.OverlayTint);
                }
            } catch (Exception ex) {
                Log.Error($"ChatThemeService.SetupOutgoingBubbles failed!!! 0x{ex.HResult.ToString("x8")}: {ex.Message}");
            }
        }

        // Тёмная тема внутри облачка и словарь с кистями нужны только пока применён стиль с градиентом в milkshake.
        // Содержимое словаря от настроек темы не зависит, поэтому трогаем элемент только при смене состояния:
        // повторный вызов (смена темы приложения, UpdateTheme) ничего не пересоздаёт.
        private static void SetOutgoingBubbleTheme(FrameworkElement el, bool useCte, bool legoEnabled) {
            var themes = el.Resources.ThemeDictionaries;
            bool hasDictionary = themes.ContainsKey(DarkThemeKey);

            if (useCte) {
                if (!hasDictionary) {
                    string resName = legoEnabled ? "CTEBrushesOutgoingLego" : "CTEBrushesOutgoing";
                    themes.Add(DarkThemeKey, new ResourceDictionary { Source = new Uri($"ms-appx:///Themes/CTE/{resName}.xaml") });
                }
                if (el.RequestedTheme != ElementTheme.Dark) el.RequestedTheme = ElementTheme.Dark;
            } else {
                if (hasDictionary) themes.Remove(DarkThemeKey);
                if (el.RequestedTheme != ElementTheme.Default) el.RequestedTheme = ElementTheme.Default;
            }
        }

        private static void SetOutgoingBubbleBackground(FrameworkElement target, bool useCte, string overlayTint) {
            var control = target as Control;
            var shape = target as Shape;
            if (control == null && shape == null) return;
            Brush current = control != null ? control.Background : shape.Fill;

            var state = OutgoingBackgrounds.GetOrCreateValue(target);
            if (useCte) {
                var backdrop = state.Applied as BackdropBrush;
                if (backdrop == null || current != backdrop) {
                    if (state.Applied == null) state.Original = current;
                    backdrop = new BackdropBrush();
                    state.Applied = backdrop;
                    if (control != null) control.Background = backdrop; else shape.Fill = backdrop;
                }

                string c = string.IsNullOrEmpty(overlayTint) ? "2f2f2f" : overlayTint.Substring(1); // without #.
                backdrop.BlurAmount = 12;
                backdrop.TintOpacity = 0.86;
                backdrop.TintColor = ParseHex("#" + c);
                backdrop.FallbackColor = WithAlpha(0xDB, c);
            } else if (state.Applied != null) {
                if (current == state.Applied) {
                    if (control != null) control.Background = state.Original; else shape.Fill = state.Original;
                }
                state.Applied = null;
                state.Original = null;
            }
        }

        #endregion

        private static void SetupBackground(ChatBackgroundControl element) {
            var theme = GetCurrentChatTheme(element.DataContext as ViewModel.ConversationViewModel);
            if (theme != null && theme.Background != null) {
                string old = element.ChatBackground != null ? element.ChatBackground.Id : String.Empty;
                element.ChatBackground = theme.Background;
            } else {
                element.ChatBackground = null;
            }
        }

        private static void SetupLink(Hyperlink link, bool isForOutgoing) {
            bool isDark = Theme.IsDarkTheme();

            FrameworkElement el = RegisteredLinksParents[link];
            bool isUserSettings = el.DataContext is LMessage msg && msg.PeerId == Int64.MaxValue;
            var theme = !isUserSettings ? GetCurrentChatTheme() : GetThemeBasedFromUserSettings();
            var appearance = isDark ? theme?.Appearance?.Dark : theme?.Appearance?.Light;
            if (theme?.Id != "mable" && appearance?.HeaderTint != null) {
                link.Foreground = new SolidColorBrush(isForOutgoing ? Color.FromArgb(255, 255, 255, 255) : ParseHex(appearance.AccentColor));
            } else {
                SolidColorBrush accent = (SolidColorBrush)Application.Current.Resources["AlternativeAccentBrush"];
                link.ClearValue(Hyperlink.ForegroundProperty);
            }
        }

        private static void Shape_SizeChanged(object sender, SizeChangedEventArgs e) {
            Shape shape = sender as Shape;
            if (RegisteredShapes.TryGetValue(shape, out ScrollViewer scroll)) SetupGradientBackground(shape, scroll);
        }

        // "Виртуализация" в list view двигает сообщения и без изменения высоты списка, поэтому проверяем позиции после каждого layout.
        private static void Scroll_LayoutUpdated(object sender, object e) {
            UpdateGradientPositions();
        }

        private static void Scroll_ViewChanged(object sender, ScrollViewerViewChangedEventArgs e) {
            if (!e.IsIntermediate) UpdateGradientPositions();
        }

        private static void UpdateGradientPositions() {
            foreach (var gs in GradientStates) {
                if (gs.Key.Dispatcher.HasThreadAccess && RegisteredShapes.TryGetValue(gs.Key, out ScrollViewer scroll))
                    PositionGradient(gs.Key, scroll, gs.Value);
            }
        }

        private static void SetupGradientBackground(Shape shape, ScrollViewer scroll) {
            var theme = GetCurrentChatTheme(scroll.DataContext as ViewModel.ConversationViewModel);
            bool isDark = Theme.IsDarkTheme();
            var appearance = isDark ? theme?.Appearance?.Dark : theme?.Appearance?.Light;
            var gradient = appearance?.BubbleGradient;

            if (gradient?.Colors == null || gradient.Colors.Count == 0) {
                GradientStates.Remove(shape);
                ElementCompositionPreview.SetElementChildVisual(shape, null);
                return;
            }

            if (AppParameters.CTEBubbleGradientDebug) {
                gradient.Colors = new List<string> { "#0000FF", "#FFFF00", "#0000FF", "#FFFF00", "#0000FF", "#FFFF00", "#0000FF", "#FFFF00", "#0000FF" };
            }

            float width = (float)shape.ActualWidth;
            float height = (float)shape.ActualHeight;
            if (width <= 0 || height <= 0) return; // размеры придут в SizeChanged

            Compositor compositor = Window.Current.Compositor;

            // Reuse visual and brushes
            var visual = ElementCompositionPreview.GetElementChildVisual(shape) as SpriteVisual;
            if (visual == null) {
                visual = compositor.CreateSpriteVisual();
                visual.Brush = compositor.CreateMaskBrush();
                ElementCompositionPreview.SetElementChildVisual(shape, visual);
            }
            visual.Size = new Vector2(width, height);

            var mask = (CompositionMaskBrush)visual.Brush;
            mask.Mask = shape.GetAlphaMask();

            if (!IsGradientSupported) {
                GradientStates.Remove(shape);
                mask.Source = compositor.CreateColorBrush(ParseHex(appearance.AccentColor));
                return;
            }

            var brush = mask.Source as CompositionLinearGradientBrush;
            if (brush == null) mask.Source = brush = compositor.CreateLinearGradientBrush();
            brush.ColorStops.Clear();
            ParseGradientColors(gradient, compositor, brush);

            // Новое состояние с пустой геометрией заставляет пересчитать точки.
            var state = new GradientState { Brush = brush, Angle = gradient.Angle };
            GradientStates[shape] = state;
            PositionGradient(shape, scroll, state);
        }

        private static void PositionGradient(Shape shape, ScrollViewer scroll, GradientState state) {
            var size = new Vector2((float)shape.ActualWidth, (float)shape.ActualHeight);
            var area = new Vector2((float)scroll.ActualWidth, (float)scroll.ActualHeight);
            if (size.X <= 0 || size.Y <= 0 || !(scroll.Content is UIElement content)) return;

            // Позиция внутри содержимого списка не зависит от текущего смещения скролла.
            Point inContent, origin;
            try {
                inContent = shape.TransformToVisual(content).TransformPoint(new Point(0, 0));
                origin = content.TransformToVisual(scroll).TransformPoint(new Point(0, 0));
            } catch (Exception) {
                return; // элемент уже не в дереве, а Unloaded ещё не пришёл
            }

            // Смещение самого содержимого по Y важно, только когда список короче окна и не скроллится.
            var position = new Vector2(
                (float)(inContent.X + origin.X + scroll.HorizontalOffset),
                (float)(inContent.Y + (scroll.ScrollableHeight > 0 ? 0 : origin.Y)));

            if (size == state.Size && area == state.Area && Vector2.Distance(position, state.Position) < 0.5f) return;
            state.Position = position;
            state.Size = size;
            state.Area = area;

            // Угол как в CSS linear-gradient: 0 — снизу вверх, 90 — слева направо, 135 — вправо и вниз.
            double radians = state.Angle * Math.PI / 180d;
            var direction = new Vector2((float)Math.Sin(radians), -(float)Math.Cos(radians));

            // Градиент строится по всей видимой области списка: крайние углы получают крайние цвета.
            float length = Math.Abs(area.X * direction.X) + Math.Abs(area.Y * direction.Y);
            if (length <= 0) return;
            Vector2 start = area / 2f - direction * (length / 2f);

            var brush = state.Brush;
            Vector2 unit, delta;
            if (ApiInformation.IsPropertyPresent("Windows.UI.Composition.CompositionGradientBrush", "MappingMode")) {
                // Координаты кисти в пикселях облачка.
                brush.MappingMode = CompositionMappingMode.Absolute;
                unit = Vector2.One;
                delta = direction * length;
            } else {
                // Старые системы: координаты в долях облачка. Компенсируем растяжение, чтобы угол не зависел от пропорций.
                unit = new Vector2(1f / size.X, 1f / size.Y);
                var g = new Vector2(size.X * direction.X, size.Y * direction.Y) / length;
                delta = g / g.LengthSquared();
            }

            Vector2 localStart = (start - position) * unit;
            var scrollProp = ElementCompositionPreview.GetScrollViewerManipulationPropertySet(scroll);
            AnimateGradientPoint(brush, "StartPoint", scrollProp, localStart, unit);
            AnimateGradientPoint(brush, "EndPoint", scrollProp, localStart + delta, unit);
        }

        // Держит градиент неподвижным относительно списка, пока облачко скроллится.
        private static void AnimateGradientPoint(CompositionObject brush, string property, CompositionPropertySet scrollProp, Vector2 origin, Vector2 unit) {
            var animation = brush.Compositor.CreateExpressionAnimation("origin - Vector2(scroll.Translation.X, scroll.Translation.Y) * unit");
            animation.SetReferenceParameter("scroll", scrollProp);
            animation.SetVector2Parameter("origin", origin);
            animation.SetVector2Parameter("unit", unit);
            brush.StartAnimation(property, animation);
        }

        private static void ParseGradientColors(Gradient g, Compositor compositor, CompositionLinearGradientBrush gradient) {
            float diff = g.Colors.Count > 1 ? 1f / (g.Colors.Count - 1) : 0f;
            for (int i = 0; i < g.Colors.Count; i++) {
                float stop = i * diff;
                gradient.ColorStops.Add(compositor.CreateColorGradientStop(stop, ParseHex(g.Colors[i])));
            }
        }

        #endregion

        #region Brushes of the chat root element

        // Система смены цвета прямо в ресурсах ThemeDictionaries,
        // раньше при смены стиля чата все ресурсы пересоздавались,
        // а цвета обновлялись путём переключения темы корневого элемента (свойство RequestedTheme),
        // только вот этот способ работало нестабильно.

        // Важно: Кисти нужно создать ДО того, как корень попадёт в визуальное дерево (см. RegisterChatRootElement).

        private const string DarkThemeKey = "Default";
        private const string LightThemeKey = "Light";

        // Дефолтные значния кистей из ресурсов приложения
        private static readonly System.Runtime.CompilerServices.ConditionalWeakTable<Brush, System.Action> BrushResets
            = new System.Runtime.CompilerServices.ConditionalWeakTable<Brush, System.Action>();

        private static object FindAppResource(string themeKey, string key) {
            try {
                return FindResource(Application.Current.Resources, themeKey, key);
            } catch (Exception ex) {
                Log.Error($"ChatThemeService.FindAppResource({themeKey}, {key}) failed. 0x{ex.HResult.ToString("x8")}");
                return null;
            }
        }

        private static object FindResource(ResourceDictionary dict, string themeKey, string key) {
            if (themeKey != null && dict.ThemeDictionaries.TryGetValue(themeKey, out object td) && td is ResourceDictionary trd) {
                var r = FindResource(trd, null, key);
                if (r != null) return r;
            }
            if (dict.TryGetValue(key, out object value)) return value;
            foreach (var merged in dict.MergedDictionaries) {
                var r = FindResource(merged, themeKey, key);
                if (r != null) return r;
            }
            return null;
        }

        private static Color GetAppColor(string key, Color fallback) {
            return FindAppResource(null, key) is Color c ? c : fallback;
        }

        private static T FindBrush<T>(FrameworkElement root, string themeKey, string key) where T : Brush {
            var themes = root.Resources.ThemeDictionaries;
            if (themes.TryGetValue(themeKey, out object td) && td is ResourceDictionary rd && rd.TryGetValue(key, out object b)) return b as T;
            return null;
        }

        // Возвращает кисть корня. Если её ещё нет, создаёт копию кисти из ресурсов приложения.
        private static T GetOrCreateBrush<T>(FrameworkElement root, string themeKey, string key, Func<T> createEmpty) where T : Brush {
            var existing = FindBrush<T>(root, themeKey, key);
            if (existing != null) return existing;

            var themes = root.Resources.ThemeDictionaries;
            ResourceDictionary dict;
            if (themes.TryGetValue(themeKey, out object td) && td is ResourceDictionary found) {
                dict = found;
            } else {
                dict = new ResourceDictionary();
                themes[themeKey] = dict;
            }

            T brush = null;
            System.Action reset = null;
            if (FindAppResource(themeKey, key) is T source) {
                brush = CloneBrush(source, out reset);
            }
            if (brush == null) brush = createEmpty();

            if (reset != null) BrushResets.Add(brush, reset);
            dict[key] = brush;
            return brush;
        }

        private static T CloneBrush<T>(T source, out System.Action reset) where T : Brush {
            reset = null;
            if (source is SolidColorBrush sb) {
                var copy = new SolidColorBrush(sb.Color) { Opacity = sb.Opacity };
                Color def = sb.Color;
                reset = () => copy.Color = def;
                return copy as T;
            }
            if (source is LinearGradientBrush lb) {
                var copy = new LinearGradientBrush { StartPoint = lb.StartPoint, EndPoint = lb.EndPoint, Opacity = lb.Opacity };
                var defaults = new List<Color>();
                foreach (var stop in lb.GradientStops) {
                    copy.GradientStops.Add(new GradientStop { Offset = stop.Offset, Color = stop.Color });
                    defaults.Add(stop.Color);
                }
                reset = () => {
                    for (int i = 0; i < copy.GradientStops.Count && i < defaults.Count; i++) copy.GradientStops[i].Color = defaults[i];
                };
                return copy as T;
            }
            if (source is BackdropBrush bd) {
                var copy = new BackdropBrush { BlurAmount = bd.BlurAmount, TintOpacity = bd.TintOpacity, TintColor = bd.TintColor, FallbackColor = bd.FallbackColor };
                var (blur, opacity, tint, fallback) = (bd.BlurAmount, bd.TintOpacity, bd.TintColor, bd.FallbackColor);
                reset = () => {
                    copy.BlurAmount = blur;
                    copy.TintOpacity = opacity;
                    copy.TintColor = tint;
                    copy.FallbackColor = fallback;
                };
                return copy as T;
            }
            return null;
        }

        // с помощью null возвращаем то, что в ресурсах приложения.
        private static void ApplySolid(FrameworkElement root, string themeKey, string key, Color? color) {
            if (color == null) {
                ResetBrush(root, themeKey, key);
                return;
            }
            GetOrCreateBrush(root, themeKey, key, () => new SolidColorBrush()).Color = color.Value;
        }

        private static void ApplyHeaderGradient(FrameworkElement root, string themeKey, string key, Color? overlay, byte alpha) {
            if (overlay == null) {
                ResetBrush(root, themeKey, key);
                return;
            }
            var brush = GetOrCreateBrush(root, themeKey, key, () => new LinearGradientBrush {
                StartPoint = new Point(0, 0), EndPoint = new Point(0, 1)
            });
            if (brush.GradientStops.Count != 2) {
                brush.GradientStops.Clear();
                brush.GradientStops.Add(new GradientStop { Offset = 0 });
                brush.GradientStops.Add(new GradientStop { Offset = 1 });
            }
            Color c = overlay.Value;
            brush.GradientStops[0].Color = Color.FromArgb(alpha, c.R, c.G, c.B);
            brush.GradientStops[1].Color = Color.FromArgb(0x00, c.R, c.G, c.B);
        }

        private static void ApplyBackdrop(FrameworkElement root, string themeKey, string key, Color? tint, double tintOpacity, Color fallback, double blurAmount) {
            if (tint == null) {
                ResetBrush(root, themeKey, key);
                return;
            }
            var brush = GetOrCreateBrush(root, themeKey, key, () => new BackdropBrush());
            brush.BlurAmount = blurAmount;
            brush.TintOpacity = tintOpacity;
            brush.TintColor = tint.Value;
            brush.FallbackColor = fallback;
        }

        private static void ApplySolid(FrameworkElement root, string key, Color? dark, Color? light) {
            ApplySolid(root, DarkThemeKey, key, dark);
            ApplySolid(root, LightThemeKey, key, light);
        }

        // Сброс созданных и добавленных в ресурсы вручную кистей.
        private static void ResetBrush(FrameworkElement root, string themeKey, string key) {
            var brush = FindBrush<Brush>(root, themeKey, key);
            if (brush != null && BrushResets.TryGetValue(brush, out System.Action reset)) reset();
        }

        private static Color WithAlpha(byte alpha, string hexWithoutAlpha) {
            return ParseHex("#" + alpha.ToString("X2") + hexWithoutAlpha.TrimStart('#'));
        }

        #endregion

        public static void SetThemeStylesLego(FrameworkElement root) {
            var theme = GetCurrentChatTheme(root.DataContext as ViewModel.ConversationViewModel);
            var appearance = theme?.Appearance;
            bool hasAppearance = appearance != null;
            bool backgroundOnly = !hasAppearance && theme?.Background != null;

            try {
                // Accent colors
                Color? dAccent = hasAppearance ? ParseHex(appearance.Dark.AccentColor) : (Color?)null;
                Color? lAccent = hasAppearance ? ParseHex(appearance.Light.AccentColor) : (Color?)null;
                ApplySolid(root, "AlternativeAccentBrush", hasAppearance ? Color.FromArgb(0x66, 255, 255, 255) : (Color?)null,
                    hasAppearance ? Color.FromArgb(0x4A, 0, 0, 0) : (Color?)null);
                ApplySolid(root, "AlternativeMessageControlForegroundAccentBrush", dAccent, lAccent);
                ApplySolid(root, "SystemControlBackgroundAccentBrush", dAccent, lAccent);
                ApplySolid(root, "SystemControlForegroundAccentBrush", dAccent, lAccent);

                // Overlay
                string overlayDark = !hasAppearance ? null : string.IsNullOrEmpty(appearance.Dark.OverlayTint) ? "2f2f2f" : appearance.Dark.OverlayTint.Substring(1);
                string overlayLight = !hasAppearance ? null : string.IsNullOrEmpty(appearance.Light.OverlayTint) ? "2f2f2f" : appearance.Light.OverlayTint.Substring(1);
                Color? dOverlay = hasAppearance ? ParseHex("#" + overlayDark) : (Color?)null;
                Color? lOverlay = hasAppearance ? ParseHex("#" + overlayLight) : (Color?)null;

                ApplyHeaderGradient(root, DarkThemeKey, "LegoHeaderGradientBrush", dOverlay, 0x64);
                ApplyHeaderGradient(root, LightThemeKey, "LegoHeaderGradientBrush", lOverlay, 0x64);
                ApplyHeaderGradient(root, DarkThemeKey, "LegoHeaderFallbackGradientBrush", dOverlay, 0xEF);
                ApplyHeaderGradient(root, LightThemeKey, "LegoHeaderFallbackGradientBrush", lOverlay, 0xEF);
                ApplySolid(root, "LegoOverlayBackgroundBrush",
                    hasAppearance ? WithAlpha(0xEF, overlayDark) : (Color?)null, hasAppearance ? WithAlpha(0xEF, overlayLight) : (Color?)null);
                ApplyBackdrop(root, DarkThemeKey, "LegoOverlayBlurBackgroundBrush", dOverlay, 0.937, hasAppearance ? WithAlpha(0xEF, overlayDark) : default(Color), 12);
                ApplyBackdrop(root, LightThemeKey, "LegoOverlayBlurBackgroundBrush", lOverlay, 0.937, hasAppearance ? WithAlpha(0xEF, overlayLight) : default(Color), 12);

                // Header and write bar
                Color? white = hasAppearance ? Colors.White : (Color?)null;
                ApplySolid(root, "ConvViewHeaderForegroundBrush", white, white);
                ApplySolid(root, "ConvViewHeaderTextForegroundBrush", white, white);
                ApplySolid(root, "VKTextSubheadBrush", white, hasAppearance ? Colors.Black : (Color?)null);
                ApplySolid(root, "TextFillColorTertiaryBrush", white, null);
                ApplySolid(root, "WriteBarIconBrush", (Color?)null, white);

                // Outgoing bubbles
                string bubbleDark = !hasAppearance ? null : string.IsNullOrEmpty(appearance.Dark.OverlayTint) ? "2f2f2f" : appearance.Dark.OverlayTint.Substring(1);
                ApplyBackdrop(root, DarkThemeKey, "LegoOutgoingMessageBubbleBrush", hasAppearance ? ParseHex("#" + bubbleDark) : (Color?)null,
                    0.86, hasAppearance ? WithAlpha(0xDB, bubbleDark) : default(Color), 12);
                ApplyBackdrop(root, LightThemeKey, "LegoOutgoingMessageBubbleBrush", lOverlay,
                    0.66, hasAppearance ? WithAlpha(0xA8, overlayLight) : default(Color), 12);
                ApplySolid(root, "LegoOutgoingMessageOverlayBrush",
                    hasAppearance ? WithAlpha(0xDB, overlayDark) : (Color?)null, hasAppearance ? WithAlpha(0xA8, overlayLight) : (Color?)null);

                // Incoming and transparent bubbles
                bool tinted = hasAppearance || backgroundOnly;
                ApplySolid(root, "TransparentBubbleBrush",
                    tinted ? ParseHex("#2C2D2E") : (Color?)null, tinted ? Colors.White : (Color?)null);
                ApplySolid(root, "VKImBubbleIncomingBrush",
                    backgroundOnly ? GetAppColor("VKGray800Color", ParseHex("#2C2D2E")) : (Color?)null, backgroundOnly ? Colors.White : (Color?)null);
            } catch (Exception ex) {
                Log.Error($"ChatThemeService.SetThemeStylesLego failed! 0x{ex.HResult.ToString("x8")}: {ex.Message}");
            }
        }

        public static void SetThemeStylesLegacy(FrameworkElement root) {
            var theme = GetCurrentChatTheme(root.DataContext as ViewModel.ConversationViewModel);
            var appearance = theme?.Appearance;
            bool hasAppearance = appearance != null;
            bool backgroundOnly = !hasAppearance && theme?.Background != null;
            bool hasTint = hasAppearance && appearance.Id != "mable"; // у "mable" остаются дефолтные цвета

            try {
                Color? dAccent = hasTint ? ParseHex(appearance.Dark.AccentColor) : (Color?)null;
                Color? lAccent = hasTint ? ParseHex(appearance.Light.AccentColor) : (Color?)null;
                ApplySolid(root, "AlternativeAccentBrush", dAccent, lAccent);
                ApplySolid(root, "AlternativeMessageControlForegroundAccentBrush", dAccent, lAccent);
                ApplySolid(root, "SystemControlBackgroundAccentBrush", dAccent, lAccent);
                ApplySolid(root, "SystemControlForegroundAccentBrush", dAccent, lAccent);

                Color? dHeader = hasTint ? ParseHex(appearance.Dark.HeaderTint) : (Color?)null;
                Color? lHeader = hasTint ? ParseHex(appearance.Light.HeaderTint) : (Color?)null;
                ApplySolid(root, "ConvViewHeaderForegroundBrush", dHeader, lHeader);
                ApplySolid(root, "ConvViewHeaderTextForegroundBrush", (Color?)null, lHeader);
                ApplySolid(root, "WriteBarIconBrush",
                    hasTint ? ParseHex(appearance.Dark.WriteBarTint) : (Color?)null, hasTint ? ParseHex(appearance.Light.WriteBarTint) : (Color?)null);

                ApplySolid(root, "VKTextSubheadBrush",
                    hasAppearance ? GetAppColor("VKGray400Color", Colors.Gray) : (Color?)null,
                    hasAppearance ? GetAppColor("VKSteelGray500Color", Colors.Gray) : (Color?)null);

                bool hasBackground = theme?.Background != null;
                ApplySolid(root, "TransparentBubbleBrush",
                    hasBackground ? ParseHex("#2C2D2E") : (Color?)null, hasBackground ? Colors.White : (Color?)null);
                ApplySolid(root, "VKImBubbleIncomingBrush",
                    backgroundOnly ? GetAppColor("VKGray800Color", ParseHex("#2C2D2E")) : (Color?)null,
                    hasBackground ? Colors.White : (Color?)null);
            } catch (Exception ex) {
                Log.Error($"ChatThemeService.SetThemeStylesLegacy failed! 0x{ex.HResult.ToString("x8")}: {ex.Message}");
            }
        }

        public static Color ParseHex(string hex) {
            string aa, rs, gs, bs;

            if (hex.Length == 4 || hex.Length == 5) {
                hex = "#" + String.Concat(hex.Substring(1).Select(ch => new string(ch, 2)));
            }

            if (hex.Length == 7) {
                aa = String.Empty;
                rs = hex.Substring(1, 2);
                gs = hex.Substring(3, 2);
                bs = hex.Substring(5, 2);
            } else if (hex.Length == 9) {
                aa = hex.Substring(1, 2);
                rs = hex.Substring(3, 2);
                gs = hex.Substring(5, 2);
                bs = hex.Substring(7, 2);
            } else {
                throw new ArgumentException("Hex-value is wrong!");
            }

            byte a = string.IsNullOrEmpty(aa) ? (byte)255 : Byte.Parse(aa, NumberStyles.AllowHexSpecifier);
            byte r = Byte.Parse(rs, NumberStyles.AllowHexSpecifier);
            byte g = Byte.Parse(gs, NumberStyles.AllowHexSpecifier);
            byte b = Byte.Parse(bs, NumberStyles.AllowHexSpecifier);

            return Color.FromArgb(a, r, g, b);
        }
    }
}