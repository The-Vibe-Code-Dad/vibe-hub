# Removing a scan drive and keeping player history

22 December 2026 · See the [combined source review](patch-review.md) for the latest checks.

## 1. When should the game disappear?

Choose **Settings → Library → Unlink** and confirm, or remove the drive in setup and choose **Finish**. Games found only through that location leave the shared library. A separate file link, another folder that still covers the game or another enabled integration can keep it listed. The files stay on disk. Disconnecting a listed drive keeps its games offline. Cancel leaves the list alone.

## 2. When is a match allowed?

Previously, a different path normally got a new ID. The [drive matching](../Hub/DriveLinks.cs), [catalog](../Hub/Catalogue.cs) and [startup validation](../Hub/StartupLibrary.cs) now retain evidence for games seen on a scan drive. The original location has to leave the scan list before the same player can recover the original ID. This works whether the replacement is already scanned or added later. A file that moves before its drive is unlinked can disappear from the old folder on several scans without authorizing an early merge.

Match a unique scanned game by platform, full filename including extension and edition tags, file length and a digest of file contents. Read up to three 16 KiB samples covering the beginning, middle and end. Larger files can differ outside those samples. A matching title alone is insufficient. An empty or unreadable file, ambiguous copies or a missing fingerprint cannot establish a match. After upgrading, scan the old drive once while connected to record fingerprints. Use **Relink** for a planned move of a whole folder with its layout intact.

## 3. Whose progress follows the game?

The shared catalog keeps the new physical path and ID. The [player-specific association](adr/0014-scan-drive-identity.md) lets the player who unlinked the source use their original ID, date added and checkpoint location. Other players retain their own IDs and settings. If the same player used both copies, the [interface](../ui/hub.js) combines sessions, favorites, pins, collections, display order, notes and screenshot references. The original custom title wins a conflict. Save files stay in place. Two different checkpoints cannot be combined. Separate save links may need updating.

Adding the original source back restores distinct game entries. It does not split already combined history. A running game must finish before its identity or path can change.

## 4. What did the checks establish?

The [drive tests](../Tests/DriveChecks.cs) cover both orders of removal, player switching, canceled setup, a failed write and retry, an empty original folder, offline and returning drives, running games, ambiguous matches, changed content and overlapping folders. The .NET 10 Release Hub built with no warnings or errors. The private desktop run passed 43 startup and drive checks, 3 WebView2 checks, 10 player storage checks, 18 launch checks and 42 organiser checks. The fixtures used separate folders and synthetic game data. The 15 library checks and both flow checks also passed.

The [Edge check](../Tests/drive-links.test.cjs) passed with a synthetic host. Enter and controller Select open the confirmation on Cancel. Escape and controller Back restore the selected source. Confirming returns focus to Add games. The test also verifies one remaining path, both sets of sessions, no repeat merge and the owner check. Physical input, real drive swaps, saves and gameplay remain unverified.

## 5. What informed the review?

[Grill with Docs](https://github.com/mattpocock/skills/blob/main/skills/engineering/grill-with-docs/SKILL.md) and [Google’s review guide](https://google.github.io/eng-practices/review/reviewer/looking-for.html) informed the ownership and failed-write cases. The path and file checks used [Microsoft’s path guidance](https://learn.microsoft.com/en-us/dotnet/api/system.io.path.getrelativepath?view=net-10.0) and [stream reads](https://learn.microsoft.com/en-us/dotnet/api/system.io.stream.readexactly?view=net-10.0). Google’s [navigation](https://developer.android.com/design/ui/tv/guides/foundations/navigation-on-tv), [focus](https://developer.android.com/design/ui/tv/guides/styles/focus-system), [buttons](https://developer.android.com/design/ui/tv/guides/components/buttons) and [keyboard guidance](https://web.dev/learn/accessibility/focus) informed the confirmation checks. [Material 3](https://m3.material.io/) required JavaScript, so its detailed visual specifications remain unverified.
