using System.Collections.Generic;
using Windows.UI.Core;
using Windows.UI.Xaml;
using Windows.UI.Xaml.Input;

namespace Elorucov.Laney.Services.UI {
    public static class CursorHelper {
        const string CURSOR_PROPERTY_NAME = "!!Cur";

        public static CoreCursor HandCursor { get; private set; } = new CoreCursor(CoreCursorType.Hand, 0);

        private static Dictionary<FrameworkElement, CoreCursor> _registeredElements = new Dictionary<FrameworkElement, CoreCursor>();

        public static void Register(FrameworkElement element, CoreCursor cursor) {
            if (_registeredElements.ContainsKey(element)) {
                _registeredElements[element] = cursor;
                return;
            }
            _registeredElements.Add(element, cursor);
            element.PointerEntered += Element_PointerEntered;
            element.PointerExited += Element_PointerExited;
            element.Unloaded += Element_Unloaded;
        }

        private static void Element_PointerEntered(object sender, PointerRoutedEventArgs e) {
            FrameworkElement element = sender as FrameworkElement;

            CoreCursor cursor = _registeredElements[element];
            element.Resources[CURSOR_PROPERTY_NAME] = Window.Current.CoreWindow.PointerCursor;
            Window.Current.CoreWindow.PointerCursor = cursor;
        }

        private static void Element_PointerExited(object sender, PointerRoutedEventArgs e) {
            FrameworkElement element = sender as FrameworkElement;
            Window.Current.CoreWindow.PointerCursor = (CoreCursor)element.Resources[CURSOR_PROPERTY_NAME];
        }

        private static void Element_Unloaded(object sender, RoutedEventArgs e) {
            FrameworkElement element = sender as FrameworkElement;

            element.PointerEntered -= Element_PointerEntered;
            element.PointerExited -= Element_PointerExited;
            element.Unloaded -= Element_Unloaded;

            if (_registeredElements.ContainsKey(element))
                _registeredElements.Remove(element);
        }
    }
}
