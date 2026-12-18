using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using InstagramRuntime.Core.Abstractions;
using InstagramRuntime.Core.Enums;
using InstagramRuntime.Core.Models;
using InstagramRuntime.Infrastructure;

namespace InstagramRuntime.UnitTests;

/// <summary>Logger that records entries instead of writing them.</summary>
internal sealed class FakeLogger : IAppLogger
{
    public List<(LogLevel Level, string Category, string Message)> Entries { get; } = new();

    public void Log(LogLevel level, string category, string message, IReadOnlyDictionary<string, object?>? properties = null)
        => Entries.Add((level, category, message));

    public void Trace(string category, string message) => Log(LogLevel.Trace, category, message);
    public void Debug(string category, string message) => Log(LogLevel.Debug, category, message);
    public void Information(string category, string message) => Log(LogLevel.Information, category, message);
    public void Warning(string category, string message, Exception? exception = null) => Log(LogLevel.Warning, category, message);
    public void Error(string category, string message, Exception? exception = null) => Log(LogLevel.Error, category, message);
}

/// <summary>Configurable system info provider.</summary>
internal sealed class FakeSystemInfoProvider : ISystemInfoProvider
{
    public SystemInfo Info { get; set; } = new();

    public SystemInfo GetSystemInfo() => Info;
}

/// <summary>Adb client with scripted package/device state.</summary>
internal sealed class FakeAdbClient : IAdbClient
{
    public HashSet<string> InstalledPackages { get; } = new(StringComparer.Ordinal);
    public List<AdbDevice> Devices { get; set; } = new();
    public List<string> InstalledApks { get; } = new();
    public List<(string Action, string Uri)> StartedActivities { get; } = new();
    public List<string> LaunchedPackages { get; } = new();

    public Task<IReadOnlyList<AdbDevice>> GetDevicesAsync(CancellationToken cancellationToken = default)
        => Task.FromResult<IReadOnlyList<AdbDevice>>(Devices);

    public Task<string> ShellAsync(CancellationToken cancellationToken = default, params string[] arguments)
        => Task.FromResult(string.Empty);

    public Task WaitForBootAsync(TimeSpan timeout, CancellationToken cancellationToken = default)
        => Task.CompletedTask;

    public Task<bool> IsPackageInstalledAsync(string packageName, CancellationToken cancellationToken = default)
        => Task.FromResult(InstalledPackages.Contains(packageName));

    public Task InstallApkAsync(string apkPath, CancellationToken cancellationToken = default)
    {
        InstalledApks.Add(apkPath);
        return Task.CompletedTask;
    }

    public Task PushAsync(string localPath, string remotePath, CancellationToken cancellationToken = default)
        => Task.CompletedTask;

    public Task PullAsync(string remotePath, string localPath, CancellationToken cancellationToken = default)
        => Task.CompletedTask;

    public Task<byte[]> ScreenshotAsync(CancellationToken cancellationToken = default)
        => Task.FromResult(new byte[] { 1, 2, 3 });

    public Task LaunchAppAsync(string packageName, CancellationToken cancellationToken = default)
    {
        LaunchedPackages.Add(packageName);
        return Task.CompletedTask;
    }

    public Task StartActivityAsync(string action, string dataUri, CancellationToken cancellationToken = default)
    {
        StartedActivities.Add((action, dataUri));
        return Task.CompletedTask;
    }
}

/// <summary>SDK manager with scripted component presence.</summary>
internal sealed class FakeSdkManager : ISdkManager
{
    public bool CommandLineTools { get; set; } = true;
    public bool PlatformTools { get; set; } = true;
    public bool Emulator { get; set; } = true;
    public HashSet<string> Packages { get; } = new(StringComparer.Ordinal);

    public bool HasCommandLineTools => CommandLineTools;
    public bool HasPlatformTools => PlatformTools;
    public bool HasEmulator => Emulator;
    public bool IsInstalled(string packagePath) => Packages.Contains(packagePath);

    public Task InstallCommandLineToolsAsync(IProgress<string>? progress = null, CancellationToken cancellationToken = default)
        => Task.CompletedTask;

    public Task InstallPackagesAsync(IEnumerable<string> packagePaths, IProgress<string>? progress = null, CancellationToken cancellationToken = default)
        => Task.CompletedTask;

