# VibeHub and Vibe Pad

VibeHub puts games, desktop apps and media in a shared library. Each player can keep their own Home screen, favorites and settings. Vibe Pad lets a controller operate the desktop and on-screen keyboard.

**Source version 2.14.16** · [Published downloads](https://github.com/The-Vibe-Code-Dad/vibe-hub/releases/latest) · [What changed](CHANGELOG.md)

## Build and test

Choose a platform first. Each directory contains the matching interface, launcher, tests and documentation. Run commands from that directory.

| Platform | Build | Test |
| --- | --- | --- |
| [Windows x64](Windows/README.md) | In PowerShell with the .NET 8 SDK, run `./Build.ps1` | `./Tests/Run.ps1` |
| [Linux](Linux/README.md) | With Python 3.10 or later, run `python3 linux/build.py` | `python3 -B -m unittest discover -s linux` |

See the [Windows guide](Windows/docs/guide-2.14.16.md) or [Linux setup instructions](Linux/linux/README.md) for dependencies and first launch. The updater checks published GitHub releases. A source update does not install anything on existing systems.

## Bring your own library

Start with a player profile, then add your own folders and installed applications. The project contains no games, ROMs, emulators, emulator cores, BIOS images or firmware. Setup can suggest compatible software and offers optional downloads from the upstream projects after confirmation. Grayjay Desktop and its plugins remain separate installations.

See the [third-party notices](THIRD_PARTY.md) and [publishing checklist](AGENTS.md) before contributing or preparing a release.
