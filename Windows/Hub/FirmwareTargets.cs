// The view may request one of the currently displayed placements. It cannot
// choose a source path, executable, or output path. Never merge emulator profiles.
partial class Library
{
    internal static IEnumerable<Detected> FirmwarePrograms(Detected[] detected) =>
        detected.Where(p => p.emulator).Select(p => p.path)
            .Concat(ManagedPrograms())
            .Distinct(Locations.Same).Where(p => ProgramImage(p) && FirmwareLibrary.LocalDirectory(Path.GetDirectoryName(p)!))
            .Select(p => new Detected(ProgramName(p), p, true));

    internal static string? RetroSystem(string exe)
    {
        var root = Path.GetDirectoryName(exe)!;
        var file = Path.Combine(root, "retroarch.cfg");
        var fields = Fields(file);
        var path = Path.Combine(root, "system");
        if (!File.Exists(file)) return path;
        if (!fields.TryGetValue("system_directory", out var value) ||
           fields.GetValueOrDefault("systemfiles_in_content_dir") == "true") return null;
        // Never take a write path from the config file.
        value = value.Replace('/', '\\').TrimEnd('\\');
        return value is "default" or "system" or @":\system" || Locations.Same.Equals(value, path) ? path : null;
    }
}

static partial class FirmwareLibrary
{
    // Only offer a launch-local system directory for cores that read these
    // fixed, fingerprinted filenames directly. Preserve existing regional sets.
    internal static string[] RetroLaunch(Title game, Setup cfg)
    {
        var player = cfg.For(game);
        if (player == null || player.args.Contains("--config", StringComparison.OrdinalIgnoreCase) ||
           player.args.Contains("-c ", StringComparison.OrdinalIgnoreCase)) return [];
        var (folder, core) = game.platform switch
        {
            "PlayStation" => ("PS1", "mednafen_psx"),
            "Game Boy" or "Game Boy Color" => (game.platform, "gambatte"),
            "Game Boy Advance" => (game.platform, "mgba"),
            "Sega CD" => (game.platform, "genesis_plus_gx"),
            "Saturn" => (game.platform, "mednafen_saturn"),
            "Atari Lynx" => (game.platform, "handy"),
            "3DO" => (game.platform, "opera"),
            "Intellivision" => (game.platform, "freeintv"),
            "NEC PC-FX" => ("PC-FX", "mednafen_pcfx"),
            _ => ("", "")
        };
        if (core == "" || !player.args.Replace('/', '\\').Contains("\\" + core + "_libretro.dll\"", StringComparison.OrdinalIgnoreCase)) return [];
        try
        {
            var normal = Library.RetroSystem(player.exe);
            if (normal == null || !LocalDirectory(normal)) return [];
            var specs = Catalog.Single(c => c.folder == folder).files;
            if (specs.Any(n => n.names.Split('|').Any(name => Path.Exists(Path.Combine(normal, name))))) return [];
            var sources = cfg.sources.Select(s => s.path).ToArray();
            var root = Env.Test ? Library.RomRoot(sources.First(s => Locations.Same.Equals(Path.GetFileName(s), "ROMs"))) : Root(sources);
            var dir = DirectoryFor(root, folder);
            if (dir.Contains('#') || dir.Contains('|')) return [];
            var matches = specs.Select(n => Find(n, dir, [dir])).ToArray();
            if (!matches.Any(f => f.status == "Verified") || matches.Any(f => f.status is "Check file" or "Detected") ||
               (folder == "Intellivision" && matches.Any(f => f.status != "Verified"))) return [];
            return ["system_directory = \"" + dir.Replace('\\', '/') + "\"", "systemfiles_in_content_dir = \"false\""];
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or JsonException or ArgumentException or InvalidOperationException)
        {
            return []; // An offline firmware library must not block normal launches.
        }
    }
    internal record Target(string id, string app, string folder, string name, string directory, string status, int index);
    internal record Home(string app, string directory);

