# VibeHub & Vibe Pad 2.5.1

**Windows x64 and Linux · Background controller detection**

Open **Menu → What’s new** or **Settings → System** to check the running version. The same version number covers Hub, Pad and both Linux packages.

## Use Pad with Hub closed

1. In Vibe Pad settings, turn on **Start with Windows** or **Start at sign-in** on Linux. Hub has a separate sign-in switch. Closing the Pad window leaves background controls running. Choosing **Exit Vibe Pad** stops them until you start Pad or sign in again.
2. Pair a Bluetooth controller in the operating system once, or connect it by USB. After signing in you can turn it on at any time. Let the sticks center and release all buttons and triggers. Try moving the left stick on the desktop.
3. On Windows, hover over the Vibe Pad tray icon to check for **Waiting for controller**, a connected controller family, or **Paused**. If paused, select **Resume desktop controls** in the tray menu. Game mode can also pause mouse controls while you play.
4. If Pad keeps waiting, first check that the operating system shows the controller as connected. On Linux with Wayland, open Pad and approve **Connect desktop** when prompted. See the Linux guide for desktop permissions.

Pad retries when controller services are late at sign-in. Windows also checks on device changes and wake. Buttons already held when the device connects have to be released before use.

## Update from GitHub

1. Open **Menu → Update** in the quick panel. You can also use **Settings → System → Update** or **What’s new → Update**. In Vibe Pad, choose **Update** next to **VibeHub**. Select a player in Hub if prompted. The two apps share a daily check for stable releases. A four-second notice appears once per new matching version. It leaves the controller and keyboard focused where they were. Check manually at any time if you missed it.
2. Review the installed version, available version and download size. Choose **Later** to return without downloading. Finish your games and wait for scans and backups to finish before installing. Keep a separate copy of important saves.
3. On **Windows or portable Linux**, choose **Install & restart**. Hub checks the download against GitHub’s SHA-256, stages the files in the application folder and restarts in place. On **Debian**, choose **Download update**, then **Open installer & quit**. Approve the installation in the system package manager and reopen Hub. **Show folder** locates the downloaded package if you prefer to install it manually.

