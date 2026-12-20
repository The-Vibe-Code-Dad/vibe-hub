partial class Hub
{
    public static void CheckTVSections(string player)
    {
        Expect(GrayjayView.Source(new Uri("https://rumble.com/")) == "p_2ce7b35e-d2b2-4adb-a728-a34a30d30359" &&
         GrayjayView.Source(new Uri("https://rumble.com/?query=1")) == null &&
         GrayjayView.Source(new Uri("https://rumble.com.example.test/")) == null &&
         GrayjayView.Source(new Uri("http://rumble.com/")) == null &&
         GrayjayView.Source(new Uri("https://www.hulu.com/")) == null, "Exact optional Grayjay presets only");
        var prefs = new GrayjaySections(player);
        Expect(prefs.Json == "{}", "New profile starts with the default TV menu");
        Expect(!prefs.Save("Live|Following,-Live") && !prefs.Save("All|Following") &&
         !prefs.Save("Following|Following,Following") && !prefs.Save("Following|Following,../x") &&
         !prefs.Save("All|All,p_<>"), "Reject invalid, duplicate or hidden start sections");
        Expect(prefs.Save("Live|All,Live,-Kick,Following,p_extra-1"), "TV menu saved");
        var saved = JsonNode.Parse(new GrayjaySections(player).Json)!;
        Expect(saved.S("start") == "Live" && saved["order"]![0]!.ToString() == "All" &&
         saved["hidden"]![0]!.ToString() == "Kick", "Start, order and visibility survive reopening");
        Expect(new GrayjaySections(player + "-other").Json == "{}", "TV sections stay with one player");
    }
    async Task CheckPlaybackReports()
    {
        var link = new GrayjayPlayback();
        string a = Guid.NewGuid().ToString("N"), b = Guid.NewGuid().ToString("N");
        Expect(link.Report("a/playing/1/-") == null && link.Report(a + "/invalid/1/-") == null &&
          link.Report(a + "/playing/1/invalid") == null && link.State == "unknown", "Malformed playback messages rejected");
        link.Report(a + "/playing/1/-");
        Expect(link.Audible && await link.Transport("next") == "unknown", "Sound on and unknown commands rejected");
        var pause = link.Transport("toggle");
        var response = JsonNode.Parse(link.Report(a + "/playing/1/-")!);
        var repeat = JsonNode.Parse(link.Report(a + "/playing/1/-")!);
        Expect(response.S("action") == "pause" && response.S("id") == repeat.S("id") &&
         await link.Transport("play") == "unknown", "Lost responses repeat the same explicit command");
        link.Report(b + "/paused/0/" + response.S("id"));
        Expect(await pause == "unknown" && await link.Transport("play", a) == "unknown", "Another video cannot acknowledge a pause or inherit Resume");
        var play = link.Transport("play", b); link.Reset();
        Expect(await play == "unknown" && link.State == "unknown", "Closing the session cancels pending transport");
        link.Report(b + "/playing/1/-");
        Expect(await link.Transport("pause") == "unknown", "Unanswered commands expire");
        await Task.Delay(1400);
        Expect(link.Item == "" && !link.Audible && link.State == "unknown", "Stale playback cannot trigger a new pairing or duck the game");
    }
    [DllImport("user32")] static extern bool PrintWindow(nint w, nint dc, uint flags);
    static void TvPreview(nint h, string name)
    {
        var box = new GuideWindow(h).Bounds;
        using var bmp = new Bitmap(box.Width, box.Height);
        using (var g = Graphics.FromImage(bmp))
        {
            var dc = g.GetHdc();
            try { PrintWindow(h, dc, 2); } finally { g.ReleaseHdc(dc); }
        }
        bmp.Save(Env.PathOf(name + ".png"), System.Drawing.Imaging.ImageFormat.Png);
    }
    async Task TestGrayjay(string player)
    {
        CheckTVSections(player + "-test");
        base.Open(); await WaitUntil(() => ready && reconnected, 12000);
        Env.Save("profiles.json", new { current = player, players = new[] { new { id = player, name = "Test", grayjayOptions = new { cinema = false } } } });
        currentPlayer = player;
        JsonNode data = JsonSerializer.SerializeToNode(new { profile = player, owner = player, mode = "Grayjay", browser = "Any", serviceName = "Grayjay", keys = "Video", url = "https://grayjay.app/" })!;
        await MustReject("openMedia", data, "Another player cannot access Grayjay");
        Env.Save("grayjay.json", new { player });
        foreach (string u in new[] { "https://music.youtube.com/", "https://www.youtube.com/watch?v=x", "https://twitch.tv.example.org/", "https://kick.com:999/", "https://example.org/" })
        {
            data["url"] = u; await MustReject("openMedia", data, "Unrelated site excluded " + u);
        }
        data["url"] = "https://www.youtube.com/"; data["serviceName"] = "YouTube";
        try
        {
            await Request("openMedia", data); WatchMedia(); DiscoverVideo();
            Expect(stream == null && features == null && grayjayHost is { HasExited: false } && guideVideo is { Valid: true } && OwnVideo(guideVideo) && MediaKeys.Scheme(mediaHwnd) == "Grayjay", "Grayjay player and controller are linked");
            var v = guideVideo!;
            Expect(BoundGrayjay && tvSurface!.Handle == v.H && v.Pid == Environment.ProcessId && browser!.Id != v.Pid, "Grayjay child embedded in VibeHub, separate protected backend");
            var host = grayjayHost!.Id;
            if (Environment.GetEnvironmentVariable("VIBE_GRAYJAY_CLIP") == "1")
            {
                await CheckTvPair(v, player);
                return;
            }
            async Task Reopen(string name, string url)
            {
                data["url"] = url; data["serviceName"] = name;
                base.Open();
                var result = JsonSerializer.SerializeToNode(await Request("openMedia", data));
                Expect(result?.B("reused") == true && grayjayHost?.Id == host && mediaHwnd == v.H && OwnVideo(v) &&
                 guideService == name && !mediaControlsOpen, "Reuse one Grayjay window for " + name);
            }
            string prior = "";
            int seconds = int.Parse(Environment.GetEnvironmentVariable("VIBE_GRAYJAY_SECONDS") ?? "30");
            for (int i = 0; i < seconds * 4 && v.Valid; i++)
            {
                await Task.Delay(250);
                WatchMedia();
                if (i == 25)
                {
                    Expect(v.Fills(Screen.FromControl(this).Bounds), "Grayjay opens full screen");
                    ShowMediaMenu(); await MediaCommand("resume");
                    Expect(!mediaControlsOpen && OwnVideo(v), "Return to player keeps the same session");
                    await Reopen("YouTube", "https://www.youtube.com/");
                }
                if (i == 41) await Reopen("Twitch", "https://www.twitch.tv/");
                if (i == 60) await Reopen("Kick", "https://kick.com/");
                if (i == 80) await Reopen("Grayjay", "https://grayjay.app/");
                if (i is 40 or 59 or 79) TvPreview(tvSurface!.Child, "returned" + i);
                if (prior != v.CurrentTitle) { prior = v.CurrentTitle; Trial.Log("TV " + prior); }
                if (i == 24 || i == seconds * 4 - 2) TvPreview(tvSurface!.Child, i == 24 ? "early" : "tv");
            }
            Expect(v.Valid && OwnVideo(v), "Player remains bound to the confirmed window");
            var area = Screen.FromControl(this).Bounds;
            var saved = v.Snapshot();
            try
            {
                var pic = GuideWindow.Inset(area, 0, 1);
                base.Open(); await Task.Delay(250);
                v.Position(pic, true); tvSurface!.EnsureInset(); if (!v.Top) v.Pin(); await Task.Delay(450);
                var child = new GuideWindow(tvSurface!.Child);
                Trial.Log($"Inset {pic} Hub {v.Bounds} renderer {child.Bounds} pinned {v.Top} bound {BoundGrayjay} topmost {tvSurface.TopMost}");
                Expect(v.Top && Math.Abs(v.Bounds.Width - pic.Width) < 32 && Math.Abs(child.Bounds.Width - pic.Width) < 32, "Grayjay resizes for picture-in-picture");
            }
            finally { saved(); }
            await Task.Delay(450);
            Expect(v.Fills(area) && !v.Top, "Grayjay returns to full screen after picture-in-picture");
        }
        finally
        {
            if (HasMedia) { StopMedia(); await WaitUntil(() => { WatchMedia(); return !HasMedia; }, 12000); }
        }
        Expect(grayjay == null && mediaHwnd == 0 && browser == null, "Closing Grayjay releases controller and local view");
    }
    async Task CheckTvPair(GuideWindow v, string player)
    {
        var playback = grayjay!.Playback;
        await WaitUntil(() => playback.State == "playing", 17000);
        Expect(!playback.Audible && await PlaybackAllowsPair(), "Muted Grayjay playback qualifies for PiP without ducking");
        var item = playback.Item;
        await TogglePlayback();
        Expect(playback.State == "paused" && !await PlaybackAllowsPair(), "Guide pauses only this Grayjay item and prevents automatic PiP");
        await TogglePlayback(); await WaitUntil(() => playback.State == "playing");
        var game = new Title("dummy", "Sample", "PC", Environment.ProcessPath!, "pc", true);
        lib.games[game.id] = game;
        var request = JsonSerializer.SerializeToNode(new { profile = player, owner = player, game = game.id, capture = false })!;
        await Request("play", request); await WaitUntil(() => picture == "video");
        var g = guideGame!; var screen = Screen.FromHandle(g.H);
        var surface = tvSurface!;
        async Task Fit(bool small)
        {
            await Task.Delay(320); CheckInsetOrder();
            var goal = small ? VideoCorner() : screen.Bounds;
            Trial.Log($"Expected {goal} actual {v.Bounds} child {new GuideWindow(surface.Child).Bounds} top {v.Top} game {g.Bounds} top {g.Top}");
            Expect(v.Bounds == goal && surface.Fits && v.Top == small && g.Top != small && OwnVideo(v) && playback.Item == item && HasPairControls,
             small ? "Inset and renderer fit the same corner" : "Same video fills the screen with the game in the corner");
        }
        await Fit(true);
        await Task.Delay(850);
        Expect(playback.VideoOnly, "PiP forces video only even with an older saved layout preference");
        TvPreview(surface.Child, "inset-video");
        Preference(true, 2); Preference(false, 0); await Fit(true);
        QuickAction(3); await WaitUntil(() => playback.State == "paused");
        Expect(guideTarget == g.H && !pairControls!.PlayerSelected, "Right-stick pause leaves controls with the game");
        QuickAction(3); await WaitUntil(() => playback.State == "playing");
        PlacePair("game"); await Fit(false);
        TvPreview(surface.Child, "swapped-video");
        QuickAction(4); Expect(picture == "hidden" && showMode == "game", "Hide remembers the swapped view");
        QuickAction(4); await Fit(false);
        reflowAt = 1; WatchPair(); await Fit(false);
        async Task ThroughMenu(string command)
        {
            ShowMediaMenu();
            var args = JsonSerializer.SerializeToNode(new { profile = player, command, fromMenu = true })!;
            await Request("dismiss", args);
            await Request("mediaCommand", args);
        }
        await ThroughMenu("resume"); await Fit(false);
        Expect(pairControls!.PlayerSelected && guideTarget == v.H, "Media controls return to the paired player");
        await ThroughMenu("play");
        Expect(playback.State == "paused" && picture == "game", "Media menu also targets the current video");
        await TogglePlayback(); await WaitUntil(() => playback.State == "playing");
        ArmGameControl(); await ParkBoth();
        Expect(guideSuspended && playOnReturn && playback.State == "paused", "Park both confirms pause before sending to Home");
        await Request("play", request); await WaitUntil(() => picture == "game" && !guideSuspended && playback.State == "playing");
        await Fit(false);
        await TogglePlayback(); await ParkBoth();
        Expect(!playOnReturn, "Park leaves an existing pause alone");
        await Request("play", request); await WaitUntil(() => picture == "game" && !guideSuspended);
        Expect(playback.State == "paused" && guideTarget == g.H, "Resume leaves an intentionally paused video paused");
        PlacePair("video"); await Fit(true);
        Expect(sessions.Single().proc!.CloseMainWindow(), "Fixture game closes normally");
        await WaitUntil(() => sessions.Count == 0); guideCheckAt = 0; GuideTick();
        await WaitUntil(() => v.Fills(screen.Bounds) && surface.Fits && !v.Top);
        await Task.Delay(1050);
        Expect(!playback.VideoOnly, "Full-screen TV controls return after PiP");
        TvPreview(surface.Child, "after-video");
        Expect(guideTarget == v.H && OwnVideo(v), "Game exit returns to the same full-screen Grayjay session");
    }
}
