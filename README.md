# VibeHub and Vibe Pad

A Windows game library and an XInput desktop controller. Both apps run locally. See [VERSION](VERSION) for the current release and [CHANGELOG.md](CHANGELOG.md) for changes.

## Build on Windows 10 version 2004 or newer, x64

Install the [.NET 8 SDK](https://dotnet.microsoft.com/download/dotnet/8.0) and the [WebView2 runtime](https://developer.microsoft.com/microsoft-edge/webview2/). From a PowerShell window in this source directory run `.\Build.ps1` or use these commands.

```powershell
dotnet publish Hub -c Release -o Release\local
dotnet publish Pad -c Release -o Release\local
dotnet run --project Check -c Release
```

Build.ps1 writes to `Release\<version>`. The direct commands write to `Release\local`. Keep both executables, the ui folder and the runtime files together. A prebuilt copy needs the .NET 8 Desktop Runtime for x64 and WebView2. Run VibeHub.exe to open the library and VibePad.exe to show desktop control settings. The Check project creates sample files under work/test-library.

## Start playing

- In **Settings → System**, choose which apps should start when you sign in and whether Hub opens full screen.
- **Add games → Browse for folder** opens the Windows directory picker. Select a folder or drive, include subfolders as needed and use Review files for uncertain matches. Unlinking leaves files on disk.
- **Add launcher** adds a trusted .exe or .lnk to Quick launch. Remove it in Settings → Library. Platform handlers are set in **Settings → Emulators**. Use `"{rom}"` for the selected file, `"{folder}"` for its parent folder or `{none}` to send no arguments. Only use programs you trust.
- **Settings → Appearance → Home menu** changes the current player's dashboard. Use left and right for categories and up and down for entries on the three classic menus. They are independent interfaces inspired by console navigation.
- In Hub, A opens a selection, B goes back, X toggles a favorite, Y shows details, LB and RB switch tabs and Menu opens quick controls. Use A or LT and RT to change a focused dropdown.
- On the desktop, the left stick moves the pointer, A clicks, B right-clicks, the right stick scrolls and X opens QWERTY. Automatic typing follows a controller click in a text field. Hold View and Menu to pause or resume. Press both sticks to return to Hub.

The default Purple Lounge wallpaper looks over the couch toward a coffee table with two controllers and an entertainment center with three consoles. The Home menu keeps the TV and controllers visible above the first row. Choose a custom background under **Settings → Appearance → Home wallpaper**. Reset restores Purple Lounge for the active player.

## Resume game

The default home menu shows up to four different games per player, ordered by the last time each game was in the foreground. Start games through VibeHub. Desktop launchers, apps, hidden titles and launches that never receive focus stay out of this row.

- **Resume** returns to a game still running. Press both sticks (L3 + R3) while playing to minimize the game and return to Home. RetroArch and Dolphin can pause on focus loss. A game that continues in the background can still advance or use the controller. Pause it first if needed. Live sessions require the game process to remain open.
- **Load state** opens a supported RetroArch or Dolphin checkpoint. Compatible RetroArch cores save when you exit cleanly. VibeHub uses a per-player, per-game state folder and a launch override. The main emulator configuration and normal in-game saves stay in their regular locations. The separate VibeHub slots do not replace manual state slots from other sessions.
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
