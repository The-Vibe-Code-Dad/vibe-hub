partial class Hub
{
    // Bind one request to one player, game process and nominated video. Nothing
    // moves until the real game has exposed a stable, visible top-level window.
    sealed class VideoLaunch(GameSession session, GuideWindow video, bool managed, string mode)
    {
        public readonly string Mode = mode;
        public readonly GameSession Session = session;
        public readonly GuideWindow Video = video;
        public readonly bool Managed = managed;
        public readonly long Until = Environment.TickCount64 + (session.game.kind == "steam" ? 90000 : 45000);
        public string Candidate = "";
        public long Since;
        public int Attempts;
    }
    VideoLaunch? pendingVideo;
    string? fullGameKey;
    long settleVideoUntil;
    bool OwnVideo(GuideWindow video)
    {
        if (!HasMedia || mediaLoading || closingMedia || mediaOwner != currentPlayer || video.H != mediaHwnd || !video.Valid) return false;
        return BoundGrayjay || shield is { IsDisposed: false } && shield.Handle == video.H || stream is { IsDisposed: false } && stream.Handle == video.H ||
         browser is { HasExited: false } && browser.Id == video.Pid;
    }
    GuideWindow? VideoForLaunch(Title game, GameSession? existing)
    {
        if (!HasMedia)
        {
            // Also support an external video explicitly selected in Guide.
            return game.kind is "pc" or "rom" or "steam" && guideVideo?.Valid == true &&
             guideOwner == currentPlayer && picture is not ("music" or "voice" or "chat") ? guideVideo : null;
        }
        if (game.kind is not ("pc" or "rom" or "steam"))
            throw new IOException("Select a game to play alongside the video. Close the service before opening another app.");
        if (existing == null && sessions.Any(s => s.game.kind != "app"))
            throw new IOException("Resume the open game or finish it before starting a second game with this video.");
        if (mediaLoading || closingMedia || mediaOwner != currentPlayer)
            throw new IOException("Wait for the video service to finish opening or closing.");
        DiscoverVideo();
        if (guideVideo == null || !OwnVideo(guideVideo))
            throw new IOException("Waiting for the video window. Return to the player and try again.");
        return guideVideo;
    }
    void QueueVideoLaunch(GameSession session, GuideWindow video, string? mode = null)
    {
        bool same = PairedSession() == session && guideVideo?.Key == video.Key;
        pendingVideo = new(session, video, HasMedia, mode ?? (same && picture == "game" ? "game" : "video"));
        if (session.slot != null && session.native == null && guideGame == null) StartCurtain();
    }
    int insetRequest;
    // Let native activation, hosting and the Guide redraw finish between
    // checks. Never re-pin an old player, a hidden layout or a new session.
    async void VerifyGrayjayInset(GuideWindow video, GuideWindow? game)
    {
        int request = ++insetRequest;
        var surface = tvSurface;
        var child = surface?.Child;
        var owner = currentPlayer;
        try
        {
            foreach (int delay in new[] { 30, 55, 95, 180, 350 })
            {
                await Task.Delay(delay);
                if (IsDisposed || Disposing || switching || installing || request != insetRequest || guideSuspended || picture != "video" ||
                   currentPlayer != owner || guideGame != game || guideVideo != video || !video.Valid || surface == null ||
                   surface != tvSurface || surface.Child != child || !BoundGrayjay || Native.IsIconic(video.H)) return;
                if (video.Top && (game == null || video.Above(game))) { if (delay >= 95) return; continue; }
                surface.EnsureInset(game);
                if (drawer?.Visible == true && GuideForeground()) drawer.BringToFront();
            }
            if (!video.Top || game != null && !video.Above(game)) VideoNotice("Grayjay could not stay above the game. Choose windowed or borderless mode.");
        }
        catch (Exception e) { Env.Log(e); }
    }
    void CheckInsetOrder()
    {
        if (picture is not ("video" or "game") || guideSuspended || drawer?.Visible == true || guideGame is not { Valid: true } game ||
           guideVideo is not { Valid: true } video) return;
        var fg = Native.GetForegroundWindow();
        var main = picture == "video" ? game : video;
        var inset = picture == "video" ? video : game;
        if (inset == game && offlinePause?.Live == true) return; // Never reposition a paused process.
        if ((fg != main.H && (fg != 0 || guideTarget != main.H)) || inset.Above(main)) return;
        // Restore the corner's visibility without transferring input away from
        // the selected main window, in either picture-in-picture arrangement.
        try
        {
            if (Native.IsIconic(inset.H) || !guideScreen.Bounds.IntersectsWith(inset.Bounds)) return;
            if (inset == video && BoundGrayjay && inset.H == mediaHwnd)
            {
                if (!tvSurface!.EnsureInset(game)) VerifyGrayjayInset(video, game);
            }
            else inset.Pin();
        }
        catch (IOException) { guideWarning = "Windows could not keep the corner visible. Try borderless mode."; }
    }
    void VideoNotice(string message)
    {
        guideWarning = message;
        Send(new { notice = message });
    }
    void CheckVideoLaunch()
    {
        if (launchCurtain != null && (pendingVideo == null || Environment.TickCount64 >= curtainEnd || drawer?.Visible == true)) CloseCurtain();
        if (pendingVideo is not { } request) return;
        var session = request.Session; var video = request.Video;
        try
        {
            if (switching || installing || !Owns(session) || session.busy || !video.Valid ||
               guideVideo?.Key != video.Key || (request.Managed ? !OwnVideo(video) : HasMedia || guideOwner != currentPlayer))
            {
                pendingVideo = null; return;
            }
            if (!sessions.Contains(session) || session.needsCheck || Environment.TickCount64 >= request.Until)
            {
                pendingVideo = null;
                VideoNotice("Video is still open. Select the game window in Vibe Guide to play in the corner.");
                return;
            }
            if (drawer?.Visible == true) return;
            var game = WindowFor(session);
            if (game == null || game.Pid == video.Pid || game.Pid == Environment.ProcessId || !game.ReadyForPlay)
            {
                request.Candidate = ""; return;
            }
            long now = Environment.TickCount64;
            if (request.Candidate != game.Key) { request.Candidate = game.Key; request.Since = now; return; }
            if (now - request.Since < 300) return;
            // A different foreground application means the player has switched tasks.
            nint fg = Native.GetForegroundWindow();
            if (fg != 0 && fg != game.H && fg != Handle && fg != video.H) return;
            pendingVideo = null;
            if (Env.Load("profiles.json").S("current") != session.owner || !game.Valid || !video.Valid) return;
            SetGame(game); LoadDisplay(game.H);
            var previous = fullGameKey;
            fullGameKey = game.Key; guideWarning = "";
            try
            {
                CloseCurtain();
                // A full-size library window may still cover the restored game when
                // its embedded browser finishes handling the Resume both click.
                if (guideSuspended && Visible && WindowState != FormWindowState.Minimized) WindowState = FormWindowState.Minimized;
                game.Foreground(); game.RaiseGame();
                PlacePair(request.Mode);
            }
            catch (IOException) when (++request.Attempts < 5 && game.Valid && video.Valid && now + 500 < request.Until)
            {
                // Resume can briefly promote RetroArch to the topmost group again.
                // The failed placement rolled back, so retry the same verified pair.
                fullGameKey = previous; request.Since = now - 75; pendingVideo = request; return;
            }
            catch
            {
                fullGameKey = previous; throw;
            }
            guideTarget = game.H; ContinueBoth(session, video);
            // The window manager may complete the game's fullscreen transition
            // after SetWindowPos returns. Check again as the queued moves settle.
            settleVideoUntil = Environment.TickCount64 + 3000;
            BeginInvoke((Action)(() => { if (!Disposing && !IsDisposed) CheckInsetOrder(); }));
        }
        catch (Exception e)
        {
            pendingVideo = null; Env.Log(e);
            VideoNotice("Automatic picture in picture was unavailable. Open Vibe Guide and try a larger corner or windowed playback.");
        }
    }
}
