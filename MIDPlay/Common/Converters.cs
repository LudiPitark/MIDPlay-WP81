using System;
using Windows.UI.Xaml;
using Windows.UI.Xaml.Data;
using Windows.UI.Xaml.Media.Imaging;

namespace MIDPlay.Common
{
    /// <summary>
    /// Translates a key in XAML: Text="{Binding Source='menu.search', Converter={StaticResource T}}".
    /// ConverterParameter=lower gives the lower-case Metro header form.
    /// </summary>
    public sealed class TranslateConverter : IValueConverter
    {
        public object Convert(object value, Type targetType, object parameter, string language)
        {
            string s = Lang.T(value as string ?? "");
            return (parameter as string) == "lower" ? Lang.Lower(s) : s;
        }

        public object ConvertBack(object value, Type targetType, object parameter, string language)
        {
            throw new NotSupportedException();
        }
    }

    /// <summary>Image URL string (or null) to an ImageSource; null leaves the placeholder visible.</summary>
    public sealed class ImageUrlConverter : IValueConverter
    {
        public object Convert(object value, Type targetType, object parameter, string language)
        {
            string url = value as string;
            if (string.IsNullOrEmpty(url)) return null;
            BitmapImage b = new BitmapImage();
            int size;
            if (int.TryParse(parameter as string, out size)) b.DecodePixelWidth = size;
            b.UriSource = new Uri(url);
            return b;
        }

        public object ConvertBack(object value, Type targetType, object parameter, string language)
        {
            throw new NotSupportedException();
        }
    }

    /// <summary>Non-empty string -> Visible.</summary>
    public sealed class VisibleIfConverter : IValueConverter
    {
        public object Convert(object value, Type targetType, object parameter, string language)
        {
            bool on = value is bool ? (bool)value : !string.IsNullOrEmpty(value as string);
            if ((parameter as string) == "not") on = !on;
            return on ? Visibility.Visible : Visibility.Collapsed;
        }

        public object ConvertBack(object value, Type targetType, object parameter, string language)
        {
            throw new NotSupportedException();
        }
    }
}
