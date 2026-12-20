# Third-party notices

The Windows and Linux trees retain the following notices with their respective interface files. The asset versions are identified by their Git objects in this revision.

| Component | Use and notices |
| --- | --- |
| Lucide and Feather | Interface glyphs, [ISC and MIT notices](Windows/ui/Lucide-LICENSE.txt) |
| Roboto | Interface font, [SIL Open Font License 1.1](Windows/ui/Roboto-LICENSE.txt) |
| Linear for ES-DE | Platform artwork, [MIT license](Windows/ui/platforms/Linear-LICENSE.txt) and [credits](Windows/ui/platforms/Linear-CREDITS.md) |
| WebView2 | Windows web interface, [license](Windows/ui/WebView2-LICENSE.txt) and [notices](Windows/ui/WebView2-NOTICE.txt) |

## Dependencies obtained separately

- The Windows build restores Microsoft.Web.WebView2 1.0.3650.58 and downloads SDL2 2.32.10 from the [SDL project](https://github.com/libsdl-org/SDL/releases/tag/release-2.32.10). Keep the SDL notice with the runtime when distributing binaries.
- The [Linux build](Linux/linux/build.py) declares system dependencies supplied by the distribution.
- The [Windows setup guide](Windows/docs/guide-2.12.0.md) describes optional downloads from Libretro and Dolphin. This repository contains setup code and file verification metadata. Users supply their own games and system files.
- The Windows integration reads assets from the user's [Grayjay Desktop](https://grayjay.app/desktop/) installation at runtime. Grayjay, its plugins and user data are excluded from the source distribution. Review the [publishing rules](AGENTS.md) before considering any fork.

Names of supported services and platforms identify compatible software. The project is independent of those providers.
