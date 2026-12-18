using System;
using System.Diagnostics;

namespace InstagramRuntime.App.ViewModels;

/// <summary>About page: version, disclaimer, links.</summary>
public sealed class AboutViewModel : ViewModelBase
{
    public AboutViewModel()
    {
        Version = typeof(AboutViewModel).Assembly.GetName().Version?.ToString() ?? "1.0.0";
        OpenLinkCommand = new RelayCommand(parameter =>
        {
            if (parameter is string url && !string.IsNullOrWhiteSpace(url))
            {
                Process.Start(new ProcessStartInfo(url) { UseShellExecute = true });
            }
        }, _ => true);
    }

    public string Version { get; }

    public string Disclaimer =>
        "Instagram Runtime for Windows is an unofficial, third-party project. " +
        "It is not affiliated with, sponsored by, or endorsed by Instagram, Meta Platforms, Inc., or Google. " +
        "Instagram and the Instagram wordmark are trademarks of Meta Platforms, Inc. " +
        "Android, Google Play and the Android robot are trademarks of Google LLC. " +
        "This application runs the official Instagram Android app inside a managed Android virtual device; " +
        "it does not wrap, mirror or imitate the Instagram website, and it never handles your Instagram credentials.";

    public RelayCommand OpenLinkCommand { get; }
}
