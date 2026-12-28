global using System.IO;
global using System.Diagnostics;
global using System.Runtime.InteropServices;
global using System.Text;
global using System.Text.Json;
global using System.Text.Json.Nodes;
global using Microsoft.Web.WebView2.Core;
global using Microsoft.Web.WebView2.WinForms;
global using Timer = System.Windows.Forms.Timer;

// Windows account setting, independent of both Vibe Pad's logo mapping and
// capture/recording. See Microsoft Learn, Reference for Windows 11 settings.
static class GuideButtonSetting
{
    public static bool Logo => Env.Load("pad.json").B("guideLogo", true);
    public static object Buttons() => new { guideLogo = Logo, gameBar = State() };
    // The Hub, Guide and Pad can all change the logo mapping. A Pad window
    // left open must not restore its old value when another control is saved.
    public static JsonNode SaveControls(JsonNode? controls, bool? logo = null)
    {
        using var gate = new Mutex(false, Env.Name("PadConfig"));
        bool locked = false;
        try
        {
            try { locked = gate.WaitOne(750); } catch (AbandonedMutexException) { locked = true; }
            if (!locked) throw new IOException("Vibe Pad settings are busy. Try again.");
            var current = Env.Load("pad.json") ?? new JsonObject();
            var updated = controls?.DeepClone() ?? current;
            updated["guideLogo"] = logo ?? current.B("guideLogo", true);
            Env.Save("pad.json", updated);
            if (logo.HasValue) Env.Signal("GuideLogoChanged");
            return updated;
        }
        finally { if (locked) gate.ReleaseMutex(); }
    }
    public static bool SetLogo(bool enabled) => SaveControls(null, enabled).B("guideLogo");
    public static bool PauseGames => Env.Load("guide-input.json").B("pauseGames", true);
    public static bool SavePause(bool enabled)
    {
        Env.Save("guide-input.json", new { pauseGames = enabled });
        Env.Signal("PauseGamesChanged");
        return PauseGames;
    }
    const string Key = @"Software\Microsoft\GameBar", Value = "UseNexusForGameBarEnabled";
    public static string State()
    {
        try
        {
            if (Env.Test) return Env.Load("test-gamebar.json").S("value") switch { "on" => "on", "off" => "off", _ => "default" };
            using var k = Microsoft.Win32.Registry.CurrentUser.OpenSubKey(Key);
            return k?.GetValue(Value) switch { null => "default", int n when n == 0 => "off", int n when n == 1 => "on", _ => "unknown" };
        }
        catch { return "unknown"; }
    }
    public static string Change(string value)
    {
        if (value is not ("on" or "off" or "default") || State() == "unknown")
            throw new IOException("Use Windows Settings → Gaming → Game Bar.");
        try
        {
            if (Env.Test) Env.Save("test-gamebar.json", new { value });
            else
            {
                using var k = Microsoft.Win32.Registry.CurrentUser.CreateSubKey(Key);
                if (value == "default") k.DeleteValue(Value, false);
                else k.SetValue(Value, value == "on" ? 1 : 0, Microsoft.Win32.RegistryValueKind.DWord);
            }
            if (State() == value) return value;
        }
        catch (Exception ex) { Env.Log(ex); }
        throw new IOException("Windows could not save the Xbox button setting. Check Gaming → Game Bar.");
    }
    public static void Open() { if (!Env.Test) Env.Start("ms-settings:gaming-gamebar"); }
}

