# VibeHub 2.11.0 for Windows

## Play while watching

1. Start a video in **Media** or open **Shield HDMI**.
2. Press the controller logo or **Ctrl + Alt + G**. Choose **Play a game** and launch a title from your library. For a managed RetroArch title, VibeHub requests borderless full screen for that session.
3. An active video moves into the corner. The original picture returns when the game closes. With a paused video, use **Play in corner** in Vibe Guide if you want to pin it manually.

The built-in player and dedicated Edge app window support playback detection. VibeHub adds a playback indicator to the title of its dedicated Chromium player and uses short-lived local play and pause requests. For players that do not expose playback status, an active audio stream may be the only signal available. Embedded players and protected services can limit detection and playback control. Use **More → Select video window** to pair a window you opened elsewhere.

## Connect an NVIDIA Shield

**Shield HDMI OUT → card HDMI IN → USB 3 on this PC.** The card’s HDMI OUT can also feed a TV. VibeHub uses the USB preview. The TV output is handled by the card. The PC graphics card’s HDMI connector is an output.

- Open **Media → Shield HDMI**. Choose **Refresh inputs**, then select your capture card. The list comes from Windows video input drivers. Selection starts the live preview. VibeHub does not record the feed.
- Leave **HDMI audio** on to try audio supplied by the same device. Turn it off before opening the input if you listen through a TV. Some drivers expose audio only as a separate device.
- Use the Shield remote to change or pause the show. The game controller operates VibeHub and the game. A live input keeps advancing while hidden or parked.
- If the card disappears, VibeHub waits for the same device. Reconnect it to the same port or reopen **Shield HDMI** and select it again. If the list is empty, check the USB cable, port and Windows driver. Close any app holding the card open.
- For an HD60 S, try a 1080p signal. HDCP-protected video can produce a blank picture. Open those services in VibeHub Media when available. See the [Elgato HD60 S manual](https://help.elgato.com/hc/en-us/articles/360028244111-Elgato-Game-Capture-HD60-S-Manual-and-User-s-Guide) and [HDCP guidance](https://help.elgato.com/hc/en-us/articles/360040482032-HDCP-and-Elgato-Capture-devices).

## Controller shortcuts

With the game in front, hold the **right stick button** and tilt the same stick. Center the stick between actions. Games that also read these controls may respond to them.

| Tilt | Action |
|---|---|
| Left | Move to the next corner |
| Right | Cycle through three sizes |
| Up | Play or pause a supported video |
| Down | Hide or show the picture |

## Picture and sound

**Side space** uses the expected proportions of selected RetroArch handheld and classic games when there is enough room. A custom shader or stretched picture can change the available space. Turn this option off to use the regular sizes. Each game remembers its corner, size, side setting and volume limit for the current player and display.

The **Game cap** button cycles between 35%, 60% and off. A cap lowers louder game sessions during playback and leaves quieter ones alone. Pausing playback, hiding the inset or ending the pair releases the limit. Adjusting the game slider overrides automatic changes for this pairing. System volume and output devices stay under your control.

Choose **Park both** in the Guide to return to the library. Choose **Resume both** to restore the same open game and video. Supported on-demand players pause and resume. Live inputs continue. Parking keeps the processes running and does not replace saving your game before shutdown.

If the controller logo opens another app, use **View + RB** for 0.6 seconds or **Ctrl + Alt + G**. See the [full Guide controls](guide-2.10.1.md) and [emulator setup](guide-2.10.2.md).
