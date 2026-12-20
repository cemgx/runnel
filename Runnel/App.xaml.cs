using System.Windows;

namespace Runnel;

public partial class App : Application
{
    public static void ApplyTheme(bool isDark)
    {
        var dictionaries = Current.Resources.MergedDictionaries;
        var themeUri = new Uri(
            isDark
                ? "pack://application:,,,/Runnel;component/Themes/DarkTheme.xaml"
                : "pack://application:,,,/Runnel;component/Themes/LightTheme.xaml",
            UriKind.Absolute);

        if (dictionaries.Count > 0)
        {
            dictionaries[0] = new ResourceDictionary { Source = themeUri };
        }
        else
        {
            dictionaries.Add(new ResourceDictionary { Source = themeUri });
        }
    }
}
