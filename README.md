# TelePilot

[Polski](README.pl.md) · [Download](https://github.com/eleganckidenis/TelePilot/releases/latest)

TelePilot is a free, keyboard-friendly IPTV player for Windows and Mac. Use your own M3U or M3U8 playlists to watch live TV, browse the programme guide, save favourites and record shows. Catch-up is available when your IPTV provider supports it.

## Install

- **Windows 10 (22H2) or Windows 11, Intel/AMD:** Run the `win-x64-setup.exe` installer. Administrator access is required.
- **Windows 11, ARM64 (Snapdragon and other ARM processors):** Run the `win-arm64-setup.exe` installer.
- **macOS 14 or later, Apple Silicon:** Open the `Apple-Silicon.dmg` file and drag TelePilot to Applications.

The Windows installer is unsigned. The Mac app is signed ad hoc and has no Apple notarization. SHA-256 checksums are provided on the download page.

## Get started

1. On your first launch, choose a language. TelePilot uses the system language by default, with English as the fallback. To change it later, open **Settings**. On Mac, use **Save and Restart**. On Windows, save your choice and reopen TelePilot.
2. In **File → Playlist Manager**, add a playlist from a file or web address. This window opens automatically the first time you use TelePilot.
3. Choose a channel and press **Enter**. See **Help** for keyboard shortcuts.

**Original TS** records all available audio tracks in one file. When scheduling a recording, choose **Original TS** or **Audio**. In audio mode, select a track from the channel and set the file format in **Settings**.

TelePilot checks for a new release at startup. You can also use **Help → Check for Updates**. When an update is available, the window shows the version and release notes before you choose **Download** or **Later**. TelePilot verifies the downloaded package and lets you cancel or retry the transfer.

On Windows, TelePilot closes after downloading the update. Windows may ask for administrator approval. A progress window shows the installation and TelePilot reopens when it completes. Updates from 2.1.3 or earlier use that version's installation flow once. On Mac, click **OK** when the download is ready to open the disk image and quit TelePilot.

Older versions, including 2.0.2, show a notification only after downloading the complete installer. If no notification appears, you can install the latest version from the [download page](https://github.com/eleganckidenis/TelePilot/releases/latest).

On Windows, you can optionally extend the volume limit to 200% in playback settings. Enabling this does not increase the current volume; turn it up gradually, especially with headphones.

Network buffering adjusts automatically to playback conditions. When a stream ends or six reconnection retries fail, TelePilot returns to the channel list.

TelePilot does not provide channels, playlists or IPTV subscriptions.

[Changelog](CHANGELOG.md) · [Report an issue](https://github.com/eleganckidenis/TelePilot/issues) · [License](LICENSE) · [Support development](https://revolut.me/michao077)
