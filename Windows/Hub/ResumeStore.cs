using System.Text.RegularExpressions;
using System.IO.Compression;

record ResumeSave(string file, string picture, string mode, long written, bool shared = false, bool incompatible = false);
sealed class ResumeStore
{
    readonly string root;
    readonly Dictionary<string, string> linked;
    public ResumeStore(string data)
    {
        root = Directory.CreateDirectory(Path.Combine(data, "Resume")).FullName;
        try { linked = JsonSerializer.Deserialize<Dictionary<string, string>>(File.ReadAllText(Path.Combine(root, "links.json"))) ?? new(); } catch { linked = new(); }
    }
    static string Key(string owner, string id) => Library.Id(owner) + "-" + Library.Id(id);
    string StateDir(string owner, Title game) => Path.Combine(root, "States", Key(owner, game.id));
    public string Preview(string owner, string id) => Path.Combine(root, Key(owner, id) + ".jpg");
    static void ReplaceFile(string path, byte[] data)
    {
        var temp = path + ".tmp";
        try
        {
            File.WriteAllBytes(temp, data);
            if (File.Exists(path)) File.Replace(temp, path, null);
            else File.Move(temp, path);
        }
        finally { if (File.Exists(temp)) File.Delete(temp); }
    }
    public void ReplacePreview(string owner, string id, byte[] jpeg)
    {
        var target = Preview(owner, id);
        ReplaceFile(target, jpeg);
        // Never prune the game's save folder, imported art, or another player's files.
        var prefix = Library.Id(owner) + "-";
        var candidates = new DirectoryInfo(root).EnumerateFiles(prefix + "*.jpg")
         .Where(x => Regex.IsMatch(x.Name, @"^[0-9A-F]{20}-[0-9A-F]{20}\.jpg$") && x.FullName != target)
         .OrderByDescending(x => x.LastWriteTimeUtc).Skip(3).ToArray();
        foreach (var old in candidates) old.Delete();
    }
    // Read bounded, recognizable save thumbnails only. Never extract archives to disk.
    public static (byte[] image, string ext)? Embedded(string path)
    {
        const int max = 4 * 1024 * 1024;
        try
        {
            using var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
            if (stream.Length < 64) return null;
            byte[] head = new byte[4]; stream.ReadExactly(head); stream.Position = 0;
            byte[] bytes;
            if (head[0] == 80 && head[1] == 75 && head[2] == 3 && head[3] == 4)
            {
                if (stream.Length > 64 * 1024 * 1024) return null;
                using var zip = new ZipArchive(stream, ZipArchiveMode.Read);
                var entry = zip.Entries.Take(160).FirstOrDefault(e => e.Length > 64 && e.Length <= max && Regex.IsMatch(e.Name, @"^(?:screenshot|thumbnail|preview|screen|thumb)\.(?:png|jpe?g)$", RegexOptions.IgnoreCase));
                if (entry == null) return null;
                using var source = entry.Open(); bytes = new byte[(int)entry.Length]; source.ReadExactly(bytes);
            }
            else
            {
                bytes = new byte[(int)Math.Min(stream.Length, max)]; stream.ReadExactly(bytes);
            }
            ReadOnlySpan<byte> span = bytes;
            int start = span.IndexOf(new byte[] { 137, 80, 78, 71, 13, 10, 26, 10 });
            if (start >= 0)
            {
                int end = span[start..].IndexOf(new byte[] { 73, 69, 78, 68, 174, 66, 96, 130 });
                if (end > 48) return (span.Slice(start, end + 8).ToArray(), ".png");
            }
            start = span.IndexOf(new byte[] { 255, 216, 255 });
            if (start >= 0)
            {
                int end = span[start..].IndexOf(new byte[] { 255, 217 });
                if (end > 128) return (span.Slice(start, end + 2).ToArray(), ".jpg");
            }
        }
        catch (Exception ex) when (ex is IOException or InvalidDataException or UnauthorizedAccessException or NotSupportedException) { }
        return null;
    }
    public void Link(string owner, string id, string path)
    {
        var key = Key(owner, id);
        if (path == "") linked.Remove(key); else linked[key] = path;
        ReplaceFile(Path.Combine(root, "links.json"), JsonSerializer.SerializeToUtf8Bytes(linked));
    }
    public bool HasLink(string owner, string id) => linked.ContainsKey(Key(owner, id));
    internal static string[] RetroGuideBindings(string exe, bool reserveLogo)
    {
        if (!reserveLogo) return [];
        string config = Path.Combine(Path.GetDirectoryName(exe) ?? "", "retroarch.cfg");
        string driver = "xinput";
        if (File.Exists(config))
        {
            foreach (var line in File.ReadLines(config))
            {
                var match = Regex.Match(line, "^\\s*input_joypad_driver\\s*=\\s*\\\"?([a-zA-Z0-9_]+)", RegexOptions.IgnoreCase);
                if (match.Success) { driver = match.Groups[1].Value; break; }
            }
        }
        return driver.Equals("xinput", StringComparison.OrdinalIgnoreCase) ?
         ["input_menu_toggle_btn = \"31\""] : [];
    }
    static string Emulator(Title game, Setup cfg) => game.kind == "rom" ? cfg.For(game)?.exe ?? "" : "";
    static string App(string path) => Path.GetFileNameWithoutExtension(path).ToLowerInvariant();
    static string? DiscId(Title g)
    {
        if (Path.GetExtension(g.path).ToLowerInvariant() is ".iso" or ".gcm") try
            {
                using var stream = File.OpenRead(g.path); byte[] b = new byte[6]; stream.ReadExactly(b);
                var id = Encoding.ASCII.GetString(b); if (Regex.IsMatch(id, "^[A-Z0-9]{6}$")) return id;
            }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
        var match = Regex.Match(Path.GetFileNameWithoutExtension(g.path), @"\[([A-Z0-9]{6})\]");
        return match.Success ? match.Groups[1].Value : null;
    }
    static IEnumerable<string> Matching(string dir, string stem, bool sub = false)
    {
        try
        {
            if (!Directory.Exists(dir) || stem.Length == 0) return [];
            var opts = new EnumerationOptions { RecurseSubdirectories = sub, MaxRecursionDepth = 2, IgnoreInaccessible = true, AttributesToSkip = FileAttributes.ReparsePoint | FileAttributes.Offline | FileAttributes.System };
            return Directory.EnumerateFiles(dir, stem + ".*", opts).Where(x => Path.GetFileName(x).StartsWith(stem + ".", StringComparison.OrdinalIgnoreCase)).Take(96).ToArray();
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException) { return []; }
    }
    string DolphinHome(string owner) => Path.Combine(root, "Dolphin", Library.Id(owner));
    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    static extern uint GetFinalPathNameByHandleW(Microsoft.Win32.SafeHandles.SafeFileHandle file, StringBuilder path, uint size, uint flags);
    [DllImport("kernel32.dll", SetLastError = true)]
    static extern bool GetFileInformationByHandle(Microsoft.Win32.SafeHandles.SafeFileHandle file, out FileInfoNative info);
    [StructLayout(LayoutKind.Sequential)]
    struct FileInfoNative
    {
        public uint flags, createdLow, createdHigh, accessLow, accessHigh, writtenLow, writtenHigh, volume, sizeHigh, sizeLow, links, idHigh, idLow;
    }
    // Check the handle used for the copy. A junction, short name or hard link must
    // never make a managed save appear to live in an unrelated external folder.
    public bool AllowedSave(string owner, FileStream file, Title? game = null)
    {
        if (owner == "") return false;
        var buffer = new StringBuilder(32768);
        uint n = GetFinalPathNameByHandleW(file.SafeFileHandle, buffer, (uint)buffer.Capacity, 0);
        if (n == 0 || n >= buffer.Capacity || !GetFileInformationByHandle(file.SafeFileHandle, out var info) || info.links != 1) return false;
        var resolved = buffer.ToString();
        if (resolved.StartsWith(@"\\?\UNC\", StringComparison.OrdinalIgnoreCase)) resolved = @"\\" + resolved[8..];
        else if (resolved.StartsWith(@"\\?\")) resolved = resolved[4..];
        var full = Path.GetFullPath(file.Name);
        if (!full.Equals(resolved, StringComparison.OrdinalIgnoreCase) || full.StartsWith(@"\\") || full.AsSpan(2).Contains(':')) return false;
        bool Under(string dir) => full.StartsWith(dir + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase);
        if (!Under(root)) return !Under(Path.Combine(Path.GetDirectoryName(root)!, "Players"));
        if (Under(DolphinHome(owner))) return true;
        if (game != null) return Under(StateDir(owner, game));
        var states = Path.Combine(root, "States");
        if (!Under(states)) return false;
        var folder = Path.GetRelativePath(states, full).Split(Path.DirectorySeparatorChar)[0];
        return Regex.IsMatch(folder, "^" + Library.Id(owner) + "-[0-9A-F]{20}$", RegexOptions.IgnoreCase);
    }
    public bool CanLink(string owner, Title g, string path)
    {
        try { using var file = File.Open(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite); return AllowedSave(owner, file, g); }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { return false; }
    }
    static bool RetroState(string file) => Regex.IsMatch(file, @"\.state(?:\d+|\.auto)?$", RegexOptions.IgnoreCase);
    static bool DolphinState(string file) => Regex.IsMatch(file, @"\.s\d{2}$", RegexOptions.IgnoreCase);
    static bool SaveFile(string file) => Regex.IsMatch(file, @"\.(?:sav|srm|save|dsv|sav[0-9]|mem|mcr|gci|rtc|SaveGame)$", RegexOptions.IgnoreCase);
    public NativeHandoff? NativeSession(string owner, Title g, string exe)
    {
        if (g.kind != "rom" || !File.Exists(exe)) return null;
        var engine = NativeState.Engine(exe);
        if (engine == "") return null;
        var target = Path.Combine(Directory.CreateDirectory(StateDir(owner, g)).FullName, NativeState.FileName(engine));
        var directory = engine == "dolphin" ? Path.Combine(DolphinHome(owner), "StateSaves") : Path.Combine(StateDir(owner, g), "mGBA");
        return new(engine, directory, target, NativeState.VersionOf(exe), engine == "dolphin" ? DiscId(g) : Path.GetFileNameWithoutExtension(g.path));
    }
    public ResumeSave? Find(string owner, Title g, Setup cfg)
    {
        string exe = Emulator(g, cfg), app = App(exe), stem = Path.GetFileNameWithoutExtension(g.path);
        if (app is "dolphin" or "mgba")
        {
            string file = Path.Combine(StateDir(owner, g), NativeState.FileName(app));
            if (File.Exists(file))
            {
                var stamp = new DateTimeOffset(File.GetLastWriteTimeUtc(file)).ToUnixTimeMilliseconds();
                return new(file, "", app, stamp, false, !NativeState.Compatible(file, exe));
            }
        }
        string? chosen = linked.GetValueOrDefault(Key(owner, g.id));
        IEnumerable<string> files = [];
        string slot = Path.Combine(StateDir(owner, g), stem + ".state.auto");
        bool own = app == "retroarch" && File.Exists(slot) && new FileInfo(slot).Length > 0;
        if (own) files = [slot];
        else if (chosen != null && CanLink(owner, g, chosen)) files = [chosen];
        else if (app == "retroarch")
            files = Matching(StateDir(owner, g), stem).Where(x => RetroState(x) || SaveFile(x));
        else if (app == "dolphin" && DiscId(g) is string disc)
            files = Matching(Path.Combine(DolphinHome(owner), "StateSaves"), disc).Where(DolphinState);
        ResumeSave? best = null;
        foreach (string f in files) try
            {
                var fi = new FileInfo(f);
                if (!fi.Exists || fi.Length == 0 || (fi.Attributes & (FileAttributes.Offline | FileAttributes.ReparsePoint)) != 0) continue;
                string mode = app == "retroarch" && RetroState(f) ? "retro" : app == "dolphin" && DolphinState(f) ? "dolphin" : "game";
                long modified = new DateTimeOffset(fi.LastWriteTimeUtc).ToUnixTimeMilliseconds();
                if (best != null)
                {
                    bool near = Math.Abs(modified - best.written) < 5000;
                    if (near && best.mode != "game" && mode == "game") continue;
                    if (modified <= best.written && !(near && best.mode == "game" && mode != "game")) continue;
                }
                var picture = new[] { f + ".png", f + ".jpg", f + ".jpeg", f + ".webp", Path.ChangeExtension(f, ".png"), Path.ChangeExtension(f, ".jpg") }
                 .FirstOrDefault(x => File.Exists(x) && new FileInfo(x).Length is > 0 and < 25000000) ?? "";
                var stamp = Path.Combine(StateDir(owner, g), "core.id");
                bool mismatch = own && File.Exists(stamp) && File.ReadAllText(stamp) != Fingerprint(cfg.For(g));
                best = new(f, picture, mode, modified, !own && mode != "game", mismatch);
            }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
        return best;
    }
    static string Fingerprint(Player? p)
    {
        if (p == null) return "";
        var core = Regex.Match(p.args, "(?:^|\\s)(?:-L|--libretro)\\s+(?:\"([^\"]+)\"|(\\S+))");
        var file = core.Success ? Path.Combine(Path.GetDirectoryName(p.exe) ?? "", core.Groups[1].Success ? core.Groups[1].Value : core.Groups[2].Value) : p.exe;
        return Library.Id(p.exe + "|" + p.args + "|" + File.GetLastWriteTimeUtc(file).Ticks);
    }
    public string Slot(string owner, Title g) => StateDir(owner, g);
    public string Arguments(string owner, Title g, Setup cfg, bool resume, bool autoState, bool capture = true, long approved = 0, bool withVideo = false,
     bool upscale = true, Size display = default, string upscaleTarget = "")
    {
        var chosen = resume ? Find(owner, g, cfg) : null;
        if (chosen?.incompatible == true) throw new IOException("Checkpoint belongs to a different emulator or core version. Use the original version to resume.");
        if (chosen?.shared == true && approved != chosen.written && autoState) throw new IOException("Review the shared state before loading it.");
        var app = App(Emulator(g, cfg)); var args = cfg.For(g)?.args ?? "";
        bool preset = EmulatorControls.Enabled(cfg, g);
        int height = upscale ? Library.UpscaleHeight(upscaleTarget) : 0;
        if (app == "dolphin")
        {
            string extra = " -C Dolphin.Interface.PauseOnFocusLost=" + (GuideButtonSetting.PauseGames ? "True" : "False");
            if (upscale) extra += Library.ScaleArguments(app, args, height);
            if (Regex.IsMatch(args, @"(?:^|\s)(?:-u|--user|--save_state)(?:\s|=)")) throw new IOException("Remove custom Dolphin user and state paths to keep player folders separate.");
            if (preset) EmulatorControls.SeedDolphin(DolphinHome(owner), g.platform, Controller.SingleXInputSlot());
            extra += " --user=\"" + Directory.CreateDirectory(DolphinHome(owner)).FullName + "\"";
            if (autoState)
            {
                extra += " -C Dolphin.Interface.ConfirmStop=False -C Dolphin.Core.EnableSaveStates=True";
                if (chosen is { mode: "dolphin" } save)
                {
                    if (!save.shared && !NativeState.Verified(app, save.file)) throw new IOException("Recover your Dolphin checkpoint in Save & backup.");
                    if (!save.shared || approved == save.written) extra += " --save_state=\"" + save.file + "\"";
                }
            }
            return extra;
        }
        if (app == "mgba")
        {
            if (Regex.IsMatch(args, @"(?:^|\s)(?:-t|--savestate|--savestate-file)(?:\s|=)|(?:savegamePath|savestatePath)\s*=", RegexOptions.IgnoreCase))
                throw new IOException("Remove custom mGBA save and state paths to keep players separate.");
            string saveDir = Directory.CreateDirectory(StateDir(owner, g)).FullName;
            string staging = Directory.CreateDirectory(Path.Combine(saveDir, "mGBA")).FullName;
            var extra = " -C \"savegamePath=" + saveDir + "\" -C \"savestatePath=" + staging + "\"";
            if (upscale) extra += Library.ScaleArguments(app, args, g.platform == "Game Boy Advance" ? height : 0);
            extra += " -C pauseOnFocusLost=" + (GuideButtonSetting.PauseGames ? "1" : "0");
            if (autoState && chosen is { mode: "mgba", shared: false } stateFile)
            {
                if (!NativeState.Verified(app, stateFile.file)) throw new IOException("Recover your mGBA checkpoint in Save & backup.");
                extra += " -t \"" + stateFile.file + "\"";
            }
            return extra;
        }
        if (app != "retroarch") return (upscale ? Library.ScaleArguments(app, args, height) : "") +
         (preset && g.platform == "PSP" ? EmulatorControls.Psp(root, owner, args) : "");
        if (args.Contains("--appendconfig") || args.Contains("--savestate") || Regex.IsMatch(args, @"(?:^|\s)(?:-s|-S|--save|--state)(?:\s|=)"))
            throw new IOException("Remove the custom save or state path from the RetroArch arguments to keep saves separate.");
        string dir = Directory.CreateDirectory(StateDir(owner, g)).FullName;
        string autoFile = Path.Combine(dir, Path.GetFileNameWithoutExtension(g.path) + ".state.auto");
        var stamp = Path.Combine(dir, "core.id"); var fingerprint = Fingerprint(cfg.For(g));
        if (autoState && File.Exists(autoFile) && new FileInfo(autoFile).Length > 0)
        {
            if (File.Exists(stamp) && File.ReadAllText(stamp) != fingerprint)
                throw new IOException("Different core or version. Restore the original core or disable RetroArch checkpoints before opening.");
            if (!StateCheck.Valid(autoFile)) throw new IOException("Unrecognized or damaged checkpoint. Recover a previous copy in Save & backup or disable Hub checkpoints.");
            RetroHandoff.KeepPrevious(autoFile);
        }
        var state = chosen;
        bool load = autoState && state?.mode == "retro";
        if (load && !string.Equals(state!.file, autoFile, StringComparison.OrdinalIgnoreCase))
        {
            // Copy the chosen slot into VibeHub's own auto slot. Never write to the original.
            var tmp = autoFile + ".import";
            try
            {
                if (File.Exists(autoFile) && new FileInfo(autoFile).Length > 0) throw new IOException("Checkpoint changed. Refresh before importing.");
                File.Copy(state.file, tmp, true);
                if (!StateCheck.Valid(tmp)) throw new IOException("Unrecognized or damaged state. The private slot was left unchanged.");
                if (new FileInfo(tmp).Length == 0 || new DateTimeOffset(File.GetLastWriteTimeUtc(state.file)).ToUnixTimeMilliseconds() != approved)
                    throw new IOException("State changed or empty. Review it again.");
                File.Move(tmp, autoFile, true);
            }
            finally { if (File.Exists(tmp)) File.Delete(tmp); }
        }
        if (autoState) ReplaceFile(stamp, Encoding.UTF8.GetBytes(fingerprint));
        var path = Path.Combine(dir, "vibe.cfg");
        var video = new List<string>();
        var shader = upscale ? Library.ScaleRetro(cfg.For(g)!, dir, display, video, height) : "";
        if (!upscale && withVideo && Path.GetExtension(g.path).ToLowerInvariant() is ".gb" or ".gbc" or ".gba")
            video.AddRange(["video_force_aspect = \"true\"", "aspect_ratio_index = \"22\""]);
        string saves = "savefile_directory = \"" + dir.Replace('\\', '/') + "\"\nsort_savefiles_enable = \"false\"\nsort_savefiles_by_content_enable = \"false\"\nsavefiles_in_content_dir = \"false\"";
        File.WriteAllLines(path, [
         saves,"history_list_enable = \"false\"",
   ..FirmwareLibrary.RetroLaunch(g,cfg),
   ..video,
   // "nul" falls back to the controller profile and re-enables the Xbox
   // logo. Button 31 is outside the 0..10 range of RetroArch XInput.
   // Keep keyboard F1, custom drivers and standalone RetroArch untouched.
   ..(preset?EmulatorControls.Retro(cfg.For(g)!,Controller.SingleXInputSlot()):Array.Empty<string>()),
   ..RetroGuideBindings(Emulator(g,cfg),GuideButtonSetting.Logo),
   withVideo?"video_fullscreen = \"true\"\nvideo_windowed_fullscreen = \"true\"\nui_menubar_enable = \"false\"":"ui_menubar_enable = \"true\"",
   "state_slot = \"-1\"","savestate_auto_index = \"false\"",
   "config_save_on_exit = \"false\"","pause_nonactive = \""+(GuideButtonSetting.PauseGames?"true":"false")+"\"","savestate_auto_save = \""+(autoState?"true":"false")+"\"",
   "savestate_auto_load = \""+(load?"true":"false")+"\"","savestate_directory = \""+dir.Replace('\\','/')+"\"",
   "savestates_in_content_dir = \"false\"","sort_savestates_enable = \"false\"","sort_savestates_by_content_enable = \"false\"",
   "savestate_thumbnail_enable = \""+(capture?"true":"false")+"\""
        ]);
        return " --appendconfig=\"" + path + "\"" + shader;
    }
}
