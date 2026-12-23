using System.Net.Http;

static partial class EmulatorChecks
{
    static async Task CheckArchives(Builds packages)
    {
        byte[] exe = File.ReadAllBytes(Environment.ProcessPath!);
        string Digest(byte[] bytes) => Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(bytes));
        byte[] Archive(string member)
        {
            using var memory = new MemoryStream();
            using (var zip = new System.IO.Compression.ZipArchive(memory, System.IO.Compression.ZipArchiveMode.Create, true))
            {
                using (var stream = zip.CreateEntry(member).Open()) stream.Write(exe);
                using (var sibling = zip.CreateEntry("fixture-resource.txt").Open()) sibling.WriteByte(1);
            }
            return memory.ToArray();
        }
        var data = Archive("Dolphin-x64/Dolphin.exe");
        var portable = Archive("pcsx2-qt.exe");
        var ps2 = packages.portable["PCSX2"] with { size = portable.Length, sha256 = Digest(portable), exe = Digest(exe) };
        var mock = packages with { dolphin = new(data.Length, Digest(data), Digest(exe)), portable = new() { { "PCSX2", ps2 } } };
        using var client = new HttpClient(new Reply(url => new MemoryStream(url.Host == "github.com" ? portable : data)));
        var offer = new InstallPlan("GameCube", "Dolphin", null, false, false);
        var original = EmulatorInstall.App(true);
        Directory.CreateDirectory(Path.GetDirectoryName(original)!);
        File.WriteAllText(original, "damaged");
        var untouched = Path.Combine(Path.GetDirectoryName(original)!, "custom.ini");
        File.WriteAllText(untouched, "keep");
        var repaired = await EmulatorInstall.Install(offer, mock, default, _ => { }, client, Guid.NewGuid());
        Check(repaired.exe != original && Library.Available(repaired) && EmulatorInstall.Matches(repaired.exe, Digest(exe)) &&
            File.ReadAllText(untouched) == "keep" && File.ReadAllText(original) == "damaged", "Windows tar extracts verified replacement beside damaged install");
        var update = new InstallPlan("PlayStation 2", "PCSX2", null, false, false, ps2.sha256);
        var installed = await EmulatorInstall.Install(update, mock, default, _ => { }, client, Guid.NewGuid());
        Check(Library.Available(installed) && File.Exists(Path.Combine(Path.GetDirectoryName(installed.exe)!, "fixture-resource.txt")) &&
            installed.args.Contains("-batch"), "portable copy keeps sibling resources and catalog arguments");
        using var cancel = new CancellationTokenSource();
        var location = Guid.NewGuid();
        try
        {
            await EmulatorInstall.Install(update, mock, cancel.Token, _ => cancel.Cancel(), client, location);
            throw new Exception("cancellation ignored");
        }
        catch (OperationCanceledException)
        {
            Check(!Directory.EnumerateDirectories(EmulatorInstall.Root, ".stage-*").Any() &&
                !Directory.EnumerateFiles(Path.Combine(EmulatorInstall.Root, "Build-" + location.ToString("N")), "*.exe", SearchOption.AllDirectories).Any(),
                "cancelled archive has no executable or staging folder");
        }
    }

    static async Task CheckCare(Setup settings, Builds packages)
    {
        var file = Path.Combine(Env.Root, "ui", "emulators.json");
        var catalog = JsonSerializer.Deserialize<Catalog>(File.ReadAllText(file))!;
        var lib = new Library();
        foreach (string name in catalog.recommended.Keys)
            lib.games[name] = new(name, name, name, "sample", "rom", true);
        lib.games["skip"] = new("skip", "offline", "Offline", "sample", "rom", false);
        lib.games["other"] = new("other", "other", "Other", "sample", "rom", true);
        var all = lib.PlanEmulators(new(), "", default);
        Check(all.items.Count == 55 && all.manual.SequenceEqual(["Other"]) &&
            all.items.Select(i => i.component).Distinct().Count() == 36 &&
            all.bytes == packages.retroarch.size + packages.bundle.size + packages.dolphin.size +
                packages.portable.Values.Sum(a => a.size), "55 systems share 36 components and 13 downloads");
        Check(all.Key("a", false) != all.Key("b", false) && all.Key("a", true) != all.Key("a", false),
            "separate draft and player approval");
        Check(all.Excluding(new JsonArray("Wii")).items.Count == 54, "review can omit an individual system");
        try { all.Excluding(new JsonArray("unexpected")); throw new Exception("unknown skip accepted"); }
        catch (IOException) { Check(true, "unexpected selection rejected"); }
        int count = 0;
        string dummy = Environment.ProcessPath!;
        var selected = await Library.PrepareEmulators(all, default, _ => { }, (offer, copy) =>
        {
            count++;
            string exe = packages.portable.TryGetValue(offer.component, out var app) ? Path.GetFileName(app.member) :
                offer.Dolphin ? "Dolphin.exe" : "retroarch.exe";
            var path = Env.PathOf(exe);
            if (!File.Exists(path)) File.Copy(dummy, path);
            if (exe == "retroarch.exe")
            {
                string core = Env.PathOf(offer.component + "_libretro.dll");
                File.Copy(typeof(JsonSerializer).Assembly.Location, core);
                return Task.FromResult(new Player(path, "-L \"" + core + "\" \"{rom}\""));
            }
            return Task.FromResult(new Player(path, Library.InstallRule(offer.component, offer.system, path).args));
        });
        Check(count == 36 && selected.Count == 55 && selected.All(x => Library.DefaultPlayer(x.Key, x.Value) == x.Value),
            "every recommended Windows command and core round trips through reset");
        Check(selected["Dreamcast"] != selected["Sega NAOMI"] && selected["Wii"] == selected["GameCube"],
            "Flycast and flycast stay distinct, Dolphin shared");
        Check(selected.Count(k => EmulatorControls.Supports(k.Key, k.Value)) == 46, "controller support matches 46 systems");
        settings.overrides["NES"] = selected["NES"];
        var missing = lib.PlanEmulators(settings, "", default);
        Check(missing.items.Count == 53 && !missing.items.Any(x => x.system is "Game Boy" or "NES"),
            "skip existing selections, overrides and offline files");
        using var cancel = new CancellationTokenSource();
        try
        {
            await Library.PrepareEmulators(all, cancel.Token, _ => { }, (offer, copy) =>
            {
                cancel.Cancel(); return Task.FromResult(selected[offer.system]);
            });
            throw new Exception("cancel ignored");
        }
        catch (OperationCanceledException) { Check(settings.players.Count == 1, "cancel leaves choices untouched"); }
        count = 0;
        try
        {
            await Library.PrepareEmulators(all, default, _ => { }, (offer, copy) =>
                ++count == 2 ? throw new IOException("simulated outage") : Task.FromResult(selected[offer.system]));
            throw new Exception("partial failure accepted");
        }
        catch (IOException e) when (e.Message == "simulated outage")
        { Check(count == 2 && settings.players.Count == 1, "no partial choice after an interrupted batch"); }
        var current = new Setup { players = selected };
        var repair = lib.PlanEmulators(current, "GameCube", default);
        await Library.PrepareEmulators(repair, default, _ => { }, (offer, copy) =>
        {
            Check(copy != null && offer.Dolphin && offer.reuse == null, "repair uses a clean directory");
            return Task.FromResult(selected[offer.system]);
        });
        var ra = selected["Game Boy"];
        var old = new Player(ra.exe, "--verbose -L \"C:\\Old\\gambatte_libretro.dll\" \"{rom}\"");
        Check(Library.UpdatedPlayer(old, ra).args == "--verbose " + ra.args, "update changes the core location and preserves custom switches");
        var map = EmulatorControls.Retro(ra, 2);
        Check(map.Contains("input_player1_joypad_index = \"2\"") && map.Contains("input_player1_b_btn = \"0\"") &&
            map.Contains("input_player1_l_y_plus_axis = \"-1\"") && map.Contains("input_player1_up_btn = \"h0up\"") &&
            EmulatorControls.Retro(ra, -1).Length == 0, "XInput position mapping, D-pad, single slot only");
        var config = Env.PathOf("retroarch.cfg");
        foreach (string option in new[] { "input_joypad_driver = \"sdl2\"", "input_player1_b_btn = \"7\"", "#include custom.cfg" })
        {
            File.WriteAllText(config, option);
            Check(EmulatorControls.Retro(ra, 0).Length == 0 && File.ReadAllText(config) == option, "preserve " + option);
        }
        var gc = Env.PathOf(@"Home\Config\GCPadNew.ini");
        var wii = Env.PathOf(@"Home\Config\WiimoteNew.ini");
        EmulatorControls.SeedDolphin(Env.PathOf("Home"), "GameCube", 1);
        EmulatorControls.SeedDolphin(Env.PathOf("Home"), "Wii", 0);
        Check(File.ReadAllText(gc).Contains("XInput/1/Gamepad") && File.ReadAllText(wii).Contains("Nunchuk/Stick/Up"),
            "Dolphin GameCube and Wii have distinct layouts");
        File.WriteAllText(gc, "custom");
        EmulatorControls.SeedDolphin(Env.PathOf("Home"), "GameCube", 0);
        Check(File.ReadAllText(gc) == "custom", "never overwrite existing Dolphin controls");
        var game = lib.games["PSP"];
        current.controllerPresets["PSP"] = true;
        var store = new ResumeStore(Env.Data);
        var a = store.Arguments("a", game, current, false, false);
        var b = store.Arguments("b", game, current, false, false);
        Check(a != b && a.Contains("--controlconfig=") && EmulatorControls.Psp(Env.Data, "b", "--controlconfig=custom") == "",
            "PPSSPP player isolation and custom arguments");
        current.overrides["PSP"] = selected["PSP"];
        Check(!store.Arguments("a", game, current, false, false).Contains("controlconfig"), "game overrides keep their controls");
    }
}
partial class Hub
{
    async Task CheckEmulatorCare()
    {
        if (!Env.Test || !Trial.Private(Environment.GetEnvironmentVariable("VIBE_PAIR_CHILD")!))
            throw new Exception("Private test required");
        static JsonNode Args(object value) => JsonSerializer.SerializeToNode(value)!;
        const string profile = "first", sys = "GameCube";
        var folder = Directory.CreateDirectory(Env.PathOf(@"Storage\Emulation\roms\gc")).FullName;
        var roms = Path.GetDirectoryName(folder)!;
        var storage = Env.PathOf("Storage");
        File.WriteAllBytes(Path.Combine(folder, "Sample.rvz"), []);
        var settings = Env.PathOf("settings.json");
        File.WriteAllText(settings, JsonSerializer.Serialize(new { storagePath = storage }));
        var original = File.ReadAllBytes(settings);
        var linked = new Setup { esHome = "old", esde = false };
        Expect(EmuDeck.Suggest(Env.Data) == roms && EmuDeck.Resolve(storage) == roms && EmuDeck.Resolve(Path.GetDirectoryName(roms)!) == roms,
            "EmuDeck settings, storage and directory resolve to the ROMs folder");
        Expect(EmuDeck.Add(linked, storage) && !EmuDeck.Add(linked, roms) && linked.sources.Count == 1 &&
            !linked.esde && linked.esHome == "old" && File.ReadAllBytes(settings).SequenceEqual(original), "repeat import preserves ES-DE and EmuDeck settings");
        var scan = new Library(); scan.Scan(linked);
        Expect(scan.games.Values.Single().platform == sys, "EmuDeck GC alias scanned");
        File.WriteAllText(settings, "{");
        Expect(EmuDeck.Suggest(Env.Data) == "", "invalid settings fall back to browse");
        try { EmuDeck.Add(linked, Env.PathOf("absent")); throw new Exception("missing folder accepted"); }
        catch (IOException) { Expect(linked.sources.Count == 1, "missing EmuDeck folder leaves other links intact"); }
        var exe = Env.PathOf("Dolphin.exe");
        File.Copy(Environment.ProcessPath!, exe);
        var custom = new Player(exe, "-b -e \"{rom}\" -custom");
        var game = scan.games.Values.Single();
        linked.players.Add(sys, custom);
        linked.overrides.Add(game.id, custom);
        linked.setupVersion = 1;
        Env.Save("sources.json", linked);
        Env.Save("profiles.json", new { current = Guid.Empty.ToString(), players = new[] { new { id = profile, name = "One" }, new { id = "second", name = "Two" } } });
        await Request("init", Args(new { }));
        await Request("enterProfile", Args(new { player = profile }));
        async Task<JsonNode> Care(string cmd, string key = "", string system = sys, bool wizard = false) =>
            Args((await Request("emulatorCare", Args(new { cmd, profile, key, system, wizard })))!);
        var review = await Care("review");
        string key = review.S("key");
        Expect(review["plan"]!.B("available") && review["plan"]!.B("supported"), "native review sees installed emulator");
        try { await Care("repair", "stale"); throw new Exception("stale repair accepted"); }
        catch (IOException) { Expect(emulatorJob == null && !working && cfg.players[sys] == custom, "stale request rejected before download"); }
        await Care("reset", key);
        Expect(cfg.players[sys].args == "-b -e \"{rom}\"" && cfg.controllerPresets[sys] && cfg.overrides[game.id] == custom,
            "reset changes only owner defaults, retaining game override");
        Expect(SetupFor("second").players[sys] == custom && !SetupFor("second").controllerPresets.ContainsKey(sys),
            "second player keeps their launch settings");
        var before = File.ReadAllBytes(Env.PathOf(Preferences));
        Directory.CreateDirectory(Env.PathOf(Preferences) + ".tmp");
        try { await Care("controls", (await Care("review")).S("key")); throw new Exception("write unexpectedly succeeded"); }
        catch (UnauthorizedAccessException)
        {
            Expect(cfg.controllerPresets[sys] && File.ReadAllBytes(Env.PathOf(Preferences)).SequenceEqual(before),
            "failed preference write preserves memory and disk");
        }
        Directory.Delete(Env.PathOf(Preferences) + ".tmp");
        await Care("controls", (await Care("review")).S("key"));
        Expect(!cfg.controllerPresets[sys], "toggle saved");
        await Care("undo", (await Care("review")).S("key"));
        Expect(cfg.players[sys] == custom && !cfg.controllerPresets[sys] && cfg.previousEmulators.Count == 0, "restore previous launch settings");
        Directory.CreateDirectory(EmuDeck.SettingsFolder);
        var extra = Directory.CreateDirectory(Env.PathOf(@"OtherStorage\Emulation\roms")).FullName;
        File.WriteAllText(Path.Combine(EmuDeck.SettingsFolder, "settings.json"),
            JsonSerializer.Serialize(new { storagePath = Env.PathOf("OtherStorage") }));
        var setup = Args((await Request("setup", Args(new { cmd = "start", profile })))!);
        Expect(setup.S("deck") == extra, "setup resolves the current EmuDeck location");
        await MustReject("setup", Args(new { cmd = "deck", profile, expected = roms }), "refuse stale storage path");
        await Request("setup", Args(new { cmd = "deck", profile, expected = extra }));
        Expect(draft!.sources.Count == 2 && cfg.sources.Count == 1 && !draft.esde, "import is staged until Finish");
        await Request("setup", Args(new { cmd = "review", profile }));
        var plan = await Care("review", system: "", wizard: true);
        Expect(plan["plan"]!["items"]!.AsArray().Count == 0, "wizard skips configured games");
        draft.controllerPresets[sys] = true;
        Directory.CreateDirectory(Env.PathOf("sources.json.tmp"));
        try { await Request("setup", Args(new { cmd = "finish", profile })); throw new Exception("broken shared write accepted"); }
        catch (UnauthorizedAccessException)
        {
            Expect(!SetupFor(profile).controllerPresets[sys] && ReadSources().sources.Count == 1,
            "failed Finish restores the saved profile and previous source list");
        }
        Directory.Delete(Env.PathOf("sources.json.tmp"));
        await Request("setup", Args(new { cmd = "cancel", profile }));
        Expect(cfg.sources.Count == 1 && draft == null, "cancel discards linked folder and choices");
        await Request("leaveProfile", Args(new { profile }));
        await Request("enterProfile", Args(new { player = "second" }));
        try { await Care("review"); throw new Exception("old profile accepted"); }
        catch (IOException) { Expect(currentPlayer == "second" && cfg.players[sys] == custom, "real profile switch rejects old requests"); }
    }
}
