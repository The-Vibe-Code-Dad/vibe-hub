using System.IO.Compression;

static class ScanReviewTests
{
    public static void Run()
    {
        var root = Directory.CreateDirectory(Env.PathOf("review-" + Guid.NewGuid().ToString("N"))).FullName;
        File.WriteAllText(Path.Combine(root, ".vibehubignore"), "");
        string Sample(string relative, string content = "test")
        {
            var path = Path.GetFullPath(relative, root);
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            File.WriteAllText(path, content);
            return path;
        }
        string Archive(string relative, params string[] members)
        {
            string path = Sample(relative);
            using var archive = new ZipArchive(File.Create(path), ZipArchiveMode.Create);
            foreach (string name in members)
            {
                using var entry = archive.CreateEntry(name).Open();
                if (name == "cart.md") { entry.Write(new byte[256]); entry.Write("SEGA"u8); }
                else entry.Write("fixture"u8);
            }
            return path;
        }
        var drive = Path.Combine(root, "drive");
        var es = Path.Combine(root, "frontend");
        Sample("frontend/settings/es_settings.xml", "<config/>");
        var esSetup = new Setup { esde = true, esHome = es, esRoms = drive };
        var games = new Dictionary<string, string>
        {
            [Sample("drive/Sega gen/sub/First.GEN")] = "Genesis",
            [Sample("drive/megadrivejp/Second.gen")] = "Genesis",
            [Sample("drive/megacdjp/Disc.chd")] = "Sega CD",
            [Sample("drive/sega32xna/Cart.32x")] = "32X",
            [Sample("drive/nds/Test.nds")] = "Nintendo DS",
            [Sample("drive/snesna/Cart.sfc")] = "SNES",
            [Sample("drive/atari800/Example.atr")] = "Atari 800",
            [Archive("drive/famicom/Game.zip", "Cart.nes")] = "NES",
            [Sample("drive/Switch 2/Test.nup", "NUP\u0001" + new string('x', 124))] = "Switch 2",
            [Sample("drive/PSP/Portable.iso")] = "PSP",
            [Sample("drive/PS1/Original.cue")] = "PlayStation",
            [Archive("drive/PS Vita/Game.vpk", "eboot.bin", "sce_sys/param.sfo")] = "PS Vita",
            [Archive("drive/psvita/Other.zip", "Folder/EBOOT.BIN", "Folder/sce_sys/param.sfo")] = "PS Vita",
            [Sample("drive/Vita/Vita.pkg")] = "PS Vita",
            [Sample("drive/PS Vita/Game/EBOOT.BIN")] = "PS Vita",
            [Sample("drive/PS2/Test.iso")] = "PlayStation 2",
            [Sample("drive/PS3/Test/PS3_GAME/USRDIR/EBOOT.BIN")] = "PlayStation 3",
            [Sample("drive/PS3/Disc.iso")] = "PlayStation 3",
            [Sample("drive/PS4/Folder/eboot.bin")] = "PlayStation 4",
            [Sample("drive/PS5/Package.pkg")] = "PlayStation 5",
            [Sample("drive/Original Xbox/Disc.xiso")] = "Xbox",
            [Sample("drive/Xbox 360/Game/default.xex")] = "Xbox 360",
            [Sample("drive/Xbox One/Package.xvc")] = "Xbox One"
        };
        Sample("drive/PS1/Original.bin");
        Sample("drive/PS Vita/Game/sce_sys/param.sfo");
        Sample("drive/PS Vita/PCData.vpk");
        Archive("drive/PS Vita/Mixed.zip", "One/eboot.bin", "Two/sce_sys/param.sfo");
        Archive("drive/PS Vita/Setup.zip", "setup.exe", "eboot.bin", "sce_sys/param.sfo");
        Sample("drive/PS5/random.bin");
        Sample("drive/Xbox One/setup.exe");
        Sample("drive/Switch 2/Bad.nup");
        Sample("drive/Sega gen/Notes.md", new string('x', 65536));
        Sample("drive/Sega gen/Bad.7z");
        Sample("drive/Sega gen/Other.nes");
        Archive("drive/Sega gen/Wrong.zip", "Game.gba");
        Sample("drive/nds/Save.sav");
        Sample("drive/nds/Utility.exe");
        Sample("drive/gb/.vibehubignore");
        Sample("drive/gb/Skipped.gb");
        void CheckDrive()
        {
            var result = new Library();
            result.Scan(esSetup);
            if (result.games.Count != games.Count || result.review.Count != 0 || result.warnings.Count != 0 ||
                games.Any(pair => result.games.GetValueOrDefault(Library.Id(pair.Key))?.platform != pair.Value))
                throw new Exception("Check system folder scan: " + string.Join(", ", result.games.Values.Select(g => g.name + " " + g.platform)) + string.Join(",", result.warnings));
            if (esSetup.esde && esSetup.sources.Count > 0 && !result.games.Values.Any(g => g.name == "From list"))
                throw new Exception("Lost ES-DE title.");
        }
        CheckDrive();
        Sample("frontend/gamelists/nds/gamelist.xml", "<gameList><game><path>./Test.nds</path><name>From list</name></game></gameList>");
        esSetup.sources.Add(new(drive));
        foreach (var ext in new[] { "gen", "md" })
        {
            var loose = Sample("drive/loose/Cart." + ext);
            using var stream = File.Create(loose);
            stream.SetLength(32768);
            stream.Position = 256;
            stream.Write("SEGA"u8);
            games.Add(loose, "Genesis");
        }
        CheckDrive();
        esSetup.esde = false;
        CheckDrive();
        Sample("drive/.vibehubignore");
        Sample("frontend/.vibehubignore");
        var folderCases = new Dictionary<string, string>();
        foreach (var (system, rule) in Library.RomFolders)
        {
            foreach (var alias in rule.folders)
            {
                var prefix = $"layout/{alias}/nested/";
                Sample(prefix + "Utility.exe");
                Archive(prefix + "Manual.zip", "readme.txt");
                if (rule.formats.Length == 0) continue;
                var format = rule.formats.FirstOrDefault(x => x is not ("zip" or "7z" or "bin" or "md" or "cso"))
                    ?? (rule.formats.Contains("bin") ? "bin" : "zip");
                var path = format == "zip" ? Archive(prefix + "Board.zip", "chip.01", "chip.02") :
                    Sample(prefix + "Example." + format, format == "nup" ? "NUP\u0001" + new string('x', 124) : "fixture");
                folderCases.Add(path, system);
            }
        }
        var layout = new Library();
        layout.Scan(new Setup { sources = [new(Path.Combine(root, "layout"))] });
        foreach (var (path, expected) in folderCases)
            if (layout.games.GetValueOrDefault(Library.Id(path))?.platform != expected)
                throw new Exception("Missing layout file " + path);
        if (layout.games.Count != folderCases.Count || layout.review.Count != 0) throw new Exception("Non-game became a ROM or review item.");
        Sample("layout/.vibehubignore");
        Console.WriteLine($"PASS {folderCases.Count} ROM folder names, utility folders, downloads and manuals");
        Console.WriteLine("PASS ROM layout, regional folders, system-specific formats, loose cartridges and ES-DE without lists");
        var unrelated = Archive("manual.zip", "README.md", "notes.txt", "backup.zip");
        Archive("setup.zip", "setup.exe", "game.dll");
        Archive("switch/utility.zip", "contents/exefs.nsp", "config.json");
        Archive("n64/update.zip", "setup.exe");
        Archive("roms/mixed.zip", "a.nes", "b.gba");
        Archive("empty.zip");
        Sample("invalid.zip");
        Sample("switch/accessories.7z");
        Sample("roms/unrelated.rar");
        Sample("roms/installer.7z");
        File.Copy(Environment.ProcessPath!, Sample("tools/retroarch.exe"), true);
        Sample("tools/mgba.exe");
        var program = Sample("tools/other.exe");
        Sample("shaders/overlay.cso", "DXBC");
        using (var cache = File.Create(Sample("cache/data.bin"))) cache.SetLength(100000001);
        var keep = new Dictionary<string, string>
        {
            [Archive("cart.ZIP", "nested/One.Z64", "README.md")] = "Nintendo 64",
            [Archive("portable.zip", "nested/One.gba")] = "Game Boy Advance",
            [Archive("classic.zip", "cart.md")] = "Genesis",
            [Archive("megadrive/two.zip", "two.gen")] = "Genesis",
            [Archive("mame/board.zip", "chip.01", "sound.02")] = "Arcade",
            [Sample("psp/game.cso", "CISO")] = "PSP",
            [Sample("switch/Title.nsp")] = "Switch"
        };
        var uncertain = Sample("Unidentified.iso");
        var setup = new Setup { sources = [new(root)] };
        var scan = new Library();
        scan.Scan(setup);
        if (scan.warnings.Count != 0) throw new Exception(string.Join(", ", scan.warnings));
        if (!scan.review.Values.SequenceEqual([uncertain]))
            throw new Exception("Unexpected review list: " + string.Join(", ", scan.review.Values.Select(Path.GetFileName)));
        foreach (var (path, platform) in keep)
        {
            var actual = scan.games.GetValueOrDefault(Library.Id(path))?.platform;
            if (actual != platform) throw new Exception($"{Path.GetFileName(path)} expected {platform}, got {actual ?? "no match"}.");
        }
        if (scan.games.Count != keep.Count || scan.counts[root] != keep.Count)
            throw new Exception("Unexpected entries: " + string.Join(", ", scan.games.Values.Select(g => g.name)));
        scan.FindPrograms(setup);
        if (scan.detected.Single().title != "RetroArch") throw new Exception("Emulator discovery changed.");
        setup.manual.AddRange([unrelated, program]);
        var manual = new Library();
        manual.Scan(setup);
        if (!manual.review.ContainsKey(Library.Id(unrelated)) || manual.games[Library.Id(program)].kind != "pc")
            throw new Exception("Explicit file selection must survive overlap with a drive scan.");
        setup.labels[Library.Id(unrelated)] = "Arcade";
        var labelled = new Library();
        labelled.Scan(setup);
        if (labelled.games[Library.Id(unrelated)].platform != "Arcade" || labelled.review.Count != 1)
            throw new Exception("Explicit platform did not survive a rescan.");
        var cancelled = new Library { cancellation = new CancellationToken(true) };
        try { cancelled.Scan(setup); throw new Exception("Scan did not cancel."); }
        catch (OperationCanceledException) { }
        Console.WriteLine("PASS scan filtering, compressed ROMs, disc review, manual overrides, emulator discovery and cancellation");
    }
}
