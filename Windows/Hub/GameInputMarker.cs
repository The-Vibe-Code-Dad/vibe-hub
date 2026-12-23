// The Hub UI thread can be waiting on a graphics driver when a game dies.
// Let the game process itself bound the lifetime of each controller reservation.
sealed class GameInputMarker : IDisposable
{
    readonly object gate = new();
    EventWaitHandle? marker;
    Process? watch;

    public static IDisposable ForSession(Process game)
    {
        string name = "Playing" + game.Id;
        try { return new GameInputMarker(name, game.Id, game.StartTime.Ticks); }
        catch (Exception e) when (e is System.ComponentModel.Win32Exception or InvalidOperationException or NotSupportedException)
        {
            // The existing session monitor still owns cleanup for inaccessible games.
            return new EventWaitHandle(true, EventResetMode.ManualReset, Env.Name(name));
        }
    }

    public GameInputMarker(string name, int pid, long started)
    {
        marker = new(true, EventResetMode.ManualReset, Env.Name(name));
        try
        {
            watch = Process.GetProcessById(pid);
            if (watch.HasExited || watch.StartTime.Ticks != started) { Dispose(); return; }
            // This is an independent Process object with no UI synchronizer.
            lock (gate)
            {
                watch.Exited += OnExit;
                watch.EnableRaisingEvents = true;
            }
        }
        catch (ArgumentException) { Dispose(); } // Gone before the watch was installed.
        catch (Exception e) when (e is System.ComponentModel.Win32Exception or InvalidOperationException or NotSupportedException)
        {
            // Access denied is not proof of exit. Retain normal UI-driven cleanup.
            Env.Log(e);
        }
    }

    void OnExit(object? sender, EventArgs args) => Dispose();
    public void Select(bool reserved)
    {
        lock (gate)
        {
            if (reserved) marker?.Set();
            else marker?.Reset();
        }
    }

    public void Dispose()
    {
        Process? process;
        lock (gate)
        {
            // Never reset a named event here. A new owner may already hold it.
            marker?.Dispose();
            marker = null;
            process = watch;
            watch = null;
        }
        if (process == null) return;
        process.Exited -= OnExit;
        process.Dispose();
    }
}
