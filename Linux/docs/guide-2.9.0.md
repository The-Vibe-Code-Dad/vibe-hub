# VibeHub and Vibe Pad 2.9.0 for Windows

## Set up the PC

**Windows x64** · Extract the whole Windows ZIP to a writable folder on C. Keep the files together. Open VibeHub.exe for the library and VibePad.exe for desktop controls. Windows needs the .NET 8 Desktop Runtime and WebView2. Finish games, close Hub and exit Pad before replacing an older copy manually. Keep the old folder for recovery.

The new Dolphin, mGBA and Steam Cloud prompts in this release are for Windows. Linux setup remains in the Linux guide supplied with the 2.8.0 release.

1. Pair your controller in the operating system or plug it in. Open **Vibe Pad → Settings** to start it at sign-in. Close its window to keep listening. A paired controller can join later while Hub is closed. Exit stops Pad.
2. Under **Hub → Settings → System**, set Hub startup and full screen separately. **Ask on return** is optional for each player. It offers Continue or Switch player after reopening a hidden or minimized window. A hidden window keeps the player signed in. Use Switch player to sign out. A fresh launch shows the player picker.
3. Open a player or add one. Use **Manage players** to change a portrait, name or optional four-digit PIN. The PIN controls access inside Hub. Names and avatars are visible to everyone. Each person's ID stays the same after a rename. Keep your PIN safe. Repeated wrong attempts start a cooldown.
4. Choose the game folders you want to scan. You can add more on other drives, import a folder map, pick a separate emulator folder and review detected programs and cores. Select a trusted program before launching. A folder map records locations. Copy your games separately.
5. Pin games, launchers or Media shortcuts to Quick launch. Add-ons & recovery contains backup and achievements settings. Use **Settings → Appearance** for the layout and TV or Handheld preset.

When a large game folder includes backups or test files, place an empty file named .vibehubignore inside the subfolder to skip. Hub skips that subtree on a recursive scan. You can still add the folder explicitly.

## Controller shortcuts

| Action | Xbox | PlayStation | Switch |
| --- | --- | --- | --- |
| Select or type | A | × | B |
| Back or hide QWERTY | B | ○ | A |
| Open desktop QWERTY or erase while typing | X | □ | Y |
| Space while typing | Y | △ | X |
| Shift once | LB | L1 | L |
| Caps | LT | L2 | ZL |
| Enter while typing | RB or Menu | R1 or Options | R or + |
| Hold to pause or resume desktop control | View + Menu | Create + Options | − and + |
| Open Hub or return Home | Both sticks | Both sticks | Both sticks |

An adapter can hide the button names. Set a layout manually in Pad if needed. When a different controller takes over, release all buttons and center the sticks before selecting. The first press wakes the controller mapping. Your player and running games stay with the same owner.

Pad checks for a controller click and a matching text field before opening QWERTY. A physical mouse click, a change in focus or an uncertain target cancels automatic opening. Use the left face button if a field is already focused or the app does not expose it. Pause hides QWERTY and releases held input. Hub navigation remains available.

On Linux X11, automatic opening requires accessibility information and a reliable input source. On Wayland use **Connect desktop** in Pad and approve the desktop prompt. You can retry a denied request. Use the manual keyboard shortcut when desktop control is available. Hub navigation works independently of desktop permission.

## Continue a game

The four recent games appear above Quick launch. In a classic layout, choose **Continue playing**. Returning from a game clears the previous library search. Back closes the current layer first and minimizes Hub at Home. The D-pad remembers where you were in each row.

| Card action | What happens |
| --- | --- |
| Resume | Bring a known running game forward. Pause inside the game before leaving it. A background game can still use resources. |
| Return to game | The game is running and may need the desktop window switcher. |
| Load state | Load this player’s compatible checkpoint. |
| Review state | Check an existing shared state before choosing it. |
| Reopen or Open launcher | Start the game or its launcher. Use its own save menu. |

Hub uses available save images and game art. Optional window captures replace the previous preview. A picture cannot restore progress. Wayland may prevent window capture and activation. Hub records a return separately when it cannot measure foreground play time.

## Give the PC to another player

1. Press both sticks to return Home. Select the avatar or **Menu → Switch player**. If another person has left a compatible game open, you can start the handoff.
2. Check the player and the games. **Cancel** has focus. Move deliberately to **Save & switch**. Hub asks each compatible RetroArch, standalone Dolphin or mGBA game for a checkpoint, verifies a recovery copy, requests a normal exit and waits. A changed game list requires another review.
3. If something fails, the screen shows which games closed. Return to an unfinished game to save manually or retry the remaining games. Hub never forces a game closed to switch players. A backup failure has its own review. Retry, return to the profile or explicitly continue without the backup.
4. Choose the next player. To come back later, choose the original player and **Load state**.

