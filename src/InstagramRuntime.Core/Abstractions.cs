using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using InstagramRuntime.Core.Enums;
using InstagramRuntime.Core.Models;

namespace InstagramRuntime.Core.Abstractions;

/// <summary>Structured application logger. Implementations must never log credentials.</summary>
public interface IAppLogger
{
    void Log(LogLevel level, string category, string message, IReadOnlyDictionary<string, object?>? properties = null);
    void Trace(string category, string message);
    void Debug(string category, string message);
    void Information(string category, string message);
    void Warning(string category, string message, Exception? exception = null);
    void Error(string category, string message, Exception? exception = null);
}

/// <summary>Loads and saves <see cref="AppSettings"/> as JSON.</summary>
public interface IConfigStore
{
    string SettingsPath { get; }
    AppSettings Load();
    void Save(AppSettings settings);
}

/// <summary>Abstraction over host system information (implemented per-OS).</summary>
public interface ISystemInfoProvider
{
    SystemInfo GetSystemInfo();
}

/// <summary>Detects host hardware and virtualization capabilities.</summary>
public interface IEnvironmentDetector
{
    SystemInfo Detect();
}

/// <summary>Safe execution of short-lived external processes with timeouts.</summary>
public interface IProcessRunner
{
    Task<ProcessResult> RunAsync(
        string fileName,
        IReadOnlyList<string> arguments,
        ProcessRunOptions? options = null,
        CancellationToken cancellationToken = default);

    /// <summary>Runs a process and streams each output line to <paramref name="onLine"/>.</summary>
    Task<ProcessResult> RunStreamingAsync(
        string fileName,
        IReadOnlyList<string> arguments,
        Action<string> onLine,
        ProcessRunOptions? options = null,
        CancellationToken cancellationToken = default);
}

/// <summary>Verified file downloads from official sources.</summary>
public interface IDownloader
{
    Task DownloadAsync(
        Uri url,
        string destinationPath,
        string? expectedSha256Hex = null,
        string? expectedSha1Hex = null,
        IProgress<double>? progress = null,
        CancellationToken cancellationToken = default);
}

/// <summary>Manages the Android SDK installation.</summary>
public interface ISdkManager
{
    /// <summary>True when cmdline-tools (sdkmanager) are present.</summary>
    bool HasCommandLineTools { get; }

    /// <summary>True when platform-tools (adb) are present.</summary>
    bool HasPlatformTools { get; }

    /// <summary>True when the emulator binary is present.</summary>
    bool HasEmulator { get; }

    /// <summary>True when the given sdkmanager package path is installed.</summary>
    bool IsInstalled(string packagePath);

    /// <summary>Downloads and extracts the official Android command-line tools.</summary>
    Task InstallCommandLineToolsAsync(IProgress<string>? progress = null, CancellationToken cancellationToken = default);

    /// <summary>Installs one or more sdkmanager packages (platform-tools, emulator, system images).</summary>
    Task InstallPackagesAsync(IEnumerable<string> packagePaths, IProgress<string>? progress = null, CancellationToken cancellationToken = default);

    /// <summary>Accepts all pending Android SDK licenses non-interactively.</summary>
    Task AcceptLicensesAsync(CancellationToken cancellationToken = default);

    /// <summary>Lists packages reported by <c>sdkmanager --list_installed</c>.</summary>
    Task<IReadOnlyList<string>> GetInstalledPackagesAsync(CancellationToken cancellationToken = default);
}

/// <summary>Creates and manages Android Virtual Devices.</summary>
public interface IAvdManager
{
    string AvdHome { get; }

    Task CreateAsync(string name, string systemImage, string deviceProfile, AvdHardwareProfile hardware, IProgress<string>? progress = null, CancellationToken cancellationToken = default);

    IReadOnlyList<AvdInfo> List();

    AvdInfo? Get(string name);

    /// <summary>Applies a hardware profile to an existing AVD's config.ini.</summary>
    void ApplyHardwareProfile(string name, AvdHardwareProfile hardware);

