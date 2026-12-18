using System;
using System.IO;
using System.Runtime.InteropServices;
using Microsoft.Win32;
using InstagramRuntime.Core.Abstractions;
using InstagramRuntime.Core.Models;

namespace InstagramRuntime.Windows;

/// <summary>
/// Windows implementation of <see cref="ISystemInfoProvider"/> using the
/// registry, Win32 APIs and P/Invoke. Every probe is defensive: a failed
/// probe yields a neutral value instead of an exception, so detection always
/// completes and reports what it could determine.
/// </summary>
public sealed class WindowsSystemInfoProvider : ISystemInfoProvider
{
    public SystemInfo GetSystemInfo()
    {
        var info = new SystemInfo();

        ReadOsInfo(info);
        info.Architecture = RuntimeInformation.OSArchitecture switch
        {
            Architecture.X64 => "x64",
            Architecture.Arm64 => "ARM64",
            Architecture.X86 => "x86",
            _ => RuntimeInformation.OSArchitecture.ToString()
        };
        info.ProcessorCount = Environment.ProcessorCount;
        info.ProcessorName = ReadProcessorName();

        if (Win32.TryGetMemory(out long totalRam, out long availableRam))
        {
            info.TotalRamBytes = totalRam;
            info.AvailableRamBytes = availableRam;
        }

        info.GpuName = ReadGpuName();
        ReadDiskInfo(info);

        bool firmwareEnabled = Win32.IsProcessorFeaturePresent(Win32.PfVirtualizationAvailable);
        bool whpxAvailable = IsWhpxAvailable();
        (info.VirtualizationSupported, info.WhpxAvailable) =
            ResolveVirtualizationCapabilities(firmwareEnabled, whpxAvailable);
        info.HyperVAvailable = IsHyperVAvailable();

        return info;
    }

    private static void ReadOsInfo(SystemInfo info)
    {
        try
        {
            using RegistryKey? key = Registry.LocalMachine.OpenSubKey(@"SOFTWARE\Microsoft\Windows NT\CurrentVersion");
            if (key is not null)
            {
                string productName = key.GetValue("ProductName")?.ToString() ?? "Windows";
                string displayVersion = key.GetValue("DisplayVersion")?.ToString() ?? string.Empty;
                string build = key.GetValue("CurrentBuildNumber")?.ToString() ?? "0";
                string ubr = key.GetValue("UBR")?.ToString() ?? "0";

                info.OsName = productName;
                info.OsBuildNumber = int.TryParse(build, out int buildNumber) ? buildNumber : 0;
                info.OsVersion = string.IsNullOrWhiteSpace(displayVersion)
                    ? $"build {build}.{ubr}"
                    : $"{displayVersion} (build {build}.{ubr})";
                return;
            }
        }
        catch (Exception)
        {
            // Fall through to the runtime-reported version.
        }

        info.OsName = "Windows";
        info.OsVersion = Environment.OSVersion.Version.ToString();
        info.OsBuildNumber = Environment.OSVersion.Version.Build;
    }

    private static string ReadProcessorName()
    {
        try
        {
            using RegistryKey? key = Registry.LocalMachine.OpenSubKey(
                @"HARDWARE\DESCRIPTION\System\CentralProcessor\0");
            string? name = key?.GetValue("ProcessorNameString")?.ToString()?.Trim();
            if (!string.IsNullOrWhiteSpace(name))
            {
                return name;
            }
        }
        catch (Exception)
        {
            // Ignore and fall back below.
        }

        return "Unknown CPU";
    }

    private static string ReadGpuName()
    {
        try
        {
            using RegistryKey? videoKey = Registry.LocalMachine.OpenSubKey(
                @"SYSTEM\CurrentControlSet\Control\Video");
            if (videoKey is null)
            {
                return "Unknown GPU";
            }

            foreach (string subKeyName in videoKey.GetSubKeyNames())
            {
                using RegistryKey? deviceKey = videoKey.OpenSubKey(subKeyName + @"\0000");
                if (deviceKey is null)
                {
                    continue;
                }

                string? description = deviceKey.GetValue("DriverDesc")?.ToString()
                    ?? deviceKey.GetValue("DeviceDescription")?.ToString();
                if (!string.IsNullOrWhiteSpace(description))
                {
                    return description.Trim();
                }
            }
        }
        catch (Exception)
        {
            // Ignore and fall back below.
        }

        return "Unknown GPU";
    }

    private static void ReadDiskInfo(SystemInfo info)
    {
        try
        {
            string localAppData = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
            string? root = Path.GetPathRoot(localAppData);
            if (string.IsNullOrWhiteSpace(root))
            {
                root = @"C:\";
            }

            var drive = new DriveInfo(root);
            info.DiskName = drive.Name;
            info.FreeDiskBytes = drive.AvailableFreeSpace;
        }
        catch (Exception)
        {
            info.DiskName = string.Empty;
            info.FreeDiskBytes = 0;
        }
    }

    // PF_VIRT_FIRMWARE_ENABLED can report false when a hypervisor is already
    // active. A successful WHPX hypervisor capability probe is positive evidence
    // that the Windows hypervisor is available, even in that case.
    internal static (bool VirtualizationSupported, bool WhpxAvailable) ResolveVirtualizationCapabilities(
        bool firmwareEnabled, bool whpxHypervisorPresent)
        => (firmwareEnabled || whpxHypervisorPresent, whpxHypervisorPresent);

    private static bool IsWhpxAvailable()
    {
        try
        {
            int result = Win32.WHvGetCapability(0, out int present, sizeof(int), out uint written);
            return result >= 0 && written >= sizeof(int) && present != 0;
        }
        catch (DllNotFoundException) { return false; }
        catch (EntryPointNotFoundException) { return false; }
        catch (BadImageFormatException) { return false; }
    }

    private static bool IsHyperVAvailable()
    {
        try
        {
            using RegistryKey? vmms = Registry.LocalMachine.OpenSubKey(
                @"SYSTEM\CurrentControlSet\Services\vmms");
            return vmms is not null;
        }
        catch (Exception)
        {
            return false;
        }
    }
}
