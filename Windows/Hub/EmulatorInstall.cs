using System.Net.Http;
using System.Security.Cryptography;
using System.Text.RegularExpressions;

record Package(long size, string sha256, string exe = "");
record CoreBuild(string name, string sha256, bool loadTested = true);
record Builds(Package retroarch, Package dolphin, Package bundle, Dictionary<string, CoreBuild> cores,
    Dictionary<string, PortableBuild> portable);
record InstallPlan(string system, string component, string? reuse, bool cached, bool hasCore, string release = "")
{
    public bool Dolphin => component == "Dolphin";
    public string Key => "install-" + Library.Id(system + "|" + component + "|" + reuse + "|" + cached + "|" + hasCore + "|" + release);
}

static partial class EmulatorInstall
{
    const string Stable = "https://buildbot.libretro.com/stable/1.22.2/windows/x86_64/";
    const string DolphinURL = "https://dl.dolphin-emu.org/releases/2609b/dolphin-2609b-x64.7z";
    static readonly HttpClient Client = new(new HttpClientHandler { AllowAutoRedirect = false }) { Timeout = TimeSpan.FromMinutes(12) };
    public static string Root => Env.PathOf("Emulators");
    public static string App(bool dolphin) => Path.Combine(Root, dolphin ? @"Dolphin-2609b\Dolphin.exe" : @"RetroArch-1.22.2\retroarch.exe");
    public static string Core(string name) => Path.Combine(Root, "Cores-1.22.2", name + "_libretro.dll");
    static string Cache => Path.Combine(Root, "libretro-1.22.2.7z");
    public static bool Cached(Builds builds) => File.Exists(Cache) && new FileInfo(Cache).Length == builds.bundle.size;
    public static bool Matches(string file, string hash)
    {
        try
        {
            using var input = File.OpenRead(file);
            return input.Length <= 320_000_000 && Convert.ToHexString(SHA256.HashData(input)).Equals(hash, StringComparison.OrdinalIgnoreCase);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { return false; }
    }
    public static bool X64(string file)
    {
        try
        {
            using var stream = File.OpenRead(file);
            using var reader = new BinaryReader(stream);
            if (reader.ReadUInt16() != 0x5a4d) return false;
            stream.Position = 60;
            stream.Position = reader.ReadUInt32();
            return reader.ReadUInt32() == 0x4550 && reader.ReadUInt16() == 0x8664;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { return false; }
    }
    public static string Description(InstallPlan p, Builds b, bool tested)
    {
        if (b.portable.TryGetValue(p.component, out var app)) return app.Description;
        long bytes = p.Dolphin ? b.dolphin.size : (p.reuse == null ? b.retroarch.size : 0) + (p.cached || p.hasCore ? 0 : b.bundle.size);
        string source = p.Dolphin ? "Dolphin 2609b · dolphin-emu.org · Requires VC++ x64" :
         (p.reuse == null ? "RetroArch 1.22.2" : "Reuse RetroArch" + (tested ? " 1.22.2" : "") + " · " + p.reuse) +
         (p.hasCore ? "\nLocal core" : p.cached ? "\nCached core pack 1.22.2" : "\nLibretro 1.22.2 core pack · Cached after download");
        return source + "\n" + (bytes > 0 ? $"{Math.Ceiling(bytes / 1e6)} MB · " : "Local · ") + "SHA-256 checked before use";
    }
    internal static string CoreForApp(string name, string exe)
    {
        // Side-by-side repairs keep their own verified cores under the same build directory.
        var parent = Directory.GetParent(exe)?.Parent;
        if (parent?.Parent != null && Locations.Same.Equals(parent.Parent.FullName, Root) &&
            parent.Name.StartsWith("Build-", StringComparison.Ordinal) &&
            Guid.TryParseExact(parent.Name[6..], "N", out _) && Locations.Same.Equals(exe, AtRoot(App(false), parent.FullName)))
        {
            string sibling = AtRoot(Core(name), parent.FullName);
            if (File.Exists(sibling)) return sibling;
        }
        return Core(name);
    }
    static string AtRoot(string file, string root) => Path.Combine(root, Path.GetRelativePath(Root, file));
    static void DirectorySafe(string path)
    {
        if (Directory.CreateDirectory(path).Attributes.HasFlag(FileAttributes.ReparsePoint)) throw new IOException("Choose a local emulator folder without links.");
    }
    internal static async Task Fetch(HttpClient client, string url, Package pkg, string file, CancellationToken stop, Action<string> progress)
    {
        using var response = await Download(client, new Uri(url), stop);
        if (response.StatusCode != System.Net.HttpStatusCode.OK || response.Content.Headers.ContentLength is long total && total != pkg.size)
            throw new IOException("Download unavailable or changed. Retry or check for a VibeHub update.");
        using var input = await response.Content.ReadAsStreamAsync(stop);
        using var output = new FileStream(file, FileMode.CreateNew, FileAccess.Write, FileShare.None, 131072, true);
        using var hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
        byte[] buffer = new byte[131072];
        long count = 0, last = -1;
        while (true)
        {
            int length = await input.ReadAsync(buffer, stop);
            if (length == 0) break;
            if ((count += length) > pkg.size) throw new IOException("Unexpected download size.");
            hash.AppendData(buffer, 0, length);
            await output.WriteAsync(buffer.AsMemory(0, length), stop);
            if (count * 100 / pkg.size != last)
            {
                last = count * 100 / pkg.size;
                progress("Downloading " + Path.GetFileName(url) + " · " + last + "%");
            }
        }
        if (count != pkg.size || !Convert.ToHexString(hash.GetHashAndReset()).Equals(pkg.sha256, StringComparison.OrdinalIgnoreCase))
            throw new IOException("Download failed SHA-256 verification. No emulator selected. Retry or update VibeHub.");
    }
    // Only fixed, hash-pinned upstream archives reach Windows' built-in libarchive reader.
    static async Task Extract(string archive, string dest, string? member, CancellationToken stop)
    {
        var psi = new ProcessStartInfo(Path.Combine(Environment.SystemDirectory, "tar.exe")) { UseShellExecute = false, CreateNoWindow = true, WorkingDirectory = dest };
        foreach (string arg in new[] { "-xf", archive, "-C", dest }) psi.ArgumentList.Add(arg);
        if (member != null) psi.ArgumentList.Add(member);
        using var process = Process.Start(psi) ?? throw new IOException("Cannot open the emulator archive.");
        try { await process.WaitForExitAsync(stop); }
        catch (OperationCanceledException) { if (!process.HasExited) process.Kill(); await process.WaitForExitAsync(); throw; }
        if (process.ExitCode != 0) throw new IOException("Could not unpack the verified archive. Check free space and Windows tar support.");
    }
    public static async Task<Player> Install(InstallPlan plan, Builds builds, CancellationToken cancel, Action<string> progress, HttpClient? transport = null, Guid? copy = null)
    {
        bool dolphin = plan.Dolphin;
        string core = plan.component;
        builds.portable.TryGetValue(core, out var portable);
        if (!dolphin && portable == null && (!builds.cores.ContainsKey(core) || !Regex.IsMatch(core, @"\A[a-z0-9_]+\z"))) throw new IOException("Unknown core.");
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancel);
        timeout.CancelAfter(TimeSpan.FromMinutes(15));
        var stop = timeout.Token;
        stop.ThrowIfCancellationRequested();
        var client = transport ?? Client;
        DirectorySafe(Root);
        using (var marker = new FileStream(Path.Combine(Root, ".vibehubignore"), FileMode.OpenOrCreate, FileAccess.Write)) { }
        string stage = Directory.CreateDirectory(Path.Combine(Root, ".stage-" + Guid.NewGuid().ToString("N"))).FullName;
        string root = copy == null ? Root : Path.Combine(Root, "Build-" + copy.Value.ToString("N"));
        string exe = plan.reuse ?? AtRoot(App(dolphin), root), target = AtRoot(Core(core), root);
        string? extracted = null;
        try
        {
            DirectorySafe(root);
            if (portable != null) return await InstallPortable(plan, portable, client, stage, root, stop, progress);
            if (plan.reuse != null && !X64(exe)) throw new IOException("RetroArch changed. Scan again.");
            if (!dolphin)
            {
                DirectorySafe(Path.GetDirectoryName(target)!);
                if (plan.hasCore || File.Exists(target))
                {
                    if (!Matches(target, builds.cores[core].sha256)) throw new IOException("The local core changed. Scan again.");
                }
                else
                {
                    string archive = Cache;
                    if (!Matches(Cache, builds.bundle.sha256))
                    {
                        if (plan.cached)
                        {
                            if (File.Exists(Cache)) File.Move(Cache, Cache + ".rejected-" + Guid.NewGuid().ToString("N"));
                            throw new IOException("Cached core pack failed verification. Rescan to review the full download.");
                        }
                        archive = Path.Combine(stage, "cores.7z");
                        await Fetch(client, Stable + "RetroArch_cores.7z", builds.bundle, archive, stop, progress);
                        File.Move(archive, Cache, true); archive = Cache;
                    }
                    progress("Extracting " + builds.cores[core].name + "…");
                    string member = "RetroArch-Win64/cores/" + Path.GetFileName(target);
                    string scratch = Directory.CreateDirectory(Path.Combine(stage, "core")).FullName;
                    await Extract(archive, scratch, member, stop);
                    string file = Path.Combine(scratch, member);
                    if (!Matches(file, builds.cores[core].sha256)) throw new IOException("Extracted core failed verification.");
                    stop.ThrowIfCancellationRequested();
                    extracted = file;
                }
            }
            if (plan.reuse == null && !Matches(exe, (dolphin ? builds.dolphin : builds.retroarch).exe))
            {
                if (Directory.Exists(Path.GetDirectoryName(exe))) throw new IOException("This emulator folder already exists. Rescan it or choose a program manually.");
                var package = dolphin ? builds.dolphin : builds.retroarch;
                string file = Path.Combine(stage, "app.7z");
                await Fetch(client, dolphin ? DolphinURL : Stable + "RetroArch.7z", package, file, stop, progress);
                progress("Unpacking " + (dolphin ? "Dolphin" : "RetroArch") + "…");
                await Extract(file, stage, null, stop);
                string dir = Path.Combine(stage, dolphin ? "Dolphin-x64" : "RetroArch-Win64");
                if (!Matches(Path.Combine(dir, Path.GetFileName(exe)), package.exe)) throw new IOException("Emulator failed verification.");
                stop.ThrowIfCancellationRequested();
                Directory.Move(dir, Path.GetDirectoryName(exe)!);
            }
            stop.ThrowIfCancellationRequested();
            if (extracted != null) File.Move(extracted, target);
            if (!X64(exe) || !dolphin && !Matches(target, builds.cores[core].sha256)) throw new IOException("Emulator changed. Rescan and try again.");
            return new(exe, dolphin ? "-b -e \"{rom}\"" : "-L \"" + target + "\" \"{rom}\"");
        }
        catch (OperationCanceledException) when (!cancel.IsCancellationRequested) { throw new IOException("Download timed out. Check your connection and retry."); }
        finally { try { Directory.Delete(stage, true); } catch (Exception e) { Env.Log(e); } }
    }
}
