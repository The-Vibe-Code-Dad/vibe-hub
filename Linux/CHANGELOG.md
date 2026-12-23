# Changelog

## Unreleased

- Search by system abbreviation and recognize single-track PS2 images. Keep player history when a drive is unlinked and one matching copy remains.
- Review optional setup choices for 55 systems. Vibe Pad cancels pending desktop clicks after a focus change. Setup verifies the selected x64 AppImage before use.
- See the [patch review](docs/patch-review.md) for additional changes and test results.

## 2.14.16 · Navigation and recovery

- Return focus to the selected item after a refresh. Keep keyboard and controller input inside dialogs.
- Start removal and unlink prompts on the safe choice. Restore the last selected integration.
- Keep the library available when an individual file is missing. Preserve an existing profile export if a new ZIP fails.
- Apply media edits after saving them. Ignore browser and host replies from a previous screen or player.
- Cancel native file choosers with Back even with desktop access. Keep one-time browser choices temporary. Build archives with reproducible timestamps.

## 2.14.11 · Back stays in VibeHub

- Pressing B on Home or Who’s playing? leaves the window open, including when no tile has focus. The player picker no longer advertises B as Minimize.
- Back closes the media controls without switching to another window. Choose **Return to player** or use Menu on those controls to return to playback.
- Escape, Browser Back, Alt + Left and a mouse Back release use the same navigation rule when the Hub receives them. Holding a keyboard Back shortcut no longer walks through multiple screens.
- The **−** button at the bottom right and **Quick panel → Minimize Hub** remain available. On Windows the Guide also has an explicit Minimize Hub action.

## 2.14.2 · Back and Minimize

- Pressing Back on Home or Who’s playing? leaves VibeHub open, even after repeated presses. Escape follows the same rule.
- Back still closes a panel, cancels player management or returns from a deeper screen.
- Use **Menu → Quick panel → Minimize Hub** on Windows and Linux. The panel is available before choosing a player.
- On Windows, **Minimize Hub** is also in the Vibe Guide overlay. It leaves games and Vibe Pad running.

## 2.14.0 · Game stacks

- Show multi-disc games under one layered cover, including discs in matching sibling folders. Choose a disc or a matching playlist to launch.
- Group Switch base games, updates, DLC and extra copies. Expand an update or DLC to see its location. Use your emulator to install it.
- Count stacks once in the library, Quick launch and Resume game. Keep separate launch paths and save history for each disc.
- Change either setting in Settings → Appearance. Select mode still shows individual files.

## 2.13.1 · Dolphin launch fixes

- Exclude Wii and GameCube system data from scans. Keep disc images, homebrew and other consoles’ games.
- Check a Wii or GameCube binary again before launch so an old tile cannot start Dolphin with a system file.
- On Windows, wait for a Dolphin game window before showing Running, counting playtime, or capturing a preview.
- On Windows, select the opening tile or use the Quick panel to show or close a Dolphin prompt. Clear a failed launch if a window is stuck.

## 2.13.0 · Online artwork and connected services

- **Settings → Integrations** now holds cover downloads, provider setup and Discord sharing for each player.
- Scanning a directory or finishing setup starts a background search for missing covers by default. Keep playing, stop a search or review unmatched games.
- Use **Download all missing covers** for the existing library. Libretro and Steam work without an API key. Add SteamGridDB and ScreenScraper for more catalogues.
- In **Title details → Media → Find artwork**, preview and replace covers, backgrounds, logos or descriptions. Manual and local covers take priority during scans.
- Remember a RetroAchievements username and Web API key for future progress syncs. Enable Discord Rich Presence separately to share the current game.
- Connections stay on this computer, outside player exports. Windows protects them with the current Windows account. Linux uses the desktop keyring.
- Includes the previous Quick Launch, media enhancement and Dolphin pointer changes. There are no games, emulators, account keys or downloaded game images in this update.

## 2.12.4 · Media enhancements

- Change a switch directly, even while using player settings. The first change customizes just that app.
- Show and count only relevant enhancements for each site. The extra skip option appears when SponsorBlock is on.
- Turn **Use player settings** back on to restore defaults.

## 2.12.3 · Your Apps & Games

- Open a dedicated page from **Add & view all** on Home.
- Keep the current Quick launch row visible while scrolling through other games, apps and services.
- Hold a tile in the grid to add it to Quick launch. Hold a shortcut at the top to move it, remove it or open its options.
- Use the grid tiles to add a service or launcher. Back returns to the end tile on Home.

## 2.12.2 · Quick launch menu

- Open Add service, Add launcher and View all from a single tile at the end of the row.
- Hold or right-click a Quick launch shortcut for Move, Remove and Options.
- Preview the new position in the row, then choose Place to save or Back to cancel.
- Keep the existing hold behavior in Library, Media and Resume game.

