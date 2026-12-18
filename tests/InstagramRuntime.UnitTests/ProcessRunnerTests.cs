using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Threading.Tasks;
using InstagramRuntime.Core.Models;
using InstagramRuntime.Infrastructure;
using Xunit;

namespace InstagramRuntime.UnitTests;

public sealed class ProcessRunnerTests
{
    [Fact]
    public async Task RunAsync_RealDotnetVersion_Succeeds()
    {
        var runner = new ProcessRunner(new FakeLogger());

        ProcessResult result = await runner.RunAsync(
            "dotnet",
            new[] { "--version" },
            new ProcessRunOptions { Timeout = TimeSpan.FromSeconds(60) });

        Assert.True(result.Succeeded);
        Assert.False(string.IsNullOrWhiteSpace(result.StandardOutput));
        Assert.Contains(".", result.StandardOutput);
    }

    [Fact]
    public async Task RunAsync_NonexistentExecutable_Throws()
    {
        var runner = new ProcessRunner(new FakeLogger());

        await Assert.ThrowsAnyAsync<Exception>(() =>
            runner.RunAsync(
                "instagram-runtime-definitely-not-a-real-executable-xyz",
                Array.Empty<string>(),
                new ProcessRunOptions { Timeout = TimeSpan.FromSeconds(10) }));
    }

    [Fact]
    public async Task RunAsync_Timeout_KillsProcessAndReportsTimedOut()
    {
        var handle = new FakeProcessHandle(string.Empty, string.Empty, exitCode: 0, exitImmediately: false);
        var runner = new ProcessRunner(new FakeLogger(), _ => handle);

        ProcessResult result = await runner.RunAsync(
            "fake.exe",
            Array.Empty<string>(),
            new ProcessRunOptions { Timeout = TimeSpan.FromMilliseconds(100) });

        Assert.True(result.TimedOut);
        Assert.True(handle.WasKilled);
    }

    [Fact]
    public async Task RunAsync_CapturesOutputAndExitCode()
    {
        var handle = new FakeProcessHandle("out-line\n", "err-line\n", exitCode: 3);
        var runner = new ProcessRunner(new FakeLogger(), _ => handle);

        ProcessResult result = await runner.RunAsync("fake.exe", Array.Empty<string>());

        Assert.Equal(3, result.ExitCode);
        Assert.Contains("out-line", result.StandardOutput);
        Assert.Contains("err-line", result.StandardError);
        Assert.False(result.Succeeded);
    }

    [Fact]
    public async Task RunAsync_WritesStandardInput()
    {
        var handle = new FakeProcessHandle(string.Empty, string.Empty, exitCode: 0);
        var runner = new ProcessRunner(new FakeLogger(), _ => handle);

        await runner.RunAsync(
            "fake.exe",
            Array.Empty<string>(),
            new ProcessRunOptions { StandardInput = "y\ny\n" });

        Assert.Equal("y\ny\n", handle.WrittenStdin);
    }

    [Fact]
    public async Task RunStreamingAsync_StreamsLines()
    {
        var handle = new FakeProcessHandle("first\nsecond\n", string.Empty, exitCode: 0);
        var runner = new ProcessRunner(new FakeLogger(), _ => handle);
        var lines = new List<string>();

        ProcessResult result = await runner.RunStreamingAsync(
            "fake.exe",
            Array.Empty<string>(),
            lines.Add);

        Assert.True(result.Succeeded);
        Assert.Equal(new[] { "first", "second" }, lines);
    }
}
