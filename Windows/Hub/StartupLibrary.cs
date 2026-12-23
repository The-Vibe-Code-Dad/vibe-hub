// The shared catalog contains titles. Player choices, progress and custom art
// always come from the just-authorized profile.
partial class Library
{
    public bool fromCatalog { get; private set; }

    static Dictionary<string, Title>? ReadCatalog(bool requireCurrent = false)
    {
        foreach (var suffix in new[] { "", ".bak" })
        {
            var file = Env.PathOf("catalog.json" + suffix);
            try
            {
                if (!File.Exists(file)) continue;
                // A source edit may have been interrupted before its scan finished.
                if (requireCurrent && File.GetLastWriteTimeUtc(file) < File.GetLastWriteTimeUtc(Env.PathOf("sources.json"))) continue;
                var saved = JsonSerializer.Deserialize<Dictionary<string, Title>>(File.ReadAllBytes(file));
                if (saved != null && saved.All(pair => pair.Value is { } g && g.id == pair.Key && g.id != "" &&
                   !string.IsNullOrEmpty(g.name) && !string.IsNullOrEmpty(g.platform) &&
                   !string.IsNullOrEmpty(g.path) && Path.IsPathFullyQualified(g.path) && !g.path.StartsWith(@"\\") &&
                   g.kind is "app" or "pc" or "rom" or "steam")) return saved;
            }
            catch (Exception ex) when (ex is JsonException or IOException or UnauthorizedAccessException) { Env.Log(ex); }
        }
        return null;
    }

    static string ImageIndex(string owner) => Path.Combine(Profiles.Folder(owner), "library-images.json");
    public void SaveImages(string owner)
    {
        // /media/ keys are hashes. Store only the selected player's local image
        // paths, never an executable, other players' art or the actual image data.
        try
        {
            var images = media.Where(x => ImageFile(x.Value)).ToDictionary();
            if (images.Count != 0 || File.Exists(ImageIndex(owner))) Env.Save(ImageIndex(owner), images);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { Env.Log(ex); }
    }

    public static Library? Saved(Setup setup, string owner)
    {
        if (setup.setupVersion == 0 || ReadCatalog(true) is not { } titles) return null;
        var saved = new Library { fromCatalog = true };
        saved.PrepareFolders(setup);
        var listed = Listed(setup);
        Dictionary<string, string>? images = null;
        try { images = Env.Load(ImageIndex(owner))?.Deserialize<Dictionary<string, string>>(); }
        catch (JsonException ex) { Env.Log(ex); }
        string Image(string? url)
        {
            if (url == null || !url.StartsWith("/media/")) return "";
            string key = url[7..];
            if (images?.GetValueOrDefault(key) is not { } path || !ImageFile(path) || !Path.IsPathFullyQualified(path) ||
               path.StartsWith(@"\\") || Id(path) != key) return "";
            saved.media[key] = path;
            return url;
        }
        foreach (var (id, g) in titles)
        {
            // Cached entries must not grant permission to start a new program.
            if (g.kind is "app" or "pc")
            {
                var allowed = g.kind == "app" ? setup.launchers : setup.manual;
                if (!allowed.Contains(g.path, Locations.Same) || Ext(g.path) is not ("exe" or "lnk") || Id(g.path) != id) return null;
                if (g.logo == "/media/" + id) saved.media[id] = g.path;
            }
            else if (g.kind == "steam")
            {
                if (!setup.steam || string.IsNullOrEmpty(g.steam) || !g.steam.All(char.IsAsciiDigit) || id != "steam" + g.steam) return null;
            }
            else if (!listed(g.path) || saved.GameId(g.path) != id || Ext(g.path) is "exe" or "lnk") return null;
            saved.games[id] = g with { art = Image(g.art), shots = g.shots?.Select(Image).Where(s => s != "").ToArray() };
        }
        saved.MatchDrives(setup, owner, false);
        return saved;
    }
}

partial class Hub
{
    CancellationTokenSource? startupScan;
    void CancelStartupScan()
    {
        var old = startupScan;
        startupScan = null;
        old?.Cancel();
    }

    static Library ScanLibrary(Setup options, CancellationToken stop)
    {
        var fresh = new Library { cancellation = stop };
        fresh.Scan(options);
        stop.ThrowIfCancellationRequested();
        fresh.Catalogue(options);
        stop.ThrowIfCancellationRequested();
        fresh.Recommend(options);
        stop.ThrowIfCancellationRequested();
        fresh.cancellation = default;
        return fresh;
    }
    Setup ScanOptions() => JsonSerializer.Deserialize<Setup>(JsonSerializer.Serialize(cfg))!;

    // UI thread owns the active library. Workers only touch their own snapshots.
    async Task RefreshStartup(string owner, Library saved)
    {
        using var stop = new CancellationTokenSource();
        startupScan = stop;
        bool Current() => startupScan == stop && currentPlayer == owner && lib == saved && !IsDisposed && !Disposing;
        try
        {
            // Return the profile response first, even for a tiny or empty library.
            await Task.Yield();
            if (!Current()) return;
            var options = ScanOptions();
            var (fresh, checks) = await Task.Run(() =>
            {
                var next = ScanLibrary(options, stop.Token);
                return (next, CheckPlayers(options));
            }, stop.Token);
            if (!Current()) return;
            if (fresh.incomplete && saved.CatalogGames.Keys.Any(id => !fresh.games.ContainsKey(id)))
                throw new IOException("A game source could not be read. Keeping the saved library.");
            ApplyDriveLinks(fresh, options);
            var result = LibraryView(fresh, checks);
            CommitCatalog(fresh);
            lib = fresh;
            Send(new { startupLibrary = result, owner });
        }
        catch (OperationCanceledException) when (stop.IsCancellationRequested) { }
        catch (Exception ex)
        {
            Env.Log(ex);
            if (Current()) Send(new { startupFailed = true, owner });
        }
        finally { if (startupScan == stop) startupScan = null; }
    }
}
