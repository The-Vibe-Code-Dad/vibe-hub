static class UpdateNoticeChecks
{
    // PairTest only dispatches this on its isolated desktop.
    public static int Popup()
    {
        using var popup = new PowerToast();
        using var target = new Form();
        target.Show();
        target.Activate();
        Application.DoEvents();
        var focused = Native.GetForegroundWindow();
        var screen = new Rectangle(0, 0, 1280, 960);
        void Capture(string name)
        {
            Application.DoEvents();
            if (!popup.Visible || Native.GetForegroundWindow() != focused || popup.Bounds != new Rectangle(480, 828, 320, 72))
                throw new Exception("Unexpected focus change or notification bounds");
            using var image = new Bitmap(popup.Width, popup.Height);
            popup.DrawToBitmap(image, popup.ClientRectangle);
            image.Save(Env.PathOf(name + ".png"), System.Drawing.Imaging.ImageFormat.Png);
        }
        popup.Warn(screen, "Low", "xbox");
        Capture("battery");
        popup.Hide();
        var elapsed = Stopwatch.StartNew();
        popup.NotifyUpdate(screen, "2.15.0");
        Capture("update");
        while (popup.Visible && elapsed.ElapsedMilliseconds < 6000) { Application.DoEvents(); Thread.Sleep(20); }
        if (popup.Visible || elapsed.ElapsedMilliseconds < 3800 || Native.GetForegroundWindow() != focused)
            throw new Exception("Unexpected timeout or focus change");
        Trial.Log("PASS battery and update share layout, preserve focus and dismiss in four seconds");
        return 0;
    }

    public static void Run(Action<bool, string> check)
    {
        long now = 100000;
        int calls = 0;
        bool safe = true;
        var alerts = new List<string>();
        string file = "VibeHub-4.0.0-Windows-x64.zip";
        var package = new JsonObject
        {
            ["name"] = file, ["state"] = "uploaded", ["size"] = 12L,
            ["browser_download_url"] = GitHubUpdate.Page + "/download/v4.0.0/" + file,
            ["digest"] = "sha256:" + new string('a', 64)
        };
        var metadata = new JsonObject
        {
            ["tag_name"] = "v4.0.0", ["draft"] = false, ["prerelease"] = false,
            ["assets"] = new JsonArray(package)
        };
        var release = GitHubUpdate.Parse(metadata, "3.0.0");
        check(release.Available && !GitHubUpdate.Parse(metadata, "4.0.0").Available, "newer stable Windows package only");
        bool Rejected()
        {
            try { GitHubUpdate.Parse(metadata, "3.0.0"); return false; }
            catch (InvalidDataException) { return true; }
        }
        metadata["prerelease"] = true;
        check(Rejected(), "ignore preview releases");
        metadata["prerelease"] = false;
        package["digest"] = null;
        check(Rejected(), "skip unverified packages");
        Task<GitHubUpdate> Fetch() { calls++; return Task.FromResult(release); }
        int Poll(Func<Task<GitHubUpdate>>? fetch = null) =>
            UpdateNotice.Check(now, fetch ?? Fetch, () => safe, alerts.Add).GetAwaiter().GetResult();

        using (var lease = new EventWaitHandle(false, EventResetMode.ManualReset, Env.Name("CheckingRelease")))
            check(Poll() == 30 && calls == 0, "second app yields to an in-flight release check");
        check(Poll(() => throw new IOException("offline")) == 3600 && alerts.Count == 0, "offline retry is silent");
        now += 100;
        check(Poll() == 3500 && calls == 0, "retry shared between apps");
        now += 3500;
        safe = false;
        check(Poll() == 60 && alerts.Count == 0, "busy controller defers an incoming notice");
        safe = true;
        check(Poll() == 86400 && alerts.SequenceEqual(["4.0.0"]), "one stable release notice");
        check(Poll() == 86400 && calls == 2, "second app skips daily check");
        now += 86400;
        check(Poll() == 86400 && alerts.Count == 1 && calls == 3, "same release stays quiet tomorrow");
        now += 86400;
        release = new("4.1.0", "", 0, "");
        check(Poll() == 86400 && alerts.Count == 1, "no notice without a newer validated package");
        now += 86400;
        release = new("4.2.0", "fixture", 20, "");
        check(Poll() == 86400 && alerts.SequenceEqual(["4.0.0", "4.2.0"]), "next stable release re-arms notice");
    }
}
