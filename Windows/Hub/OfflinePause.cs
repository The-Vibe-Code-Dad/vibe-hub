using Microsoft.Win32.SafeHandles;

// A short-lived Windows 11 state handle for this player's offline game
// window. Closing it releases only our pause, including on Hub exit.
// No driver, global device changes, process memory access or forced exit.
sealed class OfflinePause : IDisposable
{
    [DllImport("kernel32", SetLastError = true)] static extern SafeProcessHandle OpenProcess(uint access, bool inherit, int pid);
    [DllImport("ntdll")] static extern int NtCreateProcessStateChange(out nint state, uint access, nint attrs, SafeProcessHandle process, uint reserved);
    [DllImport("ntdll")] static extern int NtChangeProcessState(nint state, SafeProcessHandle process, int action, nint extra, nuint size, uint reserved);
    [DllImport("ntdll")] static extern int NtClose(nint h);
    readonly System.Threading.Timer watchdog;
    readonly object gate = new();
    EventWaitHandle? allowed;
    nint player;
    nint state;
    public bool Live => Volatile.Read(ref state) != 0;
    public void Heartbeat() { if (Live) watchdog.Change(8000, Timeout.Infinite); }
    public void AllowPlayer(nint window)
    {
        lock (gate)
        {
            if (!Live || window == 0 || window == player) return;
            allowed?.Reset(); allowed?.Dispose();
            allowed = new(true, EventResetMode.ManualReset, Env.Name(MediaKeys.Marker(window, "GamePaused")));
            allowed.Set();
            player = window;
        }
    }
    void Release()
    {
        lock (gate)
        {
            var h = Interlocked.Exchange(ref state, 0);
            allowed?.Reset(); allowed?.Dispose(); allowed = null;
            if (h != 0) NtClose(h);
        }
    }
    public void Dispose() { watchdog.Dispose(); Release(); }
    public static bool MatchesEmulator(GuideWindow game, Process process, string? configured)
    {
        try
        {
            if (configured == null || !Path.IsPathFullyQualified(configured) || !Library.GuideEmulator(configured) ||
               game.Pid == Environment.ProcessId || game.Pid != process.Id || !game.Valid || process.HasExited ||
               process.StartTime.Ticks != game.Start) return false;
            using var here = Process.GetCurrentProcess();
            return process.SessionId == here.SessionId && process.MainModule?.FileName is string actual &&
             string.Equals(Path.GetFullPath(configured), Path.GetFullPath(actual), StringComparison.OrdinalIgnoreCase);
        }
        catch { return false; }
    }
    public static OfflinePause Begin(GuideWindow game, Process emulator, string? configured)
    {
        if (Env.Test || !GuideButtonSetting.PauseGames ||
            !MatchesEmulator(game, emulator, configured))
            throw new IOException("The game or player changed. Open the Guide again.");
        return new OfflinePause(game);
    }
#if SHIELD_TEST
 public static OfflinePause TestChild(GuideWindow child){
  using var p=Process.GetProcessById(child.Pid);
  if(!Env.Test||child.Pid==Environment.ProcessId||child.Title!="Fixture window"||p.MainModule?.FileName!=Environment.ProcessPath)
   throw new InvalidOperationException("Only the isolated test child is allowed.");
  return new OfflinePause(child);
 }
#endif
    OfflinePause(GuideWindow game)
    {
        if (!OperatingSystem.IsWindowsVersionAtLeast(10, 0, 22000)) throw new PlatformNotSupportedException();
        using var p = OpenProcess(0x0200 | 0x0800, false, game.Pid);
        if (p.IsInvalid || !game.Valid) throw new IOException("Game unavailable.");
        watchdog = new System.Threading.Timer(_ => Release(), null, Timeout.Infinite, Timeout.Infinite);
        try
        {
            if (NtCreateProcessStateChange(out var h, 1, 0, p, 0) < 0 || h == 0) throw new IOException("Pause unavailable.");
            state = h;
            if (!game.Valid || NtChangeProcessState(h, p, 0, 0, 0, 0) < 0) throw new IOException("Pause declined.");
            Heartbeat();
        }
        catch { Dispose(); throw; }
    }
}
