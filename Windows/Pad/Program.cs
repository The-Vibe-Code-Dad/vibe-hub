using System.Windows.Automation;

partial class PadWindow : Shell
{
    [STAThread] static void Main() => Env.Run("Pad", () => new PadWindow());
    readonly Controller pad = new(); readonly Board board = new();
    readonly Timer tick = new() { Interval = 10 };
    readonly NotifyIcon tray; readonly ToolStripMenuItem toggle;
    readonly EventWaitHandle boardRequest = new(false, EventResetMode.AutoReset, Env.Name("ShowBoard"));
    readonly EventWaitHandle hideRequest = new(false, EventResetMode.AutoReset, Env.Name("HideBoard"));
    readonly EventWaitHandle updateExit = new(false, EventResetMode.AutoReset, Env.Name("UpdatePad" + Environment.ProcessId));
    readonly EventWaitHandle priorityChanged = new(false, EventResetMode.AutoReset, Env.Name(OverlayPriority.Changed));
    readonly EventWaitHandle guideCovered = new(false, EventResetMode.AutoReset, Env.Name(OverlayPriority.Covered));
    bool overlayPriority = OverlayPriority.Enabled;
    readonly EventWaitHandle logoChanged = new(false, EventResetMode.AutoReset, Env.Name("GuideLogoChanged"));
    JsonNode settings = Env.Load("pad.json") ?? new JsonObject();
    int previous, block; long lastTime, report, chord, toggleAt, checkAt; IntPtr lastWindow;
    string? mediaScheme;
    bool tvPointer, tvEnter;
    bool left, right, paused, game, hub, picker, exit;
    PointerMotion pointer;
    readonly ControllerPointer arrow = new();
    bool pointerRoute, stickMoved;
    bool mouseControl, unavailable;
    int lastPid;
    PadRoute? protection;
    readonly PadReport routeReport = new();
    PadRoute routeBeforeGuide = PadRoute.Disconnected;
    long moveFailedUntil;
    bool motionRefused;
    void MoveFromStick(int x, int y)
    {
        bool shell = current is "startmenuexperiencehost" or "searchhost" or "shellexperiencehost";
        stickMoved = (shell && ControllerPointer.MoveShell(x, y, PadMarker)) || Native.SetCursorPos(x, y);
        motionRefused = !stickMoved;
        if (motionRefused) { popupMoved = false; Release(); }
        moveFailedUntil = stickMoved ? 0 : Environment.TickCount64 + 2000;
    }
    PadRoute InputRoute()
    {
        if (pad.index < 0) return PadRoute.Disconnected;
        if (paused && !picker) return PadRoute.Paused;
        if (unavailable) return PadRoute.NoWindow;
        if (heldForGame) return PadRoute.Reserved;
        if (game) return protection ?? PadRoute.Popup;
        if (board.Visible) return PadRoute.Keyboard;
        if (rearm) return PadRoute.Neutral;
        if (pointerRoute && Environment.TickCount64 < moveFailedUntil) return PadRoute.MoveFailed;
        if (picker) return PadRoute.Picker;
        if (mouseControl || popupRoute == PopupRoute.Pointer) return PadRoute.Mouse;
        if (pointerOnly) return PadRoute.Desktop;
        if (hub) return PadRoute.Hub;
        return mediaScheme != null ? PadRoute.Media : PadRoute.Desktop;
    }
    string current = "";
    delegate IntPtr MouseCallback(int code, IntPtr msg, IntPtr data);
    [DllImport("user32.dll", SetLastError = true)] static extern IntPtr SetWindowsHookEx(int type, MouseCallback proc, IntPtr hmod, int thread);
    [DllImport("user32.dll")] static extern bool UnhookWindowsHookEx(IntPtr h);
    [DllImport("user32.dll")] static extern IntPtr CallNextHookEx(IntPtr h, int code, IntPtr msg, IntPtr data);
    [DllImport("kernel32.dll")] static extern IntPtr GetModuleHandle(string? module);
    readonly MouseCallback cb; IntPtr hook;
    const uint PadMarker = 0x4F524254;
    [DllImport("user32", CharSet = CharSet.Unicode)] static extern int GetClassName(IntPtr window, StringBuilder name, int count);
    [DllImport("user32", CharSet = CharSet.Unicode)] static extern int GetWindowText(IntPtr window, StringBuilder text, int length);
    [DllImport("user32")] static extern IntPtr GetWindow(IntPtr window, uint command);
    [DllImport("user32")] static extern bool IsWindowEnabled(IntPtr window);
    [StructLayout(LayoutKind.Sequential)] struct MouseData { public Point pt; public uint mouseData, flags, time; public UIntPtr extra; }
    bool startingHidden = Environment.GetCommandLineArgs().Contains("--tray");
    protected override bool ShowWithoutActivation => startingHidden;
    [StructLayout(LayoutKind.Sequential)]
    struct GuiInfo
    {
        public int size, flags; public nint active, focus, capture, menu, move, caret; public RECT rect;
    }
    [StructLayout(LayoutKind.Sequential)] struct LastInput { public int size; public uint time; }
    [DllImport("user32")] static extern bool GetGUIThreadInfo(uint id, ref GuiInfo info);
    [DllImport("user32")] static extern bool GetLastInputInfo(ref LastInput info);
    [DllImport("user32")] static extern nint WindowFromPoint(Point pt);
    [DllImport("user32")] static extern nint GetAncestor(nint window, uint flags);
    [DllImport("user32")] static extern bool GetWindowRect(IntPtr h, out RECT rect);
    [StructLayout(LayoutKind.Sequential)] struct RECT { public int l, t, r, b; }
    static readonly string[] emulators = GameProcesses();
    static string[] GameProcesses()
    {
        try
        {
            var catalog = JsonNode.Parse(File.ReadAllText(Path.Combine(Env.Root, "ui", "emulators.json")))!;
            var prefixes = catalog["gameProcesses"]!.Deserialize<string[]>()!;
            var names = catalog["apps"]!.AsArray().Where(x => x?["systems"] is JsonArray a && a.Count > 0)
              .SelectMany(x => x!["files"]!.Deserialize<string[]>()!).Select(file => Path.GetFileNameWithoutExtension(file));
            return prefixes.Concat(names).Where(n => !string.IsNullOrWhiteSpace(n)).Distinct(StringComparer.OrdinalIgnoreCase).ToArray();
        }
        catch (Exception e) { Env.Log(e); return []; }
    }

