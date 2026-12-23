// The Guide and the selected player share one pause handle. The running
// game's window, the media window and the current player must all match.
// A window title or process name alone never authorizes a pause.
sealed record PlayerPause(string Owner, string Game, string Video, nint Window)
{
    public bool Keep(string owner, string? game, string? video, nint foreground, bool enabled, bool live) =>
     enabled && live && Owner != "" && Owner == owner && Game == game && Video == video && Window != 0 && Window == foreground;
    public static bool Paired(string layout, bool parked, bool switching, string owner, string active) =>
     layout is "video" or "game" && !parked && !switching && owner != "" && owner == active;
    public static bool FullPlayer(string layout, bool parked, bool switching, string owner, string active,
       nint registered, nint video, bool open) =>
     (layout == "none" || parked) && open && !switching && owner != "" && owner == active && registered != 0 && registered == video;
    public static nint MediaFocus(nint foreground, nint hub, nint player, bool menu) =>
     menu && foreground == hub ? player : foreground;
}
// A service chosen in Guide is launched asynchronously by the Hub. Keep the
// existing hold for this launch only, until a registered player takes over.
sealed record MediaTransfer(string Owner, string Game, long Until)
{
    public bool Keep(string active, string? game, nint foreground, nint hub, long now) =>
     Owner != "" && Owner == active && game == Game && foreground == hub && hub != 0 && now < Until;
}
partial class Hub
{
    PlayerPause? playerPause;
    MediaTransfer? mediaTransfer;
    bool mediaControlsOpen;
    GameInputMarker? pauseRequired;
    nint guardedPlayer;
    string guardedGame = "";
    int pauseAttempts;
    long retryPauseAt;
    const string PauseFailure = "The emulator is still running. Use Back and pause in-game.";
    bool PlayingPair => PlayerPause.Paired(picture, guideSuspended, switching || installing, guideOwner, currentPlayer);
    bool PlayingFull => PlayerPause.FullPlayer(picture, guideSuspended, switching || installing, mediaOwner, currentPlayer,
       mediaHwnd, guideVideo?.H ?? 0, HasMedia && !closingMedia);
    bool EligibleGame => !switching && !installing && currentPlayer != "" && guideOwner == currentPlayer &&
     guideGame is { Valid: true } game && !sessions.Any(s => (s.proc?.Id == game.Pid || s.runtime?.Pid == game.Pid) &&
       (!Owns(s) || s.busy || s.needsCheck || s.opening));
    bool CanHoldGame => pauseGames && EligibleGame && guideGame!.Key == pauseWindow?.Key &&
        EmulatorSession(guideGame) != null;
    bool CanHoldForVideo(nint target) => (PlayingPair || PlayingFull) && CanHoldGame &&
     guideVideo is { Valid: true } video && video.H == target && guideGame!.Pid != video.Pid;

    void ResetPauseRetry() { pauseAttempts = 0; retryPauseAt = 0; }
    void ClearMediaGuard()
    {
        pauseRequired?.Dispose(); pauseRequired = null; guardedPlayer = 0; guardedGame = "";
        ResetPauseRetry();
    }
    void RefreshMediaGuard()
    {
        var window = mediaHwnd != 0 ? mediaHwnd : guideVideo?.H ?? 0;
        if (!pauseGames || window == 0 || guideGame is not { } game || !EligibleGame ||
           (game.Key != pauseWindow?.Key && game.Key != guardedGame && !PauseSupported(game)))
        {
            ClearMediaGuard(); return;
        }
        if (window == guardedPlayer && guardedGame == game.Key) return;
        ClearMediaGuard();
        pauseRequired = new(MediaKeys.Marker(window, "PauseRequired"), game.Pid, game.Start);
        guardedGame = game.Key; guardedPlayer = window;
    }
    void ApplyPauseSetting(bool on)
    {
        pauseGames = on;
        ResetPauseRetry(); guideCheckAt = 0;
        if (guideWarning == PauseFailure) guideWarning = "";
        if (!on) { ReleaseOfflinePause(); ClearMediaGuard(); return; }
        RefreshMediaGuard();
        if (drawer?.Visible != true) { CheckPlayerPause(); return; }
        if (offlinePause?.Live == true || pauseWindow?.Valid != true) return;
        ReleaseOfflinePause();
        awaitingPause = true; pauseDeadline = Environment.TickCount64 + 1200; CheckOfflinePause();
    }
    void PrepareMediaPause()
    {
        if (switching || installing || currentPlayer == "" || mediaOwner != currentPlayer) return;
        pauseGames = GuideButtonSetting.PauseGames;
        if (guideGame?.Valid != true)
        {
            var game = sessions.Where(Owns).Select(WindowFor).OfType<GuideWindow>().FirstOrDefault(PauseSupported);
            if (game == null) return;
            SetGame(game);
        }
        if (guideGame == null || !PauseSupported(guideGame)) return;
        LoadDisplay(guideGame.H);
        if (Native.GetForegroundWindow() == Handle && TryPauseForPlayer())
            mediaTransfer = new(currentPlayer, guideGame.Key, Environment.TickCount64 + 15000);
    }

