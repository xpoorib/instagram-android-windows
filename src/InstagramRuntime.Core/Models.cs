using System;
using System.Collections.Generic;
using InstagramRuntime.Core.Enums;

namespace InstagramRuntime.Core.Models;

/// <summary>
/// Persistent application settings. Stored as JSON under the user's local
/// application data folder. This object intentionally contains no credentials:
/// Instagram login happens inside the Android device and is never visible to
/// the desktop application.
/// </summary>
public sealed class AppSettings
{
    /// <summary>Root folder of the Android SDK (cmdline-tools, platform-tools, emulator).</summary>
    public string SdkRoot { get; set; } = string.Empty;

    /// <summary>Name of the Android Virtual Device used for Instagram.</summary>
    public string AvdName { get; set; } = "InstagramRuntime-Pixel";

    /// <summary>sdkmanager package path of the Android system image.</summary>
    public string SystemImage { get; set; } = "system-images;android-34;google_apis_playstore;x86_64";

    /// <summary>avdmanager device profile identifier (e.g. pixel_6).</summary>
    public string DeviceProfile { get; set; } = "pixel_6";

    /// <summary>Android API level of the system image.</summary>
    public int ApiLevel { get; set; } = 34;

    /// <summary>RAM allocated to the emulator, in megabytes.</summary>
    public int EmulatorRamMb { get; set; } = 3072;

    /// <summary>CPU cores allocated to the emulator.</summary>
    public int EmulatorCpuCores { get; set; } = 4;

    /// <summary>Emulator screen width in pixels.</summary>
    public int ScreenWidth { get; set; } = 1080;

    /// <summary>Emulator screen height in pixels.</summary>
    public int ScreenHeight { get; set; } = 2400;

    /// <summary>Emulator screen density in DPI.</summary>
    public int ScreenDpi { get; set; } = 420;

    /// <summary>GPU mode passed to the emulator (auto, host, guest, angle_indirect).</summary>
    public string GpuMode { get; set; } = "angle_indirect";

    /// <summary>Selected performance profile.</summary>
    public PerformanceProfile PerformanceProfile { get; set; } = PerformanceProfile.Balanced;

    /// <summary>Windows folder shared with the Android device for file transfer.</summary>
    public string SharedFolderPath { get; set; } = string.Empty;

    /// <summary>When true, the emulator wipes device data on the next start.</summary>
    public bool WipeDataOnNextStart { get; set; }

    /// <summary>When true, the emulator cold-boots instead of loading a snapshot.</summary>
    public bool ColdBoot { get; set; }

    /// <summary>True once the first-run setup wizard completed successfully.</summary>
    public bool FirstRunCompleted { get; set; }

    /// <summary>True once the user accepted the Android SDK licenses.</summary>
    public bool LicensesAccepted { get; set; }

    /// <summary>Last known emulator state, used for diagnostics only.</summary>
    public string? LastKnownEmulatorState { get; set; }
}

/// <summary>Snapshot of the host machine's hardware and virtualization capabilities.</summary>
public sealed class SystemInfo
{
    public string OsName { get; set; } = string.Empty;
    public string OsVersion { get; set; } = string.Empty;
    public int OsBuildNumber { get; set; }
    public string Architecture { get; set; } = string.Empty;
    public int ProcessorCount { get; set; }
    public string ProcessorName { get; set; } = string.Empty;
    public long TotalRamBytes { get; set; }
    public long AvailableRamBytes { get; set; }
    public string GpuName { get; set; } = string.Empty;
    public long FreeDiskBytes { get; set; }
    public string DiskName { get; set; } = string.Empty;

    /// <summary>True when the CPU exposes hardware virtualization.</summary>
    public bool VirtualizationSupported { get; set; }

    /// <summary>True when the Windows Hypervisor Platform (WHPX) is available.</summary>
    public bool WhpxAvailable { get; set; }

    /// <summary>True when the Hyper-V host compute service is registered.</summary>
    public bool HyperVAvailable { get; set; }

    /// <summary>Human-readable warnings collected during detection.</summary>
    public IReadOnlyList<string> Warnings { get; set; } = Array.Empty<string>();

    /// <summary>Minimum RAM (8 GB) required for a usable emulator experience.</summary>
    public const long MinimumRamBytes = 8L * 1024 * 1024 * 1024;

    /// <summary>Minimum free disk space (10 GB) required for SDK + system image + data.</summary>
    public const long MinimumFreeDiskBytes = 10L * 1024 * 1024 * 1024;

    /// <summary>Minimum Windows build (1803) that ships the Windows Hypervisor Platform.</summary>
    public const int MinimumOsBuildNumber = 17134;

    /// <summary>
    /// True when every hard requirement for running the Android emulator is met.
    /// </summary>
    public bool IsReadyForEmulator =>
        VirtualizationSupported && WhpxAvailable && TotalRamBytes >= MinimumRamBytes && FreeDiskBytes >= MinimumFreeDiskBytes;
}

