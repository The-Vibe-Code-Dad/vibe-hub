// A stick can move the click point while Windows suppresses the hardware cursor.
// Keep the marker in a non-activating, click-through window at that same point.
sealed class ControllerPointer : Form
{
    const int Radius = 23;
    static readonly Point Center = new(Radius, Radius);
    bool ring;
    [StructLayout(LayoutKind.Sequential)]
    struct CursorInfo { public int size, flags; public nint cursor; public Point position; }
    [DllImport("user32.dll")] static extern bool GetCursorInfo(ref CursorInfo info);
    [DllImport("user32.dll")] static extern nint GetWindow(nint window,uint command);
    [DllImport("user32.dll")] static extern bool SetWindowPos(nint window,nint after,int x,int y,int width,int height,uint flags);

    public ControllerPointer()
    {
        FormBorderStyle = FormBorderStyle.None;
        StartPosition = FormStartPosition.Manual;
        ShowInTaskbar = false;
        TopMost = true;
        AutoScaleMode = AutoScaleMode.None;
        BackColor = TransparencyKey = Color.FromArgb(101, 102, 103);
        ClientSize = new Size(Math.Max(2 * Radius + 1, Cursors.Arrow.Size.Width),
                              Math.Max(2 * Radius + 1, Cursors.Arrow.Size.Height));
        DoubleBuffered = true;
    }

    protected override bool ShowWithoutActivation => true;
    protected override CreateParams CreateParams
    {
        get
        {
            var window = base.CreateParams;
            // WS_EX_NOACTIVATE | TOOLWINDOW | LAYERED | TRANSPARENT
            window.ExStyle |= 0x08000000 | 0x80 | 0x80000 | 0x20;
            return window;
        }
    }
    protected override void OnPaint(PaintEventArgs e)
    {
        if (!ring)
        {
            Cursors.Arrow.Draw(e.Graphics, new Rectangle(Point.Empty, Cursors.Arrow.Size));
            return;
        }
        // Use solid pixels on the colour key. A dark rim keeps the cyan visible on white.
        using var rim = new Pen(Color.FromArgb(9, 18, 30), 8);
        using var cyan = new SolidBrush(Color.FromArgb(32, 250, 229));
        using var accent = new Pen(cyan, 4);
        var circle = new Rectangle(Radius - 17, Radius - 17, 34, 34);
        e.Graphics.DrawEllipse(rim, circle);
        e.Graphics.DrawEllipse(accent, circle);
        e.Graphics.FillEllipse(Brushes.Black, Radius - 4, Radius - 4, 9, 9);
        e.Graphics.FillEllipse(cyan, Radius - 2, Radius - 2, 5, 5);
    }

    readonly Point spot = Cursors.Arrow.HotSpot;
    Point? last;
    long hideAt, nextLayerCheck;
    public void Follow(bool enabled, bool media, bool dragging, bool moved = false)
    {
        if (!enabled) { Dismiss(); return; }
        long now = Environment.TickCount64;
        // Read the final position after Windows applies screen bounds. An attached mouse
        // or CURSOR_SHOWING doesn't guarantee the user can see the system arrow.
        if (moved || dragging || ring)
        {
            FollowStick(Cursor.Position, moved, dragging, now);
            return;
        }
        // Preserve the original idle desktop fallback on a PC without a mouse.
        var info = new CursorInfo { size = Marshal.SizeOf<CursorInfo>() };
        if (SystemInformation.MousePresent || !GetCursorInfo(ref info) || info.flags != 0)
        {
            Dismiss();
            return;
        }
        Track(info.position, media, false, now);
    }

    void Dismiss()
    {
        last = null;
        ring = false;
        if (Visible) Hide();
    }

    internal void FollowStick(Point at, bool moved, bool dragging, long now)
    {
        // A mouse or touch changed the point without any motion from this controller.
        if (!moved && !dragging && (!ring || last != at)) { Dismiss(); return; }
        if (moved || dragging) hideAt = now + 8000;
        last = at;
        if (now >= hideAt) { if (Visible) Hide(); return; }
        PositionAt(at, true, now);
    }

    internal void Track(Point at, bool media, bool dragging, long now)
    {
        // Keep an idle pointer out of video. Always show it during a drag.
        if (dragging || last != at) hideAt = media && last == null && !dragging ? now : now + 8000;
        last = at;
        if (now >= hideAt)
        {
            if (Visible) Hide();
            return;
        }
        PositionAt(at, false, now);
    }

    void PositionAt(Point at, bool showRing, long now)
    {
        var offset = showRing ? Center : spot;
        var origin = new Point(at.X - offset.X, at.Y - offset.Y);
        if (ring != showRing) { ring = showRing; Invalidate(); }
        if (!Visible) { Location = origin; Show(); nextLayerCheck = 0; }
        bool moved = Location != origin;
        if (!moved && now < nextLayerCheck) return;
        nextLayerCheck = now + 100;
        // Combine movement and z-order in one call. A second topmost app can
        // also cover a stationary drag. Never activate or resize the marker.
        if (moved || GetWindow(Handle,3) != 0)
            SetWindowPos(Handle,-1,origin.X,origin.Y,0,0,0x1|0x10|0x200);
    }
}
