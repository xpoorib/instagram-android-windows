using System;
using System.Windows;
using InstagramRuntime.Core.Abstractions;
using InstagramRuntime.Core.Enums;
using InstagramRuntime.Core.Models;

namespace InstagramRuntime.App.ViewModels;

/// <summary>Runtime settings: performance profile, paths, boot behavior, reset.</summary>
public sealed class SettingsViewModel : ViewModelBase
{
    private readonly AppSettings _settings;
    private readonly IConfigStore _configStore;
    private readonly IAppLogger _logger;

    private PerformanceProfile _performanceProfile;
    private string _sharedFolderPath;
    private bool _coldBoot;
    private bool _wipeDataOnNextStart;
    private string _statusMessage = string.Empty;

    public SettingsViewModel(AppSettings settings, IConfigStore configStore, IAppLogger logger)
    {
        _settings = settings ?? throw new ArgumentNullException(nameof(settings));
        _configStore = configStore ?? throw new ArgumentNullException(nameof(configStore));
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));

        _performanceProfile = _settings.PerformanceProfile;
        _sharedFolderPath = _settings.SharedFolderPath;
        _coldBoot = _settings.ColdBoot;
        _wipeDataOnNextStart = _settings.WipeDataOnNextStart;

        SaveCommand = new RelayCommand(_ => Save(), _ => true);
        ResetEmulatorDataCommand = new RelayCommand(_ => ResetEmulatorData(), _ => true);
    }

    public string SdkRoot => _settings.SdkRoot;
    public string AvdName => _settings.AvdName;
    public string SystemImage => _settings.SystemImage;

    public PerformanceProfile PerformanceProfile
    {
        get => _performanceProfile;
        set => SetProperty(ref _performanceProfile, value);
    }

    public string SharedFolderPath
    {
        get => _sharedFolderPath;
        set => SetProperty(ref _sharedFolderPath, value);
    }

    public bool ColdBoot
    {
        get => _coldBoot;
        set => SetProperty(ref _coldBoot, value);
    }

    public bool WipeDataOnNextStart
    {
        get => _wipeDataOnNextStart;
        set => SetProperty(ref _wipeDataOnNextStart, value);
    }

    public string StatusMessage
    {
        get => _statusMessage;
        private set => SetProperty(ref _statusMessage, value);
    }

    public RelayCommand SaveCommand { get; }
    public RelayCommand ResetEmulatorDataCommand { get; }

    private void Save()
    {
        _settings.PerformanceProfile = PerformanceProfile;
        _settings.SharedFolderPath = SharedFolderPath;
        _settings.ColdBoot = ColdBoot;
        _settings.WipeDataOnNextStart = WipeDataOnNextStart;
        _configStore.Save(_settings);
        StatusMessage = "Settings saved. Performance profile changes apply to newly created virtual devices.";
        _logger.Information(nameof(SettingsViewModel), "Settings saved.");
    }

    private void ResetEmulatorData()
    {
        MessageBoxResult answer = MessageBox.Show(
            "This will wipe all Android data (apps, photos, accounts) the next time the emulator starts. " +
            "The virtual device itself is kept. Continue?",
            "Reset emulator data",
            MessageBoxButton.YesNo,
            MessageBoxImage.Warning);
        if (answer != MessageBoxResult.Yes)
        {
            return;
        }

        _settings.WipeDataOnNextStart = true;
        WipeDataOnNextStart = true;
        _configStore.Save(_settings);
        StatusMessage = "Device data will be wiped on the next emulator start.";
        _logger.Warning(nameof(SettingsViewModel), "User requested a device data wipe on next start.");
    }
}