    int SizeOfBoard => settings["size"]?.GetValue<int>() ?? 100;
    public PadWindow() : base("Pad")
    {
        var area = Screen.PrimaryScreen!.WorkingArea;
        ClientSize = new(Math.Min(1030, area.Width - 55), Math.Min(840, area.Height - 72)); MinimumSize = new(670, 490);
        var menu = new ContextMenuStrip();
        tray = new NotifyIcon { Icon = Icon, Text = "Vibe Pad · Waiting for controller", ContextMenuStrip = menu, Visible = true };
        tray.DoubleClick += (_, _) => Open();
        menu.Items.Add("Open Vibe Pad", null, (_, _) => Open());
        menu.Items.Add("Open VibeHub", null, (_, _) => Env.Companion("Hub"));
        menu.Items.Add("Check for updates…", null, (_, _) => OpenUpdates());
        UpdateNotice.Start(this, () => !game && !guideActive && !board.Visible && mediaScheme == null &&
            powerToast?.Visible != true && !MediaKeys.GameOwnsPad(Native.GetForegroundWindow()));
        menu.Items.Add("Vibe Guide", null, (_, _) => ToggleGuide());
        Shown += (_, _) => BindGuide();
        FormClosed += (_, _) => UnbindGuide();
        toggle = new ToolStripMenuItem("Pause desktop controls", null, (_, _) => Pause()); menu.Items.Add(toggle);
        menu.Items.Add("Exit Vibe Pad", null, (_, _) => { exit = true; Close(); });
        cb = (code, msg, data) =>
        {
            if (code >= 0 && msg >= 0x201 && msg <= 0x20e && !IsDisposed)
            {
                var evt = Marshal.PtrToStructure<MouseData>(data);
                ObserveMouse((int)msg, evt);
            }
            return CallNextHookEx(hook, code, msg, data);
        };
        hook = SetWindowsHookEx(14, cb, GetModuleHandle(null), 0);
        VisibleChanged += (_, _) => report = 0;
        board.VisibleChanged += (_, _) => { ResetInput(); report = 0; };
        tick.Tick += (_, _) =>
        {
            pointerRoute = stickMoved = false;
            Step();
            if (!guideActive && Environment.TickCount64 >= waitGuide) routeBeforeGuide = InputRoute();
            routeReport.Publish(pad.index < 0 ? PadRoute.Disconnected : routeBeforeGuide);
            arrow.Follow(pointerRoute && !board.Visible && lastWindow != 0, mediaScheme != null, left || right, stickMoved,
                         desktop: PriorityPointer || mouseControl || pointerOnly);
        }; tick.Start();
        FormClosed += (_, _) => { arrow.Dispose(); routeReport.Dispose(); };
        FormClosed += (_, _) => { powerToast?.Dispose(); powerChannel.Dispose(); };
        if (startingHidden) Opacity = 0;
        Shown += (_, _) => { if (startingHidden) { Hide(); startingHidden = false; Opacity = 1; } };
        FormClosing += (_, e) => { if (!exit && e.CloseReason == CloseReason.UserClosing) { e.Cancel = true; Hide(); } };
        FormClosed += (_, _) => { tick.Dispose(); pad.Dispose(); UnhookWindowsHookEx(hook); Release(); board.Dispose(); tray.Visible = false; tray.Dispose(); boardRequest.Dispose(); hideRequest.Dispose(); };
        events.Tick += (_, _) =>
        {
            if (updateExit.WaitOne(0)) { exit = true; Close(); return; }
            if (hideRequest.WaitOne(0)) { pending = null; boardRequest.Reset(); board.Hide(); }
            if (boardRequest.WaitOne(0) && !paused) { Detect(Native.GetForegroundWindow()); if (hub) ShowBoard(); }
        };
        FormClosed += (_, _) => { updateExit.Dispose(); logoChanged.Dispose(); priorityChanged.Dispose(); guideCovered.Dispose(); };
    }
    bool resumed;
    protected override void WndProc(ref Message m)
    {
        if (m.Msg == 0x312 && m.WParam == 0x5647) { ToggleGuide(); return; }
        // WinForms dispatches these broadcasts to the hidden tray window too.
        if (m.Msg == 0x219 && (m.WParam == 7 || m.WParam == 0x8000 || m.WParam == 0x8004)) pad?.Rescan();
        if (m.Msg == 0x218 && (m.WParam == 18 || m.WParam == 7 || m.WParam == 6)) resumed = true;
        base.WndProc(ref m);
    }
    void UpdateTray()
    {
        tray.Text = "Vibe Pad · " + (paused ? "Paused" : pad.index < 0 ? "Waiting for controller" : game ? "Game mode" : mouseControl ? "Mouse control" : "Connected");
    }
    void Pause()
    {
        paused = !paused; boardRequest.Reset(); board.Hide(); ResetInput();
        UpdateTray(); toggle.Text = paused ? "Resume desktop controls" : "Pause desktop controls";
        var labels = PadLayout.Labels(pad.Family);
        tray.ShowBalloonTip(1600, "Vibe Pad", paused ? $"Desktop controls paused. {labels[8]} + {labels[9]} to resume." : "Desktop controls resumed.", ToolTipIcon.Info);
        report = 0;
    }
    // Keep UI Automation off the input thread. A missed deadline still sends the
    // click, but never guesses that a text cursor alone means a writable field.
    sealed class ClickProbe(nint window, Point point)
    {
        public readonly nint Window = window;
        public readonly Point At = point;
        public readonly long Deadline = Environment.TickCount64 + 55;
        public readonly Task<int[]?> Target = Task.Run(() => EditableAt(point, false));
        public FieldFocus? Released;
        public bool Sent, Down, Up;
    }
    ClickProbe? pending;
    void ObserveMouse(int msg, MouseData evt)
    {
        if (evt.extra == PadMarker && (evt.flags & 1) != 0)
        {
            if (pending is { Sent: true } c && c.At == evt.pt)
            {
                if (msg == 0x201) c.Down = true;
                if (msg == 0x202 && c.Down) c.Up = true;
            }
            return;
        }
        // Any other mouse button or wheel event breaks the sequence, even if
        // the controller hasn't released its own button yet.
        pending = null; boardRequest.Reset();
        if ((msg is 0x201 or 0x204 or 0x207 or 0x20b) && board.Visible && !board.Bounds.Contains(evt.pt))
            BeginInvoke(() => board.Hide());
    }
    static int[]? EditableAt(Point at, bool requireFocus)
    {
        try
        {
            var element = AutomationElement.FromPoint(new System.Windows.Point(at.X, at.Y));
            if (element == null) return null;
            var info = element.Current;
            if (!info.IsEnabled || !info.BoundingRectangle.Contains(at.X, at.Y)) return null;
            if (info.ControlType != ControlType.Edit && info.ControlType != ControlType.Document &&
               info.ControlType != ControlType.ComboBox && !info.IsPassword) return null;
            if (element.TryGetCurrentPattern(ValuePattern.Pattern, out var pattern))
            {
                if (((ValuePattern)pattern).Current.IsReadOnly) return null;
            }
            else if (!info.IsPassword) return null;
            if (requireFocus && (!info.HasKeyboardFocus || !Automation.Compare(element, AutomationElement.FocusedElement))) return null;
            return element.GetRuntimeId();
        }
        catch { return null; }
    }
    static bool SameWindow(nint window, Point at) => window != 0 && window == Native.GetForegroundWindow()
     && Cursor.Position == at && GetAncestor(WindowFromPoint(at), 2) == window;
    readonly record struct FieldFocus(nint Focus, nint Caret, RECT Rect, uint Input);
    static FieldFocus? FocusStamp()
    {
        GuiInfo gui = new() { size = Marshal.SizeOf<GuiInfo>() };
        LastInput last = new() { size = Marshal.SizeOf<LastInput>() };
        if (!GetGUIThreadInfo(0, ref gui) || gui.focus == 0 || !GetLastInputInfo(ref last)) return null;
        return new(gui.focus, gui.caret, gui.rect, last.time);
    }
    void LeftDown() { Native.mouse_event(2, 0, 0, 0, PadMarker); left = true; }
    void ControllerClick(bool pressed, bool held)
    {
        if (pressed && !left)
        {
            var at = Cursor.Position;
            pending = hook != 0 && settings.B("auto", true) && SameWindow(lastWindow, at) ? new ClickProbe(lastWindow, at) : null;
            if (pending == null) LeftDown();
        }
        if (pending is { Sent: false } c)
        {
            bool stationary = SameWindow(c.Window, c.At);
            if (stationary && held && !c.Target.IsCompleted && Environment.TickCount64 < c.Deadline) return;
            if (!stationary || !c.Target.IsCompletedSuccessfully || c.Target.Result is not { Length: > 0 }) pending = null;
            c.Sent = true;
            LeftDown();
        }
        if (!held && left)
        {
            Native.mouse_event(4, 0, 0, 0, PadMarker); left = false;
            if (pending != null) AfterControllerClick(pending);
        }
    }
    async void AfterControllerClick(ClickProbe c)
    {
        bool Valid() => !IsDisposed && pending == c && c.Up && (!paused || picker) && !game && !hub && settings.B("auto", true) && SameWindow(c.Window, c.At);
        try
        {
            // Capture focus at release. An intervening key, caret move or focus
            // change must invalidate the click even if the pointer never moved.
            if (FocusStamp() is not { } focus) return;
            c.Released = focus;
            await Task.Delay(120);
            if (!Valid() || focus != FocusStamp()) return;
            var id = await Task.Run(() => EditableAt(c.At, true)).WaitAsync(TimeSpan.FromMilliseconds(650));
            if (id != null && id.SequenceEqual(c.Target.Result!) && Valid() && focus == FocusStamp())
                board.Present(c.Window, c.At, SizeOfBoard);
        }
        catch (TimeoutException) { }
        finally { if (pending == c) pending = null; }
    }
    void ShowBoard()
    {
        if ((paused && !picker) || game) return;
        pending = null; var h = Native.GetForegroundWindow();
        var area = Screen.FromHandle(h).WorkingArea;
        board.Present(h, new Point(area.Left + area.Width / 2, area.Top + 100), SizeOfBoard);
    }
    void Release()
    {
        if (tvEnter) { Native.Key(13, false); tvEnter = false; }
        pending = null;
        if (left) Native.mouse_event(4, 0, 0, 0, PadMarker); if (right) Native.mouse_event(16, 0, 0, 0, 0); left = right = false;
    }
    void ResetInput()
    {
        popupMoved = tvPointer = false; Release(); rearm = true; block = navHeld = previous = 0; pad.Edges(0);
        menuKey = viewKey = false; chord = repeat = 0; pointer = default;
    }
    void Detect(IntPtr win)
    {
        var mode = MediaKeys.Scheme(win);
        int pid = Native.Pid(win);
        bool changed = win != lastWindow || pid != lastPid, wasPicker = picker;
        if (changed)
        {
            motionRefused = false;
            moveFailedUntil = 0;
            if (hub) boardRequest.Reset();
            // A new foreground must never inherit a drag, delayed click or menu release.
            if (mouseControl || popupRoute != PopupRoute.None || left || right || pending != null || menuKey || viewKey || tvEnter ||
               lastWindow != 0 && Native.Pid(lastWindow) != lastPid) ResetInput();
        }
        if (mode != mediaScheme) { ResetInput(); mediaScheme = mode; report = 0; }
        lastWindow = win; lastPid = pid; current = "";
        if (mode == null && pid != 0) try { using var p = Process.GetProcessById(pid); current = p.ProcessName.ToLowerInvariant(); } catch { }
        hub = current == "vibehub"; picker = false;
        if (hub)
        {
            var cls = new StringBuilder(256); GetClassName(win, cls, cls.Capacity);
            bool dialog = cls.ToString() == "#32770";
            var owner = GetWindow(win, 4);
            bool modal = owner != 0 && Native.Pid(owner) == Native.Pid(win) && !IsWindowEnabled(owner);
            picker = PickerControls.Active(hub, dialog, modal, Native.Pid(win));
            if (dialog || picker) hub = false;
        }
        if (picker != wasPicker || picker && changed)
        {
            boardRequest.Reset(); board.Hide(); ResetInput();
        }
        protection = picker ? null : WindowProtection(win);
        var popup = PopupOverFullscreen(win, protection);
        bool guarded = protection == PadRoute.Game || !mouseControl && (protection != null || popup == PopupRoute.Protected);
        if (guarded != game || popup != popupRoute)
        {
            game = guarded; popupRoute = popup; board.Hide(); ResetInput(); UpdateTray(); report = 0;
        }
    }
    bool ListedGame() => emulators.Any(s => current.StartsWith(s, StringComparison.OrdinalIgnoreCase));
    PadRoute? WindowProtection(IntPtr win)
    {
        if (hub || current is "vibepad" or "explorer" or "searchhost" or "startmenuexperiencehost" or "") return null;
        if (!settings.B("guard", true) && !mouseControl) return null;
        bool dolphin = DolphinWindows.IsDolphin(current);
        bool tracked = Env.Active("Playing" + Native.Pid(win));
        bool guarded = tracked || ListedGame();
        if (guarded && !dolphin) return PadRoute.Game;
        bool fullscreen = false;
        if ((dolphin || settings.B("fullscreen", true)) && !Native.IsZoomed(win) && GetWindowRect(win, out var r))
        {
            var b = Screen.FromHandle(win).Bounds;
            fullscreen = r.l == b.Left && r.r == b.Right && r.t == b.Top && r.b == b.Bottom;
        }
        if (dolphin)
        {
            var caption = new StringBuilder(256);
            GetWindowText(win, caption, caption.Capacity);
            var owner = GetWindow(win, 4); // GW_OWNER
            bool modal = owner != IntPtr.Zero && Native.Pid(owner) == Native.Pid(win) && !IsWindowEnabled(owner);
            const int windowStyle = -16; // GWL_STYLE
            return DolphinWindows.Desktop(caption.ToString(), modal, tracked, fullscreen, GetWindowLongW(win, windowStyle)) ? null : PadRoute.Game;
        }
        return fullscreen ? PadRoute.Fullscreen : null;
    }
    bool rearm = true;
    object? lastStatus;
    bool heldForGame, pointerOnly;
    void Step()
    {
        var now = Environment.TickCount64; var dt = Math.Clamp(now - lastTime, 1, 50) / 1000d; lastTime = now;
        if (resumed)
        {
            resumed = false; pad.Rescan(true); nextPower = 0;
            boardRequest.Reset(); board.Hide(); ResetInput(); checkAt = report = 0;
        }
        var fg = Native.GetForegroundWindow();
        bool useMouse = guideMouse.Active;
        if (useMouse != mouseControl)
        {
            mouseControl = useMouse; boardRequest.Reset(); board.Hide(); ResetInput(); UpdateTray(); checkAt = report = 0;
        }
        if (fg != lastWindow || now > checkAt || Native.Pid(fg) != lastPid)
        {
            Detect(fg);
            bool missing = fg == 0 || Native.Pid(fg) == 0 || !Native.IsIconic(fg) && (!IsWindowVisible(fg) || Cloaked(fg));
            if (missing != unavailable) { unavailable = missing; board.Hide(); ResetInput(); }
            checkAt = now + (missing || popupRoute != PopupRoute.None || DolphinWindows.IsDolphin(current) ? 100 : mediaScheme != null || current is "chrome" or "msedge" ? 250 : 1200);
        }
        if (pending?.Released is { } focus && focus != FocusStamp()) pending = null;
        if (board.Visible && fg == board.Handle) { Native.SetForegroundWindow(board.Target); return; }
        if ((board.Visible && fg != board.Target) || ((board.Visible || pending != null) && (Native.GetAsyncKeyState(27) & 0x8000) != 0))
        {
            pending = null; boardRequest.Reset(); board.Hide();
        }
        bool connected = pad.Read(out var p);
        tick.Interval = connected ? 10 : 65;
        board.SetFamily(pad.Family);
        if (pad.Changed)
        {
            UpdateTray(); ResetInput(); report = 0;
            if (!connected) { boardRequest.Reset(); board.Hide(); }
        }

        if (pad.Changed || now >= nextPower) PowerStep(connected, now);
        if (ready && Visible && WindowState != FormWindowState.Minimized && (now > report || p.Keys != previous))
        {
            var status = new { status = true, connected, paused, game, mouseControl, route = InputRoute().ToString(), media = mediaScheme != null, family = pad.Family, detected = pad.Detected, device = pad.DeviceName, typing = board.Visible, battery = powerLevel, slot = pad.index + 1, buttons = p.Keys, x = p.lx / 32768d, y = p.ly / 32768d, rx = p.rx / 32768d, ry = p.ry / 32768d };
            // Compare all fields. Open, save and reconnect still force a complete report.
            if (report == 0 || !status.Equals(lastStatus)) { Send(status); lastStatus = status; }
            report = now + 280;
        }
        var keys = p.Keys; int rising = keys & ~previous; previous = keys;
        if (!picker || guideActive || guideVisible.Active)
        {
            bool before = guideActive;
            bool handled = GuideStep(connected, p, rising, now);
            // Guide can leave the same HWND in front. Recheck its bounds on return.
            if (guideActive != before) { checkAt = 0; popupMoved = false; return; }
            if (handled) return;
        }
        if (mediaScheme != null && guideVisible.Active) { ResetInput(); return; }
        // A topmost video can briefly become foreground when it moves. Suppress
        // all desktop and media actions, including repeated LT/RT volume events.
        // Read the reservation every tick, even if the foreground HWND is unchanged.
        bool reserved = !picker && !game && !hub && MediaKeys.GameOwnsPad(fg);
        bool hidden = (hub || mediaScheme != null) && Native.IsIconic(fg);
        if (reserved != heldForGame || hidden != pointerOnly) { heldForGame = reserved; pointerOnly = hidden; board.Hide(); ResetInput(); }
        if (reserved || unavailable) return;
        if (!connected) return;
        if (rearm) { rearm = picker ? p.Keys != 0 : !pad.Neutral(p); return; }
        if (picker)
        {
            if (board.Visible) BoardStep(p, rising);
            else PickerStep(fg, p, rising, dt);
            return;
        }
        if ((keys & 48) == 48)
        {
            if (chord == 0) { chord = now; Release(); }
            if (now - chord > 520 && now > toggleAt) { Pause(); toggleAt = now + 1500; chord = long.MaxValue / 2; }
            menuKey = viewKey = false; block = 48; return;
        }
        else chord = 0;
        if (pointerOnly || mouseControl || popupRoute == PopupRoute.Pointer || PriorityPointer)
        {
            if (!paused && !game) DesktopPointer(fg, p, rising, dt);
            return;
        }
        // Both stick clicks are gameplay input. Leave them to the game.
        if ((keys & 192) == 192 && !game && !Env.Active("Playing" + Native.Pid(fg)))
        {
            if ((block & 192) == 0) { Release(); board.Hide(); if (mediaScheme != null) MediaRequest("MediaStop"); else Env.Companion("Hub"); }
            block = 192; return;
        }
        if ((block & keys) != 0) return; block = 0;
        if (paused || game) return;
        if (board.Visible) { BoardStep(p, rising); return; }
        if (hub) { menuKey = viewKey = false; Release(); pad.Edges(keys); return; }
        if ((rising & 16384) != 0) { Release(); ShowBoard(); return; }
        pointerRoute = true; var motion = pointer.Read(p, dt, settings, mediaScheme != null);
        if (motion.x != 0 || motion.y != 0) { var c = Cursor.Position; MoveFromStick(c.X + motion.x, c.Y + motion.y); }
        if (motionRefused) return;
        if (motion.wheel != 0) Native.mouse_event(2048, 0, 0, 120 * motion.wheel, 0);
        if (mediaScheme == "Grayjay")
        {
            if (!MediaKeys.CanRouteMedia(fg, Native.GetForegroundWindow())) { ResetInput(); return; }
            if (motion.x != 0 || motion.y != 0 || motion.wheel != 0) tvPointer = true;
            if ((keys & 15) != 0) tvPointer = false;
            // Preserve the A hold for Grayjay's section editor. Release on focus
            // loss, disconnect, board, Guide and game handoff as well as button up.
            if (tvEnter && ((keys & 4096) == 0 || tvPointer)) { Native.Key(13, false); tvEnter = false; }
            if (!tvPointer && (rising & 4096) != 0) { Native.Key(13, true); tvEnter = true; }
        }
        int click = mediaScheme == null ? 4096 | 131072 : mediaScheme == "Grayjay" && !tvPointer ? 0 : 4096;
        if ((rising & ~click) != 0) pending = null;
        ControllerClick((rising & click) != 0, (keys & click) != 0);
        if (mediaScheme != null)
        {
            if (!MediaKeys.CanRouteMedia(fg, Native.GetForegroundWindow())) { ResetInput(); return; }
            var presses = pad.Edges(keys, 15 | 768 | 196608);
            if ((rising & 16) != 0) menuKey = true;
            if (menuKey && (keys & 16) == 0) { menuKey = false; MediaRequest("MediaMenu"); return; }
            if ((rising & 32) != 0) viewKey = true;
            if (viewKey && (keys & 32) == 0) { viewKey = false; Native.Tap(mediaScheme == "Grayjay" ? 119 : 13); }
            if ((rising & 8192) != 0) MediaKeys.Send(mediaScheme, "back");
            if ((rising & 32768) != 0) MediaKeys.Send(mediaScheme, "play");
            if ((presses & 256) != 0) MediaKeys.Send(mediaScheme, "prev");
            if ((presses & 512) != 0) MediaKeys.Send(mediaScheme, "next");
            if ((presses & 65536) != 0) MediaKeys.Send(mediaScheme, "down");
            if ((presses & 131072) != 0) MediaKeys.Send(mediaScheme, "up");
            if ((presses & 1) != 0) Native.Tap(38); if ((presses & 2) != 0) Native.Tap(40);
            if ((presses & 4) != 0) Native.Tap(37); if ((presses & 8) != 0) Native.Tap(39);
            return;
        }
        if ((rising & 8192) != 0 && !right) { Native.mouse_event(8, 0, 0, 0, 0); right = true; }
        if ((keys & 8192) == 0 && right) { Native.mouse_event(16, 0, 0, 0, 0); right = false; }
        if ((rising & 32768) != 0) Native.Tap(91);
        var action = pad.Edges(keys, 15 | 256 | 512);
        if ((action & 1) != 0) Native.Tap(38); if ((action & 2) != 0) Native.Tap(40); if ((action & 4) != 0) Native.Tap(37); if ((action & 8) != 0) Native.Tap(39);
        if ((action & 256) != 0) Native.Tap(9, 16); if ((action & 512) != 0) Native.Tap(9);
        if ((rising & 16) != 0) menuKey = true; if ((rising & 32) != 0) viewKey = true;
        if (menuKey && (keys & 16) == 0) { menuKey = false; Native.Tap(13); }
        if (viewKey && (keys & 32) == 0) { viewKey = false; Native.Tap(9, 18); }
    }
    void BoardStep(PadState p, int rising)
    {
        // Delay Menu's Enter until release in case View joins it for Pause.
        if ((rising & 16) != 0) menuKey = true;
        int input = lastEdges(p.Nav & ~16);
        if (menuKey && (p.Keys & 16) == 0) { menuKey = false; input |= 16; }
        board.Input(input);
    }
    void PickerStep(nint win, PadState p, int rising, double dt)
    {
        if (Native.GetForegroundWindow() != win) { Release(); return; }
        pointerRoute = true;
        // Use physical buttons, not Nav, so the stick never sends arrow keys.
        int edges = pad.Edges(p.Keys, 15 | 256 | 512);
        var (key, modifier) = PickerControls.Binding(edges);
        if (key != 0)
        {
            Release();
            if (modifier == 0) Native.Tap(key); else Native.Tap(key, modifier);
            return;
        }
        if ((rising & 16384) != 0) { Release(); ShowBoard(); return; }
        var (x, y, wheel) = pointer.Read(p, dt, settings, false);
        bool click = (rising & PickerControls.Click) != 0;
        if (x == 0 && y == 0 && wheel == 0 && !click && !left && pending == null) return;
        if (!GetWindowRect(win, out var r) || r.r <= r.l || r.b <= r.t) { Release(); return; }
        var bounds = Rectangle.FromLTRB(r.l, r.t, r.r, r.b);
        var at = Cursor.Position;
        var next = PickerControls.Move(bounds, at, x, y);
        // A controller click outside the dialog only brings the pointer back.
        if (!bounds.Contains(at)) { Release(); click = false; }
        if (at != next && (x != 0 || y != 0 || wheel != 0 || (rising & PickerControls.Click) != 0))
            MoveFromStick(next.X, next.Y);
        if (motionRefused || !SameWindow(win, next)) { Release(); return; }
        if (wheel != 0) { pending = null; Native.mouse_event(2048, 0, 0, 120 * wheel, 0); }
        ControllerClick(click, (p.Keys & PickerControls.Click) != 0);
    }
    void MediaRequest(string name)
    {
        foreach (var proc in Process.GetProcessesByName("VibeHub")) using (proc) try
            {
                if (proc.MainModule?.FileName == Path.Combine(Env.Root, "VibeHub.exe")) Native.AllowSetForegroundWindow(proc.Id);
            }
            catch { }
        Env.Signal(name);
    }
    bool menuKey, viewKey; int navHeld; long repeat;
    int lastEdges(int k)
    {
        var now = Environment.TickCount64; var v = k & ~navHeld;
        if (navHeld != k) repeat = now + 420; else if (now > repeat) { v |= k & (15 | 16384 | 4096); repeat = now + 90; }
        navHeld = k; return v;
    }
    protected override Task<object?> Request(string op, JsonNode data)
    {
        object? result = null;
        switch (op)
        {
            case "init": result = new { version = Env.Version, settings, startup = Env.Startup(kind), guideKey, gameBar = GuideButtonSetting.State(), pauseGames = GuideButtonSetting.PauseGames }; report = 0; break;
            case "pauseGames": result = GuideButtonSetting.SavePause(data.B("enabled")); break;
            case "pauseGamesState": result = GuideButtonSetting.PauseGames; break;
            case "gameBarState": result = GuideButtonSetting.State(); break;
            case "buttons": result = GuideButtonSetting.Buttons(); break;
            case "guideLogo": result = GuideButtonSetting.SetLogo(data.B("enabled")); settings["guideLogo"] = (bool)result; break;
            case "gameBar": result = GuideButtonSetting.Change(data.S("mode")); break;
            case "gameBarSettings": GuideButtonSetting.Open(); break;
            case "openUpdates": OpenUpdates(); break;
            case "guide": ToggleGuide(); break;
            case "testGuide": testingGuide = Environment.TickCount64 + 10000; break;
            case "save": settings = GuideButtonSetting.SaveControls(data["v"]!, data.B("reset") ? true : null); pad.Preference(settings); board.SetFamily(pad.Family); pending = null; report = nextPower = 0; Detect(Native.GetForegroundWindow()); break;

            case "board": ShowBoard(); break;
            case "pause": Pause(); break;
            case "hide": Hide(); break;
            case "exit": exit = true; Close(); break;
        }
        return Task.FromResult(result);
    }
}

