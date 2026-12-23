partial class Hub
{
    CancellationTokenSource? setupScan;
    async Task<Library> InspectDraft(Setup s, bool games, Library? previous = null)
    {
        using var stop = new CancellationTokenSource();
        working = true; setupScan = stop;
        try
        {
            var fresh = new Library { cancellation = stop.Token };
            await Task.Run(() => { if (games) { fresh.Scan(s); fresh.Catalogue(s); fresh.Recommend(s); } else fresh.FindPrograms(s, previous); });
            stop.Token.ThrowIfCancellationRequested();
            fresh.cancellation = default;
            return fresh;
        }
        finally { working = false; setupScan = null; }
    }
    Setup? draft;
    Library? preview;
    List<Source> pending = [];
    static Setup ReadSources()
    {
        foreach (string suffix in new[] { "", ".bak" })
        {
            string file = Env.PathOf("sources.json" + suffix);
            if (!File.Exists(file)) continue;
            try
            {
                var raw = JsonNode.Parse(File.ReadAllText(file));
                if (raw is not JsonObject || raw["sources"] is not JsonArray) continue;
                var s = raw.Deserialize<Setup>();
                if (s?.sources == null || s.manual == null || s.players == null || s.launchers == null || s.labels == null || s.programFolders == null) continue;
                // A saved v2.1 library already represents user choices, including empty lists.
                if (raw["setupVersion"] == null) s.setupVersion = 1;
                s.RecoverRomMoves();
                return s;
            }
            catch (Exception e) { Env.Log(e); }
        }
        return Library.Initial();
    }
    void CommitCatalog(Library library)
    {
        Env.Save("catalog.json", library.CatalogGames);
        library.SaveImages(currentPlayer);
    }
    object CurrentLibrary()
    {
        if (!lib.fromCatalog) CommitCatalog(lib);
        return LibraryView(lib);
    }
    static Dictionary<string, bool> CheckPlayers(Setup settings) =>
     settings.players.Concat(settings.overrides).ToDictionary(x => x.Key, x => Library.Available(x.Value));
    object LibraryView(Library library, Dictionary<string, bool>? checks = null)
    {
        checks ??= library.fromCatalog ? new() : CheckPlayers(cfg);
        return new { games = library.games.Values, cfg = cfg.ForDisplay(), library.driveAliases, driveOwner = currentPlayer, checks, apps = library.detected, library.esPath, library.warnings, library.review, library.suggestions, library.counts, systems = Library.Platforms, romFolders = Library.RomFolders, refreshing = library.fromCatalog };
    }
    bool ExportFolders()
    {
        if (cfg.sources.Count == 0) throw new IOException("Link a game folder before exporting a map.");
        using var save = new SaveFileDialog { Filter = "VibeHub folder map|*.vibefolders", FileName = "My game folders.vibefolders" };
        if (!Choose(save)) return false;
        File.WriteAllText(save.FileName, JsonSerializer.Serialize(new FolderMap(1, cfg.sources), new JsonSerializerOptions { WriteIndented = true }));
        return true;
    }
    string[] BrowseLocations(string title, string initial = "")
    {
        var pick = new Microsoft.Win32.OpenFolderDialog { Title = title, Multiselect = true, AddToRecent = false };
        if (cfg.sources.Any(s => s.path == initial) && Directory.Exists(initial)) pick.InitialDirectory = initial;
        return Choose(pick) ? pick.FolderNames : [];
    }
    string? BrowseLocation(string title)
    {
        using var browse = new FolderBrowserDialog { Description = title, UseDescriptionForTitle = true, ShowNewFolderButton = false, AutoUpgradeEnabled = true };
        return Choose(browse) ? Locations.Local(browse.SelectedPath) : null;
    }
    void SaveSetup(Setup s)
    {
        var file = Env.PathOf("sources.json");
        if (File.Exists(file) && !File.Exists(file + ".before-setup")) File.Copy(file, file + ".before-setup");
        s.setupVersion = 1;
        SaveSources(s);
    }
    async Task<object?> SetupCommand(JsonNode d)
    {
        if (d.S("cmd") == "stopScan") { setupScan?.Cancel(); return null; }
        if (working) throw new IOException("Wait for the current scan to finish.");
        var cmd = d.S("cmd"); var sys = d.S("system");
        var snapshot = Env.PathOf("previous-library.json");
        bool previous = File.Exists(snapshot);
        int idx = int.TryParse(d.S("index"), out var n) ? n : -1;
        if (cmd == "start")
        {
            CancelStartupScan();
            draft = JsonSerializer.Deserialize<Setup>(JsonSerializer.Serialize(cfg)); pending = []; preview = null;
        }
        if (draft == null) throw new IOException("Open library setup again.");
        bool discover = cmd is "deck" or "deckBrowse" or "add" or "edit" or "relink" or "mapRow" or "remove" or "previous" or
         "apps" or "shortcuts" or "programs" or "removePrograms" or "launcher" or "detect";
        var s = discover ? JsonSerializer.Deserialize<Setup>(JsonSerializer.Serialize(draft))! : draft;
        string? path;
        switch (cmd)
        {
            case "start": break;
            case "cancel":
            case "skip":
                if (cmd == "skip" && cfg.setupVersion == 0) SaveSetup(cfg);
                draft = null; preview = null; pending = [];
                if (lib.fromCatalog) _ = RefreshStartup(currentPlayer, lib);
                return CurrentLibrary();
            case "previous" when previous:
                var earlier = JsonSerializer.Deserialize<Setup>(File.ReadAllText(snapshot)) ?? throw new IOException("Can't read previous settings.");
                foreach (var folder in earlier.sources) if (!s.sources.Any(x => Locations.Same.Equals(x.path, folder.path))) Locations.Link(s, folder);
                s.esde |= earlier.esde; s.steam |= earlier.steam;
                s.launchers = s.launchers.Concat(earlier.launchers).Distinct(Locations.Same).ToList();
                foreach (var pair in earlier.players) s.players.TryAdd(pair.Key, pair.Value);
                break;
            case "deck":
            case "deckBrowse":
                {
                    path = cmd == "deck" ? EmuDeck.Suggest(EmuDeck.SettingsFolder) : BrowseLocation(@"Choose the EmuDeck drive, Emulation folder or roms folder");
                    if (path == null) return null;
                    if (path == "" || cmd == "deck" && !Locations.Same.Equals(path, d.S("expected")))
                        throw new IOException("The EmuDeck folder changed. Browse to its current location.");
                    EmuDeck.Add(s, path);
                    break;
                }
            case "add":
                {
                    var paths = BrowseLocations("Choose game folders or drives");
                    if (paths.Length == 0) return null;
                    Locations.AddFolders(s, paths, sys, d.B("deep", true)); break;
                }
            case "relink":
            case "mapRow":
                {
                    var source = cmd == "mapRow" ? pending[idx] : s.sources[idx];
                    path = BrowseLocation("Choose the new location of " + source.path);
                    if (path == null) return null;
                    var row = new Source(path, source.platform, source.deep, source.origin == "" ? source.path : source.origin);
                    Locations.Link(s, row, cmd == "relink" ? idx : -1);
                    break;
                }
            case "map":
                {
                    using var pick = new OpenFileDialog { Title = "Import a VibeHub folder map", Filter = "VibeHub folder map|*.vibefolders" };
                    if (!Choose(pick)) return null;
                    pending = Locations.ReadMap(pick.FileName).folders;
                    break;
                }
            case "ignore": pending.RemoveAt(idx); break;
            case "remove": lib.Unlink(s, idx, currentPlayer); break;
            case "edit": Locations.Link(s, s.sources[idx] with { platform = sys, deep = d.B("deep", true) }, idx); break;
            case "esde": s.esde = !s.esde; preview = null; break;
            case "steam": s.steam = !s.steam; preview = null; break;
            case "steamHome":
            case "esHome":
            case "esRoms":
                path = BrowseLocation(cmd switch { "steamHome" => "Choose the Steam folder containing steamapps", "esHome" => "Choose the ES-DE folder containing settings and gamelists", _ => "Choose the folder containing your system folders" });
                if (path == null) return null;
                if (cmd == "steamHome")
                {
                    if (!File.Exists(Path.Combine(path, @"steamapps\libraryfolders.vdf"))) throw new IOException("Choose the folder containing steamapps and libraryfolders.vdf.");
                    s.steamHome = path; s.steam = true;
                }
                else if (cmd == "esHome")
                {
                    if (!File.Exists(Path.Combine(path, @"settings\es_settings.xml"))) throw new IOException("Choose the ES-DE folder with settings and gamelists.");
                    s.esHome = path; s.esde = true; s.esRoms = ""; s.esOrigin = "";
                }
                else
                {
                    var old = Library.EsDirectory(s);
                    if (s.esOrigin == "" && Path.IsPathFullyQualified(old)) s.esOrigin = old;
                    s.esRoms = path; s.esde = true;
                }
                preview = null; break;
            case "apps":
            case "detect":
            case "shortcuts":
            case "programs":
            case "removePrograms":
            case "launcher":
                {
                    if (cmd == "programs")
                    {
                        var paths = BrowseLocations("Choose trusted emulator folders");
                        if (paths.Length == 0) return null;
                        Locations.AddFolders(s, paths, programs: true);
                    }
                    if (cmd == "removePrograms") s.programFolders.RemoveAt(idx);
                    if (cmd == "shortcuts") s.shortcuts = !s.shortcuts;
                    if (cmd == "launcher")
                    {
                        using var pick = new OpenFileDialog { Title = "Choose a trusted app or shortcut", Filter = "Program or shortcut|*.exe;*.lnk", DereferenceLinks = false, Multiselect = true };
                        if (!Choose(pick)) return null;
                        s.launchers = s.launchers.Concat(pick.FileNames).Distinct(Locations.Same).ToList();
                    }
                    break;
                }
            case "pin":
                path = preview!.detected[idx].path;
                if (s.launchers.RemoveAll(f => Locations.Same.Equals(path, f)) == 0) s.launchers.Add(path);
                break;
            case "unpin": s.launchers.RemoveAt(idx); break;
            case "review":
                if (pending.Count > 0) throw new IOException("Link or skip each imported folder first.");
                try { preview = await InspectDraft(s, true); } catch (OperationCanceledException) { return null; }
                break;
            case "install":
                {
                    if (preview == null || !preview.games.Values.Any(g => g.platform == sys && g.kind == "rom")) throw new IOException("Review the library first.");
                    try { await InstallChoice(preview, s, d, true); } catch (OperationCanceledException) { return null; }
                    break;
                }
            case "select":
            case "custom":
            case "clear":
                {
                    if (preview == null || !preview.suggestions.ContainsKey(sys)) throw new IOException("Scan first.");
                    if (cmd == "clear") s.players.Remove(sys);
                    else if (cmd == "custom")
                    {
                        using var pick = new OpenFileDialog { Filter = "Windows program|*.exe", Title = "Choose a trusted program for " + sys };
                        if (!Choose(pick)) return null;
                        s.players[sys] = new(pick.FileName, d.S("args"));
                    }
                    else
                    {
                        var choice = preview.suggestions[sys].FirstOrDefault(c => c.key == d.S("key"));
                        if (choice?.player == null || !Library.Available(choice.player)) throw new IOException("Program or core unavailable. Scan again.");
                        s.players[sys] = choice.player;
                    }
                    var options = preview.suggestions[sys];
                    options.RemoveAll(o => o.key == "custom");
                    if (s.players.TryGetValue(sys, out var picked) && !options.Any(o => o.player == picked))
                    {
                        var ok = Library.Available(picked);
                        options.Insert(0, new("custom", Path.GetFileNameWithoutExtension(picked.exe), ok ? picked.exe : "Program or core unavailable", ok, ok ? picked : null, true));
                    }
                    break;
                }
            case "finish":
                if (preview == null || preview.suggestions.Count == 0 || pending.Count != 0) throw new IOException("Review your library first.");
                working = true;
                try
                {
                    var ready = preview;
                    await Task.Run(() => ready.RefreshEmulators(s));
                    ready.MatchDrives(s, currentPlayer, true);
                    CheckDriveSessions(ready);
                    SaveSetup(s); cfg = s; lib = ready; draft = null; preview = null; pending = [];
                    Reconnect(); return CurrentLibrary();
                }
                finally { working = false; }
            default: throw new IOException("Unknown setup action.");
        }
        if (discover)
        {
            try { preview = await InspectDraft(s, false, cmd == "detect" ? null : preview); }
            catch (OperationCanceledException) { return null; }
            draft = s;
            if (cmd == "mapRow") pending.RemoveAt(idx);
        }
        var steam = Library.SteamFolder(s); var es = Library.EsFolder(s);
        return new
        {
            cfg = s.ForDisplay(),
            previous,
            pending,
            steam,
            es,
            deck = cmd == "start" ? EmuDeck.Suggest(EmuDeck.SettingsFolder) : null,
            esRoms = s.esde ? Library.EsDirectory(s) : "",
            hasSteam = steam != "" && File.Exists(Path.Combine(steam, @"steamapps\libraryfolders.vdf")),
            hasEs = File.Exists(Path.Combine(es, @"settings\es_settings.xml")),
            apps = preview?.detected,
            warnings = preview?.warnings,
            matches = preview?.games.Values.Where(g => g.kind != "app").GroupBy(g => g.platform)
          .Select(group => new
          {
              system = group.Key,
              count = group.Count(),
              online = group.Count(g => g.online),
              rom = group.Any(g => g.kind == "rom"),
              choices = preview.suggestions.GetValueOrDefault(group.Key)
          }).OrderBy(row => row.system).ToArray(),
            review = preview?.review.Count,
            counts = preview?.counts
        };
    }
}
