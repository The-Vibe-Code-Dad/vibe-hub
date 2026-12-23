// Use the controller's native bands. Do not infer a percentage or
// interpret a missing report as an empty battery.
sealed class BatteryAlerts
{
    readonly Dictionary<string, int> warned = [];
    long quietUntil;
    int lastSeverity;
    public static string Band(string level) => GuidePower.Percent(level) switch
    {
        null => level,
        <= 10 => "Empty",
        <= 20 => "Low",
        <= 25 => "Medium",
        _ => "Full"
    };
    public bool Notify(string device, string level, bool enabled, long now)
    {
        if (device == "") return false;
        if (GuidePower.Percent(level) is > 20 and <= 25) return false;
        level = Band(level);
        if (level is "USB" or "Medium" or "Full") { warned.Remove(device); return false; }
        int severity = level switch { "Low" => 1, "Empty" => 2, _ => 0 };
        if (!enabled || severity <= warned.GetValueOrDefault(device)) return false;
        // A reconnect can give the same pad a new SDL ID.
        if (now < quietUntil && severity <= lastSeverity) return false;
        if (warned.Count >= 64) warned.Clear();
        warned[device] = lastSeverity = severity;
        quietUntil = now + 300000;
        return true;
    }
}

// No WebView, focus transfer, audio, input handlers or modal message loop.
sealed class PowerToast : Form
{
    readonly Timer dismiss = new() { Interval = 4000 };
    bool critical, update;
    string detail = "";
    public PowerToast()
    {
        ShowInTaskbar = false; TopMost = true; StartPosition = FormStartPosition.Manual;
        FormBorderStyle = FormBorderStyle.None; AutoScaleMode = AutoScaleMode.None;
        BackColor = Color.FromArgb(24, 25, 39); DoubleBuffered = true; Opacity = .97;
        dismiss.Tick += (_, _) => { dismiss.Stop(); Hide(); };
    }
    protected override bool ShowWithoutActivation => true;
    protected override CreateParams CreateParams
    {
        get
        {
            var cp = base.CreateParams;
            cp.ExStyle |= 0x08000000 | 0x00080000 | 0x80 | 0x20; // NOACTIVATE, LAYERED, TOOLWINDOW, TRANSPARENT
            return cp;
        }
    }
    protected override void WndProc(ref Message m)
    {
        if (m.Msg == 0x84) { m.Result = -1; return; } // HTTRANSPARENT
        if (m.Msg == 0x21) { m.Result = 3; return; }  // MA_NOACTIVATE
        base.WndProc(ref m);
    }
    public void Warn(Rectangle area, string level, string family)
    {
        update = false; critical = BatteryAlerts.Band(level) == "Empty";
        var model = family switch { "xbox" => "Xbox", "ps" => "PlayStation", "switch" => "Switch", _ => "" };
        var source = GuidePower.Percent(level) != null ? level : model;
        detail = (source == "" ? "" : source + "  ·  ") + (critical ? "Connect power now" : "Connect power soon");
        Present(area);
    }
    public void NotifyUpdate(Rectangle area, string version)
    {
        update = true; critical = false;
        detail = $"VibeHub & Pad  ·  v{version}";
        Present(area);
    }
    void Present(Rectangle area)
    {
        dismiss.Stop();
        float scale = Math.Clamp(area.Height / 960f, 1f, 2.8f);
        int w = (int)(320 * scale), h = (int)(72 * scale);
        Bounds = new Rectangle(area.Left + (area.Width - w) / 2, area.Bottom - h - area.Height / 16, w, h);
        Invalidate(); if (!Visible) Show(); dismiss.Start();
    }
    protected override void OnPaint(PaintEventArgs e)
    {
        base.OnPaint(e);
        var g = e.Graphics;
        g.ScaleTransform(ClientSize.Width / 320f, ClientSize.Height / 72f);
        using var accent = new SolidBrush(critical ? Color.FromArgb(255, 140, 132) : Color.FromArgb(255, 181, 135));
        using var outline = new Pen(accent, 2);
        using var heading = new Font("Segoe UI", 17, FontStyle.Bold, GraphicsUnit.Pixel);
        using var label = new Font("Segoe UI", 14, FontStyle.Regular, GraphicsUnit.Pixel);
        using var muted = new SolidBrush(Color.FromArgb(207, 205, 225));
        g.FillRectangle(accent, 0, 0, 4, 72);
        if (update)
        {
            g.DrawLine(outline, 36, 21, 36, 39);
            g.DrawLines(outline, new Point[] { new(28, 32), new(36, 40), new(44, 32) });
            g.DrawLines(outline, new Point[] { new(23, 40), new(23, 47), new(49, 47), new(49, 40) });
        }
        else
        {
            g.DrawRectangle(outline, 21, 27, 29, 17);
            g.FillRectangle(accent, 53, 32, 3, 7);
            g.FillRectangle(accent, 24, 30, critical ? 3 : 7, 11);
        }
        string title = update ? "Update available" : critical ? "Controller battery critical" : "Controller battery low";
        g.DrawString(title, heading, Brushes.White, 68, 11);
        g.DrawString(detail, label, muted, 69, 38);
    }
    protected override void Dispose(bool disposing) { if (disposing) dismiss.Dispose(); base.Dispose(disposing); }
}