## 2.12.1 · Controller pointer in Dolphin

- Use the controller to move the pointer and click in Dolphin’s idle game list and update prompt.
- Preserve controller input in games, including windowed and full-screen play. Release the controls once when switching between desktop and game input.
- Check for a game starting in the same Dolphin window without waiting for the foreground app to change.

## 2.12.0 · Recommended emulators

- Recommend RetroArch for 21 systems and standalone Dolphin for GameCube and Wii. Existing choices stay in place.
- Choose **Install & use** in Settings, library setup or a game’s setup screen. Downloads use fixed upstream versions with SHA-256 checks, cancellation and a reusable core archive.
- Distinguish checked Windows builds, unverified local versions and Linux builds awaiting native launch tests.

## 2.11.10 · Emulator upscaling

- Fit RetroArch and mGBA games to the screen, and request higher internal resolution in Dolphin and compatible Mupen64Plus-Next sessions.
- Turn off **Emulator upscaling** under **Settings → Emulators** for the current player. The change takes effect at the next launch.

## 2.11.9 · Media app buttons

- Tap an app to open it. Hold it for 550 ms or right-click for options.
- Find Add app and Media options in the app menu. Custom artwork, app order, browser settings and Quick launch pins stay with the current player.

## 2.11.8 · Hold or right-click for options

- Hold the select button, left mouse button, touch, Enter or Space on a shortcut for 550 ms. A tap still opens it.
- Use right-click on recently opened services and classic menu entries as well as normal tiles.
- Keep removed Quick launch suggestions off that player's row until pinned again. The item remains in Library or Media.
- Cancel a pending hold when control changes or a drag starts.

## 2.11.4 · Console directory scanning

- Find Xbox Series X|S and PlayStation 5 games in the same folder, during setup and on rescan.
- Read local display names and artwork for supported extracted games. Keep Xbox One, PC and PlayStation 4 indicators separate from newer console folder names.
- Open either console from the results with a controller. Ambiguous packages stay in Review files.
- Keep repeated and overlapping scans from listing the same path twice. Skip marked test directories during parent scans.

## 2.10.2 · Game launch and full screen

- Fixed Launch reopening the same page when the emulator or core was missing. Set up & launch now lists trusted choices to review, then starts the game through the normal save checks.
- Remember emulator choices per player and repair an existing game override without changing other titles.
- Open Title details across the Hub window and focus the main action on Overview. RetroArch now requests full screen by default. Change the preference under Settings → System.
- Show failed launches and early emulator errors with recovery actions. See the [launch guide](docs/guide-2.10.2.md).

## 2.10.1 · Windows · 18 December 2026

- Some games keep playing through the previous device after a switch. Once the selected output is active, mute the extra stream from the same process. Restore it on release. The [updated Guide](docs/guide-2.10.1.md) explains these controls.
- Restore temporary mix settings before a verified emulator exit.

## 2.10.0 · Windows · 18 December 2026

- Open Vibe Guide with the controller logo, a configurable fallback, the Pad tray menu, Hub Quick panel or Ctrl + Alt + G.
- Pair a game with Plex or another window. Choose the corner and size per player and display, show a Discord call, control a Windows music session or swap the large and small views.
- Choose game, media and chat levels independently. Send each app to a connected device or choose None. Windows remembers device assignments per app.
- Close either window from the Guide. Compatible games use the active player's verified checkpoint and normal exit flow. With no paired video, return to Home and choose Load state to resume.
- See the [Vibe Guide instructions](docs/guide-2.10.0.md) for compatibility and recovery.

## 2.9.0 · Windows · 18 December 2026

- Save & switch now supports compatible standalone Dolphin and mGBA sessions alongside RetroArch. Hub checks the player, program, game window, free slot and state file. It keeps private recovery copies, requests a normal exit and waits before switching.
- Resume from the recent games row or choose a checkpoint in the library. Restore a previous copy in Save & backup. Unsupported games and failed checkpoints require manual attention.
- Steam games use manual save and quit. Check your account before opening a game and review Steam Cloud status for each title after exit. Hub remembers pending checks if you return to the picker. It cannot confirm a cloud upload.
- This update keeps the 2.8.0 controller, layout and picker changes. See the [Windows guide](docs/guide-2.9.0.md) for setup and limits.

## 2.8.0 · Windows and Linux · 18 December 2026

### Play from the couch

- Turn on a paired controller after sign-in with Hub closed. Pad reports connection, game mode, pause or desktop permission. A controller takeover waits for release before accepting another action. Button labels follow the active controller.
- Pause closes QWERTY and stops pending input. Automatic opening rechecks the original text field and cancels on unrelated clicks. Use the left face button for manual typing. Wayland offers a permission retry.
- All three classic layouts now include Continue playing. The main Home screen keeps four recent games over Quick launch. Resume, Load state, Return to game and Reopen describe different actions.
- TV mode moves controls inside a five-percent margin. Handheld mode increases small labels and targets. Focus survives row changes, player editing and Back. A game return clears old library filters.

