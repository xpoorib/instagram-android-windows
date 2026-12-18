using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Threading;
using InstagramRuntime.Android;
using InstagramRuntime.Core.Abstractions;
using InstagramRuntime.Core.Enums;
using InstagramRuntime.Core.Models;

namespace InstagramRuntime.App.ViewModels;

/// <summary>
/// First-run setup wizard: detects the system, installs the Android SDK
/// components from official sources, accepts licenses, downloads a system
/// image, creates the virtual device, verifies boot and guides the user
/// through installing Instagram from Google Play (or a user-provided APK).
/// </summary>
public sealed class SetupWizardViewModel : ViewModelBase
{
    private readonly AppSettings _settings;
    private readonly IConfigStore _configStore;
    private readonly IEnvironmentDetector _detector;
    private readonly ISdkManager _sdkManager;
    private readonly IAvdManager _avdManager;
    private readonly IEmulatorController _emulator;
    private readonly IInstagramService _instagram;
    private readonly IAppLogger _logger;
    private readonly Action _onComplete;

    private SetupStep _currentStep = SetupStep.Welcome;
    private string _logOutput = string.Empty;
    private string _errorMessage = string.Empty;
    private bool _isBusy;
    private bool _licensesChecked;
    private string _instagramStatusText = "Checking...";
    private SystemInfo? _systemInfo;
    private CancellationTokenSource? _cts;

