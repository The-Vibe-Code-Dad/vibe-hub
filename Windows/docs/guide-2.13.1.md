# VibeHub 2.13.1 · Dolphin launch fixes

Open your player to refresh the library. VibeHub checks Wii and GameCube `.bin` files for a disc header. Dolphin system files such as `fst.bin`, `misc.bin`, network data and fonts disappear from the game list. The files stay on disk.

## If Dolphin shows a warning on Windows

Select the **Opening** or **Check Dolphin** tile. You can also open the **Quick panel** and select the pending launch.

- **Show Dolphin** brings the emulator message forward.
- **Close window** dismisses the invalid-disc warning or asks the startup window to close normally.
- **Clear failed launch** stops tracking an unconfirmed launch. Use it only if no game started. It leaves Dolphin open and creates no checkpoint. Dismiss any remaining prompt before trying again.

Once the game window opens, the badge changes to **Running** and the normal game controls return. Save before quitting a running game.