partial class PadWindow
{
    readonly GuidePower powerChannel = new();
    void OpenUpdates()
    {
        string path = Path.Combine(Env.Root, "VibeHub.exe");
        try
        {
            if (File.Exists(path)) { Env.Start(path, "--updates"); return; }
        }
        catch (Exception e) { Env.Log(e); }
        tray.ShowBalloonTip(4000, "Update unavailable", "Open VibeHub to check for updates.", ToolTipIcon.Warning);
    }

    readonly BatteryAlerts batteryAlerts = new();
    PowerToast? powerToast;
    long nextPower;
    int powerGeneration;
    string powerLevel = "";
    async void PowerStep(bool connected, long now)
    {
        int generation = ++powerGeneration;
        nextPower = now + 15000;
        try
        {
            string device = pad.PowerKey;
            string level = connected ? pad.Battery : "";
            if (connected && level == "") level = "Unknown";
            if (!connected || pad.Changed || powerLevel == "")
            {
                powerToast?.Hide(); powerLevel = level; powerChannel.Publish(level);
            }
            if (connected && pad.SingleDevice)
            {
                // Keep Windows device discovery off the input thread. Ignore a late
                // result after any disconnect, device change or newer power request.
                var percent = await Task.Run(BluetoothPower.Read);
                if (IsDisposed || Disposing || generation != powerGeneration || device != pad.PowerKey) return;
                if (percent != null && pad.SingleDevice) level = percent.Value + "%";
            }
            powerLevel = level;
            powerChannel.Publish(powerLevel);
            bool enabled = settings.B("batteryAlerts", true);
            if (!enabled || BatteryAlerts.Band(level) is not ("Low" or "Empty")) powerToast?.Hide();
            if (!batteryAlerts.Notify(device, powerLevel, enabled, now)) return;
            powerToast ??= new PowerToast();
            UpdateNotice.Hide();
            powerToast.Warn(Screen.FromHandle(Native.GetForegroundWindow()).WorkingArea, powerLevel, pad.Detected);
        }
        catch (Exception e) { Env.Log(e); nextPower = now + 60000; }
    }
}
