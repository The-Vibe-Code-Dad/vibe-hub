using System.ComponentModel;

// Manage only the nominated windows. Never inject into, capture, or reparent a game.
sealed class GuideWindow
{
    [StructLayout(LayoutKind.Sequential)] struct Placement { public int length, flags, show; public Point min, max; public int l, t, r, b; }
    [DllImport("user32")] static extern bool GetWindowPlacement(nint h, ref Placement p);
    [DllImport("user32")] static extern bool SetWindowPlacement(nint h, ref Placement p);
    [DllImport("user32")] static extern bool IsWindowVisible(nint h);
    [DllImport("user32")] static extern nint GetWindow(nint h, uint relation);
    [DllImport("user32")] static extern bool IsWindow(nint h);
    [DllImport("user32")] static extern bool IsHungAppWindow(nint h);
    [DllImport("user32")] static extern bool SetWindowPos(nint h, nint z, int x, int y, int w, int height, uint flags);
    [DllImport("user32")] static extern int GetWindowLongW(nint h, int index);
    [DllImport("user32")] static extern bool GetWindowRect(nint h, out Box b);
    [DllImport("user32")] static extern nint WindowFromPoint(Point point);
    [DllImport("user32")] static extern nint GetAncestor(nint h, uint flags);
    [DllImport("user32")] static extern bool GetLayeredWindowAttributes(nint h, out uint color, out byte alpha, out uint flags);
    [DllImport("dwmapi")] static extern int DwmGetWindowAttribute(nint h, int attribute, out int value, int size);

    // Only reorder the live drawer owned by this process. Hit testing ignores
    // click-through banners, which can still hide a selection from the player.
    internal static bool RaiseIfCovered(Form panel, bool priority)
    {
        if (!panel.Visible || !panel.IsHandleCreated || Native.IsIconic(panel.Handle)) return false;
        var window = panel.Handle;
        if (!GetWindowRect(window, out var box)) return true;
        var bounds = Rectangle.FromLTRB(box.l, box.t, box.r, box.b);
        bool covered = false;
        var above = window;
        for (int i = 0; i < 96; i++)
        {
            above = GetWindow(above, 3); // GW_HWNDPREV
            if (above == 0 || above == window) break;
            if (!IsWindowVisible(above) || Native.IsIconic(above) || !GetWindowRect(above, out var other)) continue;
            var area = Rectangle.Intersect(bounds, Rectangle.FromLTRB(other.l, other.t, other.r, other.b));
            if (area.Width <= 0 || area.Height <= 0) continue;
            if (DwmGetWindowAttribute(above, 14, out int cloaked, sizeof(int)) == 0 && cloaked != 0) continue;
            const int transparentTopmost = 0x80000 | 0x20 | 8;
            if (priority && (GetWindowLongW(above, -20) & transparentTopmost) == transparentTopmost)
            {
                if (GetLayeredWindowAttributes(above, out _, out byte alpha, out uint flags) &&
                    (flags & 2) != 0 && alpha == 0) continue;
            }
            else
            {
                var hit = WindowFromPoint(new Point(area.Left + area.Width / 2, area.Top + area.Height / 2));
                if (hit == 0 || GetAncestor(hit, 2) == window) continue;
            }
            covered = true;
            break;
        }
        if (covered || (GetWindowLongW(window, -20) & 8) == 0)
            SetWindowPos(window, -1, 0, 0, 0, 0, 0x213); // No activation, movement, resize or owner changes.
        return covered;
    }

