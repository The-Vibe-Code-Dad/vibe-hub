// Set VIBE_LAUNCH_CHECKS=1 before running Tests/Run.ps1. An optional local
// VIBE_TEST_DOLPHIN path exercises the real warning on the isolated desktop.
partial class Hub
{
    async Task CheckDolphinLaunch(string player)
    {
        var root = Directory.CreateDirectory(Env.PathOf("library")).FullName;
        string Sample(string path, byte[] data)
        {
            var file = Path.Combine(root, path);
            Directory.CreateDirectory(Path.GetDirectoryName(file)!); File.WriteAllBytes(file, data); return file;
        }
        string bad = Sample(@"Sys\Wii\shared2\wc24\misc.bin", new byte[1024]);
        Sample(@"User\Wii\fst.bin", new byte[384]);
        Sample(@"Data\Resume\Dolphin\player\Wii\fst.bin", new byte[384]);
        Sample(@"Sys\Wii\shared2\wc24\nwc24dl.bin", new byte[63488]);
        Sample(@"Sys\GC\font_japanese.bin", new byte[260000]);
        Sample(@"GC\unknown.BIN", new byte[1100000]);
        var gc = new byte[65536]; Convert.FromHexString("C2339F3D").CopyTo(gc, 28);
        var wii = new byte[65536]; Convert.FromHexString("5D1C9EA3").CopyTo(wii, 24);
        var keep = new[]{Sample(@"GC\Disc.iso",gc),Sample(@"GC\Disc.bin",gc),Sample(@"Wii\Disc.bin",wii),
   Sample(@"Wii\Example.wbfs",[]),Sample(@"GC\Example.rvz",[]),Sample(@"GC\boot.dol",[]),
   Sample(@"PlayStation\Track.cue",[]),Sample(@"Genesis\Example.bin",[1,2,3])};
        Sample(@"PlayStation\Track.bin", []);
        var setup = new Setup { sources = [new(root)], manual = [bad] };
        var scan = new Library(); scan.Scan(setup);
        Expect(scan.games.Values.Select(g => g.path).ToHashSet().SetEquals(keep) && scan.counts[root] == keep.Length && scan.review.Count == 0,
         "Dolphin data excluded, game discs, homebrew, cue and unrelated binaries retained");
        var explicitScan = new Library(); explicitScan.Scan(new Setup { sources = [new(Path.Combine(root, "Sys"), "Wii")] });
        Expect(explicitScan.games.Count == 0, "Explicit source cannot promote system files");
        var fake = new Title(Library.Id(bad), "misc", "Wii", bad, "rom", true);
        var es = Directory.CreateDirectory(Env.PathOf("es")).FullName;
        Directory.CreateDirectory(Path.Combine(es, "settings")); Directory.CreateDirectory(Path.Combine(es, "gamelists", "Wii"));
        File.WriteAllText(Path.Combine(es, "settings", "es_settings.xml"), "<settings/>");
        File.WriteAllText(Path.Combine(es, "gamelists", "Wii", "gamelist.xml"), "<gameList><game><path>./shared2/wc24/misc.bin</path></game></gameList>");
        var esScan = new Library(); esScan.Scan(new Setup { esde = true, esHome = es, esRoms = Path.Combine(root, "Sys") });
        Expect(esScan.games.Count == 0 && esScan.warnings.Count == 0, "ES-DE entries checked too");
        var offline = Env.PathOf("offline");
        var cached = fake with { path = Path.Combine(offline, "Wii", "fst.bin") };
        var valid = cached with { id = "offline", path = Path.Combine(offline, "Wii", "Disc.wbfs") };
        Env.Save("catalog.json", new Dictionary<string, Title> { { fake.id, cached }, { valid.id, valid } });
        var cache = new Library(); cache.Catalogue(new Setup { sources = [new(offline)] });
        Expect(cache.games.Count == 1 && !cache.games[valid.id].online, "Offline cache keeps games only");
        base.Open(); await WaitUntil(() => ready && reconnected, 12000);
        currentPlayer = player;
        Env.Save("profiles.json", new { current = player, players = new[] { new { id = player, name = "Test" } } });
        lib.games[fake.id] = fake;
        var request = JsonSerializer.SerializeToNode(new { profile = player, owner = player, game = fake.id, capture = false })!;
        await MustReject("play", request, "Old tile rejected before emulator setup");
        Expect(sessions.Count == 0 && !File.Exists(Env.PathOf("running.json")), "Rejected launch never registered");
        async Task CheckWarning(GameSession s)
        {
            await WaitUntil(() => s.needsCheck, 9000);
            Expect(s.opening && s.Info().detached && !s.Info().managed && s.active == null && s.last == 0 && s.played == 0 &&
             s.preview == null && WindowFor(s) == null && !HasGuideGame(), "Warning never becomes gameplay, preview or save target");
            request["session"] = "stale"; request["startup"] = "cancel";
            await MustReject("stop", request, "Wrong session cannot dismiss prompt");
            request["session"] = s.key;
            var other = request.DeepClone(); other["owner"] = "another";
            await MustReject("stop", other, "Wrong player cannot dismiss prompt");
            request["startup"] = "show"; await Request("stop", request);
            request["startup"] = "cancel"; await Request("stop", request);
            await WaitUntil(() => sessions.Count == 0);
            Expect(Env.Load("running.json") is JsonArray { Count: 0 } && s.last == 0 && s.played == 0,
             "Close removes failed session and leaves no playtime");
        }
        // The normal test child is a blank WinForms window, with no emulation.
        using var child = Process.Start(new ProcessStartInfo(Environment.ProcessPath!) { UseShellExecute = false })!;
        var trial = new GameSession(player, fake, child) { opening = true };
        sessions.Add(trial); KeepRunning(); await CheckWarning(trial);
        using var leftover = Process.Start(new ProcessStartInfo(Environment.ProcessPath!) { UseShellExecute = false })!;
        try
        {
            var pending = new GameSession(player, fake, Process.GetProcessById(leftover.Id)) { opening = true };
            sessions.Add(pending); KeepRunning(); await WaitUntil(() => pending.needsCheck);
            request["session"] = pending.key; request["startup"] = "clear";
            await MustReject("stop", request, "Clearing a launch requires explicit confirmation");
            request["confirmed"] = true;
            await Request("stop", request);
            Expect(!leftover.HasExited && sessions.Count == 0 && Env.Load("running.json") is JsonArray { Count: 0 },
             "Clearing a failed launch never terminates a process");
        }
        finally { if (!leftover.HasExited) leftover.CloseMainWindow(); }
        Env.Save("running.json", new[] { new Running(player, fake.id, "old", int.MaxValue, 1, 1, 0, 0, false, fake) });
        reconnected = false; Reconnect();
        Expect(sessions.Count == 0 && Env.Load("running.json") is JsonArray { Count: 0 }, "Restart drops a dead launch");
        if (Environment.GetEnvironmentVariable("VIBE_TEST_DOLPHIN") is { Length: > 0 } exe)
        {
            var sample = Sample(@"Wii\Invalid.iso", new byte[1024]);
            var invalid = fake with { id = "invalid", path = sample, name = "Invalid" };
            lib.games[invalid.id] = invalid; cfg.players["Wii"] = new(exe, "-b -e \"{rom}\"");
            request["game"] = invalid.id;
            await Request("play", request);
            var session = sessions.Single();
            using var fixture = Process.GetProcessById(session.proc!.Id);
            try
            {
                await WaitUntil(() => session.needsCheck && session.proc?.MainWindowTitle == "Warning", 10000);
                Expect(session.native != null && session.opening, "Real Dolphin startup warning with managed checkpoints");
                await CheckWarning(session);
            }
            finally
            {
                if (!fixture.HasExited && fixture.MainModule?.FileName == exe) fixture.Kill();
            }
            if (Environment.GetEnvironmentVariable("VIBE_TEST_RENDER") is { Length: > 0 } homebrew)
            {
                var test = invalid with { id = "render", path = homebrew, name = "Render test", platform = "GameCube" };
                cfg.players[test.platform] = cfg.players["Wii"]; lib.games[test.id] = test;
                request["game"] = test.id; request["autoState"] = false;
                await Request("play", request);
                var live = sessions.Single();
                using var process = Process.GetProcessById(live.proc!.Id);
                try
                {
                    await WaitUntil(() => !live.opening, 12000);
                    Expect(!live.Info().detached && !live.needsCheck && live.active != null && WindowFor(live) != null,
                     "Real Dolphin render window promoted to Running without checkpoints");
                    request["session"] = live.key; request["startup"] = "cancel";
                    await MustReject("stop", request, "Late startup action cannot close a real game");
                }
                finally
                {
                    if (!process.HasExited && process.MainModule?.FileName == exe) process.Kill();
                }
                await WaitUntil(() => sessions.Count == 0);
            }
        }
    }
}
