using System.Net.Http;
using System.Net;
static partial class EmulatorChecks
{
    static void Check(bool ok, string label) { if (!ok) throw new Exception(label); Console.WriteLine("PASS " + label); }
    sealed class Reply(Func<Uri, Stream> open) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken token)
        {
            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK) { Content = new StreamContent(open(request.RequestUri!)) });
        }
    }
    // Use an empty VIBE_TEST_DATA directory. Optionally pass a private directory of the three original archives.
    public static async Task<int> Run(string[] args)
    {
        if (!Env.Test || Directory.Exists(EmulatorInstall.Root)) throw new Exception("Choose a fresh lab.");
        var cfg = new Setup();
        var lib = new Library();
        lib.Recommend(cfg);
        var builds = JsonSerializer.Deserialize<Catalog>(File.ReadAllText(Path.Combine(Env.Root, "ui", "emulators.json")))!.packages;
        var gb = lib.offers["Game Boy"];
        var dolphin = lib.offers["Wii"];
        Check(gb.reuse == null && gb.component == "gambatte" && dolphin.Dolphin && lib.offers.Count == 55 && cfg.players.Count == 0, "clean system");
        try { await lib.Install("NES", gb.Key, default, _ => { }); throw new Exception("stale offer accepted"); } catch (IOException) { }
        using var bad = new HttpClient(new Reply(_ => new MemoryStream([1, 2, 3])));
        try { await EmulatorInstall.Install(gb, builds, default, _ => { }, bad); throw new Exception("bad size accepted"); } catch (IOException) { }
        try { await EmulatorInstall.Fetch(bad, "https://example.invalid/test", new(3, new string('0', 64)), Env.PathOf("bad"), default, _ => { }); throw new Exception("hash accepted"); } catch (IOException e) when (e.Message.Contains("SHA-256")) { }
        Check(!Directory.EnumerateDirectories(EmulatorInstall.Root, ".stage-*").Any() && cfg.players.Count == 0, "invalid size, hash, stale key and cleanup");
        var folder = Directory.CreateDirectory(Env.PathOf("External Player")).FullName;
        string exe = Path.Combine(folder, "retroarch.exe");
        File.Copy(Environment.ProcessPath!, exe);
        string settings = Path.Combine(folder, "retroarch.cfg");
        File.WriteAllText(settings, "libretro_directory = \":/custom\"");
        var dll = Path.Combine(Directory.CreateDirectory(Path.Combine(folder, "custom")).FullName, "gambatte_libretro.dll");
        File.Copy(typeof(JsonSerializer).Assembly.Location, dll);
        var existing = new Player(exe, "--custom \"{rom}\"");
        cfg.players["Game Boy"] = existing;
        cfg.overrides["special"] = existing;
        lib.Recommend(cfg);
        Check(!lib.offers.ContainsKey("Game Boy") && lib.suggestions["Game Boy"][0].current && lib.suggestions["Game Boy"].Any(o => o.installed && o.recommended && o.status.Contains("unverified")), "existing local core, current custom choice");
        var nes = lib.offers["NES"];
        Check(nes.reuse == exe && lib.offers["PlayStation 2"].component == "PCSX2" && !lib.offers.ContainsKey("PlayStation 5"), "compatible app reuse and manual systems");
        using var cancel = new CancellationTokenSource();
        cancel.Cancel();
        try { await EmulatorInstall.Install(nes, builds, cancel.Token, _ => { }, bad); throw new Exception("cancel ignored"); } catch (OperationCanceledException) { }
        await CheckCare(cfg, builds);
        if (args.Length == 0) { await CheckArchives(builds); return 0; }
        int requests = 0;
        using var client = new HttpClient(new Reply(url =>
        {
            requests++;
            string archive = url.AbsolutePath switch
            {
                "/stable/1.22.2/windows/x86_64/RetroArch.7z" => "windows-RetroArch.7z",
                "/stable/1.22.2/windows/x86_64/RetroArch_cores.7z" => "windows-RetroArch_cores.7z",
                "/releases/2609b/dolphin-2609b-x64.7z" => "dolphin.7z",
                _ => throw new IOException("Unexpected download")
            };
            return File.OpenRead(Path.Combine(args[0], archive));
        }));
        void Report(string message) { if (!message.Contains('%') || message.EndsWith(" 100%")) Console.WriteLine(message); }
        var reused = await EmulatorInstall.Install(nes, builds, default, Report, client);
        Check(reused.exe == exe && Library.Available(reused) && requests == 1 && File.ReadAllBytes(dll).SequenceEqual(File.ReadAllBytes(typeof(JsonSerializer).Assembly.Location)) && File.ReadAllText(settings) == "libretro_directory = \":/custom\"", "core only, preserve local data");
        var installed = await EmulatorInstall.Install(gb, builds, default, Report, client);
        var standalone = await EmulatorInstall.Install(dolphin, builds, default, Report, client);
        var clean = new Library();
        clean.Recommend(new Setup());
        Check(requests == 3 && Library.Available(installed) && Library.Available(standalone) && clean.suggestions["Game Boy Color"][0].player == installed && clean.suggestions["GameCube"][0].player == standalone, "full setup, cached bundle, shared cores, Dolphin");
        Check(clean.suggestions["Game Boy"][0].status.Contains("Supported") && clean.offers["SNES"].cached && cfg.players["Game Boy"] == existing && cfg.overrides["special"] == existing, "support labels, defaults and overrides");
        var store = new ResumeStore(Env.Data);
        var game = new Title("sample", "Sample", "GameCube", Env.PathOf("sample.iso"), "rom", true);
        cfg.players["GameCube"] = standalone;
        var launch = store.Arguments("first", game, cfg, false, true);
        string home = Env.PathOf(Path.Combine("Resume", "Dolphin", Library.Id("first")));
        Check(launch.Contains(home) && launch.Contains("InternalResolution=0") && launch.Contains("BorderlessFullscreen=True") && !store.Arguments("second", game, cfg, false, true).Contains(home), "Dolphin profile separation and upscaling");
        var handheld = game with { id = "demo", platform = "Game Boy", path = Env.PathOf("demo.gb") };
        cfg.players["Game Boy"] = installed;
        string slot = store.Slot("first", handheld);
        Check(store.Arguments("first", handheld, cfg, false, true).Contains(slot) && File.Exists(Path.Combine(slot, "core.id")), "RetroArch profile launch and checkpoint fingerprint");
        return 0;
    }
}
