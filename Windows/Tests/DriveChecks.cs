partial class Hub
{
    async Task CheckDrives()
    {
        const string a = "first", b = "second";
        static JsonNode Data(object value) => JsonSerializer.SerializeToNode(value)!;
        static string Make(string folder, string name = "Orbit.gb", string bytes = "same")
        {
            string file = Path.Combine(Directory.CreateDirectory(Env.PathOf(folder)).FullName, name);
            File.WriteAllText(file, bytes);
            return file;
        }
        async Task Enter(string player)
        {
            await Request("enterProfile", Data(new { player }));
            await WaitUntil(() => startupScan == null, 30000);
        }
        Task<object?> Leave(string profile) => Request("leaveProfile", Data(new { profile }));
        Task<object?> SetupStep(string cmd) => Request("setup", Data(new { profile = a, cmd, index = "0" }));
        Task<object?> Remove(string path) => Request("unlink", Data(new { profile = a, path }));
        Task<object?> Rescan() => Request("scan", Data(new { profile = a }));
        async Task Add(params string[] folders)
        {
            var edit = ScanOptions();
            Locations.AddFolders(edit, folders);
            await Scan(edit);
        }

        var first = Make("old");
        var second = Make("new");
        var old = Path.GetDirectoryName(first)!;
        var next = Path.GetDirectoryName(second)!;
        var id = Library.Id(first);
        var other = Library.Id(second);
        string only = Make("old", "Only.gb");
        var mine = new { id = a, name = "One", fav = new[] { id }, log = new[] { new { id, owner = a, seconds = 7 } } };
        var theirs = new { id = b, name = "Two", fav = new[] { other } };
        Env.Save("profiles.json", new { current = Guid.Empty.ToString(), players = new object[] { mine, theirs } });
        Env.Save("sources.json", new Setup { setupVersion = 1, sources = [new(old), new(next)] });
        await Enter(a);
        Expect(lib.games.Count == 3 && lib.games.ContainsKey(id) && lib.games.ContainsKey(other), "Two linked copies stay separate");
        var stale = ScanOptions();
        stale.sources.RemoveAt(0);
        Expect(Library.Saved(stale, a) == null, "A stale cache cannot resurrect an unlinked drive");
        var added = lib.games[id].added;
        var slot = store.Slot(a, lib.games[id]);
        Directory.Move(old, old + "-offline");
        await Rescan();
        Expect(!lib.games[id].online && lib.games[other].online && lib.driveAliases.Count == 0, "Disconnecting a listed drive never merges");
        await SetupStep("start");
        await SetupStep("remove");
        await SetupStep("review");
        await SetupStep("cancel");
        Expect(lib.games.Count == 3 && ReadSources().driveLinks.Count == 0, "Cancelling setup discards the proposed unlink");
        Directory.CreateDirectory(Env.PathOf("sources.json.tmp"));
        bool failed = false;
        try { await Remove(old); } catch (Exception e) when (e is IOException or UnauthorizedAccessException) { failed = true; }
        Directory.Delete(Env.PathOf("sources.json.tmp"));
        Expect(failed && cfg.sources.Count == 2 && lib.games.Count == 3 && ReadSources().driveLinks.Count == 0, "Interrupted source write keeps both locations and permits retry");
        var running = new GameSession(a, lib.games[other], null);
        sessions.Add(running);
        try
        {
            await MustReject("unlink", Data(new { profile = a, path = old }),
                "A running replacement cannot change identity mid-session");
        }
        finally { sessions.Remove(running); }
        Expect(ReadSources().sources.Count == 2, "A refused merge leaves both sources linked");
        var reply = Data((await Remove(old))!);
        Expect(lib.games.Count == 1 && lib.games[id].path == second && lib.games[id].online &&
            lib.games[id].added == added && lib.driveAliases[other] == id && store.Slot(a, lib.games[id]) == slot,
            "Unlink restores the original ID, date and checkpoint slot at an already scanned copy");
        Expect(reply["cfg"]!["driveLinks"]!.AsArray().Count == 0 && Env.Load("catalog.json")![other]!.S("path") == second &&
            Library.Saved(ReadSources(), a)!.games[id].path == second && Library.Saved(ReadSources(), b)!.games.ContainsKey(other),
            "Startup and the shared catalog keep profile mappings private");
        await Leave(a);
        await Enter(b);
        Expect(lib.games.ContainsKey(other) && !lib.games.ContainsKey(id) && lib.driveAliases.Count == 0 &&
            Profiles.Get(Profiles.Read(), b)["fav"]![0]!.ToString() == other, "Switching players preserves the second player's ID and favorite");
        await Leave(b);
        await Enter(a);
        Expect(lib.games[id].path == second && Profiles.Get(Profiles.Read(), a)["log"]![0]!.S("id") == id,
            "Returning player keeps their history on refresh");
        Directory.Move(next, next + "-offline");
        await Rescan();
        Expect(!lib.games[id].online && lib.games[id].path == second, "Bound replacement keeps its ID when temporarily offline");
        Directory.Move(next + "-offline", next);
        File.WriteAllText(second, "else");
        await Rescan();
        Expect(lib.games.ContainsKey(other) && !lib.games.ContainsKey(id), "Different content at the destination cannot use the old identity");
        File.WriteAllText(second, "same");
        await Rescan();
        Directory.Move(old + "-offline", old);
        await Add(old);
        Expect(lib.games.Count == 3 && lib.games[id].path == first && lib.games[other].path == second, "Adding the original drive again restores two locations");
        await Remove(next);
        await Remove(old);
        Expect(lib.games.Count == 0 && File.Exists(only) && File.Exists(first) && File.Exists(second), "Unlinking the last folder empties the library without deleting files");

        var early = Make("early", "Pilot.gb");
        var later = Make("later", "Pilot.gb");
        var earlyRoot = Path.GetDirectoryName(early)!;
        await Add(earlyRoot);
        await SetupStep("start");
        await SetupStep("remove");
        await SetupStep("review");
        await SetupStep("finish");
        Expect(lib.games.Count == 0 && ReadSources().sources.Count == 0, "Setup Finish commits removal of the last drive");
        await Leave(a);
        await Enter(b);
        var laterRoot = Path.GetDirectoryName(later)!;
        await Add(laterRoot);
        Expect(lib.games.ContainsKey(Library.Id(later)), "Another player cannot claim a pending move");
        await Leave(b);
        await Enter(a);
        Expect(lib.games[Library.Id(early)].path == later, "A later scan under the original profile recovers an unlinked game");
        await Remove(laterRoot);

        var moved = Make("former", "Road.gb");
        var movedRoot = Path.GetDirectoryName(moved)!;
        await Add(movedRoot);
        var destination = Directory.CreateDirectory(Env.PathOf("destination")).FullName;
        var road = Path.Combine(destination, "Road.gb");
        File.Move(moved, road);
        await Add(destination);
        await Rescan();
        Expect(lib.games.ContainsKey(Library.Id(road)) && !lib.games.ContainsKey(Library.Id(moved)),
            "Moving the file alone does not authorize a merge");
        await Remove(movedRoot);
        Expect(lib.games[Library.Id(moved)].path == road, "Unlink still matches after intervening scans of an empty original drive");

        var twin = Make("before", "Twin.gb");
        var variant = Make("before", "Orbit (USA).gb");
        var different = Make("before", "Different.gb", "one");
        await Add(Path.GetDirectoryName(twin)!);
        await Remove(Path.GetDirectoryName(twin)!);
        string copy = Make("after", "Twin.gb");
        string copy2 = Make("after2", "Twin.gb");
        string region = Make("after", "Orbit (Europe).gb");
        string changed = Make("after", "Different.gb", "two");
        await Add(Path.GetDirectoryName(copy)!, Path.GetDirectoryName(copy2)!);
        Expect(new[] { copy, copy2, region, changed }.All(p => lib.games.ContainsKey(Library.Id(p))) &&
            new[] { twin, variant, different }.All(p => !lib.games.ContainsKey(Library.Id(p))),
            "Ambiguous copies, regional names and different bytes never inherit an ID");
        var nested = Make("parent/child", "Covered.gb");
        var child = Path.GetDirectoryName(nested)!;
        var parent = Path.GetDirectoryName(child)!;
        await Add(parent, child);
        await Remove(parent);
        Expect(lib.games.ContainsKey(Library.Id(nested)) && !ReadSources().driveLinks.Any(x => x.path == nested),
            "A retained nested scan root still owns its game");
        var manual = ScanOptions();
        manual.manual.Add(nested);
        await Scan(manual);
        await Remove(child);
        Expect(lib.games.ContainsKey(Library.Id(nested)) && !ReadSources().driveLinks.Any(x => x.path == nested),
            "Unlinking preserves a separately added file");
        await Leave(a);
    }
}
