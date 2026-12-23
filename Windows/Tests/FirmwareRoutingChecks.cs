using System.Security.Cryptography;
static partial class FirmwareLibrary
{
    internal static int CheckRouting()
    {
        if (!Env.Test || Directory.EnumerateFileSystemEntries(Env.Data).Any()) return 2;
        void Check(bool ok, string message)
        {
            if (!ok) throw new Exception(message);
            Console.WriteLine("PASS " + message);
        }
        string root = Directory.CreateDirectory(Env.PathOf("ROMs")).FullName;
        Check(Root([root]) == root, "Use the linked ROMs folder");
        try { Root([]); throw new Exception("empty root accepted"); }
        catch (IOException ex) { Check(ex.Message.Contains("Settings → Library"), "Missing folder directs the player to Library"); }
        var scan = Scan(root, true, false);
        Check(scan.rows.Count == 30 && scan.complete, "Hub creates the shared catalogue in a disposable library");
        var ps2 = Path.Combine(scan.path, "PS2", "example.bin");
        using (var output = File.Create(ps2)) output.SetLength(4194304);
        var home = new Home("PCSX2", Env.PathOf(@"PCSX2\bios"));
        Target[] Pending() => Placements(Scan(root, false, false), home).ToArray();
        var offer = Pending().Single();
        bool PlaceFile(string id)
        {
            try { return PlaceChoice(root, Pending(), id).GetAwaiter().GetResult(); }
            catch (IOException) { return false; }
        }
        Check(!PlaceFile("../test") && !Directory.Exists(home.directory), "An invented destination is rejected");
        File.SetLastWriteTimeUtc(ps2, DateTime.UtcNow.AddMinutes(-2));
        Check(!PlaceFile(offer.id), "A stale confirmation cannot copy a changed file");
        var current = Pending().Single();
        Check(PlaceFile(current.id) && File.Exists(ps2) && new FileInfo(Path.Combine(home.directory, current.name)).Length == 4194304,
            "Confirmed PS2 copy reaches the BIOS directory and keeps its source");
        Check(!PlaceFile(current.id) && Pending().Single().status == "Already present", "Repeat copy never replaces a file");
        Check(!Supports("Ryujinx", "Switch", Requirement("Switch", 0)) && Supports("Ryujinx", "Switch", Requirement("Switch", 1)) &&
              !Supports("RetroArch", "Switch", Requirement("Switch", 1)) && !Supports("RPCS3", "PS3", Requirement("PS3", 0)),
            "System installers and private key destinations remain separate");
        var ini = Path.Combine(Env.Data, "PCSX2", "inis", "PCSX2.ini");
        Directory.CreateDirectory(Path.GetDirectoryName(ini)!);
        File.WriteAllText(ini, "[Folders]\nBios = elsewhere");
        File.WriteAllText(Env.PathOf(@"PCSX2\portable.ini"), "");
        Check(Profile(new("PCSX2", Env.PathOf(@"PCSX2\pcsx2-qt.exe"), true)) == null, "Custom BIOS directory stays manual");

        var folder = Catalog.Single(s => s.folder == "Game Boy Advance");
        var original = folder.files[0];
        var bios = Path.Combine(scan.path, folder.folder, original.names);
        byte[] synthetic = RandomNumberGenerator.GetBytes(128);
        File.WriteAllBytes(bios, synthetic);
        var ra = Directory.CreateDirectory(Env.PathOf("RetroArch")).FullName;
        var system = Directory.CreateDirectory(Path.Combine(ra, "system")).FullName;
        var config = Path.Combine(ra, "retroarch.cfg");
        File.WriteAllText(config, "system_directory = \":\\system\"\n");
        var game = new Title("test", "Test", folder.folder, Path.Combine(root, "example.gba"), "rom", true);
        var player = new Player(Path.Combine(ra, "retroarch.exe"), "-L \"" + Path.Combine(ra, "mgba_libretro.dll") + "\" \"{rom}\"");
        var setup = new Setup { sources = [new(root)] };
        setup.players[game.platform] = player;
        Check(RetroLaunch(game, setup).Length == 0, "Invalid BIOS does not redirect the core");
        try
        {
            // This replacement exists only inside the synthetic test process.
            folder.files[0] = original with { digest = Convert.ToHexString(SHA256.HashData(synthetic)) };
            checkedFiles.Clear();
            var store = new ResumeStore(Env.Data);
            string Config(string owner)
            {
                store.Arguments(owner, game, setup, false, true, upscale: false);
                return File.ReadAllText(Path.Combine(store.Slot(owner, game), "vibe.cfg"));
            }
            var one = Config("one"); var two = Config("two");
            Check(one.Contains(Path.GetDirectoryName(bios)!.Replace('\\', '/')) && two.Contains("system_directory") &&
                !two.Contains(store.Slot("one", game).Replace('\\', '/')) && one != two, "Two players share the launch BIOS path with separate state folders");
            File.WriteAllText(Path.Combine(system, original.names), "existing");
            Check(!Config("one").Contains("system_directory"), "A native BIOS takes precedence and old overrides are cleared");
            File.WriteAllText(config, "system_directory = \"D:/custom\"");
            Check(Library.RetroSystem(player.exe) == null, "Custom RetroArch folder keeps priority");
            setup.sources.Clear();
            File.WriteAllText(config, "system_directory = \":\\system\"");
            Check(RetroLaunch(game, setup).Length == 0, "No linked library leaves default launch alone");
        }
        finally { folder.files[0] = original; }
        return 0;
    }
}
