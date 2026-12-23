# Recommended installs and local programs

Open **Settings → Emulators → Recommended installs** to see missing options for supported systems. Select a system to review the source, download size and requirements. **Install & use** sets the current player's default. Each game keeps its own override. Back cancels the choice. A completed download stays on this device if you discard a setup draft.

## Which programs can I choose?

The [catalog](../ui/emulators.json) covers 55 systems. Ten use standalone programs, two use Dolphin 2609b and 43 share 25 RetroArch 1.22.2 cores. Choose an existing program or review an optional download. Check game formats and required system files separately. A detected program may still need setup.

**Review setup** lists systems with available games and missing defaults. Skip a group to leave it unchanged. **Manage emulator** offers actions based on the current selection. Repair uses a separate installation. Restore selects the previous program and settings. Keep the old files if you need their saves or checkpoints. See [the maintenance decision](adr/0015-emulator-maintenance.md).

## What gets downloaded?

Scanning only suggests programs. Confirming an installation lets VibeHub retrieve packages directly from the [Libretro build server](https://buildbot.libretro.com/stable/1.22.2/), [Dolphin](https://dolphin-emu.org/download/) or the project releases below. A core can require the full core archive. Check each project's terms before use.

The host checks the size and SHA-256. Windows extracts a verified archive into a temporary folder and checks the expected x64 program. Vita3K uses current [GitHub asset metadata](https://docs.github.com/en/rest/releases/assets) for rolling builds. A missing digest stops the installation. Cancellation can leave completed installations available for later use.

## Standalone programs

| System | Upstream release | Setup |
|---|---|---|
| Sony PlayStation Portable (PSP) | [PPSSPP · v2.0.1](https://github.com/hrydgard/ppsspp/releases/tag/v2.0.1) | For PSP disc images. |
| Sony PlayStation (PS1) | [DuckStation · v0.1-13173](https://github.com/stenzek/duckstation/releases/tag/v0.1-13173) | Provide your own regional PS1 BIOS. |
| Sony PlayStation Vita (PS Vita) | [Vita3K · continuous](https://github.com/Vita3K/Vita3K/releases/tag/continuous) | Experimental. Set up firmware and install compatible games in Vita3K first. |
| Sony PlayStation 2 (PS2) | [PCSX2 · v2.8.2](https://github.com/PCSX2/pcsx2/releases/tag/v2.8.2) | Provide your own PS2 BIOS. |
| Sony PlayStation 3 (PS3) | [RPCS3 · build-291ceaf049480e54ccd23936c05811ef90934062](https://github.com/RPCS3/rpcs3-binaries-win/releases/tag/build-291ceaf049480e54ccd23936c05811ef90934062) | Install PS3 firmware in RPCS3. Some packages require separate setup. |
| Sony PlayStation 4 (PS4) | [shadPS4 · v.0.21.0](https://github.com/shadps4-emu/shadPS4/releases/tag/v.0.21.0) | Experimental SDL build. Check compatibility and launch a supported executable. |
| Microsoft Xbox (Original) | [xemu · v0.8.141](https://github.com/xemu-project/xemu/releases/tag/v0.8.141) | Requires your own Xbox system files, disk setup and XISO games. |
| Microsoft Xbox 360 | [Xenia Canary · 1abdb0b](https://github.com/xenia-canary/xenia-canary/releases/tag/1abdb0b) | Xenia Canary is experimental. Check individual game compatibility. |
| Sega Dreamcast | [Flycast · v2.7](https://github.com/flyinghead/flycast/releases/tag/v2.7) | Check game and BIOS requirements in Flycast. |
| Nintendo 3DS | [Azahar · 2127.1.1](https://github.com/azahar-emu/azahar/releases/tag/2127.1.1) | Requires a compatible game dump. Check system file requirements in Azahar. |

## Other recommendations

| System | Recommendation |
|---|---|
| Arcade (MAME and FinalBurn) | RetroArch · MAME |
| Atari 2600 | RetroArch · Stella |
| Atari 5200 | RetroArch · Atari800 |
| Atari 7800 ProSystem | RetroArch · ProSystem |
| Atari 800 | RetroArch · Atari800 |
| Atari Jaguar | RetroArch · Virtual Jaguar |
| Atari Lynx | RetroArch · Handy |
| Atari XE | RetroArch · Atari800 |
| Bandai WonderSwan | RetroArch · Beetle Cygne |
| Capcom Play System (CPS) | RetroArch · FinalBurn Neo |
| Capcom Play System I | RetroArch · FinalBurn Neo |
| Capcom Play System II | RetroArch · FinalBurn Neo |
| Capcom Play System III | RetroArch · FinalBurn Neo |
| Commodore 64 | RetroArch · VICE x64 |
| Commodore Amiga | RetroArch · PUAE |
| Commodore Amiga 1200 | RetroArch · PUAE |
| Commodore Amiga 600 | RetroArch · PUAE |
| Commodore Amiga CD32 | RetroArch · PUAE |
| Commodore CDTV | RetroArch · PUAE |
| MS-DOS (IBM PC) | RetroArch · DOSBox Pure |
| NEC PC Engine (TurboGrafx-16) | RetroArch · Beetle PCE Fast |
| Nintendo 64 | RetroArch · Mupen64Plus-Next |
| Nintendo DS | RetroArch · DeSmuME |
| Nintendo Entertainment System (Famicom) | RetroArch · Nestopia UE |
| Nintendo Game Boy | RetroArch · Gambatte |
| Nintendo Game Boy Advance | RetroArch · mGBA |
| Nintendo Game Boy Color | RetroArch · Gambatte |
| Nintendo GameCube | Dolphin |
| Nintendo Virtual Boy | RetroArch · Beetle Virtual Boy |
| Nintendo Wii | Dolphin |
| Sammy Atomiswave | RetroArch · Flycast |
| Sega 32X | RetroArch · PicoDrive |
| Sega CD (Mega-CD) | RetroArch · Genesis Plus GX |
| Sega Game Gear | RetroArch · Genesis Plus GX |
| Sega Genesis (Mega Drive) | RetroArch · Genesis Plus GX |
| Sega Master System | RetroArch · Genesis Plus GX |
| Sega NAOMI | RetroArch · Flycast |
| Sega NAOMI 2 | RetroArch · Flycast |
| Sega NAOMI GD-ROM | RetroArch · Flycast |
| Sega Saturn | RetroArch · Beetle Saturn |
| Sega SG-1000 | RetroArch · Genesis Plus GX |
| Sinclair ZX Spectrum | RetroArch · Fuse |
| SNK Neo Geo | RetroArch · FinalBurn Neo |
| SNK Neo Geo Pocket | RetroArch · Beetle NeoPop |
| Super Nintendo (Super Famicom) | RetroArch · Snes9x |
