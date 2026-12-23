// One non-activating notice per stable package. The manual installer never
// receives an offer from the background check.
static class UpdateNotice
{
    const string State = "update-notice.json";
    static PowerToast? toast;
    public static void Hide() => toast?.Hide();

    public static void Start(Form owner, Func<bool> safe)
    {
        if (Env.Test) return;
        var timer = new Timer { Interval = 10000 };
        owner.FormClosed += (_, _) => { timer.Dispose(); toast?.Dispose(); toast = null; };
        timer.Tick += async (_, _) =>
        {
            timer.Stop();
            int seconds = 30;
            try
            {
                bool Ready() => !owner.IsDisposed && !owner.Disposing && safe();
                if (Ready())
                    seconds = await Check(DateTimeOffset.UtcNow.ToUnixTimeSeconds(), GitHubUpdate.Check,
                        Ready, version =>
                        {
                            toast ??= new PowerToast();
                            toast.NotifyUpdate(Screen.FromHandle(Native.GetForegroundWindow()).WorkingArea, version);
                        });
            }
            catch (Exception e) { Env.Log(e); seconds = 3600; }
            if (owner.IsDisposed || owner.Disposing) return;
            timer.Interval = seconds * 1000;
            timer.Start();
        };
        timer.Start();
    }

    internal static async Task<int> Check(long now, Func<Task<GitHubUpdate>> fetch, Func<bool> safe, Action<string> show)
    {
        // A named handle can span an await and is released on process exit.
        using var lease = new EventWaitHandle(false, EventResetMode.ManualReset, Env.Name("CheckingRelease"), out bool first);
        if (!first) return 30;
        var state = Env.Load(State) as JsonObject;
        string shown = state.S("shown");
        long.TryParse(state.S("next"), out long next);
        if (next > now && next <= now + 86400) return (int)(next - now);

        GitHubUpdate release;
        try { release = await fetch(); }
        catch (Exception)
        {
            // Offline, rate limited or incomplete release. Leave manual checks available.
            Env.Save(State, new { next = now + 3600, shown });
            return 3600;
        }
        if (release.Available && release.VersionName != shown)
        {
            if (!safe()) return 60;
            show(release.VersionName);
            shown = release.VersionName;
        }
        Env.Save(State, new { next = now + 86400, shown });
        return 86400;
    }
}
