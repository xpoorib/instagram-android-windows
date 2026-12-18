using System;
using System.Diagnostics;
using InstagramRuntime.Core.Abstractions;
using InstagramRuntime.Core.Models;

namespace InstagramRuntime.Windows;

/// <summary>
/// Real-time telemetry: system CPU via GetSystemTimes deltas, system RAM via
/// GlobalMemoryStatusEx, and emulator CPU/RAM from the emulator process.
/// All values are sampled between calls, so the first snapshot reports 0% CPU.
/// </summary>
public sealed class PerformanceMonitor : IPerformanceMonitor
{
    private readonly IEmulatorController _emulator;

    private long _lastIdle;
    private long _lastKernel;
    private long _lastUser;
    private bool _hasSystemSample;

    private int? _trackedProcessId;
    private TimeSpan _lastProcessTime;
    private DateTime _lastProcessSample;
    private bool _hasProcessSample;

    public PerformanceMonitor(IEmulatorController emulator)
    {
        _emulator = emulator ?? throw new ArgumentNullException(nameof(emulator));
    }

    public PerformanceSnapshot GetSnapshot()
    {
        var snapshot = new PerformanceSnapshot();

        snapshot.SystemCpuPercent = SampleSystemCpu();

        if (Win32.TryGetMemory(out long total, out long available))
        {
            snapshot.SystemTotalRamBytes = total;
            snapshot.SystemUsedRamBytes = Math.Max(0, total - available);
        }

        SampleEmulatorProcess(snapshot);
        return snapshot;
    }

    private double SampleSystemCpu()
    {
        if (!Win32.GetSystemTimes(out Win32.FileTime idle, out Win32.FileTime kernel, out Win32.FileTime user))
        {
            return 0.0;
        }

        long idleNow = idle.ToInt64();
        long kernelNow = kernel.ToInt64();
        long userNow = user.ToInt64();

        if (!_hasSystemSample)
        {
            _lastIdle = idleNow;
            _lastKernel = kernelNow;
            _lastUser = userNow;
            _hasSystemSample = true;
            return 0.0;
        }

        long idleDelta = idleNow - _lastIdle;
        long kernelDelta = kernelNow - _lastKernel;
        long userDelta = userNow - _lastUser;

        _lastIdle = idleNow;
        _lastKernel = kernelNow;
        _lastUser = userNow;

        long totalDelta = kernelDelta + userDelta;
        if (totalDelta <= 0)
        {
            return 0.0;
        }

        double busy = (totalDelta - idleDelta) * 100.0 / totalDelta;
        return Math.Clamp(busy, 0.0, 100.0);
    }

    private void SampleEmulatorProcess(PerformanceSnapshot snapshot)
    {
        int? processId = _emulator.ProcessId;
        if (processId is null)
        {
            _trackedProcessId = null;
            _hasProcessSample = false;
            return;
        }

        try
        {
            using Process process = Process.GetProcessById(processId.Value);
            snapshot.EmulatorWorkingSetBytes = process.WorkingSet64;

            TimeSpan cpuTime = process.TotalProcessorTime;
            DateTime now = DateTime.UtcNow;

            if (_trackedProcessId == processId.Value && _hasProcessSample)
            {
                double elapsedSeconds = (now - _lastProcessSample).TotalSeconds;
                double cpuSeconds = (cpuTime - _lastProcessTime).TotalSeconds;
                if (elapsedSeconds > 0)
                {
                    double percent = cpuSeconds * 100.0 / elapsedSeconds / Math.Max(1, Environment.ProcessorCount);
                    snapshot.EmulatorCpuPercent = Math.Clamp(percent, 0.0, 100.0);
                }
            }

            _trackedProcessId = processId.Value;
            _lastProcessTime = cpuTime;
            _lastProcessSample = now;
            _hasProcessSample = true;
        }
        catch (Exception)
        {
            // The emulator process may have exited between the checks; report zeros.
            _hasProcessSample = false;
        }
    }
}
