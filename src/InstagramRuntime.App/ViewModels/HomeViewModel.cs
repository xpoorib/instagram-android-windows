using System;
using System.Threading.Tasks;
using InstagramRuntime.Core.Abstractions;
using InstagramRuntime.Core.Enums;

namespace InstagramRuntime.App.ViewModels;

/// <summary>Home dashboard: emulator status, Instagram status, launch actions.</summary>
public sealed class HomeViewModel : ViewModelBase
{
    private readonly IEmulatorController _emulator;
    private readonly IInstagramService _instagram;
    private readonly IAppLogger _logger;

    private string _emulatorStatusText = "Stopped";
    private string _instagramStatusText = "Checking...";
    private string _errorMessage = string.Empty;
    private bool _isBusy;

    public HomeViewModel(IEmulatorController emulator, IInstagramService instagram, IAppLogger logger)
    {
        _emulator = emulator ?? throw new ArgumentNullException(nameof(emulator));
        _instagram = instagram ?? throw new ArgumentNullException(nameof(instagram));
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));

        _emulator.StateChanged += (_, _) => RefreshStatus();

        LaunchInstagramCommand = new AsyncRelayCommand(LaunchInstagramAsync, _ => !IsBusy, ex => ErrorMessage = ex.Message);
        OpenPlayStoreCommand = new AsyncRelayCommand(async _ => await _instagram.OpenPlayStoreListingAsync(), _ => !IsBusy, ex => ErrorMessage = ex.Message);
        RefreshCommand = new AsyncRelayCommand(async _ => await RefreshAsync(), _ => !IsBusy, ex => ErrorMessage = ex.Message);
    }

    public string EmulatorStatusText
    {
        get => _emulatorStatusText;
        private set => SetProperty(ref _emulatorStatusText, value);
    }

    public string InstagramStatusText
    {
        get => _instagramStatusText;
        private set => SetProperty(ref _instagramStatusText, value);
    }

    public string ErrorMessage
    {
        get => _errorMessage;
        private set => SetProperty(ref _errorMessage, value);
    }

    public bool IsBusy
    {
        get => _isBusy;
        private set
        {
            SetProperty(ref _isBusy, value);
            LaunchInstagramCommand.RaiseCanExecuteChanged();
            OpenPlayStoreCommand.RaiseCanExecuteChanged();
            RefreshCommand.RaiseCanExecuteChanged();
        }
    }

    public AsyncRelayCommand LaunchInstagramCommand { get; }
    public AsyncRelayCommand OpenPlayStoreCommand { get; }
    public AsyncRelayCommand RefreshCommand { get; }

    public async Task RefreshAsync()
    {
        RefreshStatus();
        try
        {
            InstagramInstallStatus status = await _instagram.GetInstallStatusAsync();
            InstagramStatusText = status switch
            {
                InstagramInstallStatus.Installed => "Installed and ready to launch.",
                InstagramInstallStatus.PlayStoreAvailable => "Not installed. Google Play is available on the device.",
                _ => "Not installed. Google Play is not available on this system image."
            };
        }
        catch (Exception ex)
        {
            InstagramStatusText = "Could not query the device (is the emulator running?).";
            _logger.Debug(nameof(HomeViewModel), "Instagram status check failed: " + ex.Message);
        }
    }

    private async Task LaunchInstagramAsync(object? parameter)
    {
        ErrorMessage = string.Empty;
        IsBusy = true;
        try
        {
            if (_emulator.State != EmulatorState.Running)
            {
                await _emulator.StartAsync();
            }

            await _instagram.LaunchInstagramAsync();
        }
        catch (Exception ex)
        {
            ErrorMessage = ex.Message;
            _logger.Error(nameof(HomeViewModel), "Failed to launch Instagram.", ex);
        }
        finally
        {
            IsBusy = false;
            RefreshStatus();
        }
    }

    private void RefreshStatus()
    {
        EmulatorStatusText = _emulator.State switch
        {
            EmulatorState.Running => "Running",
            EmulatorState.Starting => "Starting...",
            EmulatorState.Booting => "Booting Android...",
            EmulatorState.Stopping => "Stopping...",
            EmulatorState.Error => "Error (see Logs)",
            _ => "Stopped"
        };
    }
}
