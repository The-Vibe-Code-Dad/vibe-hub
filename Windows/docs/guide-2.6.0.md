# VibeHub & Vibe Pad 2.6.0 · Media and player profiles

## Pin a service to Home

1. Choose a player and open **Media**. Netflix, YouTube, Disney+, Prime Video, Spotify and Twitch are available on first use. No website loads until you open a tile.
2. Focus a service and press **X** on Xbox, **Square** on PlayStation or **Y** on Switch. You can also select the pin below the tile. Repeat to unpin.
3. Open **Home → Quick launch** and select the service. You can also start at **Home → Add service** to pin an existing service or create a shortcut. This works with the classic menus too.

Use **Edit order** to pick up a tile, move it with the D-pad and place it with the select button. You can mix games and services on Home. The order in Media is separate. Favorites, pins and recently opened services belong to the selected player. Streams stay out of game time, achievements and resume slots.

## Make it yours

Select **Media → Add service** to choose another preset or a custom website. For a home server, enter its full address with the port and path. Use HTTPS when available and keep passwords and access tokens out of shortcut addresses. Check the website before entering any account details.

Select the three dots, right-click a service, or press the top face button to edit its name, website, color, image, browser and control scheme. You can also mark it as a favorite, open it once in a separate browser or remove it. Removing a shortcut leaves that site's session in the player’s browser. Sign out on the site first to end it.

## Choose your browser

**Media → Settings → Preferred browser** starts on **Ask every time**. Pick an installed browser or the built-in player to set a default. Choose **Remember for this service** in the launch picker for one service only. To go back to your default, open **Options → Edit service**, set **Open with** to **Automatic** and **Browser** to **Player default**, then save.

| Open with | How it works |
| --- | --- |
| Automatic | Uses the service choice, then your preferred browser. Missing or undecided choices open the picker. |
| Built-in | Uses WebView2 on Windows or WebKitGTK on Linux. F10 opens the media controls. Press Alt + F4 to close the window. |
| External | Uses a dedicated profile in an installed Brave, Edge, Chrome, Chromium, Firefox or Vivaldi browser. Finish any first-use prompts. Hub looks in common installation locations on Windows and on the command path on Linux. |

The built-in player is separate from the Hub interface. Sign in directly on the service. Browser cookies are stored locally per player and browser, so changing browsers may require signing in again. A local player picker is not a password lock. Use separate operating system accounts if you need access control. Player backups include shortcut addresses and imported artwork. They exclude browser sessions. A full copy of the local data directory may contain signed-in browser data.

Some services restrict embedded browsers, pop-up sign-ins, codecs, protected playback or resolution. If a video won't play, open its options and try **Open in external browser once**. Select a supported installed browser in **Edit service** to keep using it. Automatic chooses a browser at launch and cannot detect a playback error inside a website. Streaming subscriptions and browser installers are separate.

## Optional enhancements

Open **Media → Settings** for your player. To customize one tile, open **Options → Enhancements**, turn off **Use player settings** and select its switches. Changes apply next launch. All VibeHub extras start off. Use a service’s own controls if its website changes.

- **Brave Shields** belongs to Brave. Choose Brave in the browser picker. To turn Shields on or off for a site, choose **Options → Enhancements → Open in Brave**, then use the lion icon in the toolbar. This opens the same streaming profile with the toolbar visible. The regular Brave app window uses that saved site setting.
- **Ad and tracker filter** blocks requests to a local list of common advertising and tracking domains. This list ships with VibeHub updates. It cannot remove every ad, particularly ads delivered in the same stream as the video.
- **SponsorBlock for YouTube** looks up community segments on video changes and every five minutes during playback. Only a four-character SHA-256 prefix goes into the lookup. The server also receives your network address. Choose **Undo** on a skip notice to replay it. Intro, outro and self-promotion skips have a separate switch. The lookup is read-only.
- **BetterTTV for Twitch** downloads the official script at first use, checks again on the next Twitch launch after 24 hours and uses its local copy if an update fails. The script runs in Twitch and can access the page and chat. Turn it off to stop loading it. VibeHub does not bundle the third-party script.
- **Skip visible intros and recaps** presses supported site buttons. **Hide player overlays**, **Hide YouTube Shorts**, **Focus mode** and **Turn off YouTube autoplay** can be switched independently. Autoplay uses the site's own switch, so YouTube may remember that preference.

The built-in player, Brave, Edge and compatible Chromium builds support extras. Browser restrictions can prevent local add-ons from loading. Chrome, Firefox and Vivaldi prompt you to continue without extras or pick a different browser. VibeHub uses a separate browser profile for streaming. Your everyday extensions are not copied.

## Vibe Pad during playback

The controller changes mode for the active service. See **Vibe Pad → Controls → Media** for your controller’s labels. Release held buttons when changing windows. Click the video once if its shortcuts don't respond.

