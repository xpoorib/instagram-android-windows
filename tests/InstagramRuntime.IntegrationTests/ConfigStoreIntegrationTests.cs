using System.IO;
using InstagramRuntime.Android;
using InstagramRuntime.Core.Enums;
using InstagramRuntime.Core.Models;
using InstagramRuntime.Infrastructure;
using Xunit;

namespace InstagramRuntime.IntegrationTests;

/// <summary>End-to-end persistence test with the real JSON store on disk.</summary>
public sealed class ConfigStoreIntegrationTests
{
    [Fact]
    public void SaveLoad_ThroughRealFile_PreservesSettings()
    {
        string dir = Path.Combine(Path.GetTempPath(), "irg-it-" + System.Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dir);
        try
        {
            string path = Path.Combine(dir, "settings.json");
            var logger = new FileLogger(Path.Combine(dir, "logs"));
            var store = new JsonConfigStore(path, logger);

            var settings = new AppSettings
            {
                SdkRoot = RuntimePaths.DefaultSdkRoot,
                AvdName = "IntegrationTest",
                PerformanceProfile = PerformanceProfile.LowResource,
                FirstRunCompleted = true
            };
            store.Save(settings);

            AppSettings loaded = store.Load();
            Assert.Equal(settings.SdkRoot, loaded.SdkRoot);
            Assert.Equal(settings.AvdName, loaded.AvdName);
            Assert.Equal(settings.PerformanceProfile, loaded.PerformanceProfile);
            Assert.True(loaded.FirstRunCompleted);
        }
        finally
        {
            Directory.Delete(dir, recursive: true);
        }
    }
}
