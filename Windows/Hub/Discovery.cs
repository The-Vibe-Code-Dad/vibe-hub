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
    static string Ext(string p) => p.EndsWith(".p8.png", StringComparison.OrdinalIgnoreCase) ? "p8.png" : Path.GetExtension(p).TrimStart('.').ToLowerInvariant();
    static readonly HashSet<string> ignore = new(StringComparer.OrdinalIgnoreCase) { "$RECYCLE.BIN", "System Volume Information", "Windows", "Windows.old", "Recovery", "$WinREAgent", "$Windows.~BT", "PerfLogs", "WindowsApps", ".git", "node_modules", "Code Cache", "GPUCache", "Cache_Data", "WinSxS", "AppRepository", "ShaderCache" };
    public CancellationToken cancellation;
    static bool SystemFiles(string name) => name.ToLowerInvariant() is "firmware" or "bios" or "keys";
    IEnumerable<string> Browse(Source source)
    {
        for (var parent = new DirectoryInfo(source.path); parent != null; parent = parent.Parent)
            if (SystemFiles(parent.Name)) yield break;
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
                if (source.deep) foreach (var child in dir.EnumerateDirectories("*", opts))
                    if (!ignore.Contains(child.Name) && !SystemFiles(child.Name)) stack.Push(child.FullName);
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
    static bool DolphinBin(string ext, string platform) => ext == "bin" && platform is "Wii" or "GameCube";
    // The PS2 rule launches a BIN. Only expose it when the entire CUE describes
    // this one data track. Other systems keep their descriptor as the entry point.
    static bool SinglePs2Track(string path)
    {
        var cue = new FileInfo(Path.ChangeExtension(path, ".cue"));
        if (!cue.Exists || cue.Length is <= 0 or > 65536 || cue.Attributes.HasFlag(FileAttributes.ReparsePoint)) return false;
        var bytes = new FileInfo(path).Length;
        if (bytes == 0 || bytes % 2352 != 0) return false;
        var lines = File.ReadAllLines(cue.FullName).Select(s => s.Trim()).Where(s => s.Length != 0).ToArray();
        return lines.Length == 3 && lines[0].Equals($"FILE \"{Path.GetFileName(path)}\" BINARY", StringComparison.OrdinalIgnoreCase)
            && lines[1].Equals("TRACK 01 MODE2/2352", StringComparison.OrdinalIgnoreCase)
            && lines[2].Equals("INDEX 01 00:00:00", StringComparison.OrdinalIgnoreCase);
    }
    static bool DolphinData(string path, string platform, bool offline = false)
    {
        if (!DolphinBin(Ext(path), platform)) return false;
        if (Path.GetFileName(path).ToLowerInvariant() is "fst.bin" or "misc.bin" or "nwc24dl.bin" or "nwc24fl.bin" or "nwc24fls.bin"
            or "dsp_coef.bin" or "dsp_rom.bin" or "font_japanese.bin" or "font_western.bin") return true;
        if (offline || !File.Exists(path)) return false;
        try { return IdentifyDisc(path) != platform; }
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
    static bool Archive(string ext) => ext is "zip" or "7z" or "7zip" or "rar";
    static bool CompressedDisc(string path)
    {
        // Direct3D shaders also use .cso.
        using var file = File.OpenRead(path);
        Span<byte> tag = stackalloc byte[4];
        return file.Read(tag) == tag.Length && (tag.SequenceEqual("CISO"u8) || tag.SequenceEqual("ZISO"u8));
    }
    static bool GenesisHeader(Stream input)
    {
        Span<byte> prefix = stackalloc byte[260];
        return input.ReadAtLeast(prefix, prefix.Length, false) == prefix.Length && prefix[256..].SequenceEqual("SEGA"u8);
    }
    // A folder hint can disambiguate a game, but an arbitrary ZIP in that
    // folder can also be an installer, a backup or a set of accessories.
    string? ArchiveSystem(string path, string? hint)
    {
        var rule = hint == null ? null : RomFolders.GetValueOrDefault(hint);
        bool vita = hint == "PS Vita" && Ext(path) is "zip" or "vpk";
        if (Ext(path) != "zip" && !vita)
        {
            if (hint == null || rule?.formats.Contains("7z") != true && !catalog.Value.cores.ContainsKey(hint)) return null;
            return Ext(path) == "rar" ? HasPrefix(path, "Rar!\x1a\x07"u8, 8) ? hint : null
                : HasPrefix(path, [0x37, 0x7a, 0xbc, 0xaf, 0x27, 0x1c], 32) ? hint : null;
        }
        try
        {
            using var a = ZipFile.OpenRead(path);
            if (a.Entries.Count > 20000) return null;
            var hits = new HashSet<string>();
            var vitaRoots = new HashSet<string>(Locations.Same);
            var metadata = new HashSet<string>(Locations.Same);
            bool disc = false, chips = false;
            foreach (var f in a.Entries)
            {
                cancellation.ThrowIfCancellationRequested();
                if (f.Length == 0 || f.FullName.Contains("__MACOSX") || f.Name.StartsWith("._")) continue;
                var ext = Ext(f.Name);
                if (ext is "exe" or "msi" or "dll" or "bat" or "cmd" or "lnk") return null;
                if (vita)
                {
                    // A VPK suffix is also used for unrelated PC data. Require
                    // a boot file and metadata under the same archive prefix.
                    var member = f.FullName.Replace('\\', '/');
                    if (Path.GetFileName(member).Equals("eboot.bin", StringComparison.OrdinalIgnoreCase))
                        vitaRoots.Add(member[..^"eboot.bin".Length]);
                    if (("/" + member).EndsWith("/sce_sys/param.sfo", StringComparison.OrdinalIgnoreCase))
                        metadata.Add(member[..^"sce_sys/param.sfo".Length]);
                    continue;
                }
                if ((hint is "Arcade" or "Neo Geo" || rule?.formats.All(x => x is "zip" or "7z") == true) &&
                    (ext is "rom" or "bin" || Regex.IsMatch(ext, @"^(?:[a-z]?\d+[a-z]?)$"))) chips = true;
                if (rule != null && !rule.formats.Contains(ext)) continue;
                if (ext is "md" or "bin")
                {
                    if (ext == "bin" && hint != null && rule != null) hits.Add(hint);
                    else if (f.Length >= 260)
                    {
                        using var input = f.Open();
                        if (GenesisHeader(input)) hits.Add(hint ?? "Genesis");
                    }
                    continue;
                }
                if (f.Name.Equals("exefs.nsp", StringComparison.OrdinalIgnoreCase)) continue;
                if (rule != null && !Archive(ext)) { hits.Add(hint!); continue; }
                if (ext is "iso" or "img" or "cue" or "chd" or "ccd" or "cso" or "ciso") { disc = true; continue; }
                if (Archive(ext) || ext is "pkg" or "m3u" or "int" or "tap" or "bs" or "col" or "sg" or "adf" or "hdf" or "toc" or "dmg") continue;
                if (formats.TryGetValue(ext, out var sys) && sys != "Other") hits.Add(sys);
            }
            if (vita) return vitaRoots.Overlaps(metadata) ? hint : null;
            if (chips) return hint;
            if (hits.Count == 1) return hint ?? hits.First();
            if (disc && hits.Count == 0 && hint is "PlayStation" or "PlayStation 2" or "PSP" or "GameCube" or "Wii"
                or "Sega CD" or "Saturn" or "Dreamcast" or "Xbox" or "Xbox 360" or "Arcade") return hint;
        }
        catch (Exception ex) when (ex is IOException or InvalidDataException or UnauthorizedAccessException or NotSupportedException) { }
        return null;
    }
    bool Inspect(string path, string preset, bool manual = false, string? layout = null,
        string title = "", string desc = "", string sys = "", string art = "")
    {
        if (!visited.Add(path) && !manual) return games.ContainsKey(GameId(path));
        var id = GameId(path); if (games.ContainsKey(id)) return true;
        string ext = Ext(path);
        string? platform = overrides.GetValueOrDefault(id) ?? layout ?? (preset == "" ? FolderSystem(path) : preset);
        if (Modern(path)) return InspectModern(path, platform, preset);
        if (!overrides.ContainsKey(id))
        {
            // Let Rom validate loose Dolphin .bin headers. The shared format list
            // also controls archive members, where a filename alone is insufficient.
            if (!manual && layout != null && RomFolders.TryGetValue(layout, out var rule) &&
                !rule.formats.Contains(ext) && !DolphinBin(ext, layout)) return false;
            if (!formats.ContainsKey(ext) && (platform == null || RomFolders.GetValueOrDefault(platform)?.formats.Contains(ext) != true)) return false;
            if (ext == "nup" && !HasPrefix(path, "NUP\u0001"u8, 128)) return false;
            // .md is also used for documentation. A cartridge header can
            // identify loose Genesis files even outside a named system folder.
            if ((ext == "gen" && platform == null) || ext == "md")
            {
                bool cartridge = false;
                if (new FileInfo(path).Length >= 32768)
                {
                    using var input = File.OpenRead(path);
                    cartridge = GenesisHeader(input);
                }
                if (cartridge) platform ??= "Genesis";
                else if (ext == "md" && !manual) return false;
            }
            if (Archive(ext) || (ext == "vpk" && platform == "PS Vita"))
            {
                platform = ArchiveSystem(path, platform);
                if (platform == null)
                {
                    if (manual) review[id] = path;
                    return false;
                }
            }
            if (ext == "cso" && !manual && !CompressedDisc(path)) return false;
            if (ext == "nsp" && !manual && Path.GetFileName(path).Equals("exefs.nsp", StringComparison.OrdinalIgnoreCase)) return false;
            if (ext == "cue" && platform == "PlayStation 2" && !manual) return false;
        }
        if (ext == "bin" && platform is "PlayStation 4" or "PlayStation 5" or "Xbox Series X|S" or "Xbox One") return false;
        // A Series/PS5 folder may also contain documents and other consoles' ROMs.
        if (preset == "" && !overrides.ContainsKey(id) && platform is (Series or PS5) &&
           ext is not ("iso" or "zip" or "7z" or "7zip" or "rar")) platform = null;
        if (ext == "bin" && (File.Exists(Path.ChangeExtension(path, ".gdi")) ||
            (Directory.EnumerateFiles(Path.GetDirectoryName(path)!, "*.cue").Any() &&
             !(platform == "PlayStation 2" && File.Exists(Path.ChangeExtension(path, ".cue")))))) return false;
        if (ext == "img" && File.Exists(Path.ChangeExtension(path, ".ccd"))) return false;
        if (ext == "bin" && Regex.IsMatch(Path.GetFileName(path), @"^(scph|bios|firmware|dc_boot|dc_flash|psxonpsp|ps1_rom|gba_bios)", RegexOptions.IgnoreCase)) return false;
        if (platform == null)
        {
            bool romDir = Regex.IsMatch(path, @"[\\/](?:[^\\/]*\broms?|isos?|retro games|emulation)[\\/]", RegexOptions.IgnoreCase);
            switch (ext)
            {
                case "iso":
                case "bin":
                case "img":
                case "ciso":
                    if (ext == "bin" && new FileInfo(path).Length < 1048576 && !romDir && !manual) return false;
                    platform = IdentifyDisc(path);
                    if (platform == null) { if (manual || romDir || ext != "bin") review[id] = path; return false; }
                    break;
                case "cue":
                case "m3u":
                case "chd":
                case "toc":
                case "mds":
                case "ccd":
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
        Rom(path, platform, title, desc, sys, art); return games.ContainsKey(id);
    }
}
