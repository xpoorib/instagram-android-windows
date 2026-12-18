using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using InstagramRuntime.Core.Abstractions;
using InstagramRuntime.Core.Exceptions;
using InstagramRuntime.Core.Models;

namespace InstagramRuntime.Android;

/// <summary>
/// Thin, typed wrapper around adb.exe. All commands run with timeouts and
/// non-zero exit codes surface as <see cref="AdbException"/> with the tool's
/// own output attached.
/// </summary>
public sealed class AdbClient : IAdbClient
{
    private static readonly TimeSpan DefaultCommandTimeout = TimeSpan.FromSeconds(60);

    private readonly AppSettings _settings;
    private readonly IProcessRunner _processRunner;
    private readonly IAppLogger _logger;

    public AdbClient(AppSettings settings, IProcessRunner processRunner, IAppLogger logger)
    {
        _settings = settings ?? throw new ArgumentNullException(nameof(settings));
        _processRunner = processRunner ?? throw new ArgumentNullException(nameof(processRunner));
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));
    }

    private string AdbPath
    {
        get
        {
            string path = SdkLocator.GetAdbPath(_settings.SdkRoot);
            if (!File.Exists(path))
            {
                throw new SdkNotFoundException(
                    $"adb.exe was not found at '{path}'. Install the Android platform-tools first.");
            }

            return path;
        }
    }

    public async Task<IReadOnlyList<AdbDevice>> GetDevicesAsync(CancellationToken cancellationToken = default)
    {
        ProcessResult result = await RunAdbAsync(new[] { "devices" }, cancellationToken);
        return ParseDevices(result.StandardOutput);
    }

    public async Task<string> ShellAsync(CancellationToken cancellationToken = default, params string[] arguments)
    {
        if (arguments is null || arguments.Length == 0)
        {
            throw new ArgumentException("At least one shell argument is required.", nameof(arguments));
        }

        var adbArgs = new List<string> { "shell" };
        adbArgs.AddRange(arguments);
        ProcessResult result = await RunAdbAsync(adbArgs, cancellationToken);
        return result.StandardOutput.Trim();
    }

    public async Task WaitForBootAsync(TimeSpan timeout, CancellationToken cancellationToken = default)
    {
        if (timeout <= TimeSpan.Zero)
        {
            throw new ArgumentOutOfRangeException(nameof(timeout));
        }

        _logger.Information(nameof(AdbClient), "Waiting for the Android device to come online...");
        await RunAdbAsync(new[] { "wait-for-device" }, cancellationToken, timeout: timeout);

        DateTime deadline = DateTime.UtcNow + timeout;
        while (DateTime.UtcNow < deadline)
        {
            cancellationToken.ThrowIfCancellationRequested();

            string bootCompleted = await ShellAsync(cancellationToken, "getprop", "sys.boot_completed");
            if (string.Equals(bootCompleted.Trim(), "1", StringComparison.Ordinal))
            {
                _logger.Information(nameof(AdbClient), "Android device finished booting.");
                return;
            }

            string devBootComplete = await ShellAsync(cancellationToken, "getprop", "dev.bootcomplete");
            if (string.Equals(devBootComplete.Trim(), "1", StringComparison.Ordinal))
            {
                _logger.Information(nameof(AdbClient), "Android device finished booting (dev.bootcomplete).");
                return;
            }

            await Task.Delay(TimeSpan.FromSeconds(2), cancellationToken);
        }

        throw new BootTimeoutException(
            $"The Android device did not finish booting within {timeout.TotalMinutes:0} minutes. " +
            "Check the emulator log for details.");
    }

    public async Task<bool> IsPackageInstalledAsync(string packageName, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(packageName))
        {
            return false;
        }

        string output = await ShellAsync(cancellationToken, "pm", "list", "packages", packageName);
        return ParsePackageList(output).Contains(packageName, StringComparer.Ordinal);
    }

    public async Task InstallApkAsync(string apkPath, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(apkPath) || !File.Exists(apkPath))
        {
            throw new FileNotFoundException("APK file not found.", apkPath);
        }

        _logger.Information(nameof(AdbClient), $"Installing APK '{apkPath}'...");
        ProcessResult result = await RunAdbAsync(
            new[] { "install", "-r", apkPath },
            cancellationToken,
            timeout: TimeSpan.FromMinutes(10));

        string combined = result.StandardOutput + result.StandardError;
        if (!result.Succeeded || combined.IndexOf("Success", StringComparison.OrdinalIgnoreCase) < 0)
        {
            throw new AdbException($"APK installation failed: {combined.Trim()}");
        }

        _logger.Information(nameof(AdbClient), "APK installed successfully.");
    }

    public async Task PushAsync(string localPath, string remotePath, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(localPath) || !File.Exists(localPath))
        {
            throw new FileNotFoundException("Local file not found.", localPath);
        }

        _logger.Information(nameof(AdbClient), $"Pushing '{localPath}' to '{remotePath}'...");
        await RunAdbAsync(new[] { "push", localPath, remotePath }, cancellationToken, timeout: TimeSpan.FromMinutes(30));
    }

    public async Task PullAsync(string remotePath, string localPath, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(remotePath))
        {
            throw new ArgumentException("Remote path is required.", nameof(remotePath));
        }

        string? directory = Path.GetDirectoryName(localPath);
        if (!string.IsNullOrEmpty(directory))
        {
            Directory.CreateDirectory(directory);
        }

        _logger.Information(nameof(AdbClient), $"Pulling '{remotePath}' to '{localPath}'...");
        await RunAdbAsync(new[] { "pull", remotePath, localPath }, cancellationToken, timeout: TimeSpan.FromMinutes(30));
    }

    public async Task<byte[]> ScreenshotAsync(CancellationToken cancellationToken = default)
    {
        const string remotePath = "/sdcard/.instagram-runtime-screenshot.png";
        string tempPath = Path.Combine(Path.GetTempPath(), "instagram-runtime-screenshot-" + Guid.NewGuid().ToString("N") + ".png");

        try
        {
            await ShellAsync(cancellationToken, "screencap", "-p", remotePath);
            await PullAsync(remotePath, tempPath, cancellationToken);
            byte[] bytes = await File.ReadAllBytesAsync(tempPath, cancellationToken);
            if (bytes.Length == 0)
            {
                throw new AdbException("Screenshot capture returned no data.");
            }

            return bytes;
        }
        finally
        {
            try
            {
                if (File.Exists(tempPath))
                {
                    File.Delete(tempPath);
                }
            }
            catch
            {
                // Best effort cleanup only.
            }
        }
    }

    public async Task LaunchAppAsync(string packageName, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(packageName))
        {
            throw new ArgumentException("Package name is required.", nameof(packageName));
        }

        _logger.Information(nameof(AdbClient), $"Launching '{packageName}'...");
        await ShellAsync(cancellationToken, "monkey", "-p", packageName, "-c", "android.intent.category.LAUNCHER", "1");
    }

    public async Task StartActivityAsync(string action, string dataUri, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(action)) throw new ArgumentException("Action is required.", nameof(action));
        if (string.IsNullOrWhiteSpace(dataUri)) throw new ArgumentException("Data URI is required.", nameof(dataUri));

        _logger.Information(nameof(AdbClient), $"Starting activity '{action}' with '{dataUri}'...");
        await ShellAsync(cancellationToken, "am", "start", "-a", action, "-d", dataUri);
    }

    private async Task<ProcessResult> RunAdbAsync(IReadOnlyList<string> arguments, CancellationToken cancellationToken, TimeSpan? timeout = null)
    {
        ProcessResult result = await _processRunner.RunAsync(
            AdbPath,
            arguments,
            new ProcessRunOptions { Timeout = timeout ?? DefaultCommandTimeout },
            cancellationToken);

        if (result.TimedOut)
        {
            throw new AdbException($"adb {string.Join(" ", arguments)} timed out after {timeout ?? DefaultCommandTimeout}.");
        }

        if (!result.Succeeded)
        {
            string details = (result.StandardError + " " + result.StandardOutput).Trim();
            throw new AdbException($"adb {string.Join(" ", arguments)} failed with exit code {result.ExitCode}: {details}");
        }

        return result;
    }

    /// <summary>Parses <c>adb devices</c> output. Exposed for unit testing.</summary>
    public static IReadOnlyList<AdbDevice> ParseDevices(string output)
    {
        var devices = new List<AdbDevice>();
        if (string.IsNullOrWhiteSpace(output))
        {
            return devices;
        }

        foreach (string rawLine in output.Split('\n'))
        {
            string line = rawLine.Trim();
            if (line.Length == 0 || line.StartsWith("List of devices", StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            string[] parts = line.Split(new[] { '\t', ' ' }, StringSplitOptions.RemoveEmptyEntries);
            if (parts.Length < 2)
            {
                continue;
            }

            devices.Add(new AdbDevice { Serial = parts[0], State = parts[1] });
        }

        return devices;
    }

    /// <summary>Parses <c>pm list packages</c> output. Exposed for unit testing.</summary>
    public static IReadOnlyList<string> ParsePackageList(string output)
    {
        var packages = new List<string>();
        if (string.IsNullOrWhiteSpace(output))
        {
            return packages;
        }

        foreach (string rawLine in output.Split('\n'))
        {
            string line = rawLine.Trim();
            if (line.StartsWith("package:", StringComparison.Ordinal))
            {
                packages.Add(line.Substring("package:".Length).Trim());
            }
        }

        return packages;
    }
}
