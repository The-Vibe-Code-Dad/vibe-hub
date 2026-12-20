# Vibe Guide 2.11.3 for Windows

## Configure the Xbox button

Open **VibeHub → Settings → System**, **Vibe Pad → Settings**, or **Vibe Guide → More → Xbox button**. The two switches are independent.

| What you want the button to open | Xbox button opens Vibe Guide | Xbox button opens Game Bar |
| --- | --- | --- |
| Vibe Guide only | On | Off |
| Neither menu | Off | Off |
| Windows Game Bar only | Off | On |

Changes apply across players. The Vibe Guide switch also covers PS and Home. Turning off both switches leaves keyboard shortcuts, your fallback combo and any separate Steam or game mappings available. Use Back to close an already open Guide.

## Open and close

Press the **Xbox**, **PS** or **Home** button while Vibe Pad is running. Press it again to close the Guide. Release the button, triggers and sticks before continuing. If the controller or adapter hides the logo button, hold **View + RB** for 0.6 seconds or press **Ctrl + Alt + G**. In Vibe Pad → Settings you can test the button, choose another shortcut or turn off the logo mapping.

If the Microsoft menu opens, select **Guide → More → Xbox button → Off** or turn off **Xbox button opens Game Bar** in Vibe Pad. This applies to your Windows account. **Win + G** still works. Use **Default** in the Guide to remove the override. Windows may require signing out after saving your game. Steam has its own shortcuts.

## Pause game in Guide

**Automatic pause starts on.** Change it in **Guide → More → Pause game in Guide** or **Vibe Pad → Settings → Pause game in Guide**. Before choosing a player, the pause switch is on the first Guide page.

- **RetroArch, Dolphin and mGBA** — VibeHub sets the emulator's focus preference when launching the game. Relaunch after changing it. With the switch on, losing focus to another window also pauses the emulator.
- **Other games** — Some keep reading controller input in the background. Use the game's own pause menu before navigating the Guide.

Save first and turn off automatic pause before playing online.

## Controller battery

Look beside the Guide title. A matched Bluetooth controller shows the percentage reported by Windows. With several devices or a controller that only reports levels, look for Full, Medium, Low, Critical, Wired or Unknown. If no pad is connected, the indicator disappears. Reports can take a moment to update.

**Low battery alerts** start on. Vibe Pad shows a silent four-second message near the bottom of the active screen at 20% and 10%, or at the controller's Low and Critical levels. The message lets clicks through, leaves the game in focus and needs no dismissal. Disable it in **Vibe Pad → Settings → Low battery alerts**. Borderless mode helps if an exclusive full-screen game hides overlays.

## Play and watch

1. Open a game and Plex or another service. In the Guide use **More → Select game** or **Select video window** for an external window. Choose **Discord** for chat or **Music** for a supported media session.
2. Use **Play in corner**, select your **Preferred corner** and size, then **Swap views** to put the game in the corner. Choose **Control game** or the player to return to it.
3. Open **Audio outputs**. Pick a headset, TV, default output or silence separately for each available source. You can use one device for both. Start playback first if an app is missing. Shared audio sessions and protected services can limit controls.
4. Save in-game before closing. For supported games, **Save & return to Hub** verifies the checkpoint. Resume from Home.

See [Play while watching and Shield HDMI](guide-2.11.0.md) for more details.

## Technical references

See [XInput battery levels](https://learn.microsoft.com/windows/win32/api/xinput/nf-xinput-xinputgetbatteryinformation).
