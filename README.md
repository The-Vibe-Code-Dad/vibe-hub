# VibeHub and Vibe Pad

A Windows game library and an XInput desktop controller. Both apps run locally. See [VERSION](VERSION) for the current release and [CHANGELOG.md](CHANGELOG.md) for changes.

## Build on Windows x64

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

## Console finder

PS4 and PS5 game directories can be detected from eboot.bin with sce_sys/param.sfo or sce_sys/param.json, or recognized CUSA and PPSA identifiers. Xbox Series X and S share a catalog. XVC files can be grouped using the selected platform, directory names or Scarlett hints. The scanner also checks MicrosoftGame.config. PC MSIXVC files are separate. Some packages may be updates or add-ons. Review ambiguous files before adding them.

Discovery does not establish compatibility. A compatible program and supported game format are required. No games, firmware, account data, emulator binaries or decryption keys are distributed.

## Profiles, privacy and versions

Player preferences, history, library sources and artwork stay in `%LOCALAPPDATA%\VibePC\Data`. Profiles share a library and emulator setup. Sign-in settings are per Windows user. Online artwork searches and external links are optional. Export player data in Settings → System before changing machines.

For an upgrade, exit both apps first and keep the installation path stable. The VERSION file controls both executable versions and the settings displays. Update it and the changelog together for each release, build both applications and run Check.

See the bundled license and credit files under ui and ui/platforms for Roboto, Lucide, WebView2 and ES-DE Linear. Console and application marks belong to their owners. This independent project is unaffiliated with the console makers.
