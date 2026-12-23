using System.Text.RegularExpressions;

// A public index contains filenames only. Cache locally for the offline preview.
// An index can suggest a spelling, never a path, a different release or a new extension.
static class RomCovers
{
    static readonly object gate = new();
    static readonly Dictionary<string, string> Repos = new()
    {
        ["Game Boy"] = "Nintendo_-_Game_Boy",
        ["Game Boy Color"] = "Nintendo_-_Game_Boy_Color",
        ["Game Boy Advance"] = "Nintendo_-_Game_Boy_Advance",
        ["Nintendo 64"] = "Nintendo_-_Nintendo_64",
        ["GameCube"] = "Nintendo_-_GameCube",
        ["Nintendo DS"] = "Nintendo_-_Nintendo_DS",
        ["Nintendo 3DS"] = "Nintendo_-_Nintendo_3DS",
        ["Wii"] = "Nintendo_-_Wii",
        ["Wii U"] = "Nintendo_-_Wii_U",
        ["NES"] = "Nintendo_-_Nintendo_Entertainment_System",
        ["SNES"] = "Nintendo_-_Super_Nintendo_Entertainment_System",
        ["PSP"] = "Sony_-_PlayStation_Portable",
        ["PlayStation"] = "Sony_-_PlayStation",
        ["PlayStation 2"] = "Sony_-_PlayStation_2",
        ["PlayStation 3"] = "Sony_-_PlayStation_3",
        ["Genesis"] = "Sega_-_Mega_Drive_-_Genesis",
        ["Saturn"] = "Sega_-_Saturn",
        ["Dreamcast"] = "Sega_-_Dreamcast",
        ["Atari 2600"] = "Atari_-_2600",
        ["Sega CD"] = "Sega_-_Mega-CD_-_Sega_CD",
        ["Xbox"] = "Microsoft_-_Xbox",
        ["Xbox 360"] = "Microsoft_-_Xbox_360"
    };
    sealed class Album
    {
        public HashSet<string> exact = new(Locations.Same);
        public Dictionary<string, string?> unique = new(Locations.Same);
    }
    static readonly Dictionary<string, Album> loaded = new();
    static string FileOf(string repo) => Path.Combine(Env.Data, "CoverNames", repo + ".json");
    public static bool ValidOriginal(string? name) => !string.IsNullOrWhiteSpace(name) && name.Length <= 255 &&
        name.IndexOfAny(Path.GetInvalidFileNameChars()) < 0 && Path.GetFileName(name) == name &&
        !string.IsNullOrWhiteSpace(Path.GetFileNameWithoutExtension(name)) && name is not ("." or "..");

    public static void Remember(string repo, string[] labels)
    {
        if (!Repos.ContainsValue(repo)) return;
        lock (gate)
        {
            try
            {
                string path = FileOf(repo);
                Directory.CreateDirectory(Path.GetDirectoryName(path)!);
                var tmp = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
                try { File.WriteAllBytes(tmp, JsonSerializer.SerializeToUtf8Bytes(labels)); File.Move(tmp, path, true); }
                finally { if (File.Exists(tmp)) File.Delete(tmp); }
                loaded.Remove(repo);
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException) {/* Optional cache. */}
        }
    }
    static readonly Regex Article = new(@"^([^()\[\]]+?),\s*The(?= - | \(| \[|$)", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
    static string Key(string stem)
    {
        var title = Article.Replace(stem, "The $1").Normalize(NormalizationForm.FormD);
        return new string(title.Where(c => char.IsLetterOrDigit(c) || c == '+' || c == '(' || c == ')' || c == '[' || c == ']').ToArray());
    }
    static Album Load(string repo)
    {
        lock (gate)
        {
            if (loaded.TryGetValue(repo, out var previous)) return previous;
            var album = new Album();
            try
            {
                var file = new FileInfo(FileOf(repo));
                if (file.Exists && file.Length <= 12 * 1024 * 1024 && !file.Attributes.HasFlag(FileAttributes.ReparsePoint))
                {
                    var labels = JsonSerializer.Deserialize<string[]>(File.ReadAllBytes(file.FullName)) ?? [];
                    foreach (var label in labels)
                    {
                        if (!ValidOriginal(label) || label.StartsWith('.') || label.Trim() != label ||
                            Regex.IsMatch(label, @"^(?:CON|AUX|PRN|NUL|COM[0-9¹²³]|LPT[0-9¹²³]|CONIN\$|CONOUT\$)\s*(?:\.|$)", RegexOptions.IgnoreCase)) continue;
                        if (!album.exact.Add(label)) continue;
                        var key = Key(label);
                        if (!album.unique.TryAdd(key, label)) album.unique[key] = null;
                    }
                }
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException or JsonException) {/* Fall back to the local spelling list. */}
            return loaded[repo] = album;
        }
    }
    public static string Name(string file, string platform)
    {
        string clean = Library.RomFileName(file, true);
        if (!Repos.TryGetValue(platform, out var repo)) return clean;
        var album = Load(repo);
        var ext = Path.GetExtension(file);
        string stem = Path.GetFileNameWithoutExtension(file);
        if (album.exact.Contains(stem.Replace('&', '_'))) return file;
        foreach (var text in new[] { stem, Path.GetFileNameWithoutExtension(clean) })
        {
            if (!album.unique.TryGetValue(Key(text), out var label)) continue;
            if (label == null || label.Length + ext.Length > 255 || Locations.Same.Equals(label, stem)) return file;
            return label + ext;
        }
        return clean;
    }
}
partial class Library
{
    public static string RomCoverName(string file, string platform) => RomCovers.Name(file, platform);
}
