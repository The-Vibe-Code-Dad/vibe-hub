# First-time setup decisions

## Round 1 • Ownership

1. **Who runs setup?** Once per local Windows or Linux user. Every local player shares the library. Finishing or skipping records the choice independently of the active profile. Reopen Setup in Settings → Library.
2. **What is selected on a new PC?** No games, integrations, launchers or emulator paths. The player picks local folders or drives in the Windows picker. Checking Windows shortcuts or the Linux command path for possible programs is separate from scanning games.
3. **What about upgrades?** Keep saved sources, platform assignments, disabled integrations, custom arguments and player history. Earlier versions could display a library without ever saving sources. On the original PC an optional local snapshot can restore those locations during setup.

## Round 2 • Moving a library

4. **How does a move work?** Link files where they are. Export the folder map on the old PC, import it, then point each row at the matching folder. Use Relink for a moved folder on this PC. Preserve the relative folder structure. Renamed files are new entries.
5. **What crosses PCs?** The map contains folder paths including the original locations, platform choices and subfolder flags. Keep it private. Transfer game files and player backups separately. Programs, arguments, saves, manual files and account details stay out of the map.
6. **What if a drive is offline?** Retain the folder, report the problem and allow retry or relink. Overlapping folders share one entry per path. Unlinking leaves files on disk.

## Round 3 • Matching and safety

7. **Which recommendations appear?** Show platforms found in the scan. Compare the editable catalog with programs in Windows shortcuts, selected emulator folders and saved assignments. Check the actual RetroArch core file too. Leave ambiguous packages for manual review.
8. **Who chooses the emulator?** The player reviews the path and explicitly selects a program or core per platform. A detected file does not establish compatibility. Never install or run programs as part of setup.
9. **What if the player backs out?** Preview changes in memory. Save only on Finish. Skipping discards the draft and keeps the prior library. Reopening setup starts from saved choices.
