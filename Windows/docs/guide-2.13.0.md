# VibeHub 2.13.0 · Online artwork

## Get covers

1. Pick your player. Open **Settings → Integrations**. **Get missing covers after a scan** starts on. Turn it off there for offline scans.
2. Add folders under **Settings → Library**. Finish setup or rescan. A progress bar shows how many available games have been checked. You can close the results and keep using the Hub.
3. For an existing library choose **Download all missing covers**. Use **Stop** to keep completed downloads and cancel the remaining searches. **Review missing** lets you choose uncertain matches.
4. To change art, select a game and open **Title details → Media → Find artwork**. Pick Cover, Background, Logo or Description, then a provider. Search by title, select a match, check the preview and choose **Use** or **Replace**. Backgrounds and logos appear in title details. Choose cover still opens your local file picker.

Automatic searches fill covers only. VibeHub skips hidden games, offline titles, apps, launchers, existing covers and manually selected artwork. For an uncertain match, try a shorter search or the original title. If a service is offline or busy, try again later. Each player has their own artwork choices.

## Connect services

| Service | What you need |
| --- | --- |
| [Libretro](https://github.com/libretro-thumbnails/libretro-thumbnails) | No account. VibeHub matches names and regional editions using the platform’s public box art catalogue. |
| [Steam](https://store.steampowered.com/) | No account for public store searches. Some games only have a landscape image. |
| [SteamGridDB](https://www.steamgriddb.com/profile/preferences/api) | Your personal API key for portrait covers, backgrounds and logos. |
| [ScreenScraper](https://www.screenscraper.fr/webapi2.php) | The approved developer ID and developer password for this integration. ScreenScraper issues these separately from player accounts. Optionally add your username and account password. |
| [RetroAchievements](https://retroachievements.org/settings) | Username and Web API key. Under **Title details → Achievements → Sync progress**, enter the numeric game ID from its RetroAchievements page. VibeHub remembers it after a successful sync. You can still sync once without saving a connection. |
| [Discord](https://discord.com/developers/applications) | Create or select your Discord application and copy its public Application ID. Save it, open Discord desktop and enable **Share current game on Discord**. Visibility depends on your Discord settings. Never enter a bot token or client secret. |

**Saved** means a connection is stored. The next lookup or sync tests it. To change credentials choose **Replace connection**. **Disconnect** removes the saved connection. Previously downloaded artwork and synced progress stay in place.

## Privacy and installation

- A cover lookup can send a game title, platform, service identifier or catalogue artwork label to the chosen providers. The scanner keeps folder paths, ROM contents, saves and profile PINs local. Downloaded images are stored locally. Profile backups can include local artwork and achievement history.
- Windows stores connections using [current-user data protection](https://learn.microsoft.com/en-us/dotnet/api/system.security.cryptography.dataprotectionscope). On Linux, install **libsecret-tools** and unlock a Secret Service keyring. The Debian package declares the tool as a dependency. The portable version needs the same runtime for saving connections. Provider keys never go into a player backup. A local profile is not a separate OS security boundary.
- Discord is off by default. VibeHub sends the game title and platform to Discord desktop only while sharing is enabled. Other services do not require Discord.
- For Linux, install the Debian package with your package manager or extract the portable archive into a new folder. Read linux/README.md in the package for desktop dependencies and startup.
