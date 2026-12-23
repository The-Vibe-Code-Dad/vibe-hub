using System.Security.Cryptography;

// A source is shared. Reusing a game ID after an unlink is a decision for one player.
record MissingGame(string path, string id, string fingerprint, long added);
record DriveLink(string owner, string source, string path, string id, string fingerprint, long added, string target = "");

partial class Setup
{
    public List<MissingGame> missingGames { get; set; } = [];
    public List<DriveLink> driveLinks { get; set; } = [];

    public Setup ForDisplay()
    {
        var copy = (Setup)MemberwiseClone();
        copy.missingGames = [];
        copy.driveLinks = [];
        return copy;
    }
}

partial class Library
{
    static bool Covers(Source source, string path) =>
        Under(path, source.path) && (source.deep || Locations.Same.Equals(
            Path.GetDirectoryName(path), Path.TrimEndingDirectorySeparator(source.path)));

    // Resolve ES-DE once per pass, including on a cached startup.
    static Func<string, bool> Listed(Setup settings)
    {
        string es = settings.esde ? EsDirectory(settings) : "";
        var manual = settings.manual.ToHashSet(Locations.Same);
        return path => settings.sources.Any(s => Covers(s, path)) || manual.Contains(path) || Under(path, es);
    }

    // Moving the file can precede unlinking its drive. Keep evidence across
    // intervening scans, but never use a missing file as permission to merge.
    List<MissingGame> missingGames = [];
    void TrackMissing(Setup settings, Dictionary<string, Title> previous)
    {
        bool Missing(string id, string path) => !games.ContainsKey(id) && settings.sources.Any(s => Covers(s, path));
        missingGames = settings.missingGames.Where(g => !previous.ContainsKey(g.id) && Missing(g.id, g.path)).ToList();
        foreach (var game in previous.Values)
            if (game.kind == "rom" && !string.IsNullOrEmpty(game.fingerprint) && Missing(game.id, game.path))
                missingGames.Add(new(game.path, game.id, game.fingerprint, game.added));
    }

