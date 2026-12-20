# VibeHub 2.13.0 · Integration review

## Which decisions follow from automatic cover downloads?

**What starts a search?** Finishing a folder setup, rescanning, adding or reclassifying a game, and refreshing a changed drive can start a batch. Opening a profile alone leaves the library unchanged. Existing libraries have a separate batch action. The player can disable automatic lookups.

**What counts as missing?** An available, visible game without a chosen or local cover. A program icon or placeholder is not a cover. The scanner ignores app and launcher tiles. If a player chooses art during a download, check again before assigning the downloaded cover.

**What if two games have the same name?** Prefer the exact regional filename in a platform catalogue or a known Steam app ID. Require a unique normalized title match within a provider. Let players inspect unresolved results. Regions, remakes and different releases can still need correction.

**What gets sent?** Only lookup titles, platform information, provider identifiers and artwork queries. Keep paths and files local. Limit the search to one game at a time. After repeated provider failures continue with other services. Stop applying results on a player switch.

**What belongs in an account?** One player chooses each optional connection. Credentials and Discord consent stay tied to this computer. Imported profiles carry neither. The host only exposes saved status and the RetroAchievements username to settings. Discord desktop receives game title and platform after the player enables sharing.

**What if no credentials are available?** Libretro and Steam remain usable. [ScreenScraper](https://www.screenscraper.fr/webapi2.php) requires approved developer access. [SteamGridDB](https://www.steamgriddb.com/api/v2) uses a personal key. [RetroAchievements](https://api-docs.retroachievements.org/v1/get-game-info-and-user-progress) uses a user key and game ID. [Discord RPC](https://docs.discord.com/developers/topics/rpc) uses a public application ID. The app includes no shared credential.

**How does it work from the couch?** Keep the Home page focused on games. Use a dedicated Integrations tab, grouped service rows, explanatory labels, visible focus, accessible switches and determinate progress. The screen follows Google's guidance on [switches](https://developer.android.com/develop/ui/compose/components/switch), [progress](https://developer.android.com/develop/ui/compose/components/progress) and [accessible targets](https://developer.android.com/codelabs/jetpack-compose-accessibility).
