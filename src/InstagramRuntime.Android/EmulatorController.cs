using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using InstagramRuntime.Core.Abstractions;
using InstagramRuntime.Core.Enums;
using InstagramRuntime.Core.Exceptions;
using InstagramRuntime.Core.Models;

namespace InstagramRuntime.Android;

/// <summary>
/// Owns the emulator process lifecycle: start, stop, restart, boot
/// verification and unexpected-exit detection. Emulator output is streamed to
/// logs/emulator.log. Shutdown first asks the emulator to exit gracefully
/// (<c>adb emu kill</c>) and only kills the process tree after a grace period.
/// </summary>
public sealed class EmulatorController : IEmulatorController
{
    private static readonly TimeSpan BootTimeout = TimeSpan.FromMinutes(5);
    private static readonly TimeSpan GracefulStopTimeout = TimeSpan.FromSeconds(20);

    private readonly AppSettings _settings;
    private readonly IAdbClient _adb;
    private readonly IAvdManager _avdManager;
    private readonly IAppLogger _logger;

    private readonly object _gate = new();
    private Process? _process;
    private StreamWriter? _logWriter;
    private EmulatorState _state = EmulatorState.Stopped;

    public EmulatorController(AppSettings settings, IAdbClient adb, IAvdManager avdManager, IAppLogger logger)
    {
        _settings = settings ?? throw new ArgumentNullException(nameof(settings));
        _adb = adb ?? throw new ArgumentNullException(nameof(adb));
        _avdManager = avdManager ?? throw new ArgumentNullException(nameof(avdManager));
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));
    }

    public EmulatorState State
    {
        get { lock (_gate) { return _state; } }
    }

    public int? ProcessId
    {
        get { lock (_gate) { return _process?.HasExited == false ? _process.Id : null; } }
    }

    public event EventHandler<EmulatorState>? StateChanged;

    public string EmulatorLogPath => Path.Combine(RuntimePaths.LogsDirectory, "emulator.log");

    public async Task StartAsync(IProgress<string>? progress = null, CancellationToken cancellationToken = default)
    {
        lock (_gate)
        {
            if (_state == EmulatorState.Running || _state == EmulatorState.Starting || _state == EmulatorState.Booting)
            {
                return;
            }
        }

        string emulatorPath = SdkLocator.GetEmulatorPath(_settings.SdkRoot);
        if (!File.Exists(emulatorPath))
        {
            throw new SdkNotFoundException(
                $"emulator.exe was not found at '{emulatorPath}'. Install the Android emulator package first.");
        }

        AvdInfo? avd = _avdManager.Get(_settings.AvdName);
        if (avd is null || !avd.IsValid)
        {
            throw new SdkNotFoundException(
                $"Android virtual device '{_settings.AvdName}' is missing or invalid" +
                (avd?.ValidationProblem is { } problem ? $": {problem}" : ".") +
                " Create it in the Device Manager first.");
        }

        SetState(EmulatorState.Starting);
        progress?.Report($"Starting Android emulator ({_settings.AvdName})...");

        var startInfo = new ProcessStartInfo
        {
            FileName = emulatorPath,
            UseShellExecute = false,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            CreateNoWindow = true
        };

        foreach (string argument in BuildArguments())
        {
            startInfo.ArgumentList.Add(argument);
        }

        startInfo.Environment["ANDROID_AVD_HOME"] = RuntimePaths.AvdHome;
        startInfo.Environment["ANDROID_SDK_ROOT"] = _settings.SdkRoot;
        startInfo.Environment["ANDROID_HOME"] = _settings.SdkRoot;

        Directory.CreateDirectory(RuntimePaths.LogsDirectory);
        var logWriter = new StreamWriter(EmulatorLogPath, append: true) { AutoFlush = true };

        Process process;
        try
        {
            process = new Process { StartInfo = startInfo, EnableRaisingEvents = true };
            process.OutputDataReceived += (_, e) => WriteLog(logWriter, e.Data);
            process.ErrorDataReceived += (_, e) => WriteLog(logWriter, e.Data);
            process.Exited += OnProcessExited;
            process.Start();
            process.BeginOutputReadLine();
            process.BeginErrorReadLine();
        }
        catch (Exception ex)
        {
            logWriter.Dispose();
            SetState(EmulatorState.Error);
            throw new EmulatorStartException($"Failed to launch the emulator process: {ex.Message}", ex);
        }

        lock (_gate)
        {
            _process = process;
            _logWriter = logWriter;
        }

        _logger.Information(nameof(EmulatorController), $"Emulator process started (PID {process.Id}).");
        SetState(EmulatorState.Booting);

        try
        {
            await _adb.WaitForBootAsync(BootTimeout, cancellationToken);
        }
        catch (Exception ex)
        {
            _logger.Error(nameof(EmulatorController), "Emulator failed to boot.", ex);
            await StopInternalAsync();
            SetState(EmulatorState.Error);
            throw new EmulatorStartException(
                $"The emulator did not finish booting. See the emulator log at '{EmulatorLogPath}'. Details: {ex.Message}", ex);
        }

        SetState(EmulatorState.Running);
        _settings.LastKnownEmulatorState = EmulatorState.Running.ToString();
        progress?.Report("Android emulator is running.");
        _logger.Information(nameof(EmulatorController), "Emulator is running.");
    }

    public async Task StopAsync(CancellationToken cancellationToken = default)
    {
        Process? process;
        lock (_gate)
        {
            process = _process;
        }

        if (process is null || process.HasExited)
        {
            SetState(EmulatorState.Stopped);
            return;
        }

        SetState(EmulatorState.Stopping);
        await StopInternalAsync();
        SetState(EmulatorState.Stopped);
    }

    public async Task RestartAsync(IProgress<string>? progress = null, CancellationToken cancellationToken = default)
    {
        await StopAsync(cancellationToken);
        await StartAsync(progress, cancellationToken);
    }

    private async Task StopInternalAsync()
    {
        Process? process;
        lock (_gate)
        {
            process = _process;
            _process = null;
        }

        if (process is null)
        {
            return;
        }

        // Ask the emulator to shut down gracefully first.
        try
        {
            await _adb.ShellAsync(CancellationToken.None, "cmd", "status", "set", "sys.powerctl", "reboot");
        }
        catch
        {
            // The device may already be gone; fall through to process handling.
        }

        try
        {
            await _adb.ShellAsync(CancellationToken.None, "emu", "kill");
        }
        catch
        {
            // adb may be unavailable; fall through to process handling.
        }

        bool exited = await WaitForExitAsync(process, GracefulStopTimeout);
        if (!exited)
        {
            _logger.Warning(nameof(EmulatorController), "Emulator did not exit gracefully; killing the process tree.");
            try
            {
                process.Kill(entireProcessTree: true);
            }
            catch (Exception ex)
            {
                _logger.Error(nameof(EmulatorController), "Failed to kill the emulator process.", ex);
            }

            await WaitForExitAsync(process, TimeSpan.FromSeconds(10));
        }

        lock (_gate)
        {
            _logWriter?.Dispose();
            _logWriter = null;
        }

        process.Dispose();
        _logger.Information(nameof(EmulatorController), "Emulator stopped.");
    }

    private static async Task<bool> WaitForExitAsync(Process process, TimeSpan timeout)
    {
        try
        {
            using var cts = new CancellationTokenSource(timeout);
            await process.WaitForExitAsync(cts.Token);
            return true;
        }
        catch (OperationCanceledException)
        {
            return process.HasExited;
        }
    }

    private void OnProcessExited(object? sender, EventArgs e)
    {
        EmulatorState current = State;
        if (current == EmulatorState.Running || current == EmulatorState.Starting || current == EmulatorState.Booting)
        {
            _logger.Error(nameof(EmulatorController), "The emulator process exited unexpectedly.");
            SetState(EmulatorState.Error);
        }
    }

    private void WriteLog(StreamWriter writer, string? line)
    {
        if (line is null)
        {
            return;
        }

        lock (_gate)
        {
            try
            {
                writer.WriteLine($"[{DateTime.Now:HH:mm:ss}] {line}");
            }
            catch
            {
                // Logging must never break the emulator lifecycle.
            }
        }
    }

    private List<string> BuildArguments()
    {
        var arguments = new List<string>
        {
            "-avd", _settings.AvdName,
            "-gpu", _settings.GpuMode,
            "-accel", "on",
            "-cores", _settings.EmulatorCpuCores.ToString(),
            "-memory", _settings.EmulatorRamMb.ToString(),
            "-no-boot-anim"
        };

        if (_settings.WipeDataOnNextStart)
        {
            arguments.Add("-wipe-data");
        }

        if (_settings.ColdBoot)
        {
            arguments.Add("-no-snapshot-load");
        }

        return arguments;
    }

    private void SetState(EmulatorState state)
    {
        lock (_gate)
        {
            _state = state;
        }

        StateChanged?.Invoke(this, state);
    }
}
