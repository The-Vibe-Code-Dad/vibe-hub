// Use the private child window's own menu actions. Never send a desktop-wide key.
// Fullscreen windows have no attached menu. Read the program's compiled-in
// English menu as data only, without loading or executing any of its code.
static class RetroMenu
{
    const int MenuType = 4, ByPosition = 0x400, Command = 0x111;
    const uint AsImageResourceAndData = 0x22;
    delegate bool ResourceCallback(nint module, nint type, nint name, nint context);
    [DllImport("kernel32", CharSet = CharSet.Unicode)] static extern nint LoadLibraryEx(string file, nint unused, uint flags);
    [DllImport("kernel32")] static extern bool FreeLibrary(nint module);
    [DllImport("kernel32", CharSet = CharSet.Unicode)] static extern bool EnumResourceNames(nint module, nint type, ResourceCallback f, nint context);
    [DllImport("user32", CharSet = CharSet.Unicode)] static extern nint LoadMenu(nint module, nint name);
    [DllImport("user32")] static extern bool DestroyMenu(nint menu);
    [DllImport("user32")] static extern int GetMenuItemCount(nint menu);
    [DllImport("user32")] static extern nint GetSubMenu(nint menu, int index);
    [DllImport("user32")] static extern int GetMenuItemID(nint menu, int index);
    [DllImport("user32", CharSet = CharSet.Unicode)] static extern int GetMenuString(nint menu, int index, StringBuilder text, int capacity, int flags);
    [DllImport("user32", CharSet = CharSet.Unicode)] static extern int GetClassName(nint h, StringBuilder name, int max);
    [DllImport("user32", CharSet = CharSet.Unicode)] static extern bool PostMessage(nint h, int msg, nint w, nint l);
    [DllImport("user32", CharSet = CharSet.Unicode)] static extern nint SendMessageTimeout(nint h, int msg, nint w, nint l, uint flags, uint timeout, out nuint result);
    static IEnumerable<(int id, string text)> Commands(nint menu, int depth = 0)
    {
        if (menu == 0 || depth > 6) yield break;
        int count = Math.Min(GetMenuItemCount(menu), 128);
        for (int i = 0; i < count; i++)
        {
            var sub = GetSubMenu(menu, i);
            if (sub != 0) { foreach (var part in Commands(sub, depth + 1)) yield return part; continue; }
            int id = GetMenuItemID(menu, i);
            if (id <= 0 || id > 65535) continue;
            var label = new StringBuilder(128);
            if (GetMenuString(menu, i, label, label.Capacity, ByPosition) > 0)
                yield return (id, label.ToString().Split('\t')[0].Replace("&", "").Trim());
        }
    }
    static (int auto, int save) Find(string path)
    {
        var module = LoadLibraryEx(path, 0, AsImageResourceAndData);
        if (module == 0) return default;
        (int auto, int save) actions = default;
        try
        {
            EnumResourceNames(module, MenuType, (owner, type, name, context) =>
            {
                var menu = LoadMenu(owner, name);
                if (menu == 0) return true;
                try
                {
                    var list = Commands(menu).ToArray();
                    int slot = list.FirstOrDefault(c => c.text.Equals("-1 (Auto)", StringComparison.OrdinalIgnoreCase)).id;
                    int save = list.FirstOrDefault(c => c.text.Equals("Save State", StringComparison.OrdinalIgnoreCase)).id;
                    if (slot == 0 || save == 0 || slot == save) return true;
                    actions = (slot, save);
                    return false;
                }
                finally { DestroyMenu(menu); }
            }, 0);
            return actions;
        }
        finally { FreeLibrary(module); }
    }
    delegate bool WindowCallback(nint window, nint context);
    [DllImport("user32")] static extern bool EnumWindows(WindowCallback callback, nint context);
    // Verbose builds can also own a console. Never send a save or quit request there.
    public static nint Window(Process process)
    {
        nint result = 0;
        if (process.HasExited) return 0;
        int pid = process.Id;
        EnumWindows((window, _) =>
        {
            if (Native.Pid(window) != pid) return true;
            var name = new StringBuilder(128);
            GetClassName(window, name, name.Capacity);
            if (!name.ToString().Equals("RetroArch", StringComparison.OrdinalIgnoreCase)) return true;
            result = window; return false;
        }, 0);
        return result;
    }
    public static bool Close(Process process)
    {
        var w = Window(process);
        return w != 0 && !process.HasExited && Native.Pid(w) == process.Id && PostMessage(w, 0x10, 0, 0);
    }
    public static bool Save(Process process)
    {
        try
        {
            process.Refresh();
            var window = Window(process);
            if (window == 0 || process.HasExited || Native.Pid(window) != process.Id) return false;
            var name = new StringBuilder(128);
            GetClassName(window, name, name.Capacity);
            var path = process.MainModule?.FileName;
            if (path == null || !name.ToString().Equals("RetroArch", StringComparison.OrdinalIgnoreCase) ||
               !Path.GetFileName(path).Equals("retroarch.exe", StringComparison.OrdinalIgnoreCase)) return false;
            var commands = Find(path);
            if (commands.save == 0 || Native.Pid(window) != process.Id) return false;
            // Select the auto slot even if the player changed manual slots during play.
            if (SendMessageTimeout(window, Command, commands.auto, 0, 2, 1500, out _) == 0) return false;
            return !process.HasExited && Native.Pid(window) == process.Id && PostMessage(window, Command, commands.save, 0);
        }
        catch (Exception ex) when (ex is InvalidOperationException or System.ComponentModel.Win32Exception or IOException) { return false; }
    }
}
