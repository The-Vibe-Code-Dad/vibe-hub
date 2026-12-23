# Keep installed emulator versions available to previous players

Accepted for Windows, 22 December 2026.

Several players can share an installed emulator and still use different launch arguments, controller mappings, checkpoints or portable saves. Replacing a program in its existing directory could change every player's next session. In particular, the RetroArch checkpoint identity includes the program, core path, command arguments and core timestamp.

Install an update or repair into a separate VibeHub directory. Commit only the requesting player's selection after verification. Keep one previous selection for Restore and retain the underlying files. Updating the same emulator preserves launch switches. Repair uses the catalog command. Reset changes the VibeHub launch and controller preferences. Existing game overrides take precedence in every case.

The trade-off is disk use. A cancelled batch can leave completed installations and the verified core archive. Portable saves may need relinking. A saved checkpoint can require the previous emulator. Do not assume that an unselected installation is unused or empty.

The [setup review](../patch-review.md), [ownership decision](0002-share-games-separate-player-progress.md) and [launch decision](0008-launch-setup.md) describe the supporting checks.
