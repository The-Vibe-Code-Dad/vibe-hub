using System.IO.Compression;

partial class Hub
{
    // Synthetic files only. The PairTest entry point requires an isolated lab.
    internal static int CheckFlow()
    {
        string root = Directory.CreateDirectory(Env.PathOf("flow")).FullName;
        string missing = Path.Combine(root, "offline.iso"), sibling = Path.Combine(root, "online.gb");
        File.WriteAllText(sibling, "test fixture");
        var game = new Title(Library.Id(missing), "Disc", "GameCube", missing, "rom", true, "old");
        var session = new GameSession("one", game, null) { dolphin = true };
        if (!DolphinInUse([session], "one") || DolphinInUse([session], "two") || session.Info().engine != "dolphin")
            throw new Exception("Dolphin identity should be independent of checkpoint mode.");
        session.slot = "managed";
        if (!DolphinInUse([session], "one")) throw new Exception("Managed Dolphin session was not protected.");
        Console.WriteLine("PASS Dolphin directory guard with and without managed checkpoints");
        Env.Save("catalog.json", new Dictionary<string, Title> { { game.id, game } });
        var cfg = new Setup { manual = [missing, sibling] };
        var lib = new Library();
        lib.Scan(cfg);
        lib.Catalogue(cfg);
        if (lib.games[game.id].online || lib.games[game.id].art != "" || !lib.games[Library.Id(sibling)].online ||
           !lib.warnings.Any(w => w.Contains(missing))) throw new Exception("Manual file isolation failed.");
        cfg.manual.Clear();
        lib = new Library();
        lib.Scan(cfg);
        lib.Catalogue(cfg);
        if (lib.games.ContainsKey(game.id)) throw new Exception("Unlinked disc came back.");

        string zip = Path.Combine(root, "player.zip"), key = new string('a', 32) + ".png";
        var player = new JsonObject { ["id"] = "one", ["name"] = "Ada", ["wall"] = "/media/" + key };
        var files = new Dictionary<string, string> { { key, sibling } };
        ExportPlayer(zip, player, files);
        var before = File.ReadAllBytes(zip);
        files[key] = missing;
        try
        {
            ExportPlayer(zip, player, files);
            throw new Exception("Failed export was reported as successful.");
        }
        catch (FileNotFoundException) { }
        if (!before.SequenceEqual(File.ReadAllBytes(zip)) || Directory.GetFiles(root).Length != 2)
            throw new Exception("Failed export changed the existing archive or left a partial file.");
        files[key] = sibling;
        ExportPlayer(zip, player, files);
        using var result = ZipFile.OpenRead(zip);
        if (result.GetEntry("profiles.json") == null || result.GetEntry("Art/" + key) == null)
            throw new Exception("Backup missing entries.");
        Console.WriteLine("PASS offline title, valid sibling, unlink, interrupted export and replacement");
        return 0;
    }
}
