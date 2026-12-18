using System;
using System.IO;
using InstagramRuntime.Core.Abstractions;

namespace InstagramRuntime.Android;

/// <summary>
/// Locates an existing Android SDK installation and maps sdkmanager package
/// paths to on-disk directories. Detection order: ANDROID_HOME /
/// ANDROID_SDK_ROOT environment variables, the standard Android Studio
/// location, then the application-local default.
/// </summary>
public sealed class SdkLocator
{
    private readonly IAppLogger _logger;

    public SdkLocator(IAppLogger logger)
    {
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));
    }

    /// <summary>Returns the first existing SDK root, or null when none is found.</summary>
    public string? FindExistingSdkRoot()
    {
        string[] candidates =
        {
            Environment.GetEnvironmentVariable("ANDROID_HOME") ?? string.Empty,
            Environment.GetEnvironmentVariable("ANDROID_SDK_ROOT") ?? string.Empty,
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Android", "Sdk"),
            RuntimePaths.DefaultSdkRoot
        };

        foreach (string candidate in candidates)
        {
            if (string.IsNullOrWhiteSpace(candidate))
            {
                continue;
            }

            if (LooksLikeSdkRoot(candidate))
            {
                _logger.Information(nameof(SdkLocator), $"Found existing Android SDK at '{candidate}'.");
                return candidate;
            }
        }

        _logger.Information(nameof(SdkLocator), "No existing Android SDK installation found.");
        return null;
    }

    /// <summary>Application-local SDK root used when no existing SDK is detected.</summary>
    public string GetDefaultSdkRoot() => RuntimePaths.DefaultSdkRoot;

    /// <summary>True when the directory contains recognizable SDK components.</summary>
    public static bool LooksLikeSdkRoot(string path)
    {
        if (string.IsNullOrWhiteSpace(path) || !Directory.Exists(path))
        {
            return false;
        }

        return Directory.Exists(Path.Combine(path, "platform-tools"))
            || Directory.Exists(Path.Combine(path, "cmdline-tools"))
            || Directory.Exists(Path.Combine(path, "emulator"));
    }

    /// <summary>
    /// Maps an sdkmanager package path (e.g. "system-images;android-34;google_apis_playstore;x86_64")
    /// to the directory it occupies inside the SDK root.
    /// </summary>
    public static string PackageToDirectory(string sdkRoot, string packagePath)
    {
        if (string.IsNullOrWhiteSpace(sdkRoot)) throw new ArgumentException("SDK root is required.", nameof(sdkRoot));
        if (string.IsNullOrWhiteSpace(packagePath)) throw new ArgumentException("Package path is required.", nameof(packagePath));

        string[] segments = packagePath.Split(';');
        string path = sdkRoot;
        foreach (string segment in segments)
        {
            path = Path.Combine(path, segment.Trim());
        }

        return path;
    }

    public static string GetAdbPath(string sdkRoot) => Path.Combine(sdkRoot, "platform-tools", "adb.exe");

    public static string GetEmulatorPath(string sdkRoot) => Path.Combine(sdkRoot, "emulator", "emulator.exe");

    public static string GetSdkManagerPath(string sdkRoot) => Path.Combine(sdkRoot, "cmdline-tools", "latest", "bin", "sdkmanager.bat");

    public static string GetAvdManagerPath(string sdkRoot) => Path.Combine(sdkRoot, "cmdline-tools", "latest", "bin", "avdmanager.bat");
}
