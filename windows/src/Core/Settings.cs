using System;
using System.Diagnostics;
using Microsoft.Win32;

namespace LimitTesting;

static class Settings
{
    private const string SelectedValue = "SelectedProvider";
    private const string RenewalDayValue = "RenewalDay";
    private const string ThemeValue = "Theme";
    private const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";
    private const string PersonalizeKey = @"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize";

    public static string? SelectedProvider
    {
        get
        {
            using var key = Registry.CurrentUser.OpenSubKey(AppInfo.RegistryKey);
            return key?.GetValue(SelectedValue) as string;
        }
        set
        {
            using var key = Registry.CurrentUser.CreateSubKey(AppInfo.RegistryKey);
            if (value is null) key.DeleteValue(SelectedValue, false);
            else key.SetValue(SelectedValue, value);
        }
    }

    public static int? RenewalDay
    {
        get
        {
            using var key = Registry.CurrentUser.OpenSubKey(AppInfo.RegistryKey);
            return key?.GetValue(RenewalDayValue) is int day && day is >= 1 and <= 31 ? day : null;
        }
    }

    public static bool StartsWithWindows
    {
        get
        {
            using var key = Registry.CurrentUser.OpenSubKey(RunKey);
            return key?.GetValue(AppInfo.RunValueName) is string;
        }
        set
        {
            using var key = Registry.CurrentUser.CreateSubKey(RunKey);
            if (value)
            {
                var path = Environment.ProcessPath ?? Process.GetCurrentProcess().MainModule?.FileName;
                if (path is not null) key.SetValue(AppInfo.RunValueName, $"\"{path}\"");
            }
            else
            {
                key.DeleteValue(AppInfo.RunValueName, false);
            }
        }
    }

    public static ThemeChoice SelectedTheme
    {
        get
        {
            using var key = Registry.CurrentUser.OpenSubKey(AppInfo.RegistryKey);
            return Enum.TryParse<ThemeChoice>(key?.GetValue(ThemeValue) as string, true, out var choice) ? choice : ThemeChoice.Auto;
        }
        set
        {
            using var key = Registry.CurrentUser.CreateSubKey(AppInfo.RegistryKey);
            key.SetValue(ThemeValue, value.ToString());
        }
    }

    public static bool AppsUseLightTheme
    {
        get
        {
            using var key = Registry.CurrentUser.OpenSubKey(PersonalizeKey);
            return key?.GetValue("AppsUseLightTheme") is not int value || value == 1;
        }
    }

    public static bool TaskbarUsesLightTheme
    {
        get
        {
            using var key = Registry.CurrentUser.OpenSubKey(PersonalizeKey);
            return key?.GetValue("SystemUsesLightTheme") is int value && value == 1;
        }
    }
}
