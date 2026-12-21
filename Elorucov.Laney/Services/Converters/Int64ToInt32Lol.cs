using System;
using Windows.UI.Xaml.Data;

namespace Elorucov.Laney.Services.Converters {
    internal class Int64ToInt32 : IValueConverter {
        public object Convert(object value, Type targetType, object parameter, string language) {
            if (value != null && value is long l) return System.Convert.ToInt32(l);
            return 0;
        }

        public object ConvertBack(object value, Type targetType, object parameter, string language) {
            return Windows.UI.Xaml.DependencyProperty.UnsetValue;
        }
    }
}