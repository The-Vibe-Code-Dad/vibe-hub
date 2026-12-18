# Changelog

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