    // Keep a bounded sample in the form of a digest. Even a large disc costs at
    // most three reads. A disconnected source keeps its last successful digest.
    static string Fingerprint(Title game)
    {
        if (game.kind != "rom" || !game.online) return game.fingerprint;
        if (Ext(game.path) is "exe" or "lnk") return "";
        try
        {
            const int block = 16384;
            using var file = File.OpenRead(game.path);
            long size = file.Length;
            if (size == 0) return "";
            var name = Path.GetFileName(game.path).ToUpperInvariant();
            if (name is "EBOOT.BIN" or "MICROSOFTGAME.CONFIG" || Ext(game.path) is "cue" or "m3u" or "gdi" or "ccd")
                name = game.name.ToUpperInvariant() + "\0" + name;
            using var hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
            hash.AppendData(Encoding.UTF8.GetBytes($"{game.platform}\0{name}\0{size}\0"));
            Span<byte> bytes = stackalloc byte[block];
            for (int i = 0; i < 3; i++)
            {
                file.Position = i * Math.Max(0, size - block) / 2;
                var sample = bytes[..(int)Math.Min(size, block)];
                file.ReadExactly(sample);
                hash.AppendData(sample);
                if (size <= block) break;
            }
            return Convert.ToHexString(hash.GetHashAndReset());
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { return ""; }
    }

    public void Unlink(Setup edit, int index, string owner)
    {
        var removed = edit.sources[index];
        edit.sources.RemoveAt(index);
        var previous = edit.driveLinks.ToDictionary(x => (x.owner, x.id));
        var listed = Listed(edit);
        var bound = edit.driveLinks.Where(x => x.owner == owner && x.target != "").ToDictionary(x => (x.target, x.fingerprint));
        var scanned = games.Values.Where(g => g.kind == "rom").Select(g => new MissingGame(g.path, g.id, g.fingerprint, g.added));
        foreach (var game in edit.missingGames.Concat(scanned))
        {
            if (!Covers(removed, game.path) || listed(game.path)) continue;
            var prior = bound.GetValueOrDefault((game.id, game.fingerprint));
            string id = prior?.id ?? game.id;
            previous.Remove((owner, id));
            if (!string.IsNullOrEmpty(game.fingerprint))
                previous[(owner, id)] = new(owner, removed.path, game.path, id, game.fingerprint, prior?.added ?? game.added);
        }
        edit.driveLinks = previous.Values.ToList();
    }

    // Never save an owner's projected IDs to the shared offline/startup cache.
    Dictionary<string, Title>? sharedGames;
    public Dictionary<string, Title> CatalogGames => sharedGames ?? games;
    public readonly Dictionary<string, string> driveAliases = new();

    public bool MatchDrives(Setup settings, string owner, bool bind)
    {
        if (owner == "" || sharedGames != null) return false;
        bool changed = bind && !settings.missingGames.SequenceEqual(missingGames);
        if (changed) settings.missingGames = missingGames;
        if (settings.driveLinks.Count == 0) return changed;
        var listed = Listed(settings);
        var roots = settings.sources.Select(s => s.path).ToHashSet(Locations.Same);
        bool Relisted(DriveLink link) => roots.Contains(link.source) || listed(link.path);
        if (bind && settings.driveLinks.RemoveAll(Relisted) != 0) changed = true;
        var mine = settings.driveLinks.Where(x => x.owner == owner && (bind || !Relisted(x))
            && !games.ContainsKey(x.id) && !string.IsNullOrEmpty(x.fingerprint)).ToLookup(x => x.fingerprint);
        if (mine.Count == 0) return changed;
        var candidates = games.Values.Where(g => g.kind == "rom" && mine.Contains(g.fingerprint)
            && settings.sources.Any(s => Covers(s, g.path))).ToLookup(g => g.fingerprint);
        for (int i = 0; i < settings.driveLinks.Count; i++)
        {
            var link = settings.driveLinks[i];
            if (link.owner != owner || !mine[link.fingerprint].Contains(link)) continue;
            Title? game;
            if (link.target != "")
                game = candidates[link.fingerprint].FirstOrDefault(g => g.id == link.target);
            else
            {
                if (!bind || mine[link.fingerprint].Count() != 1 || candidates[link.fingerprint].Count() != 1) continue;
                game = candidates[link.fingerprint].Single();
                if (!game.online) continue;
                settings.driveLinks[i] = link with { target = game.id };
                changed = true;
            }
            if (game == null || games.ContainsKey(link.id) || !games.ContainsKey(game.id)) continue;
            if (sharedGames == null)
            {
                sharedGames = games;
                games = new(sharedGames);
            }
            games.Remove(game.id);
            games[link.id] = game with { id = link.id, added = link.added > 0 ? link.added : game.added };
            driveAliases[game.id] = link.id;
        }
        return changed;
    }
}

partial class Hub
{
    void ApplyDriveLinks(Library fresh, Setup settings, bool sourceEdit = false)
    {
        bool changed = fresh.MatchDrives(settings, currentPlayer, true);
        CheckDriveSessions(fresh);
        if (!changed && !sourceEdit) return;
        if (sourceEdit)
        {
            SaveSources(settings);
            cfg = settings;
            return;
        }
        // A background scan must not overwrite a newer player preference.
        var shared = ReadSources();
        shared.driveLinks = settings.driveLinks;
        shared.missingGames = settings.missingGames;
        Env.Save("sources.json", shared);
        cfg.driveLinks = settings.driveLinks;
        cfg.missingGames = settings.missingGames;
    }

    void CheckDriveSessions(Library fresh)
    {
        foreach (var session in sessions)
        {
            var game = session.game;
            if (fresh.driveAliases.ContainsKey(game.id) ||
                game.kind == "rom" && fresh.games.TryGetValue(game.id, out var next) && !Locations.Same.Equals(game.path, next.path))
                throw new IOException("Finish playing before changing the game’s location.");
        }
    }
}
