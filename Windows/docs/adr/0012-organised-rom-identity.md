# Keep existing game IDs when the ROM organiser changes relative paths

Accepted for Windows on 21 December 2026.

[Relinking](0001-portable-game-folders.md) preserves the root used to calculate a game ID. Sorting a file into a system folder changes its path relative to that root. Recalculating its ID would detach history, favourites, overrides and checkpoint associations across players.

Keep a shared mapping from the new location ID to the original game ID in `sources.json`. Apply the mapping during both full discovery and saved catalogue validation. A new file at the old path receives a distinct ID. Ignore stale ES-DE references to a moved, missing file. [Player data](0002-share-games-separate-player-progress.md) stays under each player's existing ID.

Persist pending moves before transferring files. Once the batch finishes, store only completed mappings and adjusted manual links. If interrupted, reconcile a missing original with the matching destination size and modification time on load. Recovery never repeats the move. Inconclusive offline paths can wait for both drives to return.

This is local metadata. Exported folder maps carry source locations only. Older versions and Linux readers do not understand individual move mappings. Windows applications outside VibeHub may need a separate rescan.
