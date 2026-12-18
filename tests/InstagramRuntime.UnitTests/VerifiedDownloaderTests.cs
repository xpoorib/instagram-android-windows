using System.IO;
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
}
