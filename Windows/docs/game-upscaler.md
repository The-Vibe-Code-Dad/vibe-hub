# Game Upscaler

Open **Title details → Upscaler** next to the emulator. Choose **720p**, **1080p**, **1440p** or **4K**. VibeHub remembers the selection for this player and game. If the game is already running, save and close it, then launch it again. Resuming an open window keeps its original resolution.

**Player default** follows **Settings → Emulators → Emulator upscaling**. **Off** lets the emulator handle scaling for this game. An explicit resolution works even if the player default is off. A lower target can help if a game slows down.

## Review

### 1. What do the numbers mean?

The target is the size of the rendered or scaled image. A 4K target means 2160 lines. Aspect ratio, hardware support and the emulator's available steps determine the result. VibeHub leaves the desktop display mode alone.

| Launch setup | 720p | 1080p | 1440p | 4K |
|---|---|---|---|---|
| Dolphin | 2× | 3× | 4× | 6× |
| PPSSPP 2.0.1 | 3× | 4× | 5× | 8× |
| mGBA with OpenGL, Game Boy Advance | 5× | 7× | 9× | 14× |
| Mupen64Plus-Next with GLideN64, 4∶3 | 960 × 720 | 1440 × 1080 | 1920 × 1440 | 2880 × 2160 |
| Mupen64Plus-Next widescreen or RetroArch shader buffer | 1280 × 720 | 1920 × 1080 | 2560 × 1440 | 3840 × 2160 |

[Dolphin's graphics settings](https://github.com/dolphin-emu/dolphin/blob/master/Source/Core/DolphinQt/Config/Graphics/EnhancementsWidget.cpp) define the resolution labels. [PPSSPP's command parser](https://github.com/hrydgard/ppsspp/blob/v2.0.1/Core/CmdLine.cpp) accepts a temporary resolution scale. VibeHub uses the closest whole multiple of 272 lines. [mGBA's GBA renderer](https://github.com/mgba-emu/mgba/blob/master/src/gba/core.c) needs hardware acceleration and uses whole multiples of 160 lines. VibeHub rounds up within [mGBA's available range](https://github.com/mgba-emu/mgba/blob/master/src/platform/qt/SettingsView.ui).

For [Mupen64Plus-Next](https://github.com/libretro/mupen64plus-libretro-nx/blob/develop/libretro/libretro_core_options.h), the preset supplies both aspect ratios in a private core options file. Other RetroArch cores can use a [two-pass shader preset](https://docs.libretro.com/development/shader/slang-shaders/). The first pass scales to a fixed buffer. The second fits it to the core's viewport. Pixel art keeps its original detail. This needs the matching installed stock shader and a compatible graphics driver. Sharp bilinear is optional.

### 2. What if the emulator manages its own resolution?

An **Inactive** label means the saved preset is waiting for a compatible launch setup. For example, suyu and Ryujinx keep their own settings. No per-launch resolution option was verified for those desktop builds. A custom configuration, explicit resolution argument, existing shader, different N64 renderer or core override can take priority. If a required shader is missing, RetroArch retains the normal display fit. The selector never installs software or changes the selected emulator.

### 3. How does it protect other players and saves?

The existing profile save stores the target under the game's stable ID. The picker waits for a successful save before changing the displayed choice. The host accepts only the four heights and adds options at launch. The saved command template, core fingerprint, save directories and full-screen preference stay intact. This follows [player ownership](adr/0002-share-games-separate-player-progress.md) and [launch setup](adr/0008-launch-setup.md).

### 4. Can a player reach the control and return?

Launch keeps initial focus. On a wide layout move up to the emulator, then right to **Upscaler**. A or Enter opens the selected option. The check mark shows the saved choice while the focus ring follows the highlighted button. B or Escape cancels and returns to **Upscaler**. The two controls can stack on narrow screens.

Testing found that moving right could select Pin on the row below. Horizontal movement now prefers the adjacent button in the same row. Review references include Google's [code review guidance](https://google.github.io/eng-practices/review/reviewer/looking-for.html), [TV navigation](https://developer.android.com/design/ui/tv/guides/foundations/navigation-on-tv), [focus states](https://developer.android.com/design/ui/tv/guides/styles/focus-system), [buttons](https://developer.android.com/design/ui/tv/guides/components/buttons) and [keyboard focus](https://web.dev/learn/accessibility/focus). The [Material site](https://m3.material.io/) required JavaScript, so its interactive examples were unverified.

### 5. What was tested?

The Windows build and the local installation passed all 15 [launch and profile checks](../Tests/Check-Upscaler.ps1). The [picker tests](../Tests/upscaler.test.cjs) covered all four targets, reset, Off, failed saves, player isolation, a running game, unsupported launchers, keyboard and simulated controller input. They checked a 1280 × 720 layout and a compact 800 × 480 window. The library, emulator, ROM folder and launch suites passed, including all 19 [launch and Guide checks](../Tests/launch-pip.test.cjs).

The installed build generated settings for four targets using six locally installed RetroArch cores' paths. The original configuration hashes were unchanged. No emulator or game was started. Actual rendering, hardware performance and physical controller navigation in a live game remain unverified.
