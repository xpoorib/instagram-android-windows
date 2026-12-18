using System.IO;
using InstagramRuntime.Android;
using InstagramRuntime.Core.Models;
using Xunit;

namespace InstagramRuntime.UnitTests;

public sealed class AvdConfigWriterTests
{
    [Fact]
    public void ApplyToConfigFile_UpdatesExistingKeysAndPreservesOthers()
    {
        using var temp = new TempDirectory();
        string config = Path.Combine(temp.Path, "config.ini");
        File.WriteAllLines(config, new[]
        {
            "AvdId=Test",
            "hw.ramSize=1024",
            "hw.cpu.ncore=1",
            "custom.key=keepme"
        });

        var hardware = new AvdHardwareProfile
        {
            RamMb = 3072,
            CpuCores = 4,
            ScreenWidth = 1080,
            ScreenHeight = 2400,
            ScreenDpi = 420,
            GpuMode = "angle_indirect"
        };

        AvdConfigWriter.ApplyToConfigFile(config, hardware);

        string[] lines = File.ReadAllLines(config);
        Assert.Contains("hw.ramSize=3072", lines);
        Assert.Contains("hw.cpu.ncore=4", lines);
        Assert.Contains("hw.lcd.width=1080", lines);
        Assert.Contains("hw.lcd.height=2400", lines);
        Assert.Contains("hw.lcd.density=420", lines);
        Assert.Contains("hw.gpu.mode=angle_indirect", lines);
        Assert.Contains("custom.key=keepme", lines);
        Assert.Contains("AvdId=Test", lines);
    }

    [Fact]
    public void BuildUpdates_DataPartitionFormattedAsGigabytes()
    {
        var hardware = new AvdHardwareProfile { DataPartitionBytes = 6L * 1024 * 1024 * 1024 };

        var updates = AvdConfigWriter.BuildUpdates(hardware);

        Assert.Equal("6G", updates["disk.dataPartition.size"]);
    }

    [Fact]
    public void ApplyToConfigFile_MissingFile_Throws()
    {
        using var temp = new TempDirectory();

        Assert.Throws<FileNotFoundException>(() =>
            AvdConfigWriter.ApplyToConfigFile(Path.Combine(temp.Path, "nope.ini"), new AvdHardwareProfile()));
    }
}
