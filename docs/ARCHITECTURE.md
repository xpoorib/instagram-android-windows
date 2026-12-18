# Architecture

The WPF application composes interfaces defined in Core with implementations in Infrastructure (process execution, JSON settings, downloads and logs), Android (SDK, AVD, emulator and ADB), Windows (system checks and integrations), and Diagnostics (health checks and bundles). The SDK tools and emulator are external processes; no Android emulator or Instagram UI is implemented here. Tests isolate services where hardware or external downloads would otherwise be required.

The setup wizard orchestrates environment detection, downloading, package installation, AVD creation and boot. Settings live in local JSON and should not contain Instagram credentials. Diagnostic bundles can contain sensitive local details; review before sharing. An Android virtual device stores its own state and account data independently from desktop settings.

Important limitation: current automation and capability checks need verification against real Windows hardware and upstream tools. Unit and integration tests do not verify emulator startup, licensing flows, Play availability or Instagram functionality. Data deletion and installer behavior also require real-machine testing.
