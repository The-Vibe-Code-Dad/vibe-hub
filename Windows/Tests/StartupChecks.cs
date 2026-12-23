partial class Hub
{
    async Task CheckStartup()
    {
        if (!Env.Test || !Trial.Private(Environment.GetEnvironmentVariable("VIBE_PAIR_CHILD")!)) throw new Exception("Private test required");
        const string a = "first", b = "second";
        static JsonNode Args(object value) => JsonSerializer.SerializeToNode(value)!;
        static void TestPlayers() => Env.Save("profiles.json", new { current = Guid.Empty.ToString(), players = new[] { new { id = a, name = "One" }, new { id = b, name = "Two" } } });
        TestPlayers();
        var path = Env.PathOf("catalog.json");
        async Task Settle()
        {
            var end = Environment.TickCount64 + 90000;
            while (startupScan != null)
            {
                if (Environment.TickCount64 > end) throw new TimeoutException("Startup scan did not complete.");
                await Task.Delay(20);
            }
        }
        Task<object?> Enter(string player) => Request("enterProfile", Args(new { player }));
        Task<object?> Leave(string profile) => Request("leaveProfile", Args(new { profile }));
        Task<object?> SetupOp(string cmd) => Request("setup", Args(new { profile = a, cmd }));
        var root = Directory.CreateDirectory(Env.PathOf("gb")).FullName;
        var sources = Env.PathOf("sources.json");
        Env.Save("sources.json", new Setup { sources = [new(root)], setupVersion = 1 });
        var firstFile = Path.Combine(root, "First.gb");
        File.WriteAllBytes(firstFile, [1, 2, 3]);
        var art = Path.ChangeExtension(firstFile, "png");
        File.WriteAllBytes(art, [1, 2, 3]);
        await Request("init", Args(new { }));
        await Enter(a);
        Expect(lib.games.Count == 1 && !lib.fromCatalog && File.Exists(path), "First run with no cache scans and saves normally");
        var firstId = lib.games.Single().Key;
        var timestamp = lib.games[firstId].added;
        var originalBytes = File.ReadAllBytes(path);
        await Leave(a);
        var secondFile = Path.Combine(root, "Second.gb");
        File.WriteAllBytes(secondFile, [4, 5, 6]);
        if (Environment.GetEnvironmentVariable("VIBE_STARTUP_CHECKS") == "bridge")
        {
            base.Open();
            await WaitUntil(() => ready && view.CoreWebView2 != null, 15000);
            async Task Until(string condition)
            {
                long end = Environment.TickCount64 + 12000;
                while (await view.CoreWebView2.ExecuteScriptAsync("Boolean(" + condition + ")") != "true")
                {
                    if (Environment.TickCount64 > end) throw new TimeoutException("Waiting for " + condition);
                    await Task.Delay(35);
                }
            }
            await Until("document.querySelector('.player-card[data-a=switch]')");
            await view.CoreWebView2.ExecuteScriptAsync("""
    const originalReceive=window.receive;
    window.receive=d=>{
     if(d.startupLibrary)window.hadHome=!!document.querySelector('.landing')&&G.length===1&&lib.refreshing;
     originalReceive(d);
    };
    document.querySelector('.player-card[data-a=switch]').click();
   """);
            await Until("window.hadHome&&G.length===2&&!lib.refreshing");
            Expect(lib.games.Count == 2 && startupScan == null, "WebView2 renders saved Home before receiving both titles from the real scan");
            await view.CoreWebView2.ExecuteScriptAsync("go('Library')");
            await Until("document.querySelectorAll('.grid .tile').length===2");
            Expect(true, "Both titles displayed in Library");
            return;
        }
        var result = Args((await Enter(a))!);
        Expect(lib.fromCatalog && lib.games.Count == 1 && startupScan != null && result["library"]!.B("refreshing") &&
         File.ReadAllBytes(path).SequenceEqual(originalBytes), "Return saved titles immediately without replacing catalog");
        Expect(lib.Lookup(Library.Id(art)) == art && lib.games[firstId].art != "", "Cached artwork resolves for its owner");
        await Settle();
        Expect(!lib.fromCatalog && lib.games.Count == 2 && lib.games[firstId].added == timestamp && lib.suggestions.Count > 0 &&
         Env.Load("catalog.json")!.AsObject().Count == 2, "New game, emulator suggestions and preserved dates committed");
        await Leave(a);
        ProfilePins.Set(b, "1234");
        await MustReject("enterProfile", Args(new { player = b }), "Locked player cannot see the library without authorization");
        ProfilePins.Set(b, "");
        await Enter(a);
        var old = startupScan!;
        await Leave(a);
        Expect(old.IsCancellationRequested && currentPlayer == "" && lib.games.Count == 0, "Switch cancels old refresh without blocking");
        await Enter(b);
        Expect(lib.fromCatalog && lib.Lookup(Library.Id(art)) == null && lib.games[firstId].art == "", "No stale artwork mapping from another profile");
        await Settle();
        Expect(currentPlayer == b && !lib.fromCatalog && lib.games.Count == 2, "Next player's refresh wins");
        await Leave(b);
        await Enter(a);
        old = startupScan!;
        await SetupOp("start");
        Expect(old.IsCancellationRequested && draft != null && startupScan == null, "Setup takes priority");
        await SetupOp("cancel");
        Expect(draft == null && startupScan != null && lib.fromCatalog, "Cancel setup resumes refresh");
        old = startupScan!;
        await Request("scan", Args(new { profile = a }));
        Expect(old.IsCancellationRequested && !lib.fromCatalog && startupScan == null, "Manual rescan supersedes startup work");
        await Leave(a);
        File.Delete(secondFile);
        await Enter(a);
        await MustReject("play", Args(new { profile = a, owner = a, game = Library.Id(secondFile) }), "Missing cached game rejected before launch");
        await Settle();
        Expect(lib.games.Count == 1 && !lib.fromCatalog, "Deleted game removed when online source refreshes");
        await Leave(a);
        Directory.Move(root, root + "-offline");
        await Enter(a); await Settle();
        Expect(lib.games.Count == 1 && !lib.games[firstId].online && lib.warnings.Count > 0, "Offline drive keeps game and marks it offline");
        await Leave(a);
        Directory.Move(root + "-offline", root);
        await Enter(a); await Settle();
        Expect(lib.games[firstId].online, "Reconnect returns game to online state");
        await Leave(a);
        File.WriteAllText(path, "{bad");
        await Enter(a);
        Expect(lib.fromCatalog && lib.games.Count == 1, "Damaged catalog falls back to last good backup");
        await Settle(); await Leave(a);
        File.WriteAllText(path, "{\"invalid\":null}");
        File.WriteAllText(path + ".bak", "[]");
        await Enter(a);
        Expect(!lib.fromCatalog && lib.games.Count == 1, "Two unreadable copies trigger normal discovery");
        await Leave(a);
        originalBytes = File.ReadAllBytes(path);
        Directory.CreateDirectory(path + ".tmp");
        File.WriteAllBytes(secondFile, [7, 8, 9]);
        await Enter(a); await Settle();
        Expect(lib.fromCatalog && lib.games.Count == 1 && File.ReadAllBytes(path).SequenceEqual(originalBytes), "Failed commit keeps the displayed and on-disk catalog intact");
        Directory.Delete(path + ".tmp");
        await Request("scan", Args(new { profile = a }));
        Expect(lib.games.Count == 2 && !lib.fromCatalog, "Manual retry after failure succeeds");
        await Leave(a);
        File.SetLastWriteTimeUtc(sources, DateTime.UtcNow.AddMinutes(1));
        Expect(Library.Saved(ReadSources(), a) == null, "An interrupted source change invalidates older catalog entries");
        await CheckDrives();
    }
}
