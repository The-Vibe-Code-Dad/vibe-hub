partial class Hub
{
    GuideWindow? guideGame, guideVideo, guideChat;
    string picture = "none", guideService = "", guideDisplay = "", guideOwner = "", guideWarning = "";
    int corner, size = 1;
    string showMode = "video";
    Screen guideScreen = Screen.PrimaryScreen!;
    readonly GuideCard guideCard = new();
    readonly GuideMusic guideMusic = new();
    readonly GuideAudio guideAudio = new();
    readonly Dictionary<string, Action> original = [];
    GameInputMarker? protectGame;
    bool guideSuspended;
    nint guideTarget;
    double gameShape = 16d / 9;
    bool HasGuideGame() => guideGame?.Valid == true || sessions.Any(s => Owns(s) && s.game.kind != "app" && s.proc != null && !s.needsCheck && !s.opening);
    static GuideWindow? WindowFor(GameSession s)
    {
        try
        {
            if (s.opening) return null;
            if (s.runtime != null) return !s.busy && !s.needsCheck && s.runtime.Valid ? s.runtime : null;
            if (s.busy || s.needsCheck || s.proc == null || s.proc.HasExited || s.game.kind == "app") return null;
            s.proc.Refresh();
            var h = s.slot != null ? s.native?.Window(s.proc) ?? RetroMenu.Window(s.proc) : s.proc.MainWindowHandle;
            if (h != 0 && Native.Pid(h) == s.proc.Id) return new GuideWindow(h);
        }
        catch { }
        return null;
    }
    void SetGame(GuideWindow? w)
    {
        if (guideGame?.Key == w?.Key) return;
        if (EmulatorTarget && pauseWindow?.Key != w?.Key) { ReleaseOfflinePause(); pauseWindow = null; }
        EndLayout(); ClearMediaGuard(); protectGame?.Dispose(); protectGame = null; guideGame = w;
        if (w != null)
        {
            protectGame = new("Playing" + w.Pid, w.Pid, w.Start);
            if (drawer?.Visible == true && PauseSupported(w))
            {
                ReleaseOfflinePause(); pauseWindow = w;
                awaitingPause = pauseGames; pauseDeadline = Environment.TickCount64 + 1200;
            }
            var r = w.Bounds; gameShape = Native.IsIconic(w.H) || r.Height < 1 ? 16d / 9 : Math.Clamp((double)r.Width / r.Height, .5, 3);
        }
    }
    void DiscoverGame(nint foreground)
    {
        if (currentPlayer == "") return;
        bool hasGame = guideGame?.Valid == true;
        // An explicit layout keeps its pair. Otherwise prefer the game the player is using.
        if (hasGame && (picture != "none" || foreground == 0 || guideGame!.H == foreground)) return;
        var candidates = sessions.Where(Owns).OrderByDescending(s => s.last).Select(WindowFor).OfType<GuideWindow>().ToArray();
        var active = candidates.FirstOrDefault(w => w.H == foreground);
        if (active != null || !hasGame) SetGame(active ?? candidates.FirstOrDefault());
    }
    void DiscoverVideo()
    {
        if (!HasMedia || mediaHwnd == 0 || mediaLoading && stream == null && browser == null) return;
        if (guideVideo?.H == mediaHwnd && guideVideo.Valid) return;
        if (!(BoundGrayjay || (shield != null && !shield.IsDisposed && shield.Handle == mediaHwnd) || (stream != null && !stream.IsDisposed && stream.Handle == mediaHwnd) || (browser != null && !browser.HasExited && Native.Pid(mediaHwnd) == browser.Id))) return;
        if (guideVideo != null) EndLayout();
        guideVideo = new GuideWindow(mediaHwnd);
    }
    string gamePref = "";
    bool smartSide = true;
    int duckLevel = 35;
    GameSession? PairedSession() => guideGame == null ? null : sessions.FirstOrDefault(s => Owns(s) &&
     (s.runtime != null ? s.runtime.Key == guideGame.Key && s.runtime.Valid : s.proc?.Id == guideGame.Pid && s.proc.StartTime.Ticks == guideGame.Start));
    static Rectangle SafeCorner(Rectangle display, Rectangle area, double ratio, int c, int n)
    {
        var usual = GuideWindow.Inset(area, c, n);
        if (ratio <= 0) return usual;
        int side = (int)Math.Floor((display.Width - display.Height * ratio) / 2), edge = Math.Max(8, display.Width / 120);
        bool right = c is 0 or 1;
        int space = side - (right ? display.Right - area.Right : area.Left - display.Left) - 2 * edge;
        if (space < 168) return usual;
        int w = Math.Min((int)(space * new[] { .76, .90, 1d }[Math.Clamp(n, 0, 2)]), usual.Width);
        int h = (int)Math.Round(w * 9 / 16d);
        return new(right ? area.Right - edge - w : area.Left + edge, c is 0 or 3 ? area.Top + edge : area.Bottom - edge - h, w, h);
    }
    Rectangle VideoCorner()
    {
        var s = PairedSession();
        var ratio = smartSide && s?.game.kind == "rom" && s.proc?.ProcessName.Equals("retroarch", StringComparison.OrdinalIgnoreCase) == true ?
           Path.GetExtension(s.game.path).ToLowerInvariant() switch { ".gb" or ".gbc" => 10d / 9, ".gba" => 1.5, ".nes" or ".sfc" or ".smc" or ".gen" or ".md" or ".sms" => 4d / 3, _ => 0 } : 0;
        return SafeCorner(guideScreen.Bounds, guideScreen.WorkingArea, ratio, corner, size);
    }
    string GuideFile => Path.Combine(Profiles.Folder(currentPlayer), "guide.json");
    void LoadDisplay(nint h)
    {
        var next = h == 0 ? Screen.FromControl(this) : Screen.FromHandle(h);
        string id = PairedSession()?.game.id ?? "";
        if (next.DeviceName == guideDisplay && guideOwner == currentPlayer && gamePref == id) return;
        gamePref = id;
        guideScreen = next; guideDisplay = next.DeviceName; guideOwner = currentPlayer;
        corner = 0; size = 1; duckLevel = 35; smartSide = true;
        if (currentPlayer == "") return;
        var screen = Env.Load(GuideFile)?[guideDisplay];
        var node = (id == "" ? null : screen?["games"]?[id]) ?? screen;
        smartSide = node.B("side", true);
        if (int.TryParse(node.S("duck"), out int cap) && cap is >= 0 and <= 100) duckLevel = cap;
        if (int.TryParse(node.S("corner"), out int c) && c is >= 0 and <= 3) corner = c;
        if (int.TryParse(node.S("size"), out int n) && n is >= 0 and <= 2) size = n;
    }
    void SaveDisplay()
    {
        if (currentPlayer == "" || guideOwner != currentPlayer) return;
        var prefs = Env.Load(GuideFile) as JsonObject ?? new();
        if (prefs[guideDisplay] is not JsonObject) prefs[guideDisplay] = new JsonObject();
        var node = prefs[guideDisplay]!.AsObject();
        if (gamePref != "")
        {
            if (node["games"] is not JsonObject) node["games"] = new JsonObject();
            var games = node["games"]!.AsObject();
            if (games[gamePref] is not JsonObject) games[gamePref] = new JsonObject();
            node = games[gamePref]!.AsObject();
        }
        node["corner"] = corner; node["size"] = size; node["side"] = smartSide; node["duck"] = duckLevel;
        Env.Save(GuideFile, prefs);
    }
    void PositionDrawer()
    {
        if (drawer == null) return;
        var a = guideScreen.WorkingArea;
        var scale = Math.Clamp(Math.Min(a.Width / 1350d, a.Height / 790d), .72, 2.6);
        var width = Math.Min(a.Width - 14, (int)(422 * scale));
        var height = Math.Min((int)(a.Height * .93), (int)(744 * scale));
        int pad = (int)(a.Width * .035);
        drawer.Bounds = new Rectangle(corner is 0 or 1 ? a.Left + pad : a.Right - pad - width, a.Top + (a.Height - height) / 2, width, height);
        drawer.Zoom(scale);
    }
    void PaintCard()
    {
        if (picture is not ("music" or "voice") || guideSuspended) return;
        var music = picture == "music"; var status = guideAudio.Status("discord");
        guideCard.Header = music ? (guideMusic.App == "" ? "Music" : guideMusic.App) + (guideMusic.Playing ? "  ·  Playing" : "  ·  Paused") : "Discord  ·  Output";
        guideCard.Track = music ? (guideMusic.Title == "" ? "Open music player" : guideMusic.Title) : status.available ? status.muted ? "Muted" : status.level + "% volume" : "Open Discord";
        guideCard.Detail = music ? (guideMusic.Artist == "" ? "Open Guide for controls" : guideMusic.Artist) : "Manage your mic in Discord";
        guideCard.Artwork = music ? guideMusic.Bitmap : null;
        var area = guideScreen.WorkingArea;
        var w = Math.Min((int)(area.Width * .8), Math.Max(250, (int)(area.Width * new[] { .20, .26, .32 }[size])));
        guideCard.Bounds = GuideWindow.Corner(area, corner, w, Math.Max(94, w / 3));
        if (!guideCard.Visible) guideCard.Show();
        guideCard.Invalidate();
    }
    void VideoOnly(string layout, GuideWindow? video)
    {
        var mode = layout == "hidden" ? showMode : layout;
        bool on = mode is "video" or "game" && video != null && OwnVideo(video);
        if (grayjay != null) grayjay.Playback.VideoOnly = on;
        else features?.Picture(on, stream?.Browser.CoreWebView2);
    }
    void RestoreWindows()
    {
        VideoOnly("none", null);
        guideCard.Hide(); guideCard.Artwork = null;
        if (guideGame is { } game && original.ContainsKey(game.Key) && offlinePause == null)
        {
            try { game.WaitForResume(); } catch (IOException e) { Env.Log(e); }
        }
        foreach (var undo in original.Values.Reverse()) try { undo(); } catch (Exception e) { Env.Log(e); }
        original.Clear();
    }
    void EndLayout()
    {
        if (playerPause != null || offlinePause != null && pauseWindow != null && original.ContainsKey(pauseWindow.Key)) ReleaseOfflinePause();
        ClearPark(); duckOff = false; CloseCurtain(); settleVideoUntil = 0;
        fullGameKey = null; showMode = "video"; menuPair = null;
        RestoreWindows(); picture = "none"; guideSuspended = false;
        ClearPairControls();
        RestoreGuideMix();
    }
    void RestoreGuideMix()
    {
        if (!guideAudio.Restore()) guideWarning = "Check the Windows mixer. A source closed before its level could be restored.";

    }
    void ParkGuide()
    {
        pendingVideo = null;
        if (playerPause != null) ReleaseOfflinePause();
        if (drawer?.Visible == true) DismissGuide(0);
        if (picture != "none" && !guideSuspended) { RestoreWindows(); guideSuspended = true; guideAudio.Balance(0); }
        ClearPairControls();
    }
    void PlacePair(string mode, bool insetOnly = false)
    {
        bool recheck = offlinePause != null;
        bool fromGame = guideGame != null && Native.GetForegroundWindow() == guideGame.H;
        PairControls? pending = null;
        if (PairControls.UsePair(mode) && guideGame is { Valid: true } game && guideVideo is { Valid: true } video &&
            pairControls?.Matches(game.Key, video.Key) != true)
            pending = new(game.Key, video.Key, video.H, game.Pid, game.Start);
        try
        {
            PlacePairWindows(mode, insetOnly && mode == "video" && picture == "video" && !guideSuspended);
            if (pending != null) { ClearPairControls(); pending.SelectGame(); pairControls = pending; pending = null; }
            if (!PairControls.UsePair(mode)) ClearPairControls();
            else if (HasPairControls)
            {
                if (mode == "hidden" || fromGame) pairControls!.SelectGame();
                guideTarget = pairControls!.PlayerSelected ? guideVideo!.H : guideGame!.H;
                if (fromGame && drawer?.Visible != true) ArmGameControl();
            }
        }
        finally
        {
            pending?.Dispose();
            if (recheck && offlinePause == null && drawer?.Visible == true && pauseGames && pauseWindow?.Valid == true)
            {
                awaitingPause = true; pauseDeadline = Environment.TickCount64 + 1200; CheckOfflinePause();
            }
            if (recheck && drawer?.Visible != true && menuPair == null) CheckPlayerPause();
        }
    }
    void PlacePairWindows(string mode, bool keepGameFrame)
    {
        var game = guideGame; var video = guideVideo; var chat = guideChat;
        if (mode is "video" or "game" && video?.Valid != true) throw new IOException("Open a service or choose a video window first.");
        if (mode == "game" && game?.Valid != true) throw new IOException("Start a game or choose a game window first.");
        if (mode == "chat" && chat?.Valid != true) throw new IOException("Select a Discord call window first.");
        if (mode == "music" && guideMusic.Selected == null) throw new IOException("Play a track and select its music session.");
        // Snapshot only the windows this command actually changes. Moving a
        // video between corners must not wake the game or query a paused window.
        var before = new Dictionary<string, Action>();
        var saved = new Dictionary<string, Action>(original);
        var prev = picture; bool parked = guideSuspended;
        void Remember(GuideWindow w)
        {
            if (before.ContainsKey(w.Key)) return;
            if (w == game)
            {
                if (offlinePause != null && pauseWindow?.Key == w.Key) ReleaseOfflinePause();
                w.WaitForResume();
            }
            try { before.Add(w.Key, w.Snapshot()); }
            catch (IOException e)
            {
                string role = w == game ? "game" : w == video ? "player" : "chat";
                throw new IOException($"Cannot read the {role} window. Return to that app and reopen the Guide.", e);
            }
        }
        void Move(GuideWindow w, Rectangle r, bool top)
        {
            Remember(w);
            original.TryAdd(w.Key, before[w.Key]); w.Position(r, top);
        }
        void Restore(GuideWindow? w)
        {
            if (w == null || !original.TryGetValue(w.Key, out var restore)) return;
            if (w.Valid) { Remember(w); restore(); }
            original.Remove(w.Key);
        }
        try
        {
            var area = guideScreen.WorkingArea;
            guideCard.Hide();
            VideoOnly(mode, video);
            if (mode != "game" && game != null && game.Key == fullGameKey && mode is "video" or "hidden")
            {
                // Keep the first snapshot for End picture in picture and for a failed swap.
                if (!keepGameFrame &&
                   (game.Top || Native.IsIconic(game.H) || !game.Fills(guideScreen.Bounds)))
                {
                    try { Move(game, game.FrameFor(guideScreen.Bounds), false); }
                    catch (IOException) when (prev != "game" && game.Valid && before.ContainsKey(game.Key))
                    {
                        before[game.Key]();
                        guideWarning = "The game controls its own size. Choose borderless full screen in the game.";
                    }
                }
            }
            else if (mode != "game" && !keepGameFrame) Restore(game);
            if (mode != "chat") Restore(chat);
            if (mode == "game")
            {
                Remember(game!);
                Move(video!, guideScreen.Bounds, false);
                Move(game!, GuideWindow.Inset(area, corner, size, gameShape), true);
            }
            else
            {
                if (mode == "video")
                {
                    var target = VideoCorner();
                    bool trim = compactBrowser && browser != null && OwnVideo(video!) && video!.CurrentTitle.Contains("[Vibe ");
                    if (trim) target = video!.WithBorder(target, area);
                    try { Move(video!, target, true); }
                    catch (IOException) when (target != GuideWindow.Inset(area, corner, size))
                    {
                        Move(video!, GuideWindow.Inset(area, corner, size), true);
                        guideWarning = "The video player needs a wider window. Try the built-in player for a smaller picture.";
                    }
                    if (trim) video!.Trim(true);
                    if (BoundGrayjay && video!.H == mediaHwnd)
                    {
                        tvSurface!.EnsureInset(game);
                    }
                    else if (!video!.Top || game?.Valid == true && !video.Above(game)) video.Pin();
                }
                else if (video?.Valid == true)
                {
                    Restore(video);
                    if (mode != "none")
                    {
                        Remember(video);
                        // Hiding must preserve the window from before the first pin. The
                        // immediate snapshot can already be the small, topmost inset.
                        original.TryAdd(video.Key, saved.GetValueOrDefault(video.Key) ?? before[video.Key]);
                        Native.ShowWindow(video.H, 6);
                    }
                }
                if (mode == "chat") Move(chat!, GuideWindow.Inset(area, corner, size), true);
            }
            if (!keepGameFrame && game?.Valid == true && mode != "game" && Native.IsIconic(game.H)) { Remember(game); Native.ShowWindow(game.H, 9); }
            picture = mode; guideSuspended = false; PaintCard();
            if (mode != "hidden") showMode = mode == "none" ? "video" : mode;
            if (mode == "video" && BoundGrayjay && video?.H == mediaHwnd) VerifyGrayjayInset(video, game);
        }
        catch
        {
            VideoOnly(parked ? "none" : prev, video);
            foreach (var undo in before.Values.Reverse()) try { undo(); } catch (Exception e) { Env.Log(e); }
            original.Clear(); foreach (var snap in saved) original.Add(snap.Key, snap.Value);
            picture = prev; guideSuspended = parked; PaintCard(); throw;
        }
        finally
        {
            if (drawer?.Visible == true) { drawer.BringToFront(); drawer.Activate(); }
        }
    }
    void Preference(bool position, int number)
    {
        if (number < 0 || number > (position ? 3 : 2)) throw new IOException("Invalid layout.");
        int oldC = corner, oldS = size;
        if (position) corner = number; else size = number;
        try
        {
            if (picture is not ("none" or "hidden")) PlacePair(picture, insetOnly: true);
            SaveDisplay(); PositionDrawer();
        }
        catch { corner = oldC; size = oldS; throw; }
    }
    bool GuideMediaEnded()
    {
        pendingVideo = null;
        bool stay = guideGame?.Valid == true;
        if (guideVideo != null) { EndLayout(); guideVideo = null; }
        guideService = "";
        if (stay && !Disposing && !IsDisposed)
        {
            guideTarget = guideGame!.H;
            if (drawer?.Visible != true) Native.Restore(guideTarget);
        }
        return stay;
    }
    void ResetGuide()
    {
        SetMouseMode(false); guideOrigin = null;
        pendingVideo = null; offeredInputs.Clear();
        DismissGuide(0); EndLayout(); ClearMediaGuard(); guideMusic.Reset(); guideGame = guideVideo = guideChat = null;
        protectGame?.Dispose(); protectGame = null; guideDisplay = guideOwner = guideService = guideWarning = "";
        guideChoices.Clear(); drawer?.Dispose(); drawer = null;
    }
}
