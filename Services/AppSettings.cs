using System.IO;
using Microsoft.Win32;

namespace TodayTasks.Services;

internal static class AppSettings
{
    private const string SettingsKeyPath = @"Software\TodayTasks";
    private const string DarkThemeValue = "DarkTheme";
    private const string WallpaperDirectoryValue = "WallpaperDirectory";

    public static string DataDirectory { get; } = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "TodayTasks");

    public static bool UseDarkTheme
    {
        get
        {
            using var key = Registry.CurrentUser.OpenSubKey(SettingsKeyPath);
            return key?.GetValue(DarkThemeValue) is 1;
        }
        set
        {
            using var key = Registry.CurrentUser.CreateSubKey(SettingsKeyPath);
            key.SetValue(DarkThemeValue, value ? 1 : 0, RegistryValueKind.DWord);
        }
    }

    public static string WallpaperDirectory
    {
        get
        {
            using var key = Registry.CurrentUser.OpenSubKey(SettingsKeyPath);
            return key?.GetValue(WallpaperDirectoryValue) is string path && Path.IsPathFullyQualified(path)
                ? path
                : DataDirectory;
        }
    }

    public static void SetWallpaperDirectory(string? path)
    {
        using var key = Registry.CurrentUser.CreateSubKey(SettingsKeyPath);
        if (path is null)
        {
            key.DeleteValue(WallpaperDirectoryValue, throwOnMissingValue: false);
            return;
        }

        key.SetValue(WallpaperDirectoryValue, Path.TrimEndingDirectorySeparator(Path.GetFullPath(path)), RegistryValueKind.String);
    }
}
