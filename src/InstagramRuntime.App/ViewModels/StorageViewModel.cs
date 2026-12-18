using System;
using System.IO;
using System.Threading.Tasks;
using InstagramRuntime.Android;
using InstagramRuntime.Core.Abstractions;
using InstagramRuntime.Core.Models;

namespace InstagramRuntime.App.ViewModels;

/// <summary>Storage overview: SDK/AVD sizes, free disk, cache clearing.</summary>
public sealed class StorageViewModel : ViewModelBase
{
    private readonly AppSettings _settings;
    private readonly IAdbClient _adb;
    private readonly IAppLogger _logger;

    private string _sdkSizeText = "-";
    private string _avdSizeText = "-";
    private string _freeDiskText = "-";
    private string _statusMessage = string.Empty;
    private bool _isBusy;

    public StorageViewModel(AppSettings settings, IAdbClient adb, IAppLogger logger)
    {
        _settings = settings ?? throw new ArgumentNullException(nameof(settings));
        _adb = adb ?? throw new ArgumentNullException(nameof(adb));
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));

        RefreshCommand = new AsyncRelayCommand(async _ => await RefreshAsync(), _ => !IsBusy, ex => StatusMessage = ex.Message);
        ClearCacheCommand = new AsyncRelayCommand(ClearCacheAsync, _ => !IsBusy, ex => StatusMessage = ex.Message);
    }

    public string SdkSizeText { get => _sdkSizeText; private set => SetProperty(ref _sdkSizeText, value); }
    public string AvdSizeText { get => _avdSizeText; private set => SetProperty(ref _avdSizeText, value); }
    public string FreeDiskText { get => _freeDiskText; private set => SetProperty(ref _freeDiskText, value); }

    public string StatusMessage
    {
        get => _statusMessage;
        private set => SetProperty(ref _statusMessage, value);
    }

    public bool IsBusy
    {
        get => _isBusy;
        private set
        {
            SetProperty(ref _isBusy, value);
            RefreshCommand.RaiseCanExecuteChanged();
            ClearCacheCommand.RaiseCanExecuteChanged();
        }
    }

    public AsyncRelayCommand RefreshCommand { get; }
    public AsyncRelayCommand ClearCacheCommand { get; }

    public async Task RefreshAsync()
    {
        SdkSizeText = FormatSize(GetDirectorySize(_settings.SdkRoot));
        AvdSizeText = FormatSize(GetDirectorySize(RuntimePaths.AvdHome));

        try
        {
            string localAppData = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
            string? root = Path.GetPathRoot(localAppData);
            if (!string.IsNullOrWhiteSpace(root))
            {
                FreeDiskText = FormatSize(new DriveInfo(root).AvailableFreeSpace) + " free on " + root;
            }
        }
        catch (Exception ex)
        {
            _logger.Debug(nameof(StorageViewModel), "Free disk query failed: " + ex.Message);
        }

        StatusMessage = "Storage information refreshed.";
        await Task.CompletedTask;
    }

    private async Task ClearCacheAsync(object? parameter)
    {
        StatusMessage = string.Empty;
        IsBusy = true;
        try
        {
            StatusMessage = "Clearing Android app caches...";
            await _adb.ShellAsync(default, "pm", "trim-caches", "1024M");
            StatusMessage = "App caches cleared.";
        }
        catch (Exception ex)
        {
            StatusMessage = "Cache clearing is not supported on this Android version: " + ex.Message;
            _logger.Warning(nameof(StorageViewModel), "Cache clearing failed.", ex);
        }
        finally
        {
            IsBusy = false;
        }
    }

    internal static long GetDirectorySize(string path)
    {
        if (string.IsNullOrWhiteSpace(path) || !Directory.Exists(path))
        {
            return 0;
        }

        long total = 0;
        try
        {
            foreach (string file in Directory.EnumerateFiles(path, "*", SearchOption.AllDirectories))
            {
                try
                {
                    total += new FileInfo(file).Length;
                }
                catch (IOException)
                {
                    // Skip files that disappear mid-scan.
                }
            }
        }
        catch (Exception)
        {
            // Return what we have.
        }

        return total;
    }

    internal static string FormatSize(long bytes)
    {
        if (bytes >= 1024L * 1024 * 1024)
        {
            return (bytes / (1024.0 * 1024 * 1024)).ToString("0.00") + " GB";
        }

        if (bytes >= 1024L * 1024)
        {
            return (bytes / (1024.0 * 1024)).ToString("0.0") + " MB";
        }

        if (bytes >= 1024)
        {
            return (bytes / 1024.0).ToString("0") + " KB";
        }

        return bytes + " bytes";
    }
}
