# Grayjay TV in VibeHub

Open **Media → Grayjay** to see **Following** full screen. The feed uses your Grayjay subscriptions across services. Live streams appear first on each page unless you’ve turned off **Live first** in **Settings → Media → Grayjay enhancements**.

Press **Up** from the first row to switch between **All**, **Live now** and **Videos**. On Following, **Live now** shows only the channels you follow that are streaming. The **Live now** section in the left menu looks across enabled sources.

## Make the menu yours

1. Press **Left** from the first column or **B** from the grid to open the left menu.
2. Choose **Edit sections** or hold **A** on a section. You can also hold **Enter** or right-click.
3. Use the D-pad and **A** to change a row. **Shown** hides it, **Hidden** brings it back, and the arrows move it up or down. Select **Start here** to choose the section that opens first. Its position in the menu is independent.
4. Select **Save**. Press **Right** past the down arrow to jump to Save. **B** or **Cancel** discards the draft. **Reset to defaults → Save** restores the original order and opens Following.

Hiding a section leaves the plugin and your subscriptions intact. If you hide the start section, the first visible row becomes the new start. At least one row stays visible. Search, Edit sections and the Grayjay menu remain available.

## Browse and watch

- Select a section with **A** or **Right**. Press **B** from the menu to return to your chosen start section. If you are already there, **B** from the menu closes the player.
- The **YouTube**, **Twitch** and **Kick** tiles in Media go straight to that service, even if its section is hidden. They keep your saved menu unchanged. Explicit website choices still apply.
- Choose **Grayjay menu → Sources** to manage plugins and sign-ins. Use the desktop controls to follow channels. Select **TV guide** to reload the feed. Additional enabled sources can appear in the menu when they provide video results.
- **Watch later** and **History** use Grayjay’s saved lists. **Search** uses the selected service, your history or all enabled sources, as shown in the search box.

Use the D-pad to move between cards. **A** opens a video, **B** returns to the grid and **X** opens the keyboard. If the player needs a second press, choose **Press A to play**. Press both sticks to close the service. Selecting a different service switches feeds in the same window and ends the previous video.

## Watch with live chat

Every Grayjay TV card opens full-screen video with chat hidden. Comments, suggestions and the desktop layout stay out of the way. During a live stream, move the pointer to reveal **Chat** or use the shortcuts below.

| Action | Controller | Keyboard or pointer |
| --- | --- | --- |
| Show or hide chat | View (two overlapping rectangles) | C or the Chat and × buttons |
| Switch between the right panel and overlay | D-pad right while chat is open | Right arrow or the layout button |
| Read earlier messages | D-pad up or down | Up or down arrow, or scroll |
| Return to the tiles | B | Escape |

The side panel makes space on the right. The overlay puts messages on translucent black over the full-width video. In **Settings → Media → Grayjay enhancements**, switch on **Overlay live chat** to make that layout your first choice. The setting changes where chat opens. Each new stream starts with chat hidden.

This view is for reading messages supplied by the source through Grayjay. A stream without chat events can show an empty panel. It keeps the latest 120 messages in memory and clears them when you leave. Video recorded with captions or a chat box already in the picture will still contain them.

## Watch while playing

Start a video, press **Menu**, choose **Play a game** and launch your game. When the game is ready, the video moves into the corner. Muted playback works too. To arrange two open windows manually, choose **Vibe Guide → Play in corner**.

**Only the video appears in the picture.** Grayjay hides chat, comments, titles, recommendations and control overlays in either position. A video with a different shape may have black bars so the whole frame fits. Text recorded into the video remains visible.

With a VibeHub game in control, press and hold the right stick button and tilt the stick.

| Tilt | Action |
| --- | --- |
| Left | Move to the next corner |
| Right | Change size |
| Up | Pause or play the current video |
| Down | Hide or show the picture |

**Swap views** puts your game in the corner. **Control game** and **Control player** choose where input goes. The player button uses the service name. **Hide** keeps playback running.

**Park both** leaves the game open and pauses a playing Grayjay video. Choose **Resume both** in the Library to return. A video you paused yourself stays paused. Save in the game before leaving it unattended.

Choose **Vibe Guide → More → End picture in picture** to return to the same full-screen video. If chat was open on that stream, it comes back in the same position.

## Settings → Media

Under **Grayjay enhancements**, choose large thumbnails for three columns, show live streams first, hide finished videos, or filter Shorts. Duration, view counts, dates, watching progress and Shorts labels depend on the source. Refresh checks for new content every five minutes while you’re at the top of the feed.

The first launch copies the linked player’s existing YouTube choices for Shorts and SponsorBlock. Later changes stay separate. With SponsorBlock enabled, the player sends a four-character video hash prefix to the [community service](https://github.com/ajayyy/SponsorBlock/wiki/K-Anonymity). Select **Undo** after a skip to return to that spot.

**Website enhancements** controls websites. Hold A on a service and choose **Website enhancements** to set that app’s overrides. Choose **Open once in Built-in** to try them. A website may change its controls, and external browsers need extension support. The network filter blocks listed advertising hosts. Ads embedded in video may still appear.

## Updates

**Settings → Media → Check now** compares the installed Grayjay version with the [official update feed](https://updater.grayjay.app/Apps/Grayjay.Desktop/VersionLast.json). Grayjay also checks at startup. Select **Install** when its updater offers a release. If the updater opens a standalone window after a restart, close it and reopen the tile in VibeHub. Use the player menu for sign-in, subscriptions, sources and plugin updates.

VibeHub hosts the renderer from the [official Grayjay desktop app](https://grayjay.app/desktop/). The installed player and plugins update independently. VibeHub reads the installed assets each launch. A future change to Grayjay’s interface may require a VibeHub update. Grayjay and its stored accounts stay in the local Windows installation. No player binaries, plugins, viewing history or sign-ins are bundled with VibeHub.


## Plex and Jellyfin on Windows

On **Media**, hold **A**, press **Y** or right-click any tile to open its options. Choose **Add app → Jellyfin** to add the player to your profile. Select its tile to launch full screen. Hold **A** on the tile to pin it to Quick launch or remove it. Removing the shortcut leaves the application installed.

VibeHub looks for Jellyfin Media Player and Jellyfin Desktop on this PC. If the app is missing, **Get Jellyfin Media Player** opens the [official player releases](https://github.com/jellyfin/jellyfin-desktop/releases/latest). Install the Windows client and choose **Try again**. For a portable or custom installation, select **Choose installed player** and pick the trusted client executable.

The player runs under your Windows account. Its sign-in and the selected installation are shared across VibeHub profiles using that Windows account. VibeHub doesn’t ask for a server address or install a server.

Identify Plex and Jellyfin by name on their tiles. You can set custom artwork for your own profile.
