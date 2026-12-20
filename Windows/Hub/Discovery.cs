using System.IO.Compression;
using System.Text.RegularExpressions;

record Choice(string key, string title, string note, bool installed, Player? player, bool current = false, bool recommended = false, bool install = false, string status = "");
partial class Library
{
    public Dictionary<string, List<Choice>> suggestions = new();
    public Dictionary<string, string> review = new();
    public Dictionary<string, int> counts = new(StringComparer.OrdinalIgnoreCase);
    Dictionary<string, string> overrides = new();
    readonly HashSet<string> visited = new(StringComparer.OrdinalIgnoreCase);
    static string Ext(string p) => Path.GetExtension(p).TrimStart('.').ToLowerInvariant();
    static readonly HashSet<string> ignore = new(StringComparer.OrdinalIgnoreCase) { "$RECYCLE.BIN", "System Volume Information", "Windows", "Windows.old", "Recovery", "$WinREAgent", "$Windows.~BT", "PerfLogs", "WindowsApps", ".git", "node_modules", "Code Cache", "GPUCache", "Cache_Data", "WinSxS", "AppRepository", "ShaderCache" };
    public CancellationToken cancellation;
    IEnumerable<string> Browse(Source source)
    {
        Stack<string> stack = new(); stack.Push(source.path);
        var opts = new EnumerationOptions { AttributesToSkip = FileAttributes.System | FileAttributes.ReparsePoint | FileAttributes.Offline, IgnoreInaccessible = true };
        while (stack.TryPop(out var path))
        {
            cancellation.ThrowIfCancellationRequested();
            FileInfo[] files;
            try
            {
                var dir = new DirectoryInfo(path);
                files = dir.GetFiles("*", opts);
                // A broad library root can include backup, development and test folders.
                // An explicitly selected source still takes precedence over the marker.
                if (!Locations.Same.Equals(path, source.path) && files.Any(f => Locations.Same.Equals(f.Name, ".vibehubignore"))) continue;
                if (source.deep) foreach (var child in dir.EnumerateDirectories("*", opts)) if (!ignore.Contains(child.Name)) stack.Push(child.FullName);
            }
            catch (Exception e) when (e is UnauthorizedAccessException or IOException) { continue; }
            foreach (var file in files) { cancellation.ThrowIfCancellationRequested(); yield return file.FullName; }
        }
    }
    static string? FolderSystem(string path)
    {
        for (var d = Directory.GetParent(path); d != null; d = d.Parent)
        {
            var system = d.Name.Trim();
            if (system.Equals("Other", StringComparison.OrdinalIgnoreCase)) continue;
            if (SeriesFolder.IsMatch(system)) return Series;
            if (FiveFolder.IsMatch(system)) return PS5;
            if (systems.TryGetValue(system, out var p)) return p;
            if (names.TryGetValue(system, out p)) return p;
            system = Regex.Replace(system, @"^(Sony|Nintendo|Sega|Microsoft|NEC)\s*[-_ ]\s*|\s*[-_ ]?(games|roms|isos)$", "", RegexOptions.IgnoreCase).Trim();
            if (systems.TryGetValue(system, out p) || names.TryGetValue(system, out p)) return p;
        }
        return null;
    }
    static Dictionary<string, string>? platformNames;
    static Dictionary<string, string> names => platformNames ??= Platforms.ToDictionary(x => x, x => x, StringComparer.OrdinalIgnoreCase);
    // Dolphin stores fonts, DSP data and Wii system files under folders named GC
    // and Wii. A folder name alone is never evidence that a .bin is a disc.
    static bool DolphinData(string path, string platform, bool offline = false)
    {
        if (Ext(path) != "bin" || platform is not ("Wii" or "GameCube")) return false;
        if (offline || !File.Exists(path))
            return Path.GetFileName(path).ToLowerInvariant() is "fst.bin" or "misc.bin" or "nwc24dl.bin" or "nwc24fl.bin" or "nwc24fls.bin"
             or "dsp_coef.bin" or "dsp_rom.bin" or "font_japanese.bin" or "font_western.bin";
        try { return IdentifyDisc(path) is not ("Wii" or "GameCube"); }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { return true; }
    }
    public static void CheckGameFile(Title g)
    {
        if (g.kind == "rom" && DolphinData(g.path, g.platform))
            throw new IOException("This file is not a Wii or GameCube disc. Rescan the library and select a game image.");
    }
    static string? IdentifyDisc(string path)
    {
        using var fs = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
        if (fs.Length < 0x10000) return null;
        byte[] data = new byte[65536]; fs.ReadExactly(data);
        if (data.AsSpan(28, 4).SequenceEqual(new byte[] { 0xc2, 0x33, 0x9f, 0x3d })) return "GameCube";
        if (data.AsSpan(24, 4).SequenceEqual(new byte[] { 0x5d, 0x1c, 0x9e, 0xa3 })) return "Wii";
        var header = Encoding.ASCII.GetString(data);
        if (header.Contains("PSP GAME") || header.Contains("PSP_GAME")) return "PSP";
        if (header.Contains("SEGA SEGASATURN")) return "Saturn";
        if (header.Contains("SEGA SEGAKATANA")) return "Dreamcast";
        if (header.Contains("SEGADISCSYSTEM")) return "Sega CD";
        if (header.Contains("PLAYSTATION"))
        {
            if (header.Contains("BOOT2") || header.Contains("PLAYSTATION 2")) return "PlayStation 2";
            if (header.Contains("BOOT = cdrom:") || header.Contains("PS-X EXE")) return "PlayStation";
        }
        return null;
    }
    static string? ArchiveSystem(string path)
    {
        try
        {
            using var a = ZipFile.OpenRead(path);
            if (a.Entries.Count > 20000) return null;
            var entries = a.Entries.Where(f => f.Length > 0 && !f.FullName.Contains("__MACOSX")).ToList();
            if (entries.Count == 0) return null;
            var hits = new HashSet<string>();
            foreach (var f in entries)
            {
                var ext = Ext(f.Name);
                if (ext is "md" or "bin" or "zip" or "7z" or "rar" or "m3u" or "iso" or "img" or "cue" or "chd" or "int" or "gen" or "tap" or "bs" or "col" or "sg" or "adf" or "hdf" or "toc") continue;
                if (formats.TryGetValue(ext, out var sys)) hits.Add(sys);
            }
            if (hits.Count == 1) return hits.First();
            if (hits.Count > 1) return "Other";
        }
        catch (Exception ex) when (ex is IOException or InvalidDataException or UnauthorizedAccessException) { }
        return null;
    }
    bool Inspect(string path, string preset)
    {
        if (!visited.Add(path)) return games.ContainsKey(GameId(path));
        var id = GameId(path); if (games.ContainsKey(id)) return true;
        string ext = Ext(path);
        string? platform = overrides.GetValueOrDefault(id) ?? (preset == "" ? FolderSystem(path) : preset);
        if (Modern(path)) return InspectModern(path, platform, preset);
        if (ext == "bin" && platform is "PlayStation 4" or "PlayStation 5" or "Xbox Series X|S" or "Xbox One") return false;
        // A Series/PS5 folder may also contain documents and other consoles' ROMs.
        if (preset == "" && !overrides.ContainsKey(id) && platform is (Series or PS5) &&
           ext is not ("iso" or "zip" or "7z" or "7zip" or "rar")) platform = null;
        if (ext == "bin" && (File.Exists(Path.ChangeExtension(path, ".cue")) || File.Exists(Path.ChangeExtension(path, ".gdi")) ||
         Directory.EnumerateFiles(Path.GetDirectoryName(path)!, "*.cue").Any())) return false;
        if (ext == "img" && File.Exists(Path.ChangeExtension(path, ".ccd"))) return false;
        if (ext == "bin" && Regex.IsMatch(Path.GetFileName(path), @"^(scph|bios|firmware|dc_boot|dc_flash|psxonpsp|ps1_rom|gba_bios)", RegexOptions.IgnoreCase)) return false;
        if (platform == null)
        {
            bool romDir = Regex.IsMatch(path, @"[\\/](?:[^\\/]*\broms?|isos?|retro games|emulation)[\\/]", RegexOptions.IgnoreCase);
            switch (ext)
            {
                case "zip": platform = ArchiveSystem(path); if (platform == null || platform == "Other") { review[id] = path; return false; } break;
                case "7z": case "7zip": case "rar": if (romDir) review[id] = path; return false;
                case "iso":
                case "bin":
                case "img":
                case "ciso":
                    if (ext == "bin" && new FileInfo(path).Length < 1048576 && !romDir) return false;
                    platform = IdentifyDisc(path);
                    if (platform == null) { if (romDir || ext != "bin" || new FileInfo(path).Length >= 100000000) review[id] = path; return false; }
                    break;
                case "cue":
                case "m3u":
                case "chd":
                case "toc":
                case "mds":
                case "ccd":
                case "cso":
                    if (ext != "m3u" && ext != "toc" || romDir) review[id] = path;
                    return false;
                case "md":
                case "gen":
                case "int":
                case "col":
                case "bs":
                case "sg":
                case "chf":
                case "tap":
                case "adf":
                case "hdf":
                case "ipf":
                    if (!romDir) return false;
                    if (ext == "md" && new FileInfo(path).Length < 32768) return false;
                    review[id] = path; return false;
                default: if (!formats.TryGetValue(ext, out platform)) return false; break;
            }
        }
        Rom(path, platform); return games.ContainsKey(id);
    }
}
