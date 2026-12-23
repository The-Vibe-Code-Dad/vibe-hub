# VibeHub and Vibe Pad for Linux · 2.14.16

Enable **Vibe Pad → Start at sign-in** to use a paired controller after desktop login with Hub closed. Pad checks for new controllers in the background and retries if input services start late. Release the buttons and center the sticks after turning the controller on. On Wayland, you may still need to approve **Connect desktop** for each session.

The Debian package targets Debian 12 and Ubuntu 24.04 desktop installations. It provides **VibeHub** and **Vibe Pad** in the applications menu. Both windows share one local session. New libraries begin empty.

## Streaming and Quick launch

Open **Media** and pin a service with the left face button or choose **Home → Add service**. Customize its browser, artwork and controls in the options menu. [Read the player and Media guide](../docs/guide-2.8.0.md).

WebKitGTK uses a separate browser context per player. Browser data lives under `$XDG_DATA_HOME/vibe-pc/Streaming` or `~/.local/share/vibe-pc/Streaming`. Install GStreamer plugins for local codec support. Protected content may require the service’s supported browser. Choose the built-in player or an installed Brave, Edge, Chrome, Chromium, Firefox or Vivaldi browser on your command path. Media settings include a preferred browser and optional enhancements. Different browser types have separate sign-ins. Use **Media → Controls** to check the controller layout.

On Wayland, allow **Connect desktop** in Vibe Pad. External media controls need reliable foreground identification from your desktop. If that is unavailable, try Built-in or X11. When a site ignores a shortcut, click the video first or change its Pad shortcuts. Press both sticks together to close the dedicated media window and return to Hub.

## Install the Debian package

Open a terminal in the directory containing the downloaded package.

```sh
sudo apt install ./VibeHub-2.14.16-Linux-all.deb
vibehub
```

Run the apps as your normal desktop user. To add optional desktop icons on desktops that display them, run `/usr/bin/python3 /usr/share/vibe-pc/linux/install.py --desktop-only`. Some desktops ask you to allow launching a new shortcut.

## Use the portable archive

Use the system Python 3.10 or later with PyGObject, GTK 3, WebKitGTK 4.1, the AT-SPI 2 introspection library, Python Xlib, SDL2 and xdg-utils. On Debian or Ubuntu, install those dependencies with the following command.

```sh
sudo apt install python3 python3-gi gir1.2-gtk-3.0 gir1.2-webkit2-4.1 gir1.2-atspi-2.0 python3-xlib libsdl2-2.0-0 xdg-utils libarchive-tools libsecret-tools at-spi2-core gstreamer1.0-plugins-good gstreamer1.0-libav
tar -xzf VibeHub-2.14.16-Linux.tar.gz
cd VibeHub-2.14.16-Linux
./vibehub
```

Use `./vibepad` for desktop controls. To install the archive for just your account, run `/usr/bin/python3 linux/install.py --desktop` from the unpacked directory. The installer copies the files to `~/.local/opt/vibe-pc` and creates applications menu and desktop entries. Omit `--desktop` to install just the menu entries. Pick one installation method.

## Update Hub and Pad

Choose **Update** in Vibe Pad or **Menu → Update** in VibeHub. Select a player if prompted. Hub and Pad check daily while an app is active. A four-second notice appears once per newer stable version. Finish games and backups before installing. Portable copies restart from the same writable directory. A Debian installation in `/usr/share/vibe-pc` downloads a verified package. Choose **Open installer & quit** and complete installation in the desktop package manager. If it opens an archive viewer, use **Show folder** to locate the package and run `sudo apt install ./VibeHub-<version>-Linux-all.deb` from that directory with the downloaded filename. Restart VibeHub after installation.

The package stays in a private directory under `$XDG_CACHE_HOME/vibe-pc` or `~/.cache/vibe-pc`. Read the [update guide](../docs/guide-2.5.1.md) for details.

## Set up games

