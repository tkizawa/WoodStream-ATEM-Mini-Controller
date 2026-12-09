using System.Globalization;
using System.Windows;
using Microsoft.Win32;

namespace ATEMController;

/// <summary>
/// Interaction logic for App.xaml
/// </summary>
public partial class App : Application
{
    private ResourceDictionary? _theme;

    protected override void OnStartup(StartupEventArgs e)
    {
        var language = CultureInfo.CurrentUICulture.TwoLetterISOLanguageName == "ja" ? "ja" : "en";
        Resources.MergedDictionaries.Add(new ResourceDictionary
        {
            Source = new Uri($"Resources/Strings.{language}.xaml", UriKind.Relative)
        });
        UpdateTheme();
        SystemEvents.UserPreferenceChanged += SystemEvents_UserPreferenceChanged;
        base.OnStartup(e);
    }

    protected override void OnExit(ExitEventArgs e)
    {
        SystemEvents.UserPreferenceChanged -= SystemEvents_UserPreferenceChanged;
        base.OnExit(e);
    }

    private void SystemEvents_UserPreferenceChanged(object sender, UserPreferenceChangedEventArgs e)
    {
        Dispatcher.BeginInvoke(UpdateTheme);
    }

    private void UpdateTheme()
    {
        using var key = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize");
        var isDark = key?.GetValue("AppsUseLightTheme") is int value && value == 0;
        var theme = new ResourceDictionary
        {
            Source = new Uri($"Resources/Theme.{(isDark ? "Dark" : "Light")}.xaml", UriKind.Relative)
        };
        if (_theme is not null)
        {
            Resources.MergedDictionaries.Remove(_theme);
        }
        Resources.MergedDictionaries.Add(theme);
        _theme = theme;
    }
}

