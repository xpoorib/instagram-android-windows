using System.Collections.Generic;
using InstagramRuntime.Android;
using InstagramRuntime.Core.Models;
using Xunit;

namespace InstagramRuntime.UnitTests;

public sealed class AdbOutputParserTests
{
    [Fact]
    public void ParseDevices_ParsesAllStates()
    {
        const string output = "List of devices attached\nemulator-5554\tdevice\nemulator-5556\toffline\nabc123\tunauthorized\n";

        IReadOnlyList<AdbDevice> devices = AdbClient.ParseDevices(output);

        Assert.Equal(3, devices.Count);
        Assert.Equal("emulator-5554", devices[0].Serial);
        Assert.Equal("device", devices[0].State);
        Assert.True(devices[0].IsOnline);
        Assert.Equal("offline", devices[1].State);
        Assert.False(devices[1].IsOnline);
        Assert.Equal("unauthorized", devices[2].State);
    }

    [Fact]
    public void ParseDevices_EmptyOutput_ReturnsEmpty()
    {
        Assert.Empty(AdbClient.ParseDevices(string.Empty));
        Assert.Empty(AdbClient.ParseDevices("List of devices attached\n"));
    }

    [Fact]
    public void ParsePackageList_ExtractsPackageNames()
    {
        const string output = "package:com.instagram.android\npackage:com.android.vending\n";

        IReadOnlyList<string> packages = AdbClient.ParsePackageList(output);

        Assert.Equal(new[] { "com.instagram.android", "com.android.vending" }, packages);
    }

    [Fact]
    public void ParsePackageList_NoMatch_ReturnsEmpty()
    {
        Assert.Empty(AdbClient.ParsePackageList(string.Empty));
    }
}
