# Linux patch review

23 December 2026 · Development source after 2.14.16

The interface now uses [static SVG symbols](../ui/symbols.svg) rebuilt from Lucide 0.468.0. The [offline builder](../../tools/build_icons.py) accepts only the pinned archive and simple shapes. The browser tests check a rendered symbol and reject an unknown name.

## 1. What changed?

The [earlier changes](source-update.md) include Home and cover layouts, resolution settings, update notices and controller recovery. Search now recognizes system abbreviations such as PS1 and PSX. The [scanner](../linux/engine.py) accepts a single matching PS2 data track and rejects conflicting tracks. The [drive review](scan-drive-review.md) explains how a committed unlink can reconnect the requesting player's history to one matching replacement.

## 2. What can the player install?

[Optional setup](recommended-installs.md) covers 55 systems on x64. Choose a detected program or confirm a download from the named project. The [installer](../linux/emulator_install.py) checks file identity and the expected architecture. A stale choice, failed check or cancellation leaves the old choice intact. Windows batch maintenance, its Guide mouse switch and firmware placement are Windows-specific.

## 3. What did the tests cover?

All 94 Linux unit tests passed under Python 3.12 on Windows. [Setup tests](../linux/test_emulator_install.py) used synthetic inputs. [Player tests](../linux/test_profiles.py) covered switching players, interrupted writes and drive changes. [Pad tests](../linux/test_pad.py) checked the same target before a delayed click, Back, pausing and denied desktop access. Edge checked search, unlink confirmation, focus restoration, media and shared navigation with simulated controller and keyboard input. See the [Windows review](../../Windows/docs/patch-review.md) for the corresponding checks.

## 4. What is still open?

A native Linux desktop, real Wayland portal, physical controller, gameplay, package installation and signed-in media remain unverified. [Google's review guide](https://google.github.io/eng-practices/review/reviewer/looking-for.html), [TV navigation](https://developer.android.com/design/ui/tv/guides/foundations/navigation-on-tv) and [keyboard focus guidance](https://web.dev/learn/accessibility/focus) informed the failure, cancellation and focus checks.
