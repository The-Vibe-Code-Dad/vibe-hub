static class GameExitChecks
{
    public static void Run(nint player, Action<bool, string> check)
    {
        using var self = Process.GetCurrentProcess();
        var exe = Environment.ProcessPath!;
        var start = new ProcessStartInfo(exe, "--input-child")
        {
            UseShellExecute = false, CreateNoWindow = true, RedirectStandardInput = true
        };
        using var child = Process.Start(start)!;
        using var input = child.StandardInput;
        long ticks = child.StartTime.Ticks;
        using var media = new EventWaitHandle(true, EventResetMode.ManualReset, Env.Name(MediaKeys.Marker(player, "Standard")));
        using var game = GameInputMarker.ForSession(child);
        using var pair = new PairControls("game", "video", player, child.Id, ticks);
        using var pause = new GameInputMarker(MediaKeys.Marker(player, "PauseRequired"), child.Id, ticks);
        using var unrelated = new PairControls("other", "second", player+1, self.Id, self.StartTime.Ticks);
        using var reused = new PairControls("previous", "third", player+2, child.Id, ticks-1);
        check(!MediaKeys.GameOwnsPad(player+2), "PID reuse cannot reserve a different game");
        pair.SelectPlayer();
        check(MediaKeys.GameOwnsPad(player), "waiting for a game pause suppresses media input");
        pair.SelectGame();
        Thread.Sleep(200);
        check(Env.Active("Playing"+child.Id) && MediaKeys.GameOwnsPad(player), "live game remains protected without a UI tick");
        input.WriteLine("exit");
        input.Flush();
        check(child.WaitForExit(5000) && child.ExitCode == 42, "test game exits abnormally");
        check(SpinWait.SpinUntil(() => !MediaKeys.GameOwnsPad(player) && !Env.Active("Playing"+child.Id), 4000),
            "exit releases game, pause and pair without pumping the UI");
        check(MediaKeys.CanRouteMedia(player, player) && MediaKeys.Scheme(player) == "Standard", "player remains open and can use the pad");
        check(MediaKeys.GameOwnsPad(player+1), "other game retains control");
        using var replacement = new PairControls("replacement", "video", player, self.Id, self.StartTime.Ticks);
        pair.SelectPlayer();
        pair.Dispose();
        check(MediaKeys.GameOwnsPad(player), "late cleanup cannot clear the next reservation");
        replacement.SelectPlayer();
        pair.SelectGame();
        check(MediaKeys.CanRouteMedia(player, player), "stale selection cannot take the controller back");
    }
}
