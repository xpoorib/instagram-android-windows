using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using InstagramRuntime.Android;
using InstagramRuntime.Core.Abstractions;
using InstagramRuntime.Core.Models;
using InstagramRuntime.Diagnostics;
using InstagramRuntime.Infrastructure;
using InstagramRuntime.Windows;
using Xunit;

namespace InstagramRuntime.IntegrationTests;

/// <summary>
/// Builds a real diagnostic bundle with the real logger, detector and Windows
/// system provider. Hardware-dependent services (SDK/AVD/emulator/adb) are
/// stubbed because CI machines have no Android runtime.
/// </summary>
public sealed class DiagnosticsBundleIntegrationTests
{
    private sealed class StubSdkManager : ISdkManager
    {
        public bool HasCommandLineTools => false;
        public bool HasPlatformTools => false;
        public bool HasEmulator => false;
        public bool IsInstalled(string packagePath) => false;
        public Task InstallCommandLineToolsAsync(IProgress<string>? progress = null, CancellationToken cancellationToken = default) => Task.CompletedTask;
        public Task InstallPackagesAsync(IEnumerable<string> packagePaths, IProgress<string>? progress = null, CancellationToken cancellationToken = default) => Task.CompletedTask;
        public Task AcceptLicensesAsync(CancellationToken cancellationToken = default) => Task.CompletedTask;
        public Task<IReadOnlyList<string>> GetInstalledPackagesAsync(CancellationToken cancellationToken = default)
            => Task.FromResult<IReadOnlyList<string>>(Array.Empty<string>());
    }

    private sealed class StubAvdManager : IAvdManager
    {
        public string AvdHome => Path.Combine(Path.GetTempPath(), "irg-it-avd");
        public Task CreateAsync(string name, string systemImage, string deviceProfile, AvdHardwareProfile hardware, IProgress<string>? progress = null, CancellationToken cancellationToken = default) => Task.CompletedTask;
        public IReadOnlyList<AvdInfo> List() => Array.Empty<AvdInfo>();
        public AvdInfo? Get(string name) => null;
        public void ApplyHardwareProfile(string name, AvdHardwareProfile hardware) { }
        public void Delete(string name) { }
    }

    private sealed class StubEmulator : IEmulatorController
    {
        public InstagramRuntime.Core.Enums.EmulatorState State => InstagramRuntime.Core.Enums.EmulatorState.Stopped;
        public int? ProcessId => null;
        public event EventHandler<InstagramRuntime.Core.Enums.EmulatorState>? StateChanged;
        public Task StartAsync(IProgress<string>? progress = null, CancellationToken cancellationToken = default) => Task.CompletedTask;
        public Task StopAsync(CancellationToken cancellationToken = default) => Task.CompletedTask;
        public Task RestartAsync(IProgress<string>? progress = null, CancellationToken cancellationToken = default) => Task.CompletedTask;
    }

    private sealed class StubAdb : IAdbClient
    {
        public Task<IReadOnlyList<AdbDevice>> GetDevicesAsync(CancellationToken cancellationToken = default)
            => Task.FromResult<IReadOnlyList<AdbDevice>>(Array.Empty<AdbDevice>());
        public Task<string> ShellAsync(CancellationToken cancellationToken = default, params string[] arguments) => Task.FromResult(string.Empty);
        public Task WaitForBootAsync(TimeSpan timeout, CancellationToken cancellationToken = default) => Task.CompletedTask;
        public Task<bool> IsPackageInstalledAsync(string packageName, CancellationToken cancellationToken = default) => Task.FromResult(false);
        public Task InstallApkAsync(string apkPath, CancellationToken cancellationToken = default) => Task.CompletedTask;
        public Task PushAsync(string localPath, string remotePath, CancellationToken cancellationToken = default) => Task.CompletedTask;
        public Task PullAsync(string remotePath, string localPath, CancellationToken cancellationToken = default) => Task.CompletedTask;
        public Task<byte[]> ScreenshotAsync(CancellationToken cancellationToken = default) => Task.FromResult(Array.Empty<byte>());
        public Task LaunchAppAsync(string packageName, CancellationToken cancellationToken = default) => Task.CompletedTask;
        public Task StartActivityAsync(string action, string dataUri, CancellationToken cancellationToken = default) => Task.CompletedTask;
    }

    [Fact]
    public async Task CreateBundle_WithRealComponents_ProducesValidZip()
    {
        string dir = Path.Combine(Path.GetTempPath(), "irg-it-" + System.Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dir);
        try
        {
            var logger = new FileLogger(Path.Combine(dir, "logs"));
            logger.Information("IntegrationTest", "writing a real log line");

            var settings = new AppSettings
            {
                SdkRoot = RuntimePaths.DefaultSdkRoot,
                AvdName = "IntegrationTest",
                SystemImage = "system-images;android-34;google_apis_playstore;x86_64"
            };

            var detector = new EnvironmentDetector(new WindowsSystemInfoProvider(), logger);
            var service = new DiagnosticsService(
                settings,
                detector,
                new StubSdkManager(),
                new StubAvdManager(),
                new StubEmulator(),
                new StubAdb(),
                logger,
                dir);

            string bundle = Path.Combine(dir, "bundle.zip");
            await service.CreateBundleAsync(bundle);

            Assert.True(File.Exists(bundle));
            using var archive = ZipFile.OpenRead(bundle);
            string[] entries = archive.Entries.Select(e => e.FullName).ToArray();
            Assert.Contains("environment.json", entries);
            Assert.Contains("health-checks.json", entries);
            Assert.Contains("settings.json", entries);
            Assert.Contains(entries, e => e.StartsWith("logs/"));
        }
        finally
        {
            Directory.Delete(dir, recursive: true);
        }
    }
}
