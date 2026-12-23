using System.IO.Compression;
using System.Security.Cryptography;

static partial class FirmwareLibrary
{
    const FileAttributes Unsafe = FileAttributes.ReparsePoint | FileAttributes.Offline | FileAttributes.System;
    static readonly string AppData = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);
    static readonly string Documents = Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments);

    internal static bool LocalDirectory(string path)
    {
        if (!Path.IsPathFullyQualified(path) || path.StartsWith(@"\\") || path.StartsWith("//") ||
            new DriveInfo(path).DriveType is not (DriveType.Fixed or DriveType.Removable)) return false;
        for (var dir = new DirectoryInfo(path); dir != null; dir = dir.Parent)
            if (!dir.Exists || (dir.Attributes & FileAttributes.ReparsePoint) != 0) return false;
        return true;
    }

    internal static bool CheckFolder(string path, bool create)
    {
        var dir = new DirectoryInfo(path);
        if (dir.LinkTarget != null || File.Exists(path)) throw new IOException($"Check the folder named {dir.Name}. Links and files cannot be used here.");
        if (!dir.Exists && create)
        {
            if (dir.Parent == null || !LocalDirectory(dir.Parent.FullName)) throw new IOException("Check the parent folder first.");
            dir.Create(); dir.Refresh();
        }
        if (!dir.Exists) return false;
        if (!LocalDirectory(path) || (dir.Attributes & Unsafe) != 0) throw new IOException($"Check the folder named {dir.Name}. Use a local folder without links.");
        return true;
    }

    static IEnumerable<string> Profiles(string system)
    {
        if (system == "Nintendo 3DS")
        {
            yield return Path.Combine(AppData, "Citra", "sysdata");
            yield return Path.Combine(AppData, "Azahar", "sysdata");
            yield break;
        }
        if (system == "GameCube")
        {
            foreach (var region in new[] { "USA", "EUR", "JAP" })
            {
                yield return Path.Combine(AppData, "Dolphin Emulator", "GC", region);
                yield return Path.Combine(Documents, "Dolphin Emulator", "GC", region);
            }
            yield break;
        }
        if (system == "Switch")
        {
            yield return Path.Combine(AppData, "Ryujinx", "system");
            yield return Path.Combine(AppData, "suyu", "keys");
            yield return Path.Combine(AppData, "yuzu", "keys");
            yield break;
        }
        if (system == "PS2")
        {
            yield return Path.Combine(Documents, "PCSX2", "bios");
            yield return Path.Combine(AppData, "PCSX2", "bios");
            yield break;
        }
        if (system == "PS1")
        {
            yield return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "DuckStation", "bios");
            yield return Path.Combine(Documents, "DuckStation", "bios");
        }
        if (system is "PS3" or "PS Vita" or "Xbox") yield break;
        var baseDir = Path.Combine(AppData, "RetroArch", "system");
        yield return system == "Dreamcast" ? Path.Combine(baseDir, "dc") : baseDir;
    }

    // Cache only known fingerprints. Do not open, hash, log or send key contents.
    static readonly Dictionary<string, (long length, long ticks, string hash)> checkedFiles = new(StringComparer.OrdinalIgnoreCase);
    static bool Matches(FileInfo file, Need spec, bool fresh = false)
    {
        if (!file.Exists || (file.Attributes & Unsafe) != 0 || file.Length == 0 || (spec.size != 0 && spec.size != file.Length)) return false;
        if (spec.Key) return true;
        if (spec.digest == "")
        {
            if (spec.names.EndsWith(".zip", StringComparison.OrdinalIgnoreCase))
            {
                using var zip = ZipFile.OpenRead(file.FullName);
                return zip.Entries.Any(e => e.Length > 0 && (spec.names != "Firmware*.zip" || e.Name.EndsWith(".nca", StringComparison.OrdinalIgnoreCase)));
            }
            return true;
        }
        if (fresh)
        {
            using var input = File.OpenRead(file.FullName);
            return spec.digest.Equals(Convert.ToHexString(spec.digest.Length == 64 ? SHA256.HashData(input) : MD5.HashData(input)), StringComparison.OrdinalIgnoreCase);
        }
        lock (checkedFiles)
        {
            long ticks = file.LastWriteTimeUtc.Ticks, length = file.Length;
            if (!checkedFiles.TryGetValue(file.FullName, out var check) || check.length != length || check.ticks != ticks)
            {
                using var input = File.OpenRead(file.FullName);
                var hash = Convert.ToHexString(spec.digest.Length == 64 ? SHA256.HashData(input) : MD5.HashData(input));
                checkedFiles[file.FullName] = check = (length, ticks, hash);
            }
            return spec.digest.Equals(check.hash, StringComparison.OrdinalIgnoreCase);
        }
    }

    internal record Result(string name, string label, bool optional, string status, string source);
    static Result Find(Need need, string local, string[] locations)
    {
        var patterns = need.names.Split('|');
        var result = new Result(string.Join(" or ", patterns), need.label, need.optional, need.optional ? "Optional" : "Missing", "");
        foreach (var path in locations)
        {
            try
            {
                if (!LocalDirectory(path)) continue;
                foreach (var pattern in patterns)
                    foreach (var file in new DirectoryInfo(path).EnumerateFiles(pattern, SearchOption.TopDirectoryOnly))
                    {
                        if ((file.Attributes & Unsafe) != 0 || !need.Accepts(file.Name)) continue;
                        var source = StringComparer.OrdinalIgnoreCase.Equals(path, local) ? "Folder" : "Emulator";
                        if (Matches(file, need)) return result with { name = file.Name, status = need.digest == "" ? "Detected" : "Verified", source = source };
                        result = result with { status = "Check file", source = source };
                    }
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or InvalidDataException)
            {
                result = result with { status = "Check file" };
            }
        }
        return result;
    }

    internal record ConsoleFiles(string folder, string note, Result[] files);
    internal static Need Requirement(string folder, int index)
    {
        var system = Catalog.FirstOrDefault(s => s.folder == folder);
        if (system == null || index < 0 || index >= system.files.Length) throw new IOException("Select a listed system file.");
        return system.files[index];
    }
    internal static string DirectoryFor(string root, string folder)
    {
        if (folder != "") Requirement(folder, 0);
        var path = Path.Combine(root, "Firmware");
        if (!LocalDirectory(root) || !CheckFolder(path, false) || (folder != "" && !CheckFolder(path = Path.Combine(path, folder), false)))
            throw new IOException("Create the firmware folders first.");
        return path;
    }

    // Stage beside the destination. No replacement, even if a file appears during transfer.
    internal static async Task Place(Need need, string dir, string name, Func<string, Task> write, CancellationToken ct)
    {
        if (!need.Accepts(name) || !CheckFolder(dir, false)) throw new IOException("Choose a matching file and a local folder.");
        var target = Path.Combine(dir, name);
        if (Path.Exists(target)) throw new IOException("That name is already in use. Check the existing file first.");
        var tmp = Path.Combine(dir, ".vibe-" + Guid.NewGuid().ToString("N") + ".partial");
        ct.ThrowIfCancellationRequested();
        try
        {
            await write(tmp);
            ct.ThrowIfCancellationRequested();
            if (!CheckFolder(dir, false) || !Matches(new FileInfo(tmp), need, true))
                throw new InvalidDataException("File verification failed. Check the version, size and file type.");
            ct.ThrowIfCancellationRequested();
            File.Move(tmp, target, false);
        }
        finally
        {
            if (LocalDirectory(dir) && File.Exists(tmp)) File.Delete(tmp);
        }
    }
    internal static async Task CopyLocal(Need need, string source, string dir, CancellationToken ct, Func<FileInfo, bool>? cloudSource = null)
    {
        var file = new FileInfo(source);
        if (!need.Accepts(file.Name) || !file.Exists || file.Length == 0 || need.size > 0 && file.Length != need.size ||
           ((!LocalDirectory(file.DirectoryName!) || (file.Attributes & Unsafe) != 0) && cloudSource?.Invoke(file) != true))
            throw new IOException("Check the file name and size. Choose an available file without links.");
        if (new DriveInfo(dir).AvailableFreeSpace < file.Length + 65536) throw new IOException("Free space on the destination drive and try again.");
        await Place(need, dir, file.Name, async tmp =>
        {
            // Windows handles opaque key copies. Neither UI receives bytes or a hash.
            if (need.Key) { File.Copy(source, tmp, false); return; }
            await using var input = File.OpenRead(source);
            await using var output = new FileStream(tmp, FileMode.CreateNew, FileAccess.Write, FileShare.None);
            await input.CopyToAsync(output, ct);
            if (input.Length != output.Length) throw new IOException("The source file changed during the copy.");
        }, ct);
    }
    internal record Inventory(string path, bool complete, List<ConsoleFiles> rows);
    internal static Inventory Inspect(string validatedRoot, bool create, bool profiles)
    {
        var path = Path.Combine(validatedRoot, "Firmware");
        bool complete = CheckFolder(path, create);
        if (create)
        {
            var marker = Path.Combine(path, ".vibehubignore");
            if (!File.Exists(marker)) File.Open(marker, FileMode.CreateNew, FileAccess.Write).Dispose();
        }
        var rows = new List<ConsoleFiles>();
        foreach (var system in Catalog)
        {
            var local = Path.Combine(path, system.folder);
            complete &= CheckFolder(local, create);
            string[] locations = profiles ? [local, .. Profiles(system.folder)] : [local];
            var files = system.files.Select(n => Find(n, local, locations)).ToArray();
            rows.Add(new(system.folder, system.note, files));
        }
        return new(path, complete, rows);
    }

}
