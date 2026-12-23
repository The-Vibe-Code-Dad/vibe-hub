static class FirmwareChecks
{
    public static void Run()
    {
        if (!Env.Test) throw new InvalidOperationException("Lab only");
        string root = Directory.CreateDirectory(Env.PathOf("ROMs")).FullName;
        var path = Path.Combine(root, "Firmware");
        static void Reject(Action action)
        {
            try { action(); }
            catch (IOException) { return; }
            throw new Exception("Unexpected firmware folder access");
        }
        Reject(() => FirmwareLibrary.Root([]));
        Reject(() => FirmwareLibrary.Root([Env.Data]));
        if (FirmwareLibrary.Root([Env.Data, root]) != root) throw new Exception("Wrong library");
        FirmwareLibrary.Scan(root, false, false);
        if (Directory.Exists(path)) throw new Exception("Read-only scan created a folder");
        Reject(() => FirmwareLibrary.Request("open", "../", [root]));
        File.WriteAllText(path, "fixture");
        Reject(() => FirmwareLibrary.Scan(root, true, false));
        File.Move(path, path + ".txt");
        FirmwareLibrary.Scan(root, true, false);
        if (!File.Exists(Path.Combine(path, ".vibehubignore"))) throw new Exception("Missing scan exclusion");
        if (File.ReadAllText(path + ".txt") != "fixture") throw new Exception("Unrelated file modified");
        Console.WriteLine("PASS firmware discovery, missing folder, rejected path, file conflict and explicit setup");
    }
}
