partial class Hub
{
    void SetupUpdates()
    {
        var request = new EventWaitHandle(false, EventResetMode.AutoReset, Env.Name("ReviewUpdate"));
        bool pending = Environment.GetCommandLineArgs().Contains("--updates");
        FormClosed += (_, _) => request.Dispose();
        events.Tick += (_, _) =>
        {
            if (request.WaitOne(0)) pending = true;
            if (!pending || !ready || currentPlayer == "" || switching || installing || !Visible ||
                WindowState == FormWindowState.Minimized) return;
            pending = false;
            Send(new { openUpdates = true });
        };
        // Pad handles notifications while it is in the tray, including battery priority.
        UpdateNotice.Start(this, () => !Env.Active("PadAlive") && !installing && !checking &&
            !HasMedia && sessions.Count == 0 && Visible && ContainsFocus);
    }
}
