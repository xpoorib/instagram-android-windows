using System;
using System.Runtime.InteropServices;

namespace InstagramRuntime.Windows;

/// <summary>Shared Win32 interop helpers for the Windows integration layer.</summary>
internal static class Win32
{
    /// <summary>PF_VIRT_FIRMWARE_ENABLED (winnt.h).</summary>
    public const uint PfVirtualizationAvailable = 21;

    // WHvCapabilityCodeHypervisorPresent = 0; WHV_CAPABILITY.HypervisorPresent is a BOOL.
    [DllImport("WinHvPlatform.dll", ExactSpelling = true)]
    public static extern int WHvGetCapability(int capabilityCode, out int capabilityBuffer,
        uint capabilityBufferSize, out uint writtenSize);

    [DllImport("kernel32.dll", SetLastError = true)]
    public static extern bool IsProcessorFeaturePresent(uint processorFeature);

    [DllImport("kernel32.dll", SetLastError = true)]
    public static extern bool GlobalMemoryStatusEx([In] ref MemoryStatusEx lpBuffer);

    [DllImport("kernel32.dll", SetLastError = true)]
    public static extern bool GetSystemTimes(out FileTime lpIdleTime, out FileTime lpKernelTime, out FileTime lpUserTime);

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Auto)]
    public struct MemoryStatusEx
    {
        public uint dwLength;
        public uint dwMemoryLoad;
        public ulong ullTotalPhys;
        public ulong ullAvailPhys;
        public ulong ullTotalPageFile;
        public ulong ullAvailPageFile;
        public ulong ullTotalVirtual;
        public ulong ullAvailVirtual;
        public ulong ullAvailExtendedVirtual;
    }

    [StructLayout(LayoutKind.Sequential)]
    public struct FileTime
    {
        public uint dwLowDateTime;
        public uint dwHighDateTime;

        public long ToInt64() => ((long)dwHighDateTime << 32) | dwLowDateTime;
    }

    /// <summary>Reads total/available physical memory via GlobalMemoryStatusEx.</summary>
    public static bool TryGetMemory(out long totalBytes, out long availableBytes)
    {
        var status = new MemoryStatusEx
        {
            dwLength = (uint)Marshal.SizeOf<MemoryStatusEx>()
        };

        if (GlobalMemoryStatusEx(ref status))
        {
            totalBytes = (long)status.ullTotalPhys;
            availableBytes = (long)status.ullAvailPhys;
            return true;
        }

        totalBytes = 0;
        availableBytes = 0;
        return false;
    }
}
