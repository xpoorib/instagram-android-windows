using System;
using System.Collections.Generic;
using InstagramRuntime.Core.Abstractions;
using InstagramRuntime.Core.Models;

namespace InstagramRuntime.Android;

/// <summary>
/// Builds a <see cref="SystemInfo"/> from an <see cref="ISystemInfoProvider"/>
/// and applies readiness rules (virtualization, WHPX, RAM, disk) with
/// human-readable warnings.
/// </summary>
public sealed class EnvironmentDetector : IEnvironmentDetector
{
    private readonly ISystemInfoProvider _provider;
    private readonly IAppLogger _logger;

    public EnvironmentDetector(ISystemInfoProvider provider, IAppLogger logger)
    {
        _provider = provider ?? throw new ArgumentNullException(nameof(provider));
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));
    }

    public SystemInfo Detect()
    {
        SystemInfo info = _provider.GetSystemInfo();
        var warnings = new List<string>();

        if (info.OsBuildNumber > 0 && info.OsBuildNumber < SystemInfo.MinimumOsBuildNumber)
        {
            warnings.Add(
                $"Windows build {info.OsBuildNumber} is older than 1803 (build {SystemInfo.MinimumOsBuildNumber}). " +
                "The Windows Hypervisor Platform requires Windows 10 version 1803 or newer.");
        }

        if (!info.VirtualizationSupported)
        {
            warnings.Add(
                "CPU hardware virtualization is not available. Enable VT-x/AMD-V in your BIOS/UEFI settings " +
                "and make sure no other hypervisor is using it.");
        }

        if (!info.WhpxAvailable)
        {
            warnings.Add(
                "The Windows Hypervisor Platform (WHPX) is not available. Enable it with an elevated prompt: " +
                "dism.exe /online /enable-feature /featurename:HypervisorPlatform /all /norestart");
        }

        if (!info.HyperVAvailable)
        {
            warnings.Add(
                "Hyper-V is not enabled. This is optional: the Android emulator runs on WHPX, but Hyper-V " +
                "can improve compatibility with other virtualization tools.");
        }

        if (info.TotalRamBytes > 0 && info.TotalRamBytes < SystemInfo.MinimumRamBytes)
        {
            warnings.Add(
                $"Only {FormatBytes(info.TotalRamBytes)} of RAM detected; {FormatBytes(SystemInfo.MinimumRamBytes)} or more is recommended " +
                "for a usable emulator experience.");
        }

        if (info.FreeDiskBytes > 0 && info.FreeDiskBytes < SystemInfo.MinimumFreeDiskBytes)
        {
            warnings.Add(
                $"Only {FormatBytes(info.FreeDiskBytes)} of free disk space detected; " +
                $"{FormatBytes(SystemInfo.MinimumFreeDiskBytes)} or more is recommended for the SDK, system image and app data.");
        }

        info.Warnings = warnings;
        _logger.Information(nameof(EnvironmentDetector),
            $"System detection: {info.OsName} build {info.OsBuildNumber}, {info.ProcessorCount} cores, " +
            $"{FormatBytes(info.TotalRamBytes)} RAM, virtualization={info.VirtualizationSupported}, WHPX={info.WhpxAvailable}, ready={info.IsReadyForEmulator}.");

        return info;
    }

    internal static string FormatBytes(long bytes)
    {
        if (bytes >= 1024L * 1024 * 1024)
        {
            return (bytes / (1024.0 * 1024 * 1024)).ToString("0.0") + " GB";
        }

        if (bytes >= 1024L * 1024)
        {
            return (bytes / (1024.0 * 1024)).ToString("0") + " MB";
        }

        return bytes + " bytes";
    }
}