    public SetupWizardViewModel(
        AppSettings settings,
        IConfigStore configStore,
        IEnvironmentDetector detector,
        ISdkManager sdkManager,
        IAvdManager avdManager,
        IEmulatorController emulator,
        IInstagramService instagram,
        IAppLogger logger,
        Action onComplete)
    {
        _settings = settings ?? throw new ArgumentNullException(nameof(settings));
        _configStore = configStore ?? throw new ArgumentNullException(nameof(configStore));
        _detector = detector ?? throw new ArgumentNullException(nameof(detector));
        _sdkManager = sdkManager ?? throw new ArgumentNullException(nameof(sdkManager));
        _avdManager = avdManager ?? throw new ArgumentNullException(nameof(avdManager));
        _emulator = emulator ?? throw new ArgumentNullException(nameof(emulator));
        _instagram = instagram ?? throw new ArgumentNullException(nameof(instagram));
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));
        _onComplete = onComplete ?? throw new ArgumentNullException(nameof(onComplete));

        NextCommand = new AsyncRelayCommand(NextAsync, _ => !IsBusy, ex => ErrorMessage = ex.Message);
        BackCommand = new RelayCommand(_ => GoBack(), _ => !IsBusy && CurrentStep > SetupStep.Welcome);
        CancelCommand = new RelayCommand(_ => _cts?.Cancel(), _ => IsBusy);
        OpenPlayStoreCommand = new AsyncRelayCommand(async _ =>
        {
            await _instagram.OpenPlayStoreListingAsync();
            Report("Google Play was opened on the device. Install Instagram, then click Next.");
        }, _ => !IsBusy, ex => ErrorMessage = ex.Message);
        RefreshInstagramStatusCommand = new AsyncRelayCommand(async _ => await RefreshInstagramStatusAsync(), _ => !IsBusy, ex => ErrorMessage = ex.Message);
    }

    public SetupStep CurrentStep
    {
        get => _currentStep;
        private set
        {
            SetProperty(ref _currentStep, value);
            OnPropertyChanged(nameof(StepTitle));
            OnPropertyChanged(nameof(StepDescription));
            OnPropertyChanged(nameof(StepPositionText));
            OnPropertyChanged(nameof(IsLicenseStep));
            OnPropertyChanged(nameof(IsInstagramStep));
            OnPropertyChanged(nameof(IsWelcomeStep));
            OnPropertyChanged(nameof(IsCompleteStep));
            OnPropertyChanged(nameof(ShowLog));
            BackCommand.RaiseCanExecuteChanged();
        }
    }

    public string StepTitle => CurrentStep switch
    {
        SetupStep.Welcome => "Welcome",
        SetupStep.SystemCheck => "System check",
        SetupStep.Virtualization => "Virtualization",
        SetupStep.SdkComponents => "Android SDK components",
        SetupStep.Licenses => "Software licenses",
        SetupStep.SystemImage => "Android system image",
        SetupStep.CreateDevice => "Create virtual device",
        SetupStep.BootTest => "Boot test",
        SetupStep.InstallInstagram => "Install Instagram",
        SetupStep.Complete => "Setup complete",
        _ => string.Empty
    };

    public string StepDescription => CurrentStep switch
    {
        SetupStep.Welcome => "Set up the official Android Emulator and install Instagram through Google Play.",
        SetupStep.SystemCheck => "Check the resources and Windows environment.",
        SetupStep.Virtualization => "Check hardware virtualization and Windows Hypervisor Platform.",
        SetupStep.SdkComponents => "Install the Android SDK tools.",
        SetupStep.Licenses => "Review and accept the applicable Android SDK licenses.",
        SetupStep.SystemImage => "Install the Android system image.",
        SetupStep.CreateDevice => "Create an Android virtual device.",
        SetupStep.BootTest => "Start Android and check its boot status.",
        SetupStep.InstallInstagram => "Install Instagram using Google Play or a legitimately obtained APK.",
        _ => "Setup is complete."
    };
    public bool ShowLog => !IsWelcomeStep && !IsCompleteStep;

    public string StepPositionText => $"Step {(int)CurrentStep + 1} of 10";

    public bool IsLicenseStep => CurrentStep == SetupStep.Licenses;
    public bool IsInstagramStep => CurrentStep == SetupStep.InstallInstagram;
    public bool IsWelcomeStep => CurrentStep == SetupStep.Welcome;
    public bool IsCompleteStep => CurrentStep == SetupStep.Complete;

    public string LogOutput
    {
        get => _logOutput;
        private set => SetProperty(ref _logOutput, value);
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
            NextCommand.RaiseCanExecuteChanged();
            BackCommand.RaiseCanExecuteChanged();
            CancelCommand.RaiseCanExecuteChanged();
        }
    }

    public bool LicensesChecked
    {
        get => _licensesChecked;
        set => SetProperty(ref _licensesChecked, value);
    }

    public string InstagramStatusText
    {
        get => _instagramStatusText;
        private set => SetProperty(ref _instagramStatusText, value);
    }

    public SystemInfo? SystemInfo
    {
        get => _systemInfo;
        private set
        {
            SetProperty(ref _systemInfo, value);
            OnPropertyChanged(nameof(SystemWarnings));
        }
    }

    public IReadOnlyList<string> SystemWarnings => SystemInfo?.Warnings ?? Array.Empty<string>();

    public AsyncRelayCommand NextCommand { get; }
    public RelayCommand BackCommand { get; }
    public RelayCommand CancelCommand { get; }
    public AsyncRelayCommand OpenPlayStoreCommand { get; }
    public AsyncRelayCommand RefreshInstagramStatusCommand { get; }

    /// <summary>Installs Instagram from a user-provided APK file.</summary>
    public async Task InstallFromApkAsync(string apkPath)
    {
        ErrorMessage = string.Empty;
        IsBusy = true;
        try
        {
            Report($"Installing Instagram from '{apkPath}'...");
            await _instagram.InstallFromApkAsync(apkPath);
            await RefreshInstagramStatusAsync();
            Report("Instagram installed.");
        }
        catch (Exception ex)
        {
            ErrorMessage = ex.Message;
            _logger.Error(nameof(SetupWizardViewModel), "APK installation failed.", ex);
        }
        finally
        {
            IsBusy = false;
        }
    }

    private async Task NextAsync(object? parameter)
    {
        ErrorMessage = string.Empty;
        _cts = new CancellationTokenSource();
        IsBusy = true;
        try
        {
            bool succeeded = await RunCurrentStepAsync(_cts.Token);
            if (!succeeded || _cts.IsCancellationRequested)
            {
                return;
            }

            if (CurrentStep == SetupStep.Complete)
            {
                _settings.FirstRunCompleted = true;
                _configStore.Save(_settings);
                _onComplete();
                return;
            }

            CurrentStep = (SetupStep)((int)CurrentStep + 1);
        }
        catch (OperationCanceledException)
        {
            Report("Step cancelled.");
        }
        catch (Exception ex)
        {
            ErrorMessage = ex.Message;
            _logger.Error(nameof(SetupWizardViewModel), $"Setup step {CurrentStep} failed.", ex);
        }
        finally
        {
            IsBusy = false;
        }
    }

    private void GoBack()
    {
        if (CurrentStep > SetupStep.Welcome)
        {
            CurrentStep = (SetupStep)((int)CurrentStep - 1);
            ErrorMessage = string.Empty;
        }
    }

    private async Task<bool> RunCurrentStepAsync(CancellationToken ct)
    {
        switch (CurrentStep)
        {
            case SetupStep.Welcome:
                return true;
            case SetupStep.SystemCheck:
                return await RunSystemCheckAsync(ct);
            case SetupStep.Virtualization:
                return await RunVirtualizationAsync(ct);
            case SetupStep.SdkComponents:
                return await RunSdkComponentsAsync(ct);
            case SetupStep.Licenses:
                return await RunLicensesAsync(ct);
            case SetupStep.SystemImage:
                return await RunSystemImageAsync(ct);
            case SetupStep.CreateDevice:
                return await RunCreateDeviceAsync(ct);
            case SetupStep.BootTest:
                return await RunBootTestAsync(ct);
            case SetupStep.InstallInstagram:
                return await RunInstallInstagramAsync(ct);
            case SetupStep.Complete:
                return true;
            default:
                return true;
        }
    }

    private Task<bool> RunSystemCheckAsync(CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();
        Report("Detecting your system...");
        SystemInfo info = _detector.Detect();
        SystemInfo = info;

        Report($"Operating system: {info.OsName} {info.OsVersion}");
        Report($"CPU: {info.ProcessorName} ({info.ProcessorCount} logical cores, {info.Architecture})");
        Report($"RAM: {EnvironmentDetector.FormatBytes(info.TotalRamBytes)} total");
        Report($"GPU: {info.GpuName}");
        Report($"Free disk space: {EnvironmentDetector.FormatBytes(info.FreeDiskBytes)} on {info.DiskName}");

        foreach (string warning in info.Warnings)
        {
            Report("Warning: " + warning);
        }

        if (!info.VirtualizationSupported || !info.WhpxAvailable)
        {
            ErrorMessage = "Your system does not meet the hard requirements for running the Android emulator. " +
                           "See the Virtualization step for how to fix this.";
            return Task.FromResult(false);
        }

        Report("System check passed.");
        return Task.FromResult(true);
    }

    private Task<bool> RunVirtualizationAsync(CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();
        SystemInfo info = SystemInfo ?? _detector.Detect();
        SystemInfo = info;

        Report($"CPU hardware virtualization: {(info.VirtualizationSupported ? "available" : "NOT available")}");
        Report($"Windows Hypervisor Platform (WHPX): {(info.WhpxAvailable ? "available" : "NOT available")}");
        Report($"Hyper-V: {(info.HyperVAvailable ? "enabled" : "not enabled (optional)")}");

        if (!info.VirtualizationSupported)
        {
            ErrorMessage = "CPU virtualization is disabled. Enable VT-x (Intel) or AMD-V (AMD) in your BIOS/UEFI settings, " +
                           "then restart Windows and try again.";
            return Task.FromResult(false);
        }

        if (!info.WhpxAvailable)
        {
            ErrorMessage = "The Windows Hypervisor Platform is not available. Open an elevated Command Prompt and run: " +
                           "dism.exe /online /enable-feature /featurename:HypervisorPlatform /all /norestart — then restart Windows.";
            return Task.FromResult(false);
        }

        Report("Virtualization is ready.");
        return Task.FromResult(true);
    }

    private async Task<bool> RunSdkComponentsAsync(CancellationToken ct)
    {
        var progress = new Progress<string>(Report);

        if (!_sdkManager.HasCommandLineTools)
        {
            Report("Installing Android command-line tools from Google...");
            await _sdkManager.InstallCommandLineToolsAsync(progress, ct);
        }
        else
        {
            Report("Android command-line tools are already installed.");
        }

        Report("Command-line tools are ready. SDK packages will be installed after license acceptance.");
        return true;
    }

    private async Task<bool> RunLicensesAsync(CancellationToken ct)
    {
        if (_settings.LicensesAccepted)
        {
            Report("Android SDK licenses were already accepted.");
            return await InstallRequiredToolsAsync(ct);
        }

        if (!LicensesChecked)
        {
            ErrorMessage = "Please read the license notice and tick the acceptance box to continue. " +
                           "The full license text is published by Google at https://developer.android.com/studio/terms";
            return false;
        }

        Report("Accepting Android SDK licenses...");
        await _sdkManager.AcceptLicensesAsync(ct);
        _configStore.Save(_settings);
        Report("Licenses accepted.");
        return await InstallRequiredToolsAsync(ct);
    }

    private async Task<bool> InstallRequiredToolsAsync(CancellationToken ct)
    {
        var missing = new List<string>();
        if (!_sdkManager.HasPlatformTools) missing.Add("platform-tools");
        if (!_sdkManager.HasEmulator) missing.Add("emulator");
        if (missing.Count > 0)
            await _sdkManager.InstallPackagesAsync(missing, new Progress<string>(Report), ct);
        Report("SDK components are ready.");
        return true;
    }

    private async Task<bool> RunSystemImageAsync(CancellationToken ct)
    {
        var progress = new Progress<string>(Report);

        if (_sdkManager.IsInstalled(_settings.SystemImage))
        {
            Report($"System image '{_settings.SystemImage}' is already installed.");
            return true;
        }

        Report($"Downloading Android system image '{_settings.SystemImage}' (about 1 GB)...");
        await _sdkManager.InstallPackagesAsync(new[] { _settings.SystemImage }, progress, ct);
        Report("System image installed.");
        return true;
    }

    private async Task<bool> RunCreateDeviceAsync(CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();
        var progress = new Progress<string>(Report);

        AvdInfo? existing = _avdManager.Get(_settings.AvdName);
        if (existing is { IsValid: true })
        {
            Report($"Virtual device '{_settings.AvdName}' already exists and is valid.");
            return true;
        }

        SystemInfo info = SystemInfo ?? _detector.Detect();
        HardwareProfileRecommender.ApplyToSettings(_settings, info);
        _configStore.Save(_settings);
        Report($"Recommended hardware: {_settings.EmulatorRamMb} MB RAM, {_settings.EmulatorCpuCores} CPU cores, " +
               $"{_settings.ScreenWidth}x{_settings.ScreenHeight} @ {_settings.ScreenDpi} DPI.");

        await _avdManager.CreateAsync(
            _settings.AvdName,
            _settings.SystemImage,
            _settings.DeviceProfile,
            new AvdHardwareProfile
            {
                RamMb = _settings.EmulatorRamMb,
                CpuCores = _settings.EmulatorCpuCores,
                ScreenWidth = _settings.ScreenWidth,
                ScreenHeight = _settings.ScreenHeight,
                ScreenDpi = _settings.ScreenDpi,
                GpuMode = _settings.GpuMode
            },
            progress,
            ct);

        Report($"Virtual device '{_settings.AvdName}' created.");
        return true;
    }

    private async Task<bool> RunBootTestAsync(CancellationToken ct)
    {
        var progress = new Progress<string>(Report);
        Report("Starting the emulator and waiting for Android to boot (this can take a few minutes)...");
        await _emulator.StartAsync(progress, ct);
        Report("The emulator booted successfully.");
        return true;
    }

    private async Task<bool> RunInstallInstagramAsync(CancellationToken ct)
    {
        await RefreshInstagramStatusAsync(ct);

        if (InstagramStatusText.StartsWith("Installed", StringComparison.Ordinal))
        {
            Report("Instagram is installed.");
            return true;
        }

        ErrorMessage = "Instagram is not installed yet. Use Google Play on the device (or install from an APK file), " +
                       "then click Next again.";
        return false;
    }

    private async Task RefreshInstagramStatusAsync(CancellationToken ct = default)
    {
        InstagramInstallStatus status = await _instagram.GetInstallStatusAsync(ct);
        InstagramStatusText = status switch
        {
            InstagramInstallStatus.Installed => "Installed: Instagram is on the device.",
            InstagramInstallStatus.PlayStoreAvailable => "Not installed: Google Play is available on the device.",
            _ => "Not installed: Google Play is not available on this system image. You can install Instagram from an APK file you provide."
        };
        Report("Instagram status: " + InstagramStatusText);
    }

    private void Report(string line)
    {
        LogOutput += line + Environment.NewLine;
    }
}
