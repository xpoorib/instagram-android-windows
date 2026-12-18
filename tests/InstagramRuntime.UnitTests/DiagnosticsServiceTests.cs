using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Threading.Tasks;
using InstagramRuntime.Core.Abstractions;
using InstagramRuntime.Core.Enums;
using InstagramRuntime.Core.Models;
using InstagramRuntime.Diagnostics;
using Xunit;

namespace InstagramRuntime.UnitTests;

public sealed class DiagnosticsServiceTests
{
    private sealed class FakeDetector : IEnvironmentDetector
    {
        public SystemInfo Detect() => new()
        {
            OsName = "Windows 11 Pro",
            OsVersion = "23H2 (build 22631.4169)",
            OsBuildNumber = 22631,
            Architecture = "x64",
            ProcessorCount = 8,
            ProcessorName = "Test CPU",
            TotalRamBytes = 16L * 1024 * 1024 * 1024,
            AvailableRamBytes = 8L * 1024 * 1024 * 1024,
            GpuName = "Test GPU",
            FreeDiskBytes = 100L * 1024 * 1024 * 1024,
            DiskName = "C:\\",
            VirtualizationSupported = true,
            WhpxAvailable = true,
            HyperVAvailable = true
        };
    }

    private DiagnosticsService CreateService(string appDataDir)
    {
        var settings = new AppSettings
        {
            SdkRoot = @"C:\sdk",
            AvdName = "TestDevice",
            SystemImage = "system-images;android-34;google_apis_playstore;x86_64"
        };

        var sdk = new FakeSdkManager();
        sdk.Packages.Add(settings.SystemImage);

        var avd = new FakeAvdManager
        {
            Avd = new AvdInfo
            {
                Name = "TestDevice",
                Path = Path.Combine(appDataDir, "TestDevice.avd"),
                ConfigPath = Path.Combine(appDataDir, "TestDevice.avd", "config.ini"),
                IsValid = true
            }
        };

        var adb = new FakeAdbClient
        {
            Devices = new List<AdbDevice> { new() { Serial = "emulator-5554", State = "device" } }
        };

        return new DiagnosticsService(
            settings,
            new FakeDetector(),
            sdk,
            avd,
            new FakeEmulatorController(),
            adb,
            new FakeLogger(),
            appDataDir);
    }

    [Fact]
    public async Task RunHealthChecks_AllHealthy_AllPass()
    {
        using var temp = new TempDirectory();
        DiagnosticsService service = CreateService(temp.Path);

        IReadOnlyList<HealthCheckResult> results = await service.RunHealthChecksAsync();

        Assert.NotEmpty(results);
        Assert.All(results, r => Assert.Equal(HealthStatus.Passed, r.Status));
    }

    [Fact]
    public async Task CreateBundle_ContainsExpectedEntries()
    {
        using var temp = new TempDirectory();
        string appData = Path.Combine(temp.Path, "app");
        Directory.CreateDirectory(Path.Combine(appData, "logs"));
        File.WriteAllText(Path.Combine(appData, "logs", "app-20260101.log"), "log line\n");

        DiagnosticsService service = CreateService(appData);
        string bundle = Path.Combine(temp.Path, "diagnostics.zip");

        string result = await service.CreateBundleAsync(bundle);

        Assert.Equal(bundle, result);
        Assert.True(File.Exists(bundle));

        using var archive = ZipFile.OpenRead(bundle);
        string[] entries = archive.Entries.Select(e => e.FullName).ToArray();
        Assert.Contains("environment.json", entries);
        Assert.Contains("health-checks.json", entries);
        Assert.Contains("settings.json", entries);
        Assert.Contains("logs/app-20260101.log", entries);
    }

    [Fact]
    public void RedactSettings_RemovesCredentialLikeValues()
    {
        var settings = new AppSettings { SdkRoot = @"C:\sdk" };

        string json = DiagnosticsService.RedactSettings(settings);

        using var document = System.Text.Json.JsonDocument.Parse(json);
        Assert.Equal(settings.SdkRoot, document.RootElement.GetProperty("SdkRoot").GetString());
        Assert.DoesNotContain("password", json, System.StringComparison.OrdinalIgnoreCase);
    }
}
