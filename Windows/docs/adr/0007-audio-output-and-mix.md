# Separate output devices from the temporary mix

**Accepted for Vibe Guide on Windows**

Use a dedicated WebView mute switch or identifiable Core Audio playback sessions. A game and a video may use the same speakers while keeping separate session levels. The selected window's process and its verified player context determine eligibility. Desktop Discord and music controls represent the application. Exclude ambiguous shared browser windows from app-level controls. Replay the original mix only for controls that still match the last Guide change.

Windows stores output preferences per application. Changing the picture or moving input focus between windows does not change that preference. Tell the player about this scope before they choose a device. The output picker offers the current Windows default and connected playback devices. None means mute. The app does not change the global default, capture device or microphone.

The [Windows stream routing model](https://learn.microsoft.com/windows/win32/coreaudio/stream-routing) allows an app to keep using an existing stream. Read the active render sessions separately from the preferred endpoint so the player can tell when a change has taken effect. Per-app assignment relies on a version-dependent Windows interface, following the [interface definitions in EarTrumpet](https://github.com/File-New-Project/EarTrumpet/tree/master/EarTrumpet/Interop/MMDeviceAPI). Check both console and multimedia preferences and attempt rollback if a write fails. Offer the Windows mixer when the interface, app or device is unavailable.
