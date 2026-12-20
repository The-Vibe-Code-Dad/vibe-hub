# VibeHub 2.11.10 · Emulator upscaling

**Settings → Emulators → Emulator upscaling** is on by default for each player. Open a game as usual. The picture keeps its proportions, so black bars can appear on a wide display.

Turn the switch off to use your emulator’s own scaling. If a game is already open, save and close it first, then launch it again. Returning to a running session keeps its current resolution.

## What changes

- **RetroArch** fits the game to the output and uses the core’s aspect ratio. Where available, VibeHub uses the installed sharp-bilinear preset to keep pixel edges clear. An explicit shader choice takes priority. **Settings → System → Start RetroArch full screen** remains separate.
- **Nintendo 64** with RetroArch’s Mupen64Plus-Next and GLideN64 can render at a higher resolution. For example, a 4∶3 game on a 1920 × 1080 display can render at 1440 × 1080. VibeHub uses the display with the Hub window and supports render sizes up to 2160p. Custom core options, game overrides or a different renderer can change the result. For lasting changes to the core defaults, edit them outside the upscaled session.
- **Dolphin** starts full screen and adjusts its internal resolution to the output automatically.
- **mGBA** starts full screen and scales the image without stretching it.

If a game slows down, turn off upscaling and relaunch. Other emulators, PC games and Steam games keep their existing settings. VibeHub does not change your desktop resolution or install any emulators, cores or shaders.

## Installation

On Windows, let any queued updates finish. To install manually, close VibeHub and Vibe Pad, then extract the Windows ZIP into your Vibe PC folder. Start VibeHub.exe.

On Linux, install the Debian package or extract the portable archive and run `./vibehub`. See the [Linux guide](../../Linux/linux/README.md) for dependencies.
