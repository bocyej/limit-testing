using System;
using System.Reflection;

namespace LimitTesting;

static class AppInfo
{
    public const string Name = "Limit Testing";
    public const string RegistryKey = @"Software\LimitTesting";
    public const string RunValueName = "LimitTesting";

    public static readonly string Version = ReadVersion();
    public static readonly string UserAgent = $"LimitTesting/{Version}";
    public static readonly string Home = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
    public static readonly string RoamingAppData = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);
    public static readonly string LocalAppData = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);

    private static string ReadVersion()
    {
        var version = Assembly.GetEntryAssembly()?.GetName().Version;
        return version is null ? "dev" : $"{version.Major}.{version.Minor}.{Math.Max(version.Build, 0)}";
    }
}
