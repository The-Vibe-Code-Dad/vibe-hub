# VibeHub 2.10.1 for Windows · Vibe Guide

Use your controller to keep a game and a player on the same screen. You can change the picture, controls and sound independently.

## Open the Guide

1. Start Vibe Pad and leave it in the tray. Choose a player in VibeHub and start your game. For the most reliable overlay, use a window or borderless full screen.
2. Press the Xbox, PS, Home or equivalent logo button. If Windows or Steam takes the button, hold **View + RB for 0.6 seconds** on Xbox, press **Ctrl + Alt + G**, choose **Vibe Guide** in the Pad tray menu or use the Hub Quick panel.
3. Use the D-pad, Select and Back. The Guide shows the controller labels. Left and right change a selected volume slider by five points. Press the logo again to dismiss. Some games still receive input in the background. Pause first if a stray input could affect play.
4. In **Vibe Pad → Settings**, try **Test button**, turn off logo activation or change the fallback. The other choices correspond to View + LB, View + Y and Off. Windows and Steam keep their own shortcuts.

## Play and watch

- **Add picture → Plex** opens the service. Start a video, reopen the Guide and choose **Play in corner**. You can use another configured service or select an existing video window. Adding a missing preset also adds it to that player’s Media page.
- Pick one of four **Preferred corner** positions. Use the size button to cycle through Small, Medium and Large. The initial choice is top right and medium. Each player has a separate preference for each Windows display.
- **Swap views** puts the game in the corner and enlarges the video. Swap again to go back. **Control game** or **Control Plex** chooses where the controls go. **Hide** and **Show** keep the session available.
- For games launched elsewhere, choose **Select game**. Choose the actual game window. Launchers, exclusive full screen, games with fixed sizes, DRM restrictions and players that pause when minimized may limit the layout. If resizing fails, try windowed mode and a larger corner size.
- **More → End picture in picture** restores the window layout and temporary sound changes. Both apps stay open.

## Choose sound

Open **Audio outputs** while both sources are playing. Choose an output under Game, then one under Plex or your other player. Chat has its own output section when available.

| What you want | Game | Plex or music |
| --- | --- | --- |
| Play privately while someone watches TV | Headset | TV |
| Hear the game on the TV and music privately | TV | Headset |
| Listen only to the video | None | TV |
| Listen only to the game | Headset | None |
| Use one device for both | TV | TV |

**None** mutes that source. Select a device or use the speaker button to hear it again. **Game only**, **Both** and **Plex only** change the mix without changing the assigned devices. Discord stays independent. **More → Restore volume and mute** undoes temporary Guide changes when the sessions are still available.

Windows remembers device assignments per application across launches and VibeHub players. Other windows using the same application or browser can follow that choice. **Windows default** removes the assignment for that app. The Guide does not change the PC’s default output. The system volume buttons under **More** affect the system mix.

If one game keeps two output streams active, the Guide mutes its extra stream once the chosen one is active. Ending the pair releases that temporary mute. The check mark shows the saved choice. **Playing on** shows where Windows currently reports active playback. If they differ, resume playback, check the app's output selector or reopen it after saving your progress. Connect a missing headset or TV and wait for Windows to detect it. If separate audio is unavailable, try the dedicated player, the app’s own sound settings or **More → Windows mixer**. A shared browser tab may lack individual volume or output control.

## Discord and music

Open **Discord**, pop out a call in Discord, then select that window in the Guide. The compact panel shows output volume. Change your microphone and deafen settings inside Discord.

Start music in Spotify, TIDAL or another Windows media player. Choose **Music**, select the session and choose **Show mini player**. Use the Guide to pause, play or change track when the player publishes those actions. Some services appear under their browser name. A mini player and video share one corner.

## Close and resume

- **Close Plex** asks for confirmation and returns controls to the game. Check the title before confirming, especially if other tabs are in the same window.
- **Close game** with paired video leaves the video open. With no paired picture, choose **Save & return to Hub** for a supported game. The confirmation starts on Cancel. The Guide requests a new checkpoint and checks it before asking the emulator to close. Choose **Load state** from Home to resume.
- Managed RetroArch and compatible standalone Dolphin and mGBA sessions can use checkpoints. A failed save leaves the game available for manual attention. If a checkpoint succeeded but exit stalled, finish quitting in the emulator.
- Save other PC and Steam games in-game before choosing **I saved · Close game**. Respond to the game’s exit prompt. Review Steam Cloud status if prompted. A regular restart uses the game's own saves. **Keep running & return** leaves a tracked game running so you can resume it while it remains open.

## Installation and recovery

The Windows x64 build needs the .NET 8 Desktop Runtime and WebView2. For a manual install, finish games, close Hub, exit Pad and extract the entire Windows ZIP to a writable folder. Start VibePad.exe and VibeHub.exe. To roll back, close both and extract the previous Windows ZIP into a separate folder. Keep your player data and saves. See docs/guide-2.9.0.md in the package for profile setup, save paths, backups and emulator requirements.