    static bool DefaultBios(string ini, string section, string key)
    {
        if (!File.Exists(ini)) return true;
        var file = new FileInfo(ini);
        if (!LocalDirectory(file.DirectoryName!) || file.Length > 4 * 1024 * 1024 || (file.Attributes & Unsafe) != 0) return false;
        bool active = false;
        foreach (var raw in File.ReadLines(ini))
        {
            var line = raw.Trim();
            if (line.StartsWith('[')) active = Locations.Same.Equals(line, section);
            if (!active) continue;
            var pair = line.Split('=', 2);
            if (pair.Length == 2 && Locations.Same.Equals(pair[0].Trim(), key) &&
               !Locations.Same.Equals(pair[1].Trim().Trim('"'), "bios")) return false;
        }
        return true;
    }
    static Home? Profile(Detected program)
    {
        var app = program.title;
        var exeDir = Path.GetDirectoryName(program.path)!;
        bool portable = File.Exists(Path.Combine(exeDir, "portable.txt")) || File.Exists(Path.Combine(exeDir, "portable.ini"));
        string home;
        switch (app)
        {
            case "RetroArch":
                return Library.RetroSystem(program.path) is string dir ? new(app, dir) : null;
            case "PCSX2":
                home = portable ? exeDir : Path.Combine(Documents, app);
                if (!DefaultBios(Path.Combine(home, "inis", "PCSX2.ini"), "[Folders]", "Bios")) return null;
                return new(app, Path.Combine(home, "bios"));
            case "DuckStation":
                var legacy = Path.Combine(Documents, app);
                var modern = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), app);
                if (!portable && Directory.Exists(legacy) && Directory.Exists(modern)) return null;
                home = portable ? exeDir : Directory.Exists(legacy) ? legacy : modern;
                if (!DefaultBios(Path.Combine(home, "settings.ini"), "[BIOS]", "SearchDirectory")) return null;
                return new(app, Path.Combine(home, "bios"));
            case "Ryujinx":
                home = Path.Combine(exeDir, "portable");
                return new(app, Path.Combine(Directory.Exists(home) ? home : Path.Combine(AppData, app), "system"));
            case "suyu":
            case "Azahar":
                home = Path.Combine(exeDir, "user");
                return new(app, Path.Combine(Directory.Exists(home) ? home : Path.Combine(AppData, app), app == "suyu" ? "keys" : "sysdata"));
            default: return null;
        }
    }
    internal static bool Supports(string app, string system, Need need) => app switch
    {
        "PCSX2" => system == "PS2",
        "DuckStation" => system == "PS1",
        "Ryujinx" or "suyu" => system == "Switch" && need.Key,
        "Azahar" => system == "Nintendo 3DS" && need.Key,
        "RetroArch" => system is not ("PS2" or "PS3" or "PS Vita" or "Switch" or "Nintendo 3DS" or "GameCube" or "Wii" or "Xbox" or "Nintendo DSi"),
        _ => false
    };

    internal static IEnumerable<Target> Placements(Inventory scan, Home home)
    {
        foreach (var row in scan.rows)
            for (int i = 0; i < row.files.Length; i++)
            {
                var result = row.files[i];
                var need = Requirement(row.folder, i);
                if (!Supports(home.app, row.folder, need) || result.source != "Folder" ||
                   result.status is not ("Detected" or "Verified") || !need.Accepts(result.name)) continue;
                var dir = row.folder == "Dreamcast" ? Path.Combine(home.directory, "dc") : home.directory;
                var source = new FileInfo(Path.Combine(scan.path, row.folder, result.name));
                if (!source.Exists || (source.Attributes & Unsafe) != 0) continue;
                var dest = Path.Combine(dir, result.name);
                string id = Library.Id($"{source.FullName}|{source.Length}|{source.LastWriteTimeUtc.Ticks}|{home.app}|{dest}");
                string status = Path.Exists(dest) ? "Already present" : "Copy";
                if (!SafeTarget(dir, false)) status = "Check folder";
                yield return new(id, home.app, row.folder, result.name, dir, status, i);
            }
    }
    static bool SafeTarget(string path, bool create)
    {
        try
        {
            var dir = new DirectoryInfo(path);
            for (int missing = 0; !dir.Exists; missing++)
            {
                if (dir.LinkTarget != null || File.Exists(dir.FullName) || missing >= 2 || dir.Parent == null) return false;
                dir = dir.Parent;
            }
            if (!LocalDirectory(dir.FullName)) return false;
            if (create)
            {
                var parent = Path.GetDirectoryName(path)!;
                if (!Directory.Exists(parent)) CheckFolder(parent, true);
                return CheckFolder(path, true);
            }
            return !Directory.Exists(path) || CheckFolder(path, false);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { return false; }
    }
    static IEnumerable<Target> Targets(Inventory scan, Detected[] programs)
    {
        var homes = new List<Home>();
        foreach (var p in Library.FirmwarePrograms(programs))
        {
            try { if (Profile(p) is { } home) homes.Add(home); }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException) { }
        }
        return homes.SelectMany(h => Placements(scan, h)).DistinctBy(t => t.id);
    }
    internal static async Task<bool> CopyToEmulator(string[] roots, Detected[] programs, string choice)
    {
        var root = Root(roots);
        return await PlaceChoice(root, Targets(Scan(root, false, false), programs), choice);
    }
    internal static async Task<bool> PlaceChoice(string root, IEnumerable<Target> offered, string choice)
    {
        var option = offered.SingleOrDefault(t => t.id == choice && t.status == "Copy")
            ?? throw new IOException("The file or emulator changed. Refresh and review the destination again.");
        if (!SafeTarget(option.directory, true)) throw new IOException("Check the emulator folder and its permissions.");
        var source = Path.Combine(DirectoryFor(root, option.folder), option.name);
        await CopyLocal(Requirement(option.folder, option.index), source, option.directory, default);
        return true;
    }
}
