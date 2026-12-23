using System.IO.Compression;

// Persist the intent with the shared sources before the first rename. Recovery
// only reconciles paths on disk. It never retries or undoes a file operation.
record RomMove(string source, string target, string id, string previous, string location, long bytes, long modified,
    bool addFile, string? renameRoot = null, bool keepRegion = true, bool coverNames = false);
record RomIssue(string file, string reason);
record RomPlan(string token, List<RomMove> moves, List<RomIssue> skipped, int sorted);
record RomSelection(string source, string target)
{
    public RomPlan? plan;
    public bool rename { get; set; }
    public bool keepRegion { get; set; } = true;
    public bool coverNames { get; set; }
}

partial class Setup
{
    public Dictionary<string, string> organised { get; set; } = new();
    public Dictionary<string, string> romCoverNames { get; set; } = new();
    public List<RomMove> pendingRomMoves { get; set; } = [];

    public void RecordMove(RomMove move)
    {
        organised.Remove(move.previous);
        if (!Locations.Same.Equals(Path.GetFileName(move.source), Path.GetFileName(move.target)))
            romCoverNames.TryAdd(move.id, Path.GetFileName(move.source));
        if (move.id != move.location) organised[move.location] = move.id;
        bool manualLink = manual.RemoveAll(p => Locations.Same.Equals(p, move.source)) > 0;
        if ((manualLink || move.addFile) && !manual.Contains(move.target, Locations.Same)) manual.Add(move.target);
    }

    public void RecoverRomMoves()
    {
        if (pendingRomMoves.Count == 0) return;
        var pending = pendingRomMoves;
        pendingRomMoves = [];
        foreach (var move in pending)
        {
            try
            {
                if (File.Exists(move.source)) continue;
                var file = new FileInfo(move.target);
                if (!Directory.Exists(Path.GetDirectoryName(move.source)) || !file.Exists)
                {
                    pendingRomMoves.Add(move); // Recheck when both drives are online.
                    continue;
                }
                if (file.Length == move.bytes && file.LastWriteTimeUtc.Ticks == move.modified) RecordMove(move);
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException) { pendingRomMoves.Add(move); }
        }
    }
}

partial class Library
{
    // The scanner accepts many formats in a named system folder. Only a subset
    // identifies a standalone game without relying on its current folder.
    static string? Standalone(string ext) => ext switch
    {
        "wsc" => "WonderSwan Color",
        "agb" => "Game Boy Advance",
        "cgb" => "Game Boy Color",
        "ndd" => "Nintendo 64DD",
        "fds" => "Nintendo Famicom Disk System",
        "gb" or "gbc" or "gba" or "gbx" or "sgb" or "nes" or "unf" or "unif" or
        "smc" or "sfc" or "swc" or "n64" or "z64" or "v64" or "nds" or "dsi" or
        "3ds" or "cia" or "cci" or "3dsx" or "vb" or "gcm" or "wbfs" or "wua" or
        "wud" or "wux" or "nsp" or "nsz" or "xci" or "xcz" or "xiso" or
        "gen" or "smd" or "smdx" or "32x" or "sms" or "gg" or "a26" or "a52" or
        "a78" or "j64" or "jag" or "lnx" or "ngp" or "ngpc" or "pce" or "sgx" or
        "ws" or "wsx" => formats.GetValueOrDefault(ext),
        _ => null
    };

    static string? OrganiserSystem(string path)
    {
        string ext = Ext(path);
        if (Path.GetFileName(path).Equals("exefs.nsp", StringComparison.OrdinalIgnoreCase)) return null;
        if (ext == "iso") return IdentifyDisc(path);
        if (ext == "cso") return CompressedDisc(path) ? "PSP" : null;
        if (ext == "md")
        {
            using var stream = File.OpenRead(path);
            return stream.Length >= 32768 && GenesisHeader(stream) ? "Genesis" : null;
        }
        if (ext != "zip") return Standalone(ext);
        // Never unpack. Keep mixed archives, installers and sets for review.
        using var archive = ZipFile.OpenRead(path);
        var entries = archive.Entries.Where(e => e.Name != "").Take(2).ToArray();
        if (entries.Length != 1 || entries[0].Length == 0) return null;
        var inner = Ext(entries[0].Name);
        var key = Standalone(inner);
        return key != null && formats.GetValueOrDefault(inner) == key ? key : null;
    }

    static bool Protected(FileAttributes attributes) =>
        (attributes & (FileAttributes.Hidden | FileAttributes.System | FileAttributes.Offline | FileAttributes.ReparsePoint)) != 0;

