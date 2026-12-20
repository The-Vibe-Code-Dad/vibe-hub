# VibeHub 2.12.0 · Recommended emulators

Open **Settings → Emulators**, select a system and choose **Configure**. The current choice stays first. VibeHub highlights its recommendation below it if they differ.

- **In use** means the current player already has this choice. Keep it to continue using the same checkpoint and configuration.
- **Use this** selects a detected program or core. Check the local path before choosing it.
- **Install & use** downloads missing files and sets the default for this player. Read the download size and any reuse path first. Choose Cancel to stop. The game stays closed until you launch it.

You can also choose **Install & use** in **Library setup → Scan & review → Options**. The files are saved immediately. **Finish setup** saves the draft choices. Cancelling the wizard keeps the prior choices and leaves downloaded files available for a later scan.

Changing a platform default leaves per-game overrides in place. If you open a game with a missing override, its setup screen says **this game only**. Choosing a replacement there changes just that override. Switching cores can make older checkpoints incompatible. Keep the original executable, core and launch arguments if you need to resume one.

## Recommendations

| System | Recommended program or core |
| --- | --- |
| Game Boy, Game Boy Color | RetroArch with Gambatte |
| Game Boy Advance | RetroArch with mGBA |
| NES, SNES | RetroArch with Nestopia UE or Snes9x, respectively |
| Nintendo 64, Nintendo DS | RetroArch with Mupen64Plus-Next or DeSmuME, respectively |
| Genesis, Master System, Game Gear | RetroArch with Genesis Plus GX |
| 32X | RetroArch with PicoDrive |
| Virtual Boy, Neo Geo Pocket, WonderSwan | RetroArch with Beetle Virtual Boy, Beetle NeoPop or Beetle Cygne, respectively |
| Atari 2600, 7800, Jaguar | RetroArch with Stella, ProSystem or Virtual Jaguar, respectively |
| PC Engine | RetroArch with Beetle PCE Fast |
| DOS, Commodore 64, ZX Spectrum | RetroArch with DOSBox Pure, VICE x64 or Fuse, respectively |
| GameCube, Wii | Standalone Dolphin with a separate user directory for each player |

Other platforms keep their detected and manual options. To use your own installation, choose **Find emulators** to add its folder or use **Choose program**. VibeHub never downloads games, BIOS images, console firmware or keys.

## What the labels mean

**Recommended** identifies the suggested program or core. **Supported** on Windows x64 identifies the specific builds checked for VibeHub 2.12.0. Both programs reported the expected version and all 18 Windows core libraries loaded and returned their supported formats. These checks cover setup and core loading. Individual games, controllers and checkpoints may need additional setup.

**Version unverified** means the local files do not have a matching check. They remain available. Linux x64 downloads were checked for integrity and extraction. Launching them on Linux is untested.

## Downloads and storage

Files come from [Libretro’s Windows archive](https://buildbot.libretro.com/stable/1.22.2/windows/x86_64/), [Libretro’s Linux archive](https://buildbot.libretro.com/stable/1.22.2/linux/x86_64/) or [Dolphin’s official release](https://dolphin-emu.org/download/release/2609b/). VibeHub compares the size and SHA-256 digest with values recorded from those downloads, then verifies the selected executable or core. A mismatch stops setup. Rescan before retrying if a cached file changed.

| Download | Windows x64 | Linux x64 |
| --- | ---: | ---: |
| RetroArch 1.22.2 if missing | 203 MB | 180 MB |
| Stable core pack on first use | 230 MB | 275 MB |
| Dolphin 2609b if missing | 21 MB | 101 MB |

Sizes are rounded up in decimal MB. Allow extra room for unpacking. The core pack stays cached locally. Only the selected core is extracted. Further core installations reuse the verified pack. Managed files live in the Emulators folder under VibeHub’s local data directory. Existing emulator folders stay untouched.

- Windows uses `%LOCALAPPDATA%\VibePC\Data\Emulators`. Downloads use the Windows tar tool with 7z support. Dolphin requires the x64 Visual C++ runtime.
- Linux uses `$XDG_DATA_HOME/vibe-pc/Emulators`, normally `~/.local/share/vibe-pc/Emulators`. RetroArch downloads require `bsdtar` from `libarchive-tools`. New emulator downloads use AppImage and require a compatible x86-64 system. Other architectures can use existing programs.

## Install VibeHub

On Windows, finish any games and close VibeHub and Vibe Pad. Extract the Windows ZIP into the Vibe PC application folder, keeping the directory structure, and start **VibeHub.exe**. The app requires .NET 8 Desktop Runtime x64 and WebView2.

On Linux, install the Debian package or extract the portable archive and run `./vibehub`. See the [Linux guide](../../Linux/linux/README.md) for dependencies.