### Switch players and protect progress

- Optional profile PINs and backup review are available on both platforms. Ask on return offers a player check when a hidden or minimized Hub window returns.
- Save & switch starts on Cancel and checks exactly which games were approved. Each compatible game needs a verified checkpoint and normal exit. Keep completed saves and retry unfinished games individually as needed.
- Windows now tracks manual exits and runs the owner’s backup after reconnecting to a game. A fresh confirmation protects each new handoff. Linux checks surviving processes after restart and requests manual save and quit when the original emulator connection is gone.
- Unverified launcher exits require a manual check. Linux records a return separately when foreground time is unknown. Save archives show what they cover, check ownership and recover into a separate folder.
- Keep existing Media choices, multiple folders, emulator and core discovery, personal collections, controller shortcuts and player-specific layouts.

### Compatibility

Automatic checkpoints require supported RetroArch sessions with checkpoints enabled. Use in-game saves for other titles. On Wayland, global typing, activation and capture depend on desktop permissions and capabilities. Read the 2.8.0 guide before testing recovery.

See the [2.8.0 guide](docs/guide-2.8.0.md) for controls, setup and recovery.

## 2.7.0 · Profile controls for Windows

- Set a separate optional PIN per player. Long names wrap, controller focus follows the selected card through Manage players, and only one portrait shows a selection ring.
- Keep failures visible even if a backup finishes immediately. Retry, return to the profile, or continue without the backup. Slow backups can finish in the background.
- Keep the original player’s backup choice after a restart. Ask before closing a reconnected game and keep the game’s details off the picker.
- Retain unconfirmed Steam sessions for manual review. Report each game’s progress, including any that already saved if a later game fails.
- Check ownership on manual archive selections. Show the source and destination for restores. Require emulator games to close before changing Hardcore or checkpoint settings.
- See the [Windows player guide](docs/guide-2.7.0.md) and the [earlier design review](docs/review-2.6.0.md).

## 2.6.0 · Media and player profiles

- Open streaming services from Media and pin each shortcut directly to Quick launch, including classic layouts.
- Personalize websites, artwork, colors, favorites, recent history, display order and browser choices per player.
- Choose a browser at launch, save a player default or remember a service override. Turn on optional SponsorBlock skips, BetterTTV, network filtering, focus mode and playback aids. Brave uses its own Shields settings.
- Use Vibe Pad for the pointer, keyboard, playback shortcuts, volume, media menu and return to Hub. Browser sessions stay separate per player and browser.
- Start at the avatar picker every time. Only the selected player’s data loads into Home.
- Share the installed library and keep separate favorites, activity, layouts, emulator preferences, save previews, profile exports and restores.
- Use private RetroArch and Dolphin folders. Save & switch checks each compatible RetroArch session and waits for it to exit before changing players. Other games require a manual save and quit.
- See the [player guide](docs/guide-2.6.0.md).

## 2.5.1 · Windows and Linux

