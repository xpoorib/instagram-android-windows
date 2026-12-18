# Instagram Android Runtime for Windows

An experimental, unofficial Windows desktop manager for the official Android SDK Emulator. It is intended to run the genuine Instagram Android app inside an Android virtual device, not a website or a simulated interface. **This project is not affiliated with or endorsed by Instagram, Meta, or Google.** Their names and trademarks belong to their respective owners.

> **Status: not production-ready.** A clean-machine installation, emulator boot, Google Play sign-in, Instagram installation and day-to-day use have not been verified. Automated builds and tests cannot substitute for that end-to-end Windows validation. Consult the Actions results for the current build status. Do not rely on this software for important data.

## Requirements

64-bit Windows 10/11, x64 processor with virtualization enabled in firmware, Windows Hypervisor Platform, adequate free RAM and disk space, and internet access to Google and other upstream providers. Android Emulator system images and Instagram have their own compatibility and licensing requirements. Hardware, GPU drivers, network policy and account eligibility can affect availability; performance is not guaranteed.

## Getting started

See [installation](docs/INSTALLATION.md) and [troubleshooting](docs/TROUBLESHOOTING.md). The setup wizard downloads Android SDK components; Android Studio is not required. Google Play images and Instagram are **not** bundled. Where available, sign into Google Play inside Android and install Instagram yourself. A user-provided APK workflow exists, but obtain software only from a source authorized to distribute it. Never enter your Instagram credentials into this desktop application; sign in only inside the official app.

The emulator is a separate application window. Android features including camera, notifications, media, orientation and Instagram capabilities depend on the emulator, Android image, account and app; none are guaranteed by this project.

## Build and test

On Windows, install .NET 8 SDK and run:

```powershell
dotnet restore InstagramRuntime.sln
dotnet build InstagramRuntime.sln -c Release
dotnet test InstagramRuntime.sln -c Release
```

CI also attempts a self-contained win-x64 publish and Inno Setup build. See [architecture](docs/ARCHITECTURE.md), [security](docs/SECURITY.md) and [contributing](docs/CONTRIBUTING.md). Tests use mocks for hardware-dependent services; passing them does not establish end-to-end functionality.

## Screenshots

No verified screenshots are available yet.

## Data and removal

Settings, logs and normally downloaded SDK data reside under `%LOCALAPPDATA%\InstagramRuntime`; the shared media folder defaults to `Pictures\InstagramRuntime`. The uninstaller preserves user data. Virtual devices may also have files outside these locations depending on your configuration. Back up Android data before any manual removal or reset.

The source is licensed under the [MIT License](LICENSE). Android SDK components, Google Play, and Instagram are separately licensed and are not included under this license.
