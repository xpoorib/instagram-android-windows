using InstagramRuntime.Android;
using InstagramRuntime.Core.Models;
using Xunit;

namespace InstagramRuntime.UnitTests;

public sealed class EnvironmentDetectorTests
{
    private static SystemInfo ReadySystem() => new()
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

    [Fact]
    public void Detect_ReadySystem_NoWarnings()
    {
        var detector = new EnvironmentDetector(new FakeSystemInfoProvider { Info = ReadySystem() }, new FakeLogger());

        SystemInfo info = detector.Detect();

        Assert.True(info.IsReadyForEmulator);
        Assert.Empty(info.Warnings);
    }

    [Fact]
    public void Detect_MissingVirtualization_WarnsAndNotReady()
    {
        SystemInfo system = ReadySystem();
        system.VirtualizationSupported = false;
        var detector = new EnvironmentDetector(new FakeSystemInfoProvider { Info = system }, new FakeLogger());

        SystemInfo info = detector.Detect();

        Assert.False(info.IsReadyForEmulator);
        Assert.Contains(info.Warnings, w => w.Contains("virtualization"));
    }

    [Fact]
    public void Detect_MissingWhpx_WarnsAndNotReady()
    {
        SystemInfo system = ReadySystem();
        system.WhpxAvailable = false;
        var detector = new EnvironmentDetector(new FakeSystemInfoProvider { Info = system }, new FakeLogger());

        SystemInfo info = detector.Detect();

        Assert.False(info.IsReadyForEmulator);
        Assert.Contains(info.Warnings, w => w.Contains("WHPX"));
    }

    [Fact]
    public void Detect_LowRam_Warns()
    {
        SystemInfo system = ReadySystem();
        system.TotalRamBytes = 4L * 1024 * 1024 * 1024;
        var detector = new EnvironmentDetector(new FakeSystemInfoProvider { Info = system }, new FakeLogger());

        SystemInfo info = detector.Detect();

        Assert.False(info.IsReadyForEmulator);
        Assert.Contains(info.Warnings, w => w.Contains("RAM"));
    }

    [Fact]
    public void Detect_OldWindows_Warns()
    {
        SystemInfo system = ReadySystem();
        system.OsBuildNumber = 15063; // Windows 10 1703
        var detector = new EnvironmentDetector(new FakeSystemInfoProvider { Info = system }, new FakeLogger());

        SystemInfo info = detector.Detect();

        Assert.Contains(info.Warnings, w => w.Contains("1803"));
    }
}
