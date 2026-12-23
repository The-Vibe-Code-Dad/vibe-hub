# VibeHub and Vibe Pad for Linux

VibeHub brings your games and applications together. Vibe Pad adds controller navigation, desktop pointer control and an on-screen keyboard. The apps share one local desktop session.

[Install and use the apps](linux/README.md) · [Latest changes](docs/patch-review.md) · [Earlier development changes](docs/source-update.md) · [What changed in 2.14.16](docs/guide-2.14.16.md) · [Code and flow review](docs/review-2.14.16.md) · [Changelog](CHANGELOG.md)

Choose **Update** in Vibe Pad or **Menu → Update** in VibeHub. Read the [update notice review](docs/update-notices.md) for details on the daily check and tests.

## Build from source

Run `python3 linux/build.py` from this directory. Find the Debian package and portable archive under `Release/2.14.16`. Use the [installation instructions](linux/README.md) for dependencies, desktop permissions and launch commands.

## First launch

Open **Library → ROM folders** to browse by system. Choose **More systems** to see empty folders, accepted names and formats. Link the parent of the system folders once with subfolders enabled. For example, `genesis`, `Sega gen` and `megadrivejp` all appear under **Sega Genesis (Mega Drive)**. Use **Apps and launchers** for systems that need a program. See the [scanner review](docs/scan-review.md#rom-folder-layout).

1. Open VibeHub, choose your player and select the folders you want to scan.
2. Add emulator folders as needed. Check detected games, then select the program or core for each platform.
3. Select **Finish setup**. Open Library and choose a title. Reopen setup in **Settings → Library**.
4. Open Vibe Pad for desktop controls. On Wayland, choose **Connect desktop** and approve the system prompt.

**Changing drives.** Scan the original drive while it is connected. In **Settings → Library**, choose **Unlink** to remove its games from the shared list. Files stay on disk. Unplugging a drive keeps it listed offline. Your profile can [keep its game history](docs/scan-drive-review.md) on a matching copy in another scanned folder once you unlink the original drive.

## Optional setup

Choose **Settings → Emulators → Recommended installs**. Review the source and requirements for your system. **Install & use** selects that program for the current player. You can also select a compatible program already on the device. See [setup details](docs/recommended-installs.md).

## Per-game resolution

Open an emulated game's **Title details → Upscaler** beside the emulator. Select **720p**, **1080p**, **1440p** or **4K** for the next launch. Choose **Player default** to remove the override. See [supported emulators and checks](docs/game-upscaler.md).

## Customize Home

Choose **Customize Home** next to the first row or from the Quick panel. Move or hide rows, platforms and media apps for the current player. Scroll right for more systems and apps. See [Home controls and checks](docs/home-layout.md).

## Switching players

Use the avatar to switch players. Save and quit any games that require a manual exit. Review failed backups before giving the controller to someone else. The game catalog is shared. Each player keeps their own favorites, personal layout and history.

Keep game saves and emulator states backed up separately from player exports. See the [glossary](GLOSSARY.md) for the different kinds of progress and the [Linux guide](linux/README.md) for data locations and recovery.
