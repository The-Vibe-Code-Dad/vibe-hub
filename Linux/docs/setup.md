# First-time setup decisions

## Round 1 • Ownership

1. **Who runs setup?** Once per local Windows or Linux user. Every local player shares the library. Finishing or skipping records the choice independently of the active profile. Reopen Setup in Settings → Library.
2. **What is selected on a new PC?** No games, integrations, launchers or emulator paths. The player can select several local folders or drives in one picker. Add more folders to cover another drive. Detection includes emulators in these folders. Checking Windows shortcuts or the Linux command path for possible programs is separate from scanning games.
3. **What about upgrades?** Keep saved sources, platform assignments, disabled integrations, custom arguments and player history. Earlier versions could display a library without ever saving sources. On the original PC an optional local snapshot can restore those locations during setup.

## Round 2 • Moving a library

4. **How does a move work?** Link files where they are. Export the folder map on the old PC, import it, then point each row at the matching folder. Use Relink for a moved folder on this PC. Preserve the relative folder structure. Renamed files are new entries.
5. **What crosses PCs?** The map contains folder paths including the original locations, platform choices and subfolder flags. Keep it private. Transfer game files and player backups separately. Programs, arguments, saves, manual files and account details stay out of the map.
6. **What if a drive is offline?** Retain the folder, report the problem and allow retry or relink. Overlapping folders share one entry per path. Unlinking leaves files on disk.

## Round 3 • Matching and safety

7. **Which recommendations appear?** Show platforms found in the scan. Compare the editable catalog with programs in the selected game directories, additional emulator directories, optional shortcut or command searches and saved assignments. Check the actual RetroArch core file too. Leave ambiguous packages for manual review.
8. **Who chooses the emulator?** The player reviews the path and explicitly selects a program or core per platform. A detected file does not establish compatibility. Scanning never installs or runs programs. Only an explicit **Install & use** action can download a recommended emulator or core. See [Recommended emulators](guide-2.12.0.md).
9. **What if the player backs out?** Preview choices in memory. Finish saves the choices. Files downloaded on request remain local if you cancel. Skipping discards the draft and keeps the prior library. Reopening setup starts from saved choices.

## Round 4 • Multiple folders and emulator detection

10. **When does Hub look for emulators?** Immediately after you add or relink a folder in setup. Regular scans collect emulator candidates in the same pass used to find games. Adding a second location preserves the first one. Use **Scan again** to refresh program matches while editing.
11. **Which folders are searched?** Each game folder follows its own subfolder setting. Extra emulator folders include subfolders. Windows uses recognized executable names. Linux also checks execute permission and recognizes supported AppImage names. The discovery list shows each matched program path once.
12. **How do I add several drives with a gamepad?** Choose a folder, then select **Add more folders** and choose another location. You can also use the native picker’s multi-selection. A duplicate keeps the original options. Relink handles one folder at a time so each moved game retains its identity.
13. **What if a program is missing?** Use **Add games → Add emulator folders** or **Settings → Emulators → Find emulators**. Check the full path and the core before choosing a program. For a different filename, choose the program manually. A match is a suggestion and cannot establish trust.
