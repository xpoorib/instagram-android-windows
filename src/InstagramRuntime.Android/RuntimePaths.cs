using System;
using System.IO;

namespace InstagramRuntime.Android;

/// <summary>
/// Well-known filesystem locations for the runtime. All data lives under the
/// user's local application data folder so the application can be installed
/// and removed cleanly without touching system locations.
/// </summary>
public static class RuntimePaths
{
    /// <summary>%LOCALAPPDATA%\InstagramRuntime</summary>
    public static string AppDataDirectory =>
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "InstagramRuntime");

    /// <summary>%LOCALAPPDATA%\InstagramRuntime\sdk</summary>
    public static string DefaultSdkRoot => Path.Combine(AppDataDirectory, "sdk");

    /// <summary>%LOCALAPPDATA%\InstagramRuntime\avd (ANDROID_AVD_HOME)</summary>
    public static string AvdHome => Path.Combine(AppDataDirectory, "avd");

    /// <summary>%LOCALAPPDATA%\InstagramRuntime\logs</summary>
    public static string LogsDirectory => Path.Combine(AppDataDirectory, "logs");

    /// <summary>%LOCALAPPDATA%\InstagramRuntime\settings.json</summary>
    public static string SettingsPath => Path.Combine(AppDataDirectory, "settings.json");

    /// <summary>%USERPROFILE%\Pictures\InstagramRuntime (default shared folder)</summary>
    public static string DefaultSharedFolder =>
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyPictures), "InstagramRuntime");
}
