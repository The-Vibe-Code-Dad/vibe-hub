using System.Text.RegularExpressions;

record ProgramRule(string name, string[] files, string[] systems, string args);
record Catalog(List<ProgramRule> apps, Dictionary<string, string[]> cores, Dictionary<string, string> aliases, Dictionary<string, string> formats, Dictionary<string, string> recommended, Builds packages);
record Detected(string title, string path, bool emulator);
partial class Library
{
    static readonly Lazy<Catalog> catalog = new(() =>
    {
        var file = Path.Combine(Env.Root, "ui", "emulators.json");
        var data = JsonSerializer.Deserialize<Catalog>(File.ReadAllText(file));
        if (data?.apps == null || data.cores == null || data.aliases == null || data.formats == null || data.packages?.portable == null) throw new IOException("Check the emulator catalog.");
        return data;
    });
    static readonly Lazy<Dictionary<string, ProgramRule>> rules = new(() => catalog.Value.apps
     .SelectMany(rule => rule.files.Select(file => (file, rule))).ToDictionary(pair => pair.file, pair => pair.rule, Locations.Same));
    static string ProgramName(string path) => rules.Value.GetValueOrDefault(Path.GetFileName(path))?.name ?? Path.GetFileNameWithoutExtension(path);
    internal static ProgramRule InstallRule(string name, string system, string exe)
    {
        if (!rules.Value.TryGetValue(Path.GetFileName(exe), out var rule) || rule.name != name || !rule.systems.Contains(system))
            throw new IOException("This package does not match the requested system.");
        return rule;
    }
    static IEnumerable<string> ManagedPrograms()
    {
        yield return EmulatorInstall.App(false);
        yield return EmulatorInstall.App(true);
        foreach (var (name, app) in catalog.Value.packages.portable) yield return app.ProgramPath(name);
    }
    public List<Detected> detected = [];
    IEnumerable<string> Shortcuts()
    {
        var type = Type.GetTypeFromProgID("WScript.Shell");
        if (type == null) yield break;
        dynamic shell = Activator.CreateInstance(type)!;
        try
        {
            foreach (var folder in new[]{Environment.SpecialFolder.DesktopDirectory,Environment.SpecialFolder.CommonDesktopDirectory,
                             Environment.SpecialFolder.StartMenu,Environment.SpecialFolder.CommonStartMenu})
            {
                var root = Environment.GetFolderPath(folder); if (root == "") continue;
                foreach (var file in Browse(new(root, "", folder is Environment.SpecialFolder.StartMenu or Environment.SpecialFolder.CommonStartMenu)))
                {
                    if (Ext(file) != "lnk") continue;
                    string? target = null; dynamic? link = null;
                    try { link = shell.CreateShortcut(file); target = link.TargetPath; }
                    catch { }
                    finally { if (link != null) Marshal.FinalReleaseComObject(link); }
                    if (target != null && Path.IsPathFullyQualified(target) && !target.StartsWith(@"\\") && rules.Value.ContainsKey(Path.GetFileName(target))) yield return target;
                }
            }
        }
        finally { Marshal.FinalReleaseComObject(shell); }
    }
    // Retain only recognized filenames during this scan. The normal library scan
    // shares its directory walk with discovery. No executable is started here.
    readonly Dictionary<(string path, bool deep), List<string>> programIndex = new();
    static bool Emulator(string path) => rules.Value.TryGetValue(Path.GetFileName(path), out var rule)
     && (rule.systems.Length > 0 || rule.name == "RetroArch");
    IEnumerable<string> IndexFolder(Source source)
    {
        var candidates = new List<string>();
        foreach (var file in Browse(source))
        {
            if (Ext(file) == "exe" && rules.Value.ContainsKey(Path.GetFileName(file))) candidates.Add(file);
            yield return file;
        }
        programIndex[(source.path, source.deep)] = candidates;
    }
    public void FindPrograms(Setup cfg, Library? previous = null)
    {
        var apps = new HashSet<string>(Locations.Same);
        void Check(string file)
        {
            if (!rules.Value.ContainsKey(Path.GetFileName(file)) || !ProgramImage(file)) return;
            var exe = Path.GetFullPath(file);
            apps.Add(exe);
        }
        foreach (var p in cfg.players.Values.Concat(cfg.overrides.Values)) Check(p.exe);
        foreach (string file in ManagedPrograms()) Check(file);
        foreach (var f in cfg.launchers) Check(f);
        if (cfg.shortcuts) try { foreach (var target in Shortcuts()) Check(target); }
            catch (Exception e) when (e is not OperationCanceledException) { warnings.Add("Could not read Windows shortcuts. " + e.Message); }
        void Discover(Source source, bool includeApps)
        {
            cancellation.ThrowIfCancellationRequested();
            var key = (source.path, source.deep);
            if (!Directory.Exists(source.path))
            {
                var warning = (includeApps ? "Emulator folder offline • " : "Offline • ") + source.path;
                if (!warnings.Contains(warning)) warnings.Add(warning);
                return;
            }
            try
            {
                if (!programIndex.ContainsKey(key))
                {
                    if (previous != null && previous.programIndex.TryGetValue(key, out var cached)) programIndex[key] = cached;
                    else foreach (var _ in IndexFolder(source)) { }
                }
                foreach (var file in programIndex[key]) if (includeApps || Emulator(file)) Check(file);
            }
            catch (Exception e) when (e is not OperationCanceledException) { warnings.Add(e.Message); }
        }
        foreach (var source in cfg.sources) Discover(source, false);
        foreach (var folder in cfg.programFolders) Discover(new(folder), true);
        detected = apps.Select(exe => new Detected(ProgramName(exe), exe, Emulator(exe))).OrderBy(d => d.title).ThenBy(d => d.path).ToList();
    }
    static Dictionary<string, string> Fields(string file)
    {
        var result = new Dictionary<string, string>(Locations.Same);
        try
        {
            if (File.Exists(file) && new FileInfo(file).Length < 4 * 1024 * 1024) foreach (var line in File.ReadLines(file))
            {
                var pair = line.Split('=', 2);
                if (pair.Length == 2) result[pair[0].Trim()] = pair[1].Trim().Trim('"');
            }
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { }
        return result;
    }
    static string RetroPath(Dictionary<string, string> settings, string key, string root, string fallback)
    {
        string p = settings.GetValueOrDefault(key, "");
        try
        {
            if (p != "" && p != "default")
            {
                if (p.StartsWith(":/") || p.StartsWith(@":\")) p = p[2..];
                return Locations.Local(Path.GetFullPath(p, root));
            }
        }
        catch { }
        return Path.Combine(root, fallback);
    }
    // Read the header without starting the program or loading a core.
    static bool ProgramImage(string file, bool dll = false)
    {
        try
        {
            if (!File.Exists(file)) return false;
            using var reader = new System.Reflection.PortableExecutable.PEReader(File.OpenRead(file));
            var headers = reader.PEHeaders;
            return headers.PEHeader != null && headers.IsDll == dll && headers.SectionHeaders.Length > 0;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or BadImageFormatException) { return false; }
    }
    public static bool Available(Player p)
    {
        if (!Path.IsPathFullyQualified(p.exe) || !File.Exists(p.exe)) return false;
        if (Emulator(p.exe) && !ProgramImage(p.exe)) return false;
        if (!Path.GetFileName(p.exe).Equals("retroarch.exe", StringComparison.OrdinalIgnoreCase)) return true;
        var core = Regex.Match(p.args, "(?:^|\\s)(?:-L|--libretro)\\s+(?:\"([^\"]+)\"|(\\S+))");
        return !core.Success || ProgramImage(Path.Combine(Path.GetDirectoryName(p.exe)!, core.Groups[1].Success ? core.Groups[1].Value : core.Groups[2].Value), dll: true);
    }
    public async Task<Player> Install(string system, string key, CancellationToken stop, Action<string> progress)
    {
        if (!offers.TryGetValue(system, out var plan) || plan.Key != key) throw new IOException("The recommendation changed. Rescan and try again.");
        return await EmulatorInstall.Install(plan, catalog.Value.packages, stop, progress);
    }
    public void RefreshEmulators(Setup cfg)
    {
        foreach (string exe in ManagedPrograms())
        {
            if (ProgramImage(exe) && !detected.Any(a => Locations.Same.Equals(a.path, exe))) detected.Add(new(ProgramName(exe), exe, true));
        }
        Recommend(cfg, false);
    }
    public readonly Dictionary<string, InstallPlan> offers = new();
    public void Recommend(Setup cfg, bool refresh = true)
    {
        offers.Clear();
        var builds = catalog.Value.packages;
        Dictionary<string, bool> verified = new(Locations.Same);
        bool Exact(string path, string hash)
        {
            if (!verified.TryGetValue(path, out bool ok)) verified[path] = ok = EmulatorInstall.Matches(path, hash);
            return ok;
        }
        if (refresh) FindPrograms(cfg);
        var retro = detected.Where(d => Path.GetFileName(d.path).Equals("retroarch.exe", StringComparison.OrdinalIgnoreCase)).Select(d =>
        {
            var root = Path.GetDirectoryName(d.path)!;
            var settings = Fields(Path.Combine(root, "retroarch.cfg"));
            return (exe: d.path, x64: EmulatorInstall.X64(d.path), cores: RetroPath(settings, "libretro_directory", root, "cores"),
             info: RetroPath(settings, "libretro_info_path", root, "info"), bios: RetroPath(settings, "system_directory", root, "system"));
        }).ToArray();
        foreach (string system in Platforms)
        {
            cancellation.ThrowIfCancellationRequested();
            var selected = cfg.players.GetValueOrDefault(system);
            var preferred = catalog.Value.recommended.GetValueOrDefault(system);
            var portable = preferred == null ? null : builds.portable.GetValueOrDefault(preferred);
            bool extraCore = preferred != null && builds.cores.GetValueOrDefault(preferred)?.loadTested == false;
            List<Choice> list = [];
            void Option(string key, string title, string note, Player? player, bool recommended = false, bool tested = false)
            {
                bool found = player != null && Available(player);
                bool current = player != null && selected != null && Locations.Same.Equals(player.exe, selected.exe) && player.args == selected.args;
                string status = !found ? "" : !tested ? "Local · Version unverified" :
                    portable != null || extraCore ? "File verified" :
                    preferred == "Dolphin" ? "Supported · 2609b · Version checked" : "Supported · 1.22.2 · Core load checked";
                list.Add(new(key, title, note, found, found ? player : null, current, recommended, false, status));
            }
            foreach (var rule in catalog.Value.apps.Where(r => r.systems.Contains(system)))
            {
                var matches = detected.Where(p => rule.files.Contains(Path.GetFileName(p.path), Locations.Same)).ToList();
                if (matches.Count == 0) Option(rule.name, rule.name, "Not detected · Add its folder or choose its program.", null);
                foreach (var app in matches) Option(Id(app.path), rule.name, "Program found · " + app.path, new(app.path, rule.args),
                 rule.name == preferred, rule.name == preferred && Exact(app.path, portable?.exe ?? builds.dolphin.exe));
            }
            if (catalog.Value.cores.TryGetValue(system, out var names)) foreach (var core in names)
            {
                string label = builds.cores.GetValueOrDefault(core)?.name ?? core.Replace('_', ' ');
                if (retro.Length == 0) Option(core, "RetroArch · " + label, "RetroArch not detected · Add its folder to check this core.", null);
                foreach (var ra in retro)
                {
                    var dll = Path.Combine(ra.cores, core + "_libretro.dll");
                    var managed = EmulatorInstall.CoreForApp(core, ra.exe);
                    if (!File.Exists(dll) && ra.x64 && builds.cores.TryGetValue(core, out var pin) && File.Exists(managed) && Exact(managed, pin.sha256)) dll = managed;
                    var fields = Fields(Path.Combine(ra.info, core + "_libretro.info"));
                    var name = fields.GetValueOrDefault("corename", label);
                    bool exists = ProgramImage(dll, dll: true);
                    string note = exists ? "Core found · " + dll + "\n" + ra.exe : "Core missing · Use RetroArch’s Core Downloader\n" + ra.exe;
                    if (exists && core == "mednafen_psx" && !new[] { "scph5500.bin", "scph5501.bin", "scph5502.bin" }.Any(f => File.Exists(Path.Combine(ra.bios, f)))) note += "\nCheck the regional BIOS in RetroArch’s system folder.";
                    if (fields.TryGetValue("supported_extensions", out var types)) note += "\nSupported formats · " + types.ToUpperInvariant();
                    foreach (var field in fields.Where(x => Regex.IsMatch(x.Key, @"^firmware\d+_path$")))
                    {
                        var filename = field.Value;
                        if (string.Equals(fields.GetValueOrDefault(field.Key[..^4] + "opt"), "true", StringComparison.OrdinalIgnoreCase)) continue;
                        if (filename != "" && !Path.IsPathRooted(filename) && !filename.Contains("..") && !File.Exists(Path.Combine(ra.bios, filename))) note += "\nCheck required firmware · " + filename;
                    }
                    Option(Id(ra.exe + "|" + core), "RetroArch · " + name, note, exists ? new(ra.exe, "-L \"" + dll + "\" \"{rom}\"") : null,
                     preferred == core, preferred == core && exists && Exact(ra.exe, builds.retroarch.exe) && Exact(dll, builds.cores[core].sha256));
                }
            }
            bool missing = !list.Any(o => o.recommended && o.installed);
            if (missing && preferred != null && portable != null)
            {
                InstallRule(preferred, system, portable.member);
                var offer = new InstallPlan(system, preferred, null, false, false, portable.sha256);
                offers.Add(system, offer);
                list.RemoveAll(o => o.key == preferred);
                list.Add(new(offer.Key, preferred, portable.Description, false, null, false, true, true,
                    "Windows x64 · " + (portable.rolling ? "Latest build" : portable.tag)));
            }
            else if (missing && preferred != null)
            {
                bool dolphin = preferred == "Dolphin";
                var reuse = dolphin ? null : retro.Where(r => r.x64)
                 .OrderByDescending(r => Locations.Same.Equals(selected?.exe, r.exe))
                 .ThenByDescending(r => cfg.players.Values.Any(p => Locations.Same.Equals(p.exe, r.exe)))
                 .ThenByDescending(r => Exact(r.exe, builds.retroarch.exe)).Select(r => r.exe).FirstOrDefault();
                bool known = reuse == null || Exact(reuse, builds.retroarch.exe);
                bool local = !dolphin && File.Exists(EmulatorInstall.Core(preferred));
                var offer = new InstallPlan(system, preferred, reuse, !dolphin && !local && EmulatorInstall.Cached(builds), local);
                offers.Add(system, offer);
                list.RemoveAll(o => o.recommended || o.key == preferred);
                string title = dolphin ? "Dolphin" : "RetroArch · " + builds.cores[preferred].name;
                list.Add(new(offer.Key, title, EmulatorInstall.Description(offer, builds, known), false, null, false, true, true,
                 extraCore ? "RetroArch 1.22.2 · File verification" :
                 known ? (dolphin ? "Supported · Version checked" : "Supported · Core load checked") : "Core load checked · Local app unverified"));
            }
            if (list.Count == 0 && RomFolders.GetValueOrDefault(system)?.example is string example)
                Option("example", example, "Manual setup · Check the file format and any firmware requirements before choosing a program.", null);
            if (selected != null && !list.Any(c => c.current)) Option("custom", ProgramName(selected.exe), Available(selected) ? selected.exe : "Program or core missing · " + selected.exe, selected);
            if (system is "Xbox Series X|S" or "Xbox One" or "PlayStation 5")
                Option("catalog", "File finder", "Check compatibility before choosing a launcher. Packages may require separate setup.", null);
            suggestions[system] = list.OrderByDescending(c => c.installed).ThenByDescending(c => c.current)
                .ThenByDescending(c => c.recommended).ToList();
        }
    }
}
