partial class Hub
{
    string currentPlayer = "";
    bool switching;
    (string id, string token, string[] sessions)? restartApproval;
    bool Owns(GameSession game) => currentPlayer != "" && game.owner == currentPlayer;
    string Preferences => Path.Combine(Profiles.Folder(currentPlayer), "emulators.json");
    record Choices(Dictionary<string, Player> players, Dictionary<string, Player> overrides, string thumbnails, string ludusavi,
     Dictionary<string, bool>? controllerPresets = null, Dictionary<string, PreviousEmulator>? previousEmulators = null);
    static Choices Options(Setup s) => new(s.players, s.overrides, s.thumbnails, s.ludusavi, s.controllerPresets, s.previousEmulators);
    static void Apply(Setup s, Choices c)
    {
        s.players = c.players; s.overrides = c.overrides; s.thumbnails = c.thumbnails; s.ludusavi = c.ludusavi; s.controllerPresets = c.controllerPresets ?? new(); s.previousEmulators = c.previousEmulators ?? new();
    }
    static Setup SetupFor(string owner)
    {
        var settings = ReadSources();
        if (Env.Load(Path.Combine(Profiles.Folder(owner), "emulators.json"))?.Deserialize<Choices>() is { } choices) Apply(settings, choices);
        var tool = Path.Combine(Env.Root, "Tools", "Ludusavi", "ludusavi.exe");
        if (settings.ludusavi == "" && File.Exists(tool)) settings.ludusavi = tool;
        return settings;
    }
    void LoadSetup() => cfg = SetupFor(currentPlayer);
    // Folder locations are shared. The original emulator choices remain the defaults
    // for new players. Editing an emulator or a core only changes the active player.
    void SaveSources(Setup next)
    {
        var mine = Options(next); var defaults = Options(ReadSources());
        Env.Save(Preferences, mine);
        try { Apply(next, defaults); Env.Save("sources.json", next); }
        catch when (ReferenceEquals(next, draft))
        {
            // Finish setup writes both files. A rejected shared write must not activate draft choices on next sign-in.
            Env.Save(Preferences, Options(cfg));
            throw;
        }
        finally { Apply(next, mine); }
    }
    void LoadArt(JsonNode record)
    {
        custom.Clear();
        foreach (string key in Profiles.Media(record))
        {
            string path = Path.Combine(assets, key);
            if (File.Exists(path) && (Audio(path) || Library.ImageFile(path))) custom[key] = path;
        }
    }
    void ResetPrivateData()
    {
        CancelStartupScan();
        romOrganiser = null;
        ClearConnections(); ResetGuide();
        currentPlayer = ""; checkpointChecks.Clear(); custom.Clear(); embedded.Clear(); previews.Clear(); cfg = new(); lib = new();
        draft = null; preview = null; pending = []; offered = null;
    }
    object Picker()
    {
        var book = Profiles.Read();
        if (book.S("current") != Guid.Empty.ToString())
        {
            book["current"] = Guid.Empty.ToString(); Profiles.Write(book);
        }
        access = null; restartApproval = null; ResetPrivateData();
        Reconnect();
        return new { profilePins = true, backupChecks = true, steamReviews = true, nativeStates = true, version = Env.Version, roster = Profiles.Roster(book), startup = Env.Startup(kind), padStart = Env.Startup("Pad"), buttons = GuideButtonSetting.Buttons(), full, launchFull };
    }
    async Task<object> EnterProfile(JsonNode d)
    {
        string id = d.S("player");
        Authorize(d, "open");
        if (currentPlayer != "") throw new IOException("Leave the current player first.");
        var book = Profiles.Read(); Profiles.Get(book, id);
        switching = true;
        try
        {
            MonitorGames();
            var other = sessions.Where(s => s.game.kind != "app" && s.owner != id).ToArray();
            if (other.Length > 0)
            {
                if (other.Any(s => s.opening || s.slot == null || s.proc == null))
                    throw new IOException("A game needs attention. Open its original profile to check the launcher or save and quit.");
                var pending = other.Select(s => s.key).Order().ToArray();
                if (!d.B("confirmed") || restartApproval is not { } grant || grant.id != id ||
                   grant.token != d.S("challenge") || !grant.sessions.SequenceEqual(pending))
                {
                    var challenge = Guid.NewGuid().ToString("N");
                    restartApproval = (id, challenge, pending);
                    // Only avatar names are public on the picker. Keep locked game titles private.
                    var games = other.Select((s, i) => new
                    {
                        name = ProfilePins.Locked(s.owner) ? "Running game " + (i + 1) : s.game.name,
                        owner = Profiles.Get(book, s.owner).S("name")
                    }).ToArray();
                    return new { confirmSwitch = true, challenge, games };
                }
                restartApproval = null;
                try { await ParkGames(other); }
                catch { throw new IOException("A game still needs attention. Choose its player to save and quit before switching."); }
            }
            if (jobs.Any(j => j.owner != id && j.state == "pending")) return new { waiting = true };
            if (jobs.Any(j => j.owner != id && j.state == "failed"))
                throw new IOException("A backup failed. Open the previous player to retry or review it before switching.");
            if (cloudReviews.Any(x => x.owner != id)) throw new IOException("Open the previous player to check Steam Cloud before switching.");
            access = null; restartApproval = null;
            currentPlayer = id;
            LoadSetup();
            var saved = Library.Saved(cfg, id);
            if (saved != null) lib = saved;
            var library = saved != null ? LibraryView(saved) : await Scan();
            book = Profiles.Read(); var p = Profiles.Get(book, id);
            LoadArt(p);
            book["current"] = id; Profiles.Write(book);
            var launcherLabels = Env.Load(Path.Combine(Profiles.Folder(id), "launcher-labels.json")) as JsonObject;
            if (saved != null) _ = RefreshStartup(id, saved);
            return new { library, launcherLabels, grayjay = GrayjayView.Linked(id), players = Profiles.One(p), backups = StatusFor(id), running = sessions.Where(Owns).Select(s => s.Info()).ToArray() };
        }
        catch { ResetPrivateData(); throw; }
        finally { switching = false; }
    }
    async Task ParkGames(GameSession[] games)
    {
        if (games.Any(s => s.busy || s.proc == null || s.slot == null))
            throw new IOException("Save and quit in the game first. Hub can only close games with a verified checkpoint.");
        var finished = new List<string>();
        var finishedKeys = new List<string>();
        foreach (var s in games)
        {
            if (!sessions.Contains(s)) continue;
            var index = finished.Count + 1;
            void Progress(string stage)
            {
                if (Owns(s)) Send(new { switchStep = stage, index, total = games.Length, title = s.game.name, finished, finishedKeys, session = s.key });
                else Send(new { restartProgress = stage, index, total = games.Length });
            }
            Progress("Saving");
            try { await SaveSession(s, () => switching && sessions.Contains(s), () => Progress("Waiting for exit")); }
            catch (Exception error)
            {
                string previous = finished.Count > 0 ? "Saved and closed " + string.Join(", ", finished) + ". " : "";
                throw new IOException(previous + s.game.name + " needs attention. " + error.Message, error);
            }
            finished.Add(s.game.name);
            finishedKeys.Add(s.key);
            Progress("Saved and closed");
        }
        MonitorGames();
        if (games.Any(sessions.Contains)) throw new IOException("A game is still open. Save and quit before switching.");
    }
    async Task<bool> ParkProfile(JsonNode d)
    {
        if (working || draft != null || checking) throw new IOException("Finish setup or the current scan before switching.");
        switching = true;
        try
        {
            MonitorGames();
            var games = sessions.Where(s => s.game.kind != "app").ToArray();
            var approved = d["sessions"]?.Deserialize<string[]>() ?? [];
            if (games.Length > 0 && (approved.Length != games.Length || games.Any(s => !Owns(s) || !approved.Contains(s.key))))
                throw new IOException("The running games changed. Check them and confirm again.");
            await ParkGames(games);
            return true;
        }
        finally { switching = false; }
    }
    bool LeaveProfile()
    {
        MonitorGames();
        if (PendingSteam().Length > 0) throw new IOException("Check Steam Cloud before changing players.");
        if (sessions.Any(s => s.game.kind != "app") || NeedsReview(currentPlayer) || pendingBackups != 0 || working || draft != null || checking)
            throw new IOException("Finish active games, backups and scans before switching.");
        var book = Profiles.Read(); book["current"] = Guid.Empty.ToString(); Profiles.Write(book);
        jobs.RemoveAll(j => j.owner == currentPlayer); SaveJobs();
        ResetPrivateData();
        return true;
    }
}