    bool TryPauseForPlayer()
    {
        if (!EligibleGame || guideGame is not { } game) return false;
        if (offlinePause?.Live == true) return CanHoldGame;
        pauseGames = GuideButtonSetting.PauseGames;
        if (!pauseGames || !PauseSupported(game)) return false;
        try
        {
            ReleaseOfflinePause();
            pauseWindow = game;
            RefreshMediaGuard();
            offlinePause = BeginGamePause(game);
            if (guideWarning == PauseFailure) guideWarning = "";
            return true;
        }
        catch (Exception e)
        {
            if (pauseAttempts == 0) Env.Log(e);
            guideWarning = PauseFailure;
            return false;
        }
    }

    // A move, menu return or watchdog can release a pause without a foreground
    // transition. Reconcile the actual hold and the selected target every poll.
    void CheckPlayerPause()
    {
        if (playerPause == null && mediaTransfer == null && mediaHwnd == 0 && !HasPairControls) return;
        var fg = Native.GetForegroundWindow();
        var focus = PlayerPause.MediaFocus(fg, Handle, mediaHwnd, mediaControlsOpen);
        bool selected = focus != 0 && focus == guideVideo?.H && !Native.IsIconic(focus) &&
         (PlayingFull || PlayingPair && HasPairControls && pairControls!.PlayerSelected);
        if (mediaTransfer is { } pending)
        {
            if (offlinePause?.Live != true || !CanHoldGame) ReleaseOfflinePause();
            else if (selected && CanHoldForVideo(focus))
            {
                mediaTransfer = null;
                EndGuidePause(focus);
            }
            else if (pending.Keep(currentPlayer, guideGame?.Key, fg, Handle, Environment.TickCount64))
            {
                offlinePause.Heartbeat(); return;
            }
            else ReleaseOfflinePause();
        }
        if (playerPause is { } held)
        {
            if (selected && held.Keep(currentPlayer, guideGame?.Key, guideVideo?.Key, focus,
                CanHoldForVideo(held.Window), offlinePause?.Live == true))
            {
                offlinePause!.Heartbeat(); return;
            }
            if (!selected && HasPairControls) { pairControls!.SelectGame(); guideTarget = guideGame!.H; }
            ReleaseOfflinePause();
        }
        if (!selected) { ResetPauseRetry(); return; }
        if (guideGame is not { } game || !PauseCandidate(game) ||
           !pauseGames || !EligibleGame || guideVideo?.Valid != true || game.Pid == guideVideo.Pid) return;
        long now = Environment.TickCount64;
        if (now < retryPauseAt || pauseAttempts >= 4) return;
        if (TryPauseForPlayer())
        {
            EndGuidePause(focus);
            return;
        }
        // Retry only this registered window. Never loop or interrupt another app.
        if (guardedPlayer != focus || guardedGame != game.Key) return;
        retryPauseAt = now + (100L << pauseAttempts);
        if (++pauseAttempts == 4)
        {
            guideWarning = PauseFailure;
            Send(new { notice = guideWarning });
            if (!routingControls && drawer?.Visible != true && Native.GetForegroundWindow() == focus) ToggleGuide();
        }
    }

    void EndGuidePause(nint target, bool launching = false)
    {
        if (launching && offlinePause?.Live == true && CanHoldGame)
        {
            mediaTransfer = new(currentPlayer, guideGame!.Key, Environment.TickCount64 + 15000);
            offlinePause.Heartbeat();
            return;
        }
        if (offlinePause?.Live == true && CanHoldForVideo(target))
        {
            playerPause = new(currentPlayer, guideGame!.Key, guideVideo!.Key, target);
            ResetPauseRetry(); RefreshMediaGuard();
            offlinePause.AllowPlayer(target);
            offlinePause.Heartbeat();
        }
        else ReleaseOfflinePause();
    }
}
