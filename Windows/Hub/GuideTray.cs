partial class Hub
{
    NotifyIcon? guideTray;
    bool trayExit;
    bool TrayHidden => guideTray != null && !Visible;

    void SetupGuideTray()
    {
        var menu = new ContextMenuStrip();
        guideTray = new NotifyIcon { Icon = Icon, Text = "Vibe Guide · VibeHub", ContextMenuStrip = menu };
        guideTray.DoubleClick += (_, _) => Open();
        menu.Items.Add("Open Vibe Guide", null, (_, _) =>
        {
            if (!ready) startGuide = true;
            else if (drawer?.Visible == true) Native.Restore(drawer.Handle);
            else ToggleGuide();
        });
        menu.Items.Add("Open VibeHub", null, (_, _) => Open());
        menu.Items.Add(new ToolStripSeparator());
        menu.Items.Add("Exit VibeHub", null, (_, _) =>
        {
            if (HasMedia || sessions.Count != 0 || BusyForTray)
            {
                guideTray.ShowBalloonTip(4500, "Vibe Guide", "Close active players and games and finish pending work before exiting VibeHub.", ToolTipIcon.Info);
                return;
            }
            trayExit = true; Close();
            if (!IsDisposed) trayExit = false;
        });
        VisibleChanged += (_, _) => { if (guideTray != null) guideTray.Visible = !Visible && !Disposing && !trayExit && !Env.Test; };
        FormClosing += (_, e) =>
        {
            if (e.Cancel || trayExit || e.CloseReason != CloseReason.UserClosing) return;
            e.Cancel = true;
            if (BusyForTray) { Send(new { notice = "Finish the current task before hiding the Hub." }); return; }
            HideHub();
        };
        FormClosed += (_, _) =>
        {
            guideTray.Visible = false; guideTray.Dispose(); guideTray = null; menu.Dispose();
        };
    }
    bool BusyForTray => installing || switching || organisingRoms || pendingBackups > 0 || sessions.Any(s => s.busy);

    // Hide only the library. The player, Guide, input loop, profile and game
    // session stay attached. Opening the library explicitly still parks a pair.
    void HideHub()
    {
        Env.Signal("HideBoard");
        if (mediaControlsOpen)
        {
            mediaControlsOpen = false;
            Send(new { mediaEvent = "hideMenu" });
        }
        Hide();
        if (guideSuspended && parkedKey == "" && picture is "game" or "video" && guideOwner == currentPlayer &&
           guideVideo is { Valid: true } video && guideGame is { Valid: true } game && drawer?.Visible != true)
            RestoreTrayPair(currentPlayer, game, video, picture);
    }

    async void RestoreTrayPair(string owner, GuideWindow game, GuideWindow video, string layout)
    {
        // Finish WM_CLOSE before restoring the inset. Windows can decline a
        // z-order change while hiding the library. Never revive a parked session.
        foreach (int delay in new[] { 40, 110, 250 })
        {
            await Task.Delay(delay);
            if (IsDisposed || Disposing || !TrayHidden || BusyForTray || !guideSuspended || parkedKey != "" ||
               currentPlayer != owner || guideOwner != owner || guideGame != game || guideVideo != video ||
               picture != layout || drawer?.Visible == true || !game.Valid || !video.Valid) return;
            try
            {
                LoadDisplay(game.H); PlacePair(layout);
                ArmGameControl();
                if (game.Valid && !IsHungAppWindow(game.H)) Native.Restore(game.H);
                settleVideoUntil = Environment.TickCount64 + 3000;
                return;
            }
            catch (IOException ex)
            {
                if (delay != 250) continue;
                Env.Log(ex); base.Open(); Send(new { notice = ex.Message });
            }
        }
    }
}
