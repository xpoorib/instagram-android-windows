using InstagramRuntime.Android;
using InstagramRuntime.Core.Enums;
using InstagramRuntime.Core.Models;
using Xunit;

namespace InstagramRuntime.UnitTests;

public sealed class HardwareProfileRecommenderTests
{
    private static SystemInfo SystemWithRam(long ramBytes) => new()
    {
        TotalRamBytes = ramBytes,
        AvailableRamBytes = ramBytes / 2
    };

    [Fact]
    public void Recommend_Balanced_Uses3072MbAnd4Cores()
    {
        AvdHardwareProfile profile = HardwareProfileRecommender.Recommend(
            SystemWithRam(16L * 1024 * 1024 * 1024), PerformanceProfile.Balanced);

        Assert.Equal(3072, profile.RamMb);
        Assert.Equal(4, profile.CpuCores);
        Assert.Equal(1080, profile.ScreenWidth);
    }

    [Fact]
    public void Recommend_LowResource_Uses2048MbAnd2Cores()
    {
        AvdHardwareProfile profile = HardwareProfileRecommender.Recommend(
            SystemWithRam(16L * 1024 * 1024 * 1024), PerformanceProfile.LowResource);

        Assert.Equal(2048, profile.RamMb);
        Assert.Equal(2, profile.CpuCores);
    }

    [Fact]
    public void Recommend_NeverExceedsQuarterOfHostRam()
    {
        // 8 GB host -> max 2 GB for the emulator.
        AvdHardwareProfile profile = HardwareProfileRecommender.Recommend(
            SystemWithRam(8L * 1024 * 1024 * 1024), PerformanceProfile.HighPerformance);

        Assert.True(profile.RamMb <= 2048);
    }

    [Fact]
    public void Recommend_LowRamMachine_UsesSmallerScreen()
    {
        AvdHardwareProfile profile = HardwareProfileRecommender.Recommend(
            SystemWithRam(4L * 1024 * 1024 * 1024), PerformanceProfile.Balanced);

        Assert.Equal(720, profile.ScreenWidth);
        Assert.Equal(320, profile.ScreenDpi);
    }
}
