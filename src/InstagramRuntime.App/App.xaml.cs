using System;
using System.IO;
using System.Windows;
using InstagramRuntime.Android;
using InstagramRuntime.Core.Abstractions;
using InstagramRuntime.Core.Models;
using InstagramRuntime.Diagnostics;
using InstagramRuntime.Infrastructure;
using InstagramRuntime.Windows;
using InstagramRuntime.App.ViewModels;

namespace InstagramRuntime.App;

/// <summary>
/// Application entry point and composition root. All services are wired up
/// manually (no DI container) so the dependency graph stays explicit and the
/// app has zero third-party runtime dependencies.
/// </summary>
public partial class App : Application
{
    public App()
    {
        Startup += OnStartup;
    }

    private void OnStartup(object sender, StartupEventArgs e)
    {
        string appData = RuntimePaths.AppDataDirectory;
        Directory.CreateDirectory(appData);
        Directory.CreateDirectory(RuntimePaths.LogsDirectory);

        IAppLogger logger = new FileLogger(RuntimePaths.LogsDirectory);
        logger.Information(nameof(App), "Instagram Runtime for Windows starting.");

        IConfigStore configStore = new JsonConfigStore(RuntimePaths.SettingsPath, logger);
        AppSettings settings = configStore.Load();

        var sdkLocator = new SdkLocator(logger);
        if (string.IsNullOrWhiteSpace(settings.SdkRoot))
        {
            settings.SdkRoot = sdkLocator.FindExistingSdkRoot() ?? sdkLocator.GetDefaultSdkRoot();
            configStore.Save(settings);
            logger.Information(nameof(App), $"SDK root resolved to '{settings.SdkRoot}'.");
        }

        if (string.IsNullOrWhiteSpace(settings.SharedFolderPath))
        {
            settings.SharedFolderPath = RuntimePaths.DefaultSharedFolder;
            configStore.Save(settings);
        }

        IProcessRunner processRunner = new ProcessRunner(logger);
        IDownloader downloader = new VerifiedDownloader(logger);
        var repository = new SdkRepositoryClient(logger);
        var jreProvisioner = new JreProvisioner(logger, downloader);
        ISdkManager sdkManager = new SdkManager(settings, processRunner, repository, downloader, jreProvisioner, logger);
        IAvdManager avdManager = new AvdManager(settings, processRunner, logger);
        IAdbClient adb = new AdbClient(settings, processRunner, logger);
        IEmulatorController emulator = new EmulatorController(settings, adb, avdManager, logger);
        IInstagramService instagram = new InstagramService(adb, logger);
        IEnvironmentDetector detector = new EnvironmentDetector(new WindowsSystemInfoProvider(), logger);
        IClipboardService clipboard = new ClipboardService();
        IPerformanceMonitor performance = new PerformanceMonitor(emulator);
        ISharedFolderService sharedFolder = new SharedFolderService(settings, adb, logger);
        IDiagnosticsService diagnostics = new DiagnosticsService(
            settings, detector, sdkManager, avdManager, emulator, adb, logger, appData);

        var mainViewModel = new MainViewModel(
            settings,
            configStore,
            detector,
            sdkManager,
            avdManager,
            emulator,
            adb,
            instagram,
            clipboard,
            performance,
            sharedFolder,
            diagnostics,
            logger);

        var window = new MainWindow(mainViewModel);
        MainWindow = window;
        window.Show();
    }
}
