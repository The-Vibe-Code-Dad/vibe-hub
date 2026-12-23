using System.Net;
using System.Net.Sockets;

// The local TV frontend exchanges assets, feed preferences and narrow playback
// reports via Grayjay's -proxy. Grayjay owns sources, accounts and playback.
sealed class GrayjayView : IDisposable
{
    public readonly GrayjayPlayback Playback = new();
    public static string Folder => Path.Combine(Env.Local, "Programs", "Grayjay");
    public static string App => Path.Combine(Folder, "Grayjay.exe");
    public static string Renderer => Path.Combine(Folder, "cef", "justcefnative.exe");
    public static bool Linked(string player) => player != "" && Env.Load("grayjay.json").S("player") == player;
    static readonly System.Net.Http.HttpClient updates = new(new System.Net.Http.HttpClientHandler { AllowAutoRedirect = false })
    {
        Timeout = TimeSpan.FromSeconds(6),
        MaxResponseContentBufferSize = 2048
    };
    public static async Task<object> VersionInfo()
    {
        int installed = 0, latest = 0;
        try
        {
            installed = JsonNode.Parse(File.ReadAllText(Path.Combine(Folder, "AppVersion.json")))?["Version"]?.GetValue<int>() ?? 0;
            if (installed > 0 && File.Exists(App))
            {
                var result = await updates.GetStringAsync("https://updater.grayjay.app/Apps/Grayjay.Desktop/VersionLast.json");
                int.TryParse(result.Trim(), out latest);
            }
        }
        catch (Exception ex) when (ex is IOException or JsonException or InvalidOperationException or System.Net.Http.HttpRequestException or OperationCanceledException) { }
        return new { installed, latest };
    }
    public static string? Source(Uri u)
    {
        if (u.Scheme != "https" || !u.IsDefaultPort || u.UserInfo != "" || u.Fragment != "") return null;
        if (GrayjayCatalog.Source(u) is { } optional) return optional;
        if (u.PathAndQuery != "/") return null;
        return u.Host switch
        {
            "www.youtube.com" or "youtube.com" => "YouTube",
            "www.twitch.tv" or "twitch.tv" => "Twitch",
            "kick.com" or "www.kick.com" => "Kick",
            "grayjay.app" => "All",
            _ => null
        };
    }
    readonly TcpListener host = new(IPAddress.Loopback, 0);
    readonly string prefix = "/" + Guid.NewGuid().ToString("N") + "/web/";
    readonly Dictionary<string, (string type, byte[] data)> pages = new(StringComparer.Ordinal);
    readonly GrayjaySections sections;
    readonly string editKey = "vibe-sections/" + Guid.NewGuid().ToString("N");
    readonly string index;
    int sequence;
    volatile byte[] feed = Encoding.UTF8.GetBytes("{}");
    string currentSource = "";
    string preferences = "";
    // Only these flags cross into the separate Grayjay client.
    public void Preferences(JsonNode? saved)
    {
        var p = saved as JsonObject;
        string json = JsonSerializer.Serialize(new
        {
            chatOverlay = p.B("chatOverlay"),
            start = p.B("start", true),
            large = p.B("large"),
            hideWatched = p.B("hideWatched"),
            shorts = p.B("shorts"),
            sponsor = p.B("sponsor"),
            chapters = p.B("sponsor") && p.B("chapters"),
            live = p.B("live", true),
            refresh = p.B("refresh", true)
        });
        if (preferences == json) return;
        preferences = json; Publish();
    }
    void Publish()
    {
        feed = JsonSerializer.SerializeToUtf8Bytes(new { seq = sequence, source = currentSource, options = JsonNode.Parse(preferences) });
    }
    public void SelectFeed(string source)
    {
        if (source is not ("YouTube" or "Twitch" or "Kick" or "All") && !GrayjayCatalog.Known(source)) throw new IOException("Choose a Grayjay source.");
        currentSource = source; sequence++; Publish();
    }
    readonly CancellationTokenSource stop = new();
    public string Origin => $"http://127.0.0.1:{((IPEndPoint)host.LocalEndpoint).Port}{prefix[..^5]}";
    public GrayjayView(string source, string player, JsonNode? options = null)
    {
        if (source is not ("YouTube" or "Twitch" or "Kick" or "All") && !GrayjayCatalog.Known(source)) throw new IOException("Choose a Grayjay source.");
        sections = new(player);
        currentSource = source; Preferences(options);
        string web = Path.Combine(Folder, "wwwroot", "web");
        if (!File.Exists(App) || !File.Exists(Renderer) || !File.Exists(Path.Combine(Folder, "Portable")) || !File.Exists(Path.Combine(web, "index.html")))
            throw new IOException("Grayjay Desktop is missing. Restore the portable installation in LocalAppData → Programs → Grayjay.");
        var html = File.ReadAllText(Path.Combine(web, "index.html"));
        if (!html.Contains("</head>") || !html.Contains("id=\"root\"")) throw new IOException("Grayjay changed its layout. Check for a VibeHub update.");
        foreach (var path in Directory.EnumerateFiles(Path.Combine(web, "assets")))
        {
            var type = Path.GetExtension(path) switch { ".css" => "text/css", ".js" => "application/javascript", ".woff2" => "font/woff2", ".png" => "image/png", ".svg" => "image/svg+xml", ".webp" => "image/webp", _ => "" };
            if (type != "" && !File.GetAttributes(path).HasFlag(FileAttributes.ReparsePoint))
                pages.Add("assets/" + Path.GetFileName(path), (type, File.ReadAllBytes(path)));
        }
        string asset(string name) => File.ReadAllText(Path.Combine(Env.Root, "ui", name));
        pages.Add("grayjay-tv.css", ("text/css", Encoding.UTF8.GetBytes(asset("grayjay-tv.css"))));
        var script = "(()=>{const showPicture=\n" + asset("stream-picture.js") + ";\nconst setupTVChat=\n" + asset("grayjay-chat.js") + ";\nconst setupTVSegments=\n" + asset("stream-features.js") + ";\nconst setupTVSections=\n" + asset("grayjay-sections.js") + ";\n" + asset("grayjay-tv.js") + "\n})();";
        pages.Add("grayjay-tv.js", ("application/javascript", Encoding.UTF8.GetBytes(script)));
        pages.Add("grayjay.png", ("image/png", File.ReadAllBytes(Path.Combine(Folder, "grayjay.png"))));
        var extra = $"<link rel=\"stylesheet\" href=\"/web/grayjay-tv.css\"><script src=\"/web/grayjay-tv.js\" data-feed=\"{source}\" data-options='{preferences}' data-save=\"/web/{editKey}\" data-sections='__TV_SECTIONS__'></script>";
        index = html.Replace("</head>", extra + "</head>");
        host.Start(12);
        _ = Serve(stop.Token);
    }
    async Task Serve(CancellationToken token)
    {
        while (!token.IsCancellationRequested) try
            {
                var client = await host.AcceptTcpClientAsync(token);
                _ = SendPage(client, token);
            }
            catch (Exception e) when (e is OperationCanceledException or ObjectDisposedException or SocketException) { break; }
    }
    async Task SendPage(TcpClient client, CancellationToken token)
    {
        using (client) using (var timeout = CancellationTokenSource.CreateLinkedTokenSource(token)) try
            {
                timeout.CancelAfter(6000);
                var ct = timeout.Token;
                var net = client.GetStream();
                byte[] buf = new byte[8192];
                int n = 0;
                while (n < buf.Length)
                {
                    int read = await net.ReadAsync(buf.AsMemory(n), ct);
                    if (read == 0) return;
                    n += read;
                    if (!Encoding.ASCII.GetString(buf, 0, n).Contains("\r\n\r\n")) continue;
                    var headers = Encoding.ASCII.GetString(buf, 0, n).Split("\r\n");
                    string[] req = headers[0].Split(' ');
                    if (req.Length != 3 || req[0] != "GET" || !req[1].StartsWith(prefix, StringComparison.Ordinal)) return;
                    var key = req[1][prefix.Length..].Split('?')[0];
                    (string type, byte[] data) page;
                    const string report = "vibe-playback/";
                    if (key == "vibe-source.json") page = ("application/json", feed);
                    else if (key == editKey)
                    {
                        // Grayjay forwards /web as GET requests with the original headers.
                        const string field = "X-Vibe-Sections:";
                        var value = headers.FirstOrDefault(h => h.StartsWith(field, StringComparison.OrdinalIgnoreCase));
                        page = ("application/json", JsonSerializer.SerializeToUtf8Bytes(new { saved = value != null && sections.Save(value[field.Length..].Trim()) }));
                    }
                    else if (key.StartsWith(report, StringComparison.Ordinal) && Playback.Report(key[report.Length..]) is { } reply)
                        page = ("application/json", reply);
                    else if (!pages.TryGetValue(key, out page))
                    {
                        if (key != "index.html" && (key.Contains('/') || key.Contains('.'))) { await net.WriteAsync("HTTP/1.1 404 Not Found\r\nContent-Length: 0\r\nConnection: close\r\n\r\n"u8.ToArray(), ct); return; }
                        page = ("text/html", Encoding.UTF8.GetBytes(index.Replace("__TV_SECTIONS__", sections.Json)));
                    }
                    var head = Encoding.ASCII.GetBytes($"HTTP/1.1 200 OK\r\nContent-Type: {page.type}\r\nContent-Length: {page.data.Length}\r\nCache-Control: no-store\r\nConnection: close\r\n\r\n");
                    await net.WriteAsync(head, ct); await net.WriteAsync(page.data, ct); return;
                }
            }
            catch (Exception e) when (e is IOException or SocketException or OperationCanceledException or ObjectDisposedException) { }
    }
    public void Dispose() { Playback.Reset(); stop.Cancel(); host.Stop(); stop.Dispose(); }
}
partial class Hub
{
    // VibeHub owns the playback surface. Only the verified renderer started by
    // this session can be hosted here. Browser storage and updates stay in Grayjay.
    sealed class GrayjaySurface : Form
    {
        [DllImport("user32")] static extern int GetWindowLongW(nint h, int index);
        [DllImport("user32")] static extern int SetWindowLongW(nint h, int index, int style);
        [DllImport("user32")] static extern nint SetParent(nint child, nint parent);
        [DllImport("user32")] static extern nint GetParent(nint child);
        [DllImport("user32")] static extern nint SetFocus(nint child);
        [DllImport("user32")] static extern bool SetWindowPos(nint h, nint z, int x, int y, int width, int height, uint flags);
        [DllImport("user32")] static extern bool IsHungAppWindow(nint h);
        public nint Child { get; private set; }
        protected override bool ShowWithoutActivation => Child == 0;
        int renderer, style;
        readonly Action stop;
        public GrayjaySurface(Hub hub, Action stopPlayer)
        {
            stop = stopPlayer;
            resizeWarning = () => hub.VideoNotice("Grayjay couldn’t resize the picture. Try another size in Vibe Guide.");
            Text = "VibeHub · Grayjay"; Icon = hub.Icon;
            FormBorderStyle = FormBorderStyle.None; StartPosition = FormStartPosition.Manual;
            BackColor = Color.FromArgb(15, 17, 22); Bounds = Screen.FromControl(hub).Bounds;
            FormClosing += (_, e) => { if (e.CloseReason == CloseReason.UserClosing && Child != 0) { e.Cancel = true; stop(); } };
            Activated += (_, _) => { if (Child != 0) BeginInvoke(FocusContent); };
            ClientSizeChanged += (_, _) => FitContent();
        }
        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            if (Child != 0) return;
            using var font = new Font("Segoe UI", 24, FontStyle.Bold);
            TextRenderer.DrawText(e.Graphics, "Grayjay", font, ClientRectangle, Color.FromArgb(165, 228, 255), TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
        }
        public bool Bound(int pid) => !IsDisposed && IsHandleCreated && Child != 0 && renderer == pid && Native.Pid(Child) == pid && GetParent(Child) == Handle;
        public void Attach(GuideWindow win)
        {
            if (!win.ReadyForPlay || Child != 0) throw new IOException("Grayjay is still opening.");
            renderer = win.Pid;
            var h = win.H;
            if (Native.IsIconic(h) || Native.IsZoomed(h)) Native.ShowWindow(h, 9);
            style = GetWindowLongW(h, -16);
            if (style == 0 || !win.Valid) throw new IOException("The player has closed.");
            // Remove WS_POPUP and the desktop frame before making the surface a child.
            SetWindowLongW(h, -16, (style & ~unchecked((int)0x80C40000)) | 0x40000000);
            SetParent(h, Handle);
            if (GetParent(h) != Handle)
            {
                if (win.Valid) SetWindowLongW(h, -16, style);
                throw new IOException("Windows could not host Grayjay inside VibeHub.");
            }
            Child = h; FitContent();
        }
        [DllImport("user32")] static extern bool GetWindowRect(nint h, out RectangleEdges box);
        [StructLayout(LayoutKind.Sequential)] struct RectangleEdges { public int x, y, right, bottom; }
        public bool Fits => Bound(renderer) && GetWindowRect(Child, out var r) &&
          Rectangle.FromLTRB(r.x, r.y, r.right, r.bottom) == RectangleToScreen(ClientRectangle);
        int fitRevision;
        void FitContent()
        {
            int revision = ++fitRevision;
            if (Child == 0 || WindowState == FormWindowState.Minimized || !Bound(renderer)) return;
            var child = Child;
            bool Fit() => !IsHungAppWindow(child) && SetWindowPos(child, 0, 0, 0, ClientSize.Width, ClientSize.Height, 0x74) && Fits;
            if (!Fit()) _ = Retry();
            async Task Retry()
            {
                for (int i = 0; i < 6; i++)
                {
                    await Task.Delay(140 * (i + 1));
                    if (revision != fitRevision || child != Child || !Bound(renderer) || WindowState == FormWindowState.Minimized || Fits || Fit()) return;
                }
                resizeWarning();
            }
        }
        readonly Action resizeWarning;
        public void FocusContent()
        {
            if (Bound(renderer) && Native.GetForegroundWindow() == Handle && !IsHungAppWindow(Child)) SetFocus(Child);
        }
        sealed class InsetAnchor : Form
        {
            public InsetAnchor()
            {
                ShowInTaskbar = false; FormBorderStyle = FormBorderStyle.None; Opacity = 0; Size = new Size(1, 1);
            }
            protected override bool ShowWithoutActivation => true;
        }
        public bool EnsureInset(GuideWindow? game = null)
        {
            if (!Bound(renderer) || Native.IsIconic(Handle)) return false;
            var surface = new GuideWindow(Handle);
            bool Ready() => surface.Top && (game == null || !game.Valid || surface.Above(game));
            if (Ready()) return true;
            // A hosted renderer can change the native topmost flag independently
            // of Form.TopMost. Rebuild only our surface's position in the stack.
            const uint flags = 0x213; // keep activation, size, position and owner order
            using var anchor = new InsetAnchor();
            anchor.Show(); anchor.TopMost = true;
            for (int pass = 0; pass < 3 && Bound(renderer); pass++)
            {
                if (pass > 0) SetWindowPos(Handle, -2, 0, 0, 0, 0, flags);
                SetWindowPos(Handle, -1, 0, 0, 0, 0, flags);
                if (Ready()) return true;
                SetWindowPos(Handle, anchor.Handle, 0, 0, 0, 0, flags);
                if (Ready()) return true;
            }
            return false;
        }
        public void Release()
        {
            if (Bound(renderer))
            {
                var w = Child; Child = 0; SetParent(w, 0);
                if (Native.Pid(w) == renderer) SetWindowLongW(w, -16, style);
            }
            Dispose();
        }
    }
    GrayjaySurface? tvSurface;
    bool BoundGrayjay => grayjay != null && grayjayHost?.HasExited == false && browser?.HasExited == false &&
     tvSurface?.Bound(browser.Id) == true && mediaHwnd == tvSurface.Handle;
    void FillGrayjay(GuideWindow win)
    {
        if (BoundGrayjay && win.H == mediaHwnd && win.Valid) win.Position(Screen.FromControl(this).Bounds, false);
    }
    GrayjayView? grayjay;
    Process? grayjayHost;
    int playerFocusRequest;
    void FocusGrayjay(GuideWindow window)
    {
        int request = ++playerFocusRequest;
        window.Foreground(); tvSurface?.FocusContent();
        // A WebView redraw following a controller selection can put Hub back in
        // front. Retry only while Hub still owns focus and the same player is live.
        async Task CheckFocus()
        {
            await Task.Delay(250);
            if (request != playerFocusRequest || IsDisposed || Disposing || mediaControlsOpen || switching ||
               grayjay == null || grayjayHost?.HasExited != false || !OwnVideo(window) || Native.GetForegroundWindow() != Handle) return;
            try { window.Foreground(); tvSurface?.FocusContent(); } catch (IOException e) { Env.Log(e); }
        }
        _ = CheckFocus();
    }
    object ReturnToGrayjay(string source, string service)
    {
        if (mediaLoading || closingMedia) throw new IOException("Grayjay is starting or closing. Try again in a moment.");
        if (grayjay == null || grayjayHost?.HasExited != false || browser?.HasExited != false ||
           !BoundGrayjay || mediaOwner != currentPlayer || !GrayjayView.Linked(currentPlayer))
            throw new IOException("Grayjay is unavailable for this player.");
        var win = new GuideWindow(mediaHwnd);
        if (!OwnVideo(win)) throw new IOException("Grayjay closed. Open it again.");
        Env.Signal("HideBoard");
        grayjay.SelectFeed(source);
        guideService = service; mediaHost = source == "All" ? "Grayjay TV" : GrayjayCatalog.Known(source) ? service : source;
        mediaControlsOpen = false;
        if (!PlayingPair && parkedVideo == "") FillGrayjay(win);
        FocusGrayjay(win); CheckPlayerPause();
        return new { engine = "Grayjay", note = "", reused = true };
    }
    void ReleaseGrayjay()
    {
        playerFocusRequest++;
        tvSurface?.Release(); tvSurface = null;
        grayjay?.Dispose(); grayjay = null;
        grayjayHost?.Dispose(); grayjayHost = null;
    }
    static (Process process, GuideWindow window)? GrayjayWindow(Process parent)
    {
        var tree = GuideAudio.Tree(parent.Id);
        foreach (var win in GuideWindow.List().Where(w => tree.Contains(w.Pid) && w.Name.Equals("justcefnative", StringComparison.OrdinalIgnoreCase) && w.Title.StartsWith("Grayjay") && w.ReadyForPlay))
        {
            Process? p = null;
            try
            {
                p = Process.GetProcessById(win.Pid);
                if (p.StartTime >= parent.StartTime && win.Valid && string.Equals(p.MainModule?.FileName, GrayjayView.Renderer, StringComparison.OrdinalIgnoreCase))
                {
                    var match = p; p = null; return (match, win);
                }
            }
            catch (Exception e) when (e is ArgumentException or InvalidOperationException or System.ComponentModel.Win32Exception) { }
            finally { p?.Dispose(); }
        }
        return null;
    }
    async Task<object> OpenGrayjay(Uri url, bool pair)
    {
        if (!GrayjayView.Linked(currentPlayer) || GrayjayView.Source(url) is not { } source)
            throw new IOException("Grayjay is available only for this player’s linked services.");
        foreach (var p in Process.GetProcessesByName("Grayjay")) using (p)
        {
            if (!p.HasExited && string.Equals(p.MainModule?.FileName, GrayjayView.App, StringComparison.OrdinalIgnoreCase))
                throw new IOException("Close the open Grayjay window before launching it from VibeHub.");
        }
        try
        {
            grayjay = new GrayjayView(source, currentPlayer, Profiles.Get(Profiles.Read(), currentPlayer)["grayjayOptions"]);
            tvSurface = new GrayjaySurface(this, StopMedia); tvSurface.Show();
            var start = new ProcessStartInfo(GrayjayView.App) { UseShellExecute = false, WorkingDirectory = GrayjayView.Folder };
            start.ArgumentList.Add("-proxy"); start.ArgumentList.Add(grayjay.Origin);
            grayjayHost = Process.Start(start) ?? throw new IOException("Grayjay could not start.");
            for (int i = 0; i < 150 && !grayjayHost.HasExited; i++)
            {
                if (GrayjayWindow(grayjayHost) is { } found)
                {
                    try { tvSurface.Attach(found.window); }
                    catch
                    {
                        if (found.window.Valid) PostMessageW(found.window.H, 0x10, 0, 0);
                        found.process.Dispose(); throw;
                    }
                    var win = new GuideWindow(tvSurface.Handle);
                    browser = found.process; scheme = "Grayjay"; mediaHost = source == "All" ? "Grayjay TV" : GrayjayCatalog.Known(source) ? guideService : source;
                    RegisterMedia(win.H);
                    FillGrayjay(win);
                    mediaControlsOpen = false; FocusGrayjay(win);
                    return new { engine = "Grayjay", note = "" };
                }
                await Task.Delay(120);
            }
            throw new IOException("Grayjay didn’t open. Check for an update and try again.");
        }
        finally { if (browser == null) ReleaseGrayjay(); }
    }
}
