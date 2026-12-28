# VibeHub and Vibe Pad

## Unreleased

- Windows adds optional overlay priority, separate controller navigation settings and fewer repeated library scans and controller updates.

- Both platforms add Home customization, library cover layouts, per-game scaling, clearer scan results and update notices.
- Windows adds a tray Guide, optional picture-in-picture shortcuts, more reliable player and controller settings recovery, a controller pointer, cached startup, ROM organization, local firmware checks and offline credits. The Windows source now targets .NET 10.
- On both platforms, search by system abbreviation, recognize single-track PS2 disc images and keep player history when unlinking a drive with one matching replacement.
- Optional setup covers 55 systems. Review the source and size before confirming a download. Windows can also link an EmuDeck library, review a batch, repair a selection and offer controller presets.
- Windows can copy a user-supplied system file to a supported emulator after confirmation. Vibe Pad handles utility pop-ups over full-screen apps, releases drags on focus loss and waits for fresh input.

See the [Windows](Windows/docs/patch-review.md) and [Linux](Linux/docs/patch-review.md) checks and limitations.

## 2.14.16

Highlights since the 2.4.3 source on GitHub. See the [Windows history](Windows/CHANGELOG.md) and [Linux history](Linux/CHANGELOG.md) for individual changes and platform availability.

| Versions | Main updates |
| --- | --- |
| 2.5 to 2.8 | Save handoffs, update checks, media shortcuts, player profiles and optional PINs |
| 2.9 to 2.10 | Recent games, recovery, Vibe Guide, audio and picture-in-picture controls |
| 2.11 to 2.12 | Controller selection, directory scanning, quick launch, media preferences and optional setup recommendations |
| 2.13 | Artwork lookup, connected services, file picker controls and launch fixes |
| 2.14 | Game stacks, media app selection, Windows Grayjay integration, playback controls and cover review |
| 2.14.16 | More predictable Back behavior, stable focus, safer confirmations, missing-file recovery and safer profile exports |

## Source layout

Windows and Linux have separate source trees. Windows checks now live under Windows/Tests. Both platforms ship their own interface files. The Windows Guide uses the supported emulators' focus settings at launch. Pause other games manually before switching controls.
