> **Historical review of Windows 2.2 and Linux 2.3.** For current setup and limitations, see [version 2.4.0](guide-2.4.0.md).

# VibeHub & Vibe Pad | What’s missing?

**Windows 2.2.0 · Linux 2.3.0 · Review 01**  
A [Grill with Docs](https://github.com/mattpocock/skills/blob/main/skills/engineering/grill-with-docs/SKILL.md) review of the [published source](https://github.com/The-Vibe-Code-Dad/vibe-hub/tree/61ca887bc743f95c805a5ca2bc19ef749ac02107). The answers below are recommendations for future releases. No fixes or add-ons were installed.

## Protect your progress now

**An older linked RetroArch state can overwrite a newer automatic checkpoint on both systems.** On Linux, even a zero-byte state could replace a valid file in testing. The original linked file stayed unchanged.

1. If a game is running, save through its own menu before leaving it. If it is closed, back up the files before reopening it.
2. Copy your emulator’s saves, manual states and VibeHub checkpoint folders to a separate, dated location. The Player backup button omits game progress.
3. For each affected player, turn off **Settings → System → RetroArch checkpoints** before using Resume. This stops Hub’s automatic slot handling. RetroArch’s own settings still apply.
4. After backing up, use **Y → Overview → Auto-detect** to clear a stale link. This cannot recover an overwritten file or prevent every Linux empty-file case. Keep automatic checkpoints off until fixed.

| What to copy | Where to look |
| --- | --- |
| Windows Hub states | `%LOCALAPPDATA%\VibePC\Data\Resume\States` |
| Linux Hub states | `$XDG_DATA_HOME/vibe-pc/Resume` or, by default, `~/.local/share/vibe-pc/Resume` |
| Game saves and manual states | Each game or emulator’s configured save and state folders, plus any files linked from elsewhere |

## Round 1 · Who owns progress?

### 1. Should an old link ever replace newer progress automatically?

**No.** Treat a linked state as a one-time import. Show the player, game, core, source and dates when there’s a conflict. Default to keeping the current checkpoint. Reject empty or incompatible files and keep a recovery copy until a new state loads successfully.

**Reproduced on both systems.** After importing an older file, I wrote newer test data to the player’s slot. The next Resume preparation copied the older bytes over it, before launching an emulator. Linux also accepted a newer empty file with no link. [Windows selection and import](https://github.com/The-Vibe-Code-Dad/vibe-hub/blob/61ca887bc743f95c805a5ca2bc19ef749ac02107/Hub/ResumeStore.cs#L102-L157) · [Linux selection and import](https://github.com/The-Vibe-Code-Dad/vibe-hub/blob/61ca887bc743f95c805a5ca2bc19ef749ac02107/linux/service.py#L264-L331)

### 2. Do two local players get separate saves?

**Only partly.** Favorites, collections, history and Hub checkpoint slots belong to each player. A Windows test found a shared emulator state from a second profile. It did not read the first player’s private slot. Show **Shared saves** or **Separate saves** per emulator. Require confirmation before importing a shared state. Keep VODKA account switching independent of Hub profiles. [Windows save search](https://github.com/The-Vibe-Code-Dad/vibe-hub/blob/61ca887bc743f95c805a5ca2bc19ef749ac02107/Hub/ResumeStore.cs#L105-L123) · [Linux save search](https://github.com/The-Vibe-Code-Dad/vibe-hub/blob/61ca887bc743f95c805a5ca2bc19ef749ac02107/linux/service.py#L252-L283)

### 3. Can another player close my game?

**The current Quick panel allows a close request.** I reproduced the request from a second profile in a simulated session. Both backends check the player when resuming but skip that check when closing. Linux sends a termination signal, which may bypass the game’s save prompt.

Only the player who launched the game should see Close. Recheck ownership when the request reaches the backend. When a normal exit cannot be requested, return the owner to the game to save and quit. [Quick panel](https://github.com/The-Vibe-Code-Dad/vibe-hub/blob/61ca887bc743f95c805a5ca2bc19ef749ac02107/ui/hub.js#L216-L218) · [Close request](https://github.com/The-Vibe-Code-Dad/vibe-hub/blob/61ca887bc743f95c805a5ca2bc19ef749ac02107/ui/hub.js#L399-L400) · [Windows](https://github.com/The-Vibe-Code-Dad/vibe-hub/blob/61ca887bc743f95c805a5ca2bc19ef749ac02107/Hub/Program.cs#L287-L310) · [Linux](https://github.com/The-Vibe-Code-Dad/vibe-hub/blob/61ca887bc743f95c805a5ca2bc19ef749ac02107/linux/app.py#L279-L283)

### 4. Can I undo a profile restore?

**Export your current players first.** Player backup contains profiles and imported media. It omits game saves, checkpoint slots, linked save paths and emulator assignments. Windows keeps a dated profile copy. In a Linux test, the first save after restore replaced the previous recovery copy with the restored profile.

Keep a dated copy outside the regular backup rotation. Preview the affected players and offer Undo after restarting. Add a separate, opt-in save backup with a file list and a test restore. [Windows backup](https://github.com/The-Vibe-Code-Dad/vibe-hub/blob/61ca887bc743f95c805a5ca2bc19ef749ac02107/Hub/Program.cs#L177-L198) · [Linux restore](https://github.com/The-Vibe-Code-Dad/vibe-hub/blob/61ca887bc743f95c805a5ca2bc19ef749ac02107/linux/service.py#L197-L219) · [Linux file rotation](https://github.com/The-Vibe-Code-Dad/vibe-hub/blob/61ca887bc743f95c805a5ca2bc19ef749ac02107/linux/engine.py#L42-L49)

## Round 2 · What should Resume promise?

### 5. Can the last game stay ready while four cards remain visible?

**Yes, while the game stays open.** Keep four distinct recent games above Quick launch. Make the most recent running game the primary return target. L3 + R3 brings back Hub and may leave gameplay advancing. Pause first. A reboot ends the live session.

Before launching another game, offer **Return**, **Keep running** or **Save and quit in game**. Never silently close a title. Use **Resume** for a reachable window, **Load state** for a compatible checkpoint and **Reopen** for a fresh launch. [Cocoon’s suspend feature](https://www.cocoon-shell.com/news/cocoon-3-1/) is device-specific. [Home cards](https://github.com/The-Vibe-Code-Dad/vibe-hub/blob/61ca887bc743f95c805a5ca2bc19ef749ac02107/ui/hub.js#L85-L125) · [Windows return](https://github.com/The-Vibe-Code-Dad/vibe-hub/blob/61ca887bc743f95c805a5ca2bc19ef749ac02107/Hub/LiveGames.cs#L53-L64) · [Linux return](https://github.com/The-Vibe-Code-Dad/vibe-hub/blob/61ca887bc743f95c805a5ca2bc19ef749ac02107/linux/app.py#L496-L507)

### 6. What if Steam starts a separate process?

**Show Open launcher until Hub can identify the game window.** When Linux loses track of the launched process, its 90-second timer can end tracking and bring Hub forward. A simulated clock reproduced that behavior. The timer does not establish that the game exited. Only count verified play time and avoid taking focus from an untracked game. [Linux launch and tracking](https://github.com/The-Vibe-Code-Dad/vibe-hub/blob/61ca887bc743f95c805a5ca2bc19ef749ac02107/linux/app.py#L324-L376)

### 7. Does the picture prove I can resume there?

**No.** Prefer the save’s own image, then a matching game-window capture, then artwork. Label artwork as such in Details. Replace the previous generated screenshot only after the new one is readable. Keep one generated screenshot per recent title and player. Never apply screenshot cleanup to save files. Wayland currently uses local images. [Windows preview behavior](https://github.com/The-Vibe-Code-Dad/vibe-hub/blob/61ca887bc743f95c805a5ca2bc19ef749ac02107/README.md#L42-L51) · [Linux capture checks](https://github.com/The-Vibe-Code-Dad/vibe-hub/blob/61ca887bc743f95c805a5ca2bc19ef749ac02107/linux/app.py#L379-L385)

## Round 3 · Can the controller do everything?

### 8. Can a real mouse summon QWERTY?

**It should never open QWERTY automatically.** Windows marks controller clicks and cancels pending detection on an outside mouse click. I found no proof of a current physical-mouse regression. Keep automatic opening limited to a controller click on an editable field. Keep X as a manual fallback.

**Separate Linux issue reproduced.** Holding B to dismiss QWERTY also produced a desktop right-click on the next input poll. Ignore held buttons until released after closing a keyboard, switching modes or reconnecting. [Windows input source](https://github.com/The-Vibe-Code-Dad/vibe-hub/blob/61ca887bc743f95c805a5ca2bc19ef749ac02107/Pad/Program.cs#L51-L61) · [Controller click](https://github.com/The-Vibe-Code-Dad/vibe-hub/blob/61ca887bc743f95c805a5ca2bc19ef749ac02107/Pad/Program.cs#L173-L176) · [Linux dismissal](https://github.com/The-Vibe-Code-Dad/vibe-hub/blob/61ca887bc743f95c805a5ca2bc19ef749ac02107/linux/controls.py#L288-L291) · [Linux desktop input](https://github.com/The-Vibe-Code-Dad/vibe-hub/blob/61ca887bc743f95c805a5ca2bc19ef749ac02107/linux/app.py#L519-L575)

### 9. Could someone finish setup without reaching for a mouse?

**Make that a release test.** For a controller-only setup, enable both apps at sign-in with Hub full screen. Windows native folder dialogs can depend on Pad. Offer to start it if needed. Add a **Move tile** action with D-pad movement, A to confirm and B to cancel. Today the reorder gesture is drag and drop.

On Linux, show whether desktop permission is active and keep a controller route back to Hub if access is denied. Test the full setup with a physical controller on Windows, X11 and Wayland. [Tile reordering](https://github.com/The-Vibe-Code-Dad/vibe-hub/blob/61ca887bc743f95c805a5ca2bc19ef749ac02107/ui/hub.js#L491-L500) · [Linux controller guide](https://github.com/The-Vibe-Code-Dad/vibe-hub/blob/61ca887bc743f95c805a5ca2bc19ef749ac02107/linux/README.md#L38-L43)

## Round 4 · Will my library travel?

### 10. What happens if I unplug a game drive?

**Keep its last known titles visible as Offline.** With a missing folder, the Windows scan returned zero titles and one warning compared with two titles online. Nothing was deleted from disk. Preserve history and favorites, disable Launch, then offer Retry or Relink. Only explicit removal should forget the folder. [Windows scan](https://github.com/The-Vibe-Code-Dad/vibe-hub/blob/61ca887bc743f95c805a5ca2bc19ef749ac02107/Hub/Library.cs#L53-L74)

### 11. Can a folder map go both ways?

**Windows to Linux is supported. The reverse needs work.** The Windows importer rejected a Linux origin of `/media/games`. Preserve the old location as an identity reference and ask for a valid destination folder. Flag filenames differing only by case before merging anything. Transfer games, player backups and saves separately. [Windows validation](https://github.com/The-Vibe-Code-Dad/vibe-hub/blob/61ca887bc743f95c805a5ca2bc19ef749ac02107/Hub/Folders.cs#L3-L29) · [Linux game identity](https://github.com/The-Vibe-Code-Dad/vibe-hub/blob/61ca887bc743f95c805a5ca2bc19ef749ac02107/linux/engine.py#L56-L66) · [Setup decisions](https://github.com/The-Vibe-Code-Dad/vibe-hub/blob/61ca887bc743f95c805a5ca2bc19ef749ac02107/docs/setup.md)

### 12. Should Browse and Add file identify the same ROM?

**Yes.** Windows classified one ZIP containing a single GBA file as Game Boy Advance through Browse and Arcade through Add file. Use one detection path. Ask only on uncertain matches, remember manual corrections and group multi-disc games without hiding individual discs. [Windows entry points](https://github.com/The-Vibe-Code-Dad/vibe-hub/blob/61ca887bc743f95c805a5ca2bc19ef749ac02107/Hub/Library.cs#L60-L75) · [File inspection](https://github.com/The-Vibe-Code-Dad/vibe-hub/blob/61ca887bc743f95c805a5ca2bc19ef749ac02107/Hub/Discovery.cs#L58-L72)

### 13. Is a detected console package ready to play?

**Detection alone cannot answer that.** Put a readiness check in Setup and Details. Show the selected emulator, core, supported format and any missing requirements. Offer a per-game override and a user-initiated test launch. Keep PS4, PS5 and Xbox Series X|S packages marked **Catalog only** until there is a verified launch path. Keep the editable recommendations separate from the player’s chosen folders. [Console finder](https://github.com/The-Vibe-Code-Dad/vibe-hub/blob/61ca887bc743f95c805a5ca2bc19ef749ac02107/README.md#L53-L57) · [Emulator catalog](https://github.com/The-Vibe-Code-Dad/vibe-hub/blob/61ca887bc743f95c805a5ca2bc19ef749ac02107/ui/emulators.json) · [Linux programs](https://github.com/The-Vibe-Code-Dad/vibe-hub/blob/61ca887bc743f95c805a5ca2bc19ef749ac02107/linux/programs.json)

## Round 5 · Which add-ons earn a place?

### 14. What should come first?

**Save protection, then better cover art, then achievements.** Keep Home limited to Resume, Quick launch and Platforms. Put optional features in Setup, the Quick panel or game Details.

| Priority | Add-on | How it should work |
| --- | --- | --- |
| 1 | [Ludusavi](https://github.com/mtkennerly/ludusavi) | Preview detected save files. Add custom rules for Hub checkpoints and missing emulator folders. Back up after a verified clean exit. Prove recovery on a disposable profile before relying on it. |
| 2 | [RetroArch local thumbnails](https://docs.libretro.com/guides/roms-playlists-thumbnails/#thumbnail-folder-paths) | Reuse installed box art, title screens and snapshots offline. Fill gaps only. Preserve manually chosen artwork. |
| 3 | [RetroAchievements](https://api-docs.retroachievements.org/) | Add per-player progress to the [existing Achievements tab](https://github.com/The-Vibe-Code-Dad/vibe-hub/blob/61ca887bc743f95c805a5ca2bc19ef749ac02107/ui/hub.js#L320-L320). Keep credentials out of exports. Respect [Hardcore restrictions](https://docs.libretro.com/guides/retroachievements/) by disabling state shortcuts in that mode. |

### 15. Which improvements suit a couch and a handheld?

**Save two player-specific display presets.** Use larger text and stronger focus outlines for TV, compact rows for Handheld. Let the player switch from the Quick panel and keep the lounge wallpaper. Cocoon’s [saved layouts](https://www.cocoon-shell.com/news/cocoon-3-12/) and [controller editing](https://www.cocoon-shell.com/news/cocoon-3-1/) are useful references. Add optional smart collections for **Unplayed favorites** and **Recently added** inside Library.

## Release checks

Run these in order on disposable profiles with copies of test files. An unchecked item is a future acceptance test.

- [ ] **Protect progress** — Try an older link, a newer empty file, an incompatible core and a failed import. The previous working checkpoint must survive all four.
- [ ] **Protect both players** — With A playing and B active, reject B’s Resume and Close requests, including direct backend calls. Keep A’s files unchanged.
- [ ] **Restore safely** — Export A, restore B, save, restart and recover A. Test a separate save restore into an empty folder.
- [ ] **Verify Resume** — Play five games and repeat one. Keep the latest four distinct titles. Check the live game, a closed emulator, a reboot and a Steam game running past 90 seconds.
- [ ] **Limit images** — Capture twice, interrupt a third capture, then play a fifth title. Confirm one valid window preview per recent title and no lost states.
- [ ] **Trace input** — Click the same field with mouse and controller, alternate quickly, hold B, unplug and reconnect. Only the controller should open QWERTY automatically. No stray clicks.
- [ ] **Complete setup** — From sign-in, browse a folder, cancel once, select it, choose a core, add a launcher, reorder a tile and launch a game with the pad alone. Repeat with Pad initially off and Wayland access denied.
- [ ] **Recover the library** — Scan the ZIP both ways. Disconnect, rescan, reconnect and relink. Move Windows → Linux → Windows. Compare counts, title identities, manual labels, favorites and history.

## Evidence and limits

The review used disposable files against the Windows C# services and Linux Python modules. Linux input and time tests used simulated devices and a simulated clock on the Windows host. The cross-player Close test captured the request without closing a real game. Source inspection covered both backends. No personal saves were read or changed. Physical controller, Wayland, real Steam window tracking and emulator recovery remain unverified in this review.
