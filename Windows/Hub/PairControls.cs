// Window activation can change as the Guide hides, especially for a pinned
// WebView. Only a confirmed Control player action gives it the controller.
sealed class PairControls(string game, string video, nint playerWindow, int gamePid, long gameStart) : IDisposable
{
    readonly GameInputMarker gameOwnsPad = new(MediaKeys.Marker(playerWindow, "GameOwnsPad"), gamePid, gameStart);
    public bool PlayerSelected { get; private set; }
    public bool Matches(string? gameKey, string? videoKey) => gameKey == game && videoKey == video;
    public void SelectGame() { gameOwnsPad.Select(true); PlayerSelected = false; }
    public void SelectPlayer() { gameOwnsPad.Select(false); PlayerSelected = true; }
    public void Dispose() => gameOwnsPad.Dispose();
    public static bool UsePair(string layout) => layout is "video" or "game" or "hidden";
    public static bool RestoreGame(nint front, nint game, nint player, nint hub, long now, long until) =>
     now < until && game != 0 && front != 0 && front != game && (front == player || front == hub);
}

partial class Hub
{
    PairControls? pairControls;
    long returnGameUntil, nextReturnGame;
    bool HasPairControls => pairControls?.Matches(guideGame?.Key, guideVideo?.Key) == true && !guideSuspended;
    void ClearPairControls()
    {
        pairControls?.Dispose(); pairControls = null; returnGameUntil = 0;
    }
    void ArmGameControl()
    {
        if (!HasPairControls) return;
        pairControls!.SelectGame();
        guideTarget = guideGame!.H;
        returnGameUntil = Environment.TickCount64 + 1400; nextReturnGame = 0;
    }
    void CheckGameControl()
    {
        if (!HasPairControls || switching || installing || drawer?.Visible == true || routingControls ||
             guideGame is not { } game || guideVideo is not { } video) return;
        var fg = Native.GetForegroundWindow();
        if (pairControls!.PlayerSelected)
        {
            if (fg == game.H) { pairControls.SelectGame(); guideTarget = fg; }
            return;
        }
        var now = Environment.TickCount64;
        if (now >= returnGameUntil) return;
        if (fg != 0 && fg != game.H && fg != video.H && fg != Handle) { returnGameUntil = 0; return; }
        if (now < nextReturnGame || !PairControls.RestoreGame(fg, game.H, video.H, Handle, now, returnGameUntil)) return;
        nextReturnGame = now + 180;
        if (!game.Valid || !video.Valid || Native.IsIconic(game.H) || IsHungAppWindow(game.H) || offlinePause != null) return;
        if (Native.GetForegroundWindow() == fg) Native.SetForegroundWindow(game.H);
    }
}
