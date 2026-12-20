# VibeHub & Vibe Pad 2.14.16 | Code and flow review

**20 December 2026 · Local candidate**  
Windows starts from the installed 2.14.15 source. Linux starts from its separate 2.14.11 source. The two editions share interaction rules and keep their own launchers, media features and desktop controls.

**Will the app keep my place and protect my progress?** The most consequential fixes cover missing files at sign-in, interrupted player exports and commands that might reach the wrong game or page. Keyboard and controller tests also exercise where focus goes after opening, refreshing and dismissing a panel. The installed applications and real profiles were left alone.

## Round 1 · Who owns what?

**1. Can a missing file keep everyone out of the library?**  
It could. A manual entry went through file detection without the same error handling used for a folder scan. Both editions now skip an inaccessible file, report the problem and continue scanning. A previously catalogued title stays offline while its path is still linked. Removing the link drops that cached entry. Reconnect the drive and rescan to play.

**2. Does changing controllers change players?**  
No. Controller labels follow the active device. The active player owns personal choices, and the session owner keeps the running game. Windows now updates Vibe Pad’s fallback shortcut labels when a different controller family connects. The saved shortcut still refers to the same physical buttons.

**3. Can a slow request reopen a previous player’s browser picker?**  
The hosts now ignore replies from an older page after reload. The media picker checks the player, panel and tab before displaying results. Moving to Settings or switching players while browser detection runs leaves the newer screen in place.

**4. Is a player export a complete game backup?**  
No. It includes the profile and eligible artwork and music. In-game saves and emulator checkpoints need separate backups. Both editions finish a temporary ZIP beside the selected destination before replacing the previous export. Simulated file and write failures left the earlier archive byte-for-byte intact.

## Round 2 · What should Select and Back do?

**5. Which control should receive Select?**  
The visible focused control in the active panel. Hub makes the page behind a dialog inactive and skips hidden, disabled and inactive controls. Tab and Shift+Tab include multiline fields. After a refresh Hub looks for the same action and item. If the original is gone, controller users get a remaining control.

**6. What if someone presses Select twice?**  
Close, remove, disconnect and unlink prompts start on a way out. A second press leaves the game, collection, connection or folder alone. The setup wizard also blocks controls beneath its busy panel. Existing save and installation guards still apply.

**7. Where does Back stop?**  
At Home or the player picker. Minimize remains a separate command. In the Windows Guide, Back from More → Audio outputs returns to More with Audio outputs focused. Another press restores More on the main Guide. Three controls can open the same service list, so the Guide records which one was used. A new Guide session clears this history.

**8. Can the desktop steal Back?**  
In a Linux file chooser, a controller with desktop access could send a right-click. Back now cancels the chooser and waits for release before resuming desktop input. Outside the chooser the normal desktop right-click remains available.

**9. Why keep visible Back and Cancel buttons?**  
This desktop app also supports a mouse, touch and keyboard. A visible exit gives those users the same route as the controller. The desktop launcher stays open at its root. Google’s TV recommendations inform focus and direction here. Desktop window behavior remains specific to VibeHub.

## Round 3 · What happens during play and playback?

**10. Can I run two Dolphin games as one player with checkpoints off?**  
No. They would use the same Dolphin user folder. Windows now checks the running emulator independently of checkpoint eligibility, including Hardcore mode. Save and quit before launching another Dolphin title. Other compatible parallel launches remain available.

**11. Which game should the Windows Guide control?**  
When no layout has been selected, prefer the active player’s tracked foreground game. Keep an explicit picture-in-picture pair together. A different player’s window cannot become the new target through this lookup. Two temporary windows exercised these cases on an isolated Windows desktop.

**12. What happens if a media edit fails to save?**  
Hub keeps the previous pins, favorites and services and leaves the editor available. A one-time browser choice opens a picker without a Remember option. The player’s preferred browser stays unchanged. A service-specific browser choice still takes precedence for normal launches.

