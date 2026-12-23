// Standardized button positions are shared by the desktop, Hub and keyboard.
// SDL2 is loaded only from the installation directory. XInput is a fallback.
using static System.Runtime.InteropServices.CallingConvention;
using System.IO.MemoryMappedFiles;

// Vibe Pad knows which device opened the Guide. Share only its level
// while Pad is alive, including when the Hub stops polling its own pad.
sealed class GuidePower : IDisposable
{
    static readonly string[] Levels = ["", "Unknown", "USB", "Empty", "Low", "Medium", "Full"];
    static string Channel => Env.Name("GuideBattery");
    public static int? Percent(string value) => value.EndsWith('%') && int.TryParse(value[..^1], out var n) && n is >= 0 and <= 100 ? n : null;
    MemoryMappedFile? map;
    MemoryMappedViewAccessor? view;
    public void Publish(string value)
    {
        try
        {
            map ??= MemoryMappedFile.CreateOrOpen(Channel, 4);
            view ??= map.CreateViewAccessor();
            int code = Percent(value) is int p ? 1000 + p : Array.IndexOf(Levels, value);
            view.Write(0, code < 0 ? 1 : code);
        }
        catch { Dispose(); }
    }
    public static string? Read()
    {
        try
        {
            using var file = MemoryMappedFile.OpenExisting(Channel, MemoryMappedFileRights.Read);
            using var reader = file.CreateViewAccessor(0, 4, MemoryMappedFileAccess.Read);
            int code = reader.ReadInt32(0);
            if (code is >= 1000 and <= 1100) return (code - 1000) + "%";
            return (uint)code < Levels.Length ? Levels[code] : null;
        }
        catch { return null; }
    }
    public void Dispose() { view?.Dispose(); view = null; map?.Dispose(); map = null; }
}