    [DllImport("user32")] static extern bool GetClientRect(nint h, out Box b);
    [DllImport("user32")] static extern bool ClientToScreen(nint h, ref Point p);
    [DllImport("user32", CharSet = CharSet.Unicode)] static extern int GetClassName(nint h, StringBuilder s, int n);
    [DllImport("user32", CharSet = CharSet.Unicode)] static extern int GetWindowText(nint h, StringBuilder s, int n);
    [DllImport("user32")] static extern bool EnumWindows(Visit call, nint param);
    delegate bool Visit(nint h, nint param);
    [StructLayout(LayoutKind.Sequential)] struct Box { public int l, t, r, b; }
    public readonly nint H;
    public readonly int Pid;
    public readonly long Start;
    public readonly string Name, Title;
    public bool Valid
    {
        get
        {
            if (!IsWindow(H) || Native.Pid(H) != Pid) return false;
            try { using var p = Process.GetProcessById(Pid); return !p.HasExited && p.StartTime.Ticks == Start; } catch { return false; }
        }
    }
    public string Key => H + "." + Pid + "." + Start;
    public bool Discord => Name.ToLowerInvariant() is "discord" or "discordptb" or "discordcanary";
    public bool Browser => Name.ToLowerInvariant() is "brave" or "chrome" or "msedge" or "firefox" or "vivaldi" or "chromium";
    public GuideWindow(nint h)
    {
        H = h; Pid = Native.Pid(h);
        using var p = Process.GetProcessById(Pid);
        Start = p.StartTime.Ticks; Name = p.ProcessName;
        var title = new StringBuilder(160); GetWindowText(h, title, 160); Title = title.ToString();
    }
    public static List<GuideWindow> List()
    {
        List<GuideWindow> items = [];
        EnumWindows((h, _) =>
        {
            try
            {
                if (IsWindowVisible(h) && Native.Pid(h) != Environment.ProcessId && (GetWindowLongW(h, -20) & 0x80) == 0)
                {
                    var w = new GuideWindow(h);
                    if (w.Title.Trim() != "" && w.Name.ToLowerInvariant() is not ("vibepad" or "vibehub" or "explorer" or "shellexperiencehost" or "searchhost" or "dwm" or "startmenuexperiencehost")) items.Add(w);
                }
            }
            catch { }
            return true;
        }, 0);
        return items;
    }
    public string CurrentTitle { get { var t = new StringBuilder(512); GetWindowText(H, t, t.Capacity); return t.ToString(); } }
    public bool Top => (GetWindowLongW(H, -20) & 8) != 0;
    public bool Above(GuideWindow game)
    {
        // WS_EX_TOPMOST describes the group, not the actual order. Walk toward
        // the front of the desktop from the game, without changing focus.
        if (!Top) return false;
        const uint previous = 3;
        nint w = game.H;
        for (int i = 0; i < 512; i++)
        {
            w = GetWindow(w, previous);
            if (w == H) return true;
            if (w == 0) break;
        }
        return false;
    }
    public void RaiseGame()
    {
        if (Valid && !IsHungAppWindow(H) && !Native.IsIconic(H)) SetWindowPos(H, 0, 0, 0, 0, 0, 0x213);
    }
    public void Pin()
    {
        // A new foreground full-screen surface can demote the inset after placement.
        // Reassert z-order without moving it or activating the player.
        if (!Valid || IsHungAppWindow(H) || !SetWindowPos(H, -1, 0, 0, 0, 0, 0x13) || !Top)
            throw new IOException("Windows could not keep the corner window on top.");
    }
    public bool ReadyForPlay
    {
        get
        {
            if (!Valid || !IsWindowVisible(H) || IsHungAppWindow(H) || Native.IsIconic(H) || (GetWindowLongW(H, -20) & 0x80) != 0) return false;
            var name = new StringBuilder(128);
            if (GetClassName(H, name, name.Capacity) == 0 || name.ToString() is "#32770" or "ConsoleWindowClass") return false;
            return GetClientRect(H, out var box) && box.r >= 120 && box.b >= 90;
        }
    }
    // Include non-client edges outside the display without changing a foreign
    // window's style. A borderless window already has zero margins.
    public Rectangle FrameFor(Rectangle display)
    {
        var p = Point.Empty;
        if (!GetClientRect(H, out var box) || !ClientToScreen(H, ref p) || Native.IsIconic(H)) return display;
        var r = Bounds;
        int left = Math.Clamp(p.X - r.Left, 0, 48), top = Math.Clamp(p.Y - r.Top, 0, 128);
        int right = Math.Clamp(r.Right - p.X - box.r, 0, 48), bottom = Math.Clamp(r.Bottom - p.Y - box.b, 0, 48);
        return Rectangle.FromLTRB(display.Left - left, display.Top - top, display.Right + right, display.Bottom + bottom);
    }
    public bool Fills(Rectangle display)
    {
        var r = Bounds;
        return r == display || r == FrameFor(display);
    }
    public Rectangle Bounds
    {
        get { if (!GetWindowRect(H, out var r)) throw new IOException("Window size unavailable."); return Rectangle.FromLTRB(r.l, r.t, r.r, r.b); }
    }
    [DllImport("user32")] static extern uint GetDpiForWindow(nint h);
    [DllImport("user32")] static extern int GetWindowRgn(nint h, nint r);
    [DllImport("user32")] static extern int SetWindowRgn(nint h, nint r, bool redraw);
    [DllImport("gdi32")] static extern nint CreateRectRgn(int l, int t, int r, int b);
    [DllImport("gdi32")] static extern bool DeleteObject(nint obj);
    bool trimmed;
    // Clip just the chrome on an app-mode browser that this player opened.
    // Skip browsers which already manage a custom region.
    public void Trim(bool on)
    {
        if (!Valid || IsHungAppWindow(H)) return;
        if (trimmed) { SetWindowRgn(H, 0, true); trimmed = false; }
        if (!on) return;
        var b = Bounds;
        int edge = Math.Clamp((int)Math.Round(GetDpiForWindow(H) / 12d), 5, 16);
        if (b.Height < edge * 5 + 60) return;
        var r = CreateRectRgn(edge, edge * 4, b.Width - edge, b.Height - edge);
        if (r == 0) return;
        try
        {
            if (GetWindowRgn(H, r) != 0) return;
        }
        finally { DeleteObject(r); }
        r = CreateRectRgn(edge, edge * 4, b.Width - edge, b.Height - edge);
        if (r != 0) { trimmed = SetWindowRgn(H, r, true) != 0; if (!trimmed) DeleteObject(r); }
    }
    public Rectangle WithBorder(Rectangle pic, Rectangle screen)
    {
        int edge = Math.Clamp((int)Math.Round(GetDpiForWindow(H) / 12d), 5, 16);
        int h = Math.Min(pic.Height + edge * 5, screen.Height);
        return new Rectangle(Math.Clamp(pic.X - edge, screen.Left, screen.Right - pic.Width - edge * 2),
          Math.Clamp(pic.Y - edge * 4, screen.Top, screen.Bottom - h), pic.Width + edge * 2, h);
    }
    // A Windows pause handle can close a little before the game's message
    // queue becomes responsive again. Only wait for this exact process/window.
    public void WaitForResume()
    {
        if (Pid == Environment.ProcessId) return;
        long deadline = Environment.TickCount64 + 480;
        while (Valid && IsHungAppWindow(H) && Environment.TickCount64 < deadline) Thread.Sleep(12);
        if (!Valid) throw new IOException("The selected game window closed. Select the game again.");
        if (IsHungAppWindow(H)) throw new IOException("The game is still waking up. Return to the game, then reopen the Guide.");
    }
    public Action Snapshot()
    {
        if (Pid == Environment.ProcessId && Control.FromHandle(H) is Form own)
        {
            var state = own.WindowState; var bounds = state == FormWindowState.Normal ? own.Bounds : own.RestoreBounds; bool wasTop = Top;
            return () => { if (!own.IsDisposed) { own.WindowState = FormWindowState.Normal; own.TopMost = wasTop; own.Bounds = bounds; own.WindowState = state; } };
        }
        var p = new Placement { length = Marshal.SizeOf<Placement>() };
        if (!Valid || IsHungAppWindow(H) || !GetWindowPlacement(H, ref p)) throw new IOException("That window is unavailable. Try again.");
        bool top = Top, crop = trimmed;
        return () =>
        {
            if (!Valid || IsHungAppWindow(H)) return;
            if (trimmed) Trim(false);
            SetWindowPlacement(H, ref p);
            SetWindowPos(H, top ? -1 : -2, 0, 0, 0, 0, 0x13);
            if (crop) Trim(true);
        };
    }
    public void Position(Rectangle rect, bool top)
    {
        if (!Valid || IsHungAppWindow(H)) throw new IOException("The window is unavailable.");
        if (Pid == Environment.ProcessId && Control.FromHandle(H) is Form own)
        {
            own.WindowState = FormWindowState.Normal; own.Bounds = rect; own.TopMost = top;
            if (own.Bounds != rect) throw new IOException("The player could not fit this screen.");
            return;
        }
        if (trimmed) Trim(false);
        if (Native.IsIconic(H) || Native.IsZoomed(H)) Native.ShowWindow(H, 9);
        if (!SetWindowPos(H, top ? -1 : -2, rect.X, rect.Y, rect.Width, rect.Height, 0x50)) throw new IOException("This app refused the move. Try windowed mode.");
        var a = Bounds;
        if (Math.Abs(rect.X - a.X) > 24 || Math.Abs(rect.Y - a.Y) > 24 || Math.Abs(rect.Width - a.Width) > 32 || Math.Abs(rect.Height - a.Height) > 32 || top != Top)
        { if (Env.Test) Env.Log(new IOException($"Wanted {rect} top {top}, received {a} top {Top}")); throw new IOException("This window cannot fit. Try a larger inset or windowed mode."); }
    }
    public void Foreground()
    {
        if (!Valid) throw new IOException("The selected window has closed.");
        // Restoring an external browser's saved placement can leave a hidden
        // window at the right size. Only reveal it when returning to that player.
        if (!IsWindowVisible(H) && !IsHungAppWindow(H)) Native.ShowWindow(H, 8);
        Native.Restore(H);
    }
    public static Rectangle Inset(Rectangle screen, int corner, int size, double aspect = 16d / 9)
    {
        var w = (int)Math.Round(screen.Width * new[] { .24, .31, .39 }[Math.Clamp(size, 0, 2)]);
        var h = (int)Math.Round(w / Math.Clamp(aspect, .5, 3));
        if (h > screen.Height * .53) { w = (int)(w * screen.Height * .53 / h); h = (int)(screen.Height * .53); }
        return Corner(screen, corner, w, h);
    }
    public static Rectangle Corner(Rectangle area, int corner, int w, int h)
    {
        int x = area.Width / 20, y = area.Height / 20;
        return new(corner is 0 or 1 ? area.Right - x - w : area.Left + x, corner is 0 or 3 ? area.Top + y : area.Bottom - y - h, w, h);
    }
}
// A nonactivating companion for players that publish Windows media controls.
sealed class GuideCard : Form
{
    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public Action? Clicked { get; set; }
    public string Header = "", Track = "", Detail = "";
    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public Image? Artwork { get; set; }
    public GuideCard()
    {
        FormBorderStyle = FormBorderStyle.None; ShowInTaskbar = false; StartPosition = FormStartPosition.Manual; TopMost = true;
        BackColor = Color.FromArgb(29, 29, 46); DoubleBuffered = true; Text = "Vibe Guide · Mini player"; Cursor = Cursors.Hand;
        Click += (_, _) => Clicked?.Invoke();
    }
    protected override bool ShowWithoutActivation => true;
    protected override CreateParams CreateParams { get { var p = base.CreateParams; p.ExStyle |= 0x08000080; return p; } }
    protected override void OnPaint(PaintEventArgs e)
    {
        int unit = Math.Max(12, Height / 8), x = unit;
        if (Artwork != null) { e.Graphics.DrawImage(Artwork, new Rectangle(x, x, Height - 2 * x, Height - 2 * x)); x = Height; }
        void Row(string t, float size, float y, Color c, FontStyle style)
        {
            using var f = new Font("Segoe UI", unit * size, style, GraphicsUnit.Pixel);
            TextRenderer.DrawText(e.Graphics, t, f, new Rectangle(x, (int)(unit * y), Width - x - unit, 2 * unit), c, TextFormatFlags.EndEllipsis | TextFormatFlags.SingleLine | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix);
        }
        Row(Header, .96f, .7f, Color.FromArgb(255, 182, 130), FontStyle.Bold);
        Row(Track, 1.32f, 2.88f, Color.White, FontStyle.Bold);
        Row(Detail, 1, 5.1f, Color.FromArgb(208, 206, 229), FontStyle.Regular);
    }
}
