# Windows patch review

23 December 2026 · Development source after 2.14.16

The interface now uses [static SVG symbols](../ui/symbols.svg) rebuilt from Lucide 0.468.0. The [offline builder](../../tools/build_icons.py) accepts only the pinned archive and simple shapes. The browser tests check a rendered symbol and reject an unknown name.

## 1. What changed for players?

The [first set of changes](source-update.md) brought in the tray Guide, player settings recovery, cached startup, cover layouts, Home customization, upscaling, organizer and offline credits. This update preserves the newer profile and navigation checks. The [library](../ui/hub.js) now recognizes system abbreviations such as PS1 and PSX. A PS2 BIN can appear beside its CUE when it is the single matching data track. [Launch tests](../Tests/LaunchChecks.cs) reject ambiguous or broken sets.

The [drive review](scan-drive-review.md) explains which player can recover history. Scan the old location before unlinking. A disconnected drive stays listed. A confirmed removal can reconnect history to one matching copy. Larger files use samples so this is unsuitable for proving that two complete files are identical.

## 2. How does Vibe Pad handle an interruption?

A full-screen window alone no longer makes a utility pop-up a game. [Vibe Pad](../Pad/FullscreenPopups.cs) waits for neutral input and fresh stick movement. A click has to land inside the eligible window. Losing the foreground releases a drag. Protected games and reserved media keep their input. In [Vibe Guide](../Hub/Guide.cs), use **Mouse control** to switch manually and **App control** to return. An elevated program may refuse input.

The virtual test reproduced a timing issue where Guide opened before the next visibility poll. [Pad](../Pad/Guide.cs) now checks the visibility signal on entry. A failed switch also returned focus to Home. The [Guide](../ui/guide.js) now restores the selected control and ignores responses from an earlier opening. The [keyboard and controller test](../Tests/guide-mouse.test.cjs) covers failure, Back, refresh and a small window.

## 3. Which actions can change files?

[Setup](recommended-installs.md) can review missing choices as a batch. Scanning does not download programs. The [host](../Hub/EmulatorCare.cs) checks the player, draft, selected components and current sessions. Confirming a repair creates a separate copy. Restore keeps the previous selection available under the [maintenance decision](adr/0015-emulator-maintenance.md). [EmuDeck import](../Hub/EmuDeck.cs) links a game directory. Cancel discards the draft. Completed installations can remain on disk.

[Controller presets](../Hub/EmulatorControls.cs) support RetroArch, Dolphin and PPSSPP. A per-game override takes precedence. [System file placement](../Hub/FirmwareTargets.cs) requires a linked ROMs folder and local files you supply. Check the displayed destination. The host rechecks the choice and never overwrites an existing file. A detected file still needs checking in the emulator. The shared library does not read another application's private settings.

## 4. What passed?

- Both x64 .NET 10 Release builds completed without warnings. [Run.ps1](../Tests/Run.ps1) passed with isolated data. Additional checks covered interrupted saves, two players, failed setup writes, stale selections, an offline drive, wrong checksums, cancelled extraction, tray return and media handoff.
- A private Windows desktop and virtual controller passed 109 Pad checks. They included a utility closing during a drag, a full-screen app exiting, Guide entry, disconnect and held input on reconnect. Pointer requests were intercepted.
- All 25 interface test scripts passed with simulated input. The [setup tests](../Tests/launch-pip.test.cjs) included Select, Back, retry and return focus. The [firmware tests](../Tests/firmware.test.cjs) checked default Cancel, stale choices, confirmation and offline retry with a simulated host. [Linux results](../../Linux/docs/patch-review.md) are separate.

## 5. What remains unverified?

A physical controller, actual gameplay, elevated dialogs, live signed-in media, real EmuDeck import, live package installation, a power loss between two settings writes and an installed runtime upgrade were outside this review. Downloads and binary releases have separate requirements. See [third-party notices](../../THIRD_PARTY.md).

[Google's engineering review guide](https://google.github.io/eng-practices/review/reviewer/looking-for.html) informed the failure and ownership tests. [TV navigation](https://developer.android.com/design/ui/tv/guides/foundations/navigation-on-tv), [focus](https://developer.android.com/design/ui/tv/guides/styles/focus-system), [buttons](https://developer.android.com/design/ui/tv/guides/components/buttons) and [keyboard focus](https://web.dev/learn/accessibility/focus) informed the input checks. Microsoft documents [foreground gaps](https://learn.microsoft.com/en-us/windows/win32/api/winuser/nf-winuser-getforegroundwindow), [input restrictions](https://learn.microsoft.com/en-us/windows/win32/api/winuser/nf-winuser-sendinput) and [XInput](https://learn.microsoft.com/en-us/windows/win32/api/xinput/nf-xinput-xinputgetstate). [Material Design](https://m3.material.io/) required JavaScript, so detailed visual guidance remains unverified.
