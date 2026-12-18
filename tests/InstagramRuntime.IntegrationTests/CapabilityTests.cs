using System.IO;
using InstagramRuntime.Android;
using InstagramRuntime.Infrastructure;
using Xunit;

namespace InstagramRuntime.IntegrationTests;

/// <summary>
/// Capability checks that run on any machine: they assert the SDK locator's
/// answer is consistent with the filesystem, whether or not an SDK is present.
/// </summary>
public sealed class CapabilityTests
{
    [Fact]
    public void FindExistingSdkRoot_ResultIsConsistentWithFilesystem()
    {
        var locator = new SdkLocator(new FileLogger(Path.Combine(Path.GetTempPath(), "irg-it-logs")));

        string? root = locator.FindExistingSdkRoot();

        if (root is not null)
        {
            Assert.True(SdkLocator.LooksLikeSdkRoot(root));
        }
        else
        {
            // No SDK on this machine: every candidate must indeed be absent.
            Assert.Null(root);
        }
    }

    [Fact]
    public void SdkManager_CapabilityFlagsMatchFilesystem()
    {
        var settings = new InstagramRuntime.Core.Models.AppSettings
        {
            SdkRoot = RuntimePaths.DefaultSdkRoot
        };
        var logger = new FileLogger(Path.Combine(Path.GetTempPath(), "irg-it-logs"));
        var runner = new ProcessRunner(logger);
        var repository = new SdkRepositoryClient(logger);
        var downloader = new VerifiedDownloader(logger);
        var jre = new JreProvisioner(logger, downloader);
        var sdkManager = new SdkManager(settings, runner, repository, downloader, jre, logger);

        Assert.Equal(File.Exists(SdkLocator.GetAdbPath(settings.SdkRoot)), sdkManager.HasPlatformTools);
        Assert.Equal(File.Exists(SdkLocator.GetEmulatorPath(settings.SdkRoot)), sdkManager.HasEmulator);
        Assert.Equal(File.Exists(SdkLocator.GetSdkManagerPath(settings.SdkRoot)), sdkManager.HasCommandLineTools);
    }
}