    static bool Root(string path) => Locations.Same.Equals(path, Path.GetPathRoot(path));
    static bool SafeFolder(string path)
    {
        if (File.Exists(Path.Combine(path, ".vibehubignore"))) return false;
        for (var dir = new DirectoryInfo(path); dir != null; dir = dir.Parent)
        {
            if (!dir.Exists || (dir.Attributes & FileAttributes.ReparsePoint) != 0) return false;
            if (dir.Parent == null) break;
            if (Protected(dir.Attributes) || ignore.Contains(dir.Name) || SystemFiles(dir.Name) ||
                dir.Name.ToLowerInvariant() is "program files" or "program files (x86)" or "programdata" or "appdata") return false;
        }
        return true;
    }

    public static string RomRoot(string path)
    {
        var local = Locations.Local(path);
        if (Root(local) && Locations.Same.Equals(local, Path.GetPathRoot(Environment.SystemDirectory)) ||
            new DriveInfo(local).DriveType is not (DriveType.Fixed or DriveType.Removable) || !SafeFolder(local))
            throw new IOException("Choose an available local ROM folder or a games drive.");
        return local;
    }

    static string Destination(string root, string platform)
    {
        var folders = RomFolders[platform].folders;
        var existing = folders.Select(f => Path.Combine(root, f)).FirstOrDefault(Directory.Exists);
        var folder = existing ?? Path.Combine(root, folders[0]);
        if (!Locations.Same.Equals(Path.GetDirectoryName(Path.GetFullPath(folder)), root) ||
            File.Exists(folder) || (existing != null && !SafeFolder(folder)))
            throw new IOException("The system folder is unavailable.");
        return folder;
    }

    // Index a whole directory once during preview, including .gba.sav and
    // similar multi-suffix files. Do not attach a ROM to a pre-existing save.
    sealed class Companions
    {
        readonly Dictionary<string, int> stems = new(Locations.Same);
        readonly bool playlist, discSet;
        public Companions(IEnumerable<FileInfo> files)
        {
            foreach (var file in files)
            {
                var name = file.Name;
                for (int i = name.IndexOf('.'); i >= 0; i = name.IndexOf('.', i + 1))
                    stems[name[..i]] = stems.GetValueOrDefault(name[..i]) + 1;
                playlist |= Ext(name) is "m3u" or "m3u8";
                discSet |= Ext(name) is "cue" or "gdi" or "mds" or "ccd";
            }
        }
        public bool Has(string name, bool destination = false) =>
            stems.GetValueOrDefault(Path.GetFileNameWithoutExtension(name)) > (destination ? 0 : 1) ||
            !destination && (playlist || discSet && Ext(name) == "iso");
    }

