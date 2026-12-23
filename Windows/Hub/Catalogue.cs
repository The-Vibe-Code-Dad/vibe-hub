using System.Text.RegularExpressions;

partial class Library
{
    // A draft reads the previous catalogue but only a committed scan may replace it.
    public void Catalogue(Setup options)
    {
        var previous = ReadCatalog() ?? new();
        var absent = options.sources.Where(s => !Directory.Exists(s.path)).ToArray();
        foreach (var g in previous.Values)
            if ((g.kind == "rom" && absent.Any(s => Covers(s, g.path)) || g.kind is "rom" or "pc" && offlineManual.Contains(g.path))
               && !DolphinData(g.path, g.platform, offline: true))
                games.TryAdd(g.id, g with { online = false, art = "", shots = [] });
        TrackMissing(options, previous);
        var thumbs = new Dictionary<string, List<(string group, string path)>>(Locations.Same);
        var folders = options.thumbnails != "" ? new[] { options.thumbnails } : options.players.Values.Concat(options.overrides.Values)
         .Where(v => Path.GetFileNameWithoutExtension(v.exe).Equals("retroarch", StringComparison.OrdinalIgnoreCase))
         .Select(v => Path.Combine(Path.GetDirectoryName(v.exe)!, "thumbnails")).Distinct(Locations.Same).ToArray();
        foreach (var root in folders) try
            {
                if (!Directory.Exists(root)) continue;
                foreach (string group in Directory.EnumerateDirectories(root).Prepend(root))
                {
                    foreach (string name in new[] { "Named_Boxarts", "Named_Titles", "Named_Snaps" })
                    {
                        var dir = Path.Combine(group, name);
                        if (!Directory.Exists(dir)) continue;
                        foreach (string file in Directory.EnumerateFiles(dir))
                        {
                            cancellation.ThrowIfCancellationRequested();
                            if (!ImageFile(file)) continue;
                            var key = Path.GetFileNameWithoutExtension(file);
                            if (!thumbs.TryGetValue(key, out var list)) thumbs[key] = list = [];
                            list.Add((Path.GetFileName(group), file));
                        }
                    }
                }
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException) { warnings.Add("Thumbnail folder unavailable · " + root); }
        long now = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
        foreach (var g in games.Values.ToArray())
        {
            cancellation.ThrowIfCancellationRequested();
            string art = g.art;
            if (g.kind == "rom" && g.online && art == "") foreach (var name in new[] { Path.GetFileNameWithoutExtension(g.path), g.name })
                {
                    if (!thumbs.TryGetValue(Regex.Replace(name, @"[&*/:""<>?\\|]", "_"), out var list)) continue;
                    var match = list.FirstOrDefault(x => x.group.Contains(g.platform, StringComparison.OrdinalIgnoreCase));
                    if (match.path != null) art = Media(match.path);
                    else if (list.Select(x => x.group).Distinct().Count() == 1) art = Media(list[0].path);
                    if (art != "") break;
                }
            games[g.id] = g with { fingerprint = g.kind == "rom" && options.sources.Any(s => Covers(s, g.path)) ? Fingerprint(g) : "", art = art, added =  previous.GetValueOrDefault(g.id)?.added is > 0 ? previous[g.id].added : now };
        }
    }
}
