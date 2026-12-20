using System.Drawing.Drawing2D;
class Board : Form
{
    readonly EventWaitHandle open = new(false, EventResetMode.ManualReset, Env.Name("Board"));
    string family = "generic";
    public void SetFamily(string value) { if (family != value) { family = value; Invalidate(); } }
    public IntPtr Target;
    readonly string[][] rows = [
     ["1", "2", "3", "4", "5", "6", "7", "8", "9", "0", "-", "=", "Back"],
        ["Tab", "q", "w", "e", "r", "t", "y", "u", "i", "o", "p", "[", "]"],
        ["Caps", "a", "s", "d", "f", "g", "h", "j", "k", "l", ";", "'", "Enter"],
        ["Shift", "z", "x", "c", "v", "b", "n", "m", ",", ".", "/", "\\", "↑"],
        ["Ctrl", "@", "~", "Space", "←", "↓", "→", "Done"]];
    readonly string plain = "1234567890-=[];',./\\~", shifted = "!@#$%^&*()_+{}:\"<>?|" + '\u0060';
    readonly Dictionary<string, int> specials = new() { { "Tab", 9 }, { "Enter", 13 }, { "Space", 32 }, { "Back", 8 }, { "↑", 38 }, { "←", 37 }, { "↓", 40 }, { "→", 39 } };
    readonly List<(Rectangle rect, int r, int c)> boxes = new();
    bool caps, shift, ctrl; int row = 1, col = 1; Rectangle hide; float unit; bool high;
    protected override bool ShowWithoutActivation => true;
    protected override CreateParams CreateParams { get { var cp = base.CreateParams; cp.ExStyle |= 0x08000080; return cp; } }
    protected override void WndProc(ref Message m) { if (m.Msg == 0x21) { m.Result = 3; return; } base.WndProc(ref m); }
    public Board()
    {
        Text = "Vibe QWERTY"; ShowInTaskbar = false; TopMost = true; FormBorderStyle = FormBorderStyle.None;
        StartPosition = FormStartPosition.Manual; DoubleBuffered = true;
        BackColor = Color.FromArgb(17, 23, 32); Cursor = Cursors.Hand;
        VisibleChanged += (_, _) => { if (Visible) open.Set(); else { open.Reset(); shift = caps = ctrl = false; } };
        FormClosed += (_, _) => open.Dispose();
    }
    public void Present(IntPtr window, Point at, int size = 100)
    {
        if (window == 0 || window == Handle) return;
        Target = window; var screen = Screen.FromPoint(at).WorkingArea;
        int w = Math.Min(screen.Width - 20, Math.Min((int)(screen.Height * 1.3), Math.Clamp((int)(screen.Width * .6), 810, 1340) * size / 100));
        int h = (int)(w * .382); high = at.Y > screen.Bottom - h - 32;
        Bounds = new Rectangle(screen.X + (screen.Width - w) / 2, high ? screen.Y + 10 : screen.Bottom - h - 10, w, h);
        row = 1; col = 1; LayoutKeys(); if (!Visible) Show(); Invalidate();
    }
    static GraphicsPath Round(Rectangle r, int k)
    {
        var p = new GraphicsPath(); p.AddArc(r.X, r.Y, k, k, 180, 90); p.AddArc(r.Right - k, r.Y, k, k, 270, 90);
        p.AddArc(r.Right - k, r.Bottom - k, k, k, 0, 90); p.AddArc(r.X, r.Bottom - k, k, k, 90, 90); p.CloseFigure(); return p;
    }
    void LayoutKeys()
    {
        boxes.Clear(); unit = Width / 1000f;
        using var path = Round(ClientRectangle, (int)(34 * unit)); var prior = Region; Region = new Region(path); prior?.Dispose();
        int gap = Math.Max(3, (int)(6 * unit)), head = (int)(86 * unit), bh = (Height - head - 2 * gap) / 5;
        hide = new Rectangle((int)(864 * unit), 2, (int)(130 * unit), (int)(37 * unit));
        for (int i = 0; i < rows.Length; i++)
        {
            float[] weights = rows[i].Select(s => s == "Space" ? 6f : s.Length > 1 ? 1.48f : 1f).ToArray();
            float part = (Width - 3 * gap) / weights.Sum(), x = gap * 2;
            for (int j = 0; j < weights.Length; j++)
            {
                boxes.Add((new Rectangle((int)x, head + i * bh, (int)(weights[j] * part) - gap, bh - gap), i, j)); x += weights[j] * part;
            }
        }
    }
    string Label(string key)
    {
        if (key.Length != 1 || specials.ContainsKey(key)) return key;
        if (char.IsLetter(key[0])) return shift ^ caps ? key.ToUpperInvariant() : key;
        int i = plain.IndexOf(key); return shift && i >= 0 ? shifted[i].ToString() : key;
    }
    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics; g.SmoothingMode = SmoothingMode.AntiAlias;
        using var sm = new Font("Segoe UI", 14 * unit, FontStyle.Bold, GraphicsUnit.Pixel);
        using var lg = new Font("Segoe UI", 22 * unit, FontStyle.Regular, GraphicsUnit.Pixel);
        using var hint = new Font("Segoe UI", 15 * unit, FontStyle.Regular, GraphicsUnit.Pixel);
        using var glyph = new Font("Segoe UI Symbol", 15 * unit, FontStyle.Regular, GraphicsUnit.Pixel);
        using var dim = new SolidBrush(Color.FromArgb(168, 183, 200));
        using var normal = new SolidBrush(Color.FromArgb(47, 57, 71));
        using var fn = new SolidBrush(Color.FromArgb(37, 46, 59));
        using var accent = new SolidBrush(Color.FromArgb(116, 239, 206));
        using var mid = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center };
        var keys = PadLayout.Labels(family);
        string name = family switch { "ps" => "PlayStation", "switch" => "Nintendo Switch", "xbox" => "Xbox", _ => "Gamepad" };
        g.DrawString("VIBE     /     QWERTY", sm, accent, 16 * unit, 10 * unit);
        g.DrawString(name + "    ·    D-pad to move", hint, dim, 195 * unit, 9 * unit);
        g.DrawString(caps ? "Caps on" : "Caps off", sm, caps ? accent : dim, 730 * unit, 10 * unit);
        g.DrawString(keys[1] + "    Hide", glyph, Brushes.White, hide, mid);
        string[] actions = ["Type", "Backspace", "Space", "Shift", "Caps", "Enter"];
        int[] labels = [0, 2, 3, 4, 6, 5];
        for (int i = 0; i < actions.Length; i++)
        {
            float x = 16 + i * 162;
            var r = new Rectangle((int)(x * unit), (int)(43 * unit), (int)(43 * unit), (int)(29 * unit));
            using var cap = Round(r, Math.Max(3, (int)(14 * unit)));
            g.FillPath(i == 4 && caps || i == 3 && shift ? accent : normal, cap);
            g.DrawString(keys[labels[i]], glyph, i == 4 && caps || i == 3 && shift ? Brushes.Black : Brushes.White, r, mid);
            g.DrawString(actions[i], hint, dim, (x + 49) * unit, 48 * unit);
        }
        foreach (var (rect, r, c) in boxes)
        {
            string k = rows[r][c]; bool sel = row == r && col == c;
            bool on = k == "Shift" && shift || k == "Caps" && caps || k == "Ctrl" && ctrl;
            using var p = Round(rect, (int)(13 * unit));
            g.FillPath(sel ? accent : on ? Brushes.Teal : k.Length > 1 ? fn : normal, p);
            g.DrawString(Label(k), k.Length > 1 ? sm : lg, sel ? Brushes.Black : Brushes.White, rect, mid);
        }
    }
    protected override void OnMouseMove(MouseEventArgs e) { foreach (var b in boxes) if (b.rect.Contains(e.Location)) { row = b.r; col = b.c; Invalidate(); return; } }
    protected override void OnMouseDown(MouseEventArgs e)
    {
        if (hide.Contains(e.Location)) { Hide(); return; }
        foreach (var b in boxes) if (b.rect.Contains(e.Location)) { row = b.r; col = b.c; Press(rows[row][col]); return; }
    }
    [StructLayout(LayoutKind.Explicit, Size = 40)]
    struct UniInput
    {
        [FieldOffset(0)] public uint type; [FieldOffset(10)] public ushort code; [FieldOffset(12)] public uint flags;
    }
    [DllImport("user32")] static extern uint SendInput(uint n, UniInput[] input, int size);
    void Press(string key)
    {
        if (!Visible) return; // A click can still be queued as Pause hides the board.
        if (Target != Native.GetForegroundWindow() || key == "Done") { Hide(); return; }
        switch (key)
        {
            case "Caps": caps = !caps; break;
            case "Shift": shift = !shift; break;
            case "Ctrl": ctrl = !ctrl; break;
            default:
                if (specials.TryGetValue(key, out var vk))
                {
                    if (ctrl) Native.Tap(vk, 17); else if (shift && key != "Space") Native.Tap(vk, 16); else Native.Tap(vk);
                    if (key is "Enter" or "Tab") Hide();
                }
                else if (ctrl && char.IsLetterOrDigit(key[0])) Native.Tap(char.ToUpperInvariant(key[0]), 17);
                else { var ch = Label(key)[0]; SendInput(2, [new() { type = 1, code = ch, flags = 4 }, new() { type = 1, code = ch, flags = 6 }], 40); }
                shift = ctrl = false; break;
        }
        Invalidate();
    }
    public void Input(int bits)
    {
        if (bits == 0) return;
        if ((bits & 3) != 0)
        {
            var from = boxes.First(b => b.r == row && b.c == col).rect;
            row = (row + rows.Length + ((bits & 1) != 0 ? -1 : 1)) % rows.Length;
            col = boxes.Where(b => b.r == row).MinBy(b => Math.Abs(b.rect.Left + b.rect.Width / 2 - from.Left - from.Width / 2)).c;
        }
        if ((bits & 12) != 0) col = (col + rows[row].Length + ((bits & 4) != 0 ? -1 : 1)) % rows[row].Length;
        var key = PadLayout.Keyboard(bits);
        if (key != null) Press(key == "Select" ? rows[row][col] : key);
        Invalidate();
    }
}