- Turn on a paired controller after sign-in or reconnect it later. Pad checks for new devices while Hub is closed and retries if the controller service starts late.
- On Windows, the tray icon shows connection status. Pad checks again on device changes and wake and loads the settings page only when you open it.
- On Linux, background controls now start without WebKit. This fixes a crash when quitting a session that never opened a window.
- Pad releases an active click when a controller drops out. A button held during connection or Windows wake must be released before it can click again.
- See [Use Pad with Hub closed](docs/guide-2.5.1.md#use-pad-with-hub-closed).

## 2.5.0 · Windows and Linux

- Choose **Menu → Update** or **Settings → System → Update** to check GitHub for a newer stable release of VibeHub and Vibe Pad.
- Review the version and download size before installing. Hub checks the package size and SHA-256 and blocks installation during tracked games and backups.
- Windows and portable Linux installs restart in place and keep previous files for recovery. Debian users finish the upgrade with the system package installer.
- See the [update guide](docs/guide-2.5.0.md) and [packaging instructions](docs/releases.md).

## 2.4.3 · Windows and Linux

- Added Xbox, PlayStation and Nintendo Switch recognition. Prompts follow the active controller in Hub, Pad and QWERTY. A manual label setting handles adapters.
- Added a live keyboard guide and consistent shortcuts for Backspace, Enter, Space, one-shot Shift and keyboard-local Caps. On Linux the top face button now inserts Space and the left bumper controls Shift.
- Added SDL2 input for Windows with XInput fallback. See the [controller guide](docs/guide-2.4.3.md#controller-shortcuts) for mappings and compatibility limits.

## 2.4.2 · Windows and Linux

- Added multiple game and emulator folder selection, including a gamepad route across drives. Repeated folders retain their options.
- Automatically find emulators in selected game directories. Subfolder choices apply to detection. Overlapping locations show a single match per program path.
- Added a detection summary, a manual refresh and a direct route to extra emulator directories from Add games. Existing emulator choices remain in place.
- See [folder setup and test limits](docs/guide-2.4.2.md).

## 2.4.1 · Windows and Linux

- Save & switch now handles minimized RetroArch windows through the game’s own menu on Windows and a second quit confirmation on Linux. A damaged retry leaves the last valid recovery copy intact.
- The library offers a choice to load a private checkpoint or start fresh. Hub checks the selected game and program before requesting a handoff.
- Ludusavi previews list filenames. Per-player backup results flag missing games, empty files and incomplete runs. Reopening the same game waits for its local backup.
- Added a controller-friendly RetroAchievements list with points, filters and paging. Sync once after updating for the detailed view.
- Added versioned in-app notes. See the [guide and test limits](docs/guide-2.4.1.md) and [handoff decisions](docs/handoff.md).

## 2.4.0 · Windows and Linux

- Added Save & switch for managed RetroArch sessions, a checked recovery copy before normal exit, player checks on ordinary close requests and private in-game save folders as an option.
- Prioritized private progress over stale links, rejected damaged imports, added shared-state confirmation and provided save export, recovery and profile restore undo.
- Added per-game emulator choices, launch checks, two-way folder maps, offline catalog retention, consistent ZIP handling, multi-disc groups and improved detached launcher tracking.
- Added optional Ludusavi backup, local RetroArch thumbnails and per-player RetroAchievements progress with a Hardcore safety setting.
- Added TV and Handheld presets, smart collections, D-pad tile editing and in-app patch notes. Suppressed held buttons after keyboard dismissal.
- See [known limits and setup](docs/guide-2.4.0.md) before testing with valuable saves.

## 2.3.0

- Added a Linux host for VibeHub and Vibe Pad with Debian and portable packages. Windows binaries remain at 2.2.0.
- Shared the first-run wizard, dashboard themes, artwork, profiles and platform catalog. Added native Linux program discovery, AppImage support, RetroArch core selection and Windows folder map import.
- Added SDL2 controller navigation, a QWERTY keyboard, X11 desktop controls and optional Wayland portal access. See linux/README.md for desktop-specific limitations.

## 2.2.0

- Added a first-run library wizard with gamepad controls, an optional Windows shortcut check and separate locations for games and emulators.
- Replaced machine-specific library paths and fixed launcher defaults with an editable catalog and explicit player choices. Steam and ES-DE are opt-in on new installations.
- Added folder map import and export, relinking and a cancellable preview. A relink preserves game IDs when the relative paths match.
- Added per-platform emulator and RetroArch core recommendations, including core checks in custom folders and a manual program picker.

## 2.1.3

- Reframed Purple Lounge from behind one end of the sofa. The new artwork shows two hand-sized controllers on a coffee table and three consoles in the entertainment center.
- Adjusted the home screen framing to keep the TV, consoles and controllers visible with four Resume game cards.

## 2.1.2

- Moved both controllers onto a walnut coffee table in the Purple Lounge wallpaper.
- Adjusted the home screen spacing for the tabletop and added a full-room version for the classic menus. Custom player wallpapers keep their existing layout.

## 2.1.1

- Made Purple Lounge the default home wallpaper. The gaming room artwork adjusts to the space above Resume game.
- Existing player wallpapers stay in place. Reset in Appearance restores the new default.

## 2.1.0

- Added four rounded Resume game cards above Quick launch on the default home screen. Each player has their own recent games, save times and artwork.
- Both sticks return to the Hub and keep the game open. Live cards reconnect to the same process when possible.
- Added automatic save detection, optional manual links, compatible RetroArch and Dolphin checkpoint loading and in-game save labels.
- Added save thumbnails and replace-in-place game window previews. Retention is limited to four generated window previews per player.
- Added checks for thumbnail replacement, player isolation, embedded images and emulator arguments. Hub now uses Windows Graphics Capture and targets Windows 10 version 2004 or newer.

## 2.0.0

- Renamed Orbit Hub and Orbit Pad to VibeHub and Vibe Pad. Both read the same VERSION at build time.
- Added a home menu choice for each player. Choose the default Quick launch and Platforms view, PS3 Crossbar, Xbox Original or Xbox 360 Blades.
- Added Windows launchers and shortcuts to Quick launch. A platform can use an external program with file, folder or no arguments.
- Added recognition for PlayStation 4, PlayStation 5, Xbox Series X|S and Xbox One. Unidentified packages go to Review.
- Added scanner tests for modern console folders, file review, reassignment and launcher entries.

## Earlier local builds

The two desktop apps included full-screen sign-in, local profiles, gamepad navigation, library management and a controller keyboard.
