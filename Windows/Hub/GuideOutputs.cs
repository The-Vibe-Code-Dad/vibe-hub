// The Windows mixer uses a per-executable render preference. Windows has no
// public setter for another desktop app. Bind only known AudioPolicyConfig
// interfaces, and keep the mixer shortcut available on unsupported builds.
// ABI reference: github.com/File-New-Project/EarTrumpet/tree/master/EarTrumpet/Interop/MMDeviceAPI
sealed class GuideOutputs : IDisposable
{
    const string Prefix = @"\\?\SWD#MMDEVAPI#", Suffix = "#{e6327cad-dcec-4949-ae8a-991e976a79d2}";
    [DllImport("combase", CharSet = CharSet.Unicode, ExactSpelling = true)] static extern int WindowsCreateString(string s, int length, out nint value);
    [DllImport("combase")] static extern int WindowsDeleteString(nint value);
    [DllImport("combase")] static extern nint WindowsGetStringRawBuffer(nint value, out int length);
    [DllImport("combase")] static extern int RoGetActivationFactory(nint name, ref Guid iid, out nint factory);
    [UnmanagedFunctionPointer(CallingConvention.StdCall)] delegate int Put(nint self, int pid, int flow, int role, nint id);
    [UnmanagedFunctionPointer(CallingConvention.StdCall)] delegate int Fetch(nint self, int pid, int flow, int role, out nint id);
    nint factory;
    readonly Put put;
    readonly Fetch fetch;
    static nint HString(string text)
    {
        Marshal.ThrowExceptionForHR(WindowsCreateString(text, text.Length, out var h));
        return h;
    }
    public GuideOutputs()
    {
        var cls = HString("Windows.Media.Internal.AudioPolicyConfig");
        try
        {
            foreach (var id in new[] { "ab3d4648-e242-459f-b02f-541c70306324", "2a59116d-6c4f-45e0-a74f-707e3fef9258" })
            {
                var guid = new Guid(id);
                if (RoGetActivationFactory(cls, ref guid, out factory) >= 0 && factory != 0) break;
            }
            if (factory == 0) throw new NotSupportedException();
            var table = Marshal.ReadIntPtr(factory);
            // IInspectable (6), 19 earlier Windows methods, then Set/Get.
            put = Marshal.GetDelegateForFunctionPointer<Put>(Marshal.ReadIntPtr(table, 25 * IntPtr.Size));
            fetch = Marshal.GetDelegateForFunctionPointer<Fetch>(Marshal.ReadIntPtr(table, 26 * IntPtr.Size));
        }
        catch { Dispose(); throw; }
        finally { WindowsDeleteString(cls); }
    }
    public void Dispose() { if (factory != 0) { Marshal.Release(factory); factory = 0; } }
    string Read(int pid, int role)
    {
        int hr = fetch(factory, pid, 0, role, out var str);
        try
        {
            if (hr == unchecked((int)0x80070490)) return "";
            Marshal.ThrowExceptionForHR(hr);
            if (str == 0) return "";
            var p = WindowsGetStringRawBuffer(str, out int length);
            return Marshal.PtrToStringUni(p, length) ?? "";
        }
        finally { if (str != 0) WindowsDeleteString(str); }
    }
    public string Selected(int pid)
    {
        var raw = Read(pid, 1);
        return raw.StartsWith(Prefix, StringComparison.OrdinalIgnoreCase) && raw.EndsWith(Suffix, StringComparison.OrdinalIgnoreCase) ? raw[Prefix.Length..^Suffix.Length] : raw;
    }
    void Write(int pid, int role, string raw)
    {
        var str = raw.Length == 0 ? 0 : HString(raw);
        try { Marshal.ThrowExceptionForHR(put(factory, pid, 0, role, str)); } finally { if (str != 0) WindowsDeleteString(str); }
    }
    public Action Assign(int pid, string endpoint)
    {
        using var process = Process.GetProcessById(pid);
        long born = process.StartTime.Ticks;
        string raw = endpoint == "" ? "" : Prefix + endpoint + Suffix;
        string[] before = [Read(pid, 0), Read(pid, 1)];
        void Undo()
        {
            using var p = Process.GetProcessById(pid);
            if (p.StartTime.Ticks != born) return;
            for (int role = 0; role <= 1; role++) if (Read(pid, role).Equals(raw, StringComparison.OrdinalIgnoreCase)) Write(pid, role, before[role]);
        }
        try
        {
            for (int role = 0; role <= 1; role++)
            {
                if (process.HasExited) throw new IOException("Playback ended.");
                Write(pid, role, raw);
                if (!Read(pid, role).Equals(raw, StringComparison.OrdinalIgnoreCase)) throw new IOException("Device setting was refused.");
            }
            return Undo;
        }
        catch { try { Undo(); } catch { } throw; }
    }
}