Windows can reconnect to supported games after a Hub restart. It asks before switching and hides locked titles. If the Linux host itself has ended, the original emulator control channel is gone. Hub checks the process identity and requires a manual save and quit for surviving sessions. Hiding the window normally keeps that channel open.

For an unsupported emulator, disabled checkpoints, Hardcore safety or an independent game, save and quit in the game. If Hub cannot identify a launcher session, choose **Check the launcher** after the waiting period. Confirm **I saved and quit** only after checking the game really exited. This manual confirmation cannot verify a checkpoint or trigger a verified exit backup. Quick launch applications and external account sign-ins stay independent.

## Automatic checkpoints on Windows

Start the game from the VibeHub library. In **Settings → System**, leave **Emulator checkpoints** on. Hardcore safety disables automatic save states. Use **Settings → Emulators** to choose a program for each system. An emulator launched independently of Hub cannot participate in Save & switch.

- **Dolphin** uses a private user folder for each player. Configure controllers and answer first-run prompts for each player as needed. Your original Dolphin saves stay in the original folder. GameCube and Wii games that support save states can use **Save & switch**.
- **mGBA** uses private save and state paths for each player and game. Select the desktop mGBA executable for supported Game Boy games. The test covered Game Boy Advance. VibeHub does not bundle mGBA.
- **RetroArch** uses the selected core’s own save-state support. Keep the same core and version when resuming.

Leave a slot from 1 through 8 free for standalone emulators. Use the default Shift + F1 through Shift + F8 save shortcuts. The emulator briefly comes forward, so leave the controller and keyboard idle. Hub checks the new state file and the copied data before requesting a normal exit. If the game has an open dialog, custom shortcuts, no free slot or an unsupported state format, return to the game and save manually. Close any remaining game before switching.

Choose **Load state** on the original player’s recent game. From the library you can choose the checkpoint or start fresh. Keep in-game saves, especially before updating an emulator. A verified file can still be incompatible with a different version or game. For recovery open the game’s **Save & backup → Recover last checkpoint** and choose the latest handoff or the previous copy.

## Steam games and Steam Cloud

1. When launching a Steam game, check the signed-in Steam account and let Steam finish downloading saves. VibeHub keeps the current Steam account signed in. Players using the same account may see the same cloud progress.
2. Save inside the game and quit manually. Wait for the game to close, then select **Switch player**. If Hub could not track it, verify the exit in Steam before confirming.
3. Choose **Open Steam Library** and check each game. Wait until Steam displays **Up to date**. Return to the previous player if Steam is offline, is still syncing or reports a conflict. The check stays pending if you cancel or restart Hub.
4. Confirm **Steam shows Up to date** for each synced game. Choose **Cloud is off or unsupported** only when that applies. Keep a separate backup of local-only saves. A local backup does not confirm an upload.

Hub cannot verify a cloud transfer, change Steam accounts or isolate files a game shares between accounts. [Valve’s Steam Cloud documentation](https://partner.steamgames.com/doc/features/cloud) describes how supported games synchronize files around a session.

## Check recovery before you need it

- **Settings → System → Player backup** covers the current player’s activity, preferences, artwork and music. Saves, linked save files, emulator configuration, PINs and browser sign-ins remain separate. A restore shows the source and recipient. Use a disposable installation with a test profile to check a copy before relying on it.
- **Add-ons & recovery** can archive managed RetroArch, Dolphin and mGBA checkpoints and selected save files. Check the owner, recover to a new folder and verify the contents first. Keep a separate copy of Dolphin user folders, external game data and cloud saves. Never test a restore over the only copy.
- Windows includes Ludusavi in the prepared package. On Linux select your own installation. A successful checkpoint and a completed backup have separate results.

## Design references

The shared desktop interface uses prominent focus, distinct selected states, readable labels on a dark gradient, reduced motion and a five-percent inset for essential TV controls. The wallpaper reaches the screen edges. The Handheld preset targets at least 48 CSS pixels for principal controls. Check the fit on your own display with its usual scaling.

Design references include [Google Material 3 Expressive](https://design.google/library/expressive-material-design-google-research), [Google TV focus](https://developer.android.com/design/ui/tv/guides/styles/focus-system), [TV layout and overscan](https://developer.android.com/design/ui/tv/guides/styles/layouts), [accessible touch targets](https://developer.android.com/guide/topics/ui/accessibility/apps) and the [W3C modal dialog pattern](https://www.w3.org/WAI/ARIA/apg/patterns/dialog-modal/).
