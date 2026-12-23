# Third-party notices

The Windows and Linux trees retain the following notices with their respective interface files. The asset versions are identified by their Git objects in this revision.

| Component | Use and notices |
| --- | --- |
| Lucide and Feather | Lucide Static 0.468.0 SVG shapes from [npm](https://www.npmjs.com/package/lucide-static/v/0.468.0), [Lucide ISC notice](Windows/ui/Lucide-LICENSE.txt) and [Feather MIT notice](Windows/ui/Feather-LICENSE.txt) |
| Roboto | Interface font, [SIL Open Font License 1.1](Windows/ui/Roboto-LICENSE.txt) |
| Linear for ES-DE | Platform artwork, [MIT license](Windows/ui/platforms/Linear-LICENSE.txt) and [credits](Windows/ui/platforms/Linear-CREDITS.md) |
| WebView2 | Windows web interface, [license](Windows/ui/WebView2-LICENSE.txt) and [notices](Windows/ui/WebView2-NOTICE.txt) |

On Windows, **Settings → About → Licenses & Donations** shows the local notices and links to upstream projects. See the [review and maintenance checks](Windows/docs/licenses-donations.md) before changing the [catalog](Windows/Hub/Credits.json).

### Rebuilding the icons

Use the [lucide-static 0.468.0 tarball](https://registry.npmjs.org/lucide-static/-/lucide-static-0.468.0.tgz). Run `python tools/build_icons.py path/to/lucide-static-0.468.0.tgz` with Python 3.10 or later. The [builder](tools/build_icons.py) verifies the package against the SHA-512 recorded in the npm registry. It reads only the license and icon geometry, then creates the SVG symbols and a list of names for both interfaces. Keep the Lucide and Feather notices with the files.

## Dependencies obtained separately

- The Windows build restores Microsoft.Web.WebView2 1.0.3650.58 and downloads SDL2 2.32.10 from the [SDL project](https://github.com/libsdl-org/SDL/releases/tag/release-2.32.10). Keep the SDL notice with the runtime when distributing binaries.
- The [Linux build](Linux/linux/build.py) declares system dependencies supplied by the distribution.
- The [Windows](Windows/docs/recommended-installs.md) and [Linux](Linux/docs/recommended-installs.md) catalogs identify local programs. Optional downloads go directly to the upstream projects after confirmation. Games and system files are supplied by the player.
- The Windows integration reads assets from the user's [Grayjay Desktop](https://grayjay.app/desktop/) installation at runtime. Grayjay, its plugins and user data are excluded from the source distribution. Review the [publishing rules](AGENTS.md) before considering any fork.

Names of supported services and platforms identify compatible software. The project is independent of those providers.

## Optional download review

**Binary distribution remains on HOLD.** This repository contains first-party setup code and package metadata. It includes no emulators, cores, system files or games. Third-party software is obtained separately and remains subject to its own terms.

1. **What does setup fetch?** The [Windows catalog](Windows/ui/emulators.json) and [Linux catalog](Linux/ui/emulators.json) name RetroArch 1.22.2, its core pack, Dolphin 2609b and ten standalone projects. The platform setup guides above list the exact upstream releases. Users choose whether to install them. The catalogs supply the destination rules and source metadata.
2. **How does it check a download?** The [Windows](Windows/Hub/PortableInstall.cs) and [Linux](Linux/linux/emulator_install.py) code checks the expected source, size and digest. A rolling asset needs a current upstream digest. Some versions have different terms for different components. Consult the [Libretro license table](https://docs.libretro.com/development/licenses/) and each project's notices.
3. **What remains separate?** Checksums establish file identity. Any proposed binary distribution requires a new review of archive contents, plugins, assets, licenses, notices and source obligations under the [publishing rules](AGENTS.md). Emulators, games and system files must stay out of this repository and all its releases.
