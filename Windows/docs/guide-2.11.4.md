# VibeHub 2.11.4 · Xbox Series X|S and PS5 directory scan

## Add a folder

1. Open **Find games → Choose folders…** and select one or more game directories. You can choose a single game folder or the parent of several libraries.
2. Leave **Auto-detect** selected for mixed folders. Keep **Include subfolders** checked to find games in nested folders. Turn it off to check the top level only.
3. In **ROM scan results**, choose **Xbox Series X|S** or **PlayStation 5** to open that collection. The number beside each system counts visible online games across the library, including games already linked. A zero means there are no available games to show for that system.

Use **Rescan saved folders** to refresh existing locations. A directory outside those locations needs to be added once. To change an existing location’s platform or depth, edit its folder options in **Library setup**.

## What counts as a game

| System | What Auto-detect looks for |
| --- | --- |
| Xbox Series X\|S | A Series or Scarlett target in MicrosoftGame.Config, a standalone Scarlett executable, or an XVC with a matching system name in the filename or folder. Folder names such as Xbox SX, Xbox Series S & X, XSX and XSS work. |
| PlayStation 5 | An eboot.bin with nearby sce_sys/param.json, or a package with a PS5 label or PPSA identifier. PS5 and PlayStation 5 folders also work. |
| Uncertain | An unlabeled PKG or XVC with no recognized folder goes to **Review files**. Assign a platform only if you know what the file contains. |

An extracted game can supply its own display name and adjacent cover art. A recognized Xbox manifest and its matching executable share one listing. Adding an overlapping folder does not duplicate the same path.

Finding a game adds it to the catalog. Playing it still requires a compatible launcher and a supported format. The scan does not start games, install emulators, download titles or change any game files.

For controller setup, see [Xbox button settings and Vibe Guide](guide-2.11.3.md).
