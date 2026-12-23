using System.Text.RegularExpressions;

// Import a directory reference only. EmuDeck settings, startup scripts and saves stay with EmuDeck.
static class EmuDeck
{
    internal static string Resolve(string selected)
    {
        string path = Locations.Local(selected);
        string name = Path.GetFileName(path);
        if (!Locations.Same.Equals(name, "roms"))
            path = Locations.Same.Equals(name, "Emulation") ? Path.Combine(path, "roms") : Path.Combine(path, "Emulation", "roms");
        for (var dir = new DirectoryInfo(path); dir != null; dir = dir.Parent)
        {
            if (!dir.Exists) throw new IOException(@"Choose your Emulation folder or its roms folder. Reconnect the drive if it is offline.");
            if (dir.Attributes.HasFlag(FileAttributes.ReparsePoint))
                throw new IOException("Choose the original ROM folder instead of a link.");
            // Test labs live under an excluded parent so a real drive scan cannot pick up fixtures.
            if (Env.Test && Locations.Same.Equals(dir.FullName, Env.Data)) break;
            if (File.Exists(Path.Combine(dir.FullName, ".vibehubignore")))
                throw new IOException("This folder is excluded from VibeHub scans.");
        }
        return path;
    }

    internal static string Suggest(string settingsFolder)
    {
        try
        {
            var file = new FileInfo(Path.Combine(settingsFolder, "settings.json"));
            if (file.Exists && file.Length <= 1024 * 1024)
            {
                using var json = JsonDocument.Parse(File.ReadAllBytes(file.FullName));
                var root = json.RootElement;
                if (root.ValueKind == JsonValueKind.Object && root.TryGetProperty("storagePath", out var field)
                    && field.ValueKind == JsonValueKind.String && field.GetString() is { Length: > 0 } value)
                {
                    if (Regex.IsMatch(value, "^[A-Za-z]:$")) value += @"\";
                    return Resolve(value);
                }
            }
        }
        catch (Exception e) when (e is JsonException or IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException) { }
        return "";
    }

    internal static string SettingsFolder => Env.Test ? Env.PathOf("EmuDeck") : Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "EmuDeck");

    internal static bool Add(Setup settings, string selected)
    {
        string path = Resolve(selected);
        foreach (var source in settings.sources)
        {
            var folder = Path.TrimEndingDirectorySeparator(source.path);
            if (Locations.Same.Equals(folder, path)) return false;
            if (source.deep && path.StartsWith(Path.EndsInDirectorySeparator(folder) ? folder : folder + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase))
                throw new IOException("A linked folder already includes this directory. Check its scan options in Game folders.");
        }
        Locations.AddFolders(settings, [path]);
        return true;
    }
}
