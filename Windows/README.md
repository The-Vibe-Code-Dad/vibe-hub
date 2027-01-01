# VibeHub and Vibe Pad for Windows

VibeHub opens a shared game library with a personal Home screen for each player. Vibe Pad gives a controller desktop mouse and keyboard controls. Either application can run on its own.

[Latest changes](docs/patch-review.md) · [Earlier development changes](docs/source-update.md) · [What changed in 2.14.16](docs/guide-2.14.16.md) · [Code and flow review](docs/review-2.14.16.md) · [Version history](CHANGELOG.md)

## Build on Windows 10 version 2004 or newer, x64

Install the [.NET 10 SDK](https://dotnet.microsoft.com/download/dotnet/10.0) and the [WebView2 runtime](https://developer.microsoft.com/microsoft-edge/webview2/). From a PowerShell window in this source directory run `.\Build.ps1` or use these commands.

```powershell
./Get-SDL.ps1
dotnet publish Hub -c Release -o Release\local
dotnet publish Pad -c Release -o Release\local
```

Get-SDL.ps1 retrieves the SDL2 x64 runtime from the official release, checks the pinned SHA-256 digest and stages the library and notice for the build. Build.ps1 calls it automatically. Keep SDL2.dll and README-SDL.txt beside the applications. A build without SDL is limited to XInput on Windows.

Build.ps1 writes to `Release\<version>`. The direct commands write to `Release\local`. Keep both executables, the ui folder and the runtime files together. A prebuilt copy needs the .NET 10 Desktop Runtime for x64 and WebView2. Run VibeHub.exe to open the library and VibePad.exe to show desktop control settings.

### Verify the build

Run `./Tests/Run.ps1` in PowerShell 7 for the native checks. Each run uses a temporary profile under `work`. For the interface tests, use Node.js 20 or later, Playwright and Microsoft Edge. Run `node Tests/flow.test.cjs`, `node Tests/back-navigation.test.cjs` and `node Tests/guide-button.test.cjs`. If the sibling Linux source is present, the first two commands also check its interface. See [the review](docs/review-2.14.16.md) for test limits.

## Set up a library

Open **Library → ROM folders** to browse by system. Choose **More systems** to see empty folders, accepted names and formats. Link the parent of the system folders once with subfolders enabled. For example, `genesis`, `Sega gen` and `megadrivejp` all appear under **Sega Genesis (Mega Drive)**. Use **Apps and launchers** for systems that need a program. See the [scanner review](docs/scan-review.md#rom-folder-layout).

On a fresh install, choose your avatar, then open **Library setup**. Reopen it at **Settings → Library → Setup**. The setup is shared across the current Windows user's player profiles. A clean install starts with no linked locations, launchers, platform handlers or enabled integrations. A previously saved library remains in place. A local upgrade snapshot, if available, appears as **Use previous**.

1. **Game folders** opens the Windows folder picker. Select one or more folders or drives together. Choose **Add more folders** to include another location. Use **Scan options** to specify a platform or exclude subfolders. Optionally enable Steam or ES-DE and browse to their data folders. Use **Relink** if the game directory moved.
2. **Emulators & apps** shows known emulators detected in your game folders. Use **Add emulator folders** for additional program locations. You can opt into checking desktop and Start menu shortcuts. Choose **Add** next to an app for Quick launch. These checks do not launch programs.
3. **Scan & review** shows game counts and choices for the platforms found. Select **Options** to check an executable or RetroArch core and choose one. A program that exists on disk may still need firmware or other setup. Finish saves the shared library. Skip leaves a fresh library empty. B returns to the previous step.

**Changing drives.** Scan the original drive while it is connected. In **Settings → Library**, choose **Unlink** to remove its games from the shared list. Files stay on disk. Unplugging a drive keeps it listed offline. Your profile can [keep its game history](docs/scan-drive-review.md) on a matching copy in another scanned folder once you unlink the original drive.

For a new PC, choose **Settings → Library → Export map**. Copy the games separately, then select **Import folder map** in setup and link each row to its new folder. A private `.vibefolders` file contains paths and scan options for game folders only. Import a player backup separately for favorites and history. Keep the folder structure and filenames intact. Separate save links may need to be updated. Steam and ES-DE are separate integrations.

The packaged [catalog](ui/emulators.json) defines folder aliases, recognized extensions, executable names, arguments and core suggestions without machine paths. Player choices and detected paths stay in local settings. See the [setup decisions](docs/setup.md), [glossary](GLOSSARY.md) and [folder identity decision](docs/adr/0001-portable-game-folders.md).

## Setup and controller tips

- Desktop controls default to mouse only. Review **Vibe Guide → More → Overlay priority** to change this. If moving the pointer also changes the highlighted item, review **Windows controller navigation** on the same page. That change requires administrator approval and affects all Windows users. [Setup, limits and undo](docs/overlay-priority.md)

- In **Settings → Emulators**, choose **Review setup** to see missing choices, skip groups and confirm the total. Choose a configured system and **Manage emulator** to repair it or restore your previous selection.
- Use **Library setup** to link the ROMs folder from an existing EmuDeck installation. Choose **Finish** to keep the link or **Cancel** to discard it.
- In **Firmware, BIOS & keys**, choose a file you supplied, check the destination and confirm the copy. Existing files stay in place. System updates still need installation in the emulator.
- With **App control** selected, center both sticks and move the left stick inside a utility pop-up to enable a click. To switch manually, open Vibe Guide with the controller logo or Ctrl + Alt + G, choose **Mouse control**, then release the buttons. Switch back with **App control**. Games and reserved media keep priority.

## Per-game resolution

Open an emulated game's **Title details → Upscaler** beside the emulator. Select **720p**, **1080p**, **1440p** or **4K** for the next launch. Choose **Player default** to remove the override. See [supported emulators and checks](docs/game-upscaler.md).

## Controller support

Open Vibe Pad’s Keyboard guide to see shortcuts for Xbox, PlayStation and Switch. Change Controller labels in Settings for an adapter. See the [shortcut table](docs/guide-2.4.3.md#controller-shortcuts). The examples below use Xbox labels.

On a PC without a mouse, Vibe Pad can [show the pointer with VibeHub closed](docs/controller-pointer.md). Move the left stick to bring the arrow back after eight seconds of inactivity.

## Start playing

- In **Settings → System**, choose which apps should start when you sign in and whether Hub opens full screen.
- **Add games → Choose folders** opens the Windows directory picker. Select a folder or drive, include subfolders as needed and use Review files for uncertain matches. Unlinking leaves files on disk.
- **Add launcher** adds a trusted .exe or .lnk to Quick launch. Remove it in Settings → Library. Platform handlers are set in **Settings → Emulators**. Use `"{rom}"` for the selected file, `"{folder}"` for its parent folder or `{none}` to send no arguments. Only use programs you trust.
- **Settings → Appearance → Home menu** changes the current player's dashboard. Use left and right for categories and up and down for entries on the three classic menus. They are independent interfaces inspired by console navigation.
- In Hub, A opens a selection, B goes back, X toggles a favorite, Y shows details, LB and RB switch tabs and Menu opens quick controls. Use A or LT and RT to change a focused dropdown.
- On the desktop, the left stick moves the pointer, A clicks, B right-clicks, the right stick scrolls and X opens QWERTY. Automatic typing follows a controller click in a text field. Hold View and Menu to pause or resume. Press both sticks to return to Hub.

The default Purple Lounge wallpaper looks over the couch toward a coffee table with two controllers and an entertainment center with three consoles. The room extends behind the Home rows and fades toward the bottom of the screen. Choose a custom background under **Settings → Appearance → Home wallpaper**. Reset restores Purple Lounge for the active player.

## Customize Home

Choose **Customize Home** next to the first row or from the Quick panel. Move or hide rows, platforms and media apps for the current player. Scroll right for more systems and apps. See [Home controls and checks](docs/home-layout.md).

## Resume game

The default home menu shows up to four different games per player, ordered by the last time each game was in the foreground. Start games through VibeHub. Desktop launchers, apps, hidden titles and launches that never receive focus stay out of this row.

- **Resume** returns to a game still running. During play, press the controller logo or Ctrl + Alt + G and choose **Return to Hub**. Both stick buttons remain available to the game. RetroArch and Dolphin can pause on focus loss. A game that continues in the background can still advance or use the controller. Pause it first if needed. Live sessions require the game process to remain open.
- **Load state** opens a supported RetroArch or Dolphin checkpoint. Compatible RetroArch cores save when you exit cleanly. For a game outside the recent row, open it in Library and choose **Load my checkpoint**. To change players, choose your avatar and **Save & switch**. Hub verifies checkpoints and waits for exit. VibeHub uses a per-player, per-game state folder and a launch override. Managed RetroArch launches use private in-game saves. Dolphin launches in a separate user directory for each player. The separate VibeHub slots do not replace manual state slots from other sessions.
- **Reopen** starts a closed game. Use Continue or Load in the game's own menu. A saved time identifies the last modified save file. Played indicates that no save time was found.
- **Y → Link save** lets you select a file if automatic detection misses it. Choose Use private saves to remove the link. Ordinary save files and linked files stay in place. A local profile is not an isolated Windows or online gaming account.

VibeHub reads matching saves, adjacent thumbnails and supported embedded PNG or JPEG pictures. For other previews, it samples only the foreground game window using Windows Graphics Capture. Windows may outline the window. Capture can be unavailable for some games, in which case game art may appear. Settings → System has switches for previews and RetroArch checkpoints.

Under `%LOCALAPPDATA%\VibePC\Data\Resume`, generated window previews are replaced in place, up to four per player. The States subfolder holds actual checkpoints and must be backed up separately. The profile export excludes game saves, active processes, linked save paths and generated window captures.

## Console finder

PS4 and PS5 game directories can be detected from eboot.bin with sce_sys/param.sfo or sce_sys/param.json, or recognized CUSA and PPSA identifiers. Xbox Series X and S share a catalog. XVC files can be grouped using the selected platform, directory names or Scarlett hints. The scanner also checks MicrosoftGame.config. PC MSIXVC files are separate. Some packages may be updates or add-ons. Review ambiguous files before adding them.

Discovery does not establish compatibility. A compatible program and supported game format are required. No games, firmware, account data, emulator binaries or decryption keys are distributed.

## Profiles, privacy and versions

Player preferences, history, library sources and artwork stay in `%LOCALAPPDATA%\VibePC\Data`. Profiles share the installed library. Emulator and core preferences are saved separately. Sign-in settings are per Windows user. Online artwork searches and external links are optional. Export player data in Settings → System before changing machines.

For an upgrade, exit both apps first and keep the installation path stable. The VERSION file controls both executable versions and the settings displays. Update it and the changelog together for each release, build both applications and run `./Tests/Run.ps1`.

See the bundled license and credit files under ui and ui/platforms for Roboto, Lucide, WebView2 and ES-DE Linear. Console and application marks belong to their owners. This independent project is unaffiliated with the console makers.


## Earlier guides

<details>
<summary>Browse earlier Windows guides and release notes</summary>

## Version 2.14.15

[Using the compact Guide controls](docs/guide-2.14.15.md)

## Version 2.14.14

[Controlling a game and video](docs/guide-2.14.14.md) covers the Windows Guide, Plex, Grayjay and picture in picture.

## Version 2.14.13

[Review missing covers](docs/guide-2.14.13.md) in **Settings → Integrations**. Each saved cover opens the next game's search.

## Version 2.14.12

Find [Crunchyroll and HIDIVE](docs/guide-2.14.12.md) together under **Media → Choose apps → TV & movies**.

## Version 2.14.11

[Back and window controls](docs/guide-2.14.11.md) covers gamepad, keyboard and mouse navigation.

## Version 2.14.10

Open **Media → Choose apps** to select services. For linked players the **Grayjay** tile opens the chosen TV section by default. See [Media apps and TV mode](docs/guide-2.14.10.md) for controller shortcuts, supported sources and browser options.

## Version 2.14.9

[Grayjay TV sections](docs/guide-2.14.9.md) covers Following, live filters and the customizable left menu. Press Left from the first column and choose **Edit sections**.

## Version 2.14.8

[Media apps](docs/guide-2.14.8.md) shows how to add the Jellyfin desktop player on Windows. Plex has new artwork on Media and Quick launch.

## Version 2.14.7

[TV playback and live chat](docs/guide-2.14.7.md) covers video tiles, full-screen viewing, the right-side chat panel and translucent overlay.

## Version 2.14.6

The [TV guide](docs/guide-2.14.6.md) covers video-only picture in picture, controller shortcuts and Resume both. The [design review](docs/review-2.14.6.md) records decisions and test coverage.

## Version 2.14.5

[Full-screen Grayjay and media settings](docs/guide-2.14.5.md) covers the integrated TV player, website and Grayjay enhancements, and independent player updates.

## Version 2.14.4

[Returning to Grayjay](docs/guide-2.14.4.md) covers resuming playback and switching feeds in the same window.

## Version 2.14.3

[Grayjay TV](docs/guide-2.14.3.md) covers video sources, controller navigation and updates.

## Version 2.14.2

[Using full-screen video with an offline game](docs/guide-2.14.2.md) covers opening a player, returning to the game and switching controls on Windows.

## Version 2.14.1

[Game and player controls](docs/guide-2.14.1.md) explains how to keep the controller on your game while moving a show to another corner on Windows.

## Version 2.14.0

[Game stacks](docs/guide-2.14.0.md) explains how to choose a disc and find Switch updates and DLC under one cover.

## Version 2.13.2

Use the [controller in file and folder windows](docs/guide-2.13.2.md) to move the pointer, choose files and cancel.

## Version 2.13.1

[Dolphin launch fixes](docs/guide-2.13.1.md) explains the library filter and how to close a failed launch.

## Version 2.13.0

[Online artwork and connected services](docs/guide-2.13.0.md) covers directory scans, preview, privacy and provider setup.

## Version 2.12.4

[Media enhancements](docs/guide-2.12.4.md) covers app switches and how to restore player defaults.

## Version 2.12.3

[Your Apps & Games](docs/guide-2.12.3.md) covers the Quick launch row and grid.

## Version 2.12.2

[Quick launch](docs/guide-2.12.2.md) explains how to add, move or remove shortcuts.

## Version 2.12.1

[Controller pointer in Dolphin](docs/guide-2.12.1.md) covers menus and gameplay.

## Version 2.12.0

Open **Settings → Emulators → Recommended installs** for available downloads. See [Recommended installs](docs/recommended-installs.md) for 55 system recommendations, package sources and requirements.

## Version 2.11.11

Windows keeps the game in focus while the Guide creates a checkpoint. Dolphin uses borderless full screen with upscaling enabled. See [Saving and closing Dolphin](docs/guide-2.11.11.md).

## Version 2.11.10

[Emulator upscaling](docs/guide-2.11.10.md) fits supported games to the display. Each player can turn it off in Settings → Emulators.

## Version 2.11.9

[Media](docs/guide-2.11.9.md) shows just the app buttons. Hold or right-click an app for options.

## Version 2.11.8

[App options](docs/guide-2.11.8.md) explains hold, right-click and Quick launch removal.

## Version 2.11.7

See [Choosing which window receives controller input](docs/guide-2.14.14.md) for picture-in-picture controls.

## Version 2.11.6

See [Choosing which screen to control](docs/guide-2.11.6.md) for game and show controls in picture in picture.

## Version 2.11.5

See [Quick launch and leaving a game](docs/guide-2.11.5.md) for the controller overlay.

## Version 2.11.4

See [Xbox Series X|S and PS5 folder scanning](docs/guide-2.11.4.md) for mixed directories, game names, local artwork and results.

## Version 2.11.3 for Windows

See [Xbox button settings and Vibe Guide](docs/guide-2.11.3.md) for controller setup, automatic pause, battery alerts, picture in picture and audio outputs.

## Version 2.11.0 for Windows

[Play while watching](docs/guide-2.11.0.md) covers Shield HDMI capture, controller shortcuts, automatic game volume, per-game layout and resuming both windows.

## Version 2.10.4 for Windows

Start a game while watching a video. VibeHub moves the player to your preferred corner when the game opens. See [Keep watching while you play](docs/guide-2.10.4.md).

## Version 2.10.2

Use **Set up & launch** to repair an unassigned emulator or missing core. Title details fills the window. See the [launch and full-screen guide](docs/guide-2.10.2.md).

Press the controller logo button or Ctrl + Alt + G with Vibe Pad running. The [Vibe Guide instructions](docs/guide-2.10.1.md) cover picture in picture, audio outputs, Discord, the mini player and closing a game with a verified checkpoint.

## Version 2.9.0 for Windows

Start with the [2.9.0 setup and controller guide](docs/guide-2.9.0.md). It covers automatic Dolphin, mGBA and RetroArch checkpoints on Windows, manual Steam exits, Steam Cloud review, controller changes, the optional return prompt, the four recent games, recovery and manual exits.

Choose **Media** to manage streaming services and websites. Pin a tile to **Home → Quick launch** for direct access. See the [media and controller guide](docs/guide-2.6.0.md).

Choose a player before Home opens. On Windows and Linux, use Manage players to set an optional profile PIN. Review any backup failures before changing players. Installed games stay shared. Use your avatar to save and close compatible games before moving to the next player. See the [player guide](docs/guide-2.9.0.md) for supported saves and manual exit steps.

Vibe Pad can start by itself at sign-in. Turn on a paired controller whenever you’re ready, let the sticks center and release the buttons. Pad keeps looking for controllers while Hub is closed. See [background controls](docs/guide-2.5.1.md#use-pad-with-hub-closed).

Hub and Pad share a daily check for new versions. The same popup used for low battery shows **Update available** once per release. After a game exits unexpectedly, let go of the buttons and center both sticks before moving the pointer again. See the [recovery and update review](docs/controller-recovery-and-updates.md).

Use **Update** in Pad, **Check for updates…** in its tray menu, or **Menu → Update** or **Settings → System → Update** in Hub to check for a newer stable [GitHub release](https://github.com/The-Vibe-Code-Dad/vibe-hub/releases). Review the version and size, then confirm the download. See the [update guide](docs/guide-2.5.1.md) for installation and recovery and [packaging instructions](docs/releases.md) for release maintainers.

Open **Menu → What’s new** for patch notes. See the [release guide](docs/guide-2.9.0.md) and [Save & switch decisions](docs/handoff.md) for handoffs, clean exit backups, private saves, display presets and the test limits. The guide describes the optional Ludusavi Windows companion. A source build can point to a separate installation.

</details>
