# VibeHub 2.14.11 · Back controls

Use **B** on Xbox, **○** on PlayStation or **A** on Switch to go back. On Home and Who’s playing? there’s no previous screen, so pressing Back leaves VibeHub in place. The window stays open even with no tile selected or the minimize icon focused.

To minimize, select **−** at the bottom right of VibeHub. On the player picker the window controls are at the top right. Alternatively, press **Menu** on Xbox, **Options** on PlayStation or **+** on Switch, then select **Minimize Hub**. The Windows Vibe Guide also has a Minimize Hub button.

## What each Back input does

| Context | Result |
| --- | --- |
| Home or player picker | Stay on this screen. B never acts as Minimize. |
| Player management | Return to player selection. Keep PIN digits and text editing separate from navigation. |
| Tabs and nested pages | Close the current panel or go up one level. A platform opened from Home returns there. A search or filter clears before leaving Library. |
| Your Apps & Games and Quick Launch | Return to Home or cancel the move in progress. |
| Bulk selection and layout editing | Cancel the selection or the current move. |
| First-time setup, saves and updates | Use the setup step's own Back behavior. Saving and installation guards stay in place. |
| Hub media controls | Close the overlay. Use **Return to player** to resume a stream explicitly. |
| Windows Vibe Guide | Leave the submenu or dismiss the Guide to its previous target. Cancel a quit confirmation without saving or closing the game. |
| Keyboard and mouse | Escape, Browser Back, Alt + Left and mouse Back use Hub navigation when received. Backspace still edits text and PINs. |
| View / Back / Select button | A separate input. It opens Search in Hub. Current media and desktop shortcuts stay the same. |
| On-screen keyboard | B closes the keyboard. X deletes the preceding character on Xbox. |
| Native file chooser | B cancels the dialog. |
| Desktop | Vibe Pad uses B for right-click outside Hub. |
| Media player or live game | The active app keeps its controls. For instance B sends a back command to supported media players. |

## Verification

The navigation tests use isolated gamepad events and a simulated native bridge. They check focus loss, repeated input, a focused minimize button, tabs, filtering, saved-game prompts, media controls and explicit window actions. Additional Guide and Quick Launch tests cover canceling a quit or a move. These tests never launch a game or use a real player profile.