    public RomPlan PlanRoms(Setup settings, RomSelection selection, bool deep, CancellationToken stop)
    {
        string source = RomRoot(selection.source), target = RomRoot(selection.target);
        PrepareFolders(settings);
        if (FolderKey(Path.GetFileName(target)) != null || roots.Any(s => s.platform != "" &&
            (Locations.Same.Equals(target, s.path) || Under(target, s.path))))
            throw new IOException("Choose the parent of the system folders as the destination.");
        var moves = new List<RomMove>();
        var skipped = new List<RomIssue>();
        var esRoot = settings.esde ? EsDirectory(settings) : "";
        var destinations = new Dictionary<string, (string folder, Companions contents)>();
        var manual = settings.manual.ToHashSet(Locations.Same);
        int sorted = 0;
        var pending = new Stack<DirectoryInfo>();
        pending.Push(new DirectoryInfo(source));
        while (pending.TryPop(out var directory))
        {
            stop.ThrowIfCancellationRequested();
            var folder = directory.FullName;
            try
            {
                if (!SafeFolder(folder)) continue;
                var files = directory.GetFiles();
                var companions = new Companions(files);
                if (deep) foreach (var child in directory.EnumerateDirectories())
                {
                    if (Protected(child.Attributes) || ignore.Contains(child.Name) ||
                        child.Name.ToLowerInvariant() is "bios" or "firmware" or "saves" or "states" or "backup" or "backups" or "emulators") continue;
                    // A drive may also contain documents and installed software.
                    if (Root(folder) && FolderKey(child.Name) == null &&
                        child.Name.ToLowerInvariant() is not ("1-downloads" or "downloads" or "unsorted" or "roms")) continue;
                    if (!Locations.Same.Equals(child.FullName, target)) pending.Push(child);
                }
                foreach (var file in files)
                {
                    stop.ThrowIfCancellationRequested();
                    string path = file.FullName, ext = Ext(path);
                    if (Protected(file.Attributes) || !formats.ContainsKey(ext) && Standalone(ext) == null &&
                        ext is not ("nup" or "vpk")) continue;
                    try
                    {
                        var system = OrganiserSystem(path);
                        if (system == null || !RomFolders.TryGetValue(system, out var rule) || !rule.formats.Contains(ext))
                        {
                            if (ext is not ("md" or "bin" or "int" or "dmg" or "toc") || FolderKey(directory.Name) != null)
                                skipped.Add(new(path, "Unclear system or part of a set"));
                            continue;
                        }
                        bool inPlace = Under(path, target) && LayoutAt(new Source(target), path) == system;
                        string newName = !selection.rename ? file.Name : selection.coverNames
                            ? RomCoverName(file.Name, system) : RomFileName(file.Name, selection.keepRegion);
                        if (inPlace && newName == file.Name) { sorted++; continue; }
                        var id = GameId(path);
                        if (settings.labels.TryGetValue(id, out var chosen) && chosen != system)
                        { skipped.Add(new(path, "Different system chosen in Library")); continue; }
                        if (file.Length == 0 || file.IsReadOnly)
                        { skipped.Add(new(path, file.IsReadOnly ? "Read-only file" : "Empty file")); continue; }
                        if (companions.Has(file.Name))
                        { skipped.Add(new(path, "Keep with nearby saves, playlists or companion files")); continue; }
                        if (inPlace && !destinations.ContainsKey(folder))
                            destinations[folder] = (folder, companions);
                        if (!destinations.TryGetValue(inPlace ? folder : system, out var destination))
                        {
                            var dir = new DirectoryInfo(Destination(target, system));
                            destinations[system] = destination = (dir.FullName, new Companions(dir.Exists ? dir.GetFiles() : []));
                        }
                        var dest = Path.Combine(destination.folder, newName);
                        var location = LocationId(dest);
                        if (Path.Exists(dest) || destination.contents.Has(newName, true) ||
                            (!inPlace && newName != file.Name && destination.contents.Has(file.Name, true)) ||
                            organised.ContainsKey(location) && organised[location] != id ||
                            manual.Contains(dest) || settings.labels.ContainsKey(location) && location != id)
                        { skipped.Add(new(path, "Destination already in use")); continue; }
                        var covering = roots.Where(s => s.deep && Under(dest, s.path)).ToArray();
                        if (covering.Any(s => LayoutAt(s, dest) is string key && key != system))
                        { skipped.Add(new(path, "Conflicting library folder")); continue; }
                        bool addFile = !covering.Any(s => LayoutAt(s, dest) == system) && !Locations.Same.Equals(target, esRoot);
                        moves.Add(new(path, dest, id, LocationId(path), location, file.Length, file.LastWriteTimeUtc.Ticks, addFile,
                            newName == file.Name ? null : target, selection.keepRegion, selection.coverNames));
                    }
                    catch (Exception ex) when (ex is IOException or InvalidDataException or UnauthorizedAccessException or NotSupportedException)
                    { skipped.Add(new(path, "Cannot read file or use system folder")); }
                }
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            { skipped.Add(new(folder, "Cannot read folder")); }
        }

        var ready = new List<RomMove>();
        foreach (var group in moves.GroupBy(m => Path.ChangeExtension(m.target, null), Locations.Same))
        {
            if (group.Count() == 1) ready.Add(group.First());
            else foreach (var item in group) skipped.Add(new(item.source, "Multiple files have this destination"));
        }
        return new(Guid.NewGuid().ToString("N"), ready.OrderBy(m => m.target, Locations.Same).ToList(), skipped, sorted);
    }

    public static void MoveRom(RomMove move)
    {
        var file = new FileInfo(move.source);
        var folder = Path.GetDirectoryName(move.target)!;
        var root = move.renameRoot ?? Path.GetDirectoryName(folder)!;
        bool inPlace = Locations.Same.Equals(folder, file.DirectoryName);
        if (!SafeFolder(file.DirectoryName!) || !SafeFolder(root) ||
            !file.Exists || Protected(file.Attributes) || file.IsReadOnly ||
            file.Length != move.bytes || file.LastWriteTimeUtc.Ticks != move.modified ||
            new Companions(file.Directory!.EnumerateFiles()).Has(file.Name) || OrganiserSystem(move.source) is not string system ||
            (inPlace ? move.renameRoot == null || !Under(file.FullName, root) || LayoutAt(new Source(root), file.FullName) != system
                     : !Locations.Same.Equals(folder, Destination(root, system))))
            throw new IOException("File or folder changed since preview.");
        string expected = move.renameRoot == null ? file.Name : move.coverNames
            ? RomCoverName(file.Name, system) : RomFileName(file.Name, move.keepRegion);
        if (!String.Equals(Path.GetFileName(move.target), expected, StringComparison.Ordinal))
            throw new IOException("Cover names changed. Preview these filenames again.");
        Directory.CreateDirectory(folder);
        if (!SafeFolder(folder)) throw new IOException("System folder unavailable.");
        var contents = new Companions(new DirectoryInfo(folder).EnumerateFiles());
        if (contents.Has(expected, true) || (!inPlace && contents.Has(file.Name, true)))
            throw new IOException("A file with this name appeared in the destination.");
        File.Move(move.source, move.target, overwrite: false);
        if (File.Exists(move.source)) throw new IOException("The original could not be removed. Check both locations.");
    }
}
