# Customizing Home

In the VibeHub Home menu, choose **Customize Home** next to the first row. You can also press Menu and choose **Customize Home**, or hold or right-click a blank area. Switch between **Rows**, **Platforms** and **Media**. Select a name to hide or show it. Use the arrows or drag to reorder. **Reset** restores the current list. **Save** applies the draft to this player. Back cancels the draft.

## Review

1. **What belongs on Home?** The default order is Resume game, Quick launch, Platforms and Media. The last two use the same horizontal scrolling as Quick launch. The Media row uses the player's selected services. A player can hide a tile on Home and still find it in Library or Media. Holding a Quick launch tile still opens its shortcut menu. The three classic menus keep their own navigation.

2. **Does arranging rows change the picture?** The full Purple Lounge image fills the background at its original aspect ratio. A gradient keeps text legible. The picture can crop at the edges as the screen shape changes. Its size no longer depends on the position of Resume game. Custom wallpaper remains available under Settings → Appearance.

3. **Can a controller reach the whole row?** Left and right move between tiles. Up and down change rows and remember the last selection in each. The same app can occupy two rows without moving focus to the wrong one after a redraw. Home and End reach the first and last tiles. We checked the behavior against [Android TV navigation](https://developer.android.com/design/ui/tv/guides/foundations/navigation-on-tv), [TV focus indicators](https://developer.android.com/design/ui/tv/guides/styles/focus-system), [button states](https://developer.android.com/design/ui/tv/guides/components/buttons) and [keyboard focus](https://web.dev/learn/accessibility/focus).

4. **What survives a canceled edit or failed save?** The editor waits for the active player's save acknowledgment before applying its draft. A failed save leaves the draft open. A late acknowledgment after a player switch cannot replace the next player's layout. Tile preferences reference service IDs and platform names. New items appear without needing a reset. This follows the existing decisions on [service identity](adr/0004-media-and-browser-choice.md) and [player identity](adr/0005-controller-and-player.md).

5. **How does Grayjay open?** Linked players get a Grayjay app tile in place of the separate TV mode button. The initial change reuses the existing service ID and artwork when available. Automatic opens Grayjay's TV view even if automatic routing for other video apps is off. Explicit browser choices still apply. A player can hide the tile in Choose apps. The next sign-in respects that choice. VibeHub uses the existing connection to the separate player.

## Verification

Following [Google's code review guidance](https://google.github.io/eng-practices/review/reviewer/looking-for.html), the checks include cancellation and failure paths. The Playwright Home test uses synthetic profiles, games, a simulated controller and a local bridge. It verifies 13 platforms on one line, independent scrolling, keyboard and controller focus, Back, moving and hiding tiles, drag and drop, resetting, failed saves, player changes, custom wallpaper and empty rows.

All four rows fit without vertical scrolling in ten viewport and preset combinations on each front end, including 1280 × 720, 1920 × 1080 and 3840 × 2160 in TV mode. The Media, Library cover, game stack, navigation and dialog tests also passed. These checks used Edge on Windows. Physical controllers, TV overscan and native playback were outside this test.

The Windows tile test passed. The media test confirmed a Grayjay launch request for the linked player. It did not start the desktop player.