    public Task AcceptLicensesAsync(CancellationToken cancellationToken = default)
        => Task.CompletedTask;

    public Task<IReadOnlyList<string>> GetInstalledPackagesAsync(CancellationToken cancellationToken = default)
        => Task.FromResult<IReadOnlyList<string>>(new List<string>(Packages));
}

/// <summary>AVD manager with a single scripted AVD.</summary>
internal sealed class FakeAvdManager : IAvdManager
{
    public AvdInfo? Avd { get; set; }
    public string AvdHome => Path.Combine(Path.GetTempPath(), "fake-avd-home");

    public Task CreateAsync(string name, string systemImage, string deviceProfile, AvdHardwareProfile hardware, IProgress<string>? progress = null, CancellationToken cancellationToken = default)
        => Task.CompletedTask;

    public IReadOnlyList<AvdInfo> List() => Avd is null ? Array.Empty<AvdInfo>() : new[] { Avd };

    public AvdInfo? Get(string name) => Avd;

    public void ApplyHardwareProfile(string name, AvdHardwareProfile hardware) { }

    public void Delete(string name) { }
}

/// <summary>Emulator controller stub.</summary>
internal sealed class FakeEmulatorController : IEmulatorController
{
    public EmulatorState State { get; set; } = EmulatorState.Stopped;
    public int? ProcessId => null;
    public event EventHandler<EmulatorState>? StateChanged;

    public Task StartAsync(IProgress<string>? progress = null, CancellationToken cancellationToken = default)
    {
        State = EmulatorState.Running;
        StateChanged?.Invoke(this, State);
        return Task.CompletedTask;
    }

    public Task StopAsync(CancellationToken cancellationToken = default)
    {
        State = EmulatorState.Stopped;
        StateChanged?.Invoke(this, State);
        return Task.CompletedTask;
    }

    public Task RestartAsync(IProgress<string>? progress = null, CancellationToken cancellationToken = default)
        => StopAsync(cancellationToken);
}

/// <summary>Scripted process handle for ProcessRunner tests.</summary>
internal sealed class FakeProcessHandle : IProcessHandle
{
    private readonly TaskCompletionSource _exited = new(TaskCreationOptions.RunContinuationsAsynchronously);
    private readonly int _exitCode;
    private readonly MemoryStream _stdout = new();
    private readonly MemoryStream _stderr = new();
    private readonly MemoryStream _stdin = new();

    public FakeProcessHandle(string stdout, string stderr, int exitCode, bool exitImmediately = true)
    {
        Write(_stdout, stdout);
        Write(_stderr, stderr);
        _exitCode = exitCode;
        if (exitImmediately)
        {
            _exited.TrySetResult();
        }
    }

    public bool WasKilled { get; private set; }
    public string WrittenStdin => Encoding.UTF8.GetString(_stdin.ToArray());

    public bool HasExited => _exited.Task.IsCompleted;
    public int ExitCode => _exitCode;
    public StreamReader StandardOutput => new(_stdout, Encoding.UTF8, leaveOpen: true);
    public StreamReader StandardError => new(_stderr, Encoding.UTF8, leaveOpen: true);
    public StreamWriter StandardInput => new(_stdin, new UTF8Encoding(false), leaveOpen: true);

    public Task WaitForExitAsync(CancellationToken cancellationToken) => _exited.Task.WaitAsync(cancellationToken);

    public void Kill(bool entireProcessTree)
    {
        WasKilled = true;
        _exited.TrySetResult();
    }

    public void Dispose() { }

    private static void Write(MemoryStream stream, string text)
    {
        byte[] bytes = Encoding.UTF8.GetBytes(text);
        stream.Write(bytes, 0, bytes.Length);
        stream.Position = 0;
    }
}

/// <summary>Temporary directory that cleans itself up.</summary>
internal sealed class TempDirectory : IDisposable
{
    public string Path { get; }

    public TempDirectory()
    {
        Path = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "irg-tests-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(Path);
    }

    public void Dispose()
    {
        try
        {
            Directory.Delete(Path, recursive: true);
        }
        catch
        {
            // Best effort cleanup only.
        }
    }
}