The button checks the [latest stable VibeHub release](https://github.com/The-Vibe-Code-Dad/vibe-hub/releases). A version branch or source archive alone will not trigger an update. If no release is published, the message explains that no stable download is available. If GitHub is unavailable or verification fails, check your connection and choose **Check again**. Your current apps stay in place.

The app directory must be writable for an in-place update. Download the matching package manually if your installation is read-only. Windows and portable Linux keep replaced files under `.vibe-update-…/previous` in the app directory and attempt to restore them if replacement or restart fails. If recovery is needed, exit Hub and Pad and copy the files from that folder back to the installation, preserving subfolders. After confirming a successful update, you can remove the corresponding hidden update folder while both apps are closed. Player profiles and saves are stored separately.

## Start here

- **Windows** — Open VibeHub from the desktop. For a portable copy, extract the entire Windows ZIP and keep both programs and their supporting folders together. You need .NET 8 Desktop Runtime x64 and WebView2.
- **Linux** — Install the Debian package with `sudo apt install ./VibeHub-2.5.1-Linux-all.deb` or unpack the portable archive and run `./vibehub`. The portable version needs Python, GTK 3, WebKitGTK 4.1, Xlib and SDL2. See the Linux guide for the full list.
- **First use** — Select your own game and emulator folders. Use the review step to choose programs and cores. No ROMs, BIOS files or emulator downloads are included.
- **Controller-only start** — Turn on both sign-in switches and full screen under **Settings → System**. Use the left stick and A in Windows folder dialogs. On Wayland, grant the desktop portal access from Vibe Pad if needed. Hub navigation also works without desktop access.

## Controller shortcuts

Pair your controller in the operating system and press a button. With more than one controller connected, press a button on the one you want to use. Stick movement alone will not change the active controller. Release held buttons after connecting. Open **Vibe Pad → Controls → Keyboard** for a live guide. The Hub footer and the QWERTY strip use the same button positions.

| Action | Xbox | PlayStation | Switch |
| --- | --- | --- | --- |
| Open QWERTY on the desktop | X | Square □ | Y |
| Desktop click or drag | A or RT | Cross × or R2 | B or ZR |
| Select in Hub or type a key | A | Cross × | B |
| Backspace, hold to repeat | X | Square □ | Y |
| Space | Y | Triangle △ | X |
| Shift for the next character | LB | L1 | L |
| Toggle Caps | LT | L2 | ZL |
| Enter | RB or Menu | R1 or Options | R or + |
| Back or hide keyboard | B | Circle ○ | A |

Use the D-pad or left stick to move between keys. Caps changes letters on the on-screen keyboard until it closes. It leaves the operating system’s Caps Lock alone. These shortcuts apply while QWERTY is visible. Your game keeps its own mapping. Linux players using the previous layout should note that Space moved to the top face button and Shift moved to the left bumper.

**Vibe Pad → Settings → Controller labels** defaults to **Automatic**. USB adapters, Steam Input or other translation tools may report a different model. Choose Xbox, PlayStation or Nintendo Switch if needed. This changes the labels for the desktop account and keeps actions in the same physical positions. Choose Automatic to resume detection. Some controllers expose only a generic device. A single Joy-Con lacks some controls. Use a paired controller for the full shortcut set.

Windows packages include the [SDL2 2.32.10 controller runtime](https://github.com/libsdl-org/SDL/releases/tag/release-2.32.10). Windows uses XInput if SDL cannot supply a controller. Linux uses the distribution’s SDL2. The [SDL controller type](https://wiki.libsdl.org/SDL2/SDL_GameControllerGetType) and vendor or device name identify the family. The [position setting](https://wiki.libsdl.org/SDL2/SDL_HINT_GAMECONTROLLER_USE_BUTTON_LABELS) keeps the bottom face button consistent on Switch.

**Testing** covered a connected Xbox controller on Windows, virtual Xbox, DualSense and Switch Pro inputs, switching, disconnection, keyboard commands and on-screen button guides. Debian ran the controller tests in a virtual machine. Physical PlayStation and Switch hardware, Bluetooth pairing and end-to-end interaction with every desktop app remain unverified.


## Find games and emulators together

1. Open **Add games → Choose folders** or **Settings → Library → Setup**. Use Ctrl or Shift in the native picker for multiple folders in one location. With a controller, pick a folder and use **Add more folders** for the next drive. Include subfolders is on by default. Use **Options** in setup to change it per folder.
2. Check the detection summary. If your emulators live elsewhere, use **Add games → Add emulator folders** or choose **Add emulator folders** in setup. Pick one or more directories. Extra emulator folders include subfolders and stay separate from game locations.
3. Use **Scan again** in Emulators & apps after installing a new program. Choose **Scan & review** and open a platform’s **Options** to confirm the trusted program or RetroArch core. Choose **Finish setup** to save the draft. Cancel discards it. **Add games → Choose folders** outside setup saves the selection immediately.
4. A matching filename does not guarantee compatibility. Windows looks for known executable names. Linux expects executable programs or supported AppImages. Check Windows shortcuts or Linux installed commands separately if needed. Existing launch choices and Quick launch stay unchanged until you edit them.

## Let another player take over

1. Pause the game and press both sticks to return to Hub when possible. Returning to Home leaves a game running. A screenshot is a preview only.
2. Select the next local player and open the same or a different game. For a supported RetroArch session, choose **Save & switch**. The first player can be away.
3. Hub requests a fresh state for the original player and checks it before asking the game to exit. The second title starts after a successful exit. Failure leaves the new launch on hold. If the first game stays open, save and quit from the game itself. A different title can also run alongside it using **Keep running & launch**.
4. To return later, choose **Load state** on the original player’s card. For titles outside the four most recent games, select the game in the library and choose **Load my checkpoint**. **Start without checkpoint** keeps a previous copy and lets the game load its own in-game saves. For a recovery copy open **Y → Overview → Save & backup → Recover last checkpoint**. Choose the last handoff or previous state. Keep using the original core and version.

**Windows** uses the launched RetroArch window’s [native Save State action](https://github.com/libretro/RetroArch/blob/v1.17.0/gfx/common/win32_common.c#L738-L799). This works while minimized on the tested build. A session override enables RetroArch’s menu, which may appear in windowed mode. The main configuration stays unchanged. Builds without a recognizable menu may need a manual save.

**Linux** uses the managed child’s private input pipe. It can retry the save on a verified foreground X11 game window with F2. If the first quit request needs confirmation, Hub sends a second request to that session after checking the player again. Wayland can block the window fallback.

**Limits** include unmanaged sessions, disabled Hub checkpoints, Hardcore safety, unsupported cores and unknown state formats. Hub checks the file structure before closing the game. Only a successful reload proves the core can read it. Try a disposable game first. If the core has changed, restore the original version or disable Hub checkpoints to start without the managed slot.


## Protect saves

| Control | What it does |
| --- | --- |
| Settings → System → Private RetroArch in-game saves | Opts this player into a separate save folder while managed checkpoints are enabled. Existing shared saves stay in place. Other emulators can still share saves. |
| Settings → System → Player backup | Exports all player profiles and imported art and music. Use Undo last profile restore to bring back the previous profiles. |
| Menu → Add-ons & recovery → Back up saves | Exports supported Hub states and private save files for all players. Select additional emulator saves or cancel the file picker to use only Hub files. Review the confirmation before saving the ZIP. |
| Recover to a new folder | Extracts a saves ZIP into a separate directory. Use Link save or the emulator’s own import function for the recovered files. An existing private checkpoint keeps priority over an external link. |
| Settings → Library → Export map | Transfers library locations and platform choices. Move the actual game files separately and keep their relative names. Relink each folder on the destination. Copy profile and save backups separately. |

Keep backups private. A profile separates preferences and Hub slots within a shared operating system account. It does not authenticate a person. Leave shared files untouched unless you recognize the game and player. Do not depend on a single automatic checkpoint.

## Add-ons

- **[Ludusavi](https://github.com/mtkennerly/ludusavi/releases/tag/v0.31.0)** — The Windows build here includes the checked x64 program in Tools. Linux checks the command path. Choose another trusted executable from **Add-ons & recovery**. Open Ludusavi once to update its game list. In a game’s **Save & backup**, enter the exact Ludusavi title and preview its files. Hub shows up to 50 filenames. It checks Ludusavi’s report for the selected game and nonempty save files. A registry-only report does not confirm a file backup. Each player can see the last result under **Save & backup**. Opt in to automatic local backups for that game after a tracked clean exit. Reopening the same game waits for an active backup. Canceling the next launch leaves the backup running. If it fails, check the files before trying again. Detached launchers can prevent exit detection. Use Ludusavi’s own custom game rules for missing folders, and test a restore on a disposable save. VibeHub passes the [local-only backup option](https://github.com/mtkennerly/ludusavi/blob/v0.31.0/docs/cli.md) to disable cloud sync.
- **[RetroArch artwork](https://docs.libretro.com/guides/roms-playlists-thumbnails/#thumbnail-folder-paths)** — Choose the thumbnails root. Local box covers, title screens and snapshots can fill gaps. Existing covers take priority. If a title is missing, check its filename and playlist spelling.
- **[RetroAchievements](https://api-docs.retroachievements.org/v1/get-game-info-and-user-progress)** — Choose **Y → Achievements → Sync progress**. Enter the username, numeric game ID and Web API key. The key is sent to RetroAchievements for that request and excluded from player storage. Progress is cached per player. Sync again after upgrading to see names and points for up to 500 achievements. Use LB and RB to switch between All, Unlocked, Locked and Hardcore. Use LT and RT to change pages. Turn on Hardcore safety to disable Hub state shortcuts, then enable [Hardcore in the emulator](https://docs.libretro.com/guides/retroachievements/) separately. This is a read-only progress display.

## Display and library

**Menu** switches between Standard, TV and Handheld. Each player can customize layout and tile size separately for each preset. In Edit order, select a tile with A, move it with the D-pad, confirm with A or cancel with B. Open multi-disc groups to choose a disc. Select mode lists individual files. Collections include Unplayed favorites and Recently added for the last 30 days. Games that predate version 2.4.0 take their initial scan date when first scanned by a newer version.

Use **Y → Overview → Launch check** to inspect the program, core and available metadata, set a per-game override and run a test. Detected PS4, PS5 and Xbox Series packages start as catalog entries. Confirm a successful test in Launch check. No emulator compatibility is implied by file discovery. Offline games from missing folders remain visible until the folder is removed. Reconnect and rescan or use Relink.

## Folder checks

Windows and Debian tests cover batches, duplicate paths, overlapping locations, top-level scans, AppImage or executable detection, cancellation or invalid selections and existing settings. The checks use disposable locations and test programs. Physical gamepad operation of the OS folder dialog remains unverified.

## Previous save and switch verification

- Windows passed library, profile, controller input and state recovery checks. Two minimized RetroArch 1.17.0 sessions using Nestopia created separate checkpoints and closed normally. Player A’s state reloaded after player B played. The test checked that each player’s file remained unchanged while the other played.
- Debian passed 18 regression checks, package extraction, portable desktop installation and GTK/WebKit startup. RetroArch 1.14 with Nestopia ran two handoffs and confirmed a reload using headless video and input.
- These checks used disposable NES content. They do not establish compatibility with other cores, fullscreen modes or every controller. Physical gamepad navigation through the full sequence and Wayland desktop permissions remain unverified.
- Windows backup checks used the Ludusavi 0.31.0 executable and isolated save files. Linux and Windows parsers agreed on 13 test reports. Achievement browsing and key handling used simulated responses. Live RetroAchievements account sync remains unverified.
