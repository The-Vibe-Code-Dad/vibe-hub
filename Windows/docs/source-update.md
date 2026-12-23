# VibeHub and Vibe Pad for Windows

Source review, 22 December 2026 · First round since 2.14.16. The [combined review](patch-review.md) covers later changes.

## 1. What can I change for one player?

Customize [Home](home-layout.md), choose a [library cover layout](library-covers.md) and set [upscaling for a game](game-upscaler.md). A new resolution takes effect at the next launch. A cached library can appear while the Hub checks folders. A cancelled scan leaves the previous library available. [Profile checks](../Tests/ProfileChecks.cs) and [Guide checks](../Tests/GuideChecks.cs) exercise switching, interrupted saves and commands that belong to a previous player.

## 2. What happens when I close the library?

The [tray menu](../Hub/GuideTray.cs) keeps the Guide and a paired video available. To quit, finish active work and select **Exit VibeHub** in the tray. [The tray decision](adr/0013-guide-tray.md) explains how reopening the library restores windows. In-game media shortcuts require opt-in.

On Windows 11, eligible offline sessions can pause when the Guide takes control. The [session checks](../Hub/EmulatorPause.cs) require a local emulator the Hub launched for the current player. The [pause code](../Hub/OfflinePause.cs) checks the executable path, session, process, start time and window. Selecting another window cannot grant that permission. The watchdog releases the pause if the Guide stops responding. Windows 10 skips this feature. Pause relies on Windows process-state functions that may be unavailable. Pause a game manually before leaving it unattended.

## 3. Can I preview file changes?

Yes. Review the proposed moves, deselect files to keep in place and confirm the selected items. **Cancel** has initial focus. [The organizer](../Hub/RomOrganiser.cs) skips ambiguous sets and conflicting names. It records pending moves so that a restart can reconcile completed ones. [Existing IDs](adr/0012-organised-rom-identity.md) keep player history and overrides attached to a moved file. Saves stay in place. External launchers and save associations may need updating.

For **Firmware, BIOS & keys**, link a local folder named `ROMs` in Library setup. [Refreshing](../Hub/Firmware.cs) only reads local files. **Create folders** adds the inventory directories and a scan exclusion. **Detected** still needs checking in the emulator. Later changes added confirmed local copies for supported destinations. [Optional setup](recommended-installs.md) covers 55 systems.

## 4. What changed in Vibe Pad and keyboard navigation?

The [desktop pointer](controller-pointer.md) shows the click location and yields to a physical mouse. Failed settings changes restore the saved value without undoing a newer edit. [Pad tests](../Tests/pad-settings.test.cjs) cover delayed replies and keyboard focus. In Hub dialogs, move with the D-pad or arrows, select with A or Enter and go back with B or Escape. [Credits](licenses-donations.md) work offline. Opening a listed website is a separate action.

The review used [Google's code review guide](https://google.github.io/eng-practices/review/reviewer/looking-for.html), [TV navigation](https://developer.android.com/design/ui/tv/guides/foundations/navigation-on-tv), [focus](https://developer.android.com/design/ui/tv/guides/styles/focus-system), [button states](https://developer.android.com/design/ui/tv/guides/components/buttons) and [keyboard focus](https://web.dev/learn/accessibility/focus) to check reachability, visible selection, Back and focus restoration. The [Material 3 site](https://m3.material.io/) required JavaScript, so its detailed visual specifications remain unverified.

## 5. What did the tests establish?

Both x64 Release projects built with .NET SDK 10.0.405. [Run.ps1](../Tests/Run.ps1) passed with fresh test profiles. The test data lives outside the Windows source directory because the scanner excludes folders named Windows. Additional checks covered pause timeout, pointer handoff, launch failure, cached startup, interrupted moves, resolution choices and ownership. Edge ran all 22 interface scripts with simulated input. Regression cases included an invalid folder choice, loss of focus after refresh and stale settings replies. The [Linux review](../../Linux/docs/source-update.md) describes shared behavior.

## 6. Is this an installed update?

No. The Windows source now needs the [x64 .NET 10 Desktop Runtime](https://learn.microsoft.com/en-us/dotnet/core/install/windows) and WebView2. The earlier .NET 8 updater cannot complete that migration by itself. See the [build instructions](../README.md). A packaged upgrade, physical controller input, real game sessions, capture and signed-in media services still need live checks.
