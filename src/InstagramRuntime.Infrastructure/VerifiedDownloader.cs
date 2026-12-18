using System;
using System.IO;
using System.Net.Http;
using System.Security.Cryptography;
using System.Threading;
using System.Threading.Tasks;
using InstagramRuntime.Core.Abstractions;
using InstagramRuntime.Core.Exceptions;

namespace InstagramRuntime.Infrastructure;

/// <summary>
/// Downloads files over HTTPS and verifies them against published checksums
/// (SHA-256 and/or SHA-1) before they are moved into place. A failed
/// verification deletes the partial download and throws
/// <see cref="DownloadVerificationException"/>.
/// </summary>
public sealed class VerifiedDownloader : IDownloader
{
    private const int BufferSize = 81920;

    private readonly IAppLogger _logger;
    private readonly HttpClient _httpClient;

    public VerifiedDownloader(IAppLogger logger)
        : this(logger, new HttpClient { Timeout = TimeSpan.FromMinutes(30) })
    {
    }

    internal VerifiedDownloader(IAppLogger logger, HttpClient httpClient)
    {
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));
        _httpClient = httpClient ?? throw new ArgumentNullException(nameof(httpClient));
        _httpClient.DefaultRequestHeaders.UserAgent.ParseAdd("InstagramRuntime/1.0 (Windows desktop application)");
    }

    public async Task DownloadAsync(
        Uri url,
        string destinationPath,
        string? expectedSha256Hex = null,
        string? expectedSha1Hex = null,
        IProgress<double>? progress = null,
        CancellationToken cancellationToken = default)
    {
        if (url is null) throw new ArgumentNullException(nameof(url));
        if (string.IsNullOrWhiteSpace(destinationPath)) throw new ArgumentException("Destination path is required.", nameof(destinationPath));
        if (string.IsNullOrWhiteSpace(expectedSha256Hex) && string.IsNullOrWhiteSpace(expectedSha1Hex))
            throw new ArgumentException("A trusted checksum is required for a verified download.");
        if (url.Scheme != Uri.UriSchemeHttps)
            throw new ArgumentException("Only HTTPS downloads are supported.", nameof(url));

        string? directory = Path.GetDirectoryName(destinationPath);
        if (!string.IsNullOrEmpty(directory))
        {
            Directory.CreateDirectory(directory);
        }

        string tempPath = destinationPath + ".download";
        if (File.Exists(tempPath))
        {
            File.Delete(tempPath);
        }

        _logger.Information(nameof(VerifiedDownloader), $"Downloading '{url}' to '{destinationPath}'.");

        try
        {
            using HttpResponseMessage response = await _httpClient.GetAsync(url, HttpCompletionOption.ResponseHeadersRead, cancellationToken);
            response.EnsureSuccessStatusCode();

            long totalBytes = response.Content.Headers.ContentLength ?? -1;

            using Stream source = await response.Content.ReadAsStreamAsync(cancellationToken);
            using var destination = new FileStream(tempPath, FileMode.CreateNew, FileAccess.Write, FileShare.None, BufferSize, useAsync: true);
            using var sha256 = SHA256.Create();
            using var sha1 = SHA1.Create();

            var buffer = new byte[BufferSize];
            long downloaded = 0;
            int read;
            while ((read = await source.ReadAsync(buffer, cancellationToken)) > 0)
            {
                await destination.WriteAsync(buffer.AsMemory(0, read), cancellationToken);
                sha256.TransformBlock(buffer, 0, read, null, 0);
                sha1.TransformBlock(buffer, 0, read, null, 0);
                downloaded += read;

                if (totalBytes > 0)
                {
                    progress?.Report(downloaded * 100.0 / totalBytes);
                }
            }

            sha256.TransformFinalBlock(Array.Empty<byte>(), 0, 0);
            sha1.TransformFinalBlock(Array.Empty<byte>(), 0, 0);

            string actualSha256 = Convert.ToHexString(sha256.Hash!).ToLowerInvariant();
            string actualSha1 = Convert.ToHexString(sha1.Hash!).ToLowerInvariant();

            if (!string.IsNullOrWhiteSpace(expectedSha256Hex) &&
                !string.Equals(actualSha256, expectedSha256Hex.Trim(), StringComparison.OrdinalIgnoreCase))
            {
                throw new DownloadVerificationException(
                    $"SHA-256 mismatch for '{url}'. Expected '{expectedSha256Hex}' but got '{actualSha256}'. The download was discarded.");
            }

            if (!string.IsNullOrWhiteSpace(expectedSha1Hex) &&
                !string.Equals(actualSha1, expectedSha1Hex.Trim(), StringComparison.OrdinalIgnoreCase))
            {
                throw new DownloadVerificationException(
                    $"SHA-1 mismatch for '{url}'. Expected '{expectedSha1Hex}' but got '{actualSha1}'. The download was discarded.");
            }

            // Windows does not allow moving a file while our FileShare.None handle is open.
            // Close it only after checksum verification, before publishing the file.
            await destination.DisposeAsync();
            progress?.Report(100.0);
            File.Move(tempPath, destinationPath, overwrite: true);
            _logger.Information(nameof(VerifiedDownloader), $"Download complete and verified: '{destinationPath}' ({downloaded} bytes).");
        }
        catch
        {
            try
            {
                if (File.Exists(tempPath))
                {
                    File.Delete(tempPath);
                }
            }
            catch
            {
                // Best effort cleanup only.
            }

            throw;
        }
    }

    /// <summary>Computes the SHA-256 hex digest of a file.</summary>
    public static string ComputeSha256Hex(string filePath)
    {
        using var stream = File.OpenRead(filePath);
        using var sha256 = SHA256.Create();
        byte[] hash = sha256.ComputeHash(stream);
        return Convert.ToHexString(hash).ToLowerInvariant();
    }

    /// <summary>Computes the SHA-1 hex digest of a file.</summary>
    public static string ComputeSha1Hex(string filePath)
    {
        using var stream = File.OpenRead(filePath);
        using var sha1 = SHA1.Create();
        byte[] hash = sha1.ComputeHash(stream);
        return Convert.ToHexString(hash).ToLowerInvariant();
    }
}
