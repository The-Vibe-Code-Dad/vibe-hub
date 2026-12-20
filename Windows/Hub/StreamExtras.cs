using System.Net.Http;
using System.Security.Cryptography;
using System.Text.RegularExpressions;

// Per-launch options are strictly boolean. Browser data and the extension folder stay
// under this player. No downloaded JavaScript is ever executed in the Hub UI.
sealed class StreamExtras
{
    static readonly string assets = Path.Combine(Env.Root, "ui");
    static readonly HttpClient client = new(new HttpClientHandler { AllowAutoRedirect = false })
    {
        Timeout = TimeSpan.FromSeconds(12),
        MaxResponseContentBufferSize = 8 * 1024 * 1024
    };
    static readonly string[] keys = ["ads", "sponsor", "chapters", "bttv", "clean", "dim", "skipIntro", "shorts", "autoNext"];
    static readonly string[] domains = JsonSerializer.Deserialize<string[]>(File.ReadAllText(Path.Combine(assets, "stream-ads.json")))!;
    readonly Dictionary<string, bool> settings;
    readonly string root;
    public string Bttv = "";
    public bool Enabled => settings.Values.Any(v => v);
    public StreamExtras(string folder, JsonNode? config, Uri uri)
    {
        root = folder;
        settings = keys.ToDictionary(k => k, k => config.B(k));
        if (!IsSite(uri, "twitch.tv")) settings["bttv"] = false;
        if (!IsSite(uri, "youtube.com")) settings["sponsor"] = false;
    }
    static bool IsSite(Uri uri, string domain) => uri.Scheme == "https" && (uri.Host == domain || uri.Host.EndsWith("." + domain, StringComparison.OrdinalIgnoreCase));
    static string Source(string name) => File.ReadAllText(Path.Combine(assets, "stream-" + name));
    string Features(bool native)
    {
        var opts = new Dictionary<string, bool>(settings) { { "native", native } };
        return Source("features.js").Trim() + "(" + JsonSerializer.Serialize(opts) + ");";
    }
    public async Task Prepare()
    {
        if (!settings["bttv"]) return;
        Directory.CreateDirectory(root);
        var copy = Path.Combine(root, "BetterTTV.js");
        if (!File.Exists(copy) || DateTime.UtcNow - File.GetLastWriteTimeUtc(copy) > TimeSpan.FromDays(1))
        {
            try
            {
                var body = await client.GetStringAsync("https://cdn.betterttv.net/betterttv.js");
                if (body.Length < 10000 || !body.Contains("NightDev") || !body.Contains("BetterTTV")) throw new IOException("Unexpected BetterTTV response.");
                File.WriteAllText(copy + ".new", body); File.Move(copy + ".new", copy, true);
            }
            catch (Exception ex) when (ex is IOException or HttpRequestException or OperationCanceledException)
            {
                if (!File.Exists(copy)) throw new IOException("BetterTTV could not load. Retry or turn it off in Media settings.");
            }
        }
        Bttv = File.ReadAllText(copy);
    }
    string? commands;
    bool videoOnly;
    void PublishControl(string action)
    {
        if (commands == null) return;
        var msg = new { pip = videoOnly, action, time = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds(), key = Guid.NewGuid().ToString("N") };
        File.WriteAllText(commands + ".tmp", JsonSerializer.Serialize(msg)); File.Move(commands + ".tmp", commands, true);
    }
    public bool Transport(string action)
    {
        if (commands == null || action is not ("pause" or "play" or "toggle")) return false;
        PublishControl(action); return true;
    }
    public void Picture(bool on, CoreWebView2? core)
    {
        if (videoOnly == on) return;
        videoOnly = on;
        try
        {
            if (core != null) ApplyPicture(core);
            else PublishControl("");
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { Env.Log(e); }
    }
    // The website receives only a layout choice. It can't issue Hub commands.
    async void ApplyPicture(CoreWebView2 core)
    {
        try
        {
            string js = """
   (()=>{
    const showPicture=RENDER;
    const root=document.documentElement;
    if(!root)return;
    if(!ENABLED){root.removeAttribute('data-vibe-paired');showPicture(false);return}
    const session=performance.now().toString();
    root.setAttribute('data-vibe-paired',session);
    function draw(){
     if(root.getAttribute('data-vibe-paired')!==session){clearInterval(timer);return}
     const videos=[...document.querySelectorAll('video')].filter(v=>v.videoWidth>0&&!v.ended&&v.getBoundingClientRect().width>70);
     showPicture(true,videos.find(v=>!v.paused)||videos[0])
    }
    const timer=setInterval(draw,450);draw()
   })()
   """;
            await core.ExecuteScriptAsync(js.Replace("RENDER", Source("picture.js")).Replace("ENABLED", videoOnly ? "true" : "false"));
        }
        catch (Exception e) when (e is IOException or InvalidOperationException or System.Runtime.InteropServices.COMException or OperationCanceledException or UnauthorizedAccessException) { Env.Log(e); }
    }
    public string? Extension(string browser, bool compact = true)
    {
        if (browser is not ("Brave" or "Edge" or "Chromium"))
        {
            if (Enabled) throw new IOException("This browser needs to open without VibeHub extras.");
            return null;
        }
        var dir = Path.Combine(root, "Extras-" + browser);
        // Playback state is read only in the dedicated streaming profile.
        Directory.CreateDirectory(dir);
        void Write(string name, string body) => File.WriteAllText(Path.Combine(dir, name), body);
        var manifest = JsonNode.Parse(Source("manifest.json"))!.AsObject();
        if (!settings["sponsor"]) manifest.Remove("host_permissions");
        if (compact) { commands = Path.Combine(dir, "transport.json"); Write("transport.json", "{}"); }
        if (!settings["ads"]) { manifest.Remove("permissions"); manifest.Remove("declarative_net_request"); }
        if (Bttv == "") manifest["content_scripts"]!.AsArray().RemoveAt(1);
        var rules = new[] { new { id = 1, priority = 1, action = new { type = "block" }, condition = new { requestDomains = domains, excludedResourceTypes = new[] { "main_frame" } } } };
        Write("rules.json", JsonSerializer.Serialize(rules));
        Write("worker.js", (compact ? Source("transport.js") : "") + "\n" + (settings["sponsor"] ? Source("worker.js") : ""));
        Write("features.js", Enabled ? Features(false) : "");
        Write("betterttv.js", Bttv);
        Write("watch.js", "const compact=" + (compact ? "true" : "false") + ",showPicture=" + Source("picture.js") + ";\n" + Source("playback.js"));
        manifest["content_scripts"]!.AsArray().Add(JsonSerializer.SerializeToNode(new
        {
            matches = new[] { "http://*/*", "https://*/*" },
            js = new[] { "watch.js" },
            run_at = "document_idle"
        }));
        Write("manifest.json", manifest.ToJsonString());
        return dir;
    }
    public async Task Attach(CoreWebView2 core)
    {
        core.NavigationCompleted += (_, _) => { if (videoOnly) ApplyPicture(core); };
        if (!Enabled) return;
        if (settings["ads"])
        {
            core.AddWebResourceRequestedFilter("*", CoreWebView2WebResourceContext.All);
            core.WebResourceRequested += (_, e) =>
            {
                if (e.ResourceContext == CoreWebView2WebResourceContext.Document || !Uri.TryCreate(e.Request.Uri, UriKind.Absolute, out var req)) return;
                if (domains.Any(d => req.Host == d || req.Host.EndsWith("." + d, StringComparison.OrdinalIgnoreCase)))
                    e.Response = core.Environment.CreateWebResourceResponse(null, 403, "Blocked", "Content-Length: 0");
            };
        }
        if (settings["sponsor"]) core.NavigationStarting += (_, _) => { lastId = ""; nextCheck = 0; };
        string js = "if(window===top&&location.protocol==='https:'){document.addEventListener('DOMContentLoaded',()=>{\n" +
         Features(true) + "},{once:true});}";
        await core.AddScriptToExecuteOnDocumentCreatedAsync(js);
        if (Bttv != "") await core.AddScriptToExecuteOnDocumentCreatedAsync("if(window===top&&location.protocol==='https:'&&/(^|\\.)twitch\\.tv$/.test(location.hostname)){document.addEventListener('DOMContentLoaded',()=>{\n" + Bttv + "\n},{once:true});}");
    }
    string lastId = "";
    long nextCheck;
    bool checking;
    public async void Refresh(WebView2 view)
    {
        if (!settings["sponsor"] || checking || view.IsDisposed || view.Source is not { } uri || !IsSite(uri, "youtube.com")) return;
        var match = Regex.Match(uri.PathAndQuery, @"(?:[?&]v=|^/(?:shorts|embed|live)/)([a-zA-Z0-9_-]{11})(?:[?&/]|$)");
        if (!match.Success) { lastId = ""; return; }
        var id = match.Groups[1].Value;
        if (id == lastId && Environment.TickCount64 < nextCheck) return;
        checking = true; lastId = id; nextCheck = Environment.TickCount64 + 300000;
        try
        {
            var prefix = Convert.ToHexString(SHA256.HashData(Encoding.ASCII.GetBytes(id)))[..4].ToLowerInvariant();
            string data;
            try
            {
                using var response = await client.GetAsync("https://sponsor.ajay.app/api/skipSegments/" + prefix + "?category=sponsor&category=intro&category=outro&category=selfpromo");
                if (response.StatusCode == System.Net.HttpStatusCode.NotFound) data = "[]";
                else
                {
                    response.EnsureSuccessStatusCode();
                    var raw = await response.Content.ReadAsStringAsync();
                    data = raw.Length <= 2000000 && JsonNode.Parse(raw) is JsonArray rows ? rows.ToJsonString() : "null";
                }
            }
            catch { data = "null"; nextCheck = Environment.TickCount64 + 60000; }
            if (!view.IsDisposed && view.Source == uri)
            {
                var sent = await view.CoreWebView2.ExecuteScriptAsync("(()=>{if(typeof window.__vibeSegments!=='function')return false;window.__vibeSegments(" + JsonSerializer.Serialize(id) + "," + data + ");return true})()");
                if (sent != "true") nextCheck = Environment.TickCount64 + 4000;
            }
            else lastId = "";
        }
        catch { nextCheck = Environment.TickCount64 + 60000; }
        finally { checking = false; }
    }
}
