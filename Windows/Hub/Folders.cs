record FolderMap(int version, List<Source> folders);
static class Locations
{
    public static readonly StringComparer Same = StringComparer.OrdinalIgnoreCase;
    public static string Local(string path)
    {
        if (string.IsNullOrWhiteSpace(path) || !Path.IsPathFullyQualified(path) || path.StartsWith(@"\\") || path.StartsWith("//") ||
           path.Length > 4096 || path.IndexOfAny(['"', '*', '?', '<', '>', '|', '\0']) >= 0 || path.LastIndexOf(':') != 1)
            throw new IOException("Choose a local folder or mapped drive.");
        return Path.TrimEndingDirectorySeparator(Path.GetFullPath(path));
    }
    // An imported origin is an identity hint only. Never open a foreign path.
    public static string Origin(string p)
    {
        if (!p.StartsWith('/')) return Local(p);
        if (p.StartsWith("//") || p.Length > 4096 || p.Contains('\0') || p.Split('/').Any(x => x is ".." or ".")) throw new IOException("Invalid folder origin.");
        return p.Length == 1 ? p : p.TrimEnd('/');
    }
    public static void Link(Setup setup, Source source, int index = -1)
    {
        var path = Local(source.path);
        if (source.platform != "" && !Library.Platforms.Contains(source.platform)) throw new IOException("Select a supported platform.");
        var origin = string.IsNullOrEmpty(source.origin) ? path : Origin(source.origin);
        if (setup.sources.Where((s, i) => i != index).Any(s => Same.Equals(Path.TrimEndingDirectorySeparator(s.path), path)
            || Same.Equals(string.IsNullOrEmpty(s.origin) ? s.path : s.origin, origin)))
            throw new IOException("This folder is already linked. Use Relink to change its location.");
        var next = new Source(path, source.platform, source.deep, Same.Equals(origin, path) ? "" : origin);
        if (index < 0) setup.sources.Add(next); else setup.sources[index] = next;
    }
    // Validate the entire batch before publishing it. An existing link may have a
    // portable identity or different scan options, so a repeated choice is a no-op.
    public static void AddFolders(Setup setup, IEnumerable<string> paths, string platform = "", bool deep = true, bool programs = false)
    {
        var next = new Setup { sources = [.. setup.sources], programFolders = [.. setup.programFolders] };
        foreach (var path in paths.Select(Local).Distinct(Same))
        {
            if (!Directory.Exists(path)) throw new IOException("Folder unavailable · " + path);
            if (programs)
            {
                if (!next.programFolders.Contains(path, Same)) next.programFolders.Add(path);
            }
            else if (!next.sources.Any(s => Same.Equals(Path.TrimEndingDirectorySeparator(s.path), path)))
                Link(next, new Source(path, platform, deep));
        }
        setup.sources = next.sources;
        setup.programFolders = next.programFolders;
    }
    public static FolderMap ReadMap(string file)
    {
        if (new FileInfo(file).Length > 1024 * 1024) throw new IOException("This folder map is too large.");
        var map = JsonSerializer.Deserialize<FolderMap>(File.ReadAllText(file));
        if (map is not { version: 1, folders.Count: > 0 and <= 512 }) throw new IOException("Select a VibeHub folder map.");
        var check = new Setup();
        foreach (var row in map.folders)
        {
            if (row == null) throw new IOException("Missing folder.");
            var path = Origin(row.path); var origin = Origin(string.IsNullOrEmpty(row.origin) ? path : row.origin);
            if (row.platform != "" && !Library.Platforms.Contains(row.platform)) throw new IOException("Unknown platform.");
            if (check.sources.Any(s => Same.Equals(s.path, path) || Same.Equals(s.origin, origin))) throw new IOException("Duplicate or case-conflicting folder. Rename one before importing.");
            check.sources.Add(row with { path = path, origin = origin });
        }
        return new(1, check.sources);
    }
}
partial class Library
{
    List<Source> roots = [];
    string originalES = "", currentES = "";
    void PrepareFolders(Setup cfg)
    {
        roots = cfg.sources.OrderByDescending(s => s.path.Length).ToList();
        currentES = cfg.esRoms; originalES = cfg.esOrigin;
        organised = cfg.organised;
        originalRomNames = cfg.romCoverNames;
        movedIds = organised.Values.ToHashSet();
    }
    static bool Under(string path, string root) => root != "" && path.StartsWith(Path.EndsInDirectorySeparator(root) ? root : root + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase);
    Dictionary<string, string> organised = new();
    Dictionary<string, string> originalRomNames = new();
    HashSet<string> movedIds = [];
    string GameId(string path)
    {
        var key = LocationId(path);
        if (organised.TryGetValue(key, out var original)) return original;
        // A new file at a vacated path must not inherit the moved game's history.
        while (movedIds.Contains(key)) key = Id("reimport:" + key);
        return key;
    }
    string LocationId(string path)
    {
        foreach (var src in roots) if (Under(path, src.path))
        {
            if (!string.IsNullOrEmpty(src.origin))
            {
                var rel = Path.GetRelativePath(src.path, path);
                if (src.origin.StartsWith('/'))
                {
                    string key = src.origin.TrimEnd('/') + "/" + rel.Replace('\\', '/');
                    return Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(Encoding.UTF8.GetBytes(key)))[..20];
                }
                return Id(Path.Combine(src.origin, rel));
            }
            break;
        }
        if (originalES != "" && Under(path, currentES)) return Id(Path.Combine(originalES, Path.GetRelativePath(currentES, path)));
        return Id(path);
    }
    public static string SteamFolder(Setup cfg)
    {
        if (cfg.steamHome != "") return cfg.steamHome;
        try
        {
            if (Microsoft.Win32.Registry.GetValue(@"HKEY_CURRENT_USER\Software\Valve\Steam", "SteamPath", null) is string p)
                return Locations.Local(p);
        }
        catch { }
        return "";
    }
    public static string EsFolder(Setup cfg) => cfg.esHome != "" ? cfg.esHome : Path.Combine(Env.Home, "ES-DE");
    public static string EsDirectory(Setup cfg)
    {
        if (cfg.esRoms != "") return cfg.esRoms;
        try
        {
            // ES-DE writes sibling settings directly after the XML declaration.
            var options = new System.Xml.XmlReaderSettings { ConformanceLevel = System.Xml.ConformanceLevel.Fragment };
            using var xml = System.Xml.XmlReader.Create(Path.Combine(EsFolder(cfg), @"settings\es_settings.xml"), options);
            while (xml.Read()) if (xml.GetAttribute("name") == "ROMDirectory") return xml.GetAttribute("value")?.Replace("~", Env.Home) ?? "";
            return "";
        }
        catch { return ""; }
    }
}
