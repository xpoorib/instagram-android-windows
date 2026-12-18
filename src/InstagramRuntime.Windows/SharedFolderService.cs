using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using InstagramRuntime.Android;
using InstagramRuntime.Core.Abstractions;
using InstagramRuntime.Core.Models;

namespace InstagramRuntime.Windows;

/// <summary>
/// Synchronizes a Windows shared folder with the Android device's
/// /sdcard/Pictures/InstagramRuntime directory. Synchronization is explicit
/// (user-triggered) — the application never runs hidden background sync jobs.
/// </summary>
public sealed class SharedFolderService : ISharedFolderService
{
    public const string DeviceSharedDirectory = "/sdcard/Pictures/InstagramRuntime";

    private readonly AppSettings _settings;
    private readonly IAdbClient _adb;
    private readonly IAppLogger _logger;

    public SharedFolderService(AppSettings settings, IAdbClient adb, IAppLogger logger)
    {
        _settings = settings ?? throw new ArgumentNullException(nameof(settings));
        _adb = adb ?? throw new ArgumentNullException(nameof(adb));
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));
    }

    public string SharedFolderPath =>
        string.IsNullOrWhiteSpace(_settings.SharedFolderPath)
            ? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyPictures), "InstagramRuntime")
            : _settings.SharedFolderPath;

    public void EnsureSharedFolderExists()
    {
        Directory.CreateDirectory(SharedFolderPath);
    }

    public IReadOnlyList<string> ListSharedFiles()
    {
        if (!Directory.Exists(SharedFolderPath))
        {
            return Array.Empty<string>();
        }

        return Directory.EnumerateFiles(SharedFolderPath)
            .OrderBy(f => f, StringComparer.OrdinalIgnoreCase)
            .ToList();
    }

    public async Task SyncToDeviceAsync(IProgress<string>? progress = null, CancellationToken cancellationToken = default)
    {
        EnsureSharedFolderExists();
        await _adb.ShellAsync(cancellationToken, "mkdir", "-p", DeviceSharedDirectory);

        IReadOnlyList<string> files = ListSharedFiles();
        if (files.Count == 0)
        {
            progress?.Report("The shared folder is empty; nothing to sync.");
            return;
        }

        foreach (string file in files)
        {
            cancellationToken.ThrowIfCancellationRequested();
            string remotePath = DeviceSharedDirectory + "/" + Path.GetFileName(file);
            progress?.Report($"Pushing {Path.GetFileName(file)}...");
            await _adb.PushAsync(file, remotePath, cancellationToken);
        }

        _logger.Information(nameof(SharedFolderService), $"Synced {files.Count} file(s) to the device.");
        progress?.Report($"Synced {files.Count} file(s) to the device.");
    }

    public async Task SyncFromDeviceAsync(string remoteDirectory, IProgress<string>? progress = null, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(remoteDirectory))
        {
            throw new ArgumentException("Remote directory is required.", nameof(remoteDirectory));
        }

        EnsureSharedFolderExists();
        string listing = await _adb.ShellAsync(cancellationToken, "ls", remoteDirectory);
        string[] names = listing.Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);

        if (names.Length == 0)
        {
            progress?.Report("No files found in the remote directory.");
            return;
        }

        foreach (string name in names)
        {
            cancellationToken.ThrowIfCancellationRequested();
            string remotePath = remoteDirectory.TrimEnd('/') + "/" + name;
            string localPath = Path.Combine(SharedFolderPath, name);
            progress?.Report($"Pulling {name}...");
            await _adb.PullAsync(remotePath, localPath, cancellationToken);
        }

        _logger.Information(nameof(SharedFolderService), $"Pulled {names.Length} file(s) from '{remoteDirectory}'.");
        progress?.Report($"Pulled {names.Length} file(s) from '{remoteDirectory}'.");
    }
}
