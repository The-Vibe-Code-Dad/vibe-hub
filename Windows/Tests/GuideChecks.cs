// Run Tests with --guide-checks, VIBE_LAB=1 and a new VIBE_TEST_DATA directory.
// Does not start a game, show a window or change the Windows account.
static class GuideChecks
{
    public static int Run()
    {
        if (!Env.Test || Directory.EnumerateFileSystemEntries(Env.Data).Any()) return 2;
        void Check(bool ok, string name)
        {
            if (!ok) throw new Exception(name);
            Console.WriteLine("PASS " + name);
        }
        Check(GuideButtonSetting.PauseGames, "pause defaults on");
        Check(OverlayPriority.Enabled && ControllerNavigation.Read() == "default", "mouse-only desktop defaults on and keeps Windows unchanged");
        OverlayPriority.Save(false);
        Check(!OverlayPriority.Enabled, "explicit desktop shortcut preference survives reload");
        OverlayPriority.Save(true);
        Check(OverlayPriority.Enabled && ControllerNavigation.Read() == "default", "priority is independent of Windows navigation");
        OverlayPriority.Save(false);
        JsonObject Navigation(string target) => new()
        {
            ["key"] = target,
            ["confirmed"] = true,
            ["previous"] = ControllerNavigation.Read()
        };
        void RefuseNavigation(JsonObject request, string reason, bool foreground = true, bool busy = false)
        {
            try { ControllerNavigation.Command(request, foreground, busy, ControllerNavigation.Read()); throw new Exception("Unexpected navigation acceptance"); }
            catch (IOException) { Check(true, "Refuse Windows navigation change with " + reason); }
        }
        RefuseNavigation(new() { ["key"] = "off", ["previous"] = "default" }, "no confirmation");
        RefuseNavigation(new() { ["key"] = "off", ["previous"] = "default", ["confirmed"] = "true" }, "string confirmation");
        RefuseNavigation(new() { ["key"] = "off", ["previous"] = "on", ["confirmed"] = true }, "stale state");
        RefuseNavigation(Navigation("off /f"), "invalid target");
        RefuseNavigation(Navigation("off"), "lost focus", false);
        RefuseNavigation(Navigation("off"), "pending work", busy: true);
        RefuseNavigation(Navigation("default"), "unchanged setting");
        foreach (var target in new[] { "off", "on", "default" })
        {
            var request = Navigation(target);
            var start = ControllerNavigation.Command(request, true, false, ControllerNavigation.Read());
            const string navPath = @"HKLM\SOFTWARE\Microsoft\Input\Settings\ControllerProcessor\ControllerToVKMapping";
            string[] args = target == "default" ? ["delete", navPath, "/v", "Enabled", "/f"] :
             ["add", navPath, "/v", "Enabled", "/t", "REG_DWORD", "/d", target == "off" ? "0" : "1", "/f"];
            Check(start.FileName == Path.Combine(Environment.SystemDirectory, "reg.exe") &&
              start.UseShellExecute && start.Verb == "runas" && start.ArgumentList.SequenceEqual(args),
              "approval is scoped to the fixed Windows navigation value for " + target);
            ControllerNavigation.Apply(request, true, false).GetAwaiter().GetResult();
            Check(ControllerNavigation.Read() == target && !OverlayPriority.Enabled, "isolated Windows setting reads back " + target);
        }
        nint window = Environment.ProcessId + 200000;
        using (var marker = new EventWaitHandle(true, EventResetMode.ManualReset, Env.Name(MediaKeys.Marker(window, "Standard"))))
        using (var self = Process.GetCurrentProcess())
        using (var route = new PairControls("g.1", "p.1", window, self.Id, self.StartTime.Ticks))
        {
            Check(route.Matches("g.1", "p.1") && !route.Matches("g.2", "p.1") && !route.Matches("g.1", "p.2"), "exact game and player identities");
            Check(MediaKeys.Scheme(window) == "Standard" && MediaKeys.GameOwnsPad(window), "new pair reserves controller even with foreground player");
            foreach (var layout in new[] { "video", "game", "hidden" })
            {
                Check(PairControls.UsePair(layout) && !MediaKeys.CanRouteMedia(window, window), "no media controls on incidental activation · " + layout);
            }
            Check(!MediaKeys.GameOwnsPad(window + 1) && MediaKeys.CanRouteMedia(window + 1, window + 1), "other players unaffected");
            route.SelectPlayer();
            Check(route.PlayerSelected && MediaKeys.CanRouteMedia(window, window) && !MediaKeys.CanRouteMedia(window, 777),
               "only the chosen player with focus accepts controls");
            route.SelectGame();
            Check(!route.PlayerSelected && !MediaKeys.CanRouteMedia(window, window) && MediaKeys.GameOwnsPad(window),
               "game selection revokes trigger volume with no change of HWND");
            Check(PairControls.RestoreGame(window, 123, window, 456, 30, 200) && PairControls.RestoreGame(456, 123, window, 456, 30, 200) &&
             !PairControls.RestoreGame(789, 123, window, 456, 30, 200) && !PairControls.RestoreGame(window, 123, window, 456, 201, 200) &&
             !PairControls.RestoreGame(0, 123, window, 456, 30, 200), "focus retry stays inside the pair and expires");
        }
        Check(!MediaKeys.GameOwnsPad(window) && MediaKeys.CanRouteMedia(window, window), "normal playback controls restored at end of pair");
        GameExitChecks.Run(window, Check);
        UpdateNoticeChecks.Run(Check);
        var media = new PlayerPause("A", "game", "video", 300);
        var transfer = new MediaTransfer("A", "game", 15000);
        Check(transfer.Keep("A", "game", 200, 200, 1200) && !transfer.Keep("A", "game", 200, 200, 15000) &&
          !transfer.Keep("A", "game", 100, 200, 500) && !transfer.Keep("B", "game", 200, 200, 500) &&
          !transfer.Keep("A", "other", 200, 200, 500), "Guide launch hold is limited to the original game, owner, Hub and time window");
        Check(PlayerPause.FullPlayer("none", false, false, "A", "A", 300, 300, true) &&
          PlayerPause.FullPlayer("video", true, false, "A", "A", 300, 300, true), "registered full-screen video and player after a parked layout");
        Check(!PlayerPause.FullPlayer("video", false, false, "A", "A", 300, 300, true) &&
          !PlayerPause.FullPlayer("game", false, false, "A", "A", 300, 300, true) &&
          !PlayerPause.FullPlayer("hidden", false, false, "A", "A", 300, 300, true),
          "incidental PiP focus cannot override Control game");
        Check(!PlayerPause.FullPlayer("none", false, false, "A", "B", 300, 300, true) &&
          !PlayerPause.FullPlayer("none", false, true, "A", "A", 300, 300, true) &&
          !PlayerPause.FullPlayer("none", false, false, "A", "A", 300, 200, true) &&
          !PlayerPause.FullPlayer("none", false, false, "A", "A", 300, 300, false) &&
          !PlayerPause.FullPlayer("none", false, false, "A", "A", 0, 0, true), "reject closed, wrong or unregistered player");
        Check(PlayerPause.MediaFocus(200, 200, 300, true) == 300 && PlayerPause.MediaFocus(200, 200, 300, false) == 200 &&
          PlayerPause.MediaFocus(100, 200, 300, true) == 100, "only the active player menu shares media focus");
        foreach (var layout in new[] { "game", "video" })
        {
            Check(PlayerPause.Paired(layout, false, false, "A", "A") && media.Keep("A", "game", "video", 300, true, true), "keep game paused while controlling player · corner " + layout);
            Check(!PlayerPause.Paired(layout, true, false, "A", "A") && !PlayerPause.Paired(layout, false, true, "A", "A") &&
             !PlayerPause.Paired(layout, false, false, "A", "B"), "release when parked or switching players · " + layout);
        }
        Check(!PlayerPause.Paired("none", false, false, "A", "A") && !PlayerPause.Paired("hidden", false, false, "A", "A") &&
          !PlayerPause.Paired("chat", false, false, "A", "A"), "release without a paired player");
        Check(!media.Keep("A", "game", "video", 100, true, true) && !media.Keep("A", "game", "video", 0, true, true) &&
          !media.Keep("A", "game", "video", 200, true, true), "release on game, desktop or unrelated focus");
        Check(!media.Keep("A", null, "video", 300, true, true) && !media.Keep("A", "game", null, 300, true, true) &&
          !media.Keep("A", "newGame", "video", 300, true, true) && !media.Keep("A", "game", "newVideo", 300, true, true) &&
          !media.Keep("B", "game", "video", 300, true, true), "release stale windows and profile changes");
        Check(!media.Keep("A", "game", "video", 300, false, true) && !media.Keep("A", "game", "video", 300, true, false),
          "disabled setting and expired watchdog cannot retain the pause");
        var tv = new Rectangle(0, 0, 1920, 1080);
        foreach (int corner in Enumerable.Range(0, 4)) foreach (int size in Enumerable.Range(0, 3))
            {
                var small = GuideWindow.Inset(tv, corner, size);
                var at = new Point(small.Left + 10, small.Top + 10);
                var main = new Point(960, 540);
                Check(Hub.PlayerPointer(tv, small, at) == main && Hub.PlayerPointer(tv, small, main) == null &&
                 Hub.PlayerPointer(small, null, main) is Point p && small.Contains(p) && Hub.PlayerPointer(small, null, at) == null,
                 $"controller pointer targets the selected player · corner {corner} size {size}");
            }
        var store = new ResumeStore(Env.Data);
        var game = new Title("sample", "Sample", "Game Boy", Env.PathOf("sample.gb"), "rom", false);
        var cfg = new Setup();
        string Args(string exe)
        {
            cfg.players[game.platform] = new(Env.PathOf(exe + ".exe"), "\"{rom}\"");
            return store.Arguments("sample", game, cfg, false, false, false, 0, true);
        }
        foreach (bool on in new[] { true, false, true })
        {
            Check(GuideButtonSetting.SavePause(on) == on && GuideButtonSetting.PauseGames == on, "persist pause " + on);
            Check(Args("Dolphin").Contains("PauseOnFocusLost=" + on), "Dolphin " + on);
            Check(Args("mGBA").Contains("pauseOnFocusLost=" + (on ? "1" : "0")), "mGBA " + on);
            Check(Args("retroarch").Contains("--appendconfig") &&
             File.ReadAllText(Path.Combine(store.Slot("sample", game), "vibe.cfg")).Contains("pause_nonactive = \"" + on.ToString().ToLowerInvariant() + "\""), "RetroArch " + on);
        }
        var catalog = JsonSerializer.Deserialize<Catalog>(File.ReadAllText(Path.Combine(Env.Root, "ui", "emulators.json")))!;
        foreach (var (system, recommendation) in catalog.recommended)
        {
            var rule = catalog.apps.FirstOrDefault(a => a.name == recommendation);
            if (rule == null && catalog.cores.TryGetValue(system, out var cores) && cores.Contains(recommendation)) rule = catalog.apps.Single(a => a.name == "RetroArch");
            Check(rule != null && rule.files.Length > 0 && rule.files.All(Library.GuideEmulator), "Guide recognition for " + system + " / " + recommendation);
        }
        Check(!Library.GuideEmulator("chrome.exe") && !Library.GuideEmulator("random.exe") &&
         !Library.GuideEmulator("VibeHub.exe") && !Library.GuideEmulator("retroarch-copy.exe"), "unrelated processes excluded");
        var retro = Env.PathOf("retroarch.exe");
        var conf = Env.PathOf("retroarch.cfg");
        const string original = "input_joypad_driver = \"xinput\"\ninput_menu_toggle = \"f1\"\n";
        File.WriteAllText(conf, original);
        Args("retroarch");
        string LaunchCfg() => File.ReadAllText(Path.Combine(store.Slot("sample", game), "vibe.cfg"));
        Check(LaunchCfg().Contains("input_menu_toggle_btn = \"31\"") && !LaunchCfg().Contains("input_menu_toggle =") &&
         File.ReadAllText(conf) == original, "Xbox logo reserved only for this launch with keyboard Quick Menu preserved");
        GuideButtonSetting.SetLogo(false);
        Args("retroarch");
        Check(!LaunchCfg().Contains("input_menu_toggle") && File.ReadAllText(conf) == original, "logo opt-out restores native button");
        GuideButtonSetting.SetLogo(true);
        File.WriteAllText(conf, original.Replace("xinput", "sdl2"));
        Check(ResumeStore.RetroGuideBindings(retro, true).Length == 0, "custom non-XInput drivers keep their bindings");
        Check(GuideButtonSetting.Change("off") == "off" && GuideButtonSetting.Change("default") == "default", "lab Game Bar setting");
        using (var changed = new EventWaitHandle(false, EventResetMode.AutoReset, Env.Name("GuideLogoChanged")))
        {
            Check(GuideButtonSetting.Logo, "Vibe Guide logo enabled by default");
            var stale = GuideButtonSetting.SaveControls(new JsonObject { ["speed"] = 970, ["guideCombo"] = "lb", ["batteryAlerts"] = true });
            GuideButtonSetting.Change("off");
            Check(!GuideButtonSetting.SetLogo(false) && changed.WaitOne(0), "Pad receives logo disabled");
            Check(GuideButtonSetting.State() == "off" && !GuideButtonSetting.Logo && Env.Load("pad.json").S("guideCombo") == "lb", "both off, fallback kept");
            stale["speed"] = 1000;
            GuideButtonSetting.SaveControls(stale);
            Check(!GuideButtonSetting.Logo && Env.Load("pad.json").S("speed") == "1000", "old Pad form cannot restore logo");
            GuideButtonSetting.Change("on");
            Check(!GuideButtonSetting.Logo && GuideButtonSetting.State() == "on", "Game Bar independent of logo");
            GuideButtonSetting.Change("off");
            Check(GuideButtonSetting.SetLogo(true) && changed.WaitOne(0) && GuideButtonSetting.State() == "off" && GuideButtonSetting.PauseGames, "logo back on without Game Bar or pause changes");
        }
        Check(Controller.XBattery(0xff) == "" && Controller.XBattery(0) == "" && Controller.XBattery(0xfe02) == "", "no false alarm for unknown data");
        Check(Controller.XBattery(1) == "USB" && Controller.XBattery(2) == "Empty" && Controller.XBattery(0x103) == "Low" && Controller.XBattery(0x302) == "Full", "XInput wired and wireless levels");
        using (var power = new GuidePower())
        {
            foreach (string sample in new[] { "USB", "Unknown", "Low", "Empty", "Medium", "Full", "0%", "62%", "100%", "" })
            {
                power.Publish(sample); Check(GuidePower.Read() == sample, "Pad to Guide · " + (sample == "" ? "disconnect" : sample));
            }
        }
        Check(GuidePower.Read() == null, "no stale level when Pad exits");
        var warnings = new BatteryAlerts();
        bool Fire(string level, long t = 1000, bool enabled = true, string id = "a") => warnings.Notify(id, level, enabled, t);
        Check(!Fire("Unknown") && !Fire("USB") && !Fire("Low", enabled: false), "alerts off or not on battery");
        Check(Fire("Low") && !Fire("Low", 1100) && !Fire("Low", 1200, id: "b"), "low once, quiet on reconnect");
        Check(Fire("Empty", 2000) && !Fire("Empty", 660000) && !Fire("Low", 700000), "one escalation without repeats");
        Check(!Fire("Medium", 750000) && Fire("Low", 800000), "re-arm after recovery");
        warnings = new BatteryAlerts();
        Check(!Fire("62%") && !Fire("21%") && Fire("20%") && !Fire("19%") && Fire("10%") && !Fire("0%"), "low and critical percentage thresholds");
        Check(!Fire("23%", 900000) && !Fire("19%", 910000) && !Fire("80%", 920000) && Fire("12%", 930000), "no duplicate after a small fluctuation");
        Console.WriteLine("Matching Bluetooth controller · " + (BluetoothPower.Read()?.ToString() ?? "no percentage"));
        using var popup = new PowerToast();
        const System.Reflection.BindingFlags flags = System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic;
        object Get(string name) => popup.GetType().GetProperty(name, flags)!.GetValue(popup)!;
        int styles = ((CreateParams)Get("CreateParams")).ExStyle;
        Check(!popup.ShowInTaskbar && popup.TopMost && (bool)Get("ShowWithoutActivation") && (styles & 0x080800a0) == 0x080800a0, "layered click-through non-activating toast");
        Console.WriteLine("ALL PASS"); return 0;
    }
}
