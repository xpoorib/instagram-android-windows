using System;
using System.Threading;
using InstagramRuntime.Windows;
using Xunit;

namespace InstagramRuntime.UnitTests;

public sealed class ClipboardServiceTests
{
    [Fact]
    public void GetText_OnMtaThread_ThrowsClearError()
    {
        // xUnit test threads run in the MTA; the service must refuse clearly.
        Assert.Equal(ApartmentState.MTA, Thread.CurrentThread.GetApartmentState());

        var service = new ClipboardService();
        Assert.Throws<InvalidOperationException>(() => service.GetText());
    }

    [Fact]
    public void SetAndGetText_OnStaThread_RoundTrips()
    {
        Exception? failure = null;
        string? roundTripped = null;

        var thread = new Thread(() =>
        {
            try
            {
                var service = new ClipboardService();
                service.SetText("instagram-runtime clipboard test");
                roundTripped = service.GetText();
            }
            catch (Exception ex)
            {
                failure = ex;
            }
        });
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        thread.Join(TimeSpan.FromSeconds(10));

        Assert.Null(failure);
        Assert.Equal("instagram-runtime clipboard test", roundTripped);
    }
}