1. Choose one or more game folders, including mounted drives. Select Steam or ES-DE only if you want those libraries. To migrate a Windows library, export a folder map from **Settings → Library** on Windows. Copy your files separately. Use **Import folder map** and match the folders on Linux, keeping names and subfolders unchanged. Import the player backup under **Settings → System** for favorites and history.
2. Hub detects known emulators in selected game folders. Choose **Add emulator folders** to include one or more extra directories. Enable **Check installed commands** to look on your PATH. Choose trusted emulator folders to find portable programs and executable AppImages. Use **Add launcher** to pick a Linux executable or trusted .desktop entry. A Flatpak .desktop entry can open an app. Flatpak emulator command lines need a compatible executable wrapper with access to your game folders.
3. Choose **Scan & review**, then **Options** beside each platform. Choose a native emulator, an installed RetroArch .so core, or your own program. Windows .exe programs, DLLs, launch arguments, saves and emulator binaries do not transfer through a folder map. Choose **Install & use** for supported downloads on x86-64. Dolphin uses an AppImage and needs a compatible desktop. See [Recommended installs](../docs/recommended-installs.md).
4. Finish setup. Reopen it in **Settings → Library → Setup**. In **Settings → System** choose full-screen launch and whether each app starts at desktop sign-in.

## Controller and desktop

- Use a connected SDL2 game controller. The D-pad or left stick navigates Hub. A selects, B goes back, and Menu opens quick controls. In file dialogs with desktop controls active, use the left stick and A. Without desktop permission, use the D-pad, bumpers and Menu to confirm a folder.
- In Vibe Pad, the left stick moves the pointer, A or RT clicks, B right-clicks, the right stick scrolls, and X opens QWERTY. On the keyboard, A types, X erases, Y inserts space, LB shifts once, LT toggles Caps, RB or Menu sends Enter and B dismisses. These examples use Xbox labels. Open the [shortcut table](../docs/guide-2.4.3.md#controller-shortcuts) for PlayStation and Switch. Vibe Pad settings can override labels for a controller adapter. Hold View and Menu to pause desktop controls.
- On X11, desktop control uses XTest. Automatic typing follows a controller click into an editable field exposed by AT-SPI. A physical mouse click alone does not request the keyboard. Use X when an app does not expose focus or a field already has focus. Automatic opening also requires input-source verification. A second click or a focus change cancels a pending request.
- On Wayland, open Vibe Pad and select **Connect desktop**. Approve pointer and keyboard access through a compatible Remote Desktop portal. Your desktop can deny or limit injection, focus changes and keyboard overlays. Hub navigation uses SDL directly. If global control is unavailable, use an X11 login session. No root access or permanent input-device permission is required.
- Press both sticks to bring Hub back while leaving a launched game running. Pause the game first. This does not freeze the process. X11 can reactivate a directly launched game window. On Wayland you may need the desktop switcher. Launchers that detach, including Steam, may require reopening the game through the launcher and a manual exit check. Returns without verified foreground activity are recorded separately from play time.
- The four most recent games use available save images or game art. On X11, VibeHub can capture a matching foreground game window from a directly launched process. A new capture replaces the previous image. Wayland uses local images. Linked saves and compatible RetroArch states can be used independently of captures.

## Save & switch and add-ons

Cancel has initial focus. Confirm the game list before switching. After a full restart, surviving games require a manual save and quit because the original control channel closed. Review failed backups before handing over the PC.

See the [player guide](../docs/guide-2.8.0.md). Set an optional PIN in Manage players. Enable Ask on return in Settings → System if you share this PC. Select a player at startup and use the avatar to switch. Your personal settings and saves stay separate while the installed game catalog is shared.

The [2.4.3 guide](../docs/guide-2.4.3.md) covers private saves, supported handoffs, local thumbnails and achievements. Use **Menu → Add-ons & recovery** to select Linux Ludusavi or install it on your PATH. The Debian and portable packages do not bundle an emulator or Ludusavi. Hub can confirm a second quit request over RetroArch’s private input after a successful save. For unsupported sessions use the game’s own menu to save and quit. A Wayland compositor can prevent foreground activation and the hotkey retry.

## Data and removal

Profiles, artwork, sources and generated previews live under `$XDG_DATA_HOME/vibe-pc`, normally `~/.local/share/vibe-pc`. Keep backups of saves and states separately. To quit the background session run `vibehub --quit` or use the portable launcher with the same flag. Turn off both sign-in switches before removing the application. Remove the Debian package with `sudo apt remove vibe-pc`. The package does not remove personal data.

## Development

From the source root run `python3 linux/test_linux.py` for isolated library tests and `python3 linux/test_release.py` for release regression tests. Run `python3 linux/test_pad.py`, `python3 linux/test_profiles.py` and `python3 linux/test_flow.py` for controller, player and handoff tests. Run `python3 linux/build.py` to create both Linux packages under Release. The native host serves the shared interface in WebKitGTK using a private URI scheme. No HTTP server is required. Linux emulator names are in `linux/programs.json`, with core and format rules in `ui/emulators.json`.
