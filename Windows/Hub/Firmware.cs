static partial class FirmwareLibrary
{
    internal static string Root(string[] sources)
    {
        var root = sources.FirstOrDefault(s => Locations.Same.Equals(Path.GetFileName(Path.TrimEndingDirectorySeparator(s)), "ROMs"));
        if (string.IsNullOrWhiteSpace(root)) throw new IOException("Link your ROMs folder in Settings → Library → Setup.");
        try { return Library.RomRoot(root); }
        catch (IOException) { throw new IOException($"Reconnect the ROM drive and check that {root} is available."); }
    }

    internal static Inventory Scan(string root, bool create, bool profiles) => Inspect(Library.RomRoot(root), create, profiles);

    public static object Request(string cmd, string folder, string[] sources, Detected[]? programs = null)
    {
        var root = Root(sources);
        if (cmd is "scan" or "setup")
        {
            var scan = Scan(root, cmd == "setup", true);
            return new { scan.path, scan.complete, scan.rows, targets = Targets(scan, programs ?? []).ToArray() };
        }
        if (cmd != "open") throw new IOException("Choose a console folder.");
        var path = DirectoryFor(root, folder);
        Process.Start(new ProcessStartInfo(path) { UseShellExecute = true });
        return true;
    }
}
