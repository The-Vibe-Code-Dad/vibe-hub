static class Trial
{
    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    struct Start { public int cb; public string? reserved, desktop, title; public uint x, y, w, h, c, r, attr, flags; public ushort show, count; public nint info, stdin, stdout, stderr; }
    [StructLayout(LayoutKind.Sequential)] struct Proc { public nint process, thread; public int pid, tid; }
    [DllImport("user32.dll", CharSet = CharSet.Unicode, SetLastError = true)] static extern nint CreateDesktop(string name, string? device, nint mode, int flags, int desired, nint security);
    [DllImport("user32.dll")] static extern bool CloseDesktop(nint h);
    [DllImport("user32.dll")] static extern nint GetThreadDesktop(uint thread);
    [DllImport("kernel32.dll")] static extern uint GetCurrentThreadId();
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern bool GetUserObjectInformation(nint obj, int index, StringBuilder text, int n, out int len);
    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)] static extern bool CreateProcess(string app, StringBuilder args, nint procAttr, nint threadAttr, bool inheritHandles, uint flags, nint env, string directory, ref Start startup, out Proc info);
    [DllImport("kernel32.dll")] static extern bool CloseHandle(nint h);
    [DllImport("kernel32.dll")] static extern uint WaitForSingleObject(nint handle, uint ms);
    [DllImport("kernel32.dll")] static extern bool GetExitCodeProcess(nint proc, out int code);
    public static string Root = Environment.GetEnvironmentVariable("WINGAMES")!;

    static string Output => Env.PathOf("report.log");

    public static void Log(string message) => File.AppendAllText(Output, message + Environment.NewLine);
    public static int RunHidden()
    {
        var name = "PrivateHub_" + Guid.NewGuid().ToString("N");
        var target = CreateDesktop(name, null, 0, 0, 0x1ff, 0);
        if (target == 0) throw new System.ComponentModel.Win32Exception();
        try
        {
            Start si = new() { cb = Marshal.SizeOf<Start>(), desktop = name, flags = 1, show = 0 };
            var exe = Environment.ProcessPath!;
            if (!CreateProcess(exe, new($"\"{exe}\" --isolated {name}"), 0, 0, false, 0x08000000, 0, Root, ref si, out var info))
                throw new System.ComponentModel.Win32Exception();
            try
            {
                int pos = 0;
                while (WaitForSingleObject(info.process, 400) == 258)
                {
                    if (!File.Exists(Output)) continue;
                    try { using var f = new FileStream(Output, FileMode.Open, FileAccess.Read, FileShare.ReadWrite); using var r = new StreamReader(f); var s = r.ReadToEnd(); Console.Write(s[pos..]); pos = s.Length; } catch (IOException) { }
                }
                if (File.Exists(Output)) Console.Write(File.ReadAllText(Output)[pos..]);
                if (!GetExitCodeProcess(info.process, out var code)) throw new System.ComponentModel.Win32Exception();
                return code;
            }
            finally { CloseHandle(info.thread); CloseHandle(info.process); }
        }
        finally { CloseDesktop(target); }
    }
    public static bool Private(string expected)
    {
        var actual = new StringBuilder(256);
        return expected.StartsWith("PrivateHub_") && GetUserObjectInformation(GetThreadDesktop(GetCurrentThreadId()), 2, actual, 512, out _) && actual.ToString() == expected;
    }
}
