partial class PadWindow
{
    // Preserve game reservations, media shortcuts and dialog boundaries in App control.
    bool PriorityPointer => overlayPriority && !game && !hub && !picker && !board.Visible &&
        mediaScheme == null && popupRoute == PopupRoute.None;

    // Minimized windows, temporary pop-ups and explicit mouse control share mouse-only input.
    // No navigation, volume changes or playback shortcuts reach the app.
    void DesktopPointer(nint foreground, PadState p, int rising, double dt)
    {
        bool popup = popupRoute != PopupRoute.None;
        if (foreground == 0 || foreground != Native.GetForegroundWindow() ||
            (!mouseControl && !popup && !PriorityPointer && !Native.IsIconic(foreground)) || MediaKeys.GameOwnsPad(foreground) ||
            ((mouseControl || popup || PriorityPointer) && Env.Active("Playing" + lastPid)) ||
            (popup && (!InteractivePopup(foreground) || (!mouseControl && FullGameActive()))))
        {
            ResetInput();
            return;
        }
        pointerRoute = true;
        var (x, y, wheel) = pointer.Read(p, dt, settings, false);
        if (popup)
        {
            // A popup can be tiny, with a game directly underneath it.
            // Move into the dialog on first use and never click through it.
            if (!GetWindowRect(foreground, out var r) || r.r <= r.l || r.b <= r.t) { Release(); return; }
            var bounds = Rectangle.FromLTRB(r.l, r.t, r.r, r.b);
            var at = Cursor.Position;
            var next = PickerControls.Move(bounds, at, x, y);
            // In App control, a fresh stick movement must precede any click.
            // The opening button or a blind A press cannot accept the dialog.
            bool armed = mouseControl || popupMoved;
            if (next != at && (x != 0 || y != 0 || armed && (wheel != 0 || (rising & (PickerControls.Click | 8192)) != 0)))
            {
                MoveFromStick(next.X, next.Y);
                if (x != 0 || y != 0)
                {
                    popupMoved = stickMoved;
                    if (!mouseControl && !stickMoved) { Release(); return; }
                }
            }
            if (!armed || !bounds.Contains(at) || !SameWindow(foreground, next)) { Release(); return; }
        }
        else if (x != 0 || y != 0)
        {
            var at = Cursor.Position;
            MoveFromStick(at.X + x, at.Y + y);
        }
        if (motionRefused) return;
        if (wheel != 0) Native.mouse_event(2048, 0, 0, 120 * wheel, 0);
        if (mouseControl || popup || PriorityPointer)
        {
            if ((rising & PickerControls.Click) != 0 && !left) LeftDown();
            if ((p.Keys & PickerControls.Click) == 0 && left) { Native.mouse_event(4, 0, 0, 0, PadMarker); left = false; }
        }
        else ControllerClick((rising & PickerControls.Click) != 0, (p.Keys & PickerControls.Click) != 0);
        if ((rising & 8192) != 0 && !right) { Native.mouse_event(8, 0, 0, 0, 0); right = true; }
        if ((p.Keys & 8192) == 0 && right) { Native.mouse_event(16, 0, 0, 0, 0); right = false; }
    }
}
