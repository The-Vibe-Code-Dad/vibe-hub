using System.Net;
using System.Net.Http;
using System.Security.Cryptography;
using System.Text.RegularExpressions;

sealed record GitHubUpdate(string VersionName, string Url, long Size, string Digest)
{
    const string Repo = "The-Vibe-Code-Dad/vibe-hub";
    public const string Page = "https://github.com/" + Repo + "/releases";
    const string Latest = "https://api.github.com/repos/" + Repo + "/releases/latest";
    static readonly HttpClient client = new(new HttpClientHandler { AllowAutoRedirect = false })
    {
        Timeout = TimeSpan.FromSeconds(20),
        MaxResponseContentBufferSize = 2 * 1024 * 1024,
        DefaultRequestHeaders = { { "User-Agent", "VibeHub/" + Env.Version } }
    };
    public bool Available => Url != "";
    public object Status() => new { latest = VersionName, available = Available, size = Size, platform = "Windows x64" };

    public static GitHubUpdate Parse(JsonNode? json, string installed)
    {
        var tag = json.S("tag_name");
        if (!Regex.IsMatch(tag, @"\Av?[0-9]{1,6}\.[0-9]{1,6}\.[0-9]{1,6}\z") ||
           json.B("draft", true) || json.B("prerelease", true)) throw new InvalidDataException("GitHub did not return a stable VibeHub release.");
        var number = tag.TrimStart('v');
        var version = Version.Parse(number);
        if (version.ToString() != number) throw new InvalidDataException("Invalid release version.");
        if (version <= Version.Parse(installed)) return new(number, "", 0, "");
        string name = $"VibeHub-{number}-Windows-x64.zip";
        var asset = json!["assets"]?.AsArray().SingleOrDefault(a => a.S("name") == name && a.S("state") == "uploaded");
        if (asset == null) throw new InvalidDataException("Version " + number + " has no Windows x64 package yet. Check again later.");
        string url = Page + "/download/" + tag + "/" + name, digest = asset.S("digest");
        long size = asset["size"]?.GetValue<long>() ?? 0;
        if (asset.S("browser_download_url") != url || size is <= 0 or > 268435456 || !Regex.IsMatch(digest, @"\Asha256:[0-9a-fA-F]{64}\z"))
            throw new InvalidDataException("GitHub could not verify the Windows package details. Check again later.");
        return new(number, url, size, digest[7..]);
    }

    public static async Task<GitHubUpdate> Check()
    {
        using var response = await client.GetAsync(Latest);
        if (response.StatusCode == HttpStatusCode.NotFound) return new("", "", 0, "");
        if ((int)response.StatusCode is 403 or 429) throw new IOException("GitHub is limiting requests. Try again later.");
        response.EnsureSuccessStatusCode();
        return Parse(JsonNode.Parse(await response.Content.ReadAsStringAsync()), Env.Version);
    }

    public async Task Download(string path, IProgress<int> progress)
    {
        using var limit = new CancellationTokenSource(TimeSpan.FromMinutes(5));
        var token = limit.Token;
        var uri = new Uri(Url);
        for (int i = 0; i < 4; i++)
        {
            using var response = await client.GetAsync(uri, HttpCompletionOption.ResponseHeadersRead, token);
            if ((int)response.StatusCode is 301 or 302 or 303 or 307 or 308)
            {
                var next = response.Headers.Location;
                if (next == null || !next.IsAbsoluteUri || next.Scheme != "https" || !next.IsDefaultPort || next.UserInfo != "" ||
                   next.Host is not ("release-assets.githubusercontent.com" or "objects.githubusercontent.com"))
                    throw new InvalidDataException("Unexpected GitHub download location.");
                uri = next; continue;
            }
            response.EnsureSuccessStatusCode();
            using var input = await response.Content.ReadAsStreamAsync(token);
            await VerifyDownload(input, path, progress, token);
            return;
        }
        throw new IOException("Too many GitHub redirects.");
    }

    public async Task VerifyDownload(Stream input, string path, IProgress<int> progress, CancellationToken token)
    {
        using var output = new FileStream(path, FileMode.CreateNew, FileAccess.Write, FileShare.None, 81920, true);
        using var hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
        var buffer = new byte[81920];
        long total = 0;
        int count, percent = 0;
        while ((count = await input.ReadAsync(buffer, token)) != 0)
        {
            total += count;
            if (total > Size) throw new InvalidDataException("Unexpected download size.");
            hash.AppendData(buffer, 0, count);
            await output.WriteAsync(buffer.AsMemory(0, count), token);
            int current = (int)(100 * total / Size);
            if (current != percent) progress.Report(percent = current);
        }
        if (total != Size || !Convert.ToHexString(hash.GetHashAndReset()).Equals(Digest, StringComparison.OrdinalIgnoreCase))
            throw new InvalidDataException("The download failed verification. Please try again.");
    }
}