/// <summary>An installable Android SDK component described by Google's repository feed.</summary>
public sealed class SdkComponent
{
    /// <summary>sdkmanager package path, e.g. "platform-tools" or "system-images;android-34;google_apis_playstore;x86_64".</summary>
    public required string Path { get; set; }

    /// <summary>Human-readable version string, if the feed provides one.</summary>
    public string Version { get; set; } = string.Empty;

    /// <summary>Human-readable description from the feed.</summary>
    public string Description { get; set; } = string.Empty;

    /// <summary>Download size in bytes, if known.</summary>
    public long SizeBytes { get; set; }

    /// <summary>SHA-1 checksum published by Google for the archive, if available.</summary>
    public string? ChecksumSha1 { get; set; }

    /// <summary>Absolute URL of the archive (for direct downloads such as cmdline-tools).</summary>
    public string? ArchiveUrl { get; set; }

    /// <summary>Host OS the archive targets (windows, linux, macosx).</summary>
    public string? HostOs { get; set; }

    /// <summary>Host architecture the archive targets (x86_64, aarch64).</summary>
    public string? HostArch { get; set; }

    /// <summary>True when the component is already present in the local SDK.</summary>
    public bool IsInstalled { get; set; }
}

/// <summary>Information about an Android Virtual Device.</summary>
public sealed class AvdInfo
{
    public required string Name { get; set; }

    /// <summary>Full path of the .avd directory.</summary>
    public required string Path { get; set; }

    /// <summary>Full path of config.ini inside the .avd directory.</summary>
    public required string ConfigPath { get; set; }

    /// <summary>System image package path used by this AVD, if resolvable.</summary>
    public string? SystemImage { get; set; }

    /// <summary>Android API level, if resolvable.</summary>
    public int ApiLevel { get; set; }

    /// <summary>Device profile identifier (e.g. pixel_6), if resolvable.</summary>
    public string? TargetDevice { get; set; }

    /// <summary>True when the AVD directory, config and system image are all present.</summary>
    public bool IsValid { get; set; }

    /// <summary>Human-readable validation problem, when <see cref="IsValid"/> is false.</summary>
    public string? ValidationProblem { get; set; }
}

/// <summary>Hardware profile applied to an AVD's config.ini.</summary>
public sealed class AvdHardwareProfile
{
    public int RamMb { get; set; } = 3072;
    public int CpuCores { get; set; } = 4;
    public int ScreenWidth { get; set; } = 1080;
    public int ScreenHeight { get; set; } = 2400;
    public int ScreenDpi { get; set; } = 420;
    public string GpuMode { get; set; } = "angle_indirect";
    public bool FrontCamera { get; set; } = true;
    public bool BackCamera { get; set; } = true;
    public long DataPartitionBytes { get; set; } = 6L * 1024 * 1024 * 1024;
}

/// <summary>A device reported by <c>adb devices</c>.</summary>
public sealed class AdbDevice
{
    public required string Serial { get; set; }

    /// <summary>adb state string: device, offline, unauthorized, ...</summary>
    public required string State { get; set; }

    public bool IsOnline => string.Equals(State, "device", StringComparison.OrdinalIgnoreCase);
}

/// <summary>Result of a single diagnostics health check.</summary>
public sealed class HealthCheckResult
{
    public required string Name { get; set; }
    public HealthStatus Status { get; set; }
    public required string Details { get; set; }
    public string? Remediation { get; set; }
}

/// <summary>Point-in-time performance snapshot for the dashboard.</summary>
public sealed class PerformanceSnapshot
{
    /// <summary>System-wide CPU utilization, 0-100.</summary>
    public double SystemCpuPercent { get; set; }

    /// <summary>Emulator process CPU utilization, 0-100 (may exceed 100 on multi-core).</summary>
    public double EmulatorCpuPercent { get; set; }

    /// <summary>Emulator process working set, in bytes.</summary>
    public long EmulatorWorkingSetBytes { get; set; }

    /// <summary>System RAM currently in use, in bytes.</summary>
    public long SystemUsedRamBytes { get; set; }

    /// <summary>Total system RAM, in bytes.</summary>
    public long SystemTotalRamBytes { get; set; }

    /// <summary>System RAM utilization, 0-100.</summary>
    public double SystemRamPercent => SystemTotalRamBytes > 0
        ? SystemUsedRamBytes * 100.0 / SystemTotalRamBytes
        : 0.0;
}

/// <summary>Outcome of a short-lived process execution.</summary>
public sealed class ProcessResult
{
    public int ExitCode { get; init; }
    public required string StandardOutput { get; init; }
    public required string StandardError { get; init; }
    public bool TimedOut { get; init; }
    public bool Succeeded => ExitCode == 0 && !TimedOut;
}

/// <summary>Options for <see cref="Abstractions.IProcessRunner"/> executions.</summary>
public sealed class ProcessRunOptions
{
    public TimeSpan? Timeout { get; set; }
    public string? WorkingDirectory { get; set; }
    public IReadOnlyDictionary<string, string>? EnvironmentVariables { get; set; }

    /// <summary>Text written to the process standard input before it is closed.</summary>
    public string? StandardInput { get; set; }
}
