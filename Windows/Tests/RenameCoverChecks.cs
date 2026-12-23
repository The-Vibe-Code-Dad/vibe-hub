partial class Hub
{
    async Task TestRenameArt()
    {
        const string player = "covercheck";
        var root = Directory.CreateDirectory(Env.PathOf("Roms")).FullName;
        string Sample(string system, string name)
        {
            string path = Path.Combine(Directory.CreateDirectory(Path.Combine(root, system)).FullName, name);
            File.WriteAllText(path, "Disposable filename test only");
            return path;
        }
        string old = Sample("n64", "Legend of Zelda, The - Majora's Mask (USA).z64");
        var s = new Setup { setupVersion = 1, sources = [new Source(root)] };
        Env.Save("sources.json", s);
        Env.Save("profiles.json", new { current = Guid.Empty.ToString(), players = new[] { new { id = player, name = "Test", autoCovers = false } } });
        base.Open();
        await WaitUntil(() => ready && view.CoreWebView2 != null, 15000);
        Task<string> JS(string code) => view.CoreWebView2.ExecuteScriptAsync(code);
        async Task Until(string js, int seconds = 25)
        {
            var end = Environment.TickCount64 + seconds * 1000;
            while (await JS("Boolean(" + js + ")") != "true")
            {
                if (Environment.TickCount64 > end) throw new Exception("Waiting for " + js);
                await Task.Delay(100);
            }
        }
        async Task Batch()
        {
            await JS("window.batchDone=false;settings('Integrations');integrations.run('batch','').finally(()=>window.batchDone=true)");
            await Until("window.batchDone", 200);
            await Task.Delay(200);
            Trial.Log("Meter " + await JS("document.querySelector('[data-result]')?.textContent"));
        }
        async Task<string> AssertCover(string id)
        {
            string art = JsonSerializer.Deserialize<string>(await JS("P.meta['" + id + "']?.art||''"))!;
            string source = await JS("P.meta['" + id + "']?.coverSource||''");
            Expect(source == "\"Libretro\"" && art.StartsWith("/media/"), "Chose Libretro art for " + lib.games[id].name + " · " + source);
            var file = Path.Combine(assets, Path.GetFileName(art));
            using var image = System.Drawing.Image.FromFile(file);
            Expect(image.Width > 32 && image.Height > 24 && Profiles.Get(Profiles.Read(), player)["meta"]?[id]?.S("art") == art,
                $"Decoded and saved {image.Width} × {image.Height} cover to the isolated player");
            await JS("window.testImage=new Image();testImage.src=img(" + JsonSerializer.Serialize(art) + ")");
            await Until("testImage.complete&&testImage.naturalWidth>0");
            return art;
        }
        await Until("document.querySelector('.player-card[data-a=switch]')");
        await JS("document.querySelector('.player-card[data-a=switch]').click()");
        await Until("document.querySelector('.landing')");
        var first = lib.games.Values.Single(g => g.path == old).id;
        await Batch();
        var initial = await AssertCover(first);
        var kart = Sample("nds", "Mario Kart DS (USA) (En,Fr,De,Es,It).nds");
        var emerald = Sample("gba", "Pokemon - Emerald Version (USA, Europe) (1).gba");
        await JS("settings('Library');document.querySelector('[data-a=rom-start]').click()");
        await Until("document.querySelector('[data-a=rom-preview]')");
        await JS("document.querySelector('[data-a=rom-rename]').click();document.querySelector('[data-a=rom-covers]').click();document.querySelector('[data-a=rom-preview]').click()");
        await Until("document.querySelector('[data-a=rom-confirm]')");
        await JS("document.querySelector('[data-a=rom-confirm]').click();document.querySelector('[data-a=rom-apply]').click()");
        await Until("document.querySelector('[data-a=rom-done]')");
        Expect(!File.Exists(old) && !File.Exists(kart) && !File.Exists(emerald) && lib.games[first].originalRom == Path.GetFileName(old),
            "Three disposable files renamed and the previous cover label kept");
        Expect(await AssertCover(first) == initial, "Existing player cover remains attached after cleanup");
        await JS("document.querySelector('[data-a=rom-done]').click()");
        await Batch();
        foreach (string name in new[] { kart, emerald }) await AssertCover(lib.games.Values.Single(g => g.originalRom == Path.GetFileName(name)).id);
        var options = ReadSources();
        var cached = Library.Saved(options, player)!;
        var fresh = new Library(); fresh.Scan(options);
        Expect(cached != null && fresh.games.Count == 3 && fresh.games.Values.All(g => g.originalRom != "" && cached.games[g.id].originalRom == g.originalRom &&
            Profiles.Get(Profiles.Read(), player)["meta"]?[g.id]?.S("art").StartsWith("/media/") == true), "Rescan and startup catalogue retain all three game IDs, original labels and player covers");
        int artCount = Directory.GetFiles(assets).Length;
        await Batch();
        Expect(artCount == 3 && Directory.GetFiles(assets).Length == artCount && await AssertCover(first) == initial, "Repeated batch preserves chosen artwork and adds no duplicate files");
        if (Environment.GetEnvironmentVariable("VIBE_TEST_STEAM_COVER") == "1")
        {
            string example = Sample("switch", "Animal_Well_[0100123456789000][v1.0.0].nsp");
            await JS("settings('Library');document.querySelector('[data-a=rom-start]').click()");
            await Until("document.querySelector('[data-a=rom-preview]')");
            await JS("document.querySelector('[data-a=rom-rename]').click();document.querySelector('[data-a=rom-preview]').click()");
            await Until("document.querySelector('[data-a=rom-confirm]')");
            await JS("document.querySelector('[data-a=rom-confirm]').click();document.querySelector('[data-a=rom-apply]').click()");
            await Until("document.querySelector('[data-a=rom-done]')");
            var additional = lib.games.Values.Single(x => x.originalRom == Path.GetFileName(example));
            Expect(additional.platform == "Switch" && additional.name == "Animal Well (v1.0.0)", "Switch release metadata retained in the local display title");
            await JS("document.querySelector('[data-a=rom-done]').click()");
            await Batch();
            var meta = Profiles.Get(Profiles.Read(), player)["meta"]?[additional.id];
            Expect(meta?.S("coverSource") == "Steam" && File.Exists(Path.Combine(assets, Path.GetFileName(meta.S("art")))),
              "Steam fallback saved the matching cover for the versioned Switch sample");
        }
    }
}
