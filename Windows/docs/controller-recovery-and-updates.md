# Controller recovery and update notices

Local review · December 20, 2026 · Publishing **HOLD**

## 1. When should the sticks start moving the pointer again?

Release the game's claim as soon as its exact process exits. A graphics reset can delay the next Hub timer tick. In the reported failure the game had exited, a launcher remained open and the foreground media player still had controller reservations. The hardware subsequently produced normal stick input.

[GameInputMarker](../Hub/GameInputMarker.cs) watches the process ID and start time with an independent [Process.Exited](https://learn.microsoft.com/en-us/dotnet/api/system.diagnostics.process.exited?view=net-8.0) handler. A late callback disposes its own handle. Resetting the named event could take the controller away from the next game. If Windows denies process access, the existing session cleanup remains responsible. No timeout ends a game or assumes a save succeeded.

[GameExitChecks](../Tests/GameExitChecks.cs) starts a test process, holds the UI loop idle and exits the child with code 42. Game, pair and pause markers clear. A different game retains its controller. Reusing an ID with the wrong start time, a late callback and an old pair changing selection cannot claim the new session.

## 2. What if Windows still reports a minimized window in front?

[Pad](../Pad/Program.cs) checks [IsIconic](https://learn.microsoft.com/en-us/windows/win32/api/winuser/nf-winuser-isiconic). When minimized Hub or media windows retain foreground, [DesktopPointer](../Pad/DesktopPointer.cs) permits pointer controls after the game releases input. A transition releases held clicks and waits for neutral sticks and buttons. Rechecking the foreground window and reservation before sending input prevents an unintended click or media command during a switch. Pause, Guide, visible players and live games retain their controls. The Linux desktop has a separate process and input model.

## 3. Where should the user find Update?

Keep **Menu → Update** and **Settings → System → Update** in Hub. Pad has **Update** beside VibeHub and **Check for updates…** in the tray. Both request the existing [Hub panel](../Hub/HubUpdatePanel.cs) with a single command. Hub waits for a selected player, keeps unrelated dialogs open and checks again on request. **Later** receives focus on an available release. Select or Back returns to the originating control. A late reply cannot reopen a canceled panel.

## 4. How often should a notification appear?

[UpdateNotice](../Hub/UpdateNotice.cs) shares one daily metadata check and remembers the version already announced. A named event prevents simultaneous polls. The only saved fields are the next check time and version shown, in update-notice.json outside player data. Failed background checks retry after an hour. Manual checks remain available. The existing [release parser](../Hub/GitHubUpdate.cs) uses [GitHub's latest release endpoint](https://docs.github.com/en/rest/releases/releases#get-the-latest-release) and requires a newer stable version and a matching package with size and digest. It sends no library or player details. The background check never supplies an install offer. The manual installer retains its confirmation, busy checks and package verification.

[PowerToast](../Pad/Power.cs) draws both notices in the same location for four seconds. It uses [non-activating Windows styles](https://learn.microsoft.com/en-us/windows/win32/winmsg/extended-window-styles) and ignores pointer input. Pad defers the check during game input, Guide, keyboard, media controls or a visible battery warning. A battery warning can interrupt an update notice. Hub handles notices when Pad is closed.

## 5. What passed and what remains open?

- The Windows Guide suite passed 83 checks including abnormal exit, pointer ownership, release filtering, shared scheduling, offline retry, busy deferral and duplicate suppression. The pointer and picker suites passed 10 and 19 checks respectively. The Dolphin window classifier passed 12 cases.
- A local virtual-controller harness passed 19 checks including held input on exit, a surviving launcher, a restored player, manual pause, Guide and disconnect. Native Windows tests ran on an isolated desktop and confirmed identical battery and update bounds, preserved focus and four-second dismissal.
- [Headless UI checks](../Tests/updates.test.cjs) covered both platforms and the local Windows interface with simulated releases. They exercised keyboard focus and Enter, controller Select and Back, narrow Pad layouts, failure, cancellation, an active dialog and focus restoration. Existing flow tests passed. An isolated launch verified both signals sent to an already open Hub.
- Both Windows applications built. The maintained Hub source has an existing unused runtime field warning on a clean compile. See the [Linux review](../../Linux/docs/update-notices.md) for platform limits.
- A real GPU fault was not induced. Process exit detection does not repair a graphics driver or forcibly terminate a hung game or Hub. Live package installation and restart were outside this test. No release was published.

## Review sources

[Google engineering review](https://google.github.io/eng-practices/review/reviewer/looking-for.html) informed the failure cases and the decision to reuse the installer. Google’s [TV navigation](https://developer.android.com/design/ui/tv/guides/foundations/navigation-on-tv), [focus](https://developer.android.com/design/ui/tv/guides/styles/focus-system), [buttons](https://developer.android.com/design/ui/tv/guides/components/buttons) and [keyboard focus](https://web.dev/learn/accessibility/focus) guidance informed the Select, Back and focus tests. The [Material overview](https://m3.material.io/components/snackbar/overview) required JavaScript, so its details were unavailable. The [Android snackbar guide](https://developer.android.com/develop/ui/compose/components/snackbar) supported brief feedback. The existing desktop low-battery popup determined appearance and duration.
