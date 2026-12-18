using System;
using System.Collections.Generic;
using System.IO;
using InstagramRuntime.Infrastructure;
using Xunit;

namespace InstagramRuntime.UnitTests;

public sealed class FileLoggerTests
{
    [Fact]
    public void Log_WritesStructuredJsonLine()
    {
        using var temp = new TempDirectory();
        var logger = new FileLogger(temp.Path);

        logger.Information("TestCategory", "hello world");
        logger.Error("TestCategory", "something failed", new InvalidOperationException("boom"));

        string logFile = logger.CurrentLogFile;
        Assert.True(File.Exists(logFile));

        string[] lines = File.ReadAllLines(logFile);
        Assert.Equal(2, lines.Length);
        Assert.Contains("hello world", lines[0]);
        Assert.Contains("TestCategory", lines[0]);
        Assert.Contains("Information", lines[0]);
        Assert.Contains("something failed", lines[1]);
        Assert.Contains("Error", lines[1]);
        Assert.Contains("InvalidOperationException", lines[1]);
    }

    [Fact]
    public void Log_WithProperties_IncludesThemInOutput()
    {
        using var temp = new TempDirectory();
        var logger = new FileLogger(temp.Path);

        logger.Log(
            InstagramRuntime.Core.Enums.LogLevel.Warning,
            "Cat",
            "with props",
            new Dictionary<string, object?> { ["count"] = 42 });

        string content = File.ReadAllText(logger.CurrentLogFile);
        Assert.Contains("with props", content);
        Assert.Contains("42", content);
    }
}
