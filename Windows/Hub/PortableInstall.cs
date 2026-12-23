using System.Net;
using System.Net.Http;
using System.Text.RegularExpressions;

// The UI submits an offer key. Only the bundled catalog supplies names, paths and release coordinates.
record PortableBuild(string repo, string tag, string asset, long size, string sha256, string member, string exe,
    string note, bool rolling = false)
{
    internal string Url => $"https://github.com/{repo}/releases/download/{tag}/{asset}";
    internal string Description => $"GitHub · {repo}\n{(rolling ? "About " : "")}{Math.Ceiling(size / 1e6)} MB · SHA-256 checked before use\n{note}";

    internal string ProgramPath(string name)
    {
        static bool Part(string s) => Regex.IsMatch(s, @"\A[A-Za-z0-9][A-Za-z0-9._-]*\z");
        if (!Part(name) || !Part(tag) || !Part(asset) || repo.Split('/').Length != 2 ||
            !repo.Split('/').All(Part) || !member.Split('/').All(Part) ||
            !member.EndsWith(".exe", StringComparison.OrdinalIgnoreCase))
            throw new IOException("Invalid emulator package.");
        return Path.Combine(EmulatorInstall.Root, name + "-" + tag, Path.GetFileName(member));
    }
}

static partial class EmulatorInstall
{
    static async Task<HttpResponseMessage> Download(HttpClient client, Uri url, CancellationToken stop)
    {
        async Task<HttpResponseMessage> Send(Uri target)
        {
            using var request = new HttpRequestMessage(HttpMethod.Get, target);
            request.Headers.UserAgent.ParseAdd("VibeHub/" + Env.Version);
            return await client.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, stop);
        }
        var response = await Send(url);
        if (url.Host != "github.com" || url.Scheme != "https" ||
            response.StatusCode is not (HttpStatusCode.Found or HttpStatusCode.TemporaryRedirect)) return response;
        // GitHub sends one signed release-asset URL. Don't follow further redirects or pass through credentials.
        using (response)
        {
            var asset = response.Headers.Location;
            if (asset is not
                {
                    IsAbsoluteUri: true, Scheme: "https", Host: "release-assets.githubusercontent.com",
                    IsDefaultPort: true, UserInfo: ""
                } ||
                !asset.AbsolutePath.StartsWith("/github-production-release-asset/", StringComparison.Ordinal))
                throw new IOException("Unexpected emulator download location.");
            return await Send(asset);
        }
    }

    internal static async Task<Package> Release(PortableBuild app, HttpClient client, CancellationToken stop)
    {
        if (!app.rolling) return new(app.size, app.sha256, app.exe);
        // Vita3K replaces the same asset. Resolve the digest only for that exact upstream file at selection time.
        if (app is not { repo: "Vita3K/Vita3K", tag: "continuous", asset: "windows-latest.7z", member: "Vita3K.exe" })
            throw new IOException("Unknown continuous build.");
        var uri = new Uri($"https://api.github.com/repos/{app.repo}/releases/tags/{app.tag}");
        using var response = await Download(client, uri, stop);
        if (response.StatusCode != HttpStatusCode.OK) throw new IOException("Could not verify the current Vita3K release. Retry later.");
        await response.Content.LoadIntoBufferAsync(2_000_000);
        using var json = JsonDocument.Parse(await response.Content.ReadAsByteArrayAsync(stop));
        var release = json.RootElement;
        if (release.GetProperty("tag_name").GetString() == app.tag && !release.GetProperty("draft").GetBoolean())
            foreach (var asset in release.GetProperty("assets").EnumerateArray())
            {
                if (asset.GetProperty("browser_download_url").GetString() != app.Url ||
                    asset.GetProperty("name").GetString() != app.asset) continue;
                long size = asset.GetProperty("size").GetInt64();
                string digest = asset.GetProperty("digest").GetString() ?? "";
                if (size is > 0 and <= 100_000_000 && Regex.IsMatch(digest, @"\Asha256:[0-9a-f]{64}\z"))
                    return new(size, digest[7..], digest[7..] == app.sha256 ? app.exe : "");
            }
        throw new IOException("Missing or invalid Vita3K release checksum.");
    }

    static async Task<Player> InstallPortable(InstallPlan plan, PortableBuild app, HttpClient client, string stage, string root,
        CancellationToken stop, Action<string> progress)
    {
        var exe = AtRoot(app.ProgramPath(plan.component), root);
        var rule = Library.InstallRule(plan.component, plan.system, exe);
        if (plan.release != app.sha256 || plan.reuse != null) throw new IOException("Emulator offer changed. Rescan and retry.");
        var target = Path.GetDirectoryName(exe)!;
        if (Directory.Exists(target)) throw new IOException("Emulator folder already exists. Rescan or choose its program.");
        var package = await Release(app, client, stop);
        var archive = Path.Combine(stage, app.asset);
        await Fetch(client, app.Url, package, archive, stop, progress);
        stop.ThrowIfCancellationRequested();
        progress("Unpacking " + plan.component + "…");
        var scratch = Directory.CreateDirectory(Path.Combine(stage, "program")).FullName;
        await Extract(archive, scratch, null, stop);
        // Preserve all sibling libraries and resources, even when the archive has a versioned top folder.
        var program = Path.Combine(scratch, app.member);
        foreach (string file in Directory.EnumerateFileSystemEntries(scratch, "*", SearchOption.AllDirectories))
            if (File.GetAttributes(file).HasFlag(FileAttributes.ReparsePoint)) throw new IOException("Unexpected link in emulator archive.");
        if (!X64(program) || !Library.Available(new(program, rule.args)) ||
            package.exe.Length != 0 && !Matches(program, package.exe))
            throw new IOException("The expected x64 emulator could not be verified.");
        stop.ThrowIfCancellationRequested();
        Directory.Move(Path.GetDirectoryName(program)!, target);
        return new(exe, rule.args);
    }
}
