partial class Hub
{
    // Resolve only a player nominated in this profile, never a browser on the desktop.
    const string VideoQuery = """
 (()=>{const videos=[...document.querySelectorAll('video')].filter(v=>v.videoWidth>0&&v.getBoundingClientRect().width>70);
 const v=videos.find(v=>!v.ended&&!v.paused&&v.readyState>=2)||videos.find(v=>!v.ended);
 if(!v)return 'idle';
 ACTION
 return v.paused?'paused':v.readyState>=2?'playing':'waiting'})()
 """;
    async Task<string> PlayerState(string action = "", string item = "")
    {
        if (!HasMedia || mediaOwner != currentPlayer) return "unknown";
        if (grayjay is { } tv)
        {
            if (guideVideo is not { } window || !OwnVideo(window)) return "unknown";
            if (action == "") return tv.Playback.State;
            var result = await tv.Playback.Transport(action, item);
            return grayjay == tv && OwnVideo(window) ? result : "unknown";
        }
        if (shield != null) return shield.Live ? "playing" : "idle";
        if (stream?.Browser.CoreWebView2 is { } web)
        {
            try
            {
                var code = action switch
                {
                    "pause" => "v.pause();",
                    "play" => "if(v.paused)v.play().catch(()=>{});",
                    "toggle" => "if(v.paused)v.play().catch(()=>{});else v.pause();",
                    "back" or "next" =>
                     "if(!v.seekable.length)return 'unavailable';const t=v.currentTime" + (action == "back" ? "-10" : "+10") +
                     ";v.currentTime=Math.max(v.seekable.start(0),Math.min(v.seekable.end(v.seekable.length-1),t));",
                    _ => ""
                };
                string result = await web.ExecuteScriptAsync(VideoQuery.Replace("ACTION", code)).WaitAsync(TimeSpan.FromMilliseconds(700));
                return result.Trim('"');
            }
            catch (Exception) { return "unknown"; }
        }
        if (guideVideo is { Valid: true } v && OwnVideo(v))
        {
            var title = v.CurrentTitle;
            if (action != "" && compactBrowser && title.Contains("[Vibe ") && features?.Transport(action) == true)
            {
                for (int i = 0; i < 12 && OwnVideo(v); i++)
                {
                    await Task.Delay(90);
                    if (!OwnVideo(v)) return "unknown";
                    title = v.CurrentTitle;
                    if (action == "pause" && title.Contains("[Vibe paused]") || action == "play" && title.Contains("[Vibe playing]") || action == "toggle") break;
                }
            }
            if (title.Contains("[Vibe playing]")) return "playing";
            if (title.Contains("[Vibe paused]")) return "paused";
            if (title.Contains("[Vibe idle]")) return "idle";
        }
        return "unknown";
    }
    async Task<bool> PlaybackAllowsPair()
    {
        DiscoverVideo();
        var state = await PlayerState();
        if (state != "unknown") return state == "playing";
        // Some dedicated browsers do not permit extensions. Use an active render
        // stream from the private player process in that case, never a global key.
        return grayjay == null && HasMediaAudio();
    }
    bool HasMediaAudio()
    {
        if (browser == null || guideVideo == null || !OwnVideo(guideVideo)) return false;
        RefreshAudio();
        return guideAudio.Active("media");
    }
    async Task TogglePlayback()
    {
        if (shield != null) throw new IOException("Use the Shield remote to control live HDMI playback.");
        if (grayjay != null || stream != null)
        {
            if (await PlayerState("toggle") is "unknown" or "idle") throw new IOException("Use the service’s own player controls.");
        }
        else if (guideVideo is { } video && OwnVideo(video))
        {
            // Address only the dedicated player, never the keyboard's active target.
            if (!compactBrowser || !video.CurrentTitle.Contains("[Vibe ") || features?.Transport("toggle") != true) throw new IOException("Use the service’s play button.");
        }
        else throw new IOException("Use the selected player's own controls.");
        nextBalance = 0;
    }
    long nextBalance, reflowAt;
    bool checkingVolume, duckOff;
    async void WatchPair()
    {
        long now = Environment.TickCount64;
        if (reflowAt > 0 && now >= reflowAt)
        {
            reflowAt = 0;
            if (!guideSuspended && guideGame?.Valid == true && guideVideo?.Valid == true && picture is "video" or "game")
            {
                try { guideDisplay = ""; LoadDisplay(guideGame.H); PlacePair(picture); settleVideoUntil = now + 3000; }
                catch (Exception) { guideWarning = "The display changed. Select Play in corner to restore the video."; }
            }
        }
        if (RecoverGameWindow(now)) return;
        if (checkingVolume || now < nextBalance || picture == "none" || guideSuspended || guideGame == null || guideVideo == null || switching) return;
        nextBalance = now + 880; checkingVolume = true;
        var g = guideGame; var v = guideVideo;
        try
        {
            string playing = await PlayerState();
            if (Disposing || IsDisposed || g != guideGame || v != guideVideo || picture == "none" || guideSuspended || !g.Valid || !v.Valid || switching) return;
            RefreshAudio();
            bool active = grayjay?.Playback.Audible ?? (playing == "playing" || playing == "unknown" && (guideAudio.Active("media") || !HasMedia));
            guideAudio.Balance(!duckOff && (picture is "video" or "game") && active && !guideAudio.Status("media").muted ? duckLevel : 0);
        }
        catch (Exception e) { Env.Log(e); }
        finally { checkingVolume = false; }
    }
    // Keep an exact in-memory pairing for Resume both. No web addresses, cookies or
    // shared saves are copied to a game profile.
    string parkedKey = "", parkedVideo = "", parkedItem = "";
    bool playOnReturn;
    void ClearPark()
    {
        if (parkedKey != "") Send(new { mediaEvent = "unpark" });
        parkedItem = parkedKey = parkedVideo = ""; playOnReturn = false;
    }
    async Task ParkBoth()
    {
        var session = PairedSession();
        var v = guideVideo;
        if (session == null || v == null || !OwnVideo(v) || picture is not ("video" or "game") || session.busy) throw new IOException("Choose a VibeHub game and video first.");
        var tv = grayjay;
        var item = tv?.Playback.Item ?? "";
        var state = await PlayerState();
        bool pause = (tv != null || stream != null || compactBrowser && browser != null) && (state == "playing" || tv != null && state == "waiting");
        if (pause) pause = await PlayerState("pause", item) == "paused";
        if (!OwnVideo(v) || guideVideo != v || session != PairedSession() || session.busy || guideGame?.Valid != true || guideSuspended || picture is not ("game" or "video")) return;
        if (tv != null && (item != tv.Playback.Item || tv.Playback.State is not ("idle" or "paused")))
            throw new IOException("Grayjay hasn’t confirmed a pause. Pause the video and try again.");
        parkedKey = session.key; parkedVideo = v.Key; parkedItem = item; playOnReturn = pause;
        ParkGuide(); Native.ShowWindow(guideGame.H, 6); base.Open();
        Send(new { mediaEvent = "parked", game = session.game.id, player = currentPlayer });
    }
    async void ContinueBoth(GameSession s, GuideWindow v)
    {
        if (parkedKey != s.key || parkedVideo != v.Key) return;
        bool resume = playOnReturn; var item = parkedItem; ClearPark();
        if (resume && OwnVideo(v))
        {
            var result = await PlayerState("play", item);
            if (item != "" && result is not ("playing" or "waiting") && OwnVideo(v))
                guideWarning = "Press Play in Grayjay to continue watching.";
        }
    }
    long retryWindow;
    bool RecoverGameWindow(long now)
    {
        if (guideGame != null && picture is "video" or "game" && !guideSuspended && !guideGame.Valid && PairedSession() is { } session &&
           session.proc is { HasExited: false } && guideVideo?.Valid == true)
        {
            if (retryWindow == 0) retryWindow = now + 3500;
            if (now < retryWindow)
            {
                guideCheckAt = now + 200;
                if (WindowFor(session) is { ReadyForPlay: true } next && next.Key != guideGame.Key)
                {
                    var video = guideVideo; var mode = picture; SetGame(next); QueueVideoLaunch(session, video, mode); retryWindow = 0;
                }
                return true;
            }
        }
        else retryWindow = 0;
        return false;
    }
    int quickDirection;
    bool quickArmed;
    bool stickShortcuts = Env.Load("picture-shortcuts.json").B("enabled");
    public static int StickAction(PadState p)
    {
        if ((p.Keys & 192) != 128) return 0;
        if (Math.Abs((int)p.rx) > 23000 && Math.Abs((int)p.ry) < 15500) return p.rx > 0 ? 2 : 1;
        if (Math.Abs((int)p.ry) > 23000 && Math.Abs((int)p.rx) < 15500) return p.ry > 0 ? 3 : 4;
        return 0;
    }
    bool PairInput(bool connected, PadState p)
    {
        if (!stickShortcuts || picture is not ("video" or "hidden" or "game") || guideSuspended || switching || guideGame == null ||
          Native.GetForegroundWindow() != guideGame.H || drawer?.Visible == true || PairedSession() is not { busy: false })
        {
            quickArmed = false; quickDirection = 0; return false;
        }
        if (!connected || controller.Changed) { quickArmed = false; quickDirection = 0; return true; }
        if (!quickArmed) { quickArmed = controller.Neutral(p); return true; }
        if ((p.Keys & 128) == 0 || Math.Abs((int)p.rx) < 12000 && Math.Abs((int)p.ry) < 12000) quickDirection = 0;
        int k = StickAction(p);
        if (k != 0 && quickDirection == 0) { quickDirection = k; QuickAction(k); }
        return true;
    }
    async void QuickAction(int k)
    {
        try
        {
            if (guideGame?.Valid != true || guideVideo?.Valid != true || guideSuspended || switching) return;
            switch (k)
            {
                case 1: Preference(true, (corner + 1) % 4); break;
                case 2: Preference(false, (size + 1) % 3); break;
                case 3: await TogglePlayback(); break;
                case 4: PlacePair(picture == "hidden" ? showMode : "hidden"); break;
            }
        }
        catch (Exception e) { guideWarning = e.Message; }
    }
    sealed class Curtain : Form
    {
        protected override bool ShowWithoutActivation => true;
        protected override CreateParams CreateParams { get { var p = base.CreateParams; p.ExStyle |= 0x080000A0; return p; } }
    }
    Curtain? launchCurtain; long curtainEnd;
    void StartCurtain()
    {
        CloseCurtain();
        try
        {
            launchCurtain = new Curtain
            {
                StartPosition = FormStartPosition.Manual,
                BackColor = Color.Black,
                FormBorderStyle = FormBorderStyle.None,
                ShowInTaskbar = false,
                TopMost = true,
                Bounds = Screen.FromControl(this).Bounds
            };
            curtainEnd = Environment.TickCount64 + 1800;
            launchCurtain.Show();
        }
        catch { CloseCurtain(); }
    }
    void CloseCurtain() { launchCurtain?.Dispose(); launchCurtain = null; }
}
