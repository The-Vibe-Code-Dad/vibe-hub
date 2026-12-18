# VibeHub & Vibe Pad 2.4.0

**Windows x64 and Linux · Save & switch**

Open **Menu → What’s new** or **Settings → System** to check the running version. The same version number covers Hub, Pad and both Linux packages. The independent VODKA profile switcher is unchanged.

## Start here

- **Windows** — Open VibeHub from the desktop. For a portable copy, extract the entire Windows ZIP and keep both programs and their supporting folders together. You need .NET 8 Desktop Runtime x64 and WebView2.
- **Linux** — Install the Debian package with `sudo apt install ./VibeHub-2.4.0-Linux-all.deb` or unpack the portable archive and run `./vibehub`. The portable version needs Python, GTK 3, WebKitGTK 4.1, Xlib and SDL2. See the Linux guide for the full list.
- **First use** — Select your own game and emulator folders. Use the review step to choose programs and cores. No ROMs, BIOS files or emulator downloads are included.
- **Controller-only start** — Turn on both sign-in switches and full screen under **Settings → System**. Use the left stick and A in Windows folder dialogs. On Wayland, grant the desktop portal access from Vibe Pad if needed. Hub navigation also works without desktop access.

## Let another player take over

1. Pause the game and press both sticks to return to Hub when possible. Returning to Home leaves a game running. A screenshot is a preview only.
2. Select the next local player and open the same or a different game. For a supported RetroArch session, choose **Save & switch**. The first player can be away.
3. Hub requests a fresh state for the original player and checks it before asking the game to exit. The second title starts after a successful exit. Failure leaves the new launch on hold. If the first game stays open, save and quit from the game itself. A different title can also run alongside it using **Keep running & launch**.
4. To return later, choose **Load state** on the original player’s card. For a recovery copy open **Y → Overview → Save & backup → Recover last checkpoint**. Choose the last handoff or previous state. Keep using the original core and version.

**Limits.** Automatic handoff needs a Hub-launched RetroArch game with Hub checkpoints enabled, a core capable of saving, a supported state format and a working command or hotkey route. Hub first tries private standard input. On an identified foreground window it can retry with F2. Windows foreground restrictions, a minimized emulator, customized hotkeys, overlays, Wayland or a core that cannot serialize can prevent a handoff. A valid file structure cannot guarantee the emulator will load it. If the core has been updated, restore that core or turn off Hub checkpoints to start without the managed slot.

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

- **[Ludusavi](https://github.com/mtkennerly/ludusavi/releases/tag/v0.31.0)** — The Windows build here includes the checked x64 program in Tools. Linux checks the command path. Choose another trusted executable from **Add-ons & recovery**. In a game’s **Save & backup**, enter the exact Ludusavi title and preview its files. Opt in to automatic local backups for that game after a tracked clean exit. Detached launchers can prevent exit detection. Use Ludusavi’s own custom game rules for missing folders, and test a restore on a disposable save. VibeHub passes the [local-only backup option](https://github.com/mtkennerly/ludusavi/blob/master/docs/cli.md) to disable cloud sync.
- **[RetroArch artwork](https://docs.libretro.com/guides/roms-playlists-thumbnails/#thumbnail-folder-paths)** — Choose the thumbnails root. Local box covers, title screens and snapshots can fill gaps. Existing covers take priority. If a title is missing, check its filename and playlist spelling.
- **[RetroAchievements](https://api-docs.retroachievements.org/v1/get-game-info-and-user-progress)** — Choose **Y → Achievements → Sync progress**. Enter the username, numeric game ID and Web API key. The key is sent to RetroAchievements for that request and excluded from player storage. Progress is cached per player. Turn on Hardcore safety to disable Hub state shortcuts, then enable [Hardcore in the emulator](https://docs.libretro.com/guides/retroachievements/) separately. This is a read-only progress display.

## Display and library

**Menu** switches between Standard, TV and Handheld. Each player can customize layout and tile size separately for each preset. In Edit order, select a tile with A, move it with the D-pad, confirm with A or cancel with B. Open multi-disc groups to choose a disc. Select mode lists individual files. Collections include Unplayed favorites and Recently added for the last 30 days. On the first 2.4.0 scan, older games have no prior date and receive the initial scan date.

Use **Y → Overview → Launch check** to inspect the program, core and available metadata, set a per-game override and run a test. Detected PS4, PS5 and Xbox Series packages start as catalog entries. Confirm a successful test in Launch check. No emulator compatibility is implied by file discovery. Offline games from missing folders remain visible until the folder is removed. Reconnect and rescan or use Relink.

## Verification

- Windows build, scanner, checkpoint, profile, controller-edge and emulator argument checks passed. A disposable Ludusavi backup restored byte for byte.
- The Debian VM ran both installers, the library tests, 14 release checks, and the GTK/WebKit menus. Both state validators were checked against 508 fixtures plus a sample RetroArch state.
- Handoff tests used simulated games. The installed Windows RetroArch build did not respond to the private command and the test process could not obtain foreground focus. A successful live handoff on this PC remains unconfirmed. Live RetroAchievements sign-in, Wayland desktop access, and end-to-end physical controller operation were not verified.
