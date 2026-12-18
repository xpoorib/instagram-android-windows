# Installation

This project is experimental. The installer and a clean Windows install have not yet been verified end to end. Use only artifacts from a trusted build, and examine the Actions result first. The installer is unsigned unless a distributor signs it separately.

Enable CPU virtualization in firmware and Windows Hypervisor Platform in Windows Features, then restart. Ensure sufficient memory and disk space. Run the installer or build from source using the README instructions. Launch the application and follow its setup wizard, reviewing the applicable upstream licenses yourself before accepting. SDK downloads require access to official upstream services and may fail behind a proxy or firewall.

Google Play requires a compatible image and a Google account. Install Instagram from Play inside the emulator, subject to availability and eligibility. An APK may be installed only if lawfully obtained from an authorized source. No APK or Play components are redistributed here. If setup fails, retain the logs and consult troubleshooting; this workflow has not been verified on a clean machine.

Uninstall from Windows Settings. The uninstaller preserves runtime data, including settings and any local AVD data. If you decide to remove it, first back up anything needed, close the emulator and manually remove only the directories you have identified. The shared folder may contain personal files.

## Known licensing limitation

The wizard links to the general SDK terms and, if you check its acceptance box, automatically answers yes to all prompts from `sdkmanager --licenses`. It does **not** display each individual license in the wizard. Do not use that acceptance action unless you have independently reviewed all applicable terms. This workflow requires improvement and has not been validated against current SDK licenses.
