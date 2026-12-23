# Preparing an update for VibeHub

> **Before any GitHub upload, read the publishing checklist in the source tree's root `AGENTS.md`.** Never upload emulators, cores, games, ROMs, game assets, firmware, BIOS images, keys, private launch helpers or player data. Check the full outgoing history and unpack all release files, including nested archives. Keep the upload on **HOLD** if any content or redistribution right is unverified.
>
> Grayjay Desktop may be installed separately. Fork or redistribute it only when the license at the exact revision covers the planned use and all conditions are met. [FUTO's Source First License 1.1](https://github.com/futo-org/Grayjay.Desktop/blob/master/LICENSE.md) requires free, noncommercial distribution, preservation of notices and payment features, inclusion of the license and prominent disclosure of changes.

VibeHub checks the [latest stable release](https://github.com/The-Vibe-Code-Dad/vibe-hub/releases/latest) in `The-Vibe-Code-Dad/vibe-hub`. Hub and Pad share a daily check for release metadata. Choosing **Update** checks again. A download requires confirmation. A local build or a push to a version branch does not publish a release.

## Runtime transition after 2.14.16

The development source targets .NET 10. Before offering a Windows package, verify the x64 Desktop Runtime, the previous installer, rollback and pairing of Hub and Pad. An older .NET 8 updater cannot provide the new runtime. Test on a clean machine and one with only .NET 8. Keep the existing release separate.

## Package layout for 2.14.16

| File | Required contents |
| --- | --- |
| `VibeHub-2.14.16-Windows-x64.zip` | Hub, Pad, runtime dependencies, ui and VERSION at the archive root |
| `VibeHub-2.14.16-Linux.tar.gz` | The portable tree under `VibeHub-2.14.16-Linux/` with executable launchers |
| `VibeHub-2.14.16-Linux-all.deb` | The Debian package produced by `linux/build.py` |
| `VibeHub-2.14.16-source.zip` | Optional source for the same build, without caches, binaries or local player files |
| `VibeHub-2.14.16-SHA256SUMS.txt` | Checksums for manual verification |

For a future version, use the same file names with the new three-part version number. Update VERSION and the changelog, build both platforms, then run the checks before packaging. Keep the Windows archive paths relative to the installation directory with forward slashes. Run the Windows checks using Tests/Run.ps1 and verify the package against the update installer. Run `python3 linux/test_updates.py` for Linux updater tests. Test the new package against the updater in the previous release before changing file layout.

## When publishing is authorized

Prepare a draft release from the matching source revision, tag it `v2.14.16`, and attach the packages under the names above. Confirm the files match the checksums before marking the release as the latest stable release. GitHub’s [release asset metadata](https://docs.github.com/en/rest/releases/assets) must provide a SHA-256 digest and size for each package. The updater verifies those values before installation. This checks integrity against the repository’s metadata. Protect the repository’s release permissions accordingly.

Check `https://api.github.com/repos/The-Vibe-Code-Dad/vibe-hub/releases/latest` after publication. An installation at the same or a newer version will stay unchanged. Versions before 2.5.0 require a one-time manual upgrade. No GitHub token is bundled or required for public downloads.
