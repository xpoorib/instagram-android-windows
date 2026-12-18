using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using InstagramRuntime.Core.Abstractions;
using InstagramRuntime.Core.Exceptions;
using InstagramRuntime.Core.Models;

namespace InstagramRuntime.Android;

/// <summary>
/// Installs and configures the official Android SDK components:
/// command-line tools (direct, checksum-verified download from Google),
/// platform-tools, emulator and system images (via sdkmanager), plus SDK
/// license acceptance. Batch files are executed through cmd.exe because
/// CreateProcess cannot launch .bat files directly.
/// </summary>
public sealed class SdkManager : ISdkManager
{
    private readonly AppSettings _settings;
    private readonly IProcessRunner _processRunner;
    private readonly SdkRepositoryClient _repository;
    private readonly IDownloader _downloader;
    private readonly JreProvisioner _jreProvisioner;
    private readonly IAppLogger _logger;

    public SdkManager(
        AppSettings settings,
        IProcessRunner processRunner,
        SdkRepositoryClient repository,
        IDownloader downloader,
        JreProvisioner jreProvisioner,
        IAppLogger logger)
    {
        _settings = settings ?? throw new ArgumentNullException(nameof(settings));
        _processRunner = processRunner ?? throw new ArgumentNullException(nameof(processRunner));
        _repository = repository ?? throw new ArgumentNullException(nameof(repository));
        _downloader = downloader ?? throw new ArgumentNullException(nameof(downloader));
        _jreProvisioner = jreProvisioner ?? throw new ArgumentNullException(nameof(jreProvisioner));
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));
    }

    private string SdkRoot => _settings.SdkRoot;

    public bool HasCommandLineTools => File.Exists(SdkLocator.GetSdkManagerPath(SdkRoot));

    public bool HasPlatformTools => File.Exists(SdkLocator.GetAdbPath(SdkRoot));

    public bool HasEmulator => File.Exists(SdkLocator.GetEmulatorPath(SdkRoot));

    public bool IsInstalled(string packagePath)
    {
        if (string.IsNullOrWhiteSpace(packagePath))
        {
            return false;
        }

        return Directory.Exists(SdkLocator.PackageToDirectory(SdkRoot, packagePath));
    }

    public async Task InstallCommandLineToolsAsync(IProgress<string>? progress = null, CancellationToken cancellationToken = default)
    {
        if (HasCommandLineTools)
        {
            _logger.Information(nameof(SdkManager), "Command-line tools are already installed.");
            return;
        }

        progress?.Report("Reading Google's SDK repository feed...");
        SdkComponent? component = await _repository.GetLatestCommandLineToolsAsync(cancellationToken);
        if (component?.ArchiveUrl is null)
        {
            throw new SdkInstallException(
                "Google's repository feed did not publish command-line tools for this platform. " +
                "Please download them manually from https://developer.android.com/studio#command-line-tools-only " +
                "and extract them into the SDK folder.");
        }

        Directory.CreateDirectory(SdkRoot);
        string tempZip = Path.Combine(SdkRoot, "commandlinetools.zip");

        progress?.Report($"Downloading Android command-line tools ({component.SizeBytes / 1024 / 1024} MB)...");
        await _downloader.DownloadAsync(
            new Uri(component.ArchiveUrl),
            tempZip,
            expectedSha1Hex: component.ChecksumSha1,
            cancellationToken: cancellationToken);

        progress?.Report("Extracting command-line tools...");
        string extractDir = Path.Combine(SdkRoot, "cmdline-tools-extract");
        if (Directory.Exists(extractDir))
        {
            Directory.Delete(extractDir, recursive: true);
        }

        ZipFile.ExtractToDirectory(tempZip, extractDir);
        File.Delete(tempZip);

        // The archive contains a top-level "cmdline-tools" folder whose contents
        // belong in "cmdline-tools\latest".
        string extractedRoot = Path.Combine(extractDir, "cmdline-tools");
        if (!Directory.Exists(extractedRoot))
        {
            throw new SdkInstallException("The command-line tools archive had an unexpected layout.");
        }

        string latestDir = Path.Combine(SdkRoot, "cmdline-tools", "latest");
        if (Directory.Exists(latestDir))
        {
            Directory.Delete(latestDir, recursive: true);
        }

        Directory.CreateDirectory(Path.GetDirectoryName(latestDir)!);
        Directory.Move(extractedRoot, latestDir);
        Directory.Delete(extractDir, recursive: true);

        if (!HasCommandLineTools)
        {
            throw new SdkInstallException("Command-line tools extraction did not produce sdkmanager.bat.");
        }

        _logger.Information(nameof(SdkManager), "Android command-line tools installed.");
    }

    public async Task InstallPackagesAsync(IEnumerable<string> packagePaths, IProgress<string>? progress = null, CancellationToken cancellationToken = default)
    {
        if (packagePaths is null) throw new ArgumentNullException(nameof(packagePaths));
        string[] packages = packagePaths.ToArray();
        if (packages.Length == 0)
        {
            return;
        }

        if (!HasCommandLineTools)
        {
            throw new SdkNotFoundException("Android command-line tools are not installed. Install them first.");
        }

        string javaHome = await _jreProvisioner.EnsureJavaHomeAsync(SdkRoot, progress, cancellationToken);

        var arguments = new List<string> { "/c", SdkLocator.GetSdkManagerPath(SdkRoot), $"--sdk_root={SdkRoot}", "--install" };
        arguments.AddRange(packages);

        progress?.Report($"Installing {string.Join(", ", packages)} (this can take several minutes)...");
        ProcessResult result = await _processRunner.RunStreamingAsync(
            "cmd.exe",
            arguments,
            line => progress?.Report(line),
            new ProcessRunOptions
            {
                Timeout = TimeSpan.FromMinutes(45),
                EnvironmentVariables = BuildToolEnvironment(javaHome)
            },
            cancellationToken);

        if (result.TimedOut || !result.Succeeded)
        {
            throw new SdkInstallException(
                $"sdkmanager failed with exit code {result.ExitCode}. Output: {Truncate(result.StandardOutput + result.StandardError)}");
        }

        _logger.Information(nameof(SdkManager), $"Installed SDK packages: {string.Join(", ", packages)}.");
    }

    public async Task AcceptLicensesAsync(CancellationToken cancellationToken = default)
    {
        if (!HasCommandLineTools)
        {
            throw new SdkNotFoundException("Android command-line tools are not installed. Install them first.");
        }

        string javaHome = await _jreProvisioner.EnsureJavaHomeAsync(SdkRoot, cancellationToken: cancellationToken);

        // sdkmanager --licenses prompts once per license; answer "y" generously.
        string answers = string.Concat(Enumerable.Repeat("y\n", 100));
        var arguments = new List<string> { "/c", SdkLocator.GetSdkManagerPath(SdkRoot), $"--sdk_root={SdkRoot}", "--licenses" };

        ProcessResult result = await _processRunner.RunAsync(
            "cmd.exe",
            arguments,
            new ProcessRunOptions
            {
                Timeout = TimeSpan.FromMinutes(10),
                StandardInput = answers,
                EnvironmentVariables = BuildToolEnvironment(javaHome)
            },
            cancellationToken);

        if (result.TimedOut || !result.Succeeded)
        {
            throw new SdkInstallException(
                $"Accepting SDK licenses failed with exit code {result.ExitCode}. Output: {Truncate(result.StandardOutput + result.StandardError)}");
        }

        _settings.LicensesAccepted = true;
        _logger.Information(nameof(SdkManager), "Android SDK licenses accepted.");
    }

    public async Task<IReadOnlyList<string>> GetInstalledPackagesAsync(CancellationToken cancellationToken = default)
    {
        if (!HasCommandLineTools)
        {
            return Array.Empty<string>();
        }

        string javaHome = await _jreProvisioner.EnsureJavaHomeAsync(SdkRoot, cancellationToken: cancellationToken);
        var arguments = new List<string> { "/c", SdkLocator.GetSdkManagerPath(SdkRoot), $"--sdk_root={SdkRoot}", "--list_installed" };

        ProcessResult result = await _processRunner.RunAsync(
            "cmd.exe",
            arguments,
            new ProcessRunOptions
            {
                Timeout = TimeSpan.FromMinutes(2),
                EnvironmentVariables = BuildToolEnvironment(javaHome)
            },
            cancellationToken);

        if (!result.Succeeded)
        {
            _logger.Warning(nameof(SdkManager), $"sdkmanager --list_installed failed: {Truncate(result.StandardError)}");
            return Array.Empty<string>();
        }

        return ParseInstalledPackages(result.StandardOutput);
    }

    /// <summary>Parses <c>sdkmanager --list_installed</c> output into package paths.</summary>
    public static IReadOnlyList<string> ParseInstalledPackages(string output)
    {
        var packages = new List<string>();
        if (string.IsNullOrWhiteSpace(output))
        {
            return packages;
        }

        foreach (string rawLine in output.Split('\n'))
        {
            string line = rawLine.Trim();
            if (line.Length == 0 || line.StartsWith("Installed packages:", StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            int separator = line.IndexOf('|');
            if (separator <= 0)
            {
                continue;
            }

            string packagePath = line.Substring(0, separator).Trim();
            if (packagePath.Length > 0)
            {
                packages.Add(packagePath);
            }
        }

        return packages;
    }

    private Dictionary<string, string> BuildToolEnvironment(string javaHome)
    {
        return new Dictionary<string, string>
        {
            ["ANDROID_SDK_ROOT"] = SdkRoot,
            ["ANDROID_HOME"] = SdkRoot,
            ["JAVA_HOME"] = javaHome
        };
    }

    private static string Truncate(string text)
    {
        const int max = 2000;
        if (string.IsNullOrEmpty(text))
        {
            return string.Empty;
        }

        return text.Length <= max ? text : text.Substring(0, max) + "...";
    }
}
