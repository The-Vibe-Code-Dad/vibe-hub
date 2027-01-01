using System.IO.MemoryMappedFiles;

// Only cache names. An open handle would keep a dead owner's reservation alive.
readonly struct InputSignal(string key)
{
    readonly string name = Env.Name(key);
    public bool Active
    {
        get
        {
            try
            {
                if (!EventWaitHandle.TryOpenExisting(name, out var signal)) return false;
                using (signal) return signal.WaitOne(0);
            }
            catch { return false; }
        }
    }
}

static class OverlayPriority
{
    const string FileName = "overlay-priority.json";
    public const string Changed = "OverlayPriorityChanged";
    public const string Covered = "GuideCovered";
    public static bool Enabled => Env.Load(FileName) is not JsonObject settings ||
        settings["enabled"] is not JsonValue v || !v.TryGetValue<bool>(out var on) || on;
    public static void Save(bool enabled)
    {
        Env.Save(FileName, new { enabled });
        Env.Signal(Changed);
    }
}

// Both processes agree on a single recording of the active browser window.
// No browser URL, account data or arbitrary keystrokes cross this boundary.
static class MediaKeys
{
    public static readonly string[] Schemes = ["Standard", "Video", "System"];
    public static string Marker(IntPtr window, string scheme) => "Media." + window + "." + scheme;
    // A player can be selected while the game is still waking or being paused.
    // Pad must also stop during a Hub stall, before the independent watchdog resumes play.
    [ThreadStatic] static Reservation? lastReservation;
    sealed class Reservation(nint window)
    {
        public readonly nint Window = window;
        readonly InputSignal owns = new(Marker(window, "GameOwnsPad")),
            required = new(Marker(window, "PauseRequired")), paused = new(Marker(window, "GamePaused"));
        public bool Active => owns.Active || required.Active && !paused.Active;
    }
    public static bool GameOwnsPad(nint window)
    {
        if (window == 0) return false;
        if (lastReservation?.Window != window) lastReservation = new(window);
        return lastReservation.Active;
    }
    public static bool CanRouteMedia(nint player, nint foreground) => player != 0 && player == foreground && !GameOwnsPad(player);
    public static string? Scheme(IntPtr window) => Env.Active(Marker(window, "Grayjay")) ? "Grayjay" : Schemes.FirstOrDefault(k => Env.Active(Marker(window, k)));
    public static (int key, int modifier) Binding(string scheme, string command) => command switch
    {
        "play" => (scheme is "Grayjay" or "Video" ? 75 : scheme == "System" ? 179 : 32, 0),
        "prev" => (scheme is "Grayjay" or "Video" ? 74 : scheme == "System" ? 177 : 37, 0),
        "next" => (scheme is "Grayjay" or "Video" ? 76 : scheme == "System" ? 176 : 39, 0),
        "back" when scheme == "Grayjay" => (27, 0),
        "back" => (37, 18),
        "reload" => (116, 0),
        "up" => (175, 0),
        "down" => (174, 0),
        _ => (0, 0)
    };
    public static void Send(string scheme, string command)
    {
        var (key, mod) = Binding(scheme, command);
        if (mod != 0) Native.Tap(key, mod); else if (key != 0) Native.Tap(key);
    }
    public static Uri Address(string raw)
    {
        if (raw.Length > 2048 || raw.Any(char.IsControl) || raw.Contains('\\') ||
           !Uri.TryCreate(raw, UriKind.Absolute, out var u) || u.Scheme is not ("https" or "http") ||
           u.Host.Length == 0 || u.UserInfo.Length > 0) throw new IOException("Use an HTTP or HTTPS website without saved credentials.");
        return u;
    }
    public static bool PreferExternal(string host) => new[]{"netflix.com","disneyplus.com","primevideo.com","amazon.com","amazon.co.uk",
  "spotify.com","hbomax.com","max.com","hulu.com","apple.com","paramountplus.com","bbc.co.uk","crunchyroll.com","youtube.com","twitch.tv"}
     .Any(h => host.Equals(h, StringComparison.OrdinalIgnoreCase) || host.EndsWith("." + h, StringComparison.OrdinalIgnoreCase));
}

// Pad owns this short-lived report. Keep the input route from just before the
// Guide opened, so focusing the Guide doesn't erase the reason for opening it.
enum PadRoute
{
    Disconnected, Paused, NoWindow, Game, Reserved, Fullscreen, Popup,
    Neutral, Keyboard, Picker, Mouse, Hub, Media, Desktop, MoveFailed
}

sealed class PadReport : IDisposable
{
    public const string MouseEvent = "GuideMouse";
    static string Channel => Env.Name("PadRoute");
    MemoryMappedFile? file;
    MemoryMappedViewAccessor? view;
    long refresh;
    PadRoute? last;
    public void Publish(PadRoute route)
    {
        long now = Environment.TickCount64;
        if (now < refresh && last == route) return;
        last = route; refresh = now + 250;
        try
        {
            file ??= MemoryMappedFile.CreateOrOpen(Channel, 16);
            view ??= file.CreateViewAccessor();
            view.Write(0, (int)route);
            view.Write(8, now);
        }
        catch { Dispose(); }
    }
    public static PadRoute? Read()
    {
        try
        {
            using var f = MemoryMappedFile.OpenExisting(Channel, MemoryMappedFileRights.Read);
            using var v = f.CreateViewAccessor(0, 16, MemoryMappedFileAccess.Read);
            if (Environment.TickCount64 - v.ReadInt64(8) is < 0 or > 2000) return null;
            var route = (PadRoute)v.ReadInt32(0);
            return Enum.IsDefined(route) ? route : null;
        }
        catch { return null; }
    }
    public void Dispose() { view?.Dispose(); file?.Dispose(); view = null; file = null; }
}
