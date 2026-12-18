using System;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using InstagramRuntime.Core.Abstractions;
using InstagramRuntime.Core.Enums;

namespace InstagramRuntime.Android;

/// <summary>
/// Instagram operations on the Android device. Instagram is installed only
/// through legitimate channels: Google Play on the device, or an APK file
/// explicitly provided by the user. This application never bundles, downloads
/// or redistributes Instagram APK files, and it never sees account credentials
/// (login happens inside the Android app).
/// </summary>
public sealed class InstagramService : IInstagramService
{
    public const string InstagramPackageName = "com.instagram.android";
    private const string PlayStorePackageName = "com.android.vending";

    private readonly IAdbClient _adb;
    private readonly IAppLogger _logger;

    public InstagramService(IAdbClient adb, IAppLogger logger)
    {
        _adb = adb ?? throw new ArgumentNullException(nameof(adb));
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));
    }

    public string PackageName => InstagramPackageName;

    public async Task<InstagramInstallStatus> GetInstallStatusAsync(CancellationToken cancellationToken = default)
    {
        if (await _adb.IsPackageInstalledAsync(InstagramPackageName, cancellationToken))
        {
            return InstagramInstallStatus.Installed;
        }

        if (await _adb.IsPackageInstalledAsync(PlayStorePackageName, cancellationToken))
        {
            return InstagramInstallStatus.PlayStoreAvailable;
        }

        return InstagramInstallStatus.PlayStoreMissing;
    }

    public async Task OpenPlayStoreListingAsync(CancellationToken cancellationToken = default)
    {
        _logger.Information(nameof(InstagramService), "Opening the Instagram listing in Google Play on the device...");
        try
        {
            await _adb.StartActivityAsync(
                "android.intent.action.VIEW",
                "market://details?id=" + InstagramPackageName,
                cancellationToken);
        }
        catch (Exception ex)
        {
            _logger.Warning(nameof(InstagramService), "Market link failed; falling back to the HTTPS Play Store URL.", ex);
            await _adb.StartActivityAsync(
                "android.intent.action.VIEW",
                "https://play.google.com/store/apps/details?id=" + InstagramPackageName,
                cancellationToken);
        }
    }

    public async Task InstallFromApkAsync(string apkPath, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(apkPath))
        {
            throw new ArgumentException("APK path is required.", nameof(apkPath));
        }

        if (!string.Equals(Path.GetExtension(apkPath), ".apk", StringComparison.OrdinalIgnoreCase))
        {
            throw new ArgumentException("Only .apk files can be installed.", nameof(apkPath));
        }

        if (!File.Exists(apkPath))
        {
            throw new FileNotFoundException("APK file not found.", apkPath);
        }

        _logger.Information(nameof(InstagramService), $"Installing Instagram from user-provided APK '{apkPath}'...");
        await _adb.InstallApkAsync(apkPath, cancellationToken);
    }

    public async Task LaunchInstagramAsync(CancellationToken cancellationToken = default)
    {
        await _adb.LaunchAppAsync(InstagramPackageName, cancellationToken);
    }
}
