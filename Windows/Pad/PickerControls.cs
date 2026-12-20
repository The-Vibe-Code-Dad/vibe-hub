// Native pickers are part of Hub, even with desktop mouse controls paused.
// Never clip the system cursor. Only controller motion uses these bounds.
static class PickerControls
{
    public const int Click = 4096 | 131072;
    public static bool Active(bool hub, bool dialogClass, bool modalOwner, int pid) =>
     hub && (dialogClass || modalOwner) && Env.Active("FilePicker." + pid);
    public static Point Move(Rectangle bounds, Point at, int x, int y)
    {
        if (!bounds.Contains(at)) at = new(bounds.Left + bounds.Width / 2, bounds.Top + bounds.Height / 2);
        return new(Math.Clamp(at.X + x, bounds.Left, bounds.Right - 1),
                   Math.Clamp(at.Y + y, bounds.Top, bounds.Bottom - 1));
    }
    public static (int key, int modifier) Binding(int edges)
    {
        if ((edges & 8192) != 0) return (27, 0);       // cancel
        if ((edges & 32768) != 0) return (38, 18);    // parent folder
        if ((edges & 16) != 0) return (13, 0);        // open focused item
        if ((edges & 256) != 0) return (9, 16);
        if ((edges & 512) != 0) return (9, 0);
        if ((edges & 1) != 0) return (38, 0);
        if ((edges & 2) != 0) return (40, 0);
        if ((edges & 4) != 0) return (37, 0);
        if ((edges & 8) != 0) return (39, 0);
        return default;
    }
}

// Preserve sub-pixel movement between timer ticks and reset it on handoff.
struct PointerMotion
{
    double dx, dy, scroll;
    public (int x, int y, int wheel) Read(PadState p, double dt, JsonNode settings, bool media)
    {
        double dead = (settings["dead"]?.GetValue<double>() ?? 21) * .01;
        double Axis(short v)
        {
            double value = Math.Clamp((Math.Abs((double)v) / 32768 - dead) / (1 - dead), 0, 1);
            return Math.Sign(v) * Math.Pow(value, 1.65);
        }
        double speed = (settings["speed"]?.GetValue<int>() ?? 1150) * dt * (p.lt > 60 && !media ? .28 : 1);
        dx += speed * Axis(p.lx); dy -= speed * Axis(p.ly);
        scroll += Axis(p.ry) * dt * (settings["scroll"]?.GetValue<int>() ?? 14);
        int x = (int)dx, y = (int)dy, wheel = (int)scroll;
        dx -= x; dy -= y; scroll -= wheel;
        return (x, y, wheel);
    }
}