static class PadLayout
{
    public static string Identify(int type, int vendor, string name)
    {
        if (type is 3 or 4 or 7) return "ps";
        if (type is 5 or 11 or 12 or 13) return "switch";
        if (type is 1 or 2) return "xbox";
        var n = name.ToLowerInvariant();
        if (vendor == 0x054c || n.Contains("dualsense") || n.Contains("dualshock") || n.Contains("playstation") || n.Contains("ps4 controller") || n.Contains("ps5 controller")) return "ps";
        if (vendor == 0x057e || n.Contains("nintendo") || n.Contains("switch pro") || n.Contains("joy-con")) return "switch";
        if (vendor == 0x045e || n.Contains("xbox") || n.Contains("xinput")) return "xbox";
        return "generic";
    }
    public static string Use(string detected, string choice) => choice is "ps" or "switch" or "xbox" ? choice : detected;
    public static string[] Labels(string family) => family switch
    {
        "ps" => ["×", "○", "□", "△", "L1", "R1", "L2", "R2", "Create", "Options"],
        "switch" => ["B", "A", "Y", "X", "L", "R", "ZL", "ZR", "−", "+"],
        _ => ["A", "B", "X", "Y", "LB", "RB", "LT", "RT", "View", "Menu"]
    };
    public static string? Keyboard(int bits)
    {
        if ((bits & 8192) != 0) return "Done";
        if ((bits & 65536) != 0) return "Caps";
        if ((bits & 256) != 0) return "Shift";
        if ((bits & (512 | 16)) != 0) return "Enter";
        if ((bits & 16384) != 0) return "Back";
        if ((bits & 32768) != 0) return "Space";
        if ((bits & 4096) != 0) return "Select";
        return null;
    }
}
sealed class Controller : IDisposable
{
    const string dll = "SDL2.dll";
    const uint Controllers = 0x2000;
    [DllImport(dll, CallingConvention = Cdecl)] static extern int SDL_SetHint(string key, string val);
    [DllImport(dll, CallingConvention = Cdecl)] static extern int SDL_InitSubSystem(uint flags);
    [DllImport(dll, CallingConvention = Cdecl)] static extern void SDL_QuitSubSystem(uint flags);
    [DllImport(dll, CallingConvention = Cdecl)] static extern void SDL_PumpEvents();
    [DllImport(dll, CallingConvention = Cdecl)] static extern void SDL_FlushEvents(uint first, uint last);
    [DllImport(dll, CallingConvention = Cdecl)] static extern int SDL_GameControllerEventState(int enabled);
    [DllImport(dll, CallingConvention = Cdecl)] static extern void SDL_GameControllerUpdate();
    [DllImport(dll, CallingConvention = Cdecl)] static extern int SDL_NumJoysticks();
    [DllImport(dll, CallingConvention = Cdecl)] static extern int SDL_IsGameController(int i);
    [DllImport(dll, CallingConvention = Cdecl)] static extern int SDL_JoystickGetDeviceInstanceID(int i);
    [DllImport(dll, CallingConvention = Cdecl)] static extern nint SDL_GameControllerOpen(int i);
    [DllImport(dll, CallingConvention = Cdecl)] static extern void SDL_GameControllerClose(nint p);
    [DllImport(dll, CallingConvention = Cdecl)] static extern int SDL_GameControllerGetAttached(nint p);
    [DllImport(dll, CallingConvention = Cdecl)] static extern nint SDL_GameControllerName(nint p);
    [DllImport(dll, CallingConvention = Cdecl)] static extern int SDL_GameControllerGetType(nint p);
    [DllImport(dll, CallingConvention = Cdecl)] static extern ushort SDL_GameControllerGetVendor(nint p);
    [DllImport(dll, CallingConvention = Cdecl)] static extern byte SDL_GameControllerGetButton(nint p, int b);
    [DllImport(dll, CallingConvention = Cdecl)] static extern short SDL_GameControllerGetAxis(nint p, int axis);
    [DllImport(dll, CallingConvention = Cdecl)] static extern nint SDL_GameControllerGetJoystick(nint p);
    [DllImport(dll, CallingConvention = Cdecl)] static extern int SDL_JoystickCurrentPowerLevel(nint p);
    internal static int SingleXInputSlot()
    {
        int found = -1;
        for (int i = 0; i < 4; i++) if (XInputGetState(i, out _) == 0)
        {
            if (found >= 0) return -1;
            found = i;
        }
        return found;
    }
    [DllImport("xinput1_4.dll")] static extern uint XInputGetState(int index, out PadState state);
    [DllImport("xinput1_4.dll")] static extern uint XInputGetBatteryInformation(int index, byte kind, out ushort info);
    // This bit belongs only to our SDL mapping. Mask reserved XInput bits below.
    public const int Guide = 1024;
    static readonly int[] Bits = [4096, 8192, 16384, 32768, 32, Guide, 16, 64, 128, 256, 512, 1, 2, 4, 8];
    public bool LockDevice { get; set; }
    sealed class Device(int id, nint ptr, string name, string family)
    {
        public readonly int Id = id;
        public readonly nint Ptr = ptr;
        public readonly string Name = name, Family = family;
        public bool Armed;
        public PadState State;
    }
    readonly List<Device> devices = [];
    readonly Device?[] slots = new Device?[4];
    Device? current;
    bool configured, sdl;
    long discover, retryInit, repeat, checkSettings, nextXInput;
    int held;
    string choice = "auto";
    public int index = -1;
    public string DeviceName => current?.Name ?? "";
    public string Detected => current?.Family ?? "generic";
    public string Family => PadLayout.Use(Detected, choice);
    public bool Changed { get; private set; }
    public bool UsingSDL => current is { Ptr: not 0 };
    public string PowerKey => current == null ? "" : (UsingSDL ? "SDL" : "X") + current.Id;
    public bool SingleDevice => UsingSDL ? devices.Count == 1 : slots.Count(d => d != null) == 1;
    public static string XBattery(ushort b)
    {
        if ((b & 255) == 1) return "USB";
        if ((b & 255) is not (2 or 3)) return "";
        return (b >> 8) switch { 0 => "Empty", 1 => "Low", 2 => "Medium", 3 => "Full", _ => "" };
    }
    public string Battery
    {
        get
        {
            if (current == null) return "";
            if (current.Ptr != 0)
            {
                var level = SDL_JoystickCurrentPowerLevel(SDL_GameControllerGetJoystick(current.Ptr)) switch
                {
                    0 => "Empty",
                    1 => "Low",
                    2 => "Medium",
                    3 => "Full",
                    4 => "USB",
                    _ => ""
                };
                if (level != "" || devices.Count != 1 || Detected != "xbox") return level;
                // Only fall back when the two APIs cannot refer to different slots.
                string? only = null;
                for (int i = 0; i < 4; i++) if (XInputGetBatteryInformation(i, 0, out ushort info) == 0 && (info & 255) != 0)
                    {
                        if (only != null) return "";
                        only = XBattery(info);
                    }
                return only ?? "";
            }
            return index >= 0 && XInputGetBatteryInformation(index, 0, out ushort b) == 0 ? XBattery(b) : "";
        }
    }
    double center = 32768 * .21;
    public void Preference(JsonNode? settings)
    {
        choice = settings.S("family");
        center = 32768 * Math.Clamp(settings?["dead"]?.GetValue<double>() ?? 21, 8, 45) / 100;
        checkSettings = Environment.TickCount64 + 1600;
    }
    // The tray can start before the USB stack or Bluetooth service is ready.
    // Device notifications only schedule work. All SDL calls stay on the UI thread.
    public void Rescan(bool resume = false)
    {
        discover = retryInit = nextXInput = 0;
        if (!resume) return;
        held = 0;
        foreach (var d in devices) d.Armed = false;
        foreach (var d in slots) if (d != null) d.Armed = false;
    }
    void Init(long now)
    {
        retryInit = now + 2500;
        string file = Path.Combine(Env.Root, dll);
        if (!File.Exists(file)) return;
        try
        {
            if (!configured)
            {
                try
                {
                    NativeLibrary.SetDllImportResolver(typeof(Controller).Assembly, (name, asm, flags) => name == dll ? NativeLibrary.Load(file) : 0);
                }
                catch (InvalidOperationException) { } // Another reader in this process has already registered it.
                SDL_SetHint("SDL_JOYSTICK_ALLOW_BACKGROUND_EVENTS", "1");
                SDL_SetHint("SDL_GAMECONTROLLER_USE_BUTTON_LABELS", "0");
                SDL_SetHint("SDL_WINDOWS_ENABLE_MESSAGELOOP", "0");
                configured = true;
            }
            sdl = SDL_InitSubSystem(Controllers) == 0;
            if (sdl) { SDL_GameControllerEventState(0); discover = 0; }
        }
        catch (Exception e) when (e is DllNotFoundException or BadImageFormatException or EntryPointNotFoundException)
        {
            Env.Log(e); sdl = false; retryInit = long.MaxValue;
        }
    }
    void Discover(long now)
    {
        discover = now + (devices.Count == 0 ? 450 : 850);
        int count = SDL_NumJoysticks();
        for (int i = 0; i < count; i++)
        {
            int id = SDL_JoystickGetDeviceInstanceID(i);
            if (id < 0 || devices.Any(p => p.Id == id) || SDL_IsGameController(i) == 0) continue;
            var ptr = SDL_GameControllerOpen(i); if (ptr == 0) continue;
            string name = Marshal.PtrToStringUTF8(SDL_GameControllerName(ptr)) ?? "Gamepad";
            devices.Add(new(id, ptr, name, PadLayout.Identify(SDL_GameControllerGetType(ptr), SDL_GameControllerGetVendor(ptr), name)));
        }
    }
    static PadState Poll(nint p)
    {
        int buttons = 0;
        for (int i = 0; i < Bits.Length; i++) if (Bits[i] != 0 && SDL_GameControllerGetButton(p, i) != 0) buttons |= Bits[i];
        short axis(int i) => SDL_GameControllerGetAxis(p, i);
        static short invert(short v) => (short)Math.Min(32767, -(int)v);
        return new()
        {
            buttons = (ushort)buttons,
            lx = axis(0),
            ly = invert(axis(1)),
            rx = axis(2),
            ry = invert(axis(3)),
            lt = (byte)Math.Clamp(axis(4) / 128, 0, 255),
            rt = (byte)Math.Clamp(axis(5) / 128, 0, 255)
        };
    }
    public bool Neutral(PadState s) => s.buttons == 0 && s.lt <= 60 && s.rt <= 60
     && Math.Abs((int)s.lx) <= center && Math.Abs((int)s.ly) <= center
     && Math.Abs((int)s.rx) <= center && Math.Abs((int)s.ry) <= center;
    public bool Read(out PadState state)
    {
        var now = Environment.TickCount64;
        if (now >= checkSettings) Preference(Env.Load("pad.json"));
        if (!sdl && now >= retryInit) Init(now);
        var before = current;
        // Only a fresh button or trigger can take over. Each device has its
        // own neutral gate, including the one relinquishing control while held.
        void Sample(Device d, PadState sample)
        {
            if (current == null || !LockDevice && current == before && d.Armed && d.State.Keys == 0 && sample.Keys != 0) current = d;
            d.State = sample;
            if (!d.Armed && Neutral(sample)) d.Armed = true;
        }
        if (sdl)
        {
            SDL_PumpEvents(); SDL_FlushEvents(0, 0xffff); SDL_GameControllerUpdate();
            for (int i = devices.Count - 1; i >= 0; i--)
            {
                var d = devices[i]; if (SDL_GameControllerGetAttached(d.Ptr) != 0) continue;
                if (current == d) current = null;
                SDL_GameControllerClose(d.Ptr); devices.RemoveAt(i); discover = 0;
            }
            if (now >= discover) Discover(now);
        }
        if (devices.Count > 0)
        {
            if (current is { Ptr: 0 }) { current = null; Array.Clear(slots); }
            nextXInput = 0;
            foreach (var d in devices) Sample(d, Poll(d.Ptr));
            index = devices.IndexOf(current!);
        }
        else
        {
            // Poll connected slots each frame, probing empty slots less frequently.
            bool scan = now >= nextXInput;
            if (scan) nextXInput = now + 400;
            for (int i = 0; i < slots.Length; i++)
            {
                if (slots[i] == null && !scan) continue;
                if (XInputGetState(i, out var sample) == 0)
                {
                    sample.buttons &= 0xf3ff;
                    Sample(slots[i] ??= new(i, 0, "XInput controller", "xbox"), sample);
                }
                else
                {
                    if (current == slots[i]) current = null;
                    slots[i] = null;
                }
            }
            current ??= Array.Find(slots, d => d != null);
            index = current?.Id ?? -1;
        }
        Changed = before != current;
        if (Changed)
        {
            held = 0;
            if (before != null) before.Armed = Neutral(before.State);
            if (current != null) current.Armed = Neutral(current.State);
        }
        state = current is { Armed: true } ? current.State : default;
        return index >= 0;
    }
    public void Dispose()
    {
        foreach (var d in devices) SDL_GameControllerClose(d.Ptr);
        current = null; devices.Clear(); Array.Clear(slots);
        if (sdl) SDL_QuitSubSystem(Controllers);
        sdl = false;
    }
    public int Edges(int keys, int repeatMask = 15)
    {
        int result = keys & ~held; long now = Environment.TickCount64;
        if (keys != held) repeat = now + 410;
        else if ((keys & repeatMask) != 0 && now >= repeat) { result |= keys & repeatMask; repeat = now + 100; }
        held = keys; return result;
    }
}
