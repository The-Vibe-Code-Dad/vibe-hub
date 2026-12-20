# VibeHub 2.6.0 · Media design review

**Decision**   Keep streaming shortcuts personal, make every service independently pinnable and let the player choose the browser. The answers below use the [Grill with Docs](https://github.com/mattpocock/skills/tree/main/skills/engineering/grill-with-docs) approach. They apply Google’s TV principles to a Windows and Linux desktop app. They do not imply Android TV certification.

## Round 1 · Home and the player

**1. Does Quick launch open the selected service directly?**  
Yes. Pin a service with the left face button or use Home → Add service. The tile opens its chosen player. An undecided browser choice opens the picker. Selecting Remember for this service removes that extra step on future launches.

**2. Should Netflix appear in the games list or count as playtime?**  
No. The shortcut belongs in Media. Home stores a reference to it alongside game pins. Editing the name, website or picture keeps the reference intact. Removing the service removes the pin. Unpinning keeps the service.

**3. What happens when the second player selects the same service?**  
That player gets their own tiles, preferences, history and browser storage. Closing a service releases its window before a player switch. Each browser keeps its own sign-in. Anyone able to choose a local avatar can access that profile, so households needing stronger privacy should use separate operating system accounts.

**4. What travels with a backup?**  
A player export includes service URLs, pins, browser choices, preferences and imported tile artwork. Cookies are excluded. A complete desktop data backup can include signed-in browser profiles. Never put passwords or temporary access tokens into shortcut URLs.

## Round 2 · Browser choice

**5. Can Hub choose Brave without asking?**  
Only when the player has selected it for the service or as a default. Ask every time opens a picker. A service-specific choice takes priority. A missing browser brings the picker back. Cancelling a warning keeps the old choice.

**6. Why keep the built-in option?**  
It provides a fullscreen view and a consistent return path for sites that work in WebView2 or WebKitGTK. Arbitrary pages run without the Hub’s privileged desktop bridge. External browsers use dedicated streaming profiles, so no everyday browser settings have to change.

**7. Can we promise every service will play in HD?**  
No. Web content protection, the browser, codecs and the account all matter. For example, [Netflix documents different limits by platform and browser](https://help.netflix.com/en/node/30081). Use Options → Open in external browser once to try another browser before changing the saved choice. The app cannot diagnose every error inside a third-party player.

## Round 3 · Sofa controls and accessibility

**8. Can someone use the feature without memorizing X and Y?**  
Yes. Add service, pin and options have visible controls. The gamepad shortcuts are optional. The focused service has an outline and slight enlargement, following [Google’s TV focus guidance](https://developer.android.com/design/ui/tv/guides/styles/focus-system). TV and desktop controls have larger hit areas, text alternatives and an explicit switch state. The compact layout retains separate focus targets. See [Google’s accessible app guidance](https://developer.android.com/guide/topics/ui/accessibility/apps).

**9. What should Back do?**  
In the Hub it goes up one level. Returning from player defaults should restore the browser picker. In the media controls it returns to the player. During a stream the right face button requests browser Back. Both sticks close the streaming session and return to Hub. This follows [Google’s TV navigation guidance](https://developer.android.com/design/ui/tv/guides/foundations/navigation-on-tv) for predictable routes. Third-party websites can interpret keys differently.

**10. Why did the Edit order behaviour change?**  
Directional moves stop at grid boundaries. Pressing Right at the end of a row should not move a held tile down and left. A cancelled move restores its previous position.

**11. How do we prevent a volume press from clicking a link?**  
Pad identifies the selected media window, releases held mouse buttons during mode changes and uses a dedicated mapping for triggers. Keyboard controls take priority while typing. On Linux, desktop input needs permission on Wayland. If the desktop cannot identify a focused external browser, try the built-in player or X11.

## Round 4 · Blocking and enhancements

**12. Are all ad controls the same?**  
No. Brave owns its Shields settings. Open the service in Brave with its toolbar to change site protection. VibeHub also has a separate network filter with a bundled domain list. SponsorBlock skips community-marked sections within a YouTube video. None guarantees that every ad disappears.

**13. What updates and when?**  
SponsorBlock retrieves current segments on video changes and rechecks after five minutes during playback. The request uses the first four hexadecimal characters of a video ID hash, as described in [SponsorBlock’s privacy documentation](https://github.com/ajayyy/SponsorBlock/wiki/K-Anonymity). Its server sees the network request. No voting or submission occurs. BetterTTV checks its [official script](https://cdn.betterttv.net/betterttv.js) on the next enabled Twitch launch after a day and can reuse a cached copy. Brave updates its own protection. Hub code and the local network list change with app releases.

**14. What if an enhancement breaks a website?**  
Turn off Use player settings for the affected service, disable the problem feature and reopen the tile. The other services keep their defaults. For unwanted sponsor skips, choose Undo. YouTube may remember its own autoplay preference. BetterTTV runs as third-party code on Twitch only when enabled.

**15. Can someone keep a browser that cannot load these extras?**  
Yes. Hub offers a choice to proceed without extras or choose another browser. Managed browsers may also block local extensions. No browser is silently substituted.

## Round 5 · Verification

**16. What did the checks establish?**

| Area | Evidence |
| --- | --- |
| Windows | A local HTTP fixture opened through a Home pin in an isolated WebView2 window. Two synthetic players retained different cookies. Returning to the first restored its cookie. A separate Brave window reached the same page and closed. |
| Linux | An isolated Debian guest ran the desktop, portable install, game, controller and update checks. The embedded browser opened a local page with its filter enabled. The media menu closed it. |
| Controller | Simulated button input covered play, seek, volume and menu. Debian also exercised a virtual SDL device through disconnect and reconnect. |
| SponsorBlock | A controlled video clock checked the hash prefix, refresh, sponsor and chapter selection, duration checks, ad exclusions, Undo, navigation and the disabled state. |
| Layout | Windows previews covered the standard and compact Media screens, browser picker, settings, Home pins and editing. |

**17. What remains unverified?**  
Paid streaming accounts, live Twitch chat, long YouTube sessions, 4K or HDR playback, every browser build, physical controller operation in each website and Wayland compositor behaviour. A passing fixture verifies integration logic. It does not certify individual providers.
