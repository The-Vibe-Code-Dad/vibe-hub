// Read cached Windows device properties only. A paired Bluetooth device can
// remain "present" for days after it disconnects. Its container must also own
// the sole active gamepad HID collection before we use the reported charge.
static class BluetoothPower
{
    [StructLayout(LayoutKind.Sequential)]
    readonly struct Key(Guid id, uint pid)
    {
        public readonly Guid id = id;
        public readonly uint pid = pid;
    }
    static readonly Key Container = new(new Guid("8c7ed206-3f8a-4827-b3ab-ae9e1faefc6c"), 2);
    static readonly Key HardwareIds = new(new Guid("a45c254e-df1c-4efd-8020-67d146a850e0"), 3);
    static readonly Key Percentage = new(new Guid("104ea319-6ee2-4701-bd47-8ddbf425bbe5"), 2);
    const uint PresentByEnumerator = 0x101;
    [DllImport("cfgmgr32", CharSet = CharSet.Unicode, ExactSpelling = true)]
    static extern int CM_Get_Device_ID_List_SizeW(out uint count, string filter, uint flags);
    [DllImport("cfgmgr32", CharSet = CharSet.Unicode, ExactSpelling = true)]
    static extern int CM_Get_Device_ID_ListW(string filter, [Out] char[] buffer, uint count, uint flags);
    [DllImport("cfgmgr32", CharSet = CharSet.Unicode, ExactSpelling = true)]
    static extern int CM_Locate_DevNodeW(out uint node, string id, uint flags);
    [DllImport("cfgmgr32", ExactSpelling = true)]
    static extern int CM_Get_DevNode_PropertyW(uint node, in Key key, out uint type, [Out] byte[] buffer, ref uint count, uint flags);
    static IEnumerable<uint> Present(string bus)
    {
        if (CM_Get_Device_ID_List_SizeW(out var size, bus, PresentByEnumerator) != 0 || size is < 2 or > 1048576) yield break;
        var ids = new char[size];
        if (CM_Get_Device_ID_ListW(bus, ids, size, PresentByEnumerator) != 0) yield break;
        foreach (var id in new string(ids).Split('\0', StringSplitOptions.RemoveEmptyEntries))
            if (CM_Locate_DevNodeW(out var node, id, 0) == 0) yield return node;
    }
    static byte[]? Property(uint node, Key key, uint expectedType, uint size)
    {
        byte[] data = new byte[size];
        return CM_Get_DevNode_PropertyW(node, key, out var type, data, ref size, 0) == 0 && type == expectedType && size <= data.Length
          ? data.AsSpan(0, (int)size).ToArray() : null;
    }
    static Guid Identity(uint n) => Property(n, Container, 13, 16) is { Length: 16 } bytes ? new Guid(bytes) : Guid.Empty;
    public static int? Read()
    {
        try
        {
            Guid active = Guid.Empty;
            foreach (var hid in Present("HID"))
            {
                if (Property(hid, HardwareIds, 0x2012, 4096) is not { } raw) continue;
                var ids = Encoding.Unicode.GetString(raw);
                if (!ids.Contains("HID_DEVICE_SYSTEM_GAME", StringComparison.OrdinalIgnoreCase) &&
                   !ids.Contains("HID_DEVICE_UP:0001_U:0005", StringComparison.OrdinalIgnoreCase)) continue;
                var id = Identity(hid);
                if (id == Guid.Empty || active != Guid.Empty && active != id) return null;
                active = id;
            }
            if (active == Guid.Empty) return null;
            foreach (var bus in new[] { "BTHLE", "BTHENUM" })
                foreach (var n in Present(bus))
                    if (Identity(n) == active && Property(n, Percentage, 3, 1) is [byte p] && p <= 100) return p;
        }
        catch { /* Older Windows builds may lack these properties. */ }
        return null;
    }
}
