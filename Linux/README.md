# VibeHub and Vibe Pad for Linux

VibeHub brings your games and applications together. Vibe Pad adds controller navigation, desktop pointer control and an on-screen keyboard. The apps share one local desktop session.

[Install and use the apps](linux/README.md) · [What changed in 2.14.16](docs/guide-2.14.16.md) · [Code and flow review](docs/review-2.14.16.md) · [Changelog](CHANGELOG.md)

## Build from source

Run `python3 linux/build.py` from this directory. Find the Debian package and portable archive under `Release/2.14.16`. Use the [installation instructions](linux/README.md) for dependencies, desktop permissions and launch commands.

## First launch

1. Open VibeHub, choose your player and select the folders you want to scan.
2. Add emulator folders as needed. Check detected games, then select the program or core for each platform.
3. Select **Finish setup**. Open Library and choose a title. Reopen setup in **Settings → Library**.
4. Open Vibe Pad for desktop controls. On Wayland, choose **Connect desktop** and approve the system prompt.

## Switching players

Use the avatar to switch players. Save and quit any games that require a manual exit. Review failed backups before giving the controller to someone else. The game catalog is shared. Each player keeps their own favorites, personal layout and history.

Keep game saves and emulator states backed up separately from player exports. See the [glossary](GLOSSARY.md) for the different kinds of progress and the [Linux guide](linux/README.md) for data locations and recovery.