static class Env
{
    public static string Version => Application.ProductVersion.Split('+')[0];
    public static readonly string Root = AppContext.BaseDirectory;
    public static readonly string Local = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
    public static readonly string Home = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
    public static readonly string Data = Directory.CreateDirectory(Test && Environment.GetEnvironmentVariable("VIBE_TEST_DATA") is { Length: > 0 } lab ? lab : Path.Combine(Local, Test ? (Environment.GetEnvironmentVariable("VIBE_CLEAN_TEST") == "1" ? "VibeSetupLab" : "VibeLab") : "VibePC", "Data")).FullName;
    public static bool Test => Environment.GetEnvironmentVariable("VIBE_LAB") == "1";
    public static string PathOf(string name) => Path.Combine(Data, name);
    public static JsonNode? Load(string name)
    {
        foreach (var suffix in new[] { "", ".bak" }) try { return JsonNode.Parse(File.ReadAllText(PathOf(name) + suffix)); } catch { }
        return null;
    }
    public static void Save(string name, object? o)
    {
        var p = PathOf(name); File.WriteAllText(p + ".tmp", JsonSerializer.Serialize(o));
        if (File.Exists(p)) File.Replace(p + ".tmp", p, p + ".bak"); else File.Move(p + ".tmp", p);
    }
    public static void Log(Exception e) { try { File.AppendAllText(PathOf("diagnostics.log"), DateTime.Now + " " + e + "\r\n"); } catch { } }
    public static string S(this JsonNode? node, string key) => node?[key]?.ToString() ?? "";
    public static bool B(this JsonNode? node, string key, bool def = false) => node?[key]?.GetValue<bool>() ?? def;
    public static string Name(string s) => "Local\\VibePC." + (Test ? "Lab." : "") + s;
    public static bool Signal(string s) { try { using var ev = EventWaitHandle.OpenExisting(Name(s)); ev.Set(); return true; } catch { return false; } }
    public static bool Active(string s) => new InputSignal(s).Active;
    public static Process? Start(string file, params string[] args)
    {
        var info = new ProcessStartInfo(file) { UseShellExecute = true };
        if (File.Exists(file)) info.WorkingDirectory = Path.GetDirectoryName(file)!;
        foreach (string a in args) info.ArgumentList.Add(a);
        return Process.Start(info);
    }
    public static void Companion(string name, bool quiet = false)
    {
        string path = Path.Combine(Root, "Vibe" + name + ".exe");
        if (File.Exists(path) && (!quiet || !Active(name + "Alive"))) { if (quiet) Start(path, "--tray"); else Start(path); }
    }
    public static void Run(string name, Func<Form> factory)
    {
        Application.SetHighDpiMode(HighDpiMode.PerMonitorV2);
        Application.EnableVisualStyles(); Application.SetCompatibleTextRenderingDefault(false);
        Application.ThreadException += (_, e) => { Log(e.Exception); MessageBox.Show(e.Exception.Message, "Vibe " + name); };
        using var alive = new EventWaitHandle(true, EventResetMode.ManualReset, Name(name + "Alive"), out var first);
        if (!first)
        {
            if (Environment.GetCommandLineArgs().Contains("--tray")) return;
            foreach (var proc in Process.GetProcessesByName("Vibe" + name)) using (proc) try
                    {
                        if (proc.Id != Environment.ProcessId && proc.MainModule?.FileName == Environment.ProcessPath) Native.AllowSetForegroundWindow(proc.Id);
                    }
                    catch { }
            if (name == "Hub" && Environment.GetCommandLineArgs().Contains("--updates")) Signal("ReviewUpdate");
            Signal("Open" + name); return;
        }
        using var main = factory();
        Application.Run(main);
    }
    public static void Startup(string name, bool enabled)
    {
        using var k = Microsoft.Win32.Registry.CurrentUser.CreateSubKey(@"Software\Microsoft\Windows\CurrentVersion\Run");
        if (enabled)
        {
            string exe = Path.Combine(Root, "Vibe" + name + ".exe");
            if (!File.Exists(exe)) throw new FileNotFoundException(exe);
            k.SetValue("Vibe" + name, "\"" + exe + "\"" + (name == "Pad" ? " --tray" : " --signin"));
        }
        else k.DeleteValue("Vibe" + name, false);
    }
    public static bool Startup(string name) => Microsoft.Win32.Registry.GetValue(@"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Run", "Vibe" + name, null) != null;
}

[StructLayout(LayoutKind.Sequential)]
struct PadState
{
    public uint packet; public ushort buttons; public byte lt, rt; public short lx, ly, rx, ry;
    public int Keys => buttons | (lt > 100 ? 65536 : 0) | (rt > 100 ? 131072 : 0);
    public int Nav => Keys | (lx > 17000 ? 8 : lx < -17000 ? 4 : 0) | (ly > 17000 ? 1 : ly < -17000 ? 2 : 0);
    public static readonly Dictionary<int, string> Labels = new() { { 1, "up" }, { 2, "down" }, { 4, "left" }, { 8, "right" }, { 16, "menu" }, { 32, "view" }, { 64, "ls" }, { 128, "rs" }, { 256, "lb" }, { 512, "rb" }, { 4096, "a" }, { 8192, "b" }, { 16384, "x" }, { 32768, "y" }, { 65536, "lt" }, { 131072, "rt" } };
}
static class Native
{
#if SHIELD_TEST
    // Only the private test desktop supplies simulated foreground changes.
    public static Func<nint>? FixtureForeground;
    [DllImport("user32", EntryPoint = "GetForegroundWindow")] static extern nint SystemForeground();
    public static nint GetForegroundWindow() => FixtureForeground?.Invoke() ?? SystemForeground();
#else
    [DllImport("user32")] public static extern IntPtr GetForegroundWindow();
#endif
    [DllImport("user32")] public static extern bool AllowSetForegroundWindow(int pid);
    [DllImport("user32")] public static extern bool IsZoomed(IntPtr w);
    [DllImport("user32")] public static extern bool SetForegroundWindow(IntPtr w);
    [DllImport("user32")] public static extern uint GetWindowThreadProcessId(IntPtr w, out int pid);
    [DllImport("user32")] public static extern bool ShowWindow(IntPtr w, int cmd);
    [DllImport("user32")] public static extern bool IsIconic(IntPtr w);
    [DllImport("user32")] public static extern short GetAsyncKeyState(int key);
    [DllImport("user32")] public static extern bool SetCursorPos(int x, int y);
    [DllImport("user32")] public static extern void mouse_event(uint flags, int dx, int dy, int data, UIntPtr extra);
    [DllImport("user32")] public static extern void keybd_event(byte key, byte scan, uint flags, UIntPtr extra);
    public static void Key(int k, bool down) => keybd_event((byte)k, 0, (down ? 0u : 2u) | ((k >= 33 && k <= 46) || k >= 160 ? 1u : 0u), 0);
    public static void Tap(int key, params int[] modifiers) { foreach (var k in modifiers) Key(k, true); Key(key, true); Key(key, false); foreach (var k in modifiers.Reverse()) Key(k, false); }
    public static int Pid(IntPtr h) { GetWindowThreadProcessId(h, out var id); return id; }
    public static void Restore(IntPtr w) { if (IsIconic(w)) ShowWindow(w, 9); SetForegroundWindow(w); }
}

