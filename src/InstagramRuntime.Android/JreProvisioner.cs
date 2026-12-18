using System;
using System.IO;
using System.IO.Compression;
using System.Net.Http;
using System.Runtime.InteropServices;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using InstagramRuntime.Core.Abstractions;
using InstagramRuntime.Core.Exceptions;
using InstagramRuntime.Infrastructure;

namespace InstagramRuntime.Android;

/// <summary>
/// sdkmanager/avdmanager are Java programs. When no JDK is available on the
/// machine, this provisioner downloads an official Eclipse Temurin JRE
/// (via the Adoptium API, binaries hosted on GitHub) into the SDK folder and
/// returns its JAVA_HOME. If the download is unavailable, a clear error tells
/// the user to install JDK 17 or newer manually.
/// </summary>
public sealed class JreProvisioner
{
    private const int JreFeatureVersion = 21;

    private readonly IAppLogger _logger;
    private readonly IDownloader _downloader;
    private readonly HttpClient _httpClient;

    public JreProvisioner(IAppLogger logger, IDownloader downloader)
    {
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));
        _downloader = downloader ?? throw new ArgumentNullException(nameof(downloader));
        _httpClient = new HttpClient { Timeout = TimeSpan.FromMinutes(2) };
        _httpClient.DefaultRequestHeaders.UserAgent.ParseAdd("InstagramRuntime/1.0 (Windows desktop application)");
    }

    /// <summary>
    /// Returns a usable JAVA_HOME: an existing JDK, a previously provisioned
    /// JRE, or a freshly downloaded Temurin JRE.
    /// </summary>
    public async Task<string> EnsureJavaHomeAsync(string sdkRoot, IProgress<string>? progress = null, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(sdkRoot)) throw new ArgumentException("SDK root is required.", nameof(sdkRoot));

        string? existing = Environment.GetEnvironmentVariable("JAVA_HOME");
        if (!string.IsNullOrWhiteSpace(existing) && File.Exists(Path.Combine(existing, "bin", "java.exe")))
        {
            _logger.Information(nameof(JreProvisioner), $"Using existing JAVA_HOME '{existing}'.");
            return existing;
        }

        string provisioned = Path.Combine(sdkRoot, "jre");
        if (File.Exists(Path.Combine(provisioned, "bin", "java.exe")))
        {
            _logger.Information(nameof(JreProvisioner), $"Using previously provisioned JRE at '{provisioned}'.");
            return provisioned;
        }

        progress?.Report("Downloading a Java runtime (required by the Android SDK tools)...");
        (string downloadUrl, string checksum) = await GetLatestJreAssetAsync(cancellationToken);

        string tempZip = Path.Combine(sdkRoot, "temurin-jre.zip");
        await _downloader.DownloadAsync(new Uri(downloadUrl), tempZip, expectedSha256Hex: checksum, progress: null, cancellationToken: cancellationToken);

        progress?.Report("Extracting the Java runtime...");
        string extractDir = Path.Combine(sdkRoot, "jre-extract");
        if (Directory.Exists(extractDir))
        {
            Directory.Delete(extractDir, recursive: true);
        }

        ZipFile.ExtractToDirectory(tempZip, extractDir);
        File.Delete(tempZip);

        string? jreRoot = FindJreRoot(extractDir);
        if (jreRoot is null)
        {
            throw new SdkInstallException(
                "The downloaded Java runtime archive did not contain bin\\java.exe. " +
                "Please install JDK 17 or newer manually and set JAVA_HOME.");
        }

        if (Directory.Exists(provisioned))
        {
            Directory.Delete(provisioned, recursive: true);
        }

        Directory.Move(jreRoot, provisioned);
        Directory.Delete(extractDir, recursive: true);

        _logger.Information(nameof(JreProvisioner), $"Provisioned Temurin JRE at '{provisioned}'.");
        return provisioned;
    }

    private async Task<(string DownloadUrl, string Checksum)> GetLatestJreAssetAsync(CancellationToken cancellationToken)
    {
        string architecture = RuntimeInformation.ProcessArchitecture == Architecture.Arm64 ? "aarch64" : "x64";
        string apiUrl =
            $"https://api.adoptium.net/v3/assets/feature_releases/{JreFeatureVersion}/ga" +
            $"?architecture={architecture}&heap_size=normal&image_type=jre&jvm_impl=hotspot&os=windows&vendor=eclipse&page_size=1";

        string json;
        try
        {
            json = await RetryPolicy.ExecuteAsync(async ct =>
            {
                using HttpResponseMessage response = await _httpClient.GetAsync(apiUrl, ct);
                response.EnsureSuccessStatusCode();
                return await response.Content.ReadAsStringAsync(ct);
            }, maxAttempts: 3, cancellationToken: cancellationToken);
        }
        catch (Exception ex)
        {
            throw new SdkInstallException(
                "Could not reach the Adoptium API to download a Java runtime. " +
                "Please install JDK 17 or newer manually and set JAVA_HOME, then try again.", ex);
        }

        using JsonDocument document = JsonDocument.Parse(json);
        JsonElement releases = document.RootElement.GetProperty("releases");
        if (releases.GetArrayLength() == 0)
        {
            throw new SdkInstallException("The Adoptium API returned no Java runtime releases. Please install JDK 17 or newer manually.");
        }

        JsonElement binary = releases[0].GetProperty("binaries")[0];
        string link = binary.GetProperty("link").GetString() ?? string.Empty;
        string checksum = binary.GetProperty("checksum").GetString() ?? string.Empty;

        if (string.IsNullOrWhiteSpace(link))
        {
            throw new SdkInstallException("The Adoptium API returned an empty download link. Please install JDK 17 or newer manually.");
        }

        return (link, checksum);
    }

    private static string? FindJreRoot(string extractDir)
    {
        if (File.Exists(Path.Combine(extractDir, "bin", "java.exe")))
        {
            return extractDir;
        }

        foreach (string subDir in Directory.EnumerateDirectories(extractDir))
        {
            if (File.Exists(Path.Combine(subDir, "bin", "java.exe")))
            {
                return subDir;
            }
        }

        return null;
    }
}
