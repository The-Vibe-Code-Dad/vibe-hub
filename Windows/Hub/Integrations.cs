using System.Security.Cryptography;
using System.Net.Http;
using System.Text.RegularExpressions;

partial class Hub
{
    // Only the host handles persisted secrets. Player exports never include this store.
    static readonly string[] Providers = ["grid", "screen", "retro", "discord"];
    static string Connection(string player, string provider)
    {
        if (!Providers.Contains(provider)) throw new IOException("Unknown connection.");
        return Path.Combine(Profiles.Folder(player), "connection-" + provider + ".bin");
    }
    static string[] Credentials(string player, string provider)
    {
        var path = Connection(player, provider);
        if (!File.Exists(path)) return [];
        try
        {
            byte[] raw = ProtectedData.Unprotect(File.ReadAllBytes(path), Encoding.UTF8.GetBytes(player + ":" + provider), DataProtectionScope.CurrentUser);
            try { return JsonSerializer.Deserialize<string[]>(raw) ?? []; } finally { CryptographicOperations.ZeroMemory(raw); }
        }
        catch { throw new IOException("Reconnect this provider in Settings → Integrations."); }
    }
    static void Connect(string player, string provider, string[] fields)
    {
        var path = Connection(player, provider);
        int n = provider switch { "retro" => 2, "screen" => 4, _ => 1 };
        if (fields.Length != n || fields.Any(x => x == null || x.Length > 512 || x.Any(char.IsControl)) ||
          fields.Take(provider == "screen" ? 2 : n).Any(string.IsNullOrWhiteSpace) ||
          provider == "screen" && string.IsNullOrWhiteSpace(fields[2]) != string.IsNullOrWhiteSpace(fields[3]) ||
          provider == "discord" && !Regex.IsMatch(fields[0], @"^[0-9]{16,21}$")) throw new IOException("Check all required fields.");
        var raw = JsonSerializer.SerializeToUtf8Bytes(fields);
        try
        {
            var blob = ProtectedData.Protect(raw, Encoding.UTF8.GetBytes(player + ":" + provider), DataProtectionScope.CurrentUser);
            File.WriteAllBytes(path + ".new", blob); File.Move(path + ".new", path, true);
        }
        catch { throw new IOException("Windows could not protect this connection."); }
        finally { CryptographicOperations.ZeroMemory(raw); }
    }
    static object ConnectionState(string owner)
    {
        var flags = Providers.Where(k => File.Exists(Connection(owner, k))).ToArray();
        var ra = flags.Contains("retro") ? Credentials(owner, "retro") : [];
        return new { saved = flags, retroUser = ra.FirstOrDefault() ?? "", storage = "Windows account", sharing = Sharing(owner) };
    }
    static string Consent(string owner) => Path.Combine(Profiles.Folder(owner), "discord-enabled");
    static bool Sharing(string owner) => File.Exists(Consent(owner)) && File.Exists(Connection(owner, "discord"));
    static readonly HttpClient catalogueClient = new(new HttpClientHandler { AllowAutoRedirect = false, UseCookies = false, AutomaticDecompression = System.Net.DecompressionMethods.All })
    {
        Timeout = TimeSpan.FromSeconds(16),
        MaxResponseContentBufferSize = 12 * 1024 * 1024
    };
    static readonly HttpClient indexClient = new(new HttpClientHandler { AllowAutoRedirect = false, UseCookies = false, AutomaticDecompression = System.Net.DecompressionMethods.All })
    {
        Timeout = TimeSpan.FromSeconds(40),
        MaxResponseContentBufferSize = 24 * 1024 * 1024
    };
    static async Task<byte[]> GetCatalogue(string url, string key = "", bool index = false)
    {
        try
        {
            using var req = new HttpRequestMessage(HttpMethod.Get, url);
            req.Headers.UserAgent.ParseAdd("VibeHub/" + typeof(Hub).Assembly.GetName().Version!.ToString(3));
            if (key != "") req.Headers.Authorization = new("Bearer", key);
            using var response = await (index ? indexClient : catalogueClient).SendAsync(req);
            if (response.StatusCode == System.Net.HttpStatusCode.NotFound) return [];
            if ((int)response.StatusCode is 401 or 403 or 429) throw new InvalidDataException();
            response.EnsureSuccessStatusCode();
            return await response.Content.ReadAsByteArrayAsync();
        }
        catch (InvalidDataException) { throw new IOException("Access denied or rate limit reached. Check credentials or retry later."); }
        catch { throw new IOException("Artwork service unavailable. Try again later."); }
    }
    static string Enc(string x) => Uri.EscapeDataString(x);
    static string SimpleId(string id) => Regex.IsMatch(id, "^[0-9]{1,12}$") ? id : throw new IOException("Invalid game ID.");
    static string Album(string repo) => Regex.IsMatch(repo, "^[a-zA-Z0-9_.-]{2,96}$") && !repo.Contains("..") ? repo : throw new IOException("Invalid catalogue.");
    static string ScreenQuery(string[] c)
    {
        if (c.Length != 4) throw new IOException("Set up ScreenScraper first.");
        return "devid=" + Enc(c[0]) + "&devpassword=" + Enc(c[1]) + "&softname=VibeHub&output=json" + (c[2] == "" ? "" : "&ssid=" + Enc(c[2]) + "&sspassword=" + Enc(c[3]));
    }
    const string ScreenApi = "https://api.screenscraper.fr/api2/";
    static IEnumerable<JsonNode> Rows(JsonNode? n) => n is JsonArray a ? a.OfType<JsonObject>() : [];
    static string LocalText(JsonNode? n, string field, params string[] order) => Rows(n).OrderBy(x => Array.IndexOf(order, x.S(field).ToLowerInvariant()) is >= 0 and var rank ? rank : 50).Select(x => x.S("text")).FirstOrDefault(x => x != "") ?? "";
    static object ScreenRows(JsonNode? root)
    {
        var games = root?["response"]?["jeux"];
        if (games is not JsonArray) throw new IOException("ScreenScraper could not search. Check your developer and account credentials.");
        return Rows(games).Take(25).Select(x => new
        {
            id = x.S("id"),
            name = LocalText(x["noms"], "region", "us", "wor", "eu", "ss", "jp"),
            names = Rows(x["noms"]).Select(n => n.S("text")).ToArray(),
            system = x["systeme"].S("id"),
            platform = x["systeme"].S("text"),
            desc = LocalText(x["synopsis"], "langue", "en", "fr"),
            media = Rows(x["medias"]).Where(m => m.S("parent") is "" or "jeu").Select(m => new { type = m.S("type"), region = m.S("region") }).ToArray()
        }).ToArray();
    }
    static async Task<object> CatalogueQuery(string owner, string cmd, JsonNode d)
    {
        string query = d.S("term").Trim(), id = d.S("value"), url, token = "";
        if (query.Length > 256 || query.Any(char.IsControl)) throw new IOException("Use a shorter game title.");
        const string sg = "https://www.steamgriddb.com/api/v2/";
        switch (cmd)
        {
            case "index": url = "https://api.github.com/repos/libretro-thumbnails/" + Album(id) + "/git/trees/master?recursive=1"; break;
            case "steam": url = "https://store.steampowered.com/api/storesearch/?l=english&cc=US&term=" + Enc(query); break;
            case "info": url = "https://store.steampowered.com/api/appdetails?l=english&appids=" + SimpleId(id); break;
            case "screen":
                url = ScreenApi + "jeuRecherche.php?" + ScreenQuery(Credentials(owner, "screen")) + "&recherche=" + Enc(query) + (id == "" ? "" : "&systemeid=" + SimpleId(id)); break;
            case "grid":
            case "grids":
            case "heroes":
            case "logos":
                token = Credentials(owner, "grid").FirstOrDefault() ?? throw new IOException("Set up SteamGridDB first.");
                url = sg + (cmd == "grid" ? "search/autocomplete/" + Enc(query) : cmd + "/game/" + SimpleId(id) + "?types=static&nsfw=false&humor=false&epilepsy=false&mimes=image%2Fpng,image%2Fjpeg" + (cmd == "grids" ? "&dimensions=600x900" : "")); break;
            default: throw new IOException("Unknown catalogue.");
        }
        var raw = await GetCatalogue(url, token, cmd == "index");
        if (raw.Length == 0) return Array.Empty<object>();
        try
        {
            var j = JsonNode.Parse(raw)!;
            if (cmd == "index")
            {
                var labels = Rows(j["tree"]).Select(x => x.S("path")).Where(x => x.StartsWith("Named_Boxarts/") && x.EndsWith(".png") && x.Length <= 300).Select(x => x[14..^4]).ToArray();
                if (labels.Length > 0 && !j.B("truncated")) RomCovers.Remember(id, labels);
                return labels;
            }
            return cmd switch
            {
                "screen" => ScreenRows(j),
                "steam" => j["items"] ?? new JsonArray(),
                "info" => j[id]?["data"] ?? new JsonObject(),
                _ => j["data"] is JsonArray list ? list : throw new IOException("Check your SteamGridDB API key.")
            };
        }
        catch (IOException) { throw; }
        catch { throw new IOException("The catalogue returned invalid data. Check the connection."); }
    }
    static string ImageUrl(string owner, JsonNode d)
    {
        string url = d.S("url");
        if (d.S("source") == "libretro")
        {
            if (url.Length is < 1 or > 296 || url.IndexOfAny(['/', '\\']) >= 0 || url.Any(char.IsControl)) throw new IOException("Invalid cover.");
            return "https://raw.githubusercontent.com/libretro-thumbnails/" + Album(d.S("repo")) + "/master/Named_Boxarts/" + Enc(url) + ".png";
        }
        if (d.S("source") == "screen")
        {
            if (!Regex.IsMatch(url, @"^(box-2D|box-3D|wheel|wheel-hd|fanart|marquee|ss|sstitle)(-[A-Za-z0-9]{1,8})?$", RegexOptions.IgnoreCase)) throw new IOException("Unknown media type.");
            return ScreenApi + "mediaJeu.php?" + ScreenQuery(Credentials(owner, "screen")) + "&jeuid=" + SimpleId(d.S("value")) + "&media=" + Enc(url);
        }
        if (url.Length < 2049 && Uri.TryCreate(url, UriKind.Absolute, out var uri) && uri.Scheme == "https" && uri.IsDefaultPort && uri.UserInfo == "" &&
          (Regex.IsMatch(uri.Host, @"^cdn[0-9]*\.steamgriddb\.com$") || uri.Host.EndsWith(".steamstatic.com", StringComparison.Ordinal) || uri.Host.EndsWith(".steamcontent.com", StringComparison.Ordinal))) return uri.AbsoluteUri;
        throw new IOException("Untrusted image address.");
    }
    readonly Dictionary<string, (byte[] bytes, string type)> previewsOnline = new();
    int onlineGeneration;
    readonly DiscordStatus discordStatus = new();
    void ClearConnections() { onlineGeneration++; previewsOnline.Clear(); discordStatus.Clear(); }
    async Task<object> OnlineTools(JsonNode d)
    {
        var owner = currentPlayer; var epoch = onlineGeneration;
        bool CurrentOwner() => owner != "" && owner == currentPlayer && epoch == onlineGeneration;
        var provider = d.S("provider"); var cmd = d.S("cmd");
        switch (cmd)
        {
            case "status": return ConnectionState(owner);
            case "put":
            case "forget":
                {
                    string path = Connection(owner, provider);
                    if (cmd == "put") Connect(owner, provider, d["fields"]?.Deserialize<string[]>() ?? []);
                    else File.Delete(path);
                    if (provider == "discord") { File.Delete(Consent(owner)); discordStatus.Clear(); }
                    return ConnectionState(owner);
                }
            case "share":
                if (d.B("enabled") && File.Exists(Connection(owner, "discord"))) File.WriteAllText(Consent(owner), "1");
                else { File.Delete(Consent(owner)); discordStatus.Clear(); }
                return ConnectionState(owner);
            case "presence":
                {
                    if (!Sharing(owner) || d.S("title") == "") { discordStatus.Clear(); return "Off"; }
                    return await discordStatus.Show(Credentials(owner, "discord").First(), d.S("title"), d.S("platform"));
                }
            case "sync":
                {
                    var ra = Credentials(owner, "retro");
                    if (ra.Length != 2) throw new IOException("Connect RetroAchievements first.");
                    return new { user = ra[0], progress = await Achievements(new JsonObject { { "user", ra[0] }, { "token", ra[1] }, { "raId", d.S("value") } }) };
                }
            case "site":
                {
                    string link = provider switch { "retro" => "https://retroachievements.org/settings", "discord" => "https://discord.com/developers/applications", "grid" => "https://www.steamgriddb.com/profile/preferences/api", "screen" => "https://www.screenscraper.fr/webapi2.php", _ => throw new IOException("Unknown service.") };
                    Env.Start(link); return true;
                }
            case "picture":
                {
                    var bytes = await GetCatalogue(ImageUrl(owner, d));
                    if (!CurrentOwner() || bytes.Length < 24) return false;
                    string ext = bytes.AsSpan(0, 8).SequenceEqual(new byte[] { 137, 80, 78, 71, 13, 10, 26, 10 }) ? "png" : bytes[0] == 255 && bytes[1] == 216 && bytes[2] == 255 ? "jpg" : "";
                    if (ext == "") return false;
                    bool valid = await Task.Run(() =>
                    {
                        try
                        {
                            using var stream = new MemoryStream(bytes); using var image = Image.FromStream(stream, false, false);
                            return image.Width >= 32 && image.Height >= 24 && (long)image.Width * image.Height <= 26000000;
                        }
                        catch { return false; }
                    });
                    if (!valid || !CurrentOwner()) return false;
                    string key = Guid.NewGuid().ToString("N");
                    while (previewsOnline.Count >= 4) previewsOnline.Remove(previewsOnline.Keys.First());
                    previewsOnline[key] = (bytes, ext);
                    return new { key, src = d.B("preview") ? "data:image/" + (ext == "jpg" ? "jpeg" : "png") + ";base64," + Convert.ToBase64String(bytes) : "" };
                }
            case "keep":
                {
                    if (!previewsOnline.Remove(d.S("value"), out var p)) throw new IOException("Preview expired. Select the image again.");
                    string filename = Convert.ToHexString(SHA256.HashData(p.bytes))[..32].ToLowerInvariant() + "." + p.type;
                    string path = Path.Combine(assets, filename);
                    if (!File.Exists(path))
                    {
                        var temp = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
                        try { File.WriteAllBytes(temp, p.bytes); File.Move(temp, path, true); } finally { File.Delete(temp); }
                    }
                    custom[filename] = path; return "/media/" + filename;
                }
            default:
                {
                    var result = await CatalogueQuery(owner, cmd, d);
                    return CurrentOwner() ? result : Array.Empty<object>();
                }
        }
    }
}
