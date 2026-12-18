using System;
using System.Collections.ObjectModel;
using System.IO;
using System.Threading.Tasks;
using InstagramRuntime.Core.Abstractions;

namespace InstagramRuntime.App.ViewModels;

/// <summary>File sharing: shared folder sync, imports, exports, screenshots.</summary>
public sealed class FileSharingViewModel : ViewModelBase
{
    private readonly ISharedFolderService _sharedFolder;
    private readonly IAdbClient _adb;
    private readonly IAppLogger _logger;

    private string _statusMessage = string.Empty;
    private bool _isBusy;

    public FileSharingViewModel(ISharedFolderService sharedFolder, IAdbClient adb, IAppLogger logger)
    {
        _sharedFolder = sharedFolder ?? throw new ArgumentNullException(nameof(sharedFolder));
        _adb = adb ?? throw new ArgumentNullException(nameof(adb));
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));

        RefreshCommand = new AsyncRelayCommand(async _ => await RefreshAsync(), _ => !IsBusy, ex => StatusMessage = ex.Message);
        SyncToDeviceCommand = new AsyncRelayCommand(async _ => await SyncToDeviceAsync(), _ => !IsBusy, ex => StatusMessage = ex.Message);
        SyncFromDeviceCommand = new AsyncRelayCommand(async _ => await SyncFromDeviceAsync(), _ => !IsBusy, ex => StatusMessage = ex.Message);
        ScreenshotCommand = new AsyncRelayCommand(async _ => await ScreenshotAsync(), _ => !IsBusy, ex => StatusMessage = ex.Message);
    }

    public string SharedFolderPath => _sharedFolder.SharedFolderPath;

    public ObservableCollection<string> Files { get; } = new();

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
            SyncToDeviceCommand.RaiseCanExecuteChanged();
            SyncFromDeviceCommand.RaiseCanExecuteChanged();
            ScreenshotCommand.RaiseCanExecuteChanged();
        }
    }

    public AsyncRelayCommand RefreshCommand { get; }
    public AsyncRelayCommand SyncToDeviceCommand { get; }
    public AsyncRelayCommand SyncFromDeviceCommand { get; }
    public AsyncRelayCommand ScreenshotCommand { get; }

    public async Task RefreshAsync()
    {
        _sharedFolder.EnsureSharedFolderExists();
        Files.Clear();
        foreach (string file in _sharedFolder.ListSharedFiles())
        {
            Files.Add(Path.GetFileName(file));
        }

        StatusMessage = Files.Count == 0
            ? "The shared folder is empty."
            : $"{Files.Count} file(s) in the shared folder.";
        await Task.CompletedTask;
    }

    /// <summary>Pushes user-selected files to the device's shared directory.</summary>
    public async Task ImportFilesAsync(string[] paths)
    {
        if (paths is null || paths.Length == 0)
        {
            return;
        }

        StatusMessage = string.Empty;
        IsBusy = true;
        try
        {
            await _adb.ShellAsync(default, "mkdir", "-p", Windows.SharedFolderService.DeviceSharedDirectory);
            int imported = 0;
            foreach (string path in paths)
            {
                if (!File.Exists(path))
                {
                    continue;
                }

                string remote = Windows.SharedFolderService.DeviceSharedDirectory + "/" + Path.GetFileName(path);
                await _adb.PushAsync(path, remote);
                imported++;
            }

            StatusMessage = $"Imported {imported} file(s) to the device.";
            _logger.Information(nameof(FileSharingViewModel), $"Imported {imported} file(s) via file sharing.");
        }
        catch (Exception ex)
        {
            StatusMessage = "Import failed: " + ex.Message;
            _logger.Error(nameof(FileSharingViewModel), "File import failed.", ex);
        }
        finally
        {
            IsBusy = false;
        }
    }

    private async Task SyncToDeviceAsync()
    {
        StatusMessage = string.Empty;
        IsBusy = true;
        try
        {
            var progress = new Progress<string>(line => StatusMessage = line);
            await _sharedFolder.SyncToDeviceAsync(progress);
            await RefreshAsync();
        }
        catch (Exception ex)
        {
            StatusMessage = "Sync failed: " + ex.Message;
            _logger.Error(nameof(FileSharingViewModel), "Sync to device failed.", ex);
        }
        finally
        {
            IsBusy = false;
        }
    }

    private async Task SyncFromDeviceAsync()
    {
        StatusMessage = string.Empty;
        IsBusy = true;
        try
        {
            var progress = new Progress<string>(line => StatusMessage = line);
            await _sharedFolder.SyncFromDeviceAsync(Windows.SharedFolderService.DeviceSharedDirectory, progress);
            await RefreshAsync();
        }
        catch (Exception ex)
        {
            StatusMessage = "Sync failed: " + ex.Message;
            _logger.Error(nameof(FileSharingViewModel), "Sync from device failed.", ex);
        }
        finally
        {
            IsBusy = false;
        }
    }

    private async Task ScreenshotAsync()
    {
        StatusMessage = string.Empty;
        IsBusy = true;
        try
        {
            byte[] png = await _adb.ScreenshotAsync();
            _sharedFolder.EnsureSharedFolderExists();
            string fileName = "screenshot-" + DateTime.Now.ToString("yyyyMMdd-HHmmss") + ".png";
            string path = Path.Combine(_sharedFolder.SharedFolderPath, fileName);
            await File.WriteAllBytesAsync(path, png);
            StatusMessage = $"Screenshot saved to {path}";
            await RefreshAsync();
        }
        catch (Exception ex)
        {
            StatusMessage = "Screenshot failed: " + ex.Message;
            _logger.Error(nameof(FileSharingViewModel), "Screenshot failed.", ex);
        }
        finally
        {
            IsBusy = false;
        }
    }
}
