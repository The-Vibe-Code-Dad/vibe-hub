partial class Hub
{
    RomSelection? romOrganiser;
    bool organisingRoms;
    CancellationTokenSource? romPreview;
    string previewSetup = "";

    // Only the native picker and existing library settings supply paths.
    // The WebView can submit indices into one reviewed, single-use plan.
    async Task<object?> OrganiseRoms(JsonNode request)
    {
        string cmd = request.S("cmd");
        if (cmd == "cancel")
        {
            romPreview?.Cancel();
            romOrganiser = null;
            return null;
        }
        if (working || picking || draft != null || checking || organisingRoms)
            throw new IOException("Finish the current scan or setup first.");
        if (cmd == "start")
        {
            var root = cfg.esde ? Library.EsDirectory(cfg) : "";
            if (root == "") root = cfg.sources.FirstOrDefault(s => s.platform == "" && s.deep &&
                !Locations.Same.Equals(s.path, Path.GetPathRoot(Environment.SystemDirectory)))?.path ?? "";
            romOrganiser = new(root, root);
            return romOrganiser;
        }
        var selected = romOrganiser ?? throw new IOException("Open the ROM organiser again.");
        if (cmd is "source" or "target" or "same")
        {
            var folder = cmd == "same" ? selected.source : BrowseLocation(cmd == "source"
                ? "Choose a folder of ROMs to organise" : "Choose the parent of your system folders");
            if (folder == null || selected != romOrganiser) return null;
            folder = Library.RomRoot(folder);
            romOrganiser = cmd == "source" ? new(folder, selected.target == "" ? folder : selected.target)
                : new(selected.source, folder);
            return romOrganiser;
        }

        working = organisingRoms = true;
        try
        {
            if (cmd == "preview")
            {
                using var stop = romPreview = new CancellationTokenSource();
                selected.plan = null;
                selected.rename = request.B("rename");
                selected.coverNames = request.B("coverNames");
                selected.keepRegion = request["keepRegion"] == null || request.B("keepRegion");
                var options = ScanOptions();
                previewSetup = JsonSerializer.Serialize(options);
                var plan = await Task.Run(() => new Library().PlanRoms(options, selected, request.B("deep"), stop.Token));
                if (stop.IsCancellationRequested || selected != romOrganiser) return null;
                selected.plan = plan;
                return plan;
            }
            if (cmd != "apply" || selected.plan is not { } current || request.S("token") != current.token ||
                previewSetup != JsonSerializer.Serialize(cfg))
                throw new IOException("The library or preview changed. Preview your moves again.");
            var indexes = request["indexes"]?.Deserialize<int[]>()?.Distinct().ToArray();
            if (indexes == null || indexes.Length == 0 || indexes.Any(i => i < 0 || i >= current.moves.Count))
                throw new IOException("Choose at least one file from the preview.");
            MonitorGames();
            if (sessions.Any(s => s.game.kind != "app") || pendingBackups != 0)
                throw new IOException("Finish games and backups before moving ROMs.");
            selected.plan = null;
            return await ApplyRomMoves(indexes.Select(i => current.moves[i]).ToList());
        }
        catch (OperationCanceledException) when (romPreview?.IsCancellationRequested == true) { return null; }
        finally { working = organisingRoms = false; romPreview = null; }
    }

    async Task<object> ApplyRomMoves(List<RomMove> moves)
    {
        var next = ScanOptions();
        var shared = ReadSources();
        Apply(next, Options(shared)); // Never publish the active player's emulator choices.
        next.pendingRomMoves.AddRange(moves);
        Env.Save("sources.json", next);
        CancelStartupScan();
        var failed = new List<RomIssue>();
        await Task.Run(() =>
        {
            foreach (var move in moves)
            {
                try
                {
                    Library.MoveRom(move);
                    next.RecordMove(move);
                }
                catch (Exception e) when (e is IOException or UnauthorizedAccessException or InvalidDataException or NotSupportedException)
                {
                    failed.Add(new(move.source, e.Message));
                }
            }
        });
        next.pendingRomMoves = shared.pendingRomMoves;
        var warning = "";
        try { Env.Save("sources.json", next); }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            Env.Log(e);
            warning = "Couldn’t finish saving the library. Reopen VibeHub to recover completed moves.";
        }
        Apply(next, Options(cfg));
        cfg = next;
        object? library = null;
        try
        {
            var options = ScanOptions();
            var fresh = await Task.Run(() => ScanLibrary(options, CancellationToken.None));
            ApplyDriveLinks(fresh, options);
            lib = fresh;
            Reconnect();
            library = CurrentLibrary();
        }
        catch (Exception e)
        {
            Env.Log(e);
            warning += " Use Rescan to refresh the library.";
        }
        return new { moved = moves.Count - failed.Count, failed, warning, library };
    }
}
