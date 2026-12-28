partial class Hub
{
    sealed class Drawer : Shell
    {
        readonly Hub hub;
        [DllImport("dwmapi")] static extern int DwmSetWindowAttribute(nint h, int key, ref int value, int size);
        public Drawer(Hub h) : base("Guide")
        {
            hub = h; Text = "Vibe Guide"; StartPosition = FormStartPosition.Manual; FormBorderStyle = FormBorderStyle.None;
            ShowInTaskbar = false; TopMost = true; BackColor = view.DefaultBackgroundColor = Color.FromArgb(24, 25, 39);
            Shown += (_, _) => { int round = 2; DwmSetWindowAttribute(Handle, 33, ref round, 4); };
            FormClosing += (_, e) => { if (e.CloseReason == CloseReason.UserClosing) { e.Cancel = true; hub.DismissGuide(hub.guideTarget); } };
        }
        public void Zoom(double z) => view.ZoomFactor = z * 96 / DeviceDpi;
        public void Notify(object state) => Send(state);
#if SHIELD_TEST
        public bool Initialized => ready;
#endif
#if GUIDE_LAB
  public Task<string> Read(string js)=>view.CoreWebView2!.ExecuteScriptAsync(js);
  public Task CapturePanel(Stream file)=>view.CoreWebView2.CapturePreviewAsync(CoreWebView2CapturePreviewImageFormat.Png,file);
#endif
        protected override Task<object?> Request(string op, JsonNode data) => hub.GuideAction(op, data);
    }
    Drawer? drawer;
    OfflinePause? offlinePause;
    GuideWindow? pauseWindow;
    bool pauseGames, awaitingPause;
    long pauseDeadline;
    void ReleaseOfflinePause()
    {
        awaitingPause = false; playerPause = null; mediaTransfer = null;
        offlinePause?.Dispose(); offlinePause = null;
    }
    void CheckOfflinePause()
    {
        if (offlinePause != null)
        {
            if (offlinePause.Live && pauseWindow?.Valid == true && GuideForeground() &&
               pauseWindow.Key == guideGame?.Key && EmulatorSession(pauseWindow) != null)
            {
                offlinePause.Heartbeat(); return;
            }
            ReleaseOfflinePause(); DismissGuide(0); return;
        }
        if (!awaitingPause) return;
        if (!GuideForeground() && Environment.TickCount64 < pauseDeadline) return;
        awaitingPause = false;
        try
        {
            if (!GuideForeground() || pauseWindow == null || !pauseWindow.Valid) throw new IOException("Focus unavailable.");
            offlinePause = BeginGamePause(pauseWindow);
            if (guideWarning == PauseFailure) guideWarning = "";
        }
        catch (Exception)
        {
            guideWarning = PauseFailure;
        }
        guideCheckAt = 0;
    }
    readonly EventWaitHandle guideOpen = new(false, EventResetMode.ManualReset, Env.Name("GuideVisible"));
    readonly EventWaitHandle mouseMode = new(false, EventResetMode.ManualReset, Env.Name(PadReport.MouseEvent));
    GuideWindow? guideOrigin;
    bool overlayPriority = OverlayPriority.Enabled, guideHadFocus, changingNavigation;
    long guideFocusDeadline, nextLayerCheck;

    bool CheckLayer(bool select = false)
    {
        long now = Environment.TickCount64;
        if (drawer?.Visible != true || (!select && now < nextLayerCheck)) return false;
        nextLayerCheck = now + (overlayPriority ? 60 : 180);
        if (!GuideWindow.RaiseIfCovered(drawer, overlayPriority)) return false;
        Env.Signal(OverlayPriority.Covered);
        return true;
    }
    bool waitForAppRelease;
    long checkMousePadAt;
    void SetMouseMode(bool enabled)
    {
        if (enabled) mouseMode.Set(); else mouseMode.Reset();
        checkMousePadAt = 0;
        waitForAppRelease = true;
        EndTilePress();
    }
    bool SuppressAppInput(bool connected, PadState state)
    {
        if (mouseMode.WaitOne(0))
        {
            if (Env.Active("PadAlive"))
            {
                var now = Environment.TickCount64;
                if (now < checkMousePadAt) return true;
                checkMousePadAt = now + 500;
                if (PadReport.Read() is not (null or PadRoute.Paused)) return true;
            }
            SetMouseMode(false);
        }
        if (!waitForAppRelease) return false;
        waitForAppRelease = connected && !controller.Neutral(state);
        return true;
    }
    readonly EventWaitHandle toggleRequest = new(false, EventResetMode.AutoReset, Env.Name("ToggleGuide"));
    readonly EventWaitHandle pauseChanged = new(false, EventResetMode.AutoReset, Env.Name("PauseGamesChanged"));
    readonly Dictionary<string, EventWaitHandle> guideButtons = new();
    readonly Dictionary<string, GuideWindow> guideChoices = [];
    bool startGuide = Environment.GetCommandLineArgs().Contains("--guide"), guideUpdating;
    long guideCheckAt, guideRearm;
    int guideRevision;
    void SetupGuide()
    {
        foreach (string name in PadState.Labels.Values.Append("backAll")) guideButtons[name] = new(false, EventResetMode.AutoReset, Env.Name("Guide." + name));
        guideCard.Clicked = () => { if (drawer?.Visible != true) ToggleGuide(); };
        FormClosed += (_, _) =>
        {
            ResetGuide(); guideCard.Dispose(); guideOpen.Dispose(); mouseMode.Dispose(); toggleRequest.Dispose(); pauseChanged.Dispose();
            foreach (var ev in guideButtons.Values) ev.Dispose();
        };
    }
    bool GuideInput()
    {
        try
        {
            if (routingControls) return true;
            if (pauseChanged.WaitOne(0))
            {
                bool enabled = GuideButtonSetting.PauseGames;
                if (enabled != pauseGames) ApplyPauseSetting(enabled);
            }
            if (drawer?.Visible != true) { CheckPlayerPause(); CheckGameControl(); }
            if (ready && (toggleRequest.WaitOne(0) || startGuide)) { startGuide = false; ToggleGuide(); }
            if (drawer?.Visible != true) return Environment.TickCount64 < guideRearm;
            if (offlinePause == null) ProtectGuideFocus();
            CheckOfflinePause();
            if (drawer?.Visible != true) return true;
            bool covered = CheckLayer();
            if (GuideForeground()) { guideHadFocus = true; guideFocusDeadline = Environment.TickCount64 + 500; }
            else if (!changingNavigation && !(overlayPriority && guideHadFocus) && !awaitingPause &&
                Environment.TickCount64 >= guideFocusDeadline && Native.GetForegroundWindow() != 0)
            {
                DismissGuide(0); return true;
            }
            foreach (var (key, ev) in guideButtons) if (ev.WaitOne(0))
            {
                if (key == "backAll") { DismissGuide(guideTarget); break; }
                if (awaitingPause || changingNavigation) continue;
                if (key == "a" && (covered || CheckLayer(select: true))) continue;
                if (!GuideForeground())
                {
                    if (overlayPriority && guideHadFocus)
                    {
                        if (key == "b") DismissGuide(0);
                        else Native.SetForegroundWindow(drawer.Handle);
                        break; // Never replay the press that returned focus.
                    }
                    continue;
                }
                // An unpaused native menu can also accept A or a D-pad command.
                // Allow Back, but never dispatch a second selection in this state.
                if (pauseWindow != null && pauseGames && offlinePause?.Live != true && key != "b") continue;
                drawer.Notify(new { key });
            }
            return true;
        }
        catch (Exception ex) { ReleaseOfflinePause(); Env.Log(ex); return false; }
    }
    void ToggleGuide()
    {
        if (drawer?.Visible == true) { if (!sessions.Any(s => s.busy)) DismissGuide(guideTarget); return; }
        if (switching || installing || sessions.Any(s => s.busy)) { Send(new { notice = "Wait for the current operation to finish." }); return; }
        var fg = Native.GetForegroundWindow(); Env.Signal("HideBoard");
        guideOrigin = null;
        if (fg != 0) try { guideOrigin = new GuideWindow(fg); } catch { }
        if (!Env.Active("PadAlive")) Env.Companion("Pad", true);
        DiscoverGame(fg); DiscoverVideo();
        if (mediaTransfer != null) ReleaseOfflinePause();
        if (playerPause != null) fg = PlayerPause.MediaFocus(fg, Handle, mediaHwnd, mediaControlsOpen);
        pauseGames = GuideButtonSetting.PauseGames; pauseWindow = null;
        if (fg != 0 && Native.Pid(fg) != Environment.ProcessId) try
            {
                var front = new GuideWindow(fg);
                if (PauseSupported(front) && !sessions.Any(s => s.proc?.Id == front.Pid && !Owns(s)))
                {
                    pauseWindow = front;
                    if (currentPlayer != "" && guideGame == null) SetGame(front);
                }
            }
            catch { }
        // Opening the Guide from Plex must not wake the game or mistake the
        // player window for a game. Reuse the exact hold until control changes.
        if ((fg == Handle || (PlayingPair || PlayingFull) && guideVideo?.H == fg || pauseWindow == null && PairedSession() != null) && guideGame is { Valid: true } paired &&
           !sessions.Any(s => (s.proc?.Id == paired.Pid || s.runtime?.Pid == paired.Pid) && (!Owns(s) || s.busy || s.needsCheck || s.opening)) &&
           (playerPause?.Game == paired.Key || PauseSupported(paired))) pauseWindow = paired;
        if (playerPause != null)
        {
            if (!CanHoldForVideo(fg) || !playerPause.Keep(currentPlayer, guideGame?.Key, guideVideo?.Key, fg, pauseGames, offlinePause?.Live == true))
                ReleaseOfflinePause();
            else playerPause = null;
        }
        awaitingPause = pauseGames && pauseWindow != null && offlinePause == null;
        pauseDeadline = Environment.TickCount64 + 1200;
        guideTarget = fg != 0 && (fg == mediaHwnd || fg == guideVideo?.H) ? fg : guideGame?.H ?? guideVideo?.H ?? Handle;
        if (HasPairControls)
        {
            returnGameUntil = 0;
            if (fg == guideGame!.H) pairControls!.SelectGame();
            guideTarget = pairControls!.PlayerSelected ? guideVideo!.H : guideGame.H;
        }
        if (guideChat?.H == fg) guideTarget = fg;
        if (pauseWindow?.H == fg) guideTarget = fg;
        LoadDisplay(guideGame?.H ?? guideVideo?.H ?? Handle);
        RefreshMediaGuard();
        drawer ??= new Drawer(this); PositionDrawer();
        foreach (var ev in guideButtons.Values) ev.Reset();
        drawer.Open(); drawer.BringToFront(); drawer.Activate(); PositionDrawer();
        guideHadFocus = GuideForeground();
        nextLayerCheck = 0;
        guideFocusDeadline = Environment.TickCount64 + 1200;
        nextGuideFocus = 0; ProtectGuideFocus(); guideOpen.Set();
        CheckOfflinePause();
        guideCheckAt = 0; guideRevision++;
        drawer.Notify(new { opened = true, state = GuideState() });
    }
    long nextGuideFocus;
    [DllImport("user32")] static extern bool AttachThreadInput(uint first, uint second, bool attach);
    [DllImport("user32")] static extern bool IsHungAppWindow(nint h);
    [DllImport("kernel32")] static extern uint GetCurrentThreadId();
    GuideWindow? minimizedForGuide;
    bool GuideForeground() => drawer?.Visible == true && Native.GetForegroundWindow() == drawer.Handle;
    void ProtectGuideFocus()
    {
        if (routingControls || drawer?.Visible != true || GuideForeground() || Environment.TickCount64 < nextGuideFocus) return;
        var foreground = Native.GetForegroundWindow();
        if (foreground != guideGame?.H && foreground != Handle && foreground != guideVideo?.H && foreground != guideChat?.H && foreground != pauseWindow?.H) return;
        nextGuideFocus = Environment.TickCount64 + 220;
        Native.Restore(drawer.Handle); drawer.Activate();
        if (!GuideForeground() && Native.GetForegroundWindow() == foreground &&
           new[] { guideGame, guideVideo, guideChat, pauseWindow }.Any(w => w?.H == foreground && w.Valid) && !IsHungAppWindow(foreground))
        {
            uint thread = Native.GetWindowThreadProcessId(foreground, out _), own = GetCurrentThreadId();
            // Keep the two window queues linked only during this handoff. Never
            // attach to a paused game or wait for app code while linked.
            if (thread != 0 && thread != own && AttachThreadInput(own, thread, true))
            {
                try { Native.SetForegroundWindow(drawer.Handle); }
                finally { AttachThreadInput(own, thread, false); }
            }
        }
        // Windows may refuse to transfer foreground on a background gamepad
        // event. Only a verified, managed emulator may be minimized as fallback.
        if (!pauseGames || GuideForeground() || guideGame is not { Valid: true } game || Native.GetForegroundWindow() != game.H ||
            ManagedGuideGame() == null || Native.IsIconic(game.H) || IsHungAppWindow(game.H)) return;
        minimizedForGuide = game;
        Native.ShowWindow(game.H, 6);
        Native.Restore(drawer.Handle); drawer.Activate();
    }
    bool routingControls;
    internal static Point? PlayerPointer(Rectangle player, Rectangle? inset, Point at)
    {
        if (player.Width <= 0 || player.Height <= 0) return null;
        if (player.Contains(at) && inset?.Contains(at) != true) return null;
        var center = new Point(player.Left + player.Width / 2, player.Top + player.Height / 2);
        return inset?.Contains(center) == true ? null : center;
    }
    async Task SelectPictureControl(GuideWindow target, bool video)
    {
        if (routingControls || !GuideForeground()) throw new IOException("Open the Guide again to choose a screen.");
        var originalRevision = guideRevision;
        bool held = offlinePause?.Live == true;
        bool Current() => !IsDisposed && !Disposing && drawer?.Visible == true && guideRevision == originalRevision &&
         !switching && guideOwner == currentPlayer && target.Valid && target.Key == (video ? guideVideo : guideGame)?.Key;
        routingControls = true;
        try
        {
            // Transfer focus while the Guide still owns the foreground. A pinned
            // window is allowed to remain above the window receiving input.
            bool keep = video && CanHoldForVideo(target.H);
            if (keep)
            {
                if (offlinePause?.Live != true)
                {
                    ReleaseOfflinePause();
                    awaitingPause = true; CheckOfflinePause();
                }
                if (offlinePause?.Live != true) throw new IOException("Could not pause the game. Pause it in-game before controlling the player.");
            }
            else
            {
                // Keep the old reservation until Windows confirms the game took focus.
                // DismissGuide commits it on success. A failed switch leaves Back intact.
                ReleaseOfflinePause();
                if (!video && held) target.WaitForResume();
            }
            for (int attempt = 0; attempt < 3 && Current(); attempt++)
            {
                var fg = Native.GetForegroundWindow();
                if (fg != 0 && fg != drawer!.Handle && fg != Handle && fg != guideGame?.H && fg != guideVideo?.H) break;
                if (fg != target.H) target.Foreground();
                if (video && target.H == mediaHwnd && stream != null && Native.GetForegroundWindow() == target.H)
                    stream.Browser.Focus();
                await Task.Delay(45);
                if (!Current()) return;
                if (Native.GetForegroundWindow() != target.H) continue;
                if (keep && (offlinePause?.Live != true || !CanHoldForVideo(target.H)))
                    throw new IOException("Game pause changed. Open the Guide again.");
                if (video && HasPairControls) { pairControls!.SelectPlayer(); returnGameUntil = 0; }
                SetMouseMode(false);
                guideTarget = target.H;
                DismissGuide(guideTarget);
                CheckInsetOrder();
                // The controller's A button clicks at the pointer. Keep its first click
                // on the selected player, even when the game is sitting over the video.
                if (video && target.H == mediaHwnd && target.Valid && Native.GetForegroundWindow() == target.H &&
                   PlayerPointer(target.Bounds, picture == "game" ? guideGame?.Bounds : null, Cursor.Position) is { } pt)
                    Native.SetCursorPos(pt.X, pt.Y);
                return;
            }
            if (Current()) throw new IOException("Windows did not switch controls. Try again or use windowed mode.");
        }
        finally
        {
            routingControls = false;
            guideFocusDeadline = Environment.TickCount64 + 1200;
            if (held && offlinePause?.Live != true && Current() && GuideForeground() && pauseGames && pauseWindow?.Valid == true)
            {
                awaitingPause = true; CheckOfflinePause();
            }
        }
    }
    void DismissGuide(nint target, bool launching = false)
    {
        bool toGame = HasPairControls && target == guideGame?.H;
        if (toGame) ArmGameControl();
        EndGuidePause(target, launching);
        if (drawer?.Visible != true) return;
        if (toGame && GuideForeground() && guideGame?.Valid == true && !Native.IsIconic(target) && !IsHungAppWindow(target))
            Native.SetForegroundWindow(target);
        guideOpen.Reset(); guideRearm = Environment.TickCount64 + 300;
        drawer.Hide(); guideRevision++;
        var minimized = minimizedForGuide; minimizedForGuide = null;
        if (minimized?.Valid == true && minimized.Key == guideGame?.Key && Native.IsIconic(minimized.H) && target != 0 && target != Handle && !IsHungAppWindow(minimized.H))
            Native.ShowWindow(minimized.H, 4);
        if (target == 0) return;
        if (target != Handle && !new[] { guideGame, guideVideo, guideChat, pauseWindow }.Any(w => w?.H == target && w.Valid)) target = Handle;
        // Windows can still report a just-resumed game as hung. Keep its
        // controller reservation while it wakes, without activating the Hub.
        if (target == guideGame?.H && IsHungAppWindow(target))
        {
            if (toGame) return;
            target = Handle;
        }
        if (target == Handle && TrayHidden) return;
        Native.Restore(target);
        if (target == Handle) { Activate(); view.Focus(); }
        if (target == mediaHwnd) stream?.Browser.Focus();
    }
    void RefreshAudio()
    {
        var game = guideGame?.Valid == true ? guideGame : null;
        var video = guideVideo?.Valid == true ? guideVideo : null;
        var chat = guideChat?.Valid == true ? guideChat : null;
        bool song = MusicSource;
        var mediaIds = new HashSet<int>(); var chatIds = new HashSet<int>();
        var web = !song && video != null && video.H == mediaHwnd ? stream?.Browser.CoreWebView2 : null;
        if (shield != null && video?.H == shield.Handle) mediaIds.Add(Environment.ProcessId);
        if (web != null) try
            {
                foreach (var proc in web.Environment.GetProcessInfos()) mediaIds.Add(proc.ProcessId);
            }
            catch { }
        else if (!song && video != null && (!video.Browser || video.H == mediaHwnd && browser != null && browser.Id == video.Pid))
        {
            if (grayjayHost is { HasExited: false } root && OwnVideo(video)) mediaIds = GuideAudio.Tree(root.Id);
            else if (video.Browser) mediaIds = GuideAudio.Tree(video.Pid);
            else mediaIds.Add(video.Pid);
        }
        foreach (var name in new[] { "Discord", "DiscordPTB", "DiscordCanary" })
            foreach (var p in Process.GetProcessesByName(name)) using (p) if (chat == null || name.Equals(chat.Name, StringComparison.OrdinalIgnoreCase)) chatIds.Add(p.Id);
        if (song && guideMusic.App is "Spotify" or "TIDAL" or "MusicBee" or "VLC")
        {
            foreach (var p in Process.GetProcessesByName(guideMusic.App)) using (p) mediaIds.Add(p.Id);
        }
        guideAudio.Scan(pid =>
        {
            bool g = game != null && !game.Browser && pid == game.Pid;
            bool m = mediaIds.Contains(pid), c = chatIds.Contains(pid);
            if ((g ? 1 : 0) + (m ? 1 : 0) + (c ? 1 : 0) != 1) return null;
            return g ? "game" : m ? "media" : "discord";
        }, web, mediaHwnd.ToString());
    }
    bool MusicSource => (picture == "music" || guideMusic.Selected != null && guideVideo == null) && !(HasMedia && new[] { "Spotify", "TIDAL", "YouTube Music", "SoundCloud" }.Contains(guideService, StringComparer.OrdinalIgnoreCase));
    string GameLabel => sessions.FirstOrDefault(s => Owns(s) && s.proc != null && (s.proc.Id == guideGame?.Pid || s.runtime != null && s.runtime.Key == guideGame?.Key))?.game.name ?? guideGame?.Name ?? "Game";
    string VideoLabel => guideVideo == null ? "Video" : guideVideo.H == mediaHwnd && guideService != "" ? guideService : guideVideo.Name;
    object GuideState()
    {
        bool music = MusicSource;
        var m = guideAudio.Status("media"); var g = guideAudio.Status("game"); var d = guideAudio.Status("discord");
        var managedGame = ManagedGuideGame();
        return new
        {
            mouseControl = mouseMode.WaitOne(0),
            overlayPriority,
            controllerNavigation = ControllerNavigation.Read(),
            padRoute = PadReport.Read()?.ToString(),
            side = smartSide,
            cap = duckLevel,
            pref = gamePref != "",
            input = shield != null,
            active = currentPlayer != "",
            corner,
            size,
            picture,
            showMode,
            parked = guideSuspended,
            checkpoint = managedGame != null,
            dolphin = managedGame?.native?.engine == "dolphin",
            tracked = PairedSession() != null,
            game = guideGame?.Key,
            video = guideVideo?.Key,
            chat = guideChat?.Key,
            gameName = GameLabel,
            videoName = VideoLabel,
            trayHidden = TrayHidden,
            stickShortcuts,
            canSeek = stream != null,
            control = guideTarget == guideGame?.H ? "game" : guideTarget == guideVideo?.H ? "video" : "",
            mediaName = music ? guideMusic.App : VideoLabel,
            managed = HasMedia,
            grayjayState = grayjay?.Playback.State,
            target = guideTarget == guideGame?.H ? "Game" : guideTarget == guideVideo?.H ? VideoLabel : guideTarget == guideChat?.H ? "Discord" : "Hub",
            audio = new { game = g, media = m, discord = d },
            outputs = guideAudio.Outputs(),
            mediaKey = music ? guideMusic.App : guideVideo?.Key,
            music = guideMusic.Info(),
            warning = guideWarning,
            gameBar = GuideButtonSetting.State(),
            guideLogo = GuideButtonSetting.Logo,
            pauseGames,
            emulatorPause = EmulatorTarget,
            gamePaused = offlinePause?.Live == true,
            pauseForVideo = offlinePause?.Live == true && guideVideo != null && CanHoldForVideo(guideVideo.H),
            power = GuidePower.Read() ?? (controller.index >= 0 ? controller.Battery : ""),
            display = guideScreen.DeviceName.Split('\\').Last(),
            family = controller.Family
        };
    }
    async void GuideTick()
    {
        if (routingControls || guideUpdating || Disposing || IsDisposed) return;
        var now = Environment.TickCount64;
        if (now < guideCheckAt) return;
        guideCheckAt = now + ((drawer?.Visible == true || picture != "none") ? 900 : 1800);
        if (switching) return;
        if (currentPlayer == "")
        {
            if (drawer?.Visible == true) drawer.Notify(new { state = GuideState() });
            return;
        }
        guideUpdating = true; int v = guideRevision;
        try
        {
            if (guideGame != null && !guideGame.Valid)
            {
                bool paired = picture != "none" && !guideSuspended;
                SetGame(null);
                if (paired && guideVideo?.Valid == true)
                {
                    LoadDisplay(guideVideo.H); guideTarget = guideVideo.H;
                    if (drawer?.Visible != true) guideVideo.Foreground();
                }
                else if (drawer?.Visible != true && !switching && !TrayHidden) ReturnHome();
            }
            if (guideVideo != null && !guideVideo.Valid && !HasMedia) GuideMediaEnded();
            CheckInsetOrder();
            if (guideChat != null && !guideChat.Valid) { if (picture == "chat") EndLayout(); guideChat = null; }
            if (drawer?.Visible != true && picture == "none" && !guideAudio.Dirty) return;
            if (!Screen.AllScreens.Any(s => s.DeviceName == guideDisplay))
            {
                EndLayout(); guideDisplay = ""; LoadDisplay(Handle); PositionDrawer();
            }
            if (drawer?.Visible == true || picture == "music")
            {
                await guideMusic.Refresh();
                if (routingControls || v != guideRevision || IsDisposed || currentPlayer == "") return;
            }
            if (drawer?.Visible == true || picture == "voice" || guideAudio.Routing) RefreshAudio();
            if (picture == "music" && guideMusic.Selected == null) { EndLayout(); guideWarning = "The music session ended."; }
            if (picture is "music" or "voice") PaintCard();
            if (drawer?.Visible == true) drawer.Notify(new { state = GuideState() });
        }
        catch (Exception e) { Env.Log(e); }
        finally { guideUpdating = false; }
    }
    object WindowList(string role)
    {
        guideChoices.Clear();
        foreach (var w in GuideWindow.List())
        {
            if (role == "discord" && !w.Discord || role != "discord" && w.Discord) continue;
            if (role == "game" && (w.Pid == guideVideo?.Pid || w.H == mediaHwnd)) continue;
            if (role == "video" && (w.Pid == guideGame?.Pid || w.H == mediaHwnd)) continue;
            if (sessions.Any(s => s.proc?.Id == w.Pid && (role != "game" || !Owns(s) || s.busy || s.needsCheck || s.opening))) continue;
            guideChoices[w.Key] = w;
        }
        return guideChoices.Values.Select(w => new { key = w.Key, name = w.Name, title = w.Title }).ToArray();
    }
    object ServiceList()
    {
        var list = new List<object> { new { id = "hdmi-shield", name = "Shield · HDMI input" } };
        if (Profiles.Get(Profiles.Read(), currentPlayer)["services"] is JsonArray rows)
            foreach (var r in rows) if (r.S("id").StartsWith("media-"))
            {
                list.Add(new { id = r.S("id"), name = r.S("name") });
            }
        return list;
    }
    GameSession? ManagedGuideGame() => guideGame == null ? null : sessions.FirstOrDefault(s => Owns(s) && s.slot != null && !s.needsCheck && !s.busy && s.proc?.Id == guideGame.Pid);
    void ReturnHome()
    {
        if (IsDisposed || Disposing || switching || currentPlayer == "") return;
        base.Open(); Send(new { guideHome = currentPlayer });
    }
    async Task WithGuideSaveFocus(Func<Task> save)
    {
        // A native checkpoint needs uninterrupted foreground input. Suppress the
        // Guide's focus timer and controller actions until save and exit complete.
        if (routingControls) throw new IOException("Wait for the current operation to finish.");
        routingControls = true;
        var paused = EmulatorTarget && offlinePause?.Live == true ? pauseWindow : null;
        try
        {
            // RetroArch must process the save command. Dolphin and mGBA also
            // require a running event loop before control can return to the Hub.
            if (paused != null) { ReleaseOfflinePause(); paused.WaitForResume(); }
            await save();
        }
        catch
        {
            if (paused != null && paused.Key == guideGame?.Key && paused.Valid && drawer?.Visible == true && pauseGames)
            {
                awaitingPause = true; pauseDeadline = Environment.TickCount64 + 1200;
                CheckOfflinePause();
            }
            throw;
        }
        finally
        {
            routingControls = false;
            // Time spent waiting for the native save isn't time spent losing focus.
            guideFocusDeadline = Environment.TickCount64 + 1200;
            nextGuideFocus = guideCheckAt = 0;
            foreach (var ev in guideButtons.Values) ev.Reset();
            toggleRequest.WaitOne(0);
        }
    }
    async Task SnapshotClose(string key)
    {
        var s = ManagedGuideGame();
        if (s == null || guideGame?.Key != key || !guideGame.Valid || s.proc == null || s.slot == null)
            throw new IOException("This game needs an in-game save. Leave it open.");
        var who = currentPlayer; bool paired = picture != "none" && !guideSuspended;
        await WithGuideSaveFocus(() => SaveSession(s, () => currentPlayer == who && sessions.Contains(s) && Env.Load("profiles.json").S("current") == who, RestoreGuideMix, showHub: false));
        DismissGuide(0); SetGame(null);
        if (paired && guideVideo?.Valid == true) { guideVideo.Foreground(); return; }
        ReturnHome(); Send(new { notice = "Snapshot saved. Choose Load state to resume." });
    }
    [DllImport("user32")] static extern bool PostMessageW(nint h, uint message, nint wp, nint lp);
    void CloseFromGuide(string role, string identity)
    {
        bool game = role == "game"; var w = game ? guideGame : guideVideo;
        if (w == null || !w.Valid || w.Key != identity || w.H == Handle || w.Discord) throw new IOException("Window changed. Select it again.");
        if (game && sessions.Any(s => s.proc?.Id == w.Pid && (!Owns(s) || s.busy || s.needsCheck))) throw new IOException("Check this game in its own profile.");
        if (game && IsHungAppWindow(w.H)) throw new IOException("The game is not responding. Return to Hub and wait for it to recover.");
        RestoreGuideMix();
        if (!game && w.H == mediaHwnd && (stream != null || shield != null || BoundGrayjay)) { DismissGuide(0); StopMedia(); return; }
        if (w.Pid == Environment.ProcessId || !PostMessageW(w.H, 0x10, 0, 0)) throw new IOException("Use the app’s own Exit command.");
        DismissGuide(game && ManagedGuideGame()?.native?.engine == "dolphin" ? 0 : w.H);
    }
    async Task<object?> GuideAction(string op, JsonNode d)
    {
        string action = d.S("action"), key = d.S("key");
        int.TryParse(d.S("value"), out var value);
        if (op == "init") { PositionDrawer(); return GuideState(); }
        if (drawer?.Visible != true || routingControls) throw new IOException("Reopen the Guide.");
        if (op == "guideAction" && action == "overlayPriority")
        {
            if (!GuideForeground() || BusyForTray || changingNavigation || key is not ("on" or "off"))
                throw new IOException("Return to the Guide to change overlay priority.");
            OverlayPriority.Save(key == "on");
            overlayPriority = OverlayPriority.Enabled;
            return GuideState();
        }
        if (op == "guideAction" && action == "controllerNavigation")
        {
            if (changingNavigation || offlinePause != null || awaitingPause)
                throw new IOException("Finish the current task or resume the game before changing Windows navigation.");
            int revision = guideRevision;
            changingNavigation = true;
            try
            {
                await ControllerNavigation.Apply(d, GuideForeground(), BusyForTray);
                return revision == guideRevision && drawer?.Visible == true ? GuideState() : null;
            }
            finally
            {
                changingNavigation = false;
                guideFocusDeadline = Environment.TickCount64 + 1200;
            }
        }
        if (action == "controls")
        {
            if (key is not ("app" or "mouse") || !GuideForeground() || switching || installing || awaitingPause)
                throw new IOException("Reopen the Guide to switch controls.");
            var origin = guideOrigin;
            if (key == "mouse")
            {
                var route = PadReport.Read();
                if (route == null || !Env.Active("PadAlive")) throw new IOException("Open Vibe Pad and try again.");
                if (route == PadRoute.Paused) throw new IOException("Resume desktop controls in Vibe Pad first.");
                if (route is PadRoute.Game or PadRoute.Reserved ||
                   origin != null && (origin.H == guideGame?.H || MediaKeys.GameOwnsPad(origin.H)))
                    throw new IOException("Switch to the app or pop-up first. Game controls are protected.");
            }
            if (origin is not { Valid: true } || Native.IsIconic(origin.H) || IsHungAppWindow(origin.H))
            {
                if (key == "mouse") throw new IOException("That window is unavailable. Switch to the app and reopen the Guide.");
                SetMouseMode(false); DismissGuide(0); return null;
            }
            bool managed = origin.H == Handle || origin.H == guideVideo?.H || origin.H == guideGame?.H;
            if (!managed)
            {
                // Transfer while the Guide still owns focus. On refusal the user can
                // retry or go Back without silently switching some other app to mouse.
                Native.SetForegroundWindow(origin.H);
                if (Native.GetForegroundWindow() != origin.H || !origin.Valid)
                    throw new IOException("Windows could not return to that window. Switch to the app and try again.");
            }
            SetMouseMode(key == "mouse");
            DismissGuide(managed ? origin.H : 0);
            return null;
        }
        if (action == "dismiss") { DismissGuide(guideTarget); return null; }
        if (action == "trayHub")
        {
            if (BusyForTray) throw new IOException("Finish the current task before hiding the Hub.");
            HideHub();
            DismissGuide(guideTarget == Handle ? 0 : guideTarget);
            return null;
        }
        if (action == "minimizeHub")
        {
            // Preserve normal game or video focus without restoring the Hub first.
            DismissGuide(guideTarget == Handle ? 0 : guideTarget);
            WindowState = FormWindowState.Minimized;
            return null;
        }
        if (action == "home") { Open(); if (currentPlayer != "") ReturnHome(); return null; }
        if (action == "pad") { DismissGuide(0); Env.Companion("Pad"); return null; }
        if (action == "system" && key is "up" or "down" or "mute") { Native.Tap(key == "up" ? 175 : key == "down" ? 174 : 173); return GuideState(); }
        if (action == "mixer") { DismissGuide(0); Env.Start("ms-settings:apps-volume"); return null; }
        // The same device preferences are available in the tray before sign-in.
        if (action == "pauseGames" && key is "on" or "off")
        {
            ApplyPauseSetting(GuideButtonSetting.SavePause(key == "on")); return GuideState();
        }
        if (action == "gameBar") { GuideButtonSetting.Change(key); return GuideState(); }
        if (action == "guideLogo" && key is "on" or "off") { GuideButtonSetting.SetLogo(key == "on"); return GuideState(); }
        if (action == "gameBarSettings") { DismissGuide(0); GuideButtonSetting.Open(); return null; }
        if (currentPlayer == "" || guideOwner != currentPlayer || switching || installing || Env.Load("profiles.json").S("current") != currentPlayer)
            throw new IOException("Choose a player in VibeHub first.");
        if (sessions.Any(s => s.busy)) throw new IOException("Wait for the game operation to finish.");
        if (action is "release" or "layout" or "focus" or "select" or "park" or "closeGame" or "closeVideo" or "snapshot") pendingVideo = null;
        bool heldOnEntry = offlinePause != null;
        bool wake = action is "park" or "closeGame" or "pausePair";
        try
        {
            if (wake)
            {
                ReleaseOfflinePause();
                if (heldOnEntry && EmulatorTarget) pauseWindow!.WaitForResume();
            }
            guideWarning = "";
            switch (action)
            {
                case "stickShortcuts":
                    Env.Save("picture-shortcuts.json", new { enabled = key == "on" });
                    stickShortcuts = key == "on"; quickArmed = false; quickDirection = 0;
                    break;
                case "smart":
                    smartSide = !smartSide;
                    try { if (picture == "video" && !guideSuspended) PlacePair("video", insetOnly: true); SaveDisplay(); } catch { smartSide = !smartSide; throw; }
                    break;
                case "balance": duckOff = false; duckLevel = duckLevel switch { 35 => 60, 60 => 0, _ => 35 }; SaveDisplay(); nextBalance = 0; break;
                case "pausePair": await ParkBoth(); return null;
                case "togglePlayback": await TogglePlayback(); break;
                case "seek" when key is "back" or "next":
                    if (stream == null || guideVideo is not { } video || !OwnVideo(video) || await PlayerState(key) is "unknown" or "idle" or "unavailable")
                        throw new IOException("This stream cannot seek. Use the player's controls.");
                    break;
                case "games": Open(); Send(new { guideGames = currentPlayer }); return null;
                case "windows": return WindowList(key);
                case "services": return ServiceList();
                case "serviceControls": DismissGuide(PlayingFull ? mediaHwnd : 0); ShowMediaMenu(); return null;
                case "launch":
                    if (HasMedia) throw new IOException("Close the open service first.");
                    if (guideVideo != null || picture != "none") { EndLayout(); guideVideo = null; }
                    DismissGuide(0, launching: key != "hdmi-shield"); base.Open(); Send(new { guideLaunch = key, guideOwner = currentPlayer }); return null;
                case "select":
                    {
                        if (!guideChoices.TryGetValue(key, out var w) || !w.Valid) throw new IOException("Window unavailable. Refresh the list.");
                        switch (d.S("role"))
                        {
                            case "game" when w.Pid != guideVideo?.Pid && !w.Discord: SetGame(w); guideTarget = w.H; LoadDisplay(w.H); PositionDrawer(); break;
                            case "video" when !HasMedia && w.Pid != guideGame?.Pid && !w.Discord: EndLayout(); guideVideo = w; guideService = w.Name; break;
                            case "discord" when w.Discord: RestoreWindows(); ClearPairControls(); picture = "none"; guideSuspended = false; guideChat = w; break;
                            default: throw new IOException("Select a different window.");
                        }
                        break;
                    }
                case "release": EndLayout(); guideChat = null; if (!HasMedia) guideVideo = null; SetGame(null); guideTarget = Handle; break;
                case "corner": Preference(true, value); break;
                case "size": Preference(false, value); break;
                case "layout":
                    if (key is not ("video" or "game" or "hidden" or "chat" or "music" or "voice")) throw new IOException("Unknown layout.");
                    if (key == "music" && HasMedia && !new[] { "Spotify", "TIDAL", "YouTube Music", "SoundCloud" }.Contains(guideService, StringComparer.OrdinalIgnoreCase)) throw new IOException("Close the video service before pinning a music player.");
                    if (picture == "music" && key != "music" || key == "music" && picture != "music") { EndLayout(); }
                    PlacePair(key);
                    if (key is "hidden" or "chat" or "voice" or "music") guideTarget = guideGame?.H ?? Handle;
                    else if (guideGame != null && guideTarget != guideVideo?.H) guideTarget = guideGame.H;
                    if (key == "video" && d.B("play"))
                    {
                        if (guideGame != null)
                        {
                            guideTarget = guideGame.H;
                            if (HasPairControls) pairControls!.SelectGame();
                        }
                        if (!BusyForTray) HideHub();
                    }
                    break;
                case "focus":
                    {
                        var target = key switch { "game" => guideGame, "video" => guideVideo, "chat" => guideChat, _ => null };
                        if (target?.Valid != true || target.Key != d.S("source")) throw new IOException("Window changed. Select it again.");
                        if (guideSuspended && picture != "none") PlacePair(picture);
                        if (key == "video" && picture is "hidden" or "chat" or "voice") PlacePair(picture == "hidden" && showMode == "game" ? "game" : "video");
                        if ((key is "game" or "video") && (PlayingPair || PlayingFull && guideGame?.Key == pauseWindow?.Key) && guideGame != null && guideVideo != null)
                            await SelectPictureControl(target, key == "video");
                        else { SetMouseMode(false); DismissGuide(target.H); }
                        return null;
                    }
                case "closeGame": case "closeVideo": CloseFromGuide(action == "closeGame" ? "game" : "video", key); return null;
                case "snapshot": await SnapshotClose(key); return null;
                case "park":
                    if (guideGame?.Key != key || !guideGame.Valid) throw new IOException("The game window changed.");
                    DismissGuide(0); EndLayout(); if (!IsHungAppWindow(guideGame.H)) Native.ShowWindow(guideGame.H, 6); ReturnHome(); return null;
                case "session": if (picture == "music" || MusicSource && guideAudio.Dirty) EndLayout(); guideMusic.Select(value); await guideMusic.Refresh(); break;
                case "transport": await guideMusic.Transport(key); await guideMusic.Refresh(); break;
                case "discord":
                    {
                        var chosen = guideChat?.Valid == true ? guideChat : GuideWindow.List().FirstOrDefault(w => w.Discord);
                        if (chosen != null) { DismissGuide(0); chosen.Foreground(); return null; }
                        string path = Path.Combine(Env.Local, "Discord", "Update.exe");
                        if (!File.Exists(path)) throw new IOException("Open Discord on the desktop, then choose its window.");
                        DismissGuide(0); Env.Start(path, "--processStart", "Discord.exe"); return null;
                    }
                case "audio": RefreshAudio(); guideAudio.Change(key, d.S("mode"), value); break;
                case "route":
                    if ((key == "game" ? guideGame?.Key : key == "discord" ? guideChat?.Key : MusicSource ? guideMusic.App : guideVideo?.Key) != d.S("source") && (key != "discord" || guideChat != null))
                        throw new IOException("Audio source changed. Choose it again.");
                    RefreshAudio(); guideAudio.Route(key, d.S("device")); break;
                case "restore": duckOff = true; if (!guideAudio.Restore()) guideWarning = "Check the Windows mixer to restore the missing audio source."; break;
                default: throw new IOException("Unknown Guide action.");
            }
            if (IsDisposed || drawer?.Visible != true || guideOwner != currentPlayer) return null;
            if (heldOnEntry && pauseGames && pauseWindow?.Valid == true && offlinePause == null && GuideForeground())
            {
                awaitingPause = true; CheckOfflinePause();
            }
            RefreshAudio(); PaintCard(); return GuideState();
        }
        catch
        {
            if (wake && heldOnEntry && pauseGames && pauseWindow?.Valid == true && offlinePause == null && GuideForeground())
            {
                awaitingPause = true; CheckOfflinePause();
            }
            throw;
        }
    }
}
