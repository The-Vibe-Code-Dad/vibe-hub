using System.IO.Compression;

partial class Hub
{
    async Task CheckRomOrganiser(string mode)
    {
        if (!Env.Test || !Trial.Private(Environment.GetEnvironmentVariable("VIBE_PAIR_CHILD")!)) throw new Exception("Isolated test required");
        if (mode == "covers") { await TestRenameArt(); return; }
        string root = Directory.CreateDirectory(Env.PathOf("Mixed")).FullName;
        string At(string rel) => Path.GetFullPath(Path.Combine(root, rel));
        string FileOf(string rel, string content = "fixture")
        {
            var path = At(rel);
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            File.WriteAllText(path, content);
            return path;
        }
        void Zip(string name, params string[] members)
        {
            using var zip = ZipFile.Open(At(name), ZipArchiveMode.Create);
            foreach (var member in members)
            {
                using var output = zip.CreateEntry(member).Open();
                output.WriteByte(1);
            }
        }
        const string a = "one", b = "two";
        static JsonNode Args(object data) => JsonSerializer.SerializeToNode(data)!;
        Task<object?> Command(string cmd, string token = "", int[]? indexes = null, bool deep = true, bool rename = false, bool keepRegion = true) =>
            Request("romOrganiser", Args(new { profile = a, cmd, token, indexes, deep, rename, keepRegion }));
        Task<object?> Enter(string player) => Request("enterProfile", Args(new { player }));
        Task<object?> Leave(string profile) => Request("leaveProfile", Args(new { profile }));
        async Task<RomPlan> Preview() => (RomPlan)(await Command("preview"))!;

        var loose = FileOf("Cobalt.GBA");
        var manual = FileOf("Wave.z64");
        var other = FileOf("Incoming/Sprout.nes");
        FileOf("gb/Already.gb");
        FileOf("Sega gen/Kept.gen");
        FileOf("Leaf.gen");
        FileOf("nds/Wrong.sfc");
        FileOf("Twin.gb"); FileOf("GB/Twin.gb", "original");
        FileOf("A/Repeat.nds"); FileOf("B/Repeat.nds");
        FileOf("Title.gb"); FileOf("Title.sav");
        FileOf("NearSave.gb"); FileOf("gb/NearSave.sav");
        FileOf("Split.gba"); FileOf("Split.gba.sav");
        FileOf("No.bin"); FileOf("No.cue");
        FileOf("Disc.chd"); FileOf("README.md"); FileOf("installer.exe");
        FileOf("No system.iso"); FileOf("exefs.nsp");
        FileOf("NoGo/.vibehubignore"); FileOf("NoGo/Ignored.gba");
        FileOf("Pair/Track.iso"); FileOf("Pair/Disc.m3u");
        FileOf("Waves.gbc", ""); FileOf("Unclear.rvz");
        FileOf("Locked.smc"); FileOf("Changed.gb");
        Zip("Pocket.zip", "Classic.gb"); Zip("Mixed.zip", "one.gb", "two.nes");
        Zip("Tools.zip", "one.gb", "tool.exe"); FileOf("Broken.zip");
        var head = new byte[65536];
        "PSP GAME"u8.CopyTo(head);
        File.WriteAllBytes(At("Incoming/Portable.iso"), head);
        var settings = new Setup { setupVersion = 1, sources = [new Source(root, origin: @"Z:\Original")], manual = [manual] };
        Env.Save("sources.json", settings);
        Env.Save("profiles.json", new { current = Guid.Empty.ToString(), players = new[] { new { id = a, name = "One" }, new { id = b, name = "Two" } } });
        if (mode == "bridge") { FileOf("gb/Moonlight,_The_(U)_[!].gb"); await CheckOrganiserBridge(root); return; }
        await Request("init", Args(new { }));
        await Enter(a);
        string firstId = lib.games.Values.Single(x => x.path == loose).id;
        Expect(firstId == Library.Id(@"Z:\Original\Cobalt.GBA"), "Relinked source uses portable ID");
        var before = File.ReadAllText(Env.PathOf("sources.json"));
        var picked = (RomSelection)(await Command("start"))!;
        Expect(picked.source == root && picked.target == root, "Defaults to a linked ROM folder");
        var single = (RomPlan)(await Command("preview", deep: false))!;
        Expect(!single.moves.Any(m => m.source == other), "Top level option does not descend");
        var plan = await Preview();
        string[] expected = ["gba/Cobalt.GBA","n64/Wave.z64","nes/Sprout.nes","Sega gen/Leaf.gen","snes/Wrong.sfc",
            "snes/Locked.smc","gb/Changed.gb","gb/Pocket.zip","psp/Portable.iso"];
        var actual = plan.moves.Select(m => Path.GetRelativePath(root, m.target).Replace('\\', '/')).ToHashSet();
        Expect(actual.SetEquals(expected), "Only standalone ROMs planned, including ZIP, disc signature, alias and mixed case · " + string.Join(", ", actual));
        Expect(plan.sorted == 3 && !Directory.Exists(At("gba")) && before == File.ReadAllText(Env.PathOf("sources.json")) &&
            plan.moves.All(m => File.Exists(m.source)), "Preview has no side effects, keeps correctly sorted games");
        Expect(plan.skipped.Count(x => x.reason.Contains("Multiple")) == 2 && plan.skipped.Any(x => x.file == At("Twin.gb")) &&
            plan.skipped.Any(x => x.file == At("Title.gb")), "Duplicate sources, destination conflict and save companion skipped");
        Expect(plan.skipped.Any(x => x.file == At("NearSave.gb")) && plan.skipped.Any(x => x.file == At("Split.gba")),
            "Orphaned destination save and double-extension source save protected");
        await MustReject("romOrganiser", Args(new { profile = b, cmd = "apply", token = plan.token, indexes = new[] { 0 } }), "Other player cannot submit moves");
        await MustReject("romOrganiser", Args(new { profile = a, cmd = "apply", token = plan.token, indexes = new[] { -1 } }), "Forged index rejected");
        await Command("cancel");
        await MustReject("romOrganiser", Args(new { profile = a, cmd = "apply", token = plan.token, indexes = new[] { 0 } }), "Cancelled preview cannot move files");
        await Command("start");
        plan = await Preview();
        using (var locked = File.Open(Env.PathOf("sources.json"), FileMode.Open, FileAccess.Read, FileShare.Read))
            await MustReject("romOrganiser", Args(new { profile = a, cmd = "apply", token = plan.token, indexes = new[] { 0 } }), "Failed intent save stops the move");
        Expect(plan.moves.All(m => File.Exists(m.source)) && !working && !organisingRoms, "A failed save leaves files intact and releases the scan lock");
        plan = await Preview();
        FileOf("Changed.gb", "changed since preview");
        FileOf("snes/Locked.smc", "do not replace");
        int[] chosen = plan.moves.Select((m, i) => (m, i)).Where(x => x.m.source != other).Select(x => x.i).ToArray();
        var response = Args((await Command("apply", plan.token, chosen))!);
        Expect(response["moved"]!.GetValue<int>() == chosen.Length - 2 && response["failed"]!.AsArray().Count == 2 &&
            File.Exists(At("Changed.gb")) && File.Exists(At("Locked.smc")) && File.ReadAllText(At("snes/Locked.smc")) == "do not replace",
            "Changed source and late collision fail separately without overwriting");
        Expect(File.Exists(other) && File.ReadAllText(At("GB/Twin.gb")) == "original" && !File.Exists(loose) &&
            File.ReadAllText(At("gba/Cobalt.GBA")) == "fixture", "Only selected games moved, contents intact");
        Expect(lib.games[firstId].path == At("gba/Cobalt.GBA") && lib.games[firstId].online && cfg.manual.SequenceEqual([At("n64/Wave.z64")]),
            "Refresh preserves title ID and updates manual paths");
        Expect(ReadSources().pendingRomMoves.Count == 0 && Library.Saved(ReadSources(), a)?.games[firstId].path == At("gba/Cobalt.GBA"),
            "Saved startup catalog accepts moved IDs");
        await MustReject("romOrganiser", Args(new { profile = a, cmd = "apply", token = plan.token, indexes = chosen }), "Plan is single-use");
        await Leave(a);
        await Enter(b);
        await WaitUntil(() => startupScan == null, 20000);
        Expect(lib.games[firstId].path == At("gba/Cobalt.GBA") && romOrganiser == null, "Player switch preserves identity and clears organiser state");
        await Leave(b);
        await Enter(a);
        await WaitUntil(() => startupScan == null, 20000);
        await Command("start");
        var second = await Preview();
        Expect(second.moves.All(m => !plan.moves.Any(old => old.target == m.source)), "Repeat preview leaves organised games in place");
        var pending = second.moves.Single(m => m.source == other);
        var interrupted = ReadSources();
        interrupted.pendingRomMoves.Add(pending);
        Env.Save("sources.json", interrupted);
        Expect(!ReadSources().organised.ContainsKey(pending.location) && File.Exists(other), "Interruption before rename does not move or remap the file");
        Library.MoveRom(pending);
        var recovered = ReadSources();
        Expect(recovered.organised[pending.location] == pending.id && recovered.pendingRomMoves.Count == 0, "Interruption after rename restores identity from the saved plan");
        FileOf("Cobalt.GBA", "different");
        var fresh = new Library(); fresh.Scan(recovered);
        Expect(fresh.games[firstId].path == At("gba/Cobalt.GBA") && fresh.games.Values.Any(g => g.path == loose && g.id != firstId),
            "Reusing old path cannot steal the moved game's history");
        var folder = Directory.CreateDirectory(Env.PathOf("destination")).FullName;
        var external = new Library().PlanRoms(recovered, new(root, folder), false, default);
        var incoming = external.moves.Single(m => m.source == loose);
        Expect(incoming.addFile && Path.GetDirectoryName(incoming.target) == Path.Combine(folder, "gba"), "An unlinked destination adds only the moved file to Library");
        bool blocked = false;
        try { Library.RomRoot(Path.GetPathRoot(Environment.SystemDirectory)!); } catch (IOException) { blocked = true; }
        Expect(blocked, "System drive root cannot be used for sorting");
        Expect(Library.RomFileName("Legend_of_Zelda,_The_-_Majora's_Mask_(U)_[!].z64", true) == "The Legend of Zelda - Majora's Mask (USA).z64",
            "Readable article, underscores, US shorthand and dump flags");
        Expect(Library.RomFileName("Pokemon - Fire Red(Rev1).GBA", true) == "Pokémon FireRed (Rev 1).GBA" &&
            Library.RomFileName("Pokemon - Emerald Version (USA, Europe) (1).gba", false) == "Pokémon Emerald Version.gba",
            "Pokémon spelling, duplicate suffix, revision and extension case");
        const string update = "Night Harbor [0100123456789800][v131072].nsp";
        Expect(Library.RomFileName("Game [Pack 2]0100123456789002].nsp", true) == "Game [Pack 2]0100123456789002].nsp",
            "Incomplete package tags left intact");
        Expect(Library.RomFileName("Night Harbor [0100123456789000][v0][US] (3.43 GB).nsp", true) == "Night Harbor (USA).nsp" &&
            Library.RomFileName("Night Harbor [0100123456789000]+[v1.5.1+2DLC].xci", true) == "Night Harbor (v1.5.1+2DLC).xci" &&
            Library.RomFileName(update, false) == update, "Only clear base package tags are removed, keeping update IDs and release versions distinct");
        const string tagged = "Cobalt Bay - GOTY Edition (Japan) (En,Ja) (Disc 2) (Rev A) [Translation].iso";
        var fixedTitle = Library.RomFileName(tagged, false);
        Expect(fixedTitle == "Cobalt Bay - Game of the Year Edition (Disc 2) (Rev A) [Translation].iso" &&
            fixedTitle == Library.RomFileName(fixedTitle, false), "Edition, translation and disc identity survive repeated cleanup");
        Expect(Library.RomFileName("CON (USA).gb", false) == "CON (USA).gb" && Library.RomFileName("007 (1997).gb", false) == "007 (1997).gb" &&
            Library.RomFileName("1942.nes", false) == "1942.nes", "No reserved names or loss of numbers in a title");
        var nested = FileOf("gba/Series/Harbor,_The_(USA)_(En,Fr).gba");
        var combined = FileOf("Cloud_Race_(U)_[!].nes");
        var near = FileOf("gb/With_Save_(USA).gb"); FileOf("gb/With_Save_(USA).sav");
        var clash = FileOf("gb/Two_Worlds_(USA).gb"); FileOf("gb/Two Worlds (USA).gb.sav");
        var twinA = FileOf("gb/Coast (USA).gb"); var twinB = FileOf("gb/Coast (Japan).gb");
        var late = FileOf("gb/Late_Collision_(USA).gb");
        await Command("start");
        var defaults = await Preview();
        Expect(!defaults.moves.Any(m => m.source == nested) && defaults.moves.Any(m => m.source == combined && m.target == At("nes/Cloud_Race_(U)_[!].nes")), "Rename is opt-in");
        var noRegion = (RomPlan)(await Command("preview", rename: true, keepRegion: false))!;
        Expect(noRegion.skipped.Count(i => i.file == twinA || i.file == twinB) == 2 && !noRegion.moves.Any(m => m.source == twinA || m.source == twinB),
            "Removing region cannot merge different releases");
        var clean = (RomPlan)(await Command("preview", rename: true))!;
        Expect(clean.skipped.Any(i => i.file == near) && clean.skipped.Any(i => i.file == clash), "Old and new name companions both block rename");
        var localMove = clean.moves.Single(m => m.source == nested);
        Expect(localMove.target == At("gba/Series/The Harbor (USA).gba") && clean.moves.Any(m => m.source == combined && m.target == At("nes/Cloud Race (USA).nes")) &&
            File.Exists(nested) && File.Exists(combined), "Rename in place and combined move preview without writes");
        FileOf("gb/Late Collision (USA).sav");
        int[] selected = clean.moves.Select((m, i) => (m, i)).Where(x => x.m.source == nested || x.m.source == combined || x.m.source == late).Select(x => x.i).ToArray();
        var saved = Args((await Command("apply", clean.token, selected))!);
        Expect(saved["moved"]!.GetValue<int>() == 2 && saved["failed"]!.AsArray().Count == 1 && File.Exists(late) && File.Exists(At("nes/Cloud Race (USA).nes")) &&
            File.ReadAllText(localMove.target) == "fixture" && !File.Exists(nested), "Confirm selected renames only and protect late save conflicts");
        Expect(lib.games[localMove.id].path == localMove.target && ReadSources().organised[localMove.location] == localMove.id, "Rename retains library identity");
        var repeated = (RomPlan)(await Command("preview", rename: true))!;
        Expect(!repeated.moves.Any(m => m.source == localMove.target), "No repeat rename on rescan");
        Expect(ReadSources().romCoverNames[localMove.id] == Path.GetFileName(nested) &&
            lib.games[localMove.id].originalRom == Path.GetFileName(nested), "Only the original basename is stored against the stable game ID");
        var history = new Setup { pendingRomMoves = [localMove] };
        history.RecoverRomMoves();
        Expect(history.romCoverNames[localMove.id] == Path.GetFileName(nested), "Interrupted rename recovery restores the cover hint");
        history.RecordMove(localMove with { source = localMove.target, target = At("gba/Series/The Harbor.gba") });
        Expect(history.romCoverNames[localMove.id] == Path.GetFileName(nested), "A second rename keeps the first lookup hint");
        RomCovers.Remember("Nintendo_-_Game_Boy_Advance", ["Sprout, The (USA) (En,Fr)", "Sprout, The (USA) (Rev 1)", "..\\Extract", "NUL"]);
        Expect(Library.RomCoverName("Sprout, The (USA) (En,Fr).gba", "Game Boy Advance") == "Sprout, The (USA) (En,Fr).gba" &&
            Library.RomCoverName("The Sprout (USA) (Rev 1).gba", "Game Boy Advance") == "Sprout, The (USA) (Rev 1).gba" &&
            Library.RomCoverName("The Sprout (Japan).gba", "Game Boy Advance") == "The Sprout (Japan).gba" &&
            Library.RomCoverName("Extract.gba", "Game Boy Advance") == "Extract.gba", "Exact cover spelling, release identity and filename boundaries");
        string home = Directory.CreateDirectory(Env.PathOf("Sample-ES")).FullName;
        Directory.CreateDirectory(Path.Combine(home, "settings"));
        File.WriteAllText(Path.Combine(home, "settings", "es_settings.xml"), "<string name=\"ROMDirectory\" value=\"" + root + "\"/>");
        string media = Directory.CreateDirectory(Path.Combine(home, "downloaded_media", "gba", "covers")).FullName;
        var picture = Path.Combine(media, Path.GetFileNameWithoutExtension(nested) + ".png");
        File.WriteAllText(picture, "disposable image path");
        var mediaOptions = ReadSources(); mediaOptions.esde = true; mediaOptions.esHome = home; mediaOptions.esRoms = root;
        var scanned = new Library(); scanned.Scan(mediaOptions);
        var cover = scanned.games[localMove.id].art;
        Expect(cover.StartsWith("/media/") && scanned.Lookup(cover[7..]) == picture, "ES-DE cover named for the original file remains linked after a rename");
    }

