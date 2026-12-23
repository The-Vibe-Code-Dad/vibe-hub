# VibeHub and Vibe Pad

**VibeHub** is a controller-friendly launcher for Windows and Linux. Browse games, open desktop apps and watch media from one library. Each player gets a personal Home screen, favorites, play history and launch settings. On Windows, Vibe Guide lets you switch between a game and a video, adjust sound and keep the video in a corner.

**Vibe Pad** turns a game controller into a desktop mouse and keyboard. Move the pointer with the left stick, scroll with the right and open the on-screen keyboard to type. You can use Pad on its own. With the Hub open, it hands controls back to the library, a player or a game.

**Development source based on 2.14.16** · [Published downloads](https://github.com/The-Vibe-Code-Dad/vibe-hub/releases/latest) · [What changed](CHANGELOG.md)

## What's new in the source

| Task | How to start |
| --- | --- |
| Find a game | Search by title or system. Try PS1, PSX or PS2. |
| Move a library | Scan the original drive first. Use **Relink** for a whole folder or **Unlink** to look for a matching copy elsewhere. |
| Set up a system | Open **Settings → Emulators**. Review recommendations and confirm any downloads. Windows also offers batch setup and repair. |
| Handle a Windows pop-up | Release the buttons, center the sticks and move the left stick inside the pop-up. Use **Vibe Guide → Mouse control** for a regular full-screen app. |

Read the [Windows patch review](Windows/docs/patch-review.md) and [Linux patch review](Linux/docs/patch-review.md) for setup, tests and limitations. Windows builds from this branch require the x64 .NET 10 Desktop Runtime.

## Build and test

Choose a platform first. Each directory contains the matching interface, launcher, tests and documentation. Run commands from that directory.

| Platform | Build | Test |
| --- | --- | --- |
| [Windows x64](Windows/README.md) | In PowerShell with the .NET 10 SDK, run `./Build.ps1` | `./Tests/Run.ps1` |
| [Linux](Linux/README.md) | With Python 3.10 or later, run `python3 linux/build.py` | `python3 -B -m unittest discover -s linux` |

See the [Windows guide](Windows/docs/guide-2.14.16.md) or [Linux setup instructions](Linux/linux/README.md) for dependencies and first launch. The updater checks published GitHub releases. A source update does not install anything on existing systems.

## Bring your own library

Start with a player profile, then add your own folders and installed applications. The project contains no games, ROMs, emulators, emulator cores, BIOS images or firmware. Setup can suggest compatible software and offers optional downloads from the upstream projects after confirmation. Grayjay Desktop and its plugins remain separate installations.

See the [third-party notices](THIRD_PARTY.md) and [publishing checklist](AGENTS.md) before contributing or preparing a release.
