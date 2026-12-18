# VibeHub and Vibe Pad

A local game library and gamepad desktop controller for Windows and Linux. See the [Linux installation and controller guide](linux/README.md) for Debian packages, portable archives, desktop permissions and migrating game folders. See [VERSION](VERSION) for the current release and [CHANGELOG.md](CHANGELOG.md) for changes.

## Version 2.4.3

Open **Menu → What’s new** for patch notes. See the [release guide](docs/guide-2.4.3.md) and [Save & switch decisions](docs/handoff.md) for handoffs, clean exit backups, private saves, display presets and the test limits. The guide describes the optional Ludusavi Windows companion. A source build can point to a separate installation.

## Build on Windows 10 version 2004 or newer, x64

Install the [.NET 8 SDK](https://dotnet.microsoft.com/download/dotnet/8.0) and the [WebView2 runtime](https://developer.microsoft.com/microsoft-edge/webview2/). From a PowerShell window in this source directory run `.\Build.ps1` or use these commands.

```powershell
./Get-SDL.ps1
dotnet publish Hub -c Release -o Release\local
dotnet publish Pad -c Release -o Release\local
dotnet run --project Check -c Release
```

Get-SDL.ps1 retrieves the SDL2 x64 runtime from the official release, checks the pinned SHA-256 digest and stages the library and notice for the build. Build.ps1 calls it automatically. Keep SDL2.dll and README-SDL.txt beside the applications. A build without SDL is limited to XInput on Windows.

Build.ps1 writes to `Release\<version>`. The direct commands write to `Release\local`. Keep both executables, the ui folder and the runtime files together. A prebuilt copy needs the .NET 8 Desktop Runtime for x64 and WebView2. Run VibeHub.exe to open the library and VibePad.exe to show desktop control settings. The Check project creates sample files under work/test-library.

For an optional two-player Windows checkpoint test, run `dotnet run --project Check -c Release -- --test-retro "<RetroArch executable>" "<core DLL>" "<disposable ROM>"`. Use trusted local programs and a test game. This exercise opens RetroArch three times with temporary player folders under work. It checks clean exit, separate saves and the load confirmation in the emulator log.

## Set up a library

First launch opens **Library setup**. Reopen it at **Settings → Library → Setup**. The setup is shared across the current Windows user's player profiles. A clean install starts with no linked locations, launchers, platform handlers or enabled integrations. A previously saved library remains in place. A local upgrade snapshot, if available, appears as **Use previous**.

1. **Game folders** opens the Windows folder picker. Select one or more folders or drives together. Choose **Add more folders** to include another location. Use **Scan options** to specify a platform or exclude subfolders. Optionally enable Steam or ES-DE and browse to their data folders. Use **Relink** if the game directory moved.
2. **Emulators & apps** shows known emulators detected in your game folders. Use **Add emulator folders** for additional program locations. You can opt into checking desktop and Start menu shortcuts. Choose **Add** next to an app for Quick launch. These checks do not launch programs.
3. **Scan & review** shows game counts and choices for the platforms found. Select **Options** to check an executable or RetroArch core and choose one. A program that exists on disk may still need firmware or other setup. Finish saves the shared library. Skip leaves a fresh library empty. B returns to the previous step.

For a new PC, choose **Settings → Library → Export map**. Copy the games separately, then select **Import folder map** in setup and link each row to its new folder. A private `.vibefolders` file contains paths and scan options for game folders only. Import a player backup separately for favorites and history. Keep the folder structure and filenames intact. Separate save links may need to be updated. Steam and ES-DE are separate integrations.

The packaged [catalog](ui/emulators.json) defines folder aliases, recognized extensions, executable names, arguments and core suggestions without machine paths. Player choices and detected paths stay in local settings. See the [setup decisions](docs/setup.md), [glossary](GLOSSARY.md) and [folder identity decision](docs/adr/0001-portable-game-folders.md).

## Controller support

Open Vibe Pad’s Keyboard guide to see shortcuts for Xbox, PlayStation and Switch. Change Controller labels in Settings for an adapter. See the [shortcut table](docs/guide-2.4.3.md#controller-shortcuts). The examples below use Xbox labels.

## Start playing

- In **Settings → System**, choose which apps should start when you sign in and whether Hub opens full screen.
- **Add games → Choose folders** opens the Windows directory picker. Select a folder or drive, include subfolders as needed and use Review files for uncertain matches. Unlinking leaves files on disk.
- **Add launcher** adds a trusted .exe or .lnk to Quick launch. Remove it in Settings → Library. Platform handlers are set in **Settings → Emulators**. Use `"{rom}"` for the selected file, `"{folder}"` for its parent folder or `{none}` to send no arguments. Only use programs you trust.
- **Settings → Appearance → Home menu** changes the current player's dashboard. Use left and right for categories and up and down for entries on the three classic menus. They are independent interfaces inspired by console navigation.
- In Hub, A opens a selection, B goes back, X toggles a favorite, Y shows details, LB and RB switch tabs and Menu opens quick controls. Use A or LT and RT to change a focused dropdown.
- On the desktop, the left stick moves the pointer, A clicks, B right-clicks, the right stick scrolls and X opens QWERTY. Automatic typing follows a controller click in a text field. Hold View and Menu to pause or resume. Press both sticks to return to Hub.

The default Purple Lounge wallpaper looks over the couch toward a coffee table with two controllers and an entertainment center with three consoles. The Home menu keeps the TV and controllers visible above the first row. Choose a custom background under **Settings → Appearance → Home wallpaper**. Reset restores Purple Lounge for the active player.

## Resume game

The default home menu shows up to four different games per player, ordered by the last time each game was in the foreground. Start games through VibeHub. Desktop launchers, apps, hidden titles and launches that never receive focus stay out of this row.

- **Resume** returns to a game still running. Press both sticks (L3 + R3) while playing to minimize the game and return to Home. RetroArch and Dolphin can pause on focus loss. A game that continues in the background can still advance or use the controller. Pause it first if needed. Live sessions require the game process to remain open.
- **Load state** opens a supported RetroArch or Dolphin checkpoint. Compatible RetroArch cores save when you exit cleanly. For a game outside the recent row, open it in Library and choose **Load my checkpoint**. For another player’s managed session, choose **Save & switch** to request a verified checkpoint before closing it. VibeHub uses a per-player, per-game state folder and a launch override. The main emulator configuration and normal in-game saves stay in their regular locations unless you enable private save folders. The separate VibeHub slots do not replace manual state slots from other sessions.
- **Reopen** starts a closed game. Use Continue or Load in the game's own menu. A saved time identifies the last modified save file. Played indicates that no save time was found.
- **Y → Link save** lets you select a file if automatic detection misses it. Choose Auto-detect to remove the link. Ordinary save files and linked files stay in place. A local profile is not an isolated Windows or online gaming account.

VibeHub reads matching saves, adjacent thumbnails and supported embedded PNG or JPEG pictures. For other previews, it samples only the foreground game window using Windows Graphics Capture. Windows may outline the window. Capture can be unavailable for some games, in which case game art may appear. Settings → System has switches for previews and RetroArch checkpoints.

Under `%LOCALAPPDATA%\VibePC\Data\Resume`, generated window previews are replaced in place, up to four per player. The States subfolder holds actual checkpoints and must be backed up separately. The profile export excludes game saves, active processes, linked save paths and generated window captures.

## Console finder

PS4 and PS5 game directories can be detected from eboot.bin with sce_sys/param.sfo or sce_sys/param.json, or recognized CUSA and PPSA identifiers. Xbox Series X and S share a catalog. XVC files can be grouped using the selected platform, directory names or Scarlett hints. The scanner also checks MicrosoftGame.config. PC MSIXVC files are separate. Some packages may be updates or add-ons. Review ambiguous files before adding them.

Discovery does not establish compatibility. A compatible program and supported game format are required. No games, firmware, account data, emulator binaries or decryption keys are distributed.

## Profiles, privacy and versions

Player preferences, history, library sources and artwork stay in `%LOCALAPPDATA%\VibePC\Data`. Profiles share a library and emulator setup. Sign-in settings are per Windows user. Online artwork searches and external links are optional. Export player data in Settings → System before changing machines.

For an upgrade, exit both apps first and keep the installation path stable. The VERSION file controls both executable versions and the settings displays. Update it and the changelog together for each release, build both applications and run Check.

See the bundled license and credit files under ui and ui/platforms for Roboto, Lucide, WebView2 and ES-DE Linear. Console and application marks belong to their owners. This independent project is unaffiliated with the console makers.
