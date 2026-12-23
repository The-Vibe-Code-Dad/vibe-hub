partial class Hub
{
    // Keep a completely separate, unprivileged WebView for arbitrary websites.
    // It has no local virtual hosts, message bridge or access to the game library.
    sealed class StreamWindow : Form
    {
        public readonly WebView2 Browser = new() { Dock = DockStyle.Fill, DefaultBackgroundColor = Color.Black };
        public StreamWindow(Hub parent)
        {
            Text = "VibeHub · Media"; Icon = parent.Icon; BackColor = Color.Black;
            StartPosition = FormStartPosition.Manual; FormBorderStyle = FormBorderStyle.None;
            Bounds = Screen.FromControl(parent).Bounds; Controls.Add(Browser);
        }
        public async Task LoadSite(string folder, Uri uri, Action menu, StreamExtras extras)
        {
            var env = await CoreWebView2Environment.CreateAsync(null, folder);
            await Browser.EnsureCoreWebView2Async(env);
            if (IsDisposed) return;
            var core = Browser.CoreWebView2;
            long lastRecovery = 0;
            core.ProcessFailed += (_, e) =>
            {
                if (Disposing || IsDisposed) return;
                var reason = e.ProcessFailedKind;
                if (reason is not (CoreWebView2ProcessFailedKind.BrowserProcessExited or CoreWebView2ProcessFailedKind.RenderProcessExited)) return;
                BeginInvoke((Action)(() =>
                {
                    if (Disposing || IsDisposed) return;
                    long now = Environment.TickCount64;
                    if (reason == CoreWebView2ProcessFailedKind.RenderProcessExited && (lastRecovery == 0 || now - lastRecovery > 60000))
                    {
                        try { lastRecovery = now; core.Reload(); return; } catch (Exception) { }
                    }
                    // Keep the game and recover its controls even if the web process is gone.
                    Close();
                }));
            };
            core.Settings.IsWebMessageEnabled = false;
            core.Settings.AreHostObjectsAllowed = false;
            core.Settings.AreDevToolsEnabled = false;
            core.Settings.IsStatusBarEnabled = false;
            core.Settings.IsPasswordAutosaveEnabled = false;
            core.Settings.IsGeneralAutofillEnabled = false;
            core.Settings.AreDefaultContextMenusEnabled = false;
            core.PermissionRequested += (_, e) => e.State = CoreWebView2PermissionState.Deny;
            core.DownloadStarting += (_, e) => e.Cancel = true;
            core.NavigationStarting += (_, e) =>
            {
                try { MediaKeys.Address(e.Uri); } catch { e.Cancel = true; }
            };
            core.NewWindowRequested += (_, e) =>
            {
                e.Handled = true;
                if (e.IsUserInitiated) try { var link = MediaKeys.Address(e.Uri); BeginInvoke(() => core.Navigate(link.AbsoluteUri)); } catch (IOException) { }
            };
            core.WindowCloseRequested += (_, _) => BeginInvoke(Close);
            Browser.KeyDown += (_, e) =>
            {
                if (e.KeyCode == Keys.F10) { e.Handled = true; BeginInvoke(menu); }
                if (e.KeyCode == Keys.Escape && !core.ContainsFullScreenElement) { e.Handled = true; BeginInvoke(Close); }
            };
            await extras.Attach(core);
            core.Navigate(uri.AbsoluteUri);
            Activate(); Browser.Focus();
        }
    }
    readonly EventWaitHandle mediaMenu = new(false, EventResetMode.AutoReset, Env.Name("MediaMenu"));
    readonly EventWaitHandle mediaStop = new(false, EventResetMode.AutoReset, Env.Name("MediaStop"));
    EventWaitHandle? mediaMarker;
    StreamWindow? stream;
    StreamExtras? features;
    Process? browser;
    IntPtr mediaHwnd;
    string scheme = "Standard", mediaHost = "", mediaOwner = "";
    bool mediaLoading, closingMedia, compactBrowser;
    bool HasMedia => mediaLoading || stream != null || browser != null || shield != null;
    static object MediaBrowsers(string raw)
    {
        var installed = new[] { "Brave", "Edge", "Chrome", "Chromium", "Firefox", "Vivaldi" }.Where(s => LocateBrowser(s) != null).ToArray();
        return new { installed, external = raw != "" && MediaKeys.PreferExternal(MediaKeys.Address(raw).Host) };
    }
    static (string name, string exe)? LocateBrowser(string choice)
    {
        (string name, string path)[] options = [
         ("Edge",@"Microsoft\Edge\Application\msedge.exe"),
   ("Chrome",@"Google\Chrome\Application\chrome.exe"),
   ("Chromium",@"Chromium\Application\chrome.exe"),
   ("Brave",@"BraveSoftware\Brave-Browser\Application\brave.exe"),
   ("Firefox",@"Mozilla Firefox\firefox.exe"),
   ("Vivaldi",@"Vivaldi\Application\vivaldi.exe")];
        foreach (var opt in options.Where(o => choice == "Any" || choice == o.name))
            foreach (var root in new[] { Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86), Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), Env.Local })
            {
                var path = Path.Combine(root, opt.path);
                if (root != "" && File.Exists(path)) return (opt.name, path);
            }
        return null;
    }
    void RegisterMedia(IntPtr win)
    {
        if (win == IntPtr.Zero || win == mediaHwnd) return;
        mediaMarker?.Dispose(); mediaHwnd = win;
        RefreshMediaGuard();
        mediaMarker = new(true, EventResetMode.ManualReset, Env.Name(MediaKeys.Marker(win, scheme)));
        if (guideGame != null && PauseCandidate(guideGame))
        {
            DiscoverVideo(); CheckPlayerPause();
        }
    }
    // Edge can relaunch itself under a second PID before creating the player.
    // Accept only a new visible descendant of the process just started here.
    static Process? MediaSuccessor(Process parent, string exe, DateTime launched)
    {
        var family = GuideAudio.Tree(parent.Id);
        foreach (var w in GuideWindow.List().Where(w => w.Pid != parent.Id && family.Contains(w.Pid)))
        {
            Process? candidate = null;
            try
            {
                candidate = Process.GetProcessById(w.Pid);
                if (candidate.StartTime.ToUniversalTime() >= launched && w.Valid && candidate.MainWindowHandle == w.H &&
                   string.Equals(candidate.MainModule?.FileName, exe, StringComparison.OrdinalIgnoreCase))
                {
                    var selected = candidate; candidate = null; return selected;
                }
            }
            catch (Exception e) when (e is ArgumentException or InvalidOperationException or System.ComponentModel.Win32Exception) { }
            finally { candidate?.Dispose(); }
        }
        return null;
    }
    async Task<object> OpenMedia(JsonNode d)
    {
        if (d.S("mode") == "Jellyfin") return await OpenJellyfin();
        var url = MediaKeys.Address(d.S("url"));
        string mode = d.S("mode"), choice = d.S("browser"), note = "";
        if (mode is not ("Automatic" or "Built-in" or "External" or "Grayjay") || choice is not ("Any" or "Edge" or "Chrome" or "Chromium" or "Brave" or "Firefox" or "Vivaldi") || !MediaKeys.Schemes.Contains(d.S("keys")))
            throw new IOException("Check the browser and control settings for this service.");
        if (HasMedia)
        {
            if (grayjay != null && mode == "Grayjay" && GrayjayView.Source(url) is { } source)
                return ReturnToGrayjay(source, d.S("serviceName"));
            ShowMediaMenu(); throw new IOException("Close the active service before opening another.");
        }
        var folder = Path.Combine(Profiles.Folder(currentPlayer), "Streaming");
        compactBrowser = false; scheme = d.S("keys"); mediaHost = url.Host; mediaOwner = currentPlayer;
        guideService = d.S("serviceName");
        bool pair = HasGuideGame();
        mediaLoading = true; closingMedia = false;
        try
        {
            if (pair) PrepareMediaPause();
            Env.Signal("HideBoard"); Env.Companion("Pad", true);
            if (mode == "Grayjay") return await OpenGrayjay(url, pair);
            features = new StreamExtras(folder, d["extras"], url); await features.Prepare();
            if (mode == "External" || mode == "Automatic" && MediaKeys.PreferExternal(url.Host))
            {
                var found = LocateBrowser(choice);
                if (found is { } app)
                {
                    var info = new ProcessStartInfo(app.exe) { UseShellExecute = false };
                    var profile = Directory.CreateDirectory(Path.Combine(folder, app.name)).FullName;
                    var ext = features.Extension(app.name, !d.B("toolbar"));
                    if (app.name == "Firefox")
                    {
                        foreach (var arg in new[] { "-no-remote", "-profile", profile, "-new-window", url.AbsoluteUri }) info.ArgumentList.Add(arg);
                    }
                    else
                    {
                        foreach (var arg in new[] { "--user-data-dir=" + profile, "--no-first-run", "--no-default-browser-check", "--disable-background-mode" }) info.ArgumentList.Add(arg);
                        if (ext != null) info.ArgumentList.Add("--load-extension=" + ext);
                        compactBrowser = ext != null && !d.B("toolbar");
                        if (d.B("toolbar")) { info.ArgumentList.Add("--new-window"); info.ArgumentList.Add(url.AbsoluteUri); }
                        else info.ArgumentList.Add("--app=" + url.AbsoluteUri);
                    }
                    try
                    {
                        var launched = DateTime.UtcNow;
                        browser = Process.Start(info) ?? throw new IOException("Could not start the browser.");
                        // Chromium creates its actual window asynchronously. Never use an unrelated open browser.
                        for (int i = 0; i < 100 && browser != null; i++)
                        {
                            if (browser.HasExited)
                            {
                                var replacement = MediaSuccessor(browser, app.exe, launched);
                                if (replacement == null) { await Task.Delay(100); continue; }
                                browser.Dispose(); browser = replacement;
                            }
                            browser.Refresh();
                            if (browser.MainWindowHandle != IntPtr.Zero)
                            {
                                RegisterMedia(browser.MainWindowHandle);
                                // Start large but resizable. Kiosk mode can reject a later inset.
                                if (!pair && !d.B("toolbar")) try
                                    {
                                        var playerWindow = new GuideWindow(mediaHwnd);
                                        if (playerWindow.Valid && playerWindow.Pid == browser.Id)
                                            playerWindow.Position(playerWindow.FrameFor(Screen.FromControl(this).Bounds), false);
                                    }
                                    catch (Exception e) { Env.Log(e); note = "Use the browser's window controls to adjust playback size."; }
                                Native.Restore(mediaHwnd); return new { engine = app.name, note };
                            }
                            await Task.Delay(100);
                        }
                        if (browser != null && !browser.HasExited) return new { engine = app.name, note = "Waiting for the media browser window." };
                        browser?.Dispose(); browser = null;
                        throw new IOException("Close the separate streaming browser and try again.");
                    }
                    catch (Exception ex) when (browser == null && mode == "Automatic" && ex is System.ComponentModel.Win32Exception or IOException) { }
                }
                if (mode == "External") throw new IOException("Install the selected browser or choose Built-in in service options.");
                note = "External browser unavailable. Using the built-in player.";
            }
            var player = stream = new StreamWindow(this);
            player.FormClosed += (_, _) => { if (player == stream) { stream = null; EndMedia(); } };
            player.Show(); RegisterMedia(player.Handle);
            try { await player.LoadSite(Path.Combine(folder, "WebView2"), url, ShowMediaMenu, features); }
            catch { if (!player.IsDisposed) player.Close(); throw; }
            if (player.IsDisposed) throw new IOException("Media closed.");
            return new { engine = "Built-in", note };
        }
        finally
        {
            mediaLoading = false;
            if (!HasMedia && mediaTransfer != null) ReleaseOfflinePause();
        }
    }
    void EndMedia()
    {
        mediaControlsOpen = false;
        if (mediaTransfer != null || playerPause != null) ReleaseOfflinePause();
        ClearPark();
        mediaOwner = "";
        bool returnGame = GuideMediaEnded();
        mediaMarker?.Dispose(); mediaMarker = null; mediaHwnd = IntPtr.Zero;
        ClearMediaGuard();
        browser?.Dispose(); browser = null; jellyfinWindow = null; ReleaseGrayjay(); features = null; closingMedia = false;
        Env.Signal("HideBoard");
        if (!Disposing && !IsDisposed)
        {
            if (Visible && !returnGame && sessions.Count == 0) Open();
            Send(new { mediaEvent = "closed" });
        }
    }
    (string game, string video, string mode)? menuPair;
    void ShowMediaMenu()
    {
        if (mediaHwnd == IntPtr.Zero || IsDisposed) return;
        playerFocusRequest++;
        Env.Signal("HideBoard");
        bool preserve = PlayingFull && playerPause != null;
        if (PlayingPair && guideGame is { Valid: true } game && guideVideo is { } video && OwnVideo(video))
            menuPair = (game.Key, video.Key, picture);
        else if (!mediaControlsOpen) menuPair = null;
        mediaControlsOpen = true;
        if (preserve) base.Open(); else Open();
        CheckPlayerPause();
        var host = stream?.Browser.Source?.Host ?? mediaHost;
        Send(new { mediaEvent = "menu", host });
    }
    void WatchMedia()
    {
        bool stop = mediaStop.WaitOne(0), menu = mediaMenu.WaitOne(0);
        if (mediaLoading || !HasMedia) return;
        if (stream != null && features != null) try { features.Refresh(stream.Browser); } catch (InvalidOperationException) {/* Browser teardown */}
        if (browser != null)
        {
            if (browser.HasExited) { EndMedia(); return; }
            // CEF may report a zero-size input window as its main handle.
            if (grayjay != null)
            {
                if (!BoundGrayjay) { EndMedia(); return; }
            }
            else if (jellyfinWindow != null)
            {
                if (!jellyfinWindow.Valid) { EndMedia(); return; }
            }
            else { browser.Refresh(); RegisterMedia(browser.MainWindowHandle); }
        }
        if (stop) StopMedia();
        else if (menu) ShowMediaMenu();
    }
    void StopMedia()
    {
        if (HasMedia) RestoreGuideMix();
        if (shield != null) { shield.Close(); return; }
        if (stream != null) { stream.Close(); return; }
        if (browser == null || browser.HasExited) { EndMedia(); return; }
        if (!closingMedia)
        {
            try
            {
                closingMedia = jellyfinWindow is { } client ? client.Valid && client.Pid == browser.Id && PostMessageW(client.H, 0x10, 0, 0) :
                 grayjay == null ? browser.CloseMainWindow() : BoundGrayjay && PostMessageW(tvSurface!.Child, 0x10, 0, 0);
            }
            catch (InvalidOperationException) { }
            if (!closingMedia) { Native.Restore(mediaHwnd); Send(new { notice = "Close the player window to finish." }); }
        }
        else if (mediaHwnd != IntPtr.Zero) Native.Restore(mediaHwnd);
    }
    async Task<bool> MediaCommand(string command, bool fromMenu = false)
    {
        if (!HasMedia) return false;
        if (command == "stop") { StopMedia(); return true; }
        var target = mediaHwnd;
        if (target == IntPtr.Zero || browser != null && (browser.HasExited || (grayjay != null ? !BoundGrayjay : Native.Pid(target) != browser.Id))) throw new IOException("Waiting for the media window.");
        // The TV UI dismisses its menu before handing focus to the renderer.
        if ((mediaControlsOpen || fromMenu) && menuPair is { } pair && guideSuspended && parkedVideo == "" &&
           guideGame is { Valid: true } game && game.Key == pair.game && guideVideo is { } video &&
           video.Key == pair.video && OwnVideo(video) && guideOwner == currentPlayer && !switching && !installing)
        {
            LoadDisplay(game.H);
            if (Visible && WindowState != FormWindowState.Minimized) WindowState = FormWindowState.Minimized;
            PlacePair(pair.mode);
            pairControls!.SelectPlayer(); guideTarget = target; returnGameUntil = 0;
        }
        menuPair = null;
        if (grayjay != null && command == "resume")
        {
            var window = new GuideWindow(target);
            if (!OwnVideo(window) || grayjayHost?.HasExited != false) throw new IOException("Grayjay is closing.");
            if (!PlayingPair && parkedVideo == "") FillGrayjay(window);
            FocusGrayjay(window);
        }
        else Native.Restore(target);
        stream?.Browser.Focus(); tvSurface?.FocusContent();
        mediaControlsOpen = false; CheckPlayerPause();
        if (command == "resume" || shield != null) return true;
        if (grayjay != null && command == "play") { await TogglePlayback(); return true; }
        await Task.Delay(125);
        if (mediaHwnd == target && Native.GetForegroundWindow() == target)
        {
            if (command == "back" && stream != null) { if (stream.Browser.CanGoBack) stream.Browser.GoBack(); }
            else if (command == "reload" && stream != null) stream.Browser.Reload();
            else MediaKeys.Send(scheme, command);
        }
        return true;
    }
    void DisposeMedia()
    {
        ReleaseGrayjay(); shield?.Dispose(); stream?.Dispose(); mediaMarker?.Dispose(); browser?.Dispose(); mediaStop.Dispose(); mediaMenu.Dispose();
    }
}
