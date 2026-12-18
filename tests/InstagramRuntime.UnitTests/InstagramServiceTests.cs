using System.IO;
using System.Threading.Tasks;
using InstagramRuntime.Android;
using InstagramRuntime.Core.Enums;
using Xunit;

namespace InstagramRuntime.UnitTests;

public sealed class InstagramServiceTests
{
    [Fact]
    public async Task GetInstallStatus_Installed_ReturnsInstalled()
    {
        var adb = new FakeAdbClient();
        adb.InstalledPackages.Add("com.instagram.android");
        var service = new InstagramService(adb, new FakeLogger());

        InstagramInstallStatus status = await service.GetInstallStatusAsync();

        Assert.Equal(InstagramInstallStatus.Installed, status);
    }

    [Fact]
    public async Task GetInstallStatus_PlayStorePresent_ReturnsPlayStoreAvailable()
    {
        var adb = new FakeAdbClient();
        adb.InstalledPackages.Add("com.android.vending");
        var service = new InstagramService(adb, new FakeLogger());

        InstagramInstallStatus status = await service.GetInstallStatusAsync();

        Assert.Equal(InstagramInstallStatus.PlayStoreAvailable, status);
    }

    [Fact]
    public async Task GetInstallStatus_NothingInstalled_ReturnsPlayStoreMissing()
    {
        var service = new InstagramService(new FakeAdbClient(), new FakeLogger());

        InstagramInstallStatus status = await service.GetInstallStatusAsync();

        Assert.Equal(InstagramInstallStatus.PlayStoreMissing, status);
    }

    [Fact]
    public async Task OpenPlayStoreListing_UsesMarketUri()
    {
        var adb = new FakeAdbClient();
        var service = new InstagramService(adb, new FakeLogger());

        await service.OpenPlayStoreListingAsync();

        var started = Assert.Single(adb.StartedActivities);
        Assert.Equal("android.intent.action.VIEW", started.Action);
        Assert.Equal("market://details?id=com.instagram.android", started.Uri);
    }

    [Fact]
    public async Task InstallFromApk_NonApkFile_Throws()
    {
        var service = new InstagramService(new FakeAdbClient(), new FakeLogger());

        await Assert.ThrowsAsync<System.ArgumentException>(() =>
            service.InstallFromApkAsync("notes.txt"));
    }

    [Fact]
    public async Task InstallFromApk_MissingFile_Throws()
    {
        var service = new InstagramService(new FakeAdbClient(), new FakeLogger());

        await Assert.ThrowsAsync<FileNotFoundException>(() =>
            service.InstallFromApkAsync(@"C:\does\not\exist.apk"));
    }

    [Fact]
    public async Task InstallFromApk_ValidFile_DelegatesToAdb()
    {
        using var temp = new TempDirectory();
        string apk = Path.Combine(temp.Path, "instagram.apk");
        File.WriteAllText(apk, "fake apk bytes");

        var adb = new FakeAdbClient();
        var service = new InstagramService(adb, new FakeLogger());

        await service.InstallFromApkAsync(apk);

        Assert.Equal(new[] { apk }, adb.InstalledApks);
    }
}
