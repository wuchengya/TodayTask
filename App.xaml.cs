using System.Windows;
using TodayTasks.Services;

namespace TodayTasks;

public partial class App : System.Windows.Application
{
    private ResourceDictionary? _palette;

    internal bool IsDarkTheme { get; private set; }

    protected override void OnStartup(StartupEventArgs e)
    {
        ApplyTheme(AppSettings.UseDarkTheme);
        base.OnStartup(e);
    }

    internal void ApplyTheme(bool useDarkTheme)
    {
        var assemblyName = typeof(App).Assembly.GetName().Name;
        var themeFile = useDarkTheme ? "Dark.xaml" : "Light.xaml";
        var palette = new ResourceDictionary
        {
            Source = new Uri($"/{assemblyName};component/Themes/{themeFile}", UriKind.Relative)
        };

#pragma warning disable WPF0001 // Use WPF's native theme for system controls and window chrome.
        ThemeMode = useDarkTheme ? ThemeMode.Dark : ThemeMode.Light;
#pragma warning restore WPF0001

        var dictionaries = Resources.MergedDictionaries;
        if (_palette is not null) dictionaries.Remove(_palette);
        dictionaries.Add(palette);
        _palette = palette;
        IsDarkTheme = useDarkTheme;
    }
}
