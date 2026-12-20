# VibeHub 2.6.0 · Player profile review

Keep the shared library and the startup picker. The two-player test confirmed that a supported game closed and reloaded the right checkpoint. Fix how failures and untracked games are handled before promising the same result for every title.

This review covers the installed Windows build. The answers use the shared-library decision, Windows test results and Google’s TV and Material guidance. Google informs the interaction design. The rules about saving, ownership and closing games are VibeHub decisions.

## Fix first

1. **Keep failed backups visible** — A quick failure can disappear from the switch check. Preserve the outcome until the outgoing player sees it. [Q18](#q18)
2. **Restore the owner’s backup settings** — A game reconnected after a restart can lose its backup instructions. Confirm before closing it. [Q19](#q19)
3. **Flag a lost launcher connection** — After 90 seconds with no matching Steam process, Hub drops tracking. The game may still be running. [Q20](#q20)
4. **Check manually added save files** — Apply the same player ownership rules to manually chosen files as to automatic archive entries. [Q23](#q23)

**What to do today**  
Use **Save & switch** for compatible RetroArch sessions. Check **Save & backup** for the backup result before relying on it. For other games, save and quit inside the game and check its launcher. Anyone who can use the picker can open a local profile.

## Round 1 · Who owns what?

Two people can open the same title without sharing a Home screen.

<a id="q1"></a>
### Q1. Should everyone see the same installed games?

**Keep**  
Yes. Keep one catalog of installed games and launchers. Let each player decide what to pin, hide, favorite or collect.

Both existing profiles saw the same 256 entries in the final upgrade test. Their IDs and history counts survived. Changing one player’s thumbnail folder left the other player’s choice untouched.

**How to check**  
Hide a game for A, then open B. B should still see the title. Unlinking a shared folder should warn that it affects everyone.

*Windows upgrade test · Hub/Profiles.cs 6–24*

<a id="q2"></a>
### Q2. Should the picker appear even for one player?

**Keep**  
Yes. Start at “Who’s playing?” every time Hub starts. Show only names and avatars with their colors. Wait for a selection before loading Home.

The Windows picker returns a short roster. History, wallpaper, notes and recent-game previews stay out of that response. The one-player test focused the first card without opening it.

**How to check**  
Start with a single player and press Back, Menu and Search. No player data should appear until a card is activated.

*Hub/PlayerBook.cs 22–25 · Hub/Profiles.cs 37–64 · Picker tests* · [TV navigation and Back](https://developer.android.com/design/ui/tv/guides/foundations/navigation-on-tv)

<a id="q3"></a>
### Q3. Should a rename preserve saves and launcher links?

**Keep**  
Yes. Keep the original player ID when the name, avatar or accent changes. Two people can change how they look without exchanging progress.

The editor updates the existing row. The companion launcher uses its ID. A conflicting name can still require manual account selection in the companion.

**How to check**  
Edit a player, reopen the picker and check the same game’s checkpoint, favorite and account mapping.

*Hub/PlayerBook.cs 28–43 · Windows rename and upgrade tests*

<a id="q4"></a>
### Q4. Should players be able to lock a profile?

**Consider**  
Yes, as an opt-in feature. A lock should cover opening the profile, editing it from Manage players and changing the lock. Keep it off by default for shared family use.

Today, anyone at the picker can select or edit any profile. Google TV offers a separate PIN per profile. A VibeHub PIN would limit access through Hub. Windows files and external accounts would still need their own protection.

**How to check**  
With A locked, cancel a PIN prompt from both Open and Edit. Stay at the picker. B should remain selectable without A’s PIN.

*Hub/PlayerBook.cs 28–43 · ui/profiles.js 45–73* · [Google TV profile locks](https://support.google.com/googletv/answer/15330528?hl=en)

<a id="q5"></a>
### Q5. Should a linked save stay where it is?

**Keep**  
Yes. Leave existing shared files alone. Give each player separate RetroArch saves and states, and a separate Dolphin user directory. For other games, use the game’s account or save slots.

An ordinary link points to an existing file. It does not change the game’s write location. A compatible linked RetroArch state can be copied into an empty private slot after approval. A private auto state takes priority.

**How to check**  
When removing a link, say “Save link removed.” Claim private saving only when Hub controls the destination. Test independently with two players.

*Hub/ResumeStore.cs 89–108, 139–186 · ui/hub.js 383–385*

## Round 2 · Can players choose the right profile?

The controller, mouse and keyboard should agree on which player will open.

<a id="q6"></a>
### Q6. Can the D-pad reach every picker action?

**Keep**  
Yes in the seven layouts tested. Keep the player cards, Add player and Manage players reachable with directions and Select. Keep the shortcut optional.

Simulated controller input reached every visible button in each test, including window controls. Scrolling brought the focused card into view with 8 and 16 profiles.

**How to check**  
Repeat with a physical controller on a TV, including the last row. A directional step should always have a predictable destination.

*Picker tests · ui/hub.js 506–540* · [TV navigation and Back](https://developer.android.com/design/ui/tv/guides/foundations/navigation-on-tv)

<a id="q7"></a>
### Q7. Should only one avatar carry the selection ring?

**Fix next**  
Yes. Reserve the white ring for the target of Enter or controller Select. Use a lighter hover effect for the mouse.

With the first card focused and the pointer over the second, both portraits showed the same white ring. Google’s TV focus guidance calls for one focused element at a time.

**How to check**  
Leave the pointer on B, move focus to A, then press Select. Only A should show the ring and open.

*Reproduced in Edge · ui/profiles.css 22–27* · [TV focus states](https://developer.android.com/design/ui/tv/guides/styles/focus-system)

<a id="q8"></a>
### Q8. Should similar names remain distinguishable from the couch?

**Fix next**  
Yes. Show the full focused name on a second line or in a reserved area beneath the row. Keep the card in place when focus moves.

The two test names ended in “Jr” and “Sr”. Both appeared as “Christopher Ale…” at 720p. The complete accessible name and mouse tooltip already exist, but the distinguishing letters are hidden from a controller user.

**How to check**  
Try two 26-character names with matching prefixes and the same avatar. A controller user must be able to tell them apart without hovering.

*Reproduced in Edge · ui/profiles.js 33–40* · [TV typography](https://developer.android.com/design/ui/tv/guides/styles/typography) · [Accessible labels](https://developer.android.com/guide/topics/ui/accessibility/principles)

<a id="q9"></a>
### Q9. Should Manage players keep the current card in focus?

**Fix next**  
Yes. Remember the focused player’s ID when entering or leaving Manage players. Back should cancel the editor, then return to the picker. At the picker, Back should minimize Hub on Windows.

Starting from player two, the Manage shortcut focused player one. Back also landed on player one. Back at the root currently does nothing. Minimizing is the proposed Windows equivalent of leaving a TV app.

**How to check**  
Focus B, enter Manage, edit, cancel, then leave Manage. B should retain focus. Another Back should leave the picker without opening a profile.

*Reproduced in Edge · ui/profiles.js 107–137* · [TV navigation and Back](https://developer.android.com/design/ui/tv/guides/foundations/navigation-on-tv)

<a id="q10"></a>
### Q10. Should the picker protect controls near TV edges?

**Fix next**  
Yes. Use a 5% inset as a TV layout test for essential controls. Let the background extend to the edge. Keep compact desktop layouts flexible.

The two-player cards and Manage players fit within that margin at 720p and 1080p. The header buttons and footer hints crossed it. Actual clipping depends on the display.

**How to check**  
Check a simulated 5% crop. Primary controls, their focus rings and controller hints should remain readable. Scroll large rosters instead of shrinking all names.

*Measured in Edge · ui/profiles.css 11–21* · [TV layout and overscan](https://developer.android.com/design/ui/tv/guides/styles/layouts) · [Design for TV](https://developer.android.com/design/ui/tv/guides/foundations/design-for-tv)

<a id="q11"></a>
### Q11. Should the editor explain color and selection without relying on sight?

**Fix next**  
Yes. Give each swatch a spoken color name and a selected state. Add a check mark. Give each dialog an accessible name from its heading.

The eight swatches expose hexadecimal values and no pressed state. The avatar buttons already expose names and selection. The shared dialog has a visible title with no programmatic title association.

**How to check**  
Navigate the editor with Narrator. Expect a label like “Lavender, selected” and a meaningful dialog title. The screen-reader result remains untested.

*Edge DOM check · ui/hub.js 199–208 · ui/hub.html* · [Accessible labels](https://developer.android.com/guide/topics/ui/accessibility/principles)

## Round 3 · When is a switch complete?

A verified checkpoint protects progress. A confirmed exit releases the game’s resources.

<a id="q12"></a>
### Q12. Should a quick trip Home keep the game open?

**Keep**  
Yes. Pressing both sticks returns to Hub under the same player. Pause the game first if it keeps playing in the background. Use Switch player when handing over the device.

Going Home minimizes a game. A new player cannot normally enter while a tracked game from the previous profile is still active. Ordinary Quick launch apps are excluded from this rule.

**How to check**  
Return Home and resume the same session. Then use Switch player and confirm the original game process exits before the other profile opens.

*Hub/LiveGames.cs 53–63 · Hub/Profiles.cs 68–94*

<a id="q13"></a>
### Q13. Should Hub ask before closing live games?

**Keep**  
Yes. For supported games, show the outgoing player and affected titles, with Save & switch and Cancel. When no game is running, go straight to the picker.

The normal Windows flow offers both actions. Material dialogs support an explicit choice when an action has consequences. The titles belong on the outgoing player’s screen.

**How to check**  
Cancel with a game running. The same profile and process must stay active. Confirm once and make duplicate presses harmless.

*ui/profiles.js 76–109 · Windows session test* · [Material dialogs](https://developer.android.com/develop/ui/compose/components/dialog)

<a id="q14"></a>
### Q14. Should a fresh checkpoint be required before automatic close?

**Keep**  
Yes. Verify a new state, keep a recovery copy, request a normal quit and wait for exit. A screenshot alone cannot restore a game.

Windows checks that the state changed, stabilized and passed format validation. It looks for the RetroArch game window. The A → B → A test confirmed exit and a successful load with Nestopia. Format checks alone cannot guarantee every core will reload.

**How to check**  
Use a disposable game. Verify the first process is gone, let B play the same title, then reload A and check the emulator’s success log.

*Hub/RetroHandoff.cs 21–74 · Hub/RetroMenu.cs · Windows emulator test*

<a id="q15"></a>
### Q15. Should an unsupported game pause the switch?

**Keep**  
Yes. Let the owner return to the game, save and quit there, then retry. Never force a quit or imply VibeHub made a checkpoint.

The Windows test exercised an unmanaged session and a failed checkpoint. The owner stayed active and the game stayed open. Dolphin’s separate save directory does not add automatic Save & switch support.

**How to check**  
Check both an unsupported title and a supported core that fails to write a fresh state. Neither should admit the next player while the tracked game remains open.

*Hub/Profiles.cs 68–94 · Windows failure test*

<a id="q16"></a>
### Q16. Should several games show separate results?

**Fix next**  
Yes. Check that all games support automatic saving before starting. Show “Saving game 1 of 2”, “Waiting for exit” and “Finishing backups”. If one fails, name the game that still needs attention.

Hub checks eligibility first, then saves sequentially. If the second save fails, the first game may already be closed. The current progress message does not identify which games finished.

**How to check**  
Make game two fail. Game one must remain recoverable, game two must stay open and the outgoing player must see both results. Use a spinner only where duration is unknown.

*Hub/Profiles.cs 68–85 · ui/profiles.js 91–110* · [Material progress indicators](https://developer.android.com/develop/ui/compose/components/progress)

<a id="q17"></a>
### Q17. Should the game stay closed until its owner chooses to resume?

**Keep**  
Yes. Show Load state only when a compatible checkpoint is available. Reserve Resume for a running game and Reopen for a fresh launch.

The original player can use Home or the Library checkpoint action. The test confirmed that B’s play did not change A’s state and A reloaded the correct file.

**How to check**  
Switch back to A and wait without selecting a game. No emulator should start. Explicitly load the saved title and verify B’s checkpoint is unchanged.

*ui/hub.js 87–118 · ui/extras.js 94–106 · Windows emulator test*

## Round 4 · What can go wrong?

A restart, a detached launcher or an optional backup can change the answer.

<a id="q18"></a>
### Q18. Should a fast backup failure pause the switch too?

**Fix first**  
Yes. Keep each backup result until the switch is complete. If any requested backup fails, keep the outgoing player active. Offer Retry or an explicit choice to continue after explaining what was saved.

The interface removes completed jobs from its waiting list. An early failure was recorded but the later check continued. The same failure during the wait blocked it. This affects the optional backup and does not prove checkpoint loss.

**How to check**  
Repeat all three event orders in the timing table. Each failure should pause the switch. Report “Checkpoint saved. Backup failed.” when those results differ.

*Simulated events · ui/extras.js 48–59, 130–133 · ui/profiles.js 93–100* · [Material progress indicators](https://developer.android.com/develop/ui/compose/components/progress)

| Simulated backup event | Switch check in 2.6.0 |
|---|---|
| Failure arrived before the wait | Continued |
| Failure arrived during the wait | Paused |
| First job failed early, second job succeeded later | Continued |

<a id="q19"></a>
### Q19. Should a restart preserve the original player’s backup choice?

**Fix first**  
Yes. Recover the session owner’s backup policy and show a generic save-and-close prompt before another player takes over. Keep game titles and previews off the picker.

On Windows, Hub can reconnect by process ID and start time. It restores a managed slot but omits the backup tool and title. Selecting someone else can trigger a save and exit without the usual prompt. The backup routine skips jobs missing these fields.

**How to check**  
Restart Hub with A playing and backup enabled. Select B. Cancel must keep A’s game open. Confirm must check A’s configured backup result before opening B.

*Source review · Hub/LiveGames.cs 65–90 · Hub/Profiles.cs 46–57 · Hub/Extras.cs 71–81* · [Material dialogs](https://developer.android.com/develop/ui/compose/components/dialog)

<a id="q20"></a>
### Q20. Should Hub warn when it loses track of a launcher?

**Fix first**  
Yes. Tell the player that the game’s exit is unconfirmed. Ask them to save and quit through the launcher, then confirm before proceeding.

An unattached Steam launch drops out of tracking after 90 seconds. The game could still be running. A timeout alone cannot establish that resources were released or a backup ran.

**How to check**  
Simulate a launcher that never exposes its game process. At 91 seconds, show “Check the launcher” and avoid a success message.

*Source review · Hub/Program.cs 97–104, 121–128, 347–355*

<a id="q21"></a>
### Q21. Should a stalled backup have a way out?

**Fix next**  
Yes. Keep the backup running safely and offer a way back to the outgoing profile after a delay. Let the player inspect its status before retrying.

The backup process wait has no timeout. The picker disables input during the wait. A stalled backup can therefore leave the player unable to navigate.

**How to check**  
Simulate a backup that does not finish. Keep the game closed, keep the checkpoint and never claim a backup succeeded. Prevent two jobs writing the same destination.

*Source review · Hub/Extras.cs 53–70 · ui/profiles.js 91–110* · [Material progress indicators](https://developer.android.com/develop/ui/compose/components/progress) · [TV navigation and Back](https://developer.android.com/design/ui/tv/guides/foundations/navigation-on-tv)

<a id="q22"></a>
### Q22. Should a change to checkpoint or Hardcore settings explain when it takes effect?

**Fix next**  
Yes. With a live game, explain that the current session used the launch settings. Require a manual save and quit before applying incompatible changes.

Hub records checkpoint eligibility at launch. A later settings change can leave a running game eligible for the old behavior. Hub’s Hardcore safety switch is separate from the emulator’s own settings.

**How to check**  
Start a managed session, enable Hardcore safety, then try to switch. No new automatic state should be requested after the app says it is disabled.

*Source review · Hub/Program.cs 347–354 · Hub/Profiles.cs 68–75 · ui/extras.js 163*

## Round 5 · What survives recovery?

Every restore needs a clear owner, a clear destination and an honest description of what is included.

<a id="q23"></a>
### Q23. Should manually added backup files obey the same ownership rules?

**Fix first**  
Yes. Exclude other players’ managed folders from manual selection and tell the player which files were skipped. External saves need an explicit choice.

Automatic selection filters RetroArch folders by player. The additional-file path checks file type and size without the same owner check. Someone with file access could manually include a different player’s save. No real save was exported during this review.

**How to check**  
Give A and B synthetic files with the same name. As B, pick A’s managed file. The archive must omit it and explain why. Also check redirected paths.

*Source review · Hub/Extras.cs 128–144 · Hub/ResumeStore.cs 89–96*

<a id="q24"></a>
### Q24. Should backup and restore name the owner and contents?

**Fix next**  
Yes. State exactly what will move. On import, show both the source player and destination player before asking to replace anything. Keep Undo scoped to the destination.

Player backup contains one profile and referenced media. It excludes game saves, linked paths and separate emulator settings. A confirmed single-profile import from an unfamiliar ID can reassign history to the active player. Recovery of a save archive extracts into a new folder.

**How to check**  
Restore a disposable A export while B exists. B’s record and saves should stay identical. Test undo, a new device ID, and an older multi-player export.

*Source review · Hub/Program.cs 185–214 · Hub/PlayerBook.cs 45–58 · Hub/Extras.cs 112–145* · [Material dialogs](https://developer.android.com/develop/ui/compose/components/dialog)

<a id="q25"></a>
### Q25. Should a failed load preserve a recovery route?

**Keep**  
Yes. Keep the last verified handoff and the previous checkpoint. If a core changed, restore the compatible core before trying a different state.

The recovery command verifies the selected copy and preserves the current slot before replacement. A local recovery copy can be lost with the device. Keep an independent backup of important saves.

**How to check**  
Use a disposable damaged state. In Save & backup, recover the last checkpoint. Confirm the earlier file survives and another player’s state stays untouched.

*Hub/Program.cs 235–247 · Hub/RetroHandoff.cs 7–41 · Check/Check.cs*

## Evidence and limits

**Windows game test**  
The earlier Windows test used disposable content with RetroArch and Nestopia. A’s original process exited, B played the same title with separate saves, and RetroArch confirmed A’s state loaded successfully. Simulated unsupported and missing-state cases kept the original player active.

**Upgrade test**  
A copy of the two existing profiles kept both IDs and history counts. Each saw 256 games and apps in the final scan. A preference change stayed with its owner.

**Picker tests**  
The installed Windows interface matched the reviewed UI files. In headless Edge, a simulated host supplied 1 or 8 players at 780 × 510, 2, 8 or 16 at 1280 × 720, and 2 or 16 at 1920 × 1080. Directional input reached all visible buttons in each layout. Back and unrelated shortcuts did not open the previous Home.

**Scope limits**  
Backup timing used simulated events in the actual interface. Reconnect, detached-launcher behavior and manual export findings came from source inspection. This review did not run a live backup, access another player’s files through the picker, or test a physical TV, Narrator, Linux or every emulator core.

## Design references

The [Grill with Docs](https://github.com/mattpocock/skills/blob/main/skills/engineering/grill-with-docs/SKILL.md) review uses the [VibeHub glossary](../GLOSSARY.md) and records two decisions, [shared games and separate progress](adr/0002-share-games-separate-player-progress.md) and [game exit before profile change](adr/0003-release-games-on-player-switch.md). Recommendations are for a future build.
