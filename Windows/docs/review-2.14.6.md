# Grayjay and picture in picture

**VibeHub 2.14.6 · Windows · 19 December 2026**

Grill with Docs review. I answered the design questions using the requested TV experience, the implementation and local tests. The two starting requirements were easy access from a service tile and a clean picture while gaming.

## Round 1 · What belongs on screen?

1. **Should a tile open the selected feed in the same Grayjay session?** Yes. Keep the service shortcuts and the combined feed. A card opens playback in that window. A different feed can reuse the window without opening another browser.

2. **Should picture in picture show only the video, even with regular full-screen playback turned off?** Yes. Hide Grayjay’s title, chat, comments, recommendations, menus, overlay controls and skip notices. Keep those settings intact for regular viewing.

3. **Should the whole frame remain visible?** Yes. Fit it to the available space. A vertical stream or a movie with a wider frame may have black bars. Text or a webcam that the broadcaster drew into the video remains part of the picture.

## Round 2 · What starts a pair?

4. **Should muted playback qualify?** Yes. Use playback state from the selected video. The previous audio check could miss it. Paused, buffering, ended and unconfirmed playback do not start automatic PiP. A silent or muted player should leave the game volume alone.

5. **Should a linked game follow the window that actually runs it?** Yes. Match the owned game window even when its launcher has a different process. Use that session for saved corners, game controls and parking. A different runtime cannot inherit its controls.

6. **Should the game remain in control when the picture moves?** Yes. Keep layout and controller choice separate. A player can watch a full-size stream while playing in the corner. Hold the right stick button and tilt up to pause or play without handing input to the video.

## Round 3 · What happens when the view changes?

7. **Should swapping keep the video clean?** Yes. Apply the same video-only layout to both sizes. Check the hosted renderer as well as the outer window after a resize. Retry a missing fit only while the original renderer is still attached.

8. **Should Hide and Show remember which view was small?** Yes. The Guide and stick share one layout choice. A game in the corner stays there after Show, Return to player, display reflow or Resume both.

9. **Should Hide leave the video running?** Yes. Use Hide for a quick look at the game. Park both is the way to go Home with the game open and the Grayjay video paused. A game can keep running in the background. Save before stepping away.

10. **Should Resume both respect a manual pause?** Yes. Only restart a video that Park both successfully paused. A different selection, lost confirmation or expired command cannot authorize automatic playback of a new video.

## Round 4 · How do we recover?

11. **Should closing the game restore the previous player layout?** Yes. The same video stays open with the usual Grayjay settings. To keep both apps open and separate, choose **Vibe Guide → More → End picture in picture**.

12. **Should a stale player stop receiving commands?** Yes. Playback requests expire and carry a temporary identifier for one loaded video. When Hub loses confirmation, use Grayjay directly. Its own updater and source plugins remain independent. The control messages contain no title, URL, cookies or viewing history.

## Verification

- **Grayjay Desktop 25 and YouTube.** A separate muted installation and a stand-in game ran on an isolated Windows desktop. With normal full-screen playback off, screenshots showed only the video at 595 × 335 and 1920 × 1080. The regular title and recommendations returned when the game closed. The same loaded video survived resizing, swapping, hiding, the Media controls menu and both pause scenarios.
- **Controller and player logic.** Automated checks covered Guide and stick actions, saved corners, media menu dismissal before return, linked session identity, changed video, command expiry, a failed game launch and restoration of an external player. Browser tests covered chat, overlays, buffering, ended playback and settings. A local website fixture exercised WebView2.
- **Limits.** The live playback check used YouTube. Twitch and Kick routing was tested with simulated requests. A physical controller, a real linked game, display hot-plug and exclusive full-screen hardware were outside the test. Third-party windows without VibeHub’s player integration control their own layout.

## Implementation notes

The glossary separates the streaming session, the inset and the control target. Decision 0011 explains the per-video command channel. The relevant checks live in Tests/GrayjayTests.cs, Tests/PairTest.cs, Tests/WebsiteTests.cs, Tests/tv-controls.test.cjs, Tests/guide-controls.test.cjs, Tests/media-grid.test.cjs and Tests/launch-pip.test.cjs.