| Action | Xbox | PlayStation | Switch |
| --- | --- | --- | --- |
| Pointer and scroll | Left and right sticks | Left and right sticks | Left and right sticks |
| Click or drag | A | Cross | B |
| Browser back | B | Circle | A |
| On-screen keyboard | X | Square | Y |
| Play or pause | Y | Triangle | X |
| Rewind or forward | LB / RB | L1 / R1 | L / R |
| Volume down or up | LT / RT | L2 / R2 | ZL / ZR |
| Arrow keys | D-pad | D-pad | D-pad |
| Enter | View | Create | − |
| Media controls | Menu | Options | + |
| Close service and return to Hub | Press both sticks | Press both sticks | Press both sticks |

**Standard** sends Space and the left and right arrows. **Video** sends K, J and L. **System** uses the desktop play, previous track and next track commands, which may affect another active player. Sites decide which commands they support. While the on-screen keyboard is visible, its typing controls take priority.

Hub tracks one streaming window at a time. Close it before switching players or starting a game. On Linux, allow **Connect desktop** in Vibe Pad on Wayland. External browser controls depend on the desktop reporting the focused browser. If it doesn't, use the built-in player or an X11 session. Linux playback also depends on available GStreamer codecs. See the [Linux guide](../../Linux/linux/README.md).

## Install this build

On Windows, close Hub and exit Pad from the tray before extracting the complete Windows ZIP into a writable folder. Keep the programs and supporting files together. Open **VibeHub.exe**. The Windows build requires the .NET 8 Desktop Runtime x64 and WebView2. If you move your installation, update the shortcuts and sign-in settings to point to the new location.

On Debian or Ubuntu, install the included package with `sudo apt install ./VibeHub-2.6.0-Linux-all.deb`. For the portable archive, extract the folder and run `./vibehub` as your usual desktop user. The portable version requires the dependencies listed in the Linux guide.

This 2.6.0 build combines Media with the player picker. The earlier player-only 2.6.0 build has the same version number. Use the presence of **Media** in the top navigation to identify the combined build. The updater checks for higher versions only.


## Choose a player

Every time you start VibeHub, choose a player on **Who’s playing?** Move with the D-pad or arrow keys, then press the select button or Enter. You can also click an avatar. Use **Add player** to create a new profile. **Manage players** changes names, colors and avatars without changing player IDs.

Everyone sees the same installed games, linked folders and launchers. Changes to these locations apply to everyone. Each player has separate favorites, hidden titles, Quick launch pins, collections, history, notes, artwork, music, achievements, Home layout, emulator choices, linked saves and checkpoints. Windows startup, controller settings and full-screen launch stay with the device.

These are local profiles on one computer. Anyone at the picker can choose any avatar. The picker does not lock files, change Windows accounts or sign out of Steam or other services.

## Leave a game for another player

1. Launch the game from VibeHub. Press both sticks together to return to Hub. The game can still be running at this point.
2. Select your avatar or **Menu → Switch player**. If there are no active games, the picker opens directly.
3. For compatible RetroArch sessions, select **Save & switch**. VibeHub asks each game for a fresh checkpoint, verifies a recovery copy, requests a normal exit and waits for the process to end. It waits for automatic backups before opening the picker.
4. When you come back, select **Load state** on Home. You can also open the title in Library and choose **Load my checkpoint**. Games stay closed until you launch them.

If a checkpoint fails, the switch pauses. Save and quit inside the game, then try again. A game that already finished saving can remain closed. VibeHub never force-quits games to complete a profile switch. For a damaged checkpoint, open the game’s details and choose **Save & backup → Recover last checkpoint**.

## Which games work?

- **RetroArch** uses a separate save directory for each player and game. Automatic checkpoints need a compatible core and the default Hub state controls. Hardcore safety and disabling RetroArch checkpoints turn automatic snapshots off. Your regular in-game saves still use the private directory.
- **Dolphin** launches with a separate user directory per player. The first launch may require configuring controllers or settings. Save and quit in Dolphin before switching. Use Link save for a compatible existing state.
- **Other emulators, PC games and online services** can store progress outside Hub. Choose a separate in-game user, account or save slot where available. Use the game’s save and quit controls before switching players. A launcher can start an independent process that Hub cannot track. Check the launcher, too. Quick launch apps are outside automatic game shutdown.

Existing shared save files are left in their original locations. VibeHub does not assign those saves to a player automatically. **Details → Link save** lets you identify an existing file. Linking an ordinary save does not redirect where a game writes progress. A preview picture cannot restore gameplay.

## Backups

**Settings → System → Player backup** exports this player’s profile with referenced art and music. Restore and Undo apply to that player only. For game saves, choose **Add-ons & recovery → Back up saves** to export your managed RetroArch files and any additional saves you select. Back up Dolphin user directories and external game data separately.

On Windows, Hub data remains under %LOCALAPPDATA%\VibePC\Data. The original player IDs and companion launcher mapping are preserved. Resume\States contains managed RetroArch saves. Resume\Dolphin contains separate Dolphin user folders. Copy the whole Data directory with Hub closed for a complete local backup of Hub-managed data.
