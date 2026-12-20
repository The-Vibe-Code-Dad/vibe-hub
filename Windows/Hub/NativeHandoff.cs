using System.Windows.Automation;

sealed record NativeHandoff(string engine, string directory, string target, string version, string? disc)
{
    delegate bool Visit(nint w, nint data);
    [DllImport("user32")] static extern bool EnumWindows(Visit cb, nint data);
    [DllImport("user32")] static extern bool IsWindowVisible(nint w);
    [DllImport("user32")] static extern bool IsWindowEnabled(nint w);
    [DllImport("user32")] static extern bool IsHungAppWindow(nint w);
    [DllImport("user32")] static extern bool ShowWindowAsync(nint w, int command);
    [DllImport("user32", CharSet = CharSet.Unicode)] static extern int GetWindowText(nint w, StringBuilder text, int n);
    [DllImport("user32", CharSet = CharSet.Unicode)] static extern int GetClassName(nint w, StringBuilder text, int n);
    [DllImport("user32")] static extern bool PostMessage(nint w, int message, nint wp, nint lp);

    public nint Window(Process game) => Windows(game, engine).render;
    // Qt can show an owned warning with the main window hidden or disabled.
    // Keep that window reachable without ever treating it as a save target.
    public static (nint render, nint prompt) Windows(Process game, string engine)
    {
        if (game.HasExited) return default;
        int pid = game.Id;
        nint selected = 0, prompt = 0;
        EnumWindows((w, _) =>
        {
            if (Native.Pid(w) != pid || !IsWindowVisible(w)) return true;
            var text = new StringBuilder(512); var cls = new StringBuilder(128);
            GetWindowText(w, text, text.Capacity); GetClassName(w, cls, cls.Capacity);
            bool enabled = IsWindowEnabled(w);
            if (enabled && prompt == 0 && text.Length > 0) prompt = w;
            if (!cls.ToString().StartsWith("Qt", StringComparison.Ordinal)) return true;
            string title = text.ToString();
            if (engine == "dolphin" ? title.StartsWith("Dolphin ") && title.Contains(" | ") : title.StartsWith("mGBA - "))
            {
                if (enabled) { selected = w; return false; }
            }
            return true;
        }, 0);
        return (selected, selected == 0 ? prompt : 0);
    }
    // Some Qt warnings disable the title-bar close button. Only acknowledge
    // Dolphin's invalid-disc message, never a generic confirmation or update.
    public static bool ClosePrompt(Process game, nint w)
    {
        bool StillPrompt() => w != 0 && !game.HasExited && Native.Pid(w) == game.Id && Windows(game, "dolphin").prompt == w;
        if (!StillPrompt() || IsHungAppWindow(w)) return false;
        var caption = new StringBuilder(64); GetWindowText(w, caption, caption.Capacity);
        if (caption.ToString() == "Warning") try
            {
                var window = AutomationElement.FromHandle(w);
                var label = window.FindFirst(TreeScope.Descendants, new PropertyCondition(AutomationElement.AutomationIdProperty, "qt_msgbox_label"));
                var message = label?.Current.Name ?? "";
                if (message.Contains("is an invalid GCM/ISO file", StringComparison.Ordinal))
                {
                    var ok = window.FindFirst(TreeScope.Descendants, new AndCondition(
                     new PropertyCondition(AutomationElement.ControlTypeProperty, ControlType.Button),
                     new PropertyCondition(AutomationElement.NameProperty, "OK")));
                    if (ok?.GetCurrentPattern(InvokePattern.Pattern) is InvokePattern invoke && StillPrompt())
                    {
                        invoke.Invoke(); return true;
                    }
                }
            }
            catch (Exception e) when (e is ElementNotAvailableException or COMException or InvalidOperationException or ArgumentException) { }
        return StillPrompt() && PostMessage(w, 0x10, 0, 0);
    }
    string[] Candidates(int slot)
    {
        string ext = engine == "dolphin" ? ".s" + slot.ToString("00") : ".ss" + slot;
        return Directory.GetFiles(directory, "*" + ext).Where(f => Path.GetExtension(f).Equals(ext, StringComparison.OrdinalIgnoreCase) &&
         (disc == null || Path.GetFileNameWithoutExtension(f).Equals(disc, StringComparison.OrdinalIgnoreCase))).ToArray();
    }
    // A remapped shortcut can load a state or invoke a different action.
    // Do not guess when the emulator has custom keyboard bindings.
    bool CustomKeys(string exe)
    {
        if (engine == "dolphin")
        {
            var file = Path.Combine(Path.GetDirectoryName(directory)!, "Config", "Hotkeys.ini");
            return File.Exists(file) && File.ReadLines(file).Any(line => line.Contains('=') &&
             (line.Contains("State", StringComparison.OrdinalIgnoreCase) ||
              System.Text.RegularExpressions.Regex.IsMatch(line, @"\bF[1-8]\b", System.Text.RegularExpressions.RegexOptions.IgnoreCase)));
        }
        var folder = Path.GetDirectoryName(exe)!;
        var home = File.Exists(Path.Combine(folder, "portable.ini")) ? folder :
         Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "mGBA");
        var qt = Path.Combine(home, "qt.ini");
        if (!File.Exists(qt)) return false;
        bool keys = false;
        foreach (var line in File.ReadLines(qt))
        {
            if (line.TrimStart().StartsWith('[')) keys = line.Trim().Equals("[shortcutKey]", StringComparison.OrdinalIgnoreCase);
            else if (keys && line.Contains('=') && (line.Contains("state", StringComparison.OrdinalIgnoreCase) ||
             line.Contains("Shift+F", StringComparison.OrdinalIgnoreCase))) return true;
        }
        return false;
    }
    static bool Held(int key) => (Native.GetAsyncKeyState(key) & 0x8000) != 0;
    static async Task Shortcut(int slot, Func<bool> active)
    {
        byte key = (byte)(111 + slot), scan = (byte)(58 + slot);
        if (!active()) throw new IOException("The emulator lost focus before saving. Return to the game and try again.");
        if (Held(16) || Held(17) || Held(18) || Held(91) || Held(92) || Held(key))
            throw new IOException("Release keyboard shortcuts and keep the emulator in focus, then retry.");
        // Qt and Dolphin's polled input need a short overlap. Never send a function
        // key after another window has taken focus. Always release our own keys.
        Native.keybd_event(160, 42, 0, 0);
        try
        {
            await Task.Delay(90);
            if (!active()) throw new IOException("The emulator lost focus before saving.");
            Native.keybd_event(key, scan, 0, 0);
            try { await Task.Delay(142); } finally { Native.keybd_event(key, scan, 2, 0); }
        }
        finally { Native.keybd_event(160, 42, 2, 0); }
    }
    public async Task<bool> SaveAndExit(Process game, Func<bool> valid, Action? onSaved)
    {
        string exe = game.MainModule?.FileName ?? "";
        if (NativeState.Engine(exe) != engine || NativeState.VersionOf(exe) != version)
            throw new IOException("The emulator changed. Save manually before switching.");
        Directory.CreateDirectory(directory);
        if (File.GetAttributes(directory).HasFlag(FileAttributes.ReparsePoint))
            throw new IOException("The state folder was redirected. Save manually.");
        // A game may have changed inside the emulator. A slot must be free across
        // this whole directory, even if a disc ID was inferred from a filename.
        int FreeSlot() => Enumerable.Range(1, 8).Reverse().FirstOrDefault(i =>
        {
            var ext = engine == "dolphin" ? ".s" + i.ToString("00") : ".ss" + i;
            return !Directory.EnumerateFileSystemEntries(directory, "*" + ext).Any();
        });
        const string full = "No free save slot from 1 to 8. Save and quit manually.";
        if (FreeSlot() == 0) throw new IOException(full);
        if (CustomKeys(exe)) throw new IOException("Custom emulator shortcuts detected. Save and quit manually or restore the default save shortcuts.");
        nint window = 0;
        for (int i = 0; i < 50 && valid() && !game.HasExited; i++)
        {
            window = Window(game); if (window != 0) break;
            await Task.Delay(100);
        }
        bool StillGame() => valid() && !game.HasExited && window != 0 && Native.Pid(window) == game.Id && Window(game) == window;
        bool Active() => Native.GetForegroundWindow() == window && StillGame() && !Native.IsIconic(window) && !IsHungAppWindow(window);
        if (!StillGame()) throw new IOException("Open the game window and finish any emulator prompts before switching.");
        if (IsHungAppWindow(window)) throw new IOException("The emulator is not responding. No checkpoint was requested. Return to Hub and wait for it to recover.");
        var fg = Native.Pid(Native.GetForegroundWindow());
        if (fg != Environment.ProcessId && fg != game.Id)
            throw new IOException("Return to VibeHub before saving the game.");
        // Don't block the Hub UI on a minimized emulator's message loop.
        if (Native.IsIconic(window)) ShowWindowAsync(window, 9);
        for (int i = 0; i < 12 && !Active() && StillGame(); i++)
        {
            var now = Native.GetForegroundWindow();
            if (IsHungAppWindow(window) || (now != 0 && now != window && Native.Pid(now) != Environment.ProcessId)) break;
            if (now != window && !Native.IsIconic(window)) Native.SetForegroundWindow(window);
            await Task.Delay(100);
        }
        if (!Active()) throw new IOException("Couldn’t focus the emulator. Return to the game, then try again.");
        await Task.Delay(650);
        // Never replace a player's numbered save. Reserve a vacant slot only for
        // the time it takes to copy its verified contents into the private archive.
        int slot = FreeSlot();
        if (slot == 0) throw new IOException(full);
        await Shortcut(slot, Active);
        string? candidate = null;
        for (int i = 0; i < 52 && StillGame(); i++)
        {
            await Task.Delay(150);
            var results = Candidates(slot);
            if (results.Length > 1) throw new IOException("Several new states appeared. Save manually to avoid mixing up games.");
            if (results.Length == 0) continue;
            var f = new FileInfo(results[0]);
            if (!f.Exists || f.Length == 0 || f.Attributes.HasFlag(FileAttributes.ReparsePoint)) continue;
            long bytes = f.Length; var time = f.LastWriteTimeUtc; await Task.Delay(380); f.Refresh();
            if (!f.Exists || f.Length != bytes || f.LastWriteTimeUtc != time) continue;
            try
            {
                using var read = File.OpenRead(f.FullName);
                if (!NativeState.Valid(engine, f.FullName, engine == "dolphin" ? Path.GetFileNameWithoutExtension(f.Name) : null)) continue;
                candidate = f.FullName; break;
            }
            catch (IOException) { }
        }
        if (candidate == null || !StillGame()) throw new IOException("No verified emulator checkpoint. Check the default Shift + F1–F8 save shortcuts. Save and quit manually if needed.");
        string? id = engine == "dolphin" ? Path.GetFileNameWithoutExtension(candidate) : null;
        await Task.Run(() => NativeState.Commit(engine, candidate, target, version, id));
        onSaved?.Invoke();
        if (!StillGame() || !PostMessage(window, 0x10, 0, 0))
            throw new IOException("Checkpoint saved. Close the game in the emulator.");
        using var timeout = new CancellationTokenSource(9500);
        try { await game.WaitForExitAsync(timeout.Token); }
        catch (OperationCanceledException) { throw new IOException("Checkpoint saved. Finish closing the emulator before switching."); }
        if (game.ExitCode != 0) throw new IOException("The emulator exited unexpectedly. The recovery copy was retained.");
        // Never remove an existing or subsequently changed manual state.
        try
        {
            if (NativeState.Verified(engine, target) && File.Exists(candidate) &&
               new FileInfo(candidate).Length == new FileInfo(target).Length && NativeState.SameFile(candidate, target)) File.Delete(candidate);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { Env.Log(e); }
        return true;
    }
}
