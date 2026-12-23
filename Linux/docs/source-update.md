# VibeHub and Vibe Pad for Linux

Source review, 22 December 2026 · First round since 2.14.16. The [combined review](patch-review.md) covers later changes.

## 1. Which settings follow the player?

[Home](home-layout.md), [library covers](library-covers.md) and [game upscaling](game-upscaler.md) let players change how they browse and launch games. Choose a resolution under **Title details → Upscaler**. Restart the game to apply it. The tests check owner isolation, a failed save and the distinction between a per-game choice and the player default.

## 2. What happens to a file the scanner cannot identify?

[Review files](scan-review.md) lets the player decide about ambiguous candidates. A manual choice takes precedence. [The scanner](../linux/engine.py) checks a loose GameCube or Wii `.bin` against the expected header. A folder name alone could previously assign the wrong platform. [Tests](../linux/test_scan_review.py) cover the matching and opposite systems, malformed archives and cancellation. [Program recommendations](recommended-installs.md) now include optional setup for 55 systems.

## 3. How do the Hub and Pad handle interruptions?

[Update notices](update-notices.md) can wait while the controller is busy. [Pad tests](../linux/test_pad.py) cover cancelling a dialog with Back, a focus change before a delayed click and queued input after pausing. In the shared interface use the D-pad or arrows to move, A or Enter to select and B or Escape to return. The [Windows review](../../Windows/docs/source-update.md) describes the separate tray, folder and pointer changes.

The review used [Google's review guidance](https://google.github.io/eng-practices/review/reviewer/looking-for.html), [TV navigation](https://developer.android.com/design/ui/tv/guides/foundations/navigation-on-tv) and [web focus guidance](https://web.dev/learn/accessibility/focus) to check selection, Back and where focus returns.

## 4. Where were these paths verified?

From the Linux directory, `python -B -m unittest discover -s linux` passed 87 tests on Windows. Setup checks used temporary folders and covered relinking, draft cancellation and restart. Edge exercised shared navigation and the Linux media grid with simulated input. A native Linux desktop, live controllers, real media accounts, system package installation and an end-to-end upgrade still need testing.
