# VibeHub 2.7.0 for Windows · Player profiles

## Choose a player

Every time you start VibeHub, choose a player on **Who’s playing?** Move with the D-pad or arrow keys, then press the select button or Enter. You can also click an avatar. Use **Add player** to create a new profile. **Manage players** changes names, colors and avatars without changing player IDs.

Everyone sees the same installed games, linked folders and launchers. Changes to these locations apply to everyone. Each player has separate favorites, hidden titles, Quick launch pins, collections, history, notes, artwork, music, achievements, Home layout, emulator choices, linked saves and checkpoints. Windows startup, controller settings and full-screen launch stay with the device.

## Media and Quick launch

Choose **Media** to open your services. Use the left face button to pin or unpin a shortcut. Close the active player’s streaming window before switching profiles. Each player keeps their own browser data. Profile backups exclude cookies, browser sessions and sign-ins.

## Optional profile PIN

Select **Manage players → your avatar → Set PIN**. Enter four digits twice and choose **Save changes**. Use the on-screen number pad with a controller, or type the digits and press Enter. To change or remove your PIN, open the editor with your current PIN, choose **Change PIN** or **Remove PIN**, then save.

Existing profiles start unlocked. A PIN protects opening and editing that player through VibeHub. The picker still shows names and avatars. Five wrong attempts start a cooldown. Keep the PIN somewhere safe. There is no reset button inside the app. Windows files, external game accounts and Steam sign-ins still have their own access rules.

Use the controller’s Back button or Escape to leave an editor, return from Manage players, or minimize Hub at the picker. The picker remembers the selected player while you manage profiles.

## Leave a game for another player

1. Launch the game from VibeHub. Press both sticks together to return to Hub. The game can still be running at this point.
2. Select your avatar or **Menu → Switch player**. If there are no active games, the picker opens directly.
3. For compatible RetroArch sessions, select **Save & switch**. VibeHub asks each game for a fresh checkpoint, verifies a recovery copy, requests a normal exit and waits for the process to end. It waits for automatic backups before opening the picker.
4. When you come back, select **Load state** on Home. You can also open the title in Library and choose **Load my checkpoint**. Games stay closed until you launch them.

If you reopen Hub while a game is running, choosing another player asks for confirmation before saving and closing supported games. Cancel leaves the game running. For a game requiring manual attention, return to its original player.

If Hub cannot match a Steam game to its window within 90 seconds, it keeps the session listed. Choose **Check the launcher**, confirm the game has saved and quit there, then select **I saved and quit**. A manual confirmation does not trigger an automatic backup.

If a checkpoint fails, the switch pauses. Save and quit inside the game, then try again. A game that already finished saving can remain closed. VibeHub never force-quits games to complete a profile switch. For a damaged checkpoint, open the game’s details and choose **Save & backup → Recover last checkpoint**.

## Which games work?

- **RetroArch** uses a separate save directory for each player and game. Automatic checkpoints need a compatible core and the default Hub state controls. Hardcore safety and disabling RetroArch checkpoints turn automatic snapshots off. Your regular in-game saves still use the private directory.
- **Dolphin** launches with a separate user directory per player. The first launch may require configuring controllers or settings. Save and quit in Dolphin before switching. Use Link save for a compatible existing state.
- **Other emulators, PC games and online services** can store progress outside Hub. Choose a separate in-game user, account or save slot where available. Use the game’s save and quit controls before switching players. A launcher can start an independent process that Hub cannot track. Check the launcher, too. Quick launch apps are outside automatic game shutdown.

Existing shared save files are left in their original locations. VibeHub does not assign those saves to a player automatically. **Details → Link save** lets you identify an existing file. Linking an ordinary save does not redirect where a game writes progress. A preview picture cannot restore gameplay.

You can change Hardcore safety and automatic checkpoints after quitting your emulator games. These settings take effect on the next launch.

## Backup problems

If a requested Ludusavi backup fails, review the failed titles. Use **Retry backups**, go back to the profile to adjust settings, or explicitly choose **Continue without backup**. A verified checkpoint can still be available even when a separate backup fails. If a job takes more than six seconds, choose **Back to my profile** to let it finish in the background. A pending backup prevents switching or restarting the same game. Minimize Hub while waiting.

## Backups

**Settings → System → Player backup** exports this player’s profile with referenced art and music. The PIN, linked paths, game saves and emulator choices are excluded. Check the source and destination names before restoring. Use **Add-ons & recovery → Undo last profile restore** for that player only. For game saves, choose **Add-ons & recovery → Back up saves** to export your managed RetroArch files and any additional saves you select. Choose only your own local files. Hub skips other players’ managed folders and files whose ownership it cannot verify, including redirected paths. Recover a save archive to a new folder and import it in the game. Older archives may not name an owner. Back up full Dolphin user directories and external game data separately.

On Windows, Hub data remains under %LOCALAPPDATA%\VibePC\Data. The original player IDs and companion launcher mapping are preserved. Resume\States contains managed RetroArch saves. Resume\Dolphin contains separate Dolphin user folders. Copy the whole Data directory with Hub closed for a complete local backup of Hub-managed data.
