partial class Library
{
    // Reuse the launch catalog, including variant filenames for portable builds.
    // A detected filename alone never authorizes a pause.
    internal static bool GuideEmulator(string exe) => Emulator(exe) &&
     (ProgramName(exe) == "RetroArch" || catalog.Value.recommended.Values.Contains(ProgramName(exe), StringComparer.OrdinalIgnoreCase));
}

partial class Hub
{
    static bool PauseCandidate(GuideWindow w) => Library.GuideEmulator(w.Name + ".exe");
    bool EmulatorTarget => pauseWindow != null;

    // Only VibeHub's active local ROM session may supply a process handle.
    // In particular, choosing an arbitrary window in the Guide is insufficient.
    GameSession? EmulatorSession(GuideWindow w)
    {
        if (switching || installing || currentPlayer == "" || !w.Valid || !Library.GuideEmulator(w.Name + ".exe")) return null;
        return sessions.FirstOrDefault(s => Owns(s) && s.game.kind == "rom" && s.runtime == null && s.proc?.Id == w.Pid &&
         !s.busy && !s.needsCheck && !s.opening && !s.cancelling);
    }
    bool PauseSupported(GuideWindow w)
    {
        return OperatingSystem.IsWindowsVersionAtLeast(10, 0, 22000) && EmulatorSession(w) is { } session &&
         OfflinePause.MatchesEmulator(w, session.proc!, cfg.For(session.game)?.exe);
    }
    OfflinePause BeginGamePause(GuideWindow w)
    {
        var s = EmulatorSession(w);
        if (s == null || w.Key != guideGame?.Key || WindowFor(s)?.Key != w.Key)
            throw new IOException("The emulator window changed. Reopen the Guide.");
        return OfflinePause.Begin(w, s.proc!, cfg.For(s.game)?.exe);
    }
}
