using System;
using System.Diagnostics;
using Microsoft.Win32;

namespace LimitTesting;

static class Settings
{
    private const string RenewalDayValue = "RenewalDay";
    private const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";
    private const string PersonalizeKey = @"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize";
    private const string DwmKey = @"Software\Microsoft\Windows\DWM";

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

    public static (byte R, byte G, byte B)? AccentColor
    {
        get
        {
            using var key = Registry.CurrentUser.OpenSubKey(DwmKey);
            if (key?.GetValue("AccentColor") is not int value) return null;
            var abgr = unchecked((uint)value);
            return ((byte)(abgr & 0xFF), (byte)((abgr >> 8) & 0xFF), (byte)((abgr >> 16) & 0xFF));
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
