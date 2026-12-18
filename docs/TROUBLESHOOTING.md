# Troubleshooting

- **Virtualization unavailable:** enable VT-x/AMD-V in firmware and Windows Hypervisor Platform in Windows Features, then restart. Virtual machines may require nested virtualization. Check your organization's policies.
- **SDK download fails:** check access to Google's SDK servers and the JRE provider, disk space, proxy and firewall. Retry; do not replace downloads with untrusted binaries.
- **Emulator does not boot:** inspect Diagnostics and Logs, confirm the AVD image and hardware acceleration, and check GPU drivers and free resources. Preserve the AVD before any reset.
- **Play Store or Instagram unavailable:** availability depends on image, region, device compatibility and account. Use Play where available or a legitimately obtained APK; no proprietary files are bundled.
- **File transfer fails:** make sure Android has finished booting and ADB can see the intended device. Media indexing and app permissions can delay visibility.

Logs and diagnostic bundles may contain paths, device information or other sensitive information. Review before sharing. These steps are guidance, not a guarantee of recovery.