    async Task CheckOrganiserBridge(string root)
    {
        base.Open();
        await WaitUntil(() => ready && view.CoreWebView2 != null, 15000);
        async Task Until(string condition)
        {
            long end = Environment.TickCount64 + 13000;
            while (await view.CoreWebView2.ExecuteScriptAsync("Boolean(" + condition + ")") != "true")
            {
                if (Environment.TickCount64 > end) throw new TimeoutException("Waiting for " + condition);
                await Task.Delay(35);
            }
        }
        Task Click(string action) => view.CoreWebView2.ExecuteScriptAsync("document.querySelector('[data-a=rom-" + action + "]').click()");
        await Until("document.querySelector('.player-card[data-a=switch]')");
        await view.CoreWebView2.ExecuteScriptAsync("document.querySelector('.player-card[data-a=switch]').click()");
        await Until("document.querySelector('.landing')");
        await view.CoreWebView2.ExecuteScriptAsync("settings('Library')");
        await Click("start");
        await Until("document.querySelector('[data-a=rom-preview]')");
        await Click("rename");
        await Until("document.querySelector('[data-a=rom-covers]').getAttribute('aria-pressed')==='true'");
        await Click("covers");
        await Until("document.querySelector('[data-a=rom-region]').getAttribute('aria-pressed')==='true'");
        await Click("region");
        await Click("preview");
        await Until("document.querySelector('[data-a=rom-confirm]')");
        await Until("document.querySelector('.rom-list').textContent.includes('The Moonlight.gb')");
        Expect(File.Exists(Path.Combine(root, "gb", "Moonlight,_The_(U)_[!].gb")), "Real rename preview honours the region switch without changing files");
        Expect(!Directory.Exists(Path.Combine(root, "gba")), "WebView2 preview leaves files untouched");
        await Click("confirm");
        await Until("document.activeElement.dataset.a==='rom-return'");
        await view.CoreWebView2.ExecuteScriptAsync("control('b')");
        await Until("document.activeElement.dataset.a==='rom-confirm'");
        Expect(!Directory.Exists(Path.Combine(root, "gba")), "Controller Back cancels confirmation and restores focus");
        await Click("confirm"); await Click("apply");
        await Until("document.querySelector('[data-a=rom-done]')");
        Expect(File.Exists(Path.Combine(root, "gb", "The Moonlight.gb")) && !File.Exists(Path.Combine(root, "gb", "Moonlight,_The_(U)_[!].gb")),
            "Confirmed WebView2 rename updates an existing system folder");
        Expect(File.Exists(Path.Combine(root, "gba", "Cobalt.GBA")) && !File.Exists(Path.Combine(root, "Cobalt.GBA")),
            "Confirmed WebView2 action moves fixture and refreshes");
        await Click("done");
        await Until("document.activeElement.dataset.a==='rom-start'");
        Expect(true, "Done returns focus to Settings");
    }
}
