using System.Text.RegularExpressions;

partial class Hub
{
    readonly ResumeStore store = new(Env.Data);
    readonly Dictionary<string, string> previews = new();
    readonly Dictionary<string, byte[]> embedded = new();
    bool reconnected;
    static long Stamp(string path) => new DateTimeOffset(File.GetLastWriteTimeUtc(path)).ToUnixTimeMilliseconds();
    void FinishPreview(GameSession s)
    {
        var capture = s.preview;
        s.preview = null; s.capturedWindow = 0;
        if (capture == null) return;
        try
        {
            if (capture.latest is byte[] image) store.ReplacePreview(s.owner, s.game.id, image);
        }
        catch (Exception e) { Env.Log(e); }
        try { capture.Dispose(); } catch (Exception e) { Env.Log(e); }
    }
    readonly Dictionary<string, (long size, long ticks, bool valid)> checkpointChecks = new();
    bool Damaged(ResumeSave? save, bool live)
    {
        if (live || save == null || save.shared || save.mode is not ("retro" or "dolphin" or "mgba")) return false;
        var f = new FileInfo(save.file);
        if (!checkpointChecks.TryGetValue(save.file, out var check) || check.size != f.Length || check.ticks != f.LastWriteTimeUtc.Ticks)
            checkpointChecks[save.file] = check = (f.Length, f.LastWriteTimeUtc.Ticks, save.mode == "retro" ? StateCheck.Valid(save.file) : NativeState.Verified(save.mode, save.file));
        return !check.valid;
    }
    object ResumeMeta(JsonNode data)
    {
        string owner = data.S("owner"); var results = new Dictionary<string, object>();
        if (data["ids"] is not JsonArray ids) return results;
        foreach (var token in ids.Take(4))
        {
            string id = token?.ToString() ?? "";
            if (!lib.games.TryGetValue(id, out var g) || g.kind == "app") continue;
            try
            {
                var save = store.Find(owner, g, cfg);
                var live = sessions.Any(s => !s.opening && s.owner == owner && s.game.id == id);
                string preview = store.Preview(owner, id);
                var hasCapture = data.B("capture", true) && File.Exists(preview);

                string picture = save?.picture ?? "";
                string image = "";
                if ((!live || !hasCapture) && save != null && picture == "" && ResumeStore.Embedded(save.file) is { } pic)
                {
                    var key = Library.Id(owner + "|" + id + "|embedded|" + save.written).ToLowerInvariant() + pic.ext;
                    if (embedded.Count >= 8 && !embedded.ContainsKey(key)) embedded.Remove(embedded.Keys.First());
                    embedded[key] = pic.image; image = "/media/" + key;
                }
                bool usePreview = hasCapture && image == "" && (live || picture == "");
                if (usePreview) picture = preview;
                else if (!live && hasCapture && save != null && save.written >= Stamp(preview) && (picture != "" || image != ""))
                {
                    // A newer native save thumbnail supersedes our temporary game-window preview.
                    try { File.Delete(preview); } catch (IOException) { } catch (UnauthorizedAccessException) { }
                }
                if (image == "" && picture != "")
                {
                    var key = Library.Id(owner + "|" + id + "|" + picture + "|" + Stamp(picture)).ToLowerInvariant() + Path.GetExtension(picture).ToLowerInvariant();
                    foreach (var stale in previews.Where(x => x.Value == picture).Select(x => x.Key).ToList()) previews.Remove(stale);
                    previews[key] = picture; image = "/media/" + key;
                }
                results[id] = new { image, damaged = Damaged(save, live), shared = save?.shared ?? false, incompatible = save?.incompatible ?? false, linked = store.HasLink(owner, id), save = save?.written ?? 0, mode = save?.mode ?? "", file = Path.GetFileName(save?.file), capture = usePreview };
            }
            catch (Exception e) { Env.Log(e); }
        }
        return results;
    }
    public override void Open()
    {
        ParkGuide();
        var fg = Native.GetForegroundWindow(); var pid = Native.Pid(fg);
        var current = sessions.FirstOrDefault(s => !s.opening && s.game.kind != "app" && (s.proc?.Id == pid || s.runtime?.Pid == pid && s.runtime.Valid));
        if (current != null)
        {
            current.last = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
            FinishPreview(current); current.focused = false; KeepRunning();
            // Never terminate or freeze the game's process. Supported emulators pause on focus loss.
            Native.ShowWindow(fg, 6);
        }
        base.Open();
        if (current != null && Owns(current)) Send(new { parked = true, session = current.Info(), end = false });
    }
    async Task<bool> PendingDolphin(GameSession s, string action)
    {
        if (!s.opening || s.proc == null || s.proc.HasExited) throw new IOException("The launch changed. Check the game again.");
        var (render, prompt) = NativeHandoff.Windows(s.proc, "dolphin");
        if (render != 0) throw new IOException("The game opened. Save and quit in Dolphin.");
        if (action == "clear" && s.needsCheck)
        {
            // The player confirmed the launch failed. Never kill an emulator, mark
            // progress, or schedule a backup for an unverified window.
            sessions.Remove(s); KeepRunning(); s.proc.Dispose();
            Send(new { session = s.Info(), end = true }); return true;
        }
        if (prompt == 0 || s.proc.HasExited || Native.Pid(prompt) != s.proc.Id)
            throw new IOException("Dolphin has no window yet. Wait a moment or clear the failed launch.");
        if (action == "show") { Native.Restore(prompt); return true; }
        if (action is "" or "cancel")
        {
            s.cancelling = true;
            using var proc = Process.GetProcessById(s.proc.Id);
            if (proc.StartTime == s.proc.StartTime && await Task.Run(() => NativeHandoff.ClosePrompt(proc, prompt))) return true;
            s.cancelling = false;
        }
        throw new IOException("Dolphin could not close. Select Show Dolphin and dismiss the prompt.");
    }
    record Running(string owner, string id, string key, int pid, long start, long begin, long played, long last, bool capture, Title? game = null, bool managed = false, bool? automatic = null, string? backupTitle = null, string? engine = null, string? version = null, bool? opening = null);
    void KeepRunning()
    {
        var games = new List<Running>();
        foreach (var s in sessions)
        {
            if (s.game.kind == "app") continue;
            try
            {
                if (s.proc?.HasExited == true) continue;
                games.Add(new(s.owner, s.game.id, s.key, s.proc?.Id ?? 0, s.proc?.StartTime.ToUniversalTime().Ticks ?? 0, s.begin, s.played, s.last, s.capture, s.game, s.slot != null, s.backup != null, s.backup, s.dolphin ? "dolphin" : s.native?.engine, s.native?.version, s.opening));
            }
            catch (Exception e) { Env.Log(e); }
        }
        try { Env.Save("running.json", games); } catch (Exception e) { Env.Log(e); }
    }
    void Reconnect()
    {
        if (reconnected) return;
        RestoreJobs(); reconnected = true;
        try
        {
            Dictionary<string, Title>? cached = null;
            bool stale = false;
            foreach (var item in Env.Load("running.json")?.Deserialize<List<Running>>() ?? [])
            {
                if (item.game == null && cached == null) cached = Env.Load("catalog.json")?.Deserialize<Dictionary<string, Title>>();
                var g = item.game ?? cached?.GetValueOrDefault(item.id) ?? lib.games.GetValueOrDefault(item.id);
                if (g == null || g.id != item.id || g.kind == "app" || item.pid == Environment.ProcessId) continue;
                Process? p = null;
                try
                {
                    if (item.pid > 0)
                    {
                        try
                        {
                            p = Process.GetProcessById(item.pid);
                            if (p.HasExited || p.StartTime.ToUniversalTime().Ticks != item.start) { p.Dispose(); p = null; }
                            // GetProcessById alone cannot report an exit code after the process
                            // disappears. Keep its handle until MonitorGames disposes the session.
                            else _ = p.Handle;
                        }
                        catch (ArgumentException) { p = null; }
                    }
                    if (p == null && item.pid > 0 && g.kind != "steam") { stale = true; continue; }
                    var s = new GameSession(item.owner, g, p) { key = item.key, begin = item.begin, played = item.played, last = item.last, capture = item.capture };
                    s.dolphin = g.kind == "rom" && p != null && p.ProcessName.Equals("Dolphin", StringComparison.OrdinalIgnoreCase);
                    if (s.dolphin && item.opening != false && p != null)
                        s.opening = NativeHandoff.Windows(p, "dolphin").render == 0;
                    if (item.managed && g.kind == "rom" && p != null && string.Equals(Path.GetFileName(p.MainModule?.FileName), "retroarch.exe", StringComparison.OrdinalIgnoreCase))
                        s.slot = Path.Combine(store.Slot(s.owner, g), Path.GetFileNameWithoutExtension(g.path) + ".state.auto");
                    if (item.managed && item.engine is "dolphin" or "mgba" && g.kind == "rom" && p?.MainModule?.FileName is string exe &&
                       store.NativeSession(item.owner, g, exe) is { } native && item.engine == native.engine && item.version == native.version)
                    {
                        s.native = native; s.slot = native.target;
                    }
                    // Resolve the original owner's configured executable locally. Never run an
                    // executable path supplied in a session record or imported player backup.
                    var meta = Profiles.Get(Profiles.Read(), item.owner)["meta"]?[item.id];
                    if (item.automatic ?? meta.B("automatic"))
                    {
                        var title = (item.backupTitle ?? meta.S("backupTitle")).Trim();
                        if (title == "") title = g.name;
                        if (title.Length is > 0 and <= 300 && !title.StartsWith('-') && !title.Any(char.IsControl))
                        {
                            s.backup = title; s.tool = SetupFor(item.owner).ludusavi;
                        }
                    }
                    Guard(s); sessions.Add(s); p = null;
                }
                catch (Exception error)
                {
                    Env.Log(error);
                    if (p != null || g.kind == "steam")
                    {
                        var uncertain = new GameSession(item.owner, g, null) { key = item.key, begin = item.begin, played = item.played, last = item.last, needsCheck = true, dolphin = item.engine == "dolphin" };
                        sessions.Add(uncertain);
                    }
                }
                finally { p?.Dispose(); }
            }
            if (stale && !sessions.Any(s => s.needsCheck)) KeepRunning();
        }
        catch (Exception e) { Env.Log(e); }
    }
}
