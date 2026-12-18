using System;
using InstagramRuntime.Core.Enums;
using InstagramRuntime.Core.Models;

namespace InstagramRuntime.Android;

/// <summary>
/// Recommends emulator hardware sizing from host capabilities and the
/// selected performance profile. Sizing is deliberately conservative: the
/// emulator should never starve the host OS.
/// </summary>
public static class HardwareProfileRecommender
{
    /// <summary>Recommends a hardware profile for the given system and profile.</summary>
    public static AvdHardwareProfile Recommend(SystemInfo system, PerformanceProfile profile)
    {
        if (system is null) throw new ArgumentNullException(nameof(system));

        bool lowRam = system.TotalRamBytes > 0 && system.TotalRamBytes < SystemInfo.MinimumRamBytes;

        int ramMb = profile switch
        {
            PerformanceProfile.LowResource => 2048,
            PerformanceProfile.HighPerformance => 4096,
            _ => 3072
        };

        int cores = profile switch
        {
            PerformanceProfile.LowResource => 2,
            _ => 4
        };

        // Never allocate more than a quarter of the host RAM to the emulator.
        if (system.TotalRamBytes > 0)
        {
            long maxRamMb = system.TotalRamBytes / 4 / (1024L * 1024);
            if (maxRamMb > 0 && ramMb > maxRamMb)
            {
                ramMb = (int)Math.Max(1024, maxRamMb);
            }
        }

        // On low-RAM machines use a smaller screen to save GPU memory.
        int width = lowRam ? 720 : 1080;
        int height = lowRam ? 1600 : 2400;
        int dpi = lowRam ? 320 : 420;

        return new AvdHardwareProfile
        {
            RamMb = ramMb,
            CpuCores = cores,
            ScreenWidth = width,
            ScreenHeight = height,
            ScreenDpi = dpi,
            GpuMode = "angle_indirect",
            FrontCamera = true,
            BackCamera = true
        };
    }

    /// <summary>Applies the recommended profile to the application settings.</summary>
    public static void ApplyToSettings(AppSettings settings, SystemInfo system)
    {
        if (settings is null) throw new ArgumentNullException(nameof(settings));

        AvdHardwareProfile profile = Recommend(system, settings.PerformanceProfile);
        settings.EmulatorRamMb = profile.RamMb;
        settings.EmulatorCpuCores = profile.CpuCores;
        settings.ScreenWidth = profile.ScreenWidth;
        settings.ScreenHeight = profile.ScreenHeight;
        settings.ScreenDpi = profile.ScreenDpi;
        settings.GpuMode = profile.GpuMode;
    }
}
