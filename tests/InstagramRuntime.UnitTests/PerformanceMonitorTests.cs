using InstagramRuntime.Core.Models;
using InstagramRuntime.Windows;
using Xunit;

namespace InstagramRuntime.UnitTests;

public sealed class PerformanceMonitorTests
{
    [Fact]
    public void GetSnapshot_WithoutEmulator_ReportsSystemData()
    {
        var monitor = new PerformanceMonitor(new FakeEmulatorController());

        PerformanceSnapshot snapshot = monitor.GetSnapshot();

        Assert.True(snapshot.SystemTotalRamBytes > 0);
        Assert.True(snapshot.SystemUsedRamBytes >= 0);
        Assert.True(snapshot.SystemRamPercent >= 0 && snapshot.SystemRamPercent <= 100);
        Assert.Equal(0, snapshot.EmulatorWorkingSetBytes);
    }

    [Fact]
    public void GetSnapshot_SystemCpuIsWithinRange()
    {
        var monitor = new PerformanceMonitor(new FakeEmulatorController());

        monitor.GetSnapshot(); // Prime the sampler.
        PerformanceSnapshot snapshot = monitor.GetSnapshot();

        Assert.True(snapshot.SystemCpuPercent >= 0 && snapshot.SystemCpuPercent <= 100);
    }
}
