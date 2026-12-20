partial class Hub
{
    // Keep results until the owner leaves, including failures completed before the UI
    // starts waiting. The tool is always resolved from trusted local preferences.
    record BackupJob(string key, string owner, string game, string title, string name, string state, string message, long time)
    {
        public object Report() => new { key, backupOwner = owner, backupGame = game, name, backupPending = state == "pending", backupOK = state == "done", notice = message, time };
    }
    readonly List<BackupJob> jobs = [];
    int pendingBackups => jobs.Count(j => j.state == "pending");
    static long Now() => DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
    void SaveJobs() { try { Env.Save("backup-jobs.json", jobs); } catch (Exception e) { Env.Log(e); } }
    void RestoreJobs()
    {
        var previous = Env.Load("backup-jobs.json")?.Deserialize<List<BackupJob>>() ?? [];
        foreach (var job in previous)
            jobs.Add(job.state == "pending" ? job with { state = "failed", message = "Backup interrupted. Check Ludusavi before retrying." } : job);
        if (previous.Count > 0) SaveJobs();
    }
    bool Pending(string owner, string id) => jobs.Any(j => j.game == id && j.owner == owner && j.state == "pending");
    bool NeedsReview(string owner) => jobs.Any(j => j.owner == owner && j.state != "done");
    object[] StatusFor(string owner) => jobs.Where(j => j.owner == owner).Select(j => j.Report()).ToArray();
    void Notify(BackupJob job)
    {
        SaveJobs();
        if (currentPlayer == job.owner && !IsDisposed && ready) Send(job.Report());
    }
    async Task<string> BeginBackup(string owner, string id, string name, string tool, string title)
    {
        if (Pending(owner, id)) throw new IOException("A backup is already running for this game.");
        var job = new BackupJob(Guid.NewGuid().ToString("N"), owner, id, title, name, "pending", "", Now());
        jobs.RemoveAll(j => j.owner == owner && j.game == id); jobs.Add(job);
        Notify(job);
        string notice; bool ok = false;
        try { notice = await Ludusavi(tool, title, false); ok = true; }
        catch (BackupError error) { notice = error.Message; }
        catch { notice = ToolError; }
        var result = job with { state = ok ? "done" : "failed", message = notice, time = Now() };
        jobs[jobs.IndexOf(job)] = result;
        Notify(result);
        return notice;
    }
    void AfterExit(GameSession game)
    {
        if (game.backup == null || Pending(game.owner, game.game.id)) return;
        _ = BeginBackup(game.owner, game.game.id, game.game.name, game.tool ?? "", game.backup);
    }
    bool ReviewBackups(JsonNode data)
    {
        var keys = data["keys"]?.Deserialize<string[]>() ?? [];
        var failed = jobs.Where(j => j.owner == currentPlayer && j.state == "failed" && keys.Contains(j.key)).ToArray();
        if (failed.Length == 0) throw new IOException("Backup results changed. Check them again.");
        if (data.B("retry"))
        {
            if (failed.Any(j => sessions.Any(s => s.game.id == j.game))) throw new IOException("Save and quit the game before retrying.");
            foreach (var job in failed) _ = BeginBackup(job.owner, job.game, job.name, cfg.ludusavi, job.title);
        }
        else
        {
            jobs.RemoveAll(j => failed.Contains(j)); SaveJobs();
        }
        return true;
    }
}
