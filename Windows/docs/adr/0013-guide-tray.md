# 0013 · Keep Vibe Guide and PiP in the Windows tray

Accepted for Windows on 21 December 2026. Extends [ADR 0006](0006-pair-live-game-and-media.md) and [ADR 0009](0009-video-before-game.md).

## Decision

Closing the library hides it. The same process keeps the current player's video, controller reservations, pause watchdog and Guide. Opening the library temporarily restores the original windows. Hiding the library restores a verified pair after Windows completes the close event. Explicit **Park both** remains parked. **Exit VibeHub** in the tray closes the host when active sessions and pending work have finished. Installation and shutdown can still close the host.

## Why

A separate process would need to take ownership of live player windows, authentication, pause handles and pending operations. Keeping one host preserves those lifetimes. The trade-off is that closing the library leaves the process in memory.

## Input

A layout change leaves the chosen control target in place. Pinning a video for play or restoring a pair from the library selects the game. Guide commands take precedence. In-game right-stick media shortcuts require explicit opt-in. A popup can take mouse focus without turning game input into desktop clicks. A physical controller is available to other applications that poll it independently. Automatic pause applies only to supported offline emulator sessions launched by the active player.
