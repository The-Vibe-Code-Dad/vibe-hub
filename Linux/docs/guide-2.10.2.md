# VibeHub 2.10.2 · Game launch and full screen

## Start a game

Select the game in Library or Quick launch. If the game needs an emulator, review the installed choices and choose **Use & launch** beside a trusted program. Check the displayed paths before confirming. **Back** leaves the choice unchanged.

From **Title details**, choose **Set up & launch** on an unconfigured game. For an already configured game, choose **Launch**. A compatible checkpoint can offer a choice between loading it and starting without it. A live game offers **Resume**.

Under **Settings → System**, **Open Hub full screen** controls the Hub window at startup. **Start RetroArch full screen** requests full screen when launching games. Turning this off respects RetroArch’s own display setting. For the current Hub window use **Full screen now** or F11. Title details fills the Hub window. A game can have side borders to preserve its original proportions.

## Questions answered during the launch review

**1. Why could pressing Launch appear to do nothing?** The old command returned to the same details page when it found an unassigned emulator or missing program. The new command opens an actionable setup screen.

**2. Does finding a game also select its emulator?** Finding a file adds it to the library. Detection proposes programs and emulator cores. You choose a trusted program before it runs. For Game Boy, [Gambatte](https://docs.libretro.com/library/gambatte/) is a compatible RetroArch core.

**3. What if RetroArch is installed but no core is selected?** Choose a compatible core in setup. If none appears, select **Find emulators** and point to the installation folder. Use **Platform settings** for custom programs and the core installation guide. A missing game drive requires reconnecting it and rescanning.

**4. Who keeps the choice?** The current local player. Choosing a platform default affects that player’s games on the platform. If a game already has an override, repairing it changes only that title. Other players retain their choices.

**5. What if I press Select twice or back out?** The setup screen blocks duplicate launches while saving the choice. Back from a pending selection prevents a delayed launch. A selection already submitted can still be saved.

**6. What happens to my progress?** The launch continues through the existing checkpoint, shared-state approval, player and open-game checks. Full screen is requested at launch. The app keeps the stored emulator arguments and checkpoint identity unchanged. Changing the core itself can affect checkpoint compatibility.

**7. What if the emulator fails to start?** The app shows the error and offers a launch check or rescan. A nonzero emulator exit during the first 15 seconds also produces feedback for the current player. Check the selected executable, core, firmware, file format and game drive.

**8. How does this work with a gamepad?** The main action receives focus when Overview opens. The D-pad moves between controls. Press the bottom face button to select and the right face button to go back. The full-screen page keeps the primary action and title together, with a distinct focus ring and inset TV controls.

## Design and test notes

The launch controls follow [Google TV button guidance](https://developer.android.com/design/ui/tv/guides/components/buttons), [focus guidance](https://developer.android.com/design/ui/tv/guides/styles/focus-system) and [TV layout guidance](https://developer.android.com/design/ui/tv/guides/styles/layouts). The review used [Grill with Docs](https://github.com/mattpocock/skills/blob/main/skills/engineering/grill-with-docs/SKILL.md) to trace failures from discovery through handoff.

A Windows test used WebView2 and an isolated RetroArch configuration with Gambatte. The Game Boy title loaded, the game window matched the 1920 × 1080 display and the emulator exited normally. Browser checks used simulated gamepad actions at four sizes. Linux checks used an isolated test harness. A physical controller, live Linux desktop and other emulator cores were outside this launch test.

The earlier Vibe Guide controls for Windows are described in the [2.10.1 instructions](guide-2.10.1.md).
