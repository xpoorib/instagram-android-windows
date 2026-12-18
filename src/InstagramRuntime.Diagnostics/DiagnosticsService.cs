using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Threading;
using System.Threading.Tasks;
using InstagramRuntime.Core.Abstractions;
using InstagramRuntime.Core.Enums;
using InstagramRuntime.Core.Models;

namespace InstagramRuntime.Diagnostics;

/// <summary>
/// Runs capability/health checks and produces a self-contained diagnostic
/// bundle (environment report, health checks, sanitized settings, recent
/// logs, AVD configuration and emulator output) for support purposes.
/// Settings are redacted before inclusion; the application stores no
/// credentials, but redaction is applied defensively.
/// </summary>
public sealed class DiagnosticsService : IDiagnosticsService
{
    private static readonly JsonSerializerOptions JsonOptions = new() { WriteIndented = true };

    private readonly AppSettings _settings;
    private readonly IEnvironmentDetector _detector;
    private readonly ISdkManager _sdkManager;
    private readonly IAvdManager _avdManager;
    private readonly IEmulatorController _emulator;
    private readonly IAdbClient _adb;
    private readonly IAppLogger _logger;
    private readonly string _appDataDirectory;

    public DiagnosticsService(
        AppSettings settings,
        IEnvironmentDetector detector,
        ISdkManager sdkManager,
        IAvdManager avdManager,
        IEmulatorController emulator,
        IAdbClient adb,
        IAppLogger logger,
        string appDataDirectory)
    {
        _settings = settings ?? throw new ArgumentNullException(nameof(settings));
        _detector = detector ?? throw new ArgumentNullException(nameof(detector));
        _sdkManager = sdkManager ?? throw new ArgumentNullException(nameof(sdkManager));
        _avdManager = avdManager ?? throw new ArgumentNullException(nameof(avdManager));
        _emulator = emulator ?? throw new ArgumentNullException(nameof(emulator));
        _adb = adb ?? throw new ArgumentNullException(nameof(adb));
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));
        _appDataDirectory = appDataDirectory ?? throw new ArgumentNullException(nameof(appDataDirectory));
    }

    public async Task<IReadOnlyList<HealthCheckResult>> RunHealthChecksAsync(CancellationToken cancellationToken = default)
    {
        var results = new List<HealthCheckResult>();
        SystemInfo system = _detector.Detect();

        results.Add(new HealthCheckResult
        {
            Name = "Operating system",
            Status = system.OsBuildNumber >= SystemInfo.MinimumOsBuildNumber ? HealthStatus.Passed : HealthStatus.Failed,
            Details = $"{system.OsName} {system.OsVersion}",
            Remediation = system.OsBuildNumber >= SystemInfo.MinimumOsBuildNumber
                ? null
                : "Upgrade to Windows 10 version 1803 or newer."
        });

        results.Add(new HealthCheckResult
        {
            Name = "CPU virtualization",
            Status = system.VirtualizationSupported ? HealthStatus.Passed : HealthStatus.Failed,
            Details = system.VirtualizationSupported
                ? $"{system.ProcessorName} ({system.ProcessorCount} logical cores)"
                : "Hardware virtualization is not available.",
            Remediation = system.VirtualizationSupported
                ? null
                : "Enable VT-x/AMD-V in BIOS/UEFI and ensure no other hypervisor is running."
        });

        results.Add(new HealthCheckResult
        {
            Name = "Windows Hypervisor Platform (WHPX)",
            Status = system.WhpxAvailable ? HealthStatus.Passed : HealthStatus.Failed,
            Details = system.WhpxAvailable ? "WinHvPlatform.dll and the HvHost service are present." : "WHPX is not available.",
            Remediation = system.WhpxAvailable
                ? null
                : "Run an elevated prompt: dism.exe /online /enable-feature /featurename:HypervisorPlatform /all /norestart"
        });

        results.Add(new HealthCheckResult
        {
            Name = "System RAM",
            Status = system.TotalRamBytes >= SystemInfo.MinimumRamBytes ? HealthStatus.Passed : HealthStatus.Warning,
            Details = $"{FormatBytes(system.TotalRamBytes)} total, {FormatBytes(system.AvailableRamBytes)} available.",
            Remediation = system.TotalRamBytes >= SystemInfo.MinimumRamBytes
                ? null
                : "8 GB or more of RAM is recommended; the emulator may run slowly below that."
        });

        results.Add(new HealthCheckResult
        {
            Name = "Free disk space",
            Status = system.FreeDiskBytes >= SystemInfo.MinimumFreeDiskBytes ? HealthStatus.Passed : HealthStatus.Warning,
            Details = $"{FormatBytes(system.FreeDiskBytes)} free on {system.DiskName}.",
            Remediation = system.FreeDiskBytes >= SystemInfo.MinimumFreeDiskBytes
                ? null
                : "Free up disk space; the SDK, system image and app data need roughly 10 GB."
        });

        results.Add(new HealthCheckResult
        {
            Name = "Android command-line tools",
            Status = _sdkManager.HasCommandLineTools ? HealthStatus.Passed : HealthStatus.Failed,
            Details = _sdkManager.HasCommandLineTools ? "sdkmanager is present." : "sdkmanager is missing.",
            Remediation = _sdkManager.HasCommandLineTools ? null : "Run the setup wizard to install the Android SDK components."
        });

        results.Add(new HealthCheckResult
        {
            Name = "Android platform-tools (adb)",
            Status = _sdkManager.HasPlatformTools ? HealthStatus.Passed : HealthStatus.Failed,
            Details = _sdkManager.HasPlatformTools ? "adb is present." : "adb is missing.",
            Remediation = _sdkManager.HasPlatformTools ? null : "Install the platform-tools package with sdkmanager."
        });

        results.Add(new HealthCheckResult
        {
            Name = "Android emulator",
            Status = _sdkManager.HasEmulator ? HealthStatus.Passed : HealthStatus.Failed,
            Details = _sdkManager.HasEmulator ? "emulator.exe is present." : "emulator.exe is missing.",
            Remediation = _sdkManager.HasEmulator ? null : "Install the emulator package with sdkmanager."
        });

        results.Add(new HealthCheckResult
        {
            Name = "Android system image",
            Status = _sdkManager.IsInstalled(_settings.SystemImage) ? HealthStatus.Passed : HealthStatus.Failed,
            Details = _sdkManager.IsInstalled(_settings.SystemImage)
                ? $"'{_settings.SystemImage}' is installed."
                : $"'{_settings.SystemImage}' is not installed.",
            Remediation = _sdkManager.IsInstalled(_settings.SystemImage) ? null : "Install the system image package with sdkmanager."
        });

        AvdInfo? avd = _avdManager.Get(_settings.AvdName);
        results.Add(new HealthCheckResult
        {
            Name = $"Android virtual device '{_settings.AvdName}'",
            Status = avd is { IsValid: true } ? HealthStatus.Passed : HealthStatus.Failed,
            Details = avd switch
            {
                null => "The AVD does not exist.",
                { IsValid: true } => $"Valid AVD at {avd.Path}.",
                _ => $"The AVD is invalid: {avd.ValidationProblem}."
            },
            Remediation = avd is { IsValid: true } ? null : "Create the device in the Device Manager, or re-run the setup wizard."
        });

        results.Add(new HealthCheckResult
        {
            Name = "Emulator state",
            Status = _emulator.State == EmulatorState.Error ? HealthStatus.Failed : HealthStatus.Passed,
            Details = $"Current state: {_emulator.State}." +
                      (_emulator.ProcessId is { } pid ? $" Process ID: {pid}." : string.Empty),
            Remediation = _emulator.State == EmulatorState.Error
                ? "Check the emulator log in the Logs section and try restarting the emulator."
                : null
        });

        try
        {
            IReadOnlyList<AdbDevice> devices = await _adb.GetDevicesAsync(cancellationToken);
            IReadOnlyList<AdbDevice> online = devices.Where(d => d.IsOnline).ToList();
            results.Add(new HealthCheckResult
            {
                Name = "adb devices",
                Status = online.Count > 0 ? HealthStatus.Passed : HealthStatus.Warning,
                Details = devices.Count == 0
                    ? "No devices attached."
                    : string.Join(", ", devices.Select(d => $"{d.Serial} ({d.State})")),
                Remediation = online.Count > 0 ? null : "Start the emulator to attach a device."
            });
        }
        catch (Exception ex)
        {
            results.Add(new HealthCheckResult
            {
                Name = "adb devices",
                Status = HealthStatus.Failed,
                Details = $"adb could not be queried: {ex.Message}",
                Remediation = "Make sure platform-tools are installed and the SDK path is correct in Settings."
            });
        }

        _logger.Information(nameof(DiagnosticsService),
            $"Health checks completed: {results.Count(r => r.Status == HealthStatus.Passed)} passed, " +
            $"{results.Count(r => r.Status == HealthStatus.Warning)} warnings, {results.Count(r => r.Status == HealthStatus.Failed)} failed.");

        return results;
    }

    public async Task<string> CreateBundleAsync(string destinationPath, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(destinationPath))
        {
            throw new ArgumentException("Destination path is required.", nameof(destinationPath));
        }

        string? directory = Path.GetDirectoryName(destinationPath);
        if (!string.IsNullOrEmpty(directory))
        {
            Directory.CreateDirectory(directory);
        }

        string stagingDir = Path.Combine(Path.GetTempPath(), "instagram-runtime-diag-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(stagingDir);

        try
        {
            SystemInfo system = _detector.Detect();
            await File.WriteAllTextAsync(Path.Combine(stagingDir, "environment.json"),
                JsonSerializer.Serialize(system, JsonOptions), cancellationToken);

            IReadOnlyList<HealthCheckResult> health = await RunHealthChecksAsync(cancellationToken);
            await File.WriteAllTextAsync(Path.Combine(stagingDir, "health-checks.json"),
                JsonSerializer.Serialize(health, JsonOptions), cancellationToken);

            await File.WriteAllTextAsync(Path.Combine(stagingDir, "settings.json"),
                RedactSettings(_settings), cancellationToken);

            string logsDir = Path.Combine(stagingDir, "logs");
            Directory.CreateDirectory(logsDir);
            string sourceLogs = Path.Combine(_appDataDirectory, "logs");
            if (Directory.Exists(sourceLogs))
            {
                foreach (string logFile in Directory.EnumerateFiles(sourceLogs).OrderByDescending(File.GetLastWriteTime).Take(10))
                {
                    File.Copy(logFile, Path.Combine(logsDir, Path.GetFileName(logFile)));
                }
            }

            AvdInfo? avd = _avdManager.Get(_settings.AvdName);
            if (avd is not null && File.Exists(avd.ConfigPath))
            {
                File.Copy(avd.ConfigPath, Path.Combine(stagingDir, "avd-config.ini"));
            }

            string emulatorLog = Path.Combine(sourceLogs, "emulator.log");
            if (File.Exists(emulatorLog))
            {
                string tail = ReadTail(emulatorLog, 200 * 1024);
                await File.WriteAllTextAsync(Path.Combine(stagingDir, "emulator.log.tail.txt"), tail, cancellationToken);
            }

            if (File.Exists(destinationPath))
            {
                File.Delete(destinationPath);
            }

            ZipFile.CreateFromDirectory(stagingDir, destinationPath);
            _logger.Information(nameof(DiagnosticsService), $"Diagnostic bundle created at '{destinationPath}'.");
            return destinationPath;
        }
        finally
        {
            try
            {
                Directory.Delete(stagingDir, recursive: true);
            }
            catch
            {
                // Best effort cleanup only.
            }
        }
    }

    /// <summary>Serializes settings with any credential-like values redacted.</summary>
    internal static string RedactSettings(AppSettings settings)
    {
        string json = JsonSerializer.Serialize(settings, JsonOptions);
        JsonObject node = JsonNode.Parse(json)?.AsObject() ?? new JsonObject();

        foreach (string key in node.Select(p => p.Key).ToList())
        {
            if (key.Contains("password", StringComparison.OrdinalIgnoreCase) ||
                key.Contains("token", StringComparison.OrdinalIgnoreCase) ||
                key.Contains("secret", StringComparison.OrdinalIgnoreCase) ||
                key.Contains("credential", StringComparison.OrdinalIgnoreCase))
            {
                node[key] = "***";
            }
        }

        return node.ToJsonString(JsonOptions);
    }

    private static string ReadTail(string filePath, int maxBytes)
    {
        var info = new FileInfo(filePath);
        using var stream = new FileStream(filePath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
        long start = Math.Max(0, info.Length - maxBytes);
        stream.Seek(start, SeekOrigin.Begin);
        using var reader = new StreamReader(stream);
        string text = reader.ReadToEnd();
        int firstNewline = text.IndexOf('\n');
        return firstNewline >= 0 && start > 0 ? text.Substring(firstNewline + 1) : text;
    }

    private static string FormatBytes(long bytes)
    {
        if (bytes >= 1024L * 1024 * 1024)
        {
            return (bytes / (1024.0 * 1024 * 1024)).ToString("0.0") + " GB";
        }

        return (bytes / (1024.0 * 1024)).ToString("0") + " MB";
    }
}
