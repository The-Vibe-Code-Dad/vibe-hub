using System.Runtime.InteropServices.ComTypes;
using System.Security.Cryptography;

// Live preview for Windows capture cards, including devices with a legacy
// DirectShow driver. No file sink, screen grab, network server or encoder.
sealed class ShieldInput : Form
{
    [ComImport, Guid("29840822-5B84-11D0-BD3B-00A0C911CE86"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface Enumerator { [PreserveSig] int Create(ref Guid category, out IEnumMoniker items, int flags); }
    [ComImport, Guid("55272A00-42CB-11CE-8135-00AA004BB851"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface Properties { void Read([MarshalAs(UnmanagedType.LPWStr)] string key, [MarshalAs(UnmanagedType.Struct)] out object result, nint log); }
    [ComImport, Guid("56A86895-0AD4-11CE-B03A-0020AF0BA770"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface Filter { }
    [ComImport, Guid("56A868A9-0AD4-11CE-B03A-0020AF0BA770"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface Graph { void Add(Filter filter, [MarshalAs(UnmanagedType.LPWStr)] string label); }
    [ComImport, Guid("93E5A4E0-2D50-11D2-ABFA-00A0C9C6E38D"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface Builder
    {
        void Set(Graph graph); void Get(); void Output(); void Find();
        [PreserveSig] int Render(ref Guid category, ref Guid kind, [MarshalAs(UnmanagedType.IUnknown)] object source, nint middle, Filter? renderer);
    }
    [ComImport, Guid("56A868B1-0AD4-11CE-B03A-0020AF0BA770"), InterfaceType(ComInterfaceType.InterfaceIsDual)]
    interface Transport { void Run(); void Pause(); void Stop(); void State(int wait, out int state); void RenderFile([MarshalAs(UnmanagedType.BStr)] string file); }
    [ComImport, Guid("56A868B6-0AD4-11CE-B03A-0020AF0BA770"), InterfaceType(ComInterfaceType.InterfaceIsDual)]
    interface GraphEvents
    {
        void GetEventHandle(); [PreserveSig] int GetEvent(out int code, out nint a, out nint b, int timeout);
        void WaitForCompletion(); void CancelDefaultHandling(); void RestoreDefaultHandling(); void FreeEventParams(int code, nint a, nint b);
    }
    [ComImport, Guid("56A868B4-0AD4-11CE-B03A-0020AF0BA770"), InterfaceType(ComInterfaceType.InterfaceIsDual)]
    interface Window
    {
        void Caption(); void ReadCaption(); void Style(int style); void ReadStyle(); void Extended(); void ReadExtended();
        void AutoShow(int show); void ReadAuto(); void State(); void ReadState(); void Palette(); void ReadPalette();
        void Show(int visible); void ReadShow(); void Left(); void ReadLeft(); void Width(); void ReadWidth(); void Top(); void ReadTop(); void Height(); void ReadHeight();
        void Owner(nint hwnd); void ReadOwner(); void Drain(); void ReadDrain(); void Border(); void WriteBorder(); void Full(); void WriteFull();
        void Foreground(); void Notify(); void Position(int x, int y, int width, int height);
    }
    static object Create(string id) => Activator.CreateInstance(Type.GetTypeFromCLSID(new Guid(id))!)!;
    static void Drop(object? o) { if (o != null && Marshal.IsComObject(o)) Marshal.ReleaseComObject(o); }
    public record Input(string id, string name, bool preferred);
    static void Each(Func<Input, IMoniker, bool> visit)
    {
        var dev = (Enumerator)Create("62BE5D10-60EB-11D0-BD3B-00A0C911CE86");
        IEnumMoniker? items = null;
        try
        {
            Guid category = new("860BB310-5D01-11D0-BD3B-00A0C911CE86");
            if (dev.Create(ref category, out items, 0) != 0 || items == null) return;
            var entries = new IMoniker[1];
            while (items.Next(1, entries, 0) == 0)
            {
                var m = entries[0]; object? props = null;
                try
                {
                    var key = typeof(Properties).GUID;
                    m.BindToStorage(null!, null!, ref key, out props);
                    ((Properties)props).Read("FriendlyName", out var label, 0);
                    m.GetDisplayName(null!, null!, out var path);
                    string name = label.ToString() ?? "Video input";
                    string identity = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(path)));
                    var input = new Input(identity, name, new[] { "HD60", "Elgato", "Game Capture", "HDMI" }.Any(x => name.Contains(x, StringComparison.OrdinalIgnoreCase)));
                    if (visit(input, m)) return;
                }
                finally { Drop(props); Drop(m); }
            }
        }
        finally { Drop(items); Drop(dev); }
    }
    public static Input[] ListInputs()
    {
        List<Input> inputs = []; Each((d, _) => { inputs.Add(d); return false; });
        return inputs.OrderByDescending(d => d.preferred).ToArray();
    }
    readonly string card; readonly bool audio;
    Graph? graph; Filter? source, render; Builder? builder;
    readonly Timer health = new() { Interval = 1600 };
    public bool Live { get; private set; }
    public bool Sound { get; private set; }
    readonly Label status = new() { TextAlign = ContentAlignment.MiddleCenter, Dock = DockStyle.Fill, ForeColor = Color.White, BackColor = Color.FromArgb(23, 24, 36), Text = "Connecting HDMI…" };
    public ShieldInput(string id, bool sound, Rectangle bounds)
    {
        card = id; audio = sound; Text = "VibeHub · Shield HDMI"; FormBorderStyle = FormBorderStyle.None;
        StartPosition = FormStartPosition.Manual; Bounds = bounds; BackColor = Color.Black; Controls.Add(status);
        Resize += (_, _) => Fit(); health.Tick += (_, _) => CheckDevice();
    }
    void Fit()
    {
        if (graph == null || WindowState == FormWindowState.Minimized || ClientSize.Width < 2 || ClientSize.Height < 2) return;
        int w = Math.Min(ClientSize.Width, (int)(ClientSize.Height * 16d / 9)), h = (int)Math.Round(w * 9d / 16);
        try { ((Window)graph).Position((ClientSize.Width - w) / 2, (ClientSize.Height - h) / 2, w, h); } catch (COMException) { }
    }
    public void Start()
    {
        try
        {
            Each((d, m) =>
            {
                if (d.id != card) return false;
                var guid = typeof(Filter).GUID;
                m.BindToObject(null!, null!, ref guid, out var obj); source = (Filter)obj; return true;
            });
            if (source == null) throw new IOException("Connect the selected capture card to USB 3, then refresh the input list.");
            graph = (Graph)Create("E436EBB3-524F-11CE-9F53-0020AF0BA770");
            builder = (Builder)Create("BF87B6E1-8C27-11D0-B3F0-00AA003761C5");
            builder.Set(graph); graph.Add(source, "HDMI input");
            render = (Filter)Create("51B4ABF3-748F-4E3B-A276-C828330E926A");
            graph.Add(render, "Video Mixing Renderer 9");
            Guid preview = new("FB6C4282-0353-11D1-905F-0000C0CC16BA"), video = new("73646976-0000-0010-8000-00AA00389B71");
            Marshal.ThrowExceptionForHR(builder.Render(ref preview, ref video, source, 0, render));
            if (audio)
            {
                Guid sound = new("73647561-0000-0010-8000-00AA00389B71"), capture = new("FB6C4281-0353-11D1-905F-0000C0CC16BA");
                Sound = builder.Render(ref capture, ref sound, source, 0, null) >= 0;
            }
            Attach(); health.Start();
        }
        catch { Release(); throw; }
    }
    void Attach()
    {
        var output = (Window)graph!;
        output.AutoShow(0); output.Owner(Handle); output.Style(0x46000000);
        status.Hide(); Fit(); output.Show(-1); ((Transport)graph!).Run(); Live = true;
    }
#if SHIELD_TEST
 [ComImport,Guid("36B73880-C2C8-11CF-8B46-00805F6CEF60"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
 interface Seeking{void Caps();void Check();void Format();void Preferred();void Get();void Using();void Set();void Duration();void StopAt();void Position(out long time);}
 public long TestTime(){((Seeking)graph!).Position(out long time);return time;}
 public void TestGraph(string movie){
  graph=(Graph)Create("E436EBB3-524F-11CE-9F53-0020AF0BA770");
  render=(Filter)Create("51B4ABF3-748F-4E3B-A276-C828330E926A");
  graph.Add(render,"Video Mixing Renderer 9");
  ((Transport)graph).RenderFile(movie);Attach();
 }
#endif
    void CheckDevice()
    {
        try
        {
            if (!Live) { if (ListInputs().Any(x => x.id == card)) Start(); return; }
            var ev = (GraphEvents)graph!;
            bool lost = false;
            while (ev.GetEvent(out int code, out nint a, out nint b, 0) == 0)
            {
                ev.FreeEventParams(code, a, b);
                if (code == 3 || code == 0x1f && b == 0) lost = true;
            }
            if (!lost && ListInputs().Any(d => d.id == card)) return;
        }
        catch (Exception) { }
        Release(); status.Text = "Shield disconnected\nWaiting for the same capture card…"; status.Show();
    }
    void Release()
    {
        Live = Sound = false;
        if (graph != null)
        {
            try { ((Transport)graph).Stop(); } catch (COMException) { }
            try { var output = (Window)graph; output.Show(0); output.Owner(0); } catch (COMException) { }
        }
        Drop(render); render = null; Drop(source); source = null; Drop(builder); builder = null; Drop(graph); graph = null;
    }
    protected override void Dispose(bool disposing)
    {
        if (disposing) { health.Dispose(); Release(); }
        base.Dispose(disposing);
    }
}
partial class Hub
{
    ShieldInput? shield;
    readonly HashSet<string> offeredInputs = [];
    object InputList()
    {
        var list = ShieldInput.ListInputs(); offeredInputs.Clear();
#if SHIELD_TEST
  if(Env.Test&&Environment.GetEnvironmentVariable("TEST_PLAYER")=="TestInput")
   list=[new ShieldInput.Input("fixture","Generated test input",true)];
#endif
        foreach (var input in list) offeredInputs.Add(input.id);
        return list;
    }
    object OpenInput(JsonNode data)
    {
        if (HasMedia) throw new IOException("Close the open service first.");
        var key = data.S("device");
        if (!offeredInputs.Remove(key)) throw new IOException("Refresh the capture list and choose your HDMI card.");
        var window = new ShieldInput(key, data.B("sound"), Screen.FromControl(this).Bounds);
        offeredInputs.Clear();
        try
        {
#if SHIELD_TEST
   if(Env.Test&&key=="fixture")window.TestGraph(TestAvi());
   else
#endif
            window.Start();
            shield = window; guideService = "Shield HDMI"; scheme = "Standard"; mediaOwner = currentPlayer; mediaHost = "Capture card";
            window.FormClosed += (_, _) => { if (shield == window) { shield = null; EndMedia(); } };
            window.KeyDown += (_, e) => { if (e.KeyCode == Keys.F10) ShowMediaMenu(); else if (e.KeyCode == Keys.Escape) window.Close(); };
            window.Show(); RegisterMedia(window.Handle); window.Activate(); DiscoverVideo();
            if (guideVideo != null && PairedSession() is { } s) QueueVideoLaunch(s, guideVideo);
            return new { engine = "Live HDMI", note = data.B("sound") && !window.Sound ? "Video only. No HDMI audio pin was available on this card." : "" };
        }
        catch (Exception e)
        {
            window.Dispose(); if (shield == window) { shield = null; EndMedia(); }
            Env.Log(e);
            throw new IOException("Couldn’t open HDMI. Check the card driver, USB 3 connection and source signal. Close other capture apps and refresh.");
        }
    }
}
