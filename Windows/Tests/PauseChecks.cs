// CLI-only test. The child has a hidden window and no game or browser.
static class PauseChecks
{
    public static int Pulse()
    {
        if (!Env.Test) return 2;
        using var sample = new Form { Text = "Fixture window", ShowInTaskbar = false };
        using var beat = EventWaitHandle.OpenExisting(Env.Name("PauseCheck" + Environment.GetEnvironmentVariable("VIBE_TEST_PULSE")));
        Console.WriteLine(sample.Handle.ToInt64());
        var end = Environment.TickCount64 + 35000;
        while (Environment.TickCount64 < end)
        {
            if (File.Exists(Env.PathOf("pulse.done"))) return 0;
            beat.Set(); Thread.Sleep(30);
        }
        return 4;
    }
    public static int Run()
    {
        if (!Env.Test || Directory.EnumerateFileSystemEntries(Env.Data).Any()) return 2;
        var id = Guid.NewGuid().ToString("N");
        using var beat = new EventWaitHandle(false, EventResetMode.AutoReset, Env.Name("PauseCheck" + id));
        var info = new ProcessStartInfo(Environment.ProcessPath!, "--pause-pulse")
        {
            UseShellExecute = false,
            CreateNoWindow = true,
            WindowStyle = ProcessWindowStyle.Hidden,
            RedirectStandardOutput = true
        };
        info.Environment["VIBE_TEST_PULSE"] = id;
        using var child = Process.Start(info)!;
        void Check(bool ok, string label)
        {
            if (!ok) throw new Exception(label);
            Console.WriteLine("PASS " + label);
        }
        try
        {
            var handle = child.StandardOutput.ReadLineAsync().WaitAsync(TimeSpan.FromSeconds(8)).GetAwaiter().GetResult();
            var game = new GuideWindow((nint)long.Parse(handle!));
            Check(game.Pid == child.Id && beat.WaitOne(1200), "only an isolated fixture can be used for the pause test");
            var selection = new PlayerPause("player", game.Key, "show", 300);
            using var guard = new EventWaitHandle(true, EventResetMode.ManualReset, Env.Name(MediaKeys.Marker(300, "PauseRequired")));
            Check(!MediaKeys.CanRouteMedia(300, 300) && MediaKeys.CanRouteMedia(301, 301), "protected player waits for its own live pause");
            using (var hold = OfflinePause.TestChild(game))
            {
                hold.AllowPlayer(300);
                Check(MediaKeys.CanRouteMedia(300, 300) && !MediaKeys.CanRouteMedia(300, 301), "only a focused player with a confirmed pause can receive input");
                beat.Reset();
                var start = Environment.TickCount64;
                var transfer = new MediaTransfer("player", game.Key, start + 15000);
                Check(transfer.Keep("player", game.Key, 200, 200, start) && !beat.WaitOne(400),
                  "game stays paused through Guide to Hub launch");
                Check(PlayerPause.FullPlayer("none", false, false, "player", "player", 300, 300, true),
                  "opened full-screen player before picture in picture");
                int menuSamples = 0, playerSamples = 0;
                while (Environment.TickCount64 - start < 9000)
                {
                    bool menu = Environment.TickCount64 - start is >= 2500 and < 5000;
                    if (menu) menuSamples++; else playerSamples++;
                    var focus = PlayerPause.MediaFocus(menu ? 200 : 300, 200, 300, menu);
                    if (!selection.Keep("player", game.Key, "show", focus, true, hold.Live) || beat.WaitOne(300))
                        throw new Exception("The fixture resumed during playback.");
                    hold.Heartbeat();
                }
                Check(menuSamples > 0 && playerSamples > 0 && !selection.Keep("player", game.Key, "show", 100, true, hold.Live),
                  "full-screen playback and menu keep pause until game focus returns");
                Check(hold.Live && game.Valid, "continuous pause during media control beyond one watchdog interval");
            }
            Check(beat.WaitOne(1500), "resume when returning to the game");
            Check(!MediaKeys.CanRouteMedia(300, 300), "releasing a pause revokes media controls");
            using var lost = OfflinePause.TestChild(game);
            lost.AllowPlayer(300);
            beat.Reset();
            Check(!beat.WaitOne(300) && beat.WaitOne(10200) && !lost.Live, "watchdog releases the game if the Hub stops responding");
            Check(!MediaKeys.CanRouteMedia(300, 300), "watchdog blocks media routing independently of the Hub poll");
        }
        finally
        {
            File.WriteAllText(Env.PathOf("pulse.done"), "");
            child.WaitForExit(1800);
        }
        return child.HasExited ? child.ExitCode : 3;
    }
}
