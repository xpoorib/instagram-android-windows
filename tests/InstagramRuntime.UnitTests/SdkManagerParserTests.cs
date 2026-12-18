using System.Collections.Generic;
using System.IO;
using InstagramRuntime.Android;
using Xunit;

namespace InstagramRuntime.UnitTests;

public sealed class SdkManagerParserTests
{
    [Fact]
    public void ParseInstalledPackages_ExtractsPackagePaths()
    {
        const string output = """
            Installed packages:
              platform-tools  | 35.0.0  | Android SDK Platform-Tools
              emulator        | 35.2.9  | Android Emulator
              system-images;android-34;google_apis_playstore;x86_64 | 34r12 | Google Play
            """;

        IReadOnlyList<string> packages = SdkManager.ParseInstalledPackages(output);

        Assert.Equal(new[]
        {
            "platform-tools",
            "emulator",
            "system-images;android-34;google_apis_playstore;x86_64"
        }, packages);
    }

    [Fact]
    public void ParseInstalledPackages_EmptyOutput_ReturnsEmpty()
    {
        Assert.Empty(SdkManager.ParseInstalledPackages(string.Empty));
    }

    [Fact]
    public void PackageToDirectory_MapsSemicolonsToFolders()
    {
        string dir = SdkLocator.PackageToDirectory(
            @"C:\sdk",
            "system-images;android-34;google_apis_playstore;x86_64");

        Assert.Equal(
            Path.Combine(@"C:\sdk", "system-images", "android-34", "google_apis_playstore", "x86_64"),
            dir);
    }

    [Fact]
    public void PackageToDirectory_SingleSegment()
    {
        Assert.Equal(Path.Combine(@"C:\sdk", "platform-tools"),
            SdkLocator.PackageToDirectory(@"C:\sdk", "platform-tools"));
    }
}
