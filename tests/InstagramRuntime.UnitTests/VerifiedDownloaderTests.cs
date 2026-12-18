using System;
using System.IO;
using System.Net;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;
using InstagramRuntime.Core.Exceptions;
using InstagramRuntime.Infrastructure;
using Xunit;

namespace InstagramRuntime.UnitTests;

public sealed class VerifiedDownloaderTests
{
    [Fact]
    public void ComputeSha256Hex_KnownVector()
    {
        using var temp = new TempDirectory();
        string file = Path.Combine(temp.Path, "hello.txt");
        File.WriteAllText(file, "hello");

        // Well-known SHA-256 of the ASCII string "hello".
        Assert.Equal(
            "2cf24dba5fb0a30e26e83b2ac5b9e29e1b161e5c1fa7425e73043362938b9824",
            VerifiedDownloader.ComputeSha256Hex(file));
    }

    [Fact]
    public void ComputeSha1Hex_KnownVector()
    {
        using var temp = new TempDirectory();
        string file = Path.Combine(temp.Path, "hello.txt");
        File.WriteAllText(file, "hello");

        // Well-known SHA-1 of the ASCII string "hello".
        Assert.Equal(
            "aaf4c61ddcc5e8a2dabede0f3b482cd9aea9434d",
            VerifiedDownloader.ComputeSha1Hex(file));
    }
    private sealed class StaticHandler : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
            => Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent("hello") });
    }

    [Fact]
    public async Task DownloadAsync_VerifiesAndPublishesFile()
    {
        using var temp = new TempDirectory();
        using var client = new HttpClient(new StaticHandler());
        var downloader = new VerifiedDownloader(new FakeLogger(), client);
        string path = Path.Combine(temp.Path, "file.bin");
        await downloader.DownloadAsync(new Uri("https://example.com/file"), path,
            expectedSha256Hex: "2cf24dba5fb0a30e26e83b2ac5b9e29e1b161e5c1fa7425e73043362938b9824");
        Assert.Equal("hello", File.ReadAllText(path));
        Assert.False(File.Exists(path + ".download"));
    }

    [Fact]
    public async Task DownloadAsync_BadChecksumPreservesExistingFile()
    {
        using var temp = new TempDirectory();
        using var client = new HttpClient(new StaticHandler());
        var downloader = new VerifiedDownloader(new FakeLogger(), client);
        string path = Path.Combine(temp.Path, "file.bin");
        File.WriteAllText(path, "existing");
        await Assert.ThrowsAsync<DownloadVerificationException>(() => downloader.DownloadAsync(
            new Uri("https://example.com/file"), path, expectedSha256Hex: new string('0', 64)));
        Assert.Equal("existing", File.ReadAllText(path));
        Assert.False(File.Exists(path + ".download"));
    }

}
