using System.Collections.Generic;
using System.Linq;
using InstagramRuntime.Android;
using InstagramRuntime.Core.Models;
using Xunit;

namespace InstagramRuntime.UnitTests;

public sealed class SdkRepositoryParserTests
{
    // Realistic excerpt of Google's repository2-1.xml.
    private const string RepositoryXml = """
        <?xml version="1.0" encoding="UTF-8"?>
        <sdk:sdk xmlns:sdk="http://schemas.android.com/sdk/android-repo/repository2/01">
          <sdk:remotePackage path="cmdline-tools;latest">
            <sdk:description>Android SDK Command-line Tools (latest)</sdk:description>
            <sdk:revision><sdk:major>12</sdk:major><sdk:minor>0</sdk:minor><sdk:micro>0</sdk:micro></sdk:revision>
            <sdk:archives>
              <sdk:archive>
                <sdk:host-os>windows</sdk:host-os>
                <sdk:host-arch>x86_64</sdk:host-arch>
                <sdk:complete>
                  <sdk:url>commandlinetools-win-11076708_latest.zip</sdk:url>
                  <sdk:size>131234567</sdk:size>
                  <sdk:checksum type="sha1">0123456789abcdef0123456789abcdef01234567</sdk:checksum>
                </sdk:complete>
              </sdk:archive>
              <sdk:archive>
                <sdk:host-os>linux</sdk:host-os>
                <sdk:host-arch>x86_64</sdk:host-arch>
                <sdk:complete>
                  <sdk:url>commandlinetools-linux-11076708_latest.zip</sdk:url>
                  <sdk:size>140000000</sdk:size>
                  <sdk:checksum type="sha1">fedcba9876543210fedcba9876543210fedcba98</sdk:checksum>
                </sdk:complete>
              </sdk:archive>
            </sdk:archives>
          </sdk:remotePackage>
          <sdk:remotePackage path="system-images;android-34;google_apis_playstore;x86_64">
            <sdk:description>Google Play</sdk:description>
            <sdk:archives>
              <sdk:archive>
                <sdk:host-os>windows</sdk:host-os>
                <sdk:host-arch>x86_64</sdk:host-arch>
                <sdk:complete>
                  <sdk:url>system-images/android-34/google_apis_playstore/x86_64-34_r12.zip</sdk:url>
                  <sdk:size>1100000000</sdk:size>
                  <sdk:checksum type="sha1">aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa</sdk:checksum>
                </sdk:complete>
              </sdk:archive>
            </sdk:archives>
          </sdk:remotePackage>
        </sdk:sdk>
        """;

    [Fact]
    public void ParseComponents_FindsAllArchivesForPackage()
    {
        IReadOnlyList<SdkComponent> components =
            SdkRepositoryClient.ParseComponents(RepositoryXml, "cmdline-tools;latest");

        Assert.Equal(2, components.Count);
        Assert.All(components, c => Assert.Equal("cmdline-tools;latest", c.Path));
    }

    [Fact]
    public void ParseComponents_WindowsArchiveHasCombinedUrlSizeAndChecksum()
    {
        IReadOnlyList<SdkComponent> components =
            SdkRepositoryClient.ParseComponents(RepositoryXml, "cmdline-tools;latest");

        SdkComponent windows = components.Single(c => c.HostOs == "windows");

        Assert.Equal("x86_64", windows.HostArch);
        Assert.Equal(
            "https://dl.google.com/android/repository/commandlinetools-win-11076708_latest.zip",
            windows.ArchiveUrl);
        Assert.Equal(131234567, windows.SizeBytes);
        Assert.Equal("0123456789abcdef0123456789abcdef01234567", windows.ChecksumSha1);
        Assert.Equal("12.0.0", windows.Version);
    }

    [Fact]
    public void ParseComponents_UnknownPackage_ReturnsEmpty()
    {
        IReadOnlyList<SdkComponent> components =
            SdkRepositoryClient.ParseComponents(RepositoryXml, "platform-tools");

        Assert.Empty(components);
    }

    [Fact]
    public void CombineUrl_RelativeAndAbsolute()
    {
        Assert.Equal(
            "https://dl.google.com/android/repository/foo.zip",
            SdkRepositoryClient.CombineUrl("foo.zip"));
        Assert.Equal(
            "https://example.com/foo.zip",
            SdkRepositoryClient.CombineUrl("https://example.com/foo.zip"));
        Assert.Equal(string.Empty, SdkRepositoryClient.CombineUrl(null));
    }
}
