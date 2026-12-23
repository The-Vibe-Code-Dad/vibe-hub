using System.Text.RegularExpressions;
using System.IO.Compression;
using System.Net.Http;
using System.Drawing.Imaging;
partial class Hub : Shell
{
    [STAThread]
    static void Main(string[] args)
    {
        if (args is ["--apply-update", var pid] && int.TryParse(pid, out int parent)) { UpdateInstaller.Run(parent); return; }
        Env.Run("Hub", () => new Hub());
    }
    Setup cfg = new();
    Library lib = new();
    readonly Controller controller = new();
    readonly Timer poll = new() { Interval = 18 };
    readonly Dictionary<string, string> custom = new();
    readonly string assets = Directory.CreateDirectory(Env.PathOf("Art")).FullName;
    static readonly HttpClient http = new() { Timeout = TimeSpan.FromSeconds(12), MaxResponseContentBufferSize = 12582912 };
    long nextStatus, boardDelay, driveScan; bool working, full;
    Rectangle saved;
    bool launchFull = Env.Load("launch.json").B("full", true);
    bool signIn = Environment.GetCommandLineArgs().Contains("--signin");
    class GameSession(string player, Title title, Process? process)
    {
        public string owner = player, key = Guid.NewGuid().ToString("N"); public Title game = title; public Process? proc = process;
        public long begin = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds(), played, updated = Environment.TickCount64, sent;
        public IDisposable? active;
        public long last;
        public bool capture = true, focused, busy, needsCheck, opening, cancelling;
        public string? slot, backup;
        // Dolphin shares one user directory per player, even without checkpoints.
        public bool dolphin;
        public NativeHandoff? native;
        public GuideWindow? runtime { get; set; }
        public string? tool;
        public nint capturedWindow;
        public GamePreview? preview;
        public GameRecord Info() => new(owner, key, game.id, game.name, begin, last, played / 1000, slot != null && !opening, proc == null || opening, needsCheck, dolphin ? "dolphin" : native?.engine ?? (game.kind == "steam" ? "steam" : slot != null ? "retro" : ""), opening);
    }
    static bool DolphinInUse(IEnumerable<GameSession> games, string owner) =>
     games.Any(session => session.dolphin && session.owner == owner);
    readonly List<GameSession> sessions = [];
    public Hub() : base("Hub")
    {
        var area = Screen.PrimaryScreen!.WorkingArea;
        ClientSize = new(Math.Min(area.Width - 60, 1550), Math.Min(area.Height - 75, 925)); MinimumSize = new(790, 545);
        if (launchFull)
        {
            var b = Screen.PrimaryScreen!.Bounds;
            StartPosition = FormStartPosition.Manual; Location = new Point(area.X + (area.Width - Width) / 2, area.Y + (area.Height - Height) / 2);
            saved = Bounds; FormBorderStyle = FormBorderStyle.None; Bounds = b; full = true;
        }
        poll.Tick += (_, _) => ReadController(); poll.Start();
        SetupGuide();
        FormClosing += (_, e) =>
        {
            if (organisingRoms && e.CloseReason == CloseReason.UserClosing)
            {
                e.Cancel = true;
                Send(new { notice = "Finish the ROM organiser before closing VibeHub." });
            }
        };
        FormClosed += (_, _) => CancelStartupScan();
        SetupUpdates();
        bool minimized = false;
        Resize += (_, _) =>
        {
            if (WindowState == FormWindowState.Minimized) { minimized = true; return; }
            if (!minimized) return;
            minimized = false;
            if (ready && currentPlayer != "" && !switching && !HasMedia) BeginInvoke(() => Send(new { reopened = true }));
        };
        events.Tick += async (_, _) =>
        {
            if (!ready) return;
            WatchMedia(); WatchPair();
            MonitorGames();
            CheckVideoLaunch();
            if (Environment.TickCount64 < settleVideoUntil) CheckInsetOrder();
            GuideTick();
            if (currentPlayer != "" && !switching && driveScan > 0 && Environment.TickCount64 >= driveScan && !working && !installing && draft == null)
            {
                driveScan = 0;
                try { Send(new { refresh = await Scan() }); } catch (Exception ex) { Env.Log(ex); }
            }
        };
        FormClosed += (_, _) => { ClearConnections(); DisposeMedia(); poll.Dispose(); controller.Dispose(); foreach (var s in sessions) { FinishPreview(s); s.active?.Dispose(); s.proc?.Dispose(); } };
        SetupGuideTray();
        Shown += (_, _) =>
        {
            if ((!signIn || Env.Startup("Pad")) && !Env.Active("PadAlive")) Env.Companion("Pad", true);
            if (full) Bounds = Screen.FromControl(this).Bounds;
            Activate(); view.Focus();
        };
    }
    protected override void WndProc(ref Message m)
    {
        if (m.Msg == 0x7e || m.Msg == 0x218 && m.WParam is 7 or 18) reflowAt = Environment.TickCount64 + 1250;
        if (m.Msg == 0x219 && (m.WParam == 0x8000 || m.WParam == 0x8004)) driveScan = Environment.TickCount64 + 1500;
        base.WndProc(ref m);
    }
    void ToggleFull()
    {
        if (!full) { WindowState = FormWindowState.Normal; saved = Bounds; FormBorderStyle = FormBorderStyle.None; Bounds = Screen.FromControl(this).Bounds; }
        else { FormBorderStyle = FormBorderStyle.Sizable; Bounds = saved; }
        full = !full;
    }
    bool tilePressed;
    void EndTilePress(bool released = false)
    {
        if (!tilePressed) return;
        tilePressed = false;
        Send(new { tilePress = released ? "up" : "cancel" });
    }
    void ReadController()
    {
        if (picking) return;
        if (GuideInput()) { EndTilePress(); poll.Interval = 16; return; }
        bool visible = Native.GetForegroundWindow() == Handle && WindowState != FormWindowState.Minimized;
        poll.Interval = visible ? 18 : 140; long now = Environment.TickCount64;
        bool connected = controller.Read(out var p);
        int edge = controller.Edges(connected ? p.Nav : 0);
        if (SuppressAppInput(connected, p)) { EndTilePress(); return; }
        if (waitForPickerRelease)
        {
            waitForPickerRelease = connected && p.Nav != 0;
            return;
        }
        if (ready && PairInput(connected, p)) { EndTilePress(); poll.Interval = 26; return; }
        if (!ready || !visible || !connected || controller.Changed) EndTilePress();
        if (!ready || !visible) return;
        if (controller.Changed || now >= nextStatus)
        {
            nextStatus = now + 1800;
            var battery = SystemInformation.PowerStatus;
            Send(new { status = true, connected, family = controller.Family, detected = controller.Detected, device = controller.DeviceName, slot = controller.index + 1, charge = connected && controller.SingleDevice ? (GuidePower.Read() ?? controller.Battery) : controller.Battery, pc = battery.BatteryChargeStatus.HasFlag(BatteryChargeStatus.NoSystemBattery) ? -1 : (int)(battery.BatteryLifePercent * 100), network = System.Net.NetworkInformation.NetworkInterface.GetIsNetworkAvailable() });
        }
        if (!connected) return;
        if (Env.Active("Board")) { EndTilePress(); boardDelay = now + 225; return; }
        if (now < boardDelay || (p.Keys & 48) == 48 || (p.Keys & 192) == 192) { EndTilePress(); return; }
        // Only tiles defer activation. Other buttons still respond on press.
        const int accept = 4096;
        if ((edge & ~accept) != 0) EndTilePress();
        if ((p.Nav & accept) == 0) EndTilePress(true);
        if (edge == 0) return;
        foreach (var kv in PadState.Labels) if ((edge & kv.Key) != 0)
            {
                if (kv.Key == accept) { tilePressed = true; Send(new { tilePress = "down" }); }
                else Send(new { key = kv.Value });
            }
    }
    void Guard(GameSession s)
    {
        if (s.proc == null || s.game.kind == "app" || s.opening || s.active != null) return;
        s.active = GameInputMarker.ForSession(s.proc);
    }
    void MonitorGames()
    {
        if (sessions.Count == 0) return;
        var fg = Native.GetForegroundWindow(); var pid = Native.Pid(fg);
        foreach (var s in sessions.ToArray())
        {
            var now = Environment.TickCount64;
            if (s.busy) continue;
            bool end = false, focus = false, wasOpening = s.opening, wasChecking = s.needsCheck;
            try
            {
                if (s.game.kind == "steam")
                {
                    if (s.proc == null && pid > 0 && pid != Environment.ProcessId) try
                        {
                            Process? candidate = Process.GetProcessById(pid);
                            try
                            {
                                if (candidate.MainModule?.FileName?.StartsWith(s.game.path + "\\", StringComparison.OrdinalIgnoreCase) == true)
                                {
                                    _ = candidate.Handle; // Retain the exit code for games attached after launch.
                                    s.proc = candidate; candidate = null; s.needsCheck = false; Guard(s); KeepRunning();
                                }
                            }
                            finally { candidate?.Dispose(); }
                        }
                        catch (Exception e) when (e is ArgumentException or InvalidOperationException or System.ComponentModel.Win32Exception) { }
                }
                if (s.proc != null)
                {
                    end = s.proc.HasExited;
                    if (!end && s.opening)
                    {
                        var windows = NativeHandoff.Windows(s.proc, "dolphin");
                        if (windows.render != 0)
                        {
                            s.opening = s.needsCheck = s.cancelling = false; s.updated = now;
                            Guard(s);
                        }
                        else s.needsCheck = windows.prompt != 0 || Now() - s.begin >= 15000;
                    }
                    focus = !end && !s.opening && (s.proc.Id == pid || s.runtime?.Pid == pid && s.runtime.Valid);
                }
                else if (!s.needsCheck && Now() - s.begin >= 90000)
                {
                    s.needsCheck = true; s.sent = 0; KeepRunning();
                    if (Owns(s)) Send(new { notice = "Check the launcher. Hub could not confirm the game exited." });
                }
                if (focus)
                {
                    s.played += Math.Clamp(now - s.updated, 0, 1250);
                    s.last = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
                }
                s.updated = now;
            }
            catch { continue; }
            bool changed = s.focused != focus || wasOpening != s.opening || wasChecking != s.needsCheck;
            if (s.game.kind != "app")
            {
                if (!focus || end || fg != s.capturedWindow) FinishPreview(s);
                if (Owns(s) && focus && s.capture && s.capturedWindow == 0 && s.proc != null && s.played > 350)
                {
                    s.capturedWindow = fg;
                    try { s.preview = new GamePreview(fg, pid); } catch (Exception e) { Env.Log(e); }
                }
                if (changed) KeepRunning();
            }
            s.focused = focus;
            if (end || changed || now - s.sent > 4000)
            {
                s.sent = now; if (Owns(s)) Send(new { session = s.Info(), end });
                else if (end && !s.opening && s.last > 0) try { Profiles.Remember(s.Info()); } catch (Exception ex) { Env.Log(ex); }
            }
            if (end)
            {
                // A missing exit code cannot authorize a backup or prevent session cleanup.
                int? code = null;
                try { code = s.proc?.ExitCode; }
                catch (Exception e) when (e is InvalidOperationException or System.ComponentModel.Win32Exception) { Env.Log(e); }
                ReviewSteam(s);
                if (code == 0 && !s.opening) AfterExit(s);
                sessions.Remove(s); KeepRunning(); s.active?.Dispose(); s.proc?.Dispose();
                if (!TrayHidden && !HasMedia && s.proc != null && s.game.kind != "app" && Owns(s) && !sessions.Any(x => Owns(x) && x.game.kind != "app") && guideGame == null && !switching && drawer?.Visible != true)
                {
                    if (s.opening) base.Open(); else ReturnHome();
                }
                if (s.opening && Owns(s) && !switching)
                    Send(new { notice = s.cancelling ? "Launch cancelled." : "Dolphin closed before the game opened. Check the game file." });
                else if (code is int exit && exit != 0 && s.game.kind == "rom" && Owns(s) && !s.busy && !switching && Now() - s.begin < 15000)
                    Send(new { launchFailed = s.game.id, launchOwner = s.owner, exitCode = exit });
            }
        }
    }
    static bool Audio(string path) => Path.GetExtension(path).ToLowerInvariant() is ".mp3" or ".wav" or ".ogg" or ".m4a";
    static string Mime(string file) => Path.GetExtension(file).ToLowerInvariant() switch
    {
        ".jpg" or ".jpeg" => "image/jpeg",
        ".webp" => "image/webp",
        ".bmp" => "image/bmp",
        ".gif" => "image/gif",
        ".wav" => "audio/wav",
        ".mp3" => "audio/mpeg",
        ".m4a" => "audio/mp4",
        ".ogg" => "audio/ogg",
        _ => "image/png"
    };
    protected override void Resource(CoreWebView2WebResourceRequestedEventArgs e)
    {
        if (currentPlayer == "") return;
        try
        {
            var key = Path.GetFileName(new Uri(e.Request.Uri).AbsolutePath);
            if (embedded.TryGetValue(key, out var thumbnail))
            {
                e.Response = view.CoreWebView2.Environment.CreateWebResourceResponse(new MemoryStream(thumbnail, false), 200, "OK", "Content-Type: " + Mime(key) + "\r\nCache-Control: no-store\r\nX-Content-Type-Options: nosniff"); return;
            }
            var path = previews.GetValueOrDefault(key) ?? custom.GetValueOrDefault(key) ?? lib.Lookup(key);
            if (path == null || !File.Exists(path)) return;
            Stream stream;
            if (previews.ContainsKey(key)) stream = new MemoryStream(File.ReadAllBytes(path), false);
            else if (Library.ImageFile(path) || Audio(path)) stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read | FileShare.Delete);
            else
            {
                using var ico = System.Drawing.Icon.ExtractIcon(path, 0, 128) ?? System.Drawing.Icon.ExtractAssociatedIcon(path);
                if (ico == null) return;
                using var bitmap = ico.ToBitmap(); stream = new MemoryStream(); bitmap.Save(stream, ImageFormat.Png); stream.Position = 0;
            }
            e.Response = view.CoreWebView2.Environment.CreateWebResourceResponse(stream, 200, "OK", "Content-Type: " + Mime(path) + "\r\nCache-Control: no-store\r\nX-Content-Type-Options: nosniff");
        }
        catch (Exception ex) { Env.Log(ex); }
    }
    async Task<object> Scan(Setup? edit = null)
    {
        if (working) throw new Exception("A scan is already running.");
        CancelStartupScan();
        working = true;
        try
        {
            var owner = currentPlayer;
            var options = edit ?? ScanOptions();
            var fresh = await Task.Run(() => ScanLibrary(options, CancellationToken.None));
            if (owner != currentPlayer) throw new IOException("The player changed during the scan.");
            ApplyDriveLinks(fresh, options, edit != null);
            lib = fresh;
            Reconnect();
            return CurrentLibrary();
        }
        finally { working = false; }
    }
    string StoreFile(string path)
    {
        string key = Guid.NewGuid().ToString("N") + Path.GetExtension(path).ToLowerInvariant();
        var dest = Path.Combine(assets, key); File.Copy(path, dest); custom[key] = dest; return "/media/" + key;
    }
    async Task<object?> Online(string title)
    {
        var response = JsonNode.Parse(await http.GetStringAsync("https://store.steampowered.com/api/storesearch/?l=english&cc=US&term=" + Uri.EscapeDataString(title)));
        return response?["items"]?.AsArray().Take(8).Select(a => new { id = a.S("id"), name = a.S("name") }).ToArray();
    }
    async Task<object> Download(string id)
    {
        if (!Regex.IsMatch(id, @"^\d{1,9}$")) throw new Exception("Invalid Steam ID.");
        var meta = JsonNode.Parse(await http.GetStringAsync("https://store.steampowered.com/api/appdetails?l=english&appids=" + id))?[id]?["data"];
        string desc = System.Net.WebUtility.HtmlDecode(meta.S("short_description"));
        var url = meta.S("header_image");
        if (!Uri.TryCreate(url, UriKind.Absolute, out var uri) || uri.Scheme != "https" || !(uri.Host.EndsWith(".steamstatic.com") || uri.Host.EndsWith(".steamcontent.com"))) throw new Exception("No artwork available.");
        var bytes = await http.GetByteArrayAsync(uri);
        string key = Guid.NewGuid().ToString("N") + ".jpg"; var dest = Path.Combine(assets, key);
        using var ms = new MemoryStream(bytes); using var img = Image.FromStream(ms);
        img.Save(dest, ImageFormat.Jpeg); custom[key] = dest; return new { art = "/media/" + key, desc };
    }
    void Backup()
    {
        var player = Profiles.Get(Profiles.Read(), currentPlayer);
        using var pick = new SaveFileDialog { Filter = "Vibe player backup|*.zip", FileName = "Vibe player " + DateTime.Now.ToString("yyyy-MM-dd") + ".zip" };
        if (!Choose(pick)) return;
        ExportPlayer(pick.FileName, player, custom);
    }
    // Keep the previous backup intact until the ZIP directory has been written.
    internal static void ExportPlayer(string destination, JsonObject player, IReadOnlyDictionary<string, string> files)
    {
        string temp = Path.Combine(Path.GetDirectoryName(Path.GetFullPath(destination))!, Path.GetRandomFileName());
        try
        {
            using (var zip = ZipFile.Open(temp, ZipArchiveMode.Create))
            {
                using (var data = zip.CreateEntry("profiles.json").Open()) JsonSerializer.Serialize(data, Profiles.One(player));
                foreach (var key in Profiles.Media(player))
                    if (files.TryGetValue(key, out var file)) zip.CreateEntryFromFile(file, "Art/" + key, CompressionLevel.Fastest);
            }
            File.Move(temp, destination, overwrite: true);
        }
        finally
        {
            try { File.Delete(temp); } catch (Exception e) { Env.Log(e); }
        }
    }
    object? RestorePlayers()
    {
        using var pick = new OpenFileDialog { Filter = "Vibe player backup|*.zip" };
        if (!Choose(pick)) return null;
        using var zip = ZipFile.OpenRead(pick.FileName); var file = zip.GetEntry("profiles.json");
        if (file == null || file.Length > 60000000) throw new Exception("No Vibe profiles found.");
        using var data = file.Open(); var obj = JsonNode.Parse(data);
        if (obj?["players"] is not JsonArray { Count: > 0 } list) throw new IOException("Invalid player backup.");
        var row = list.OfType<JsonObject>().SingleOrDefault(x => x.S("id") == currentPlayer);
        if (row == null && list.Count == 1 && list[0] is JsonObject imported &&
           !Profiles.Read()["players"]!.AsArray().Any(x => x.S("id") == imported.S("id"))) row = imported;
        if (row == null || row.S("name") == "") throw new IOException("Choose a backup for the current player.");
        if (!Confirm("Restore activity, preferences and media from " + row.S("name") + " into " + PlayerName() + "? This replaces the destination profile’s data. Saves, linked paths, emulator settings and PIN stay unchanged. You can undo this in Add-ons & recovery.")) return null;
        var media = Profiles.Media(row);
        foreach (var item in zip.Entries)
        {
            if (!media.Contains(item.Name) || item.FullName != "Art/" + item.Name || item.Length > 134217728 || (!Audio(item.Name) && !Library.ImageFile(item.Name))) continue;
            string dest = Path.Combine(assets, item.Name); if (!File.Exists(dest)) item.ExtractToFile(dest);
        }
        if (row["log"] is JsonArray log) foreach (var entry in log.OfType<JsonObject>()) entry["owner"] = currentPlayer;
        row["id"] = currentPlayer;
        var result = Profiles.SavePlayer(currentPlayer, row, true);
        LoadArt(row); return result;
    }
    protected override async Task<object?> Request(string op, JsonNode d)
    {
        bool mayPick = op is "setup" or "backup" or "restore" or "add" or "addFolder" or "player" or "addLauncher" or "linkSave" or "extras" or "art" or "music" or "shots" or "exportFolders" or "chooseJellyfin"
         || op == "romOrganiser" && d.S("cmd") is "source" or "target";
        // Leave the WebView2 callback before a modal loop, then validate this request.
        if (mayPick) await Task.Yield();
        if (emulatorJob != null)
        {
            if (op == "setup" && d.S("cmd") == "stopScan") { emulatorJob.Cancel(); return null; }
            if (op is not ("dismiss" or "save" or "resumeMeta" or "stop")) throw new IOException("Finish the emulator download first.");
        }
        if (installing && op is not ("save" or "dismiss")) throw new IOException("Wait for the update to finish.");
        if (switching && op is not ("save" or "dismiss")) throw new IOException("Wait for the player change to finish.");
        if (organisingRoms && op is not ("dismiss" or "save" or "resumeMeta" or "backupStatus" or "full" or "romOrganiser"))
            throw new IOException("Wait for the ROM organiser to finish.");
        if (HasMedia && op is "parkProfile" or "leaveProfile" or "installUpdate" or "restore" or "handoff")
        {
            ShowMediaMenu(); throw new IOException("Close the active media service first.");
        }
        if (op == "init") return Picker();
        if (op == "unlockProfile" && currentPlayer == "") return Unlock(d);
        if (op == "editProfile" && currentPlayer == "") return EditProfile(d);
        if (op == "enterProfile") return await EnterProfile(d);
        if (op is "resumeMeta" or "linkSave" or "previewSetting" or "play" or "stop" or "recoverState" or "handoff" && !Current(d))
            throw new IOException("Choose your own profile first.");
        if (op is not ("keyboard" or "dismiss" or "full") &&
           (currentPlayer == "" || d.S("profile") != currentPlayer || d["owner"] != null && d.S("owner") != currentPlayer))
            throw new IOException("Choose your profile first.");
        string id = d.S("game"), sys = d.S("system");
        if (mayPick && !Env.Active("PadAlive")) Env.Companion("Pad", true);
        switch (op)
        {
            case "guide": ToggleGuide(); return true;
            case "buttons": return GuideButtonSetting.Buttons();
            case "xboxButton":
                {
                    bool enabled = d.B("enabled");
                    switch (d.S("target"))
                    {
                        case "guideLogo": GuideButtonSetting.SetLogo(enabled); break;
                        case "gameBar": GuideButtonSetting.Change(enabled ? "on" : "off"); break;
                        default: throw new IOException("Choose Vibe Guide or Game Bar.");
                    }
                    return GuideButtonSetting.Buttons();
                }
            case "mediaBrowsers": return MediaBrowsers(d.S("url"));
            case "chooseJellyfin": return ChooseJellyfin();
            case "getJellyfin": Env.Start("https://github.com/jellyfin/jellyfin-desktop/releases/latest")?.Dispose(); return true;
            case "grayjaySources":
                return GrayjayView.Linked(currentPlayer) ? GrayjayCatalog.Enabled() : Array.Empty<string>();
            case "grayjayVersion":
                if (!GrayjayView.Linked(currentPlayer)) throw new IOException("Grayjay is not linked to this player.");
                return await GrayjayView.VersionInfo();
            case "inputs": return InputList();
            case "openInput": return OpenInput(d);
            case "openMedia": return await OpenMedia(d);
            case "mediaCommand": return await MediaCommand(d.S("command"), d.B("fromMenu"));
            case "checkUpdate": return await CheckUpdate();
            case "installUpdate": return await InstallUpdate(d.S("version"));
            case "extras": return await Extras(d);
            case "handoff": return await Handoff(d);
            case "recoverState":
                {
                    if (!Current(d) || sessions.Any(x => x.game.id == id)) throw new IOException("Switch to the correct profile and exit the game before restoring.");
                    var game = lib.games[id];
                    if (game.kind == "rom" && cfg.For(game) is Player emulator && store.NativeSession(currentPlayer, game, emulator.exe) is { } local)
                    {
                        NativeState.Recover(local.engine, local.target, d.B("previous"), emulator.exe); checkpointChecks.Clear(); return true;
                    }
                    var slot = Path.Combine(store.Slot(d.S("owner"), game), Path.GetFileNameWithoutExtension(game.path) + ".state.auto");
                    string backup = slot + (d.B("previous") ? ".previous" : ".handoff");
                    if (!StateCheck.Valid(backup)) throw new IOException("No valid recovery file found for this game and player.");
                    var tmp = slot + ".restore";
                    File.Copy(backup, tmp, true);
                    if (!StateCheck.Valid(tmp)) throw new IOException("Recovery file changed.");
                    if (File.Exists(slot)) File.Replace(tmp, slot, slot + ".before-recovery"); else File.Move(tmp, slot);
                    return true;
                }
            case "setup": return await SetupCommand(d);
            case "emulatorCare": return await EmulatorCare(d);
            case "exportFolders": return ExportFolders();
            case "previewSetting":
                {
                    foreach (var item in sessions.Where(s => s.owner == d.S("owner")))
                    {
                        item.capture = d.B("capture", true);
                        if (!item.capture && item.preview != null) { item.preview.Dispose(); item.preview = null; item.capturedWindow = 0; }
                    }
                    KeepRunning(); return true;
                }
            case "resumeMeta": return ResumeMeta(d);
            case "linkSave":
                {
                    if (!lib.games.TryGetValue(id, out var title) || title.kind == "app") throw new Exception("Choose a game.");
                    if (d.B("clear")) { store.Link(d.S("owner"), id, ""); return true; }
                    using var pick = new OpenFileDialog { Title = "Choose an existing save for " + title.name, Filter = "Game saves and states|*.sav;*.srm;*.save;*.state;*.state*;*.s??;*.dsv;*.gci|All files|*.*" };
                    if (!Choose(pick)) return false;
                    if (!store.CanLink(currentPlayer, title, pick.FileName)) throw new IOException("Choose a save for this player.");
                    store.Link(currentPlayer, id, pick.FileName); return true;
                }
            case "steamReviews": return PendingSteam();
            case "reviewSteam": return AcknowledgeSteam(d);
            case "steamLibrary": Env.Start("steam://open/games"); return true;
            case "parkProfile": return await ParkProfile(d);
            case "backupStatus": return StatusFor(currentPlayer);
            case "reviewBackups": return ReviewBackups(d);
            case "confirmExited":
                {
                    MonitorGames();
                    var lost = sessions.SingleOrDefault(s => Owns(s) && s.key == d.S("session") && s.game.id == id);
                    if (lost == null || lost.proc != null || !lost.needsCheck || !d.B("confirmed"))
                        throw new IOException("Check the active game in its launcher first.");
                    ReviewSteam(lost); sessions.Remove(lost); KeepRunning(); Send(new { session = lost.Info(), end = true }); return true;
                }
            case "leaveProfile": return LeaveProfile();
            case "padStart": Env.Startup("Pad", d.B("v")); return Env.Startup("Pad");
            case "launchFull": launchFull = d.B("v"); Env.Save("launch.json", new { full = launchFull }); return launchFull;
            case "installPlayer":
                {
                    if (draft != null) throw new IOException("Finish library setup first.");
                    try { await InstallChoice(lib, cfg, d, false); } catch (OperationCanceledException) { return null; }
                    return CurrentLibrary();
                }
            case "usePlayer":
                {
                    var selected = lib.suggestions.GetValueOrDefault(sys)?.FirstOrDefault(p => p.key == d.S("key"));
                    if (selected?.installed != true || selected.player == null || !Library.Available(selected.player)) throw new Exception("Rescan to check for available emulators.");
                    if (id != "")
                    {
                        if (working || draft != null || !lib.games.TryGetValue(id, out var target) || target.kind != "rom" || target.platform != sys ||
                           !target.online || !File.Exists(target.path) || sessions.Any(s => s.game.id == id) ||
                           cfg.overrides.ContainsKey(id) != d.B("overrideOnly"))
                            throw new IOException("The game or its settings changed. Check the title and try again.");
                        // Keep the current scan and shared folder settings intact. Save only this player's choice.
                        var next = Options(cfg) with { players = new(cfg.players), overrides = new(cfg.overrides) };
                        if (d.B("overrideOnly")) next.overrides[id] = selected.player;
                        else next.players[sys] = selected.player;
                        Env.Save(Preferences, next);
                        Apply(cfg, next);
                        checkpointChecks.Clear();
                        lib.suggestions[sys] = lib.suggestions[sys].Select(c => c with { current = c.player != null && c.player == cfg.players.GetValueOrDefault(sys) }).ToList();
                        return CurrentLibrary();
                    }
                    cfg.players[sys] = selected.player; break;
                }
            case "classify":
                {
                    if (!Library.Platforms.Contains(sys) || !lib.review.ContainsKey(id)) throw new Exception("Choose the game's platform.");
                    cfg.labels[id] = sys; break;
                }
            case "romOrganiser": return await OrganiseRoms(d);
            case "firmware":
                {
                    string cmd = d.S("cmd"), folder = d.S("folder");
                    var roots = cfg.sources.Select(s => s.path).ToArray();
                    var programs = lib.detected.ToArray();
                    if (cmd == "copy")
                    {
                        if (sessions.Any(x => x.game.kind == "rom")) throw new IOException("Close your emulator games before copying system files.");
                        string choice = d.S("choice");
                        return await Task.Run(() => FirmwareLibrary.CopyToEmulator(roots, programs, choice));
                    }
                    return await Task.Run(() => FirmwareLibrary.Request(cmd, folder, roots, programs));
                }
            case "scan": return await Scan();
            case "save":
                {
                    if (sessions.Any(s => Owns(s) && s.game.kind == "rom"))
                    {
                        var existing = Profiles.Get(Profiles.Read(), currentPlayer);
                        if (existing.B("autoState", true) != d["v"].B("autoState", true) || existing.B("hardcore") != d["v"].B("hardcore"))
                            throw new IOException("Save and quit your emulator games before changing checkpoint or Hardcore settings.");
                    }
                    Profiles.SavePlayer(currentPlayer, d["v"]);
                    if (grayjay != null && mediaOwner == currentPlayer) grayjay.Preferences(d["v"]?["grayjayOptions"]);
                    return true;
                }
            case "full": ToggleFull(); return full;
            case "keyboard":
                if (!Env.Active("PadAlive")) { Env.Companion("Pad", true); await Task.Delay(850); }
                if (!Env.Signal("ShowBoard")) throw new Exception("Open Vibe Pad to type with the controller.");
                break;
            case "dismiss": mediaControlsOpen = false; Env.Signal("HideBoard"); break;
            case "credits": return Credits.Catalog;
            case "creditNotices": return await Credits.Notices(d.S("project"));
            case "creditLink":
                {
                    string url = Credits.Destination(d.S("project"), d.S("action"));
                    if (!Env.Test) Env.Start(url);
                    return true;
                }
            case "link":
                {
                    string url = d.S("key") switch
                    {
                        "releases" => GitHubUpdate.Page,
                        "ludusavi" => "https://github.com/mtkennerly/ludusavi/releases/latest",
                        "cores" => "https://docs.libretro.com/guides/download-cores/",
                        "wifi" => "ms-settings:network-wifi",
                        "bt" => "ms-settings:bluetooth",
                        "display" => "ms-settings:display",
                        "audio" => "ms-settings:sound",
                        "quiet" => "ms-settings:notifications",
                        "power" => "ms-settings:powersleep",
                        "friends" => "steam://open/friends",
                        "big" => "steam://open/bigpicture",
                        "discord" => "https://discord.com/channels/@me",
                        "retro" => "https://retroachievements.org/",
                        "steam" => "https://steamcommunity.com/my/games/",
                        "data" => Profiles.Folder(currentPlayer),
                        "achievements" when Regex.IsMatch(id, @"^\d+$") => "https://steamcommunity.com/my/stats/" + id + "/?tab=achievements",
                        "time" => "https://howlongtobeat.com/?q=" + Uri.EscapeDataString(d.S("title")),
                        "trailer" => "https://www.youtube.com/results?search_query=" + Uri.EscapeDataString(d.S("title") + " game trailer"),
                        _ => ""
                    };
                    if (url != "") Env.Start(url); break;
                }
            case "transport": Native.Tap(d.S("key") switch { "next" => 176, "prev" => 177, "up" => 175, "down" => 174, "mute" => 173, _ => 179 }); break;
            case "integrate": return await OnlineTools(d);
            case "searchArt": return await Online(d.S("title"));
            case "getArt": return await Download(id);
            case "backup": Backup(); break;
            case "restore": if (sessions.Any(Owns)) throw new IOException("Finish running games first."); return RestorePlayers();
            case "art":
            case "music":
            case "shots":
                {
                    using var pick = MediaPicker(op, d.B("wallpaper"));
                    if (!Choose(pick)) return null;
                    return pick.FileNames.Where(p => op == "music" ? Audio(p) : Library.ImageFile(p)).Select(StoreFile).ToArray();
                }
            case "addLauncher":
                {
                    using var pick = new OpenFileDialog { Title = "Choose a trusted Windows launcher", Filter = "Launchers and shortcuts|*.exe;*.lnk", Multiselect = true, DereferenceLinks = false };
                    if (!Choose(pick)) return null;
                    cfg.launchers = pick.FileNames.Concat(cfg.launchers).Distinct(StringComparer.OrdinalIgnoreCase).ToList(); break;
                }
            case "add":
                {
                    using var pick = new OpenFileDialog { Filter = "Windows games, apps or ROMs|*.exe;*.lnk;*.pkg;*.xvc;*.msixvc;*.bin;MicrosoftGame.config;*.iso;*.chd;*.cue;*.rvz;*.nsp;*.xci;*.gb;*.gbc;*.gba;*.nes;*.sfc;*.smc;*.z64;*.n64;*.nds;*.3ds;*.zip;*.7z;*.wbfs;*.cso;*.md;*.gcm;*.m3u|All files|*.*", Multiselect = true, DereferenceLinks = false };
                    if (!Choose(pick)) return null;
                    cfg.manual = cfg.manual.Concat(pick.FileNames).Distinct(StringComparer.OrdinalIgnoreCase).ToList(); break;
                }
            case "addFolder":
                {
                    var paths = BrowseLocations("Select game folders or drives", d.S("path"));
                    if (paths.Length == 0) return null;
                    var edit = ScanOptions();
                    Locations.AddFolders(edit, paths, sys, d.B("deep", true));
                    Send(new { scanning = true });
                    return await Scan(edit);
                }
            case "source": if (sys == "steam") cfg.steam = d.B("v"); else cfg.esde = d.B("v"); break;
            case "unlink":
            {
                string path = d.S("path");
                var edit = ScanOptions();
                int index = edit.sources.FindIndex(s => Locations.Same.Equals(s.path, path));
                if (index >= 0) lib.Unlink(edit, index, currentPlayer);
                edit.manual.RemoveAll(p => Locations.Same.Equals(p, path));
                edit.launchers.RemoveAll(p => Locations.Same.Equals(p, path));
                return await Scan(edit);
            }
            case "player":
                {
                    if (!Library.Platforms.Contains(sys)) throw new Exception("Select a platform.");
                    string? exe = cfg.players.GetValueOrDefault(sys)?.exe;
                    if (d.B("browse") || exe == null)
                    {
                        using var pick = new OpenFileDialog { Filter = "Program|*.exe", Title = "Choose a trusted launcher or emulator for " + sys };
                        if (!Choose(pick)) return null; exe = pick.FileName;
                    }
                    cfg.players[sys] = new(exe, d.S("args")); break;
                }
            case "play":
                {
                    var beforeMedia = mediaHwnd; var playing = HasMedia && await PlaybackAllowsPair();
                    if (switching || installing || organisingRoms || emulatorJob != null || mediaHwnd != beforeMedia) throw new IOException("The player changed. Please launch the game again.");
                    if (!Current(d)) throw new IOException("Switch to the current player first.");
                    if (sessions.Any(x => x.busy)) throw new IOException("Wait for Save & switch to finish.");
                    MonitorGames();
                    if (!lib.games.TryGetValue(id, out var g)) throw new IOException("This game is no longer in the library. Rescan the game folder.");
                    if (Pending(currentPlayer, id)) throw new IOException("Wait for this game’s backup to finish.");
                    var active = sessions.FirstOrDefault(s => s.game.id == id && (s.game.kind != "app" || Owns(s)));
                    if (active != null && !Owns(active)) throw new IOException("Switch to the player who opened the game.");
                    if (active?.opening == true) return await PendingDolphin(active, "show");
                    var video = VideoForLaunch(g, active);
                    // The background watcher never reaches into arbitrary windows.
                    if (video != null && HasMedia && !playing && !(active != null && guideSuspended && picture != "none")) video = null;
                    if (active != null)
                    {
                        if (active.busy) throw new IOException("Save in progress.");
                        if (active.game.kind != "app" && active.owner != d.S("owner")) throw new Exception("This game is open for another player. Switch profiles to resume it.");
                        active.proc?.Refresh();
                        var w = active.slot != null && active.proc != null ? active.native?.Window(active.proc) ?? RetroMenu.Window(active.proc) : active.proc?.MainWindowHandle ?? IntPtr.Zero;
                        if (w != 0)
                        {
                            active.last = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
                            if (video != null) QueueVideoLaunch(active, video);
                            Native.Restore(w); Send(new { session = active.Info(), end = false }); return true;
                        }
                        if (g.kind != "app") throw new Exception("Waiting for the game window.");
                        Library.Launch(g, cfg); return true;
                    }
                    if (lib.fromCatalog)
                    {
                        if (g.kind != "steam" && !File.Exists(g.path)) throw new IOException("File is offline. Reconnect its drive and rescan.");
                        if (g.kind == "rom" && (cfg.For(g) is not { } chosen || !Library.Available(chosen)))
                            throw new IOException("Check the emulator and core for " + g.platform + " in Settings.");
                    }
                    Library.CheckGameFile(g);
                    var owner = Profiles.Get(Profiles.Read(), currentPlayer);
                    bool hardcore = d.B("hardcore") || owner.B("hardcore");
                    bool checkpoints = !hardcore && d.B("autoState", true) && owner.B("autoState", true);
                    var emulator = g.kind == "rom" ? cfg.For(g) : null;
                    bool dolphin = emulator != null && NativeState.Engine(emulator.exe) == "dolphin";
                    if (dolphin && DolphinInUse(sessions, currentPlayer))
                        throw new IOException("Save and close the current Dolphin game before starting another in the same player folder.");
                    string extra = g.kind == "rom" ? store.Arguments(currentPlayer, g, cfg, d.B("resume") && !hardcore, checkpoints, d.B("capture", true),
                     d["approved"]?.GetValue<long>() ?? 0, video != null, d.B("emulatorUpscaling", owner.B("emulatorUpscaling", true)),
                     Screen.FromControl(this).Bounds.Size, d.S("upscaleTarget")) : "";
                    var native = checkpoints && emulator != null ? store.NativeSession(currentPlayer, g, emulator.exe) : null;
                    string? automatic = d.B("automatic") && cfg.ludusavi != "" && g.kind != "app" ? BackupName(d, g) : null;
                    var p = Library.Launch(g, cfg, extra, video != null || d.B("retroFullscreen", true));
                    if (g.kind == "steam") { p?.Dispose(); p = null; }
                    if (p != null || g.kind != "app")
                    {
                        var session = new GameSession(d.S("owner"), g, p)
                        {
                            capture = d.B("capture", true),
                            dolphin = dolphin,
                            opening = p != null && dolphin
                        };
                        if (native != null && p != null) { session.native = native; session.slot = native.target; }
                        else if (extra.Contains("--appendconfig=") && checkpoints) session.slot = Path.Combine(store.Slot(session.owner, g), Path.GetFileNameWithoutExtension(g.path) + ".state.auto");
                        if (automatic != null) { session.backup = automatic; session.tool = cfg.ludusavi; }
                        Guard(session); sessions.Add(session);
                        if (video != null) QueueVideoLaunch(session, video);
                        KeepRunning(); MonitorGames();
                    }
                    return true;
                }
            case "stop":
                {
                    MonitorGames();
                    var session = sessions.FirstOrDefault(s => s.game.id == id && Owns(s));
                    if (!Current(d) || session == null || session.busy || session.owner != d.S("owner") || session.key != d.S("session")) throw new IOException("Only the current game's owner may request a close.");
                    if (d.S("startup") == "clear" && !d.B("confirmed")) throw new IOException("Confirm that no game started first.");
                    if (session.opening || d.S("startup") != "") return await PendingDolphin(session, d.S("startup"));
                    if (session.proc?.CloseMainWindow() != true) throw new Exception("Return to the game and close it there."); return true;
                }
        }
        if (op is "add" or "addLauncher" or "player" or "source" or "usePlayer" or "classify") { SaveSources(cfg); return await Scan(); }
        return null;
    }
}
