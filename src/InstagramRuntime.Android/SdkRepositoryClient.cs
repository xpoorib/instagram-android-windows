using System;
using System.Collections.Generic;
using System.Linq;
using System.Net.Http;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;
using System.Xml.Linq;
using InstagramRuntime.Core.Abstractions;
using InstagramRuntime.Core.Models;
using InstagramRuntime.Infrastructure;

namespace InstagramRuntime.Android;

/// <summary>
/// Reads Google's official Android SDK repository feed
/// (https://dl.google.com/android/repository/repository2-1.xml) to discover
/// component archives, sizes and checksums. Parsing is done against element
/// local names so it is resilient to namespace prefix changes.
/// </summary>
public sealed class SdkRepositoryClient
{
    public const string RepositoryUrl = "https://dl.google.com/android/repository/repository2-1.xml";
    public const string BaseUrl = "https://dl.google.com/android/repository/";

    private readonly IAppLogger _logger;
    private readonly HttpClient _httpClient;

    public SdkRepositoryClient(IAppLogger logger)
    {
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));
        _httpClient = new HttpClient { Timeout = TimeSpan.FromMinutes(5) };
        _httpClient.DefaultRequestHeaders.UserAgent.ParseAdd("InstagramRuntime/1.0 (Windows desktop application)");
    }

    /// <summary>Current host OS token used by the repository feed ("windows").</summary>
    public static string CurrentHostOs => OperatingSystem.IsWindows() ? "windows" : OperatingSystem.IsLinux() ? "linux" : "macosx";

    /// <summary>Current host architecture token used by the repository feed ("x86_64" / "aarch64").</summary>
    public static string CurrentHostArch => RuntimeInformation.ProcessArchitecture switch
    {
        Architecture.X64 => "x86_64",
        Architecture.Arm64 => "aarch64",
        Architecture.X86 => "x86",
        _ => "x86_64"
    };

    /// <summary>Fetches the repository feed and returns archives for the current host.</summary>
    public async Task<IReadOnlyList<SdkComponent>> GetComponentsAsync(string packagePath, CancellationToken cancellationToken = default)
    {
        string xml = await RetryPolicy.ExecuteAsync(async ct =>
        {
            using HttpResponseMessage response = await _httpClient.GetAsync(RepositoryUrl, ct);
            response.EnsureSuccessStatusCode();
            return await response.Content.ReadAsStringAsync(ct);
        }, maxAttempts: 3, cancellationToken: cancellationToken);

        IReadOnlyList<SdkComponent> all = ParseComponents(xml, packagePath);
        string hostOs = CurrentHostOs;
        string hostArch = CurrentHostArch;

        var filtered = all
            .Where(c => (string.IsNullOrEmpty(c.HostOs) || string.Equals(c.HostOs, hostOs, StringComparison.OrdinalIgnoreCase))
                     && (string.IsNullOrEmpty(c.HostArch) || string.Equals(c.HostArch, hostArch, StringComparison.OrdinalIgnoreCase)))
            .ToList();

        _logger.Information(nameof(SdkRepositoryClient),
            $"Repository feed returned {filtered.Count} archive(s) for '{packagePath}' on {hostOs}/{hostArch}.");

        return filtered;
    }

    /// <summary>Returns the latest command-line tools archive for the current host, if published.</summary>
    public async Task<SdkComponent?> GetLatestCommandLineToolsAsync(CancellationToken cancellationToken = default)
    {
        IReadOnlyList<SdkComponent> components = await GetComponentsAsync("cmdline-tools;latest", cancellationToken);
        return components.FirstOrDefault();
    }

    /// <summary>Combines a (possibly relative) archive URL from the feed with the repository base URL.</summary>
    public static string CombineUrl(string? url)
    {
        if (string.IsNullOrWhiteSpace(url))
        {
            return string.Empty;
        }

        if (url.StartsWith("http://", StringComparison.OrdinalIgnoreCase) ||
            url.StartsWith("https://", StringComparison.OrdinalIgnoreCase))
        {
            return url;
        }

        return BaseUrl + url.TrimStart('/');
    }

    /// <summary>
    /// Parses repository XML for one package path. Exposed as a pure function
    /// so it can be unit-tested with fixture XML.
    /// </summary>
    public static IReadOnlyList<SdkComponent> ParseComponents(string xml, string packagePath)
    {
        if (string.IsNullOrWhiteSpace(xml)) throw new ArgumentException("XML is required.", nameof(xml));
        if (string.IsNullOrWhiteSpace(packagePath)) throw new ArgumentException("Package path is required.", nameof(packagePath));

        XDocument document = XDocument.Parse(xml);
        var results = new List<SdkComponent>();

        foreach (XElement package in document.Descendants().Where(e => e.Name.LocalName == "remotePackage"))
        {
            string? path = (string?)package.Attribute("path") ?? ChildValue(package, "path");
            if (!string.Equals(path, packagePath, StringComparison.Ordinal))
            {
                continue;
            }

            string description = ChildValue(package, "description") ?? string.Empty;
            string version = ReadVersion(package);

            foreach (XElement archive in package.Descendants().Where(e => e.Name.LocalName == "archive"))
            {
                XElement? complete = archive.Elements().FirstOrDefault(e => e.Name.LocalName == "complete");
                if (complete is null)
                {
                    continue;
                }

                string? relativeUrl = ChildValue(complete, "url");
                string? sizeText = ChildValue(complete, "size");
                string? checksum = complete.Elements()
                    .FirstOrDefault(e => e.Name.LocalName == "checksum")?.Value;

                results.Add(new SdkComponent
                {
                    Path = packagePath,
                    Version = version,
                    Description = description,
                    SizeBytes = long.TryParse(sizeText, out long size) ? size : 0,
                    ChecksumSha1 = string.IsNullOrWhiteSpace(checksum) ? null : checksum.Trim(),
                    ArchiveUrl = CombineUrl(relativeUrl),
                    HostOs = ChildValue(archive, "host-os"),
                    HostArch = ChildValue(archive, "host-arch")
                });
            }
        }

        return results;
    }

    private static string? ChildValue(XElement parent, string localName)
    {
        return parent.Elements().FirstOrDefault(e => e.Name.LocalName == localName)?.Value?.Trim();
    }

    private static string ReadVersion(XElement package)
    {
        // repository2-1.xml carries <revision><major/><minor/><micro/></revision> on some packages.
        XElement? revision = package.Elements().FirstOrDefault(e => e.Name.LocalName == "revision");
        if (revision is null)
        {
            return string.Empty;
        }

        string major = ChildValue(revision, "major") ?? "0";
        string minor = ChildValue(revision, "minor") ?? "0";
        string micro = ChildValue(revision, "micro") ?? "0";
        return $"{major}.{minor}.{micro}";
    }
}
