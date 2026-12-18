using System.IO;
using InstagramRuntime.Core.Enums;
using InstagramRuntime.Core.Models;
using InstagramRuntime.Infrastructure;
using Xunit;

namespace InstagramRuntime.UnitTests;

public sealed class JsonConfigStoreTests
{
    [Fact]
    public void Load_MissingFile_ReturnsDefaults()
    {
        using var temp = new TempDirectory();
        var store = new JsonConfigStore(Path.Combine(temp.Path, "settings.json"), new FakeLogger());

        AppSettings settings = store.Load();

        Assert.NotNull(settings);
        Assert.False(settings.FirstRunCompleted);
        Assert.Equal(34, settings.ApiLevel);
    }

    [Fact]
    public void Save_ThenLoad_RoundTripsAllValues()
    {
        using var temp = new TempDirectory();
        string path = Path.Combine(temp.Path, "settings.json");
        var store = new JsonConfigStore(path, new FakeLogger());

        var original = new AppSettings
        {
            SdkRoot = @"C:\sdk",
            AvdName = "TestDevice",
            SystemImage = "system-images;android-34;google_apis_playstore;x86_64",
            EmulatorRamMb = 4096,
            EmulatorCpuCores = 8,
            ScreenWidth = 1440,
            ScreenHeight = 3200,
            ScreenDpi = 480,
            GpuMode = "host",
            PerformanceProfile = PerformanceProfile.HighPerformance,
            SharedFolderPath = @"C:\shared",
            ColdBoot = true,
            FirstRunCompleted = true,
            LicensesAccepted = true
        };

        store.Save(original);
        AppSettings loaded = store.Load();

        Assert.Equal(original.SdkRoot, loaded.SdkRoot);
        Assert.Equal(original.AvdName, loaded.AvdName);
        Assert.Equal(original.SystemImage, loaded.SystemImage);
        Assert.Equal(original.EmulatorRamMb, loaded.EmulatorRamMb);
        Assert.Equal(original.EmulatorCpuCores, loaded.EmulatorCpuCores);
        Assert.Equal(original.ScreenWidth, loaded.ScreenWidth);
        Assert.Equal(original.ScreenHeight, loaded.ScreenHeight);
        Assert.Equal(original.ScreenDpi, loaded.ScreenDpi);
        Assert.Equal(original.GpuMode, loaded.GpuMode);
        Assert.Equal(original.PerformanceProfile, loaded.PerformanceProfile);
        Assert.Equal(original.SharedFolderPath, loaded.SharedFolderPath);
        Assert.True(loaded.ColdBoot);
        Assert.True(loaded.FirstRunCompleted);
        Assert.True(loaded.LicensesAccepted);
    }

    [Fact]
    public void Save_IsAtomic_NoTempFileLeftBehind()
    {
        using var temp = new TempDirectory();
        string path = Path.Combine(temp.Path, "settings.json");
        var store = new JsonConfigStore(path, new FakeLogger());

        store.Save(new AppSettings());

        Assert.True(File.Exists(path));
        Assert.False(File.Exists(path + ".tmp"));
    }

    [Fact]
    public void Load_CorruptFile_ReturnsDefaultsAndQuarantines()
    {
        using var temp = new TempDirectory();
        string path = Path.Combine(temp.Path, "settings.json");
        File.WriteAllText(path, "{ this is not valid json !!!");
        var store = new JsonConfigStore(path, new FakeLogger());

        AppSettings settings = store.Load();

        Assert.NotNull(settings);
        Assert.False(settings.FirstRunCompleted);
        Assert.NotEmpty(Directory.GetFiles(temp.Path, "settings.json.corrupt-*"));
    }
}
