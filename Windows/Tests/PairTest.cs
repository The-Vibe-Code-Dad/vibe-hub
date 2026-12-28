// Exercise the real Hub launch and Guide logic on an isolated Windows desktop.
// The child is an empty test form, and the silent video is generated in memory.
static class PairTest
{
    [STAThread]
    static int Main(string[] args)
    {
        if (!Env.Test || string.IsNullOrEmpty(Environment.GetEnvironmentVariable("VIBE_TEST_DATA"))) return 2;
        if (args is ["--input-child"] && Console.IsInputRedirected)
        {
            Console.ReadLine();
            return 42;
        }
        if (args is ["--library-checks"] or ["-test", _] or ["--test-retro", _, _, _])
        {
            Verify.Main(args.Length == 1 ? Array.Empty<string>() : args);
            return 0;
        }
        if (args is ["--flow-checks"]) return Hub.CheckFlow();
        if (args is ["--dolphin-pointer"]) return DolphinPointerTests.Run();
        if (args is ["--picker-checks"]) return Hub.CheckPickers();
        if (args is ["--controller-pointer"]) return ControllerPointerTests.Run();
        if (args is ["--emulators", ..]) return EmulatorChecks.Run(args.Skip(1).ToArray()).GetAwaiter().GetResult();
        if (args is ["--profile-checks"]) return ProfileChecks.Run();
        if (args is ["--firmware-checks"]) return FirmwareLibrary.CheckRouting();
        if (args is ["--pause-checks"]) return PauseChecks.Run();
        if (args is ["--pause-pulse"]) return PauseChecks.Pulse();
        if (args is ["--credit-checks"]) { CreditChecks.Run().GetAwaiter().GetResult(); return 0; }
        if (args is ["--guide-checks"]) return GuideChecks.Run();
        if (args is ["--notice-popup"])
        {
            Environment.SetEnvironmentVariable("VIBE_NOTICE_TEST", "1");
            return Trial.RunHidden();
        }
        if (args is ["--tv-sections"]) { Hub.CheckTVSections("tv-" + Guid.NewGuid().ToString("N")); return 0; }
        if (args.Length == 0 && Environment.GetEnvironmentVariable("VIBE_PAIR_CHILD") == null) return Trial.RunHidden();
        var desk = args.Length == 2 ? args[1] : Environment.GetEnvironmentVariable("VIBE_PAIR_CHILD") ?? "";
        if (!Trial.Private(desk)) return 3;
        Application.SetHighDpiMode(HighDpiMode.PerMonitorV2); Application.EnableVisualStyles();
        Application.SetUnhandledExceptionMode(UnhandledExceptionMode.ThrowException);
        try
        {
            if (Environment.GetEnvironmentVariable("VIBE_NOTICE_TEST") == "1")
                return UpdateNoticeChecks.Popup();
            if (args.Length == 0 || args is ["--fullscreen"] && Environment.GetEnvironmentVariable("VIBE_JELLYFIN_CHECK") == "1")
            {
                using var sample = new Form
                {
                    Text = "Fixture window",
                    FormBorderStyle = FormBorderStyle.None,
                    StartPosition = FormStartPosition.Manual,
                    Bounds = new Rectangle(50, 50, 640, 400)
                };
                using var beat = new EventWaitHandle(false, EventResetMode.AutoReset, Env.Name(desk + "Heartbeat"));
                using var pulse = new Timer { Interval = 45, Enabled = true }; pulse.Tick += (_, _) => beat.Set();
                using var timer = new Timer { Interval = 29000, Enabled = true }; timer.Tick += (_, _) => sample.Close();
                Application.Run(sample); return 0;
            }
            Environment.SetEnvironmentVariable("VIBE_PAIR_CHILD", desk);
            using var host = new Hub(); host.StartPairTest(); Application.Run(); return Environment.ExitCode;
        }
        catch (Exception e) { Trial.Log(e.ToString()); return 1; }
    }
}
partial class Hub
{
    public void StartPairTest() { poll.Stop(); events.Stop(); _ = Handle; BeginInvoke(() => CheckPair()); }
    static void Expect(bool pass, string name)
    {
        if (!pass) throw new Exception(name);
        Trial.Log("PASS " + name);
    }
    async Task MustReject(string op, JsonNode data, string why)
    {
        try { await Request(op, data); } catch (IOException) { Trial.Log("PASS " + why); return; }
        throw new Exception("Should have rejected " + why);
    }
    async Task WaitUntil(Func<bool> ok, int ms = 5000)
    {
        long end = Environment.TickCount64 + ms;
        while (!ok())
        {
            if (Environment.TickCount64 > end) throw new TimeoutException($"Window did not settle. {guideWarning} {picture} parked={guideSuspended} fg={Native.GetForegroundWindow()} sessions={sessions.Count} pending={pendingVideo != null} candidate={pendingVideo?.Candidate} game={guideGame?.Key} video={guideVideo?.Key} bound={mediaHwnd} actual={stream?.Handle} current={sessions.Select(WindowFor).FirstOrDefault()?.Key}");
            await Task.Delay(60); MonitorGames(); CheckVideoLaunch();
        }
    }
    async Task CheckExternal(JsonNode play, string page)
    {
        using var listener = new System.Net.Sockets.TcpListener(System.Net.IPAddress.Loopback, 0);
        listener.Start();
        var port = ((System.Net.IPEndPoint)listener.LocalEndpoint).Port;
        using var timeout = new CancellationTokenSource(20000);
        var serve = Task.Run(async () =>
        {
            while (!timeout.IsCancellationRequested)
            {
                try
                {
                    using var client = await listener.AcceptTcpClientAsync(timeout.Token);
                    var net = client.GetStream();
                    using var reader = new StreamReader(net);
                    while (await reader.ReadLineAsync(timeout.Token) is { Length: > 0 }) { }
                    var bytes = Encoding.UTF8.GetBytes(page);
                    await net.WriteAsync(Encoding.ASCII.GetBytes($"HTTP/1.1 200 OK\r\nContent-Type: text/html\r\nContent-Length: {bytes.Length}\r\nConnection: close\r\n\r\n"));
                    await net.WriteAsync(bytes);
                }
                catch (OperationCanceledException) { break; }
                catch (IOException) { }
            }
        });
        try
        {
            var data = JsonSerializer.SerializeToNode(new
            {
                owner = currentPlayer,
                profile = currentPlayer,
                serviceName = "Test video",
                keys = "Standard",
                mode = "External",
                browser = "Edge",
                url = $"http://127.0.0.1:{port}/"
            })!;
            await Request("openMedia", data);
            // Wait for the current Edge window to load the fixture, not a fixed startup delay.
            await WaitUntil(() =>
            {
                WatchMedia(); DiscoverVideo(); return guideVideo is { Valid: true } w &&
             w.Pid == browser?.Id && w.CurrentTitle.Contains("Local playback");
            }, 15000);
            var external = guideVideo!;
            Expect(external.Valid && external.Pid == browser!.Id && external.CurrentTitle.Contains("Local playback"), "Dedicated Edge window shows local video");
            var large = external.Bounds;
            await Request("play", play);
            await WaitUntil(() => picture == "video" && guideGame?.Valid == true, 15000);
            await Task.Delay(1200); WatchMedia(); CheckInsetOrder();
            Expect(guideGame!.Bounds == guideScreen.Bounds && guideTarget == guideGame.H && external.Above(guideGame) &&
              external.Bounds.Width < large.Width * .6 && videoIdentity(), "External player stays in the inset above a full-screen window");
            bool videoIdentity() => mediaHwnd == external.H && guideVideo?.Key == external.Key && external.Valid;
            sessions[0].proc!.CloseMainWindow();
            await WaitUntil(() => sessions.Count == 0);
            guideCheckAt = 0; GuideTick(); await Task.Delay(300);
            Expect(videoIdentity() && !external.Top && Math.Abs(external.Bounds.Width - large.Width) < 32, "Same Edge player restored after exit");
        }
        finally
        {
            if (browser is { HasExited: false } proc) proc.CloseMainWindow();
            timeout.Cancel(); await serve;
        }
    }
    async void CheckPair()
    {
        try
        {
            var player = "dev-player";
            if (Environment.GetEnvironmentVariable("VIBE_PRIORITY_CHECKS") == "1")
            {
                await CheckOverlayPriority(); Environment.ExitCode = 0; return;
            }
            if (Environment.GetEnvironmentVariable("VIBE_CARE_CHECKS") == "1")
            {
                await CheckEmulatorCare(); Environment.ExitCode = 0; return;
            }
            if (Environment.GetEnvironmentVariable("VIBE_ROM_CHECKS") is { } romMode)
            {
                await CheckRomOrganiser(romMode); Environment.ExitCode = 0; return;
            }
            if (Environment.GetEnvironmentVariable("VIBE_STARTUP_CHECKS") is "smoke" or "bridge")
            {
                await CheckStartup(); Environment.ExitCode = 0; return;
            }
            if (Environment.GetEnvironmentVariable("VIBE_JELLYFIN_CHECK") == "1")
            {
                await CheckJellyfin(player); Environment.ExitCode = 0; return;
            }
            if (Environment.GetEnvironmentVariable("VIBE_WEBSITE_CHECK") == "1")
            {
                await CheckWebsite(); Environment.ExitCode = 0; return;
            }
            if (Environment.GetEnvironmentVariable("VIBE_GRAYJAY_CHECK") == "1")
            {
                await TestGrayjay(player); Environment.ExitCode = 0; return;
            }
            if (Environment.GetEnvironmentVariable("VIBE_LAUNCH_CHECKS") == "1")
            {
                await CheckDolphinLaunch(player);
                Environment.ExitCode = 0; return;
            }
            await CheckPlaybackReports();
            await CheckInput();
            Expect(GuideAudio.Limit(95, 35) == 35 && GuideAudio.Limit(24, 35) == 24 && GuideAudio.Limit(73, 0) == 73, "Automatic mix never raises a quiet game");
            var stick = new PadState { buttons = 128, rx = -30000 };
            Expect(StickAction(stick) == 1 && StickAction(new PadState { buttons = 128, rx = 30000 }) == 2 && StickAction(new PadState { buttons = 128, ry = 30000 }) == 3 && StickAction(new PadState { buttons = 128, ry = -30000 }) == 4 && StickAction(new PadState { rx = -30000 }) == 0, "Right-stick shortcut directions and neutral guard");
            var display = new Rectangle(0, 0, 1920, 1080);
            for (int i = 0; i < 4; i++) for (int j = 0; j < 3; j++)
                {
                    var r = SafeCorner(display, display, 10d / 9, i, j);
                    if (r.IntersectsWith(new Rectangle(360, 0, 1200, 1080)) || !display.Contains(r)) throw new Exception("Overlap");
                }
            Expect(true, "Twelve side placements stay clear of the 10 to 9 game image");
            // Let the normal initial player picker finish before configuring the test
            // profile. A blocked profile change can otherwise initialize it mid-test.
            base.Open();
            await WaitUntil(() => ready && reconnected, 12000);
            Env.Save("profiles.json", new { current = player, players = new[] { new { id = player, name = "Local test" } } });
            currentPlayer = player;
            var title = new Title("dummy", "Sample", "PC", Environment.ProcessPath!, "pc", true);
            lib.games[title.id] = title;
            // Use two synthetic windows on the isolated test desktop, with no game process.
            using (var first = new Form())
            using (var second = new Form())
            {
                var a = new GameSession(player, title, null) { runtime = new GuideWindow(first.Handle), last = 2 };
                var b = new GameSession("other", title, null) { runtime = new GuideWindow(second.Handle), last = 1 };
                sessions.AddRange([a, b]);
                DiscoverGame(first.Handle);
                DiscoverGame(second.Handle);
                Expect(guideGame?.H == first.Handle, "The Guide ignores another player's foreground game");
                b.owner = player;
                DiscoverGame(second.Handle);
                Expect(guideGame?.H == second.Handle, "The Guide follows a second owned foreground game");
                picture = "video";
                DiscoverGame(first.Handle);
                Expect(guideGame?.H == second.Handle, "An explicit picture layout retains the game");
                picture = "none";
                SetGame(null);
                sessions.Clear();
            }
            var request = JsonSerializer.SerializeToNode(new { profile = player, owner = player, game = "dummy", capture = false })!;
            var screen = Screen.PrimaryScreen!;
            Env.Save(Path.Combine(Profiles.Folder(player), "guide.json"), new Dictionary<string, object> { { screen.DeviceName, new { corner = 2, size = 0 } } });
            using var viewWindow = stream = new StreamWindow(this);
            viewWindow.Show();
            var env = await CoreWebView2Environment.CreateAsync(null, Env.PathOf("TestVideo"));
            await stream.Browser.EnsureCoreWebView2Async(env);
            var web = stream.Browser.CoreWebView2;
            var page = """
   <title>Local playback</title>
   <style>body{margin:0;background:black}video{width:100%;height:100%}</style>
   <video muted autoplay playsinline></video><script>
   const c=document.createElement('canvas');c.width=320;c.height=180;
   const g=c.getContext('2d'),v=document.querySelector('video');
   setInterval(()=>{g.fillStyle='#22335a';g.fillRect(0,0,320,180);g.fillStyle='white';g.fillText(performance.now(),10,90)},40);
   v.srcObject=c.captureStream(20);v.play();
   </script>
   """;
            web.NavigateToString(page);
            async Task<double> Clock()
            {
                var raw = await web.ExecuteScriptAsync("document.querySelector('video')?.currentTime||0");
                return double.Parse(raw, System.Globalization.CultureInfo.InvariantCulture);
            }
            for (int i = 0; i < 50 && await Clock() < .1; i++) await Task.Delay(100);
            double start = await Clock(); Expect(start > 0, "In-memory video playing before launch");
            RegisterMedia(stream.Handle); mediaOwner = player;
            await web.ExecuteScriptAsync("document.querySelector('video').pause()");
            Expect(!await PlaybackAllowsPair(), "Paused player does not trigger automatic picture in picture");
            await web.ExecuteScriptAsync("document.querySelector('video').play()");
            await Task.Delay(350);
            Expect(await PlaybackAllowsPair(), "Playing video triggers automatic pairing");
            var before = stream.Bounds; var handle = stream.Handle;
            var wrong = request.DeepClone(); wrong["owner"] = "other";
            await MustReject("play", wrong, "Different owner blocked");
            await MustReject("leaveProfile", request, "Profile switching remains blocked with media");
            lib.games["dummy"] = title with { kind = "app" };
            await MustReject("play", request, "Unrelated launcher blocked");
            lib.games["dummy"] = title with { path = Env.PathOf("does-not-exist.exe") };
            await MustReject("play", request, "Missing game fails before moving video");
            Expect(stream.Bounds == before && sessions.Count == 0 && pendingVideo == null, "Launch failure leaves video intact");
            lib.games["dummy"] = title;
            await Request("play", request);
            Expect(sessions.Count == 1 && stream.Bounds == before && pendingVideo != null, "Waits for verified window before moving video");
            await WaitUntil(() => picture == "video", 15000);
            var game = guideGame!; var video = guideVideo!;
            using (var bridge = Process.GetCurrentProcess())
            {
                var tracked = sessions.Single(); var proc = tracked.proc;
                try
                {
                    tracked.proc = bridge; tracked.runtime = game;
                    Expect(bridge.Id != game.Pid && PairedSession() == tracked && WindowFor(tracked) == game, "A linked session follows its verified game window across launcher PIDs");
                    tracked.runtime = video;
                    Expect(PairedSession() == null, "An unrelated runtime does not inherit a game window");
                }
                finally { tracked.proc = proc; tracked.runtime = null; }
            }
            if (OperatingSystem.IsWindowsVersionAtLeast(10, 0, 22000))
            {
                using var beat = EventWaitHandle.OpenExisting(Env.Name(Environment.GetEnvironmentVariable("VIBE_PAIR_CHILD") + "Heartbeat"));
                Expect(beat.WaitOne(500), "Independent test game has an active frame timer");
                using (var hold = OfflinePause.TestChild(game))
                {
                    beat.Reset();
                    Expect(hold.Live && !beat.WaitOne(370), "Offline pause stops the test game only");
                }
                Expect(beat.WaitOne(1500), "Disposing the Guide pause returns game input");
                using (var lost = OfflinePause.TestChild(game))
                {
                    beat.Reset();
                    Expect(beat.WaitOne(10000) && !lost.Live, "Unresponsive Guide releases the pause automatically");
                }
            }
            var expected = GuideWindow.Inset(screen.WorkingArea, 2, 0);
            await Task.Delay(1100); CheckInsetOrder();
            Expect(game.Valid && game.Bounds == screen.Bounds && game.Pid == sessions.Single().proc!.Id, "Only the requested process fills its display");
            Expect(guideTarget == game.H && video.Above(game) && video.H == handle && video.Bounds == expected, "Video moves above the game at the saved corner and size, game gets controls");
            Expect(await Clock() > start, "Playback advances without restarting");
            Close();
            Expect(TrayHidden && !IsDisposed && HasPairControls && guideTray != null && !guideSuspended,
              "Closing the library preserves the same pair in the tray");
            Expect(video.Above(game) && stream.Handle == handle && video.Bounds == expected && await Clock() > start,
              "Same player stays above game with library hidden");
            Expect(!stickShortcuts && !PairInput(true, stick), "In-game right stick is reserved for gameplay by default");
            Open();
            Expect(Visible && !TrayHidden && guideSuspended, "Opening the library from the tray parks the pair");
            Close();
            await WaitUntil(() => !guideSuspended || Visible, 3000);
            Trial.Log($"Tray reopen hidden={TrayHidden} suspended={guideSuspended} pair={HasPairControls} above={video.Above(game)} target={guideTarget == game.H} mode={picture} parked={parkedKey != ""} owner={guideOwner == currentPlayer} gameValid={game.Valid} videoValid={video.Valid} warning={guideWarning}");
            Expect(TrayHidden && !guideSuspended && HasPairControls && video.Above(game) && guideTarget == game.H,
              "Closing the library restores the parked inset and game controls");
            base.Open();
            Preference(true, 1); Preference(false, 2);
            gamePref = ""; guideDisplay = ""; LoadDisplay(game.H);
            Expect(corner == 1 && size == 2, "Reloads saved per-game layout");
            var pref = Env.Load(GuideFile)?[screen.DeviceName];
            Expect(pref.S("corner") == "2" && pref?["games"]?["dummy"].S("corner") == "1", "Game preferences do not replace display defaults");
            Preference(true, 2); Preference(false, 0);
            PlacePair("game"); Expect(game.Top && video.Bounds == screen.Bounds, "Swap views");
            PlacePair("video"); Expect(video.Top && game.Bounds == screen.Bounds && video.Bounds == expected, "Swap back restores full-size game and inset");
            PlacePair("hidden"); Expect(game.Bounds == screen.Bounds, "Hide keeps game full screen");
            PlacePair("video");
            ParkGuide(); Expect(guideSuspended && video.Bounds == before, "Parking restores previous video size");
            await Request("play", request);
            await WaitUntil(() => !guideSuspended && picture == "video");
            Expect(sessions.Count == 1 && game.Bounds == screen.Bounds && video.Bounds == expected, "Resume restores pair without a second launch");
            Expect(sessions[0].proc!.CloseMainWindow(), "Fixture exits normally");
            await WaitUntil(() => sessions.Count == 0);
            guideCheckAt = 0; GuideTick();
            Expect(stream.Bounds == before && !video.Top && picture == "none" && guideTarget == video.H, "Game exit restores the same video");
            Expect(await Clock() > start && stream.Handle == handle, "Original playback is still active");
            await Request("play", request);
            mediaOwner = "other"; CheckVideoLaunch();
            Expect(pendingVideo == null && video.Bounds == before, "Changed owner cancels a pending inset");
            mediaOwner = player;
            await WaitUntil(() => WindowFor(sessions[0])?.ReadyForPlay == true);
            await Request("play", request);
            await WaitUntil(() => picture == "video", 15000);
            var remaining = guideGame!;
            stream.Close(); stream = null; EndMedia();
            Expect(remaining.Valid && guideTarget == remaining.H && picture == "none", "Closing video returns controls to running game");
            // Windows reports no foreground window on an inactive desktop. Exercise
            // the actual focus timer and controller queue without injecting keystrokes.
            ToggleGuide(); await WaitUntil(() => drawer?.Visible == true);
            try
            {
                await WithGuideSaveFocus(async () =>
                {
                    guideButtons["backAll"].Set(); toggleRequest.Set();
                    guideCheckAt = 0;
                    for (int i = 0; i < 48; i++)
                    {
                        GuideInput(); GuideTick();
                        if (guideCheckAt != 0 || drawer?.Visible != true || !remaining.Valid) throw new Exception("Guide interrupted checkpoint input");
                        await Task.Delay(16);
                    }
                    guideFocusDeadline = 0; // Even a long save gets a fresh focus interval.
                    throw new IOException("fixture save failed");
                });
            }
            catch (IOException e) when (e.Message == "fixture save failed") { }
            GuideInput();
            Expect(!routingControls && remaining.Valid && drawer?.Visible == true && guideFocusDeadline > Environment.TickCount64, "Guide suspends input during save and discards queued actions on failure");
            guideButtons["backAll"].Set(); GuideInput();
            Expect(drawer?.Visible == false && remaining.Valid, "Guide accepts fresh controls after a failed checkpoint and keeps the game open");
            sessions[0].proc!.CloseMainWindow();
            await WaitUntil(() => sessions.Count == 0);
            var rom = title with { kind = "rom", platform = "Game Boy", path = Env.PathOf("never-opened.gb") };
            var settings = new Setup(); settings.players[rom.platform] = new(Env.PathOf("retroarch.exe"), "-L \"demo.dll\" \"{rom}\"");
            var extra = store.Arguments(player, rom, settings, false, false, false, 0, true);
            var config = File.ReadAllText(Path.Combine(store.Slot(player, rom), "vibe.cfg"));
            Expect(extra.Contains("--appendconfig") && config.Contains("video_windowed_fullscreen = \"true\"") && config.Contains("video_fullscreen = \"true\"")
               && config.Contains("ui_menubar_enable = \"false\"") && config.Contains("config_save_on_exit = \"false\""), "Paired RetroArch config requests borderless full screen without writing global settings");
            SetGame(null);
            await CheckExternal(request, page);
            Environment.ExitCode = 0;
        }
        catch (Exception e) { Trial.Log("FAIL " + e); Environment.ExitCode = 1; }
        finally
        {
            foreach (var s in sessions) try { if (s.proc is { } p && p.MainModule?.FileName == Environment.ProcessPath) p.CloseMainWindow(); } catch { }
            Application.ExitThread();
        }
    }
}
