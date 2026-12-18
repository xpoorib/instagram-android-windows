using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Text.Json;
using InstagramRuntime.Core.Abstractions;
using InstagramRuntime.Core.Enums;

namespace InstagramRuntime.Infrastructure;

/// <summary>
/// Structured JSON-lines file logger with size-based rotation.
/// Each line is a JSON object: timestamp, level, category, message, properties.
/// </summary>
public sealed class FileLogger : IAppLogger
{
    private const long MaxFileBytes = 5L * 1024 * 1024;
    private const int MaxRotatedFiles = 5;

    private readonly string _logDirectory;
    private readonly object _gate = new();
    private readonly bool _writeToConsole;

    public FileLogger(string logDirectory, bool writeToConsole = false)
    {
        _logDirectory = logDirectory ?? throw new ArgumentNullException(nameof(logDirectory));
        _writeToConsole = writeToConsole;
        Directory.CreateDirectory(_logDirectory);
    }

    public string CurrentLogFile => Path.Combine(_logDirectory, "app-" + DateTime.Now.ToString("yyyyMMdd") + ".log");

    public void Log(LogLevel level, string category, string message, IReadOnlyDictionary<string, object?>? properties = null)
    {
        var entry = new
        {
            timestamp = DateTimeOffset.Now.ToString("o"),
            level = level.ToString(),
            category = category ?? string.Empty,
            message = message ?? string.Empty,
            properties = properties
        };

        string line;
        try
        {
            line = JsonSerializer.Serialize(entry);
        }
        catch (Exception)
        {
            // Never let logging crash the application.
            line = "{\"timestamp\":\"" + DateTimeOffset.Now.ToString("o") + "\",\"level\":\"" + level + "\",\"category\":\"" + (category ?? string.Empty) + "\",\"message\":\"[unserializable log entry]\"}";
        }

        lock (_gate)
        {
            try
            {
                RotateIfNeeded();
                File.AppendAllText(CurrentLogFile, line + Environment.NewLine, Encoding.UTF8);
            }
            catch (Exception)
            {
                // Logging must never crash the host application.
            }
        }

        if (_writeToConsole)
        {
            Console.WriteLine($"[{DateTime.Now:HH:mm:ss}] [{level}] {category}: {message}");
        }
    }

    public void Trace(string category, string message) => Log(LogLevel.Trace, category, message);
    public void Debug(string category, string message) => Log(LogLevel.Debug, category, message);
    public void Information(string category, string message) => Log(LogLevel.Information, category, message);
    public void Warning(string category, string message, Exception? exception = null)
    {
        if (exception is null)
        {
            Log(LogLevel.Warning, category, message);
            return;
        }

        var properties = new Dictionary<string, object?>
        {
            ["exceptionType"] = exception.GetType().FullName,
            ["exceptionMessage"] = exception.Message,
            ["stackTrace"] = exception.StackTrace
        };
        Log(LogLevel.Warning, category, message, properties);
    }

    public void Error(string category, string message, Exception? exception = null)
    {
        var properties = new Dictionary<string, object?>();
        if (exception is not null)
        {
            properties["exceptionType"] = exception.GetType().FullName;
            properties["exceptionMessage"] = exception.Message;
            properties["stackTrace"] = exception.StackTrace;
        }

        Log(LogLevel.Error, category, message, properties.Count > 0 ? properties : null);
    }

    private void RotateIfNeeded()
    {
        string file = CurrentLogFile;
        var info = new FileInfo(file);
        if (!info.Exists || info.Length < MaxFileBytes)
        {
            return;
        }

        // Shift rotated files: .4 -> .5 (deleted), .3 -> .4, ..., current -> .1
        for (int i = MaxRotatedFiles - 1; i >= 1; i--)
        {
            string source = file + "." + i;
            string target = file + "." + (i + 1);
            if (File.Exists(source))
            {
                File.Move(source, target, overwrite: true);
            }
        }

        File.Move(file, file + ".1", overwrite: true);
    }
}
