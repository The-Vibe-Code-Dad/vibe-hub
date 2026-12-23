using System.Text.RegularExpressions;
using System.Security.Cryptography;
using System.Xml.Linq;
record Title(string id, string name, string platform, string path, string kind, bool online, string art = "", string logo = "", string summary = "", string steam = "", string[]? shots = null, long added = 0, string originalRom = "", string fingerprint = "");
record Player(string exe, string args);
record Source(string path, string platform = "", bool deep = true, string origin = "");
partial class Setup
{
    public Dictionary<string, Player> overrides { get; set; } = new();
    public string thumbnails { get; set; } = "";
    public string ludusavi { get; set; } = "";
    public Player? For(Title g) => overrides.GetValueOrDefault(g.id) ?? players.GetValueOrDefault(g.platform);
    public List<Source> sources { get; set; } = [];
    public Dictionary<string, Player> players { get; set; } = new();
    public List<string> launchers { get; set; } = [];
    public List<string> manual { get; set; } = [];
    public int setupVersion { get; set; }
    public bool esde { get; set; }
    public bool steam { get; set; }
    public string esHome { get; set; } = "";
    public bool shortcuts { get; set; }
    public string esOrigin { get; set; } = "";
    public string esRoms { get; set; } = "";
    public string steamHome { get; set; } = "";
    public List<string> programFolders { get; set; } = [];
    public Dictionary<string, string> labels { get; set; } = new();
}
partial class Library
{
    string ES = "", Steam = "";
    static readonly string[] images = [".jpg", ".jpeg", ".png", ".webp", ".gif", ".bmp"];
    static readonly Lazy<Dictionary<string, string>> aliases = new(() => new(catalog.Value.aliases, Locations.Same));
    static Dictionary<string, string> systems => aliases.Value;
    public static string[] Platforms => systems.Values.Union(RomFolders.Where(r => r.Value.formats.Length > 0).Select(r => r.Key)).Order().Append("Other").ToArray();
    static Dictionary<string, string> formats => catalog.Value.formats;
    public static Setup Initial() => new();
    public Dictionary<string, Title> games = new();
    readonly Dictionary<string, string> media = new();
    public string esPath = "";
    public List<string> warnings = [];
    public bool incomplete;
    public static string Id(string path) => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(path.ToUpperInvariant())))[..20];
    public string Media(string path)
    {
        if (string.IsNullOrWhiteSpace(path) || !File.Exists(path)) return "";
        string key = Id(path); media[key] = path; return "/media/" + key;
    }
    public string? Lookup(string key) => media.GetValueOrDefault(key);
    public static bool ImageFile(string p) => images.Contains(Path.GetExtension(p).ToLowerInvariant());
    public static string Clean(string p) => Regex.Replace(Regex.Replace(Path.GetFileNameWithoutExtension(p), @"\s*(\[[^\]]+\]|\((?:USA|U|Europe|Japan|World|En|Rev |CGB)[^\)]*\))", "", RegexOptions.IgnoreCase), @"_+", " ").Trim();
    public void App(string name, string path, string platform = "Apps", string desc = "")
    {
        if (!File.Exists(path)) return;
        string id = Id(path); if (games.ContainsKey(id)) return;
        games[id] = new(id, name, platform, path, "app", true, "", Media(path), desc);
    }
    readonly HashSet<string> offlineManual = new(Locations.Same);
    public void Scan(Setup cfg)
    {
        offlineManual.Clear();
        PrepareFolders(cfg);
        overrides = cfg.labels;
        ES = EsFolder(cfg);
        Steam = SteamFolder(cfg);
        if (cfg.esde) try { ESGames(EsDirectory(cfg)); } catch (Exception e) when (e is not OperationCanceledException) { incomplete = true; warnings.Add("ES-DE • " + e.Message); }
        if (cfg.steam) try { SteamGames(); } catch (Exception e) when (e is not OperationCanceledException) { incomplete = true; warnings.Add("Steam • " + e.Message); }
        foreach (var src in cfg.sources) try { ScanDir(src); } catch (Exception e) when (e is not OperationCanceledException) { incomplete = true; warnings.Add(e.Message); }
        foreach (var path in cfg.launchers)
        {
            if (Ext(path) is not ("exe" or "lnk")) continue;
            var id = Id(path); games[id] = new(id, ProgramName(path), "Launchers", path, "app", File.Exists(path), "", Media(path), "Custom launcher");
        }
        foreach (var path in cfg.manual) try
            {
                cancellation.ThrowIfCancellationRequested();
                if (!File.Exists(path))
                {
                    offlineManual.Add(path);
                    warnings.Add("Offline • " + path);
                    continue;
                }
                if (Path.GetExtension(path).ToLowerInvariant() is ".exe" or ".lnk")
                {
                    var id = Id(path); games.TryAdd(id, new(id, Clean(path), "PC", path, "pc", File.Exists(path), "", Media(path)));
                }
                else Inspect(path, "", manual: true);
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException)
            {
                offlineManual.Add(path);
                warnings.Add(path + " • " + e.Message);
            }
    }
    void ScanDir(Source s)
    {
        if (!Directory.Exists(s.path)) { warnings.Add("Offline • " + s.path); return; }
        int hits = 0;
        foreach (var path in IndexFolder(s))
        {
            var ext = Ext(path);
            if (!formats.ContainsKey(ext) && !folderFormats.Contains(ext) && !Modern(path)) continue;
            try { if (Inspect(path, s.platform, layout: LayoutAt(s, path))) hits++; } catch (IOException) { } catch (UnauthorizedAccessException) { }
        }
        counts[s.path] = hits;
    }
    static string SystemFor(string path, string ext) => FolderSystem(path) ?? formats.GetValueOrDefault(ext, "Other");
    string LocalImage(string dir, string stem)
    {
        foreach (string ext in images) { string f = Path.Combine(dir, stem + ext); if (File.Exists(f)) return Media(f); }
        return "";
    }
    void Rom(string path, string platform, string title = "", string desc = "", string sys = "", string mediaDir = "")
    {
        string ext = Ext(path);
        if ((!formats.ContainsKey(ext) && !Modern(path) && RomFolders.GetValueOrDefault(platform)?.formats.Contains(ext) != true) || path.StartsWith(@"\\")) return;
        if (ext == "bin" && File.Exists(Path.ChangeExtension(path, ".cue")) &&
            !(platform == "PlayStation 2" && SinglePs2Track(path))) return;
        string id = GameId(path);
        if (games.TryGetValue(id, out var existing))
        {
            if (!StringComparer.OrdinalIgnoreCase.Equals(existing.path, path)) warnings.Add("Two folders map to the same game. Check " + path);
            return;
        }
        if (string.IsNullOrWhiteSpace(platform)) platform = SystemFor(path, ext);
        if (DolphinData(path, platform)) return;
        review.Remove(id);
        var stem = Path.GetFileNameWithoutExtension(path); string cover = ""; List<string> shots = [];
        string oldName = originalRomNames.GetValueOrDefault(id, "");
        if (!RomCovers.ValidOriginal(oldName)) oldName = "";
        string oldStem = Path.GetFileNameWithoutExtension(oldName);
        if (oldName != "" && sys == "" && esArtwork != "" && Under(path, esPath))
        {
            var systemFolder = Path.GetRelativePath(esPath, path).Split(Path.DirectorySeparatorChar)[0];
            if (FolderKey(systemFolder) == platform) { sys = systemFolder; mediaDir = esArtwork; }
        }
        bool found = File.Exists(path);
        if (sys != "" && mediaDir != "")
        {
            foreach (var dir in new[] { "covers", "3dboxes", "miximages", "screenshots", "fanart" })
            {
                var img = LocalImage(Path.Combine(mediaDir, sys, dir), stem);
                if (img == "" && oldStem != "") img = LocalImage(Path.Combine(mediaDir, sys, dir), oldStem);
                if (img != "") { if (cover == "") cover = img; if (dir == "screenshots" || dir == "fanart") shots.Add(img); }
            }
        }
        if (cover == "" && found) cover = LocalImage(Path.GetDirectoryName(path)!, stem);
        if (cover == "" && found && platform is Series or PS5)
        {
            var dir = Path.GetDirectoryName(path)!;
            string[] files = ext == "config" ? ["xbs_logo_480.png", "xbs_logo_150.png", "xbs_splash.png"] :
              ext == "bin" && Regular(Path.Combine(dir, "sce_sys")) ? ["sce_sys/icon0.png", "sce_sys/pic1.png"] : [];
            foreach (var part in files) if (Regular(Path.Combine(dir, part)) && (cover = Media(Path.Combine(dir, part))) != "") break;
        }
        // Use the same title for a lookup before and after an optional rename.
        // An explicit gamelist title still wins. The file on disk is untouched.
        var shownName = title == "" ? Clean(RomFileName(Path.GetFileName(path), false)) : title;
        games[id] = new(id, shownName, platform, path, "rom", found, cover, "", desc, "", shots.ToArray(), originalRom: oldName);
    }
    string esArtwork = "";
    void ESGames(string overrideRoot)
    {
        string settings = Path.Combine(ES, @"settings\es_settings.xml"); if (!File.Exists(settings)) { warnings.Add("Choose the ES-DE folder containing settings and gamelists."); return; }
        string xml = File.ReadAllText(settings);
        string Setting(string key) => System.Net.WebUtility.HtmlDecode(Regex.Match(xml, "name=\"" + key + "\" value=\"([^\"]*)\"").Groups[1].Value).Replace("~", Env.Home);
        esPath = overrideRoot != "" ? overrideRoot : Setting("ROMDirectory"); var art = Setting("MediaDirectory");
        if (art == "") art = Path.Combine(ES, "downloaded_media");
        esArtwork = art;
        if (!Path.IsPathFullyQualified(esPath) || esPath.StartsWith(@"\\")) { warnings.Add("Choose an ES-DE game directory."); return; }
        var root = Path.Combine(ES, "gamelists");
        bool online = Directory.Exists(esPath);
        if (!online) warnings.Add("ES-DE offline • " + esPath);
        // A new system can have games before ES-DE writes its first list.
        // Keep offline metadata and only add recognized folders from the ROM root.
        var folders = new HashSet<string>(Locations.Same);
        if (Directory.Exists(root))
            foreach (var d in Directory.GetDirectories(root)) folders.Add(Path.GetFileName(d));
        if (online)
        {
            var options = new EnumerationOptions { AttributesToSkip = FileAttributes.System | FileAttributes.ReparsePoint | FileAttributes.Offline };
            foreach (var d in Directory.EnumerateDirectories(esPath, "*", options))
            {
                cancellation.ThrowIfCancellationRequested();
                var name = Path.GetFileName(d);
                if (FolderKey(name) != null) folders.Add(name);
            }
        }
        foreach (var sys in folders)
        {
            cancellation.ThrowIfCancellationRequested();
            if (FolderKey(sys) is not string platform) continue;
            string list = Path.Combine(root, sys, "gamelist.xml");
            string folder = Path.GetFullPath(Path.Combine(esPath, sys));
            if (online && Directory.Exists(folder) && (!Regular(folder) || File.Exists(Path.Combine(folder, ".vibehubignore")))) continue;
            if (File.Exists(list)) try
                {
                    var items = XDocument.Load(list).Descendants("game").ToArray();
                    var paths = items.Select(t => t.Element("path")?.Value ?? "").ToHashSet(StringComparer.OrdinalIgnoreCase);
                    foreach (var item in items)
                    {
                        cancellation.ThrowIfCancellationRequested();
                        string rel = item.Element("path")?.Value ?? "";
                        if (rel == "" || Path.IsPathRooted(rel) || (rel.EndsWith(".bin", StringComparison.OrdinalIgnoreCase) && paths.Contains(Path.ChangeExtension(rel, ".cue")))) continue;
                        string p = Path.GetFullPath(Path.Combine(folder, rel));
                        if (!p.StartsWith(folder + "\\", StringComparison.OrdinalIgnoreCase)) continue;
                        var title = item.Element("name")?.Value ?? "";
                        var desc = item.Element("desc")?.Value ?? "";
                        if (!File.Exists(p))
                        {
                            // ES-DE may still list an old path after a confirmed move.
                            if (!movedIds.Contains(LocationId(p))) Rom(p, platform, title, desc, sys, art);
                        }
                        else if (Regular(p)) Inspect(p, platform, layout: platform, title: title, desc: desc, sys: sys, art: art);
                    }
                }
                catch (Exception e) when (e is not OperationCanceledException) { warnings.Add("Unreadable list • " + sys); }
            if (online && Directory.Exists(folder)) ScanDir(new(folder, platform));
        }
    }
    void SteamGames()
    {
        string folders = Path.Combine(Steam, @"steamapps\libraryfolders.vdf");
        if (Steam == "" || !File.Exists(folders)) { warnings.Add("Choose the Steam folder containing steamapps."); return; }
        foreach (Match m in Regex.Matches(File.ReadAllText(folders), "\"path\"\\s*\"([^\"]+)\""))
        {
            var root = Path.Combine(m.Groups[1].Value.Replace("\\\\", "\\"), "steamapps"); if (!Directory.Exists(root)) continue;
            foreach (var manifest in Directory.GetFiles(root, "appmanifest_*.acf"))
            {
                cancellation.ThrowIfCancellationRequested();
                var data = File.ReadAllText(manifest); string Field(string key) => Regex.Match(data, "\"" + key + "\"\\s*\"([^\"]+)\"").Groups[1].Value;
                string app = Field("appid"), name = Field("name"), dir = Field("installdir");
                if (!Regex.IsMatch(app, @"^\d+$") || name == "" || dir == "" || app == "228980") continue;
                string cache = Path.Combine(Steam, @"appcache\librarycache"); var art = LocalImage(cache, app + "_library_600x900");
                if (art == "") art = LocalImage(Path.Combine(cache, app), "library_600x900");
                string path = Path.Combine(root, "common", dir); games["steam" + app] = new("steam" + app, name, "Steam", path, "steam", Directory.Exists(path), art, "", "", app);
            }
        }
    }
    public static Process? Launch(Title g, Setup cfg, string options = "", bool retroFullscreen = true)
    {
        if (g.kind == "steam") return Env.Start("steam://rungameid/" + g.steam);
        if (!File.Exists(g.path)) throw new IOException("File is offline. Reconnect its drive and rescan.");
        if (g.kind != "rom") return Env.Start(g.path);
        CheckGameFile(g);
        if (cfg.For(g) is not Player p || !Available(p)) throw new InvalidOperationException("Choose a launcher or emulator for " + g.platform + " in Settings.");
        var args = p.args.Trim(); if (args == "{none}") args = ""; else if (!args.Contains("{rom}") && !args.Contains("{folder}")) args += " \"{rom}\"";
        // A display request must not change the stored arguments or invalidate a checkpoint.
        if (retroFullscreen && Path.GetFileName(p.exe).Equals("retroarch.exe", StringComparison.OrdinalIgnoreCase) &&
           !System.Text.RegularExpressions.Regex.IsMatch(args, @"(?:^|\s)(?:-f|--fullscreen|--windowed)(?:\s|$)")) args = "-f " + args;
        return Process.Start(new ProcessStartInfo(p.exe, args.Replace("{folder}", Path.GetDirectoryName(g.path)!).Replace("{rom}", g.path) + options) { UseShellExecute = false, WorkingDirectory = Path.GetDirectoryName(p.exe)! });
    }
}
