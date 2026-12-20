# Save & switch decisions · 2.4.1

This historical design predates separate profiles. See the [2.9.0 Windows guide](guide-2.9.0.md) for current behavior.

This [Grill with Docs](https://github.com/mattpocock/skills/blob/main/skills/engineering/grill-with-docs/SKILL.md) follow-up records how the release handles an unattended game.

## Round 1 · Permission and availability

1. **Must the owner be present?** No. The active player can request a controlled handoff for a managed RetroArch session. Normal Resume and Close remain owner-only. The request must name the current player, game and active session. Local players are preferences on a shared PC.
2. **Should every player switch close the old game?** No. Switching profiles leaves it alone. Starting another game presents the handoff choice. A different game can be launched alongside an unsupported title. Starting a second copy of the same tracked game is blocked.
3. **Can a disconnected launcher be treated as an exited game?** No. Steam and desktop launchers may detach. When Hub cannot find a game process, it stops provisional tracking without foregrounding Hub after the timeout. It cannot back up on a verified exit in that case.

## Round 2 · Snapshot and release

4. **Does a preview count as a save?** No. A recent game can have a save thumbnail, a replaceable window capture or artwork. Only a checkpoint can unlock Save & switch. Generated captures use one file per recent game and player. Save generations have separate retention.
5. **Which command closes a game?** On Windows the [RetroArch native menu](https://github.com/libretro/RetroArch/blob/v1.17.0/gfx/common/win32_common.c#L738-L799) selects the auto slot and saves in the managed child. Hub checks the process, window class and menu actions first. After a verified checkpoint it requests a normal window close. Linux requests RetroArch quit over its private process input. If confirmation is required it retries once for the same process and player. Neither handoff uses forced termination. See the upstream [command definitions](https://github.com/libretro/RetroArch/blob/master/command.h) and [command transport](https://github.com/libretro/RetroArch/blob/master/command.c).
6. **What unlocks an exit?** A changed, nonempty player slot, stable across multiple reads, must copy successfully and contain a complete supported RetroArch state. The decoder checks block bounds, memory and end blocks, and compressed chunks. A staged handoff copy remains available. These checks cannot prove that a specific core accepts the payload. Unknown files, stale timestamps, timeouts and failed exits stop the next launch.
7. **Can the first player lose a battery save?** A shared in-game save can still change. Offer a private RetroArch save folder per player and game. Keep this opt-in so an upgrade leaves existing save paths available. Hardcore safety disables the managed save-state launch override.

## Round 3 · Recovery and evidence

8. **How do we handle unsupported games?** Keep the session open, ask the owner to save inside the game when available, or launch a different title with the resource cost visible. Never promise a universal process freeze.
9. **What survives a restart?** Player data, the last available on-disk state and recovery copies. A live window requires a running process. A recovered process without the managed command channel needs manual saving.
10. **What should be tested before relying on it?** Use a disposable game with a supported core. Compare the original and new save, resume as the original player and verify the scene. Repeat with an unavailable core, a stale save and a truncated state. Test the physical gamepad and Wayland permissions separately. See the versioned checks in Check and linux/test_release.py.

## Round 4 · Backup timing and recovery

11. **What if the second player needs the same files?** An active local backup holds the next launch of that title until it completes. Canceling the launch keeps the backup running. A failed report pauses that launch. Ludusavi must report the selected game and nonempty save files. See the [backup CLI](https://github.com/mtkennerly/ludusavi/blob/v0.31.0/docs/cli.md).
12. **Can a bad retry destroy the last good copy?** Both hosts validate the staged checkpoint before replacing a recovery file. An invalid replacement leaves the older file in place. Save exports remain important because these copies live on the same disk.
13. **Does a game disappear when a fifth game is played?** The older card leaves Home. Select the game in the library to choose the private RetroArch state. Players can still choose a fresh start.
14. **How much did the tests prove?** On Windows 1.17.0 and Debian 1.14, real RetroArch and Nestopia saved disposable content and reloaded it after two handoffs. Linux used headless input and video. Other emulator builds, cores, live cloud accounts and physical controller behavior need separate testing.

The interface follows [Google’s TV focus guidance](https://developer.android.com/design/ui/tv/guides/styles/focus-system) and [Material 3 design guidance](https://developer.android.com/develop/ui/compose/designsystems/material3) with visible focus, tonal surfaces, rounded controls and larger touch targets.