**13. Can the video change when I press Enter on chat?**  
Focused Grayjay chat controls now take Enter or Space before the playback shortcut. The feed also uses the video URL to keep the correct item selected when two titles match. Returning from picture in picture retains the existing chat preference.

**14. Do extra services need to be connected to use the app?**  
No. Players can keep a local library and use Vibe Pad without linking accounts. Integrations returns to the provider the player opened. The review used simulated providers and did not sign in to anyone’s accounts.

## Round 4 · What changed for maintainers?

**15. Where should the next navigation fix go?**  
Both source trees now use the same `ui/navigation.js` for Hub dialog state, focus, Back and spatial movement. Keep the two copies identical. The Windows Guide has its own history in `ui/guide.js`. Windows shortcut settings moved into `ui/controller-settings.js`. The platform hosts own window selection and message lifetimes.

**16. How can a regression be reproduced?**  
Use the synthetic bridge in `Windows/Tests/bridge.cjs`. The controller tests share it directly. The previous tests extracted functions from another test file as text. `flow.test.cjs` covers failed saves, late replies, confirmations and keyboard navigation. `guide-button.test.cjs` covers nested returns, small screens and stale requests. `FlowChecks.cs` and `linux/test_profiles.py` exercise missing files and failed exports.

**17. What is still worth checking on hardware?**  
Try a physical controller swap, wake and reconnect, a native Linux file chooser under X11 and Wayland, a live game and an external video service. Confirm that the Guide returns to the intended window and that controller labels match the device. Hardware, provider accounts and a full Linux graphical session were outside this Windows test run.

## Verification and limits

| Area | Evidence |
| --- | --- |
| Windows | Both apps built. Native tests used an isolated desktop, synthetic windows, local video and temporary files. Additional checks covered the Guide, picker, launch cancellation, Dolphin pointer detection and TV sections. |
| Interface | 12 Node suites passed. Tests used headless Edge and in-memory fixtures. Back, dialog focus, media and launch tests also exercised the Linux interface. Launch checks passed 19/19 on Windows and 17/17 against Linux UI files. |
| Linux | 79 Python unit tests passed on Windows with desktop dependencies simulated. Separate display and Dolphin file detection checks passed. Ruff found no F or E9 issues in 25 Python files. The full Linux-only executable fixture was not run. |
| Maintenance | Formatted 76 C# files, 59 interface scripts and styles, and 25 Python files. Python syntax trees matched before and after formatting. Generated icon data and scripts assembled at runtime were kept separate from bulk formatting. |

The review covered both current source trees, build and packaging logic, and the test harnesses. Archived versions, downloaded dependencies and personal profiles were excluded from edits. Results establish the exercised behaviors. They do not certify every hardware combination or third-party service.

## Guidance used

The project’s [Grill with Docs workflow](https://github.com/mattpocock/skills/blob/main/skills/engineering/grill-with-docs/SKILL.md) guided the questions. The glossary now distinguishes the focused control from the current page and explains offline titles. Existing decisions about player ownership, browser choice, controls and paired playback still apply.

- Google’s [TV navigation](https://developer.android.com/design/ui/tv/guides/foundations/navigation-on-tv) and [focus system](https://developer.android.com/design/ui/tv/guides/styles/focus-system) informed the one-step return tests and visible focus checks.
- Google’s [TV button guidance](https://developer.android.com/design/ui/tv/guides/components/buttons) informed the confirmation labels and emphasis.
- Google’s [inert guidance](https://web.dev/articles/inert) and the [W3C modal dialog pattern](https://www.w3.org/WAI/ARIA/apg/patterns/dialog-modal/) informed focus containment, cancellation and restoration.
- Microsoft’s [File.Move reference](https://learn.microsoft.com/en-us/dotnet/api/system.io.file.move?view=net-8.0) documents the replacement operation used after a Windows export completes.
