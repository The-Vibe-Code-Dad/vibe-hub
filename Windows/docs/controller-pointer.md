# Controller pointer on Windows

Move the left stick over the desktop or a supported file picker. Vibe Pad draws a turquoise ring around the click point. The ring stays visible during a drag and disappears after eight seconds of inactivity. Moving the physical mouse dismisses it. If Windows has no mouse and hides its own arrow, Pad can also show a fallback arrow.

## 1. Can the overlay intercept a click?

[ControllerPointer](../Pad/ControllerPointer.cs) uses a nonactivating, click-through [layered window](https://learn.microsoft.com/en-us/windows/win32/winmsg/window-features#layered-windows). Windows retains the cursor and its settings. The overlay disappears when gameplay, the Guide or another input mode takes control.

## 2. How does Pad handle a popup?

[FullscreenPopups](../Pad/FullscreenPopups.cs) checks the display, foreground window and protected full-screen app. An owned popup can receive mouse input while Vibe Pad withholds desktop clicks. Native file pickers have their own controls.

## 3. What was tested?

[ControllerPointerTests](../Tests/ControllerPointerTests.cs) checks the hotspot, focus, idle timeout, handoff and mouse dismissal. [The source review](source-update.md) records the limits of simulated input.
