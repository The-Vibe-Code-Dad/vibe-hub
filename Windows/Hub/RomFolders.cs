// The first folder is the portable default. Aliases share a platform key so
// existing player choices, covers and game identities continue to work.
record RomFolder(string name, string[] folders, string[] formats, string? example = null, string? guide = null);

partial class Library
{
    public static readonly Dictionary<string, RomFolder> RomFolders =
        JsonSerializer.Deserialize<Dictionary<string, RomFolder>>(
            File.ReadAllText(Path.Combine(Env.Root, "ui", "rom-folders.json")))!;
    static readonly Dictionary<string, string> folderKeys = RomFolders
        .SelectMany(pair => pair.Value.folders.Append(pair.Value.name).Append(pair.Key).Distinct(Locations.Same)
            .Select(folder => (folder, pair.Key)))
        .ToDictionary(pair => pair.folder, pair => pair.Key, Locations.Same);
    static readonly HashSet<string> folderFormats = RomFolders.Values.SelectMany(r => r.formats).ToHashSet();
    static string? FolderKey(string name) => folderKeys.GetValueOrDefault(name) ?? systems.GetValueOrDefault(name);

    // Scope names like "pc" and short extensions like .st to the selected
    // library, never to an arbitrary directory in a development tree.
    static string? LayoutAt(Source source, string path)
    {
        if (source.platform != "") return source.platform;
        var root = Path.TrimEndingDirectorySeparator(source.path);
        if (FolderKey(Path.GetFileName(root)) is string direct) return direct;
        var relative = path.AsSpan(root.Length).TrimStart(Path.DirectorySeparatorChar);
        int end = relative.IndexOf(Path.DirectorySeparatorChar);
        return end > 0 ? FolderKey(relative[..end].ToString()) : null;
    }

    static bool HasPrefix(string path, ReadOnlySpan<byte> signature, int minSize)
    {
        using var input = File.OpenRead(path);
        Span<byte> bytes = stackalloc byte[signature.Length];
        return input.Length >= minSize && input.ReadAtLeast(bytes, bytes.Length, false) == bytes.Length
            && bytes.SequenceEqual(signature);
    }
}
