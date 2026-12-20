// Windows Core Audio. These vtables intentionally include unused slots so that
// calls go to the documented IUnknown method offsets. Only render streams qualify.
sealed class GuideAudio
{
    [ComImport, Guid("A95664D2-9614-4F35-A746-DE8DB63617E6"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface Devices { void Enumerate(int flow, uint state, out Collection devices); void Default(int flow, int role, out Device device); }
    [ComImport, Guid("0BD7A1BE-7A1A-44DB-8397-CC5392387B5E"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface Collection { void Count(out int n); void Item(int i, out Device d); }
    [ComImport, Guid("D666063F-1587-4E43-81F1-B948E807363F"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface Device
    {
        void Activate(ref Guid id, int cls, nint data, [MarshalAs(UnmanagedType.Interface)] out Manager m);
        void Properties(int access, out Properties props);
        void Id([MarshalAs(UnmanagedType.LPWStr)] out string id);
    }
    [StructLayout(LayoutKind.Sequential)] struct Key { public Guid fmt; public int id; }
    [StructLayout(LayoutKind.Explicit, Size = 24)] struct Variant { [FieldOffset(0)] public ushort vt; [FieldOffset(8)] public nint data; }
    [ComImport, Guid("886d8eeb-8cf2-4446-8d02-cdba1dbdcf99"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface Properties { void A(); void B(); void Get(ref Key key, out Variant value); }
    [DllImport("ole32")] static extern int PropVariantClear(ref Variant v);
    string Friendly(Device d, int i)
    {
        try
        {
            d.Properties(0, out var bag);
            var k = new Key { fmt = new Guid("a45c254e-df1c-4efd-8020-67d146a850e0"), id = 14 };
            Keep(bag).Get(ref k, out var v);
            try { if (v.vt == 31 && Marshal.PtrToStringUni(v.data) is { Length: > 0 } s) return s; }
            finally { PropVariantClear(ref v); }
        }
        catch (COMException) { }
        return "Output " + (i + 1);
    }
    [ComImport, Guid("77AA99A0-1BD6-484F-8BC7-2C654C9A9B6F"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface Manager { void A(); void B(); void Sessions(out Sessions s); }
    [ComImport, Guid("E2F5BB11-0570-40CA-ACDD-3AA01277DEE8"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface Sessions { void Count(out int n); void Item(int i, [MarshalAs(UnmanagedType.IUnknown)] out object session); }
    [ComImport, Guid("bfb7ff88-7239-4fc9-8fa2-07c950be9c6d"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface Session
    {
        void State(out int v); void B(); void C(); void D(); void E(); void F(); void G(); void H(); void I(); void J();
        void Instance([MarshalAs(UnmanagedType.LPWStr)] out string value);
        [PreserveSig] int ProcessId(out int pid);
    }
    [ComImport, Guid("87CE5498-68D6-44E5-9215-6DA47EF883D8"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface Volume { void Set(float v, ref Guid ctx); void Get(out float v); void SetMute(int mute, ref Guid ctx); void GetMute(out int v); }
    [DllImport("kernel32")] static extern nint CreateToolhelp32Snapshot(int flags, int proc);
    [DllImport("kernel32")] static extern bool Process32FirstW(nint h, ref Entry e);
    [DllImport("kernel32")] static extern bool Process32NextW(nint h, ref Entry e);
    [DllImport("kernel32")] static extern bool CloseHandle(nint h);
    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    struct Entry
    {
        public int size, usage, pid; public nint heap; public int module, threads, parent, priority, flags;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 260)] public string name;
    }
    public static HashSet<int> Tree(int pid)
    {
        var ids = new HashSet<int> { pid }; var h = CreateToolhelp32Snapshot(2, 0);
        if (h == -1) return ids;
        try
        {
            var parents = new Dictionary<int, int>(); var e = new Entry { size = Marshal.SizeOf<Entry>() };
            if (Process32FirstW(h, ref e)) do { parents[e.pid] = e.parent; } while (Process32NextW(h, ref e));
            int count;
            do { count = ids.Count; foreach (var pair in parents) if (ids.Contains(pair.Value)) ids.Add(pair.Key); } while (count != ids.Count);
        }
        finally { CloseHandle(h); }
        return ids;
    }
    sealed class Track(string id, Volume? volume, CoreWebView2? core = null, int pid = 0, string device = "", bool active = false)
    {
        public readonly int Pid = pid;
        public readonly string DeviceId = device;
        public readonly bool Active = active;
        public readonly bool Web = core != null;
        public readonly string Id = id;
        public int? Level { get { if (volume == null) return null; volume.Get(out var v); return (int)Math.Round(v * 100); } }
        public bool Mute { get { if (core != null) return core.IsMuted; volume!.GetMute(out int v); return v != 0; } }
        public void Write(bool? mute, int? level)
        {
            var guid = Guid.Empty;
            if (level is int l && volume != null) { volume.Set(l / 100f, ref guid); if (Level != l) throw new IOException("Volume change was refused."); }
            if (mute is bool m) { if (core != null) core.IsMuted = m; else volume!.SetMute(m ? 1 : 0, ref guid); if (Mute != m) throw new IOException("Mute was refused."); }
        }
    }
    sealed class Original
    {
        public bool? mute, lastMute; public int? level, lastLevel;
    }
    readonly Dictionary<string, Original> changed = [];
    readonly Dictionary<string, List<Track>> live = [];
    readonly Dictionary<string, string> devices = new(StringComparer.OrdinalIgnoreCase);
    string defaultId = "";
    readonly Dictionary<string, string> selected = [];
    // Some games open a second render stream and leave the old one active.
    // Silence only the extra stream for a source the player explicitly routed.
    readonly Dictionary<string, string> assigned = [];
    readonly Dictionary<string, bool> duplicates = [];
    public bool Routing => assigned.Count > 0;
    void ReleaseDuplicates(string role)
    {
        if (!live.TryGetValue(role, out var tracks)) return;
        foreach (var t in tracks) if (duplicates.Remove(t.Id, out var wasMuted))
                try { if (!wasMuted && t.Mute) t.Write(false, null); } catch (COMException) { }
    }
    void CheckRoutes()
    {
        foreach (var (role, id) in assigned.ToArray())
        {
            var destination = id == "" ? defaultId : id;
            var tracks = live[role];
            if (!selected.TryGetValue(role, out var current) || !current.Equals(id, StringComparison.OrdinalIgnoreCase) || !devices.ContainsKey(destination))
            {
                ReleaseDuplicates(role); assigned.Remove(role); continue;
            }
            var target = tracks.Where(t => t.Active && !t.Web && t.DeviceId == destination).ToArray();
            if (target.Length == 0) { ReleaseDuplicates(role); continue; }
            foreach (var t in tracks.Where(t => !t.Web && t.Active && t.DeviceId != destination && target.Any(d => d.Pid == t.Pid)))
            {
                try
                {
                    if (duplicates.ContainsKey(t.Id))
                    {
                        if (!t.Mute) { ReleaseDuplicates(role); assigned.Remove(role); break; }
                        continue;
                    }
                    bool prior = t.Mute;
                    var keep = target.Where(x => !x.Mute).ToArray();
                    if (!prior) t.Write(true, null);
                    duplicates[t.Id] = prior;
                    if (keep.Any(x => x.Mute)) { ReleaseDuplicates(role); assigned.Remove(role); break; }
                }
                catch { ReleaseDuplicates(role); assigned.Remove(role); break; }
            }
        }
    }
    IEnumerable<Track> Current(string role)
    {
        if (!live.TryGetValue(role, out var list)) return [];
        var primary = list.Where(t => !duplicates.ContainsKey(t.Id));
        return primary.Any(t => t.Active) ? primary.Where(t => t.Active) : primary;
    }
    public record Destination(string? saved, string actual, bool ready);
    public Destination Output(string role)
    {
        var list = Current(role).ToArray();
        var names = list.Where(t => t.Active && !t.Web).Select(t => devices.GetValueOrDefault(t.DeviceId, "")).Distinct().ToList();
        return new(selected.GetValueOrDefault(role), string.Join(" + ", names), list.Any(t => t.Pid > 0) && selected.ContainsKey(role));
    }
    public object Outputs() => new
    {
        devices = devices.Select(d => new { id = d.Key, name = d.Value, primary = d.Key == defaultId }).ToArray(),
        game = Output("game"),
        media = Output("media"),
        discord = Output("discord")
    };
    public void Route(string role, string id)
    {
        if (role is not ("game" or "media" or "discord")) throw new IOException("Select an audio source.");
        if (id == "none") { Change(role, "silence", 0); return; }
        if (id == "default") id = "";
        else if (!devices.ContainsKey(id)) throw new IOException("That device was disconnected. Choose another output.");
        var tracks = Current(role).Where(t => t.Pid > 0).DistinctBy(t => t.Pid).ToArray();
        if (tracks.Length == 0 || !selected.ContainsKey(role)) throw new IOException("Start playback first or use the Windows mixer.");
        var undo = new Stack<Action>();
        try
        {
            using var policy = new GuideOutputs();
            try
            {
                foreach (var t in tracks) undo.Push(policy.Assign(t.Pid, id));
                if (Status(role).muted) Change(role, "unmute", 0);
                ReleaseDuplicates(role);
                assigned[role] = id;
            }
            catch { while (undo.TryPop(out var step)) try { step(); } catch { } throw; }
        }
        catch (Exception ex) { Env.Log(ex); throw new IOException("Windows couldn’t set this output. Check the Windows mixer or the player’s audio settings."); }
    }
    readonly List<object> objects = [];
    public record Channel(bool available, int? level, bool muted, bool mixed);
    public Channel Status(string key)
    {
        try
        {
            var tracks = Current(key).ToArray();
            if (tracks.Length > 0)
            {
                var muted = tracks.FirstOrDefault(t => t.Web)?.Mute == true;
                var levels = tracks.Where(t => !t.Web).Select(t => t.Mute).Distinct().ToArray();
                return new(true, tracks.Max(t => t.Level), muted || levels is [true], !muted && levels.Length > 1);
            }
        }
        catch { }
        return new(false, null, false, false);
    }
    public void Clear()
    {
        live.Clear(); selected.Clear(); devices.Clear(); defaultId = "";
        for (int i = objects.Count - 1; i >= 0; i--) try { Marshal.ReleaseComObject(objects[i]); } catch { }
        objects.Clear();
    }
    T Keep<T>(T v) where T : class { objects.Add(v); return v; }
    public void Scan(Func<int, string?> identify, CoreWebView2? core, string identity)
    {
        Clear();
        foreach (var k in new[] { "game", "media", "discord" }) live[k] = [];
        try
        {
            var devs = Keep((Devices)Activator.CreateInstance(Type.GetTypeFromCLSID(new Guid("BCDE0395-E52F-467C-8E3D-C4579291692E"))!)!);
            devs.Enumerate(0, 1, out var list); Keep(list).Count(out int n);
            try { devs.Default(0, 1, out var def); Keep(def).Id(out defaultId); } catch (COMException) { }
            for (int i = 0; i < n; i++) try
                {
                    list.Item(i, out var dev); var iid = typeof(Manager).GUID;
                    Keep(dev).Id(out var did); devices[did] = Friendly(dev, i);
                    dev.Activate(ref iid, 23, 0, out var m); Keep(m).Sessions(out var all);
                    Keep(all).Count(out int count);
                    for (int j = 0; j < count; j++) try
                        {
                            all.Item(j, out var o); var s = (Session)Keep(o); s.State(out int state);
                            if (state == 2 || s.ProcessId(out int pid) != 0 || pid <= 0) continue;
                            s.Instance(out string id);
                            string? key = identify(pid);
                            if (key != null && id.Length > 0) live[key].Add(new Track(id, (Volume)o, null, pid, did, state == 1));
                        }
                        catch (COMException) { }
                }
                catch (COMException) { }
        }
        catch (COMException) { }
        if (core != null)
            live["media"].Add(new Track("web." + identity, null, core, active: live["media"].Any(t => t.Active)));
        try
        {
            using var policy = new GuideOutputs();
            foreach (var k in live.Keys) if (live[k].OrderByDescending(t => t.Active).FirstOrDefault(t => t.Pid > 0) is { } track)
                    try { selected[k] = policy.Selected(track.Pid); } catch (COMException) { }
        }
        catch { }
        CheckRoutes();
    }
    public void Change(string target, string action, int value)
    {
        if (action == "level" && target == "game")
        {
            Balance(0);
            foreach (var t in Current("game")) manual.Add(t.Id);
        }
        var todo = new List<(Track t, bool? mute, int? level)>();
        void Add(string k, bool? mute, int? level)
        {
            var list = Current(k).Where(t => level == null || t.Level != null).ToArray();
            if (list.Length == 0)
                throw new IOException("Separate audio is unavailable. Start playback or use the app’s own controls.");
            // The built-in player stays muted across Windows session/device changes.
            bool web = list.Any(t => t.Web);
            foreach (var t in list) if (!web || t.Web || mute == false && t.Mute) todo.Add((t, mute, level));
        }
        if (action == "preset" && target is "game" or "media" or "both") { Add("game", target == "media", null); Add("media", target == "game", null); }
        else if (action == "mute") Add(target, !Status(target).muted, null);
        else if (action == "silence" || action == "unmute") Add(target, action == "silence", null);
        else if (action == "level") Add(target, null, Math.Clamp(value, 0, 100));
        else throw new IOException("Audio action unavailable.");
        var undo = new Stack<Action>();
        try
        {
            foreach (var (t, mute, level) in todo)
            {
                var old = t.Mute; var vol = t.Level;
                if (!changed.TryGetValue(t.Id, out var c)) changed[t.Id] = c = new();
                if (mute != null && (c.lastMute == null || old != c.lastMute)) c.mute = old;
                if (level != null && (c.lastLevel == null || vol != c.lastLevel)) c.level = vol;
                var prevM = c.lastMute; var prevL = c.lastLevel;
                undo.Push(() => { t.Write(mute != null ? old : null, level != null ? vol : null); c.lastMute = prevM; c.lastLevel = prevL; });
                t.Write(mute, level); if (mute != null) c.lastMute = mute; if (level != null) c.lastLevel = level;
            }
        }
        catch { while (undo.TryPop(out var step)) try { step(); } catch { } throw; }
    }
    // Keep automatic changes separate from manual Guide adjustments. If the
    // player changes a level elsewhere, leave that channel alone until unpaired.
    readonly Dictionary<string, (int before, int set)> reduced = [];
    readonly HashSet<string> manual = [];
    public static int Limit(int level, int cap) => cap > 0 ? Math.Min(level, cap) : level;
    public bool Active(string role) => Current(role).Any(t => t.Active);
    public void Balance(int cap)
    {
        var tracks = Current("game").ToArray();
        foreach (var t in tracks) try
            {
                if (t.Level is not int level) continue;
                int prior = level;
                if (reduced.TryGetValue(t.Id, out var saved))
                {
                    if (saved.set != level) { manual.Add(t.Id); reduced.Remove(t.Id); continue; }
                    prior = saved.before;
                }
                int next = Limit(prior, t.Active && !t.Mute && !manual.Contains(t.Id) ? cap : 0);
                if (level != next) t.Write(null, next);
                if (next != prior) reduced[t.Id] = (prior, next); else reduced.Remove(t.Id);
            }
            catch (Exception e) when (e is COMException or IOException) { }
    }
    public bool Restore()
    {
        Balance(0); reduced.Clear(); manual.Clear();
        bool ok = true;
        foreach (var role in assigned.Keys) ReleaseDuplicates(role);
        assigned.Clear(); duplicates.Clear();
        foreach (var t in live.Values.SelectMany(x => x)) if (changed.Remove(t.Id, out var c))
            {
                try { t.Write(c.lastMute == t.Mute ? c.mute : null, c.lastLevel == t.Level ? c.level : null); } catch { ok = false; }
            }
        changed.Clear(); Clear(); return ok;
    }
    public bool Dirty => changed.Count != 0 || reduced.Count != 0 || Routing;
}
