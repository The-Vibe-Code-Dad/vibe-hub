partial class Hub
{
    bool Current(JsonNode d) => currentPlayer != "" && currentPlayer == d.S("owner") && Env.Load("profiles.json").S("current") == d.S("owner");

    async Task<bool> Handoff(JsonNode d)
    {
        var s = sessions.SingleOrDefault(x => x.key == d.S("session") && x.game.id == d.S("game"));
        if (!Current(d) || s == null || !Owns(s)) throw new IOException("Only the active player can save this game.");
        return await SaveSession(s, () => Current(d) && sessions.Contains(s));
    }
    async Task<bool> SaveSession(GameSession s, Func<bool> valid, Action? onSaved = null, bool showHub = true)
    {
        if (s.opening) throw new IOException("Check the launch in Dolphin before switching.");
        if (s.slot == null || s.proc == null || s.busy || s.proc.HasExited)
            throw new IOException("This game needs a manual save. Leave it open.");
        s.busy = true;
        try
        {
            FinishPreview(s);
            var saved = s.native != null ? await s.native.SaveAndExit(s.proc, valid, onSaved) :
             await RetroHandoff.SaveAndExit(s.proc, s.slot, valid, onSaved);
            if (s.last == 0) s.last = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
            return saved;
        }
        finally
        {
            s.busy = false; MonitorGames(); if (showHub) base.Open();
        }
    }
}
