using System.IO;
using Microsoft.Win32;

namespace TodayTasks.Services;

internal static class AppSettings
{
    private const string SettingsKeyPath = @"Software\TodayTasks";
    private const string DarkThemeValue = "DarkTheme";
    private const string WallpaperDirectoryValue = "WallpaperDirectory";
    private const string ReminderIntervalValue = "ReminderIntervalMinutes";
    private const string AutoStartEnabledValue = "AutoStartEnabled";
    private const string RunKeyPath = @"Software\Microsoft\Windows\CurrentVersion\Run";
    private const string RunValueName = "TodayTasks";

    private const int DefaultReminderMinutes = 30;
    public const int MinReminderMinutes = 1;
    public const int MaxReminderMinutes = 1440;

    public static string DataDirectory { get; } = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "TodayTasks");

    public static int ReminderIntervalMinutes
    {
        get
        {
            using var key = Registry.CurrentUser.OpenSubKey(SettingsKeyPath);
            return key?.GetValue(ReminderIntervalValue) is int minutes and >= MinReminderMinutes and <= MaxReminderMinutes
                ? minutes
                : DefaultReminderMinutes;
        }
        set
        {
            ArgumentOutOfRangeException.ThrowIfLessThan(value, MinReminderMinutes);
            ArgumentOutOfRangeException.ThrowIfGreaterThan(value, MaxReminderMinutes);
            using var key = Registry.CurrentUser.CreateSubKey(SettingsKeyPath);
            key.SetValue(ReminderIntervalValue, value, RegistryValueKind.DWord);
        }
    }

    public static bool AutoStartEnabled
    {
        get
        {
            using var key = Registry.CurrentUser.OpenSubKey(SettingsKeyPath);
            var value = key?.GetValue(AutoStartEnabledValue);
            return value is null or not 0;
        }
    }

    public static void SetAutoStart(bool enabled)
    {
        using var key = Registry.CurrentUser.CreateSubKey(SettingsKeyPath);
        var previousValue = key.GetValue(AutoStartEnabledValue);
        key.SetValue(AutoStartEnabledValue, enabled ? 1 : 0, RegistryValueKind.DWord);
        try
        {
            SyncAutoStart(enabled, replaceExistingTarget: true);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or System.Security.SecurityException)
        {
            if (previousValue is int previousEnabled)
                key.SetValue(AutoStartEnabledValue, previousEnabled, RegistryValueKind.DWord);
            else
                key.DeleteValue(AutoStartEnabledValue, throwOnMissingValue: false);
            throw;
        }
    }

    public static void SyncAutoStart(bool enabled, bool replaceExistingTarget = false)
    {
        if (!enabled)
        {
            using var runKey = Registry.CurrentUser.OpenSubKey(RunKeyPath, writable: true);
            runKey?.DeleteValue(RunValueName, throwOnMissingValue: false);
            return;
        }

        using var existingKey = Registry.CurrentUser.OpenSubKey(RunKeyPath);
        var existingCommand = existingKey?.GetValue(RunValueName) as string;
        if (!replaceExistingTarget && existingCommand is not null && HasLiveStartupTarget(existingCommand)) return;

        var executable = Environment.ProcessPath;
        if (string.IsNullOrEmpty(executable) || string.Equals(Path.GetFileName(executable), "dotnet.exe", StringComparison.OrdinalIgnoreCase))
            throw new IOException("请直接运行今日任务的 EXE 文件后再启用开机启动。");

        var command = $"\"{executable}\"";
        if (string.Equals(existingCommand, command, StringComparison.OrdinalIgnoreCase)) return;

        using var writableKey = Registry.CurrentUser.CreateSubKey(RunKeyPath);
        writableKey.SetValue(RunValueName, command, RegistryValueKind.String);
    }

    private static bool HasLiveStartupTarget(string command)
    {
        command = command.Trim();
        string executable;
        if (command.StartsWith('"'))
        {
            var closingQuote = command.IndexOf('"', 1);
            if (closingQuote < 0 || (closingQuote + 1 < command.Length && !char.IsWhiteSpace(command[closingQuote + 1])))
                return false;
            executable = command[1..closingQuote];
        }
        else
        {
            if (command.Any(char.IsWhiteSpace)) return false;
            executable = command;
        }

        return Path.IsPathFullyQualified(executable) &&
               executable.EndsWith(".exe", StringComparison.OrdinalIgnoreCase) &&
               File.Exists(executable);
    }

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
