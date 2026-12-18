using System;
using System.Threading;
using System.Windows.Controls;
using System.Windows.Threading;
using InstagramRuntime.Core.Abstractions;
using InstagramRuntime.Core.Models;
using InstagramRuntime.App.Views;

namespace InstagramRuntime.App.ViewModels;

/// <summary>
/// Root view model: navigation between pages, child view models/views and
/// the status bar (emulator state + live CPU/RAM telemetry).
/// </summary>
public sealed class MainViewModel : ViewModelBase
{
    private readonly IEmulatorController _emulator;
    private readonly IPerformanceMonitor _performance;
    private readonly Dispatcher _dispatcher;
    private readonly System.Threading.Timer _statusTimer;

    private object? _currentView;
    private string _statusText = string.Empty;

    public MainViewModel(
        AppSettings settings,
        IConfigStore configStore,
        IEnvironmentDetector detector,
        ISdkManager sdkManager,
        IAvdManager avdManager,
        IEmulatorController emulator,
        IAdbClient adb,
        IInstagramService instagram,
        IClipboardService clipboard,
        IPerformanceMonitor performance,
        ISharedFolderService sharedFolder,
        IDiagnosticsService diagnostics,
        IAppLogger logger)
    {
        _emulator = emulator ?? throw new ArgumentNullException(nameof(emulator));
        _performance = performance ?? throw new ArgumentNullException(nameof(performance));
        _dispatcher = Dispatcher.CurrentDispatcher;

        SetupWizard = new SetupWizardViewModel(
            settings, configStore, detector, sdkManager, avdManager, emulator, instagram, logger,
            onComplete: () => Navigate("Home"));
        Home = new HomeViewModel(emulator, instagram, logger);
        DeviceManager = new DeviceManagerViewModel(settings, configStore, avdManager, emulator, logger);
        Settings = new SettingsViewModel(settings, configStore, logger);
        Storage = new StorageViewModel(settings, emulator is IAdbClient ? (IAdbClient)emulator : throw new InvalidOperationException("AdbClient required."), logger);
        FileSharing = new FileSharingViewModel(sharedFolder, emulator is IAdbClient ? (IAdbClient)emulator : throw new InvalidOperationException("AdbClient required."), logger);
        Diagnostics = new DiagnosticsViewModel(diagnostics, logger);
        Logs = new LogsViewModel(clipboard, logger);
        About = new AboutViewModel();

        NavigateCommand = new RelayCommand(parameter => Navigate(parameter as string), _ => true);

        _emulator.StateChanged += (_, _) => UpdateStatus();
        _statusTimer = new System.Threading.Timer(_ => _dispatcher.Invoke(UpdateStatus), null, TimeSpan.Zero, TimeSpan.FromSeconds(2));

        Navigate(settings.FirstRunCompleted ? "Home" : "Setup");
    }

    public object? CurrentView
    {
        get => _currentView;
        private set => SetProperty(ref _currentView, value);
    }

    public string StatusText
    {
        get => _statusText;
        private set => SetProperty(ref _statusText, value);
    }

    public RelayCommand NavigateCommand { get; }

    public SetupWizardViewModel SetupWizard { get; }
    public HomeViewModel Home { get; }
    public DeviceManagerViewModel DeviceManager { get; }
    public SettingsViewModel Settings { get; }
    public StorageViewModel Storage { get; }
    public FileSharingViewModel FileSharing { get; }
    public DiagnosticsViewModel Diagnostics { get; }
    public LogsViewModel Logs { get; }
    public AboutViewModel About { get; }

    private void Navigate(string? key)
    {
        CurrentView = key switch
        {
            "Setup" => new SetupWizardView(SetupWizard),
            "Home" => new HomeView(Home),
            "DeviceManager" => new DeviceManagerView(DeviceManager),
            "Settings" => new SettingsView(Settings),
            "Storage" => new StorageView(Storage),
            "FileSharing" => new FileSharingView(FileSharing),
            "Diagnostics" => new DiagnosticsView(Diagnostics),
            "Logs" => new LogsView(Logs),
            "About" => new AboutView(About),
            _ => new HomeView(Home)
        };

        if (key == "Home")
        {
            _ = Home.RefreshAsync();
        }
    }

    private void UpdateStatus()
    {
        PerformanceSnapshot snapshot = _performance.GetSnapshot();
        string emulator = _emulator.State.ToString();
        StatusText =
            $"Emulator: {emulator}   |   System CPU: {snapshot.SystemCpuPercent:0}%   |   " +
            $"RAM: {snapshot.SystemRamPercent:0}%   |   Emulator CPU: {snapshot.EmulatorCpuPercent:0}%";
    }
}
