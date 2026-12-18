using System;
using System.Collections.ObjectModel;
using System.Threading.Tasks;
using System.Windows;
using InstagramRuntime.Core.Abstractions;
using InstagramRuntime.Core.Enums;
using InstagramRuntime.Core.Models;

namespace InstagramRuntime.App.ViewModels;

/// <summary>Android Device Manager: AVD list, create/delete, hardware profile, lifecycle.</summary>
public sealed class DeviceManagerViewModel : ViewModelBase
{
    private readonly AppSettings _settings;
    private readonly IConfigStore _configStore;
    private readonly IAvdManager _avdManager;
    private readonly IEmulatorController _emulator;
    private readonly IAppLogger _logger;

    private AvdInfo? _selectedAvd;
    private string _newAvdName = string.Empty;
    private string _errorMessage = string.Empty;
    private string _statusMessage = string.Empty;
    private bool _isBusy;
    private int _ramMb;
    private int _cpuCores;
    private int _screenWidth;
    private int _screenHeight;
    private int _screenDpi;
    private string _gpuMode = "angle_indirect";

    public DeviceManagerViewModel(
        AppSettings settings,
        IConfigStore configStore,
        IAvdManager avdManager,
        IEmulatorController emulator,
        IAppLogger logger)
    {
        _settings = settings ?? throw new ArgumentNullException(nameof(settings));
        _configStore = configStore ?? throw new ArgumentNullException(nameof(configStore));
        _avdManager = avdManager ?? throw new ArgumentNullException(nameof(avdManager));
        _emulator = emulator ?? throw new ArgumentNullException(nameof(emulator));
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));

        _ramMb = _settings.EmulatorRamMb;
        _cpuCores = _settings.EmulatorCpuCores;
        _screenWidth = _settings.ScreenWidth;
        _screenHeight = _settings.ScreenHeight;
        _screenDpi = _settings.ScreenDpi;
        _gpuMode = _settings.GpuMode;

        RefreshCommand = new AsyncRelayCommand(async _ => await RefreshAsync(), _ => !IsBusy, ex => ErrorMessage = ex.Message);
        CreateCommand = new AsyncRelayCommand(CreateAsync, _ => !IsBusy && !string.IsNullOrWhiteSpace(NewAvdName), ex => ErrorMessage = ex.Message);
        DeleteCommand = new AsyncRelayCommand(DeleteAsync, _ => !IsBusy && SelectedAvd is not null, ex => ErrorMessage = ex.Message);
        StartCommand = new AsyncRelayCommand(async _ => await _emulator.StartAsync(), _ => !IsBusy && _emulator.State == EmulatorState.Stopped, ex => ErrorMessage = ex.Message);
        StopCommand = new AsyncRelayCommand(async _ => await _emulator.StopAsync(), _ => !IsBusy && _emulator.State == EmulatorState.Running, ex => ErrorMessage = ex.Message);
        RestartCommand = new AsyncRelayCommand(async _ => await _emulator.RestartAsync(), _ => !IsBusy && _emulator.State == EmulatorState.Running, ex => ErrorMessage = ex.Message);
        ApplyHardwareCommand = new AsyncRelayCommand(ApplyHardwareAsync, _ => !IsBusy && SelectedAvd is not null, ex => ErrorMessage = ex.Message);

        _emulator.StateChanged += (_, _) =>
        {
            StartCommand.RaiseCanExecuteChanged();
            StopCommand.RaiseCanExecuteChanged();
            RestartCommand.RaiseCanExecuteChanged();
        };
    }

    public ObservableCollection<AvdInfo> Avds { get; } = new();

    public AvdInfo? SelectedAvd
    {
        get => _selectedAvd;
        set
        {
            SetProperty(ref _selectedAvd, value);
            DeleteCommand.RaiseCanExecuteChanged();
            ApplyHardwareCommand.RaiseCanExecuteChanged();
        }
    }

    public string NewAvdName
    {
        get => _newAvdName;
        set
        {
            SetProperty(ref _newAvdName, value);
            CreateCommand.RaiseCanExecuteChanged();
        }
    }

    public string ErrorMessage
    {
        get => _errorMessage;
        private set => SetProperty(ref _errorMessage, value);
    }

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
            CreateCommand.RaiseCanExecuteChanged();
            DeleteCommand.RaiseCanExecuteChanged();
            StartCommand.RaiseCanExecuteChanged();
            StopCommand.RaiseCanExecuteChanged();
            RestartCommand.RaiseCanExecuteChanged();
            ApplyHardwareCommand.RaiseCanExecuteChanged();
        }
    }

    public int RamMb { get => _ramMb; set => SetProperty(ref _ramMb, value); }
    public int CpuCores { get => _cpuCores; set => SetProperty(ref _cpuCores, value); }
    public int ScreenWidth { get => _screenWidth; set => SetProperty(ref _screenWidth, value); }
    public int ScreenHeight { get => _screenHeight; set => SetProperty(ref _screenHeight, value); }
    public int ScreenDpi { get => _screenDpi; set => SetProperty(ref _screenDpi, value); }
    public string GpuMode { get => _gpuMode; set => SetProperty(ref _gpuMode, value); }

    public AsyncRelayCommand RefreshCommand { get; }
    public AsyncRelayCommand CreateCommand { get; }
    public AsyncRelayCommand DeleteCommand { get; }
    public AsyncRelayCommand StartCommand { get; }
    public AsyncRelayCommand StopCommand { get; }
    public AsyncRelayCommand RestartCommand { get; }
    public AsyncRelayCommand ApplyHardwareCommand { get; }

    public async Task RefreshAsync()
    {
        Avds.Clear();
        foreach (AvdInfo avd in _avdManager.List())
        {
            Avds.Add(avd);
        }

        StatusMessage = Avds.Count == 0
            ? "No virtual devices yet. Create one below."
            : $"{Avds.Count} virtual device(s) found.";
        await Task.CompletedTask;
    }

    private async Task CreateAsync(object? parameter)
    {
        ErrorMessage = string.Empty;
        IsBusy = true;
        try
        {
            string name = NewAvdName.Trim();
            await _avdManager.CreateAsync(
                name,
                _settings.SystemImage,
                _settings.DeviceProfile,
                new AvdHardwareProfile
                {
                    RamMb = RamMb,
                    CpuCores = CpuCores,
                    ScreenWidth = ScreenWidth,
                    ScreenHeight = ScreenHeight,
                    ScreenDpi = ScreenDpi,
                    GpuMode = GpuMode
                });

            _settings.AvdName = name;
            _configStore.Save(_settings);
            StatusMessage = $"Virtual device '{name}' created and set as active.";
            NewAvdName = string.Empty;
            await RefreshAsync();
        }
        catch (Exception ex)
        {
            ErrorMessage = ex.Message;
            _logger.Error(nameof(DeviceManagerViewModel), "AVD creation failed.", ex);
        }
        finally
        {
            IsBusy = false;
        }
    }

    private async Task DeleteAsync(object? parameter)
    {
        if (SelectedAvd is null)
        {
            return;
        }

        MessageBoxResult answer = MessageBox.Show(
            $"Delete the virtual device '{SelectedAvd.Name}' and all of its Android data? This cannot be undone.",
            "Delete virtual device",
            MessageBoxButton.YesNo,
            MessageBoxImage.Warning);
        if (answer != MessageBoxResult.Yes)
        {
            return;
        }

        ErrorMessage = string.Empty;
        IsBusy = true;
        try
        {
            if (_emulator.State == EmulatorState.Running)
            {
                await _emulator.StopAsync();
            }

            _avdManager.Delete(SelectedAvd.Name);
            StatusMessage = $"Virtual device '{SelectedAvd.Name}' deleted.";
            SelectedAvd = null;
            await RefreshAsync();
        }
        catch (Exception ex)
        {
            ErrorMessage = ex.Message;
            _logger.Error(nameof(DeviceManagerViewModel), "AVD deletion failed.", ex);
        }
        finally
        {
            IsBusy = false;
        }
    }

    private async Task ApplyHardwareAsync(object? parameter)
    {
        if (SelectedAvd is null)
        {
            return;
        }

        ErrorMessage = string.Empty;
        IsBusy = true;
        try
        {
            _avdManager.ApplyHardwareProfile(SelectedAvd.Name, new AvdHardwareProfile
            {
                RamMb = RamMb,
                CpuCores = CpuCores,
                ScreenWidth = ScreenWidth,
                ScreenHeight = ScreenHeight,
                ScreenDpi = ScreenDpi,
                GpuMode = GpuMode
            });

            if (SelectedAvd.Name == _settings.AvdName)
            {
                _settings.EmulatorRamMb = RamMb;
                _settings.EmulatorCpuCores = CpuCores;
                _settings.ScreenWidth = ScreenWidth;
                _settings.ScreenHeight = ScreenHeight;
                _settings.ScreenDpi = ScreenDpi;
                _settings.GpuMode = GpuMode;
                _configStore.Save(_settings);
            }

            StatusMessage = "Hardware profile applied. It takes effect the next time the emulator starts.";
            await Task.CompletedTask;
        }
        catch (Exception ex)
        {
            ErrorMessage = ex.Message;
            _logger.Error(nameof(DeviceManagerViewModel), "Applying hardware profile failed.", ex);
        }
        finally
        {
            IsBusy = false;
        }
    }
}
