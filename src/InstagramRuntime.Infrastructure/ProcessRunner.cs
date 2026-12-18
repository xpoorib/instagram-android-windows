using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using InstagramRuntime.Core.Abstractions;
using InstagramRuntime.Core.Models;

namespace InstagramRuntime.Infrastructure;

/// <summary>Minimal surface of a running process, abstracted for testability.</summary>
internal interface IProcessHandle : IDisposable
{
    bool HasExited { get; }
    int ExitCode { get; }
    StreamReader StandardOutput { get; }
    StreamReader StandardError { get; }
    StreamWriter StandardInput { get; }
    Task WaitForExitAsync(CancellationToken cancellationToken);
    void Kill(bool entireProcessTree);
}

/// <summary><see cref="IProcessHandle"/> backed by a real <see cref="Process"/>.</summary>
internal sealed class SystemProcessHandle : IProcessHandle
{
    private readonly Process _process;

    public SystemProcessHandle(Process process) => _process = process;

    public bool HasExited => _process.HasExited;
    public int ExitCode => _process.ExitCode;
    public StreamReader StandardOutput => _process.StandardOutput;
    public StreamReader StandardError => _process.StandardError;
    public StreamWriter StandardInput => _process.StandardInput;

    public Task WaitForExitAsync(CancellationToken cancellationToken) => _process.WaitForExitAsync(cancellationToken);

    public void Kill(bool entireProcessTree) => _process.Kill(entireProcessTree);

    public void Dispose() => _process.Dispose();
}

/// <summary>
/// Executes short-lived external processes (sdkmanager, avdmanager, adb, ...)
/// with redirected output, optional stdin input, environment variables and
/// hard timeouts. On timeout the whole process tree is killed.
/// </summary>
public sealed class ProcessRunner : IProcessRunner
{
    private readonly IAppLogger _logger;
    private readonly Func<ProcessStartInfo, IProcessHandle> _startProcess;

    public ProcessRunner(IAppLogger logger)
        : this(logger, DefaultStart)
    {
    }

    internal ProcessRunner(IAppLogger logger, Func<ProcessStartInfo, IProcessHandle> startProcess)
    {
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));
        _startProcess = startProcess ?? throw new ArgumentNullException(nameof(startProcess));
    }

    private static IProcessHandle DefaultStart(ProcessStartInfo startInfo)
    {
        var process = new Process { StartInfo = startInfo };
        process.Start();
        return new SystemProcessHandle(process);
    }

    public async Task<ProcessResult> RunAsync(
        string fileName,
        IReadOnlyList<string> arguments,
        ProcessRunOptions? options = null,
        CancellationToken cancellationToken = default)
    {
        (int exitCode, bool timedOut, string stdout, string stderr) =
            await RunCoreAsync(fileName, arguments, options, cancellationToken, onLine: null);

        return new ProcessResult
        {
            ExitCode = exitCode,
            StandardOutput = stdout,
            StandardError = stderr,
            TimedOut = timedOut
        };
    }

    public async Task<ProcessResult> RunStreamingAsync(
        string fileName,
        IReadOnlyList<string> arguments,
        Action<string> onLine,
        ProcessRunOptions? options = null,
        CancellationToken cancellationToken = default)
    {
        if (onLine is null) throw new ArgumentNullException(nameof(onLine));

        (int exitCode, bool timedOut, string stdout, string stderr) =
            await RunCoreAsync(fileName, arguments, options, cancellationToken, onLine);

        return new ProcessResult
        {
            ExitCode = exitCode,
            StandardOutput = stdout,
            StandardError = stderr,
            TimedOut = timedOut
        };
    }

    private async Task<(int ExitCode, bool TimedOut, string Stdout, string Stderr)> RunCoreAsync(
        string fileName,
        IReadOnlyList<string> arguments,
        ProcessRunOptions? options,
        CancellationToken cancellationToken,
        Action<string>? onLine)
    {
        if (string.IsNullOrWhiteSpace(fileName)) throw new ArgumentException("File name is required.", nameof(fileName));
        if (arguments is null) throw new ArgumentNullException(nameof(arguments));

        options ??= new ProcessRunOptions();

        var startInfo = new ProcessStartInfo
        {
            FileName = fileName,
            UseShellExecute = false,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            RedirectStandardInput = true,
            CreateNoWindow = true,
            StandardOutputEncoding = Encoding.UTF8,
            StandardErrorEncoding = Encoding.UTF8
        };

        foreach (string argument in arguments)
        {
            startInfo.ArgumentList.Add(argument);
        }

        if (!string.IsNullOrEmpty(options.WorkingDirectory))
        {
            startInfo.WorkingDirectory = options.WorkingDirectory;
        }

        if (options.EnvironmentVariables is not null)
        {
            foreach (KeyValuePair<string, string> pair in options.EnvironmentVariables)
            {
                startInfo.Environment[pair.Key] = pair.Value;
            }
        }

        _logger.Debug(nameof(ProcessRunner), $"Starting process '{fileName}' with {arguments.Count} argument(s).");

        using IProcessHandle handle = _startProcess(startInfo);

        // Feed stdin (e.g. "y" answers for sdkmanager --licenses) then close it
        // so the child observes EOF after the scripted input.
        try
        {
            StreamWriter stdin = handle.StandardInput;
            if (options.StandardInput is not null)
            {
                await stdin.WriteAsync(options.StandardInput);
                await stdin.FlushAsync();
            }

            stdin.Close();
        }
        catch (Exception ex)
        {
            _logger.Debug(nameof(ProcessRunner), $"Failed to write standard input for '{fileName}': {ex.Message}");
        }

        Task<string> stdoutTask = handle.StandardOutput.ReadToEndAsync();
        Task<string> stderrTask = handle.StandardError.ReadToEndAsync();

        bool timedOut = false;
        using var timeoutCts = new CancellationTokenSource();
        if (options.Timeout.HasValue)
        {
            timeoutCts.CancelAfter(options.Timeout.Value);
        }

        using var linkedCts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken, timeoutCts.Token);
        try
        {
            await handle.WaitForExitAsync(linkedCts.Token);
        }
        catch (OperationCanceledException) when (timeoutCts.IsCancellationRequested && !cancellationToken.IsCancellationRequested)
        {
            timedOut = true;
            try
            {
                handle.Kill(entireProcessTree: true);
            }
            catch (Exception ex)
            {
                _logger.Warning(nameof(ProcessRunner), $"Failed to kill timed-out process '{fileName}'.", ex);
            }

            await handle.WaitForExitAsync(CancellationToken.None);
        }

        string stdout = await stdoutTask;
        string stderr = await stderrTask;

        if (onLine is not null)
        {
            foreach (string line in stdout.Split('\n'))
            {
                string trimmed = line.TrimEnd('\r');
                if (trimmed.Length > 0)
                {
                    onLine(trimmed);
                }
            }
        }

        int exitCode = handle.HasExited ? handle.ExitCode : -1;
        _logger.Debug(nameof(ProcessRunner), $"Process '{fileName}' exited with code {exitCode} (timedOut={timedOut}).");
        return (exitCode, timedOut, stdout, stderr);
    }
}