    /// <summary>Deletes an AVD. Callers must obtain explicit user confirmation first.</summary>
    void Delete(string name);
}

/// <summary>Controls the emulator process lifecycle.</summary>
public interface IEmulatorController
{
    EmulatorState State { get; }
    int? ProcessId { get; }
    event EventHandler<EmulatorState>? StateChanged;

    Task StartAsync(IProgress<string>? progress = null, CancellationToken cancellationToken = default);
    Task StopAsync(CancellationToken cancellationToken = default);
    Task RestartAsync(IProgress<string>? progress = null, CancellationToken cancellationToken = default);
}

/// <summary>Communication with the Android device via adb.</summary>
public interface IAdbClient
{
    Task<IReadOnlyList<AdbDevice>> GetDevicesAsync(CancellationToken cancellationToken = default);

    /// <summary>Runs <c>adb shell &lt;arguments...&gt;</c> and returns stdout.</summary>
    Task<string> ShellAsync(CancellationToken cancellationToken = default, params string[] arguments);

    /// <summary>Waits until the device reports sys.boot_completed=1.</summary>
    Task WaitForBootAsync(TimeSpan timeout, CancellationToken cancellationToken = default);

    Task<bool> IsPackageInstalledAsync(string packageName, CancellationToken cancellationToken = default);

    Task InstallApkAsync(string apkPath, CancellationToken cancellationToken = default);

    Task PushAsync(string localPath, string remotePath, CancellationToken cancellationToken = default);

    Task PullAsync(string remotePath, string localPath, CancellationToken cancellationToken = default);

    /// <summary>Captures a screenshot and returns the PNG bytes.</summary>
    Task<byte[]> ScreenshotAsync(CancellationToken cancellationToken = default);

    /// <summary>Launches the launcher activity of an installed package.</summary>
    Task LaunchAppAsync(string packageName, CancellationToken cancellationToken = default);

    /// <summary>Starts an activity by intent action and data URI.</summary>
    Task StartActivityAsync(string action, string dataUri, CancellationToken cancellationToken = default);
}

/// <summary>Instagram-specific operations on the Android device.</summary>
public interface IInstagramService
{
    string PackageName { get; }

    Task<InstagramInstallStatus> GetInstallStatusAsync(CancellationToken cancellationToken = default);

    /// <summary>Opens the Instagram listing in Google Play on the device.</summary>
    Task OpenPlayStoreListingAsync(CancellationToken cancellationToken = default);

    /// <summary>Installs Instagram from a user-provided APK file (never bundled or downloaded by us).</summary>
    Task InstallFromApkAsync(string apkPath, CancellationToken cancellationToken = default);

    /// <summary>Launches the Instagram app.</summary>
    Task LaunchInstagramAsync(CancellationToken cancellationToken = default);
}

/// <summary>Windows clipboard access. Implementations require an STA thread.</summary>
public interface IClipboardService
{
    string GetText();
    void SetText(string text);
}

/// <summary>Real-time CPU/RAM telemetry for the dashboard.</summary>
public interface IPerformanceMonitor
{
    PerformanceSnapshot GetSnapshot();
}

/// <summary>Synchronizes a Windows shared folder with the Android device.</summary>
public interface ISharedFolderService
{
    string SharedFolderPath { get; }
    void EnsureSharedFolderExists();
    IReadOnlyList<string> ListSharedFiles();
    Task SyncToDeviceAsync(IProgress<string>? progress = null, CancellationToken cancellationToken = default);
    Task SyncFromDeviceAsync(string remoteDirectory, IProgress<string>? progress = null, CancellationToken cancellationToken = default);
}

/// <summary>Runs health checks and produces diagnostic bundles.</summary>
public interface IDiagnosticsService
{
    Task<IReadOnlyList<HealthCheckResult>> RunHealthChecksAsync(CancellationToken cancellationToken = default);

    /// <summary>Creates a zip bundle with logs, environment report and configuration. Returns the bundle path.</summary>
    Task<string> CreateBundleAsync(string destinationPath, CancellationToken cancellationToken = default);
}
