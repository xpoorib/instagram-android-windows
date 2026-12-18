using InstagramRuntime.Core.Models;
using InstagramRuntime.Windows;
using Xunit;

namespace InstagramRuntime.UnitTests;

/// <summary>
/// Real invariants of the Windows system probe. These run on Windows CI
/// runners and assert the probe returns plausible, non-empty data.
/// </summary>
public sealed class WindowsSystemInfoProviderTests
{
    [Fact]
    public void GetSystemInfo_ReturnsPlausibleData()
    {
        var provider = new WindowsSystemInfoProvider();

        SystemInfo info = provider.GetSystemInfo();

        Assert.False(string.IsNullOrWhiteSpace(info.OsName));
        Assert.False(string.IsNullOrWhiteSpace(info.Architecture));
        Assert.True(info.ProcessorCount > 0);
        Assert.False(string.IsNullOrWhiteSpace(info.ProcessorName));
        Assert.True(info.TotalRamBytes > 0);
        Assert.True(info.AvailableRamBytes >= 0);
        Assert.True(info.AvailableRamBytes <= info.TotalRamBytes);
        Assert.False(string.IsNullOrWhiteSpace(info.GpuName));
    }

    [Fact]
    public void GetSystemInfo_DiskInfoIsSane()
    {
        var provider = new WindowsSystemInfoProvider();

        SystemInfo info = provider.GetSystemInfo();

        Assert.False(string.IsNullOrWhiteSpace(info.DiskName));
        Assert.True(info.FreeDiskBytes >= 0);
    }
    [Theory]
    [InlineData(false, false, false, false)]
    [InlineData(true, false, true, false)]
    [InlineData(false, true, true, true)]
    [InlineData(true, true, true, true)]
    public void ResolveVirtualizationCapabilities_UsesRealHypervisorCapability(
        bool firmware, bool hypervisorPresent, bool expectedVirtualization, bool expectedWhpx)
    {
        var result = WindowsSystemInfoProvider.ResolveVirtualizationCapabilities(firmware, hypervisorPresent);
        Assert.Equal(expectedVirtualization, result.VirtualizationSupported);
        Assert.Equal(expectedWhpx, result.WhpxAvailable);
    }

}