abstract class Shell : Form
{
    protected WebView2 view = new() { Dock = DockStyle.Fill, DefaultBackgroundColor = Color.FromArgb(16, 19, 25) };
    protected bool ready; protected string kind;
    readonly EventWaitHandle wake;
    protected Timer events = new() { Interval = 150 };
    protected Shell(string name)
    {
        kind = name; Text = kind == "Hub" ? "VibeHub" : "Vibe Pad"; StartPosition = FormStartPosition.CenterScreen;
        BackColor = view.DefaultBackgroundColor;
        Icon = Icon.ExtractAssociatedIcon(Environment.ProcessPath!);
        Controls.Add(view);
        wake = new(false, EventResetMode.AutoReset, Env.Name("Open" + name));
        events.Tick += (_, _) => { if (wake.WaitOne(0)) Open(); }; events.Start();
        FormClosed += (_, _) => { events.Dispose(); wake.Dispose(); };
        // Tray input works before WebView2 starts. Load the settings UI on first open.
        if (name != "Pad" || !Environment.GetCommandLineArgs().Contains("--tray")) Shown += (_, _) => EnsureView();
    }
    bool viewStarted;
    async void EnsureView()
    {
        if (viewStarted) return;
        viewStarted = true;
        try { await Init(); } catch (Exception ex) { viewStarted = false; if (!IsDisposed) { Env.Log(ex); MessageBox.Show(ex.Message, Text); } }
    }
    public virtual void Open() { if (!Visible) Show(); EnsureView(); Native.Restore(Handle); Activate(); view.Focus(); }
    protected virtual void Resource(CoreWebView2WebResourceRequestedEventArgs e) { }
    async Task Init()
    {
        var environment = await CoreWebView2Environment.CreateAsync(null, Env.PathOf("Web" + kind));
        await view.EnsureCoreWebView2Async(environment);
        var core = view.CoreWebView2;
        core.Settings.AreDefaultContextMenusEnabled = false; core.Settings.AreDevToolsEnabled = false;
        core.Settings.IsStatusBarEnabled = false; core.Settings.IsZoomControlEnabled = false;
        core.Settings.AreBrowserAcceleratorKeysEnabled = false;
        core.Settings.IsBuiltInErrorPageEnabled = false;
        core.PermissionRequested += (_, e) => e.State = CoreWebView2PermissionState.Deny;
        core.NewWindowRequested += (_, e) => e.Handled = true;
        core.DownloadStarting += (_, e) => e.Cancel = true;
        string entry = "https://vibe.local/" + kind.ToLowerInvariant() + ".html";
        // A profile change reloads the same URL and starts request IDs at one again.
        long document = 0;
        core.NavigationStarting += (_, e) =>
        {
            e.Cancel = e.Uri != entry;
            if (!e.Cancel) { document++; ready = false; }
        };
        core.SetVirtualHostNameToFolderMapping("vibe.local", Path.Combine(Env.Root, "ui"), CoreWebView2HostResourceAccessKind.DenyCors);
        core.AddWebResourceRequestedFilter("https://assets.vibe.local/media/*", CoreWebView2WebResourceContext.All);
        core.WebResourceRequested += (_, e) => Resource(e);
        core.WebMessageReceived += async (_, e) =>
        {
            if (e.Source != entry) return;
            long caller = document;
            int id = -1;
            try
            {
                var data = JsonNode.Parse(e.WebMessageAsJson)!; id = (int)data["id"]!; ready = true;
                var op = data.S("op"); object? response = null;
                switch (op)
                {
                    case "min": WindowState = FormWindowState.Minimized; break;
                    case "close": Close(); break;
                    case "startup": Env.Startup(kind, data.B("v")); break;
                    case "companion": Env.Companion(kind == "Pad" ? "Hub" : "Pad"); break;
                    default: response = await Request(op, data); break;
                }
                if (caller == document) Send(new { id, response });
            }
            catch (Exception ex)
            {
                Env.Log(ex);
                if (caller == document) Send(new { id, error = ex.Message });
            }
        };
        core.Navigate(entry);
    }
    protected abstract Task<object?> Request(string op, JsonNode data);
    protected void Send(object value) { if (ready && !view.IsDisposed && view.CoreWebView2 != null) view.CoreWebView2.PostWebMessageAsJson(JsonSerializer.Serialize(value)); }
}
