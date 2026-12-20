partial class Hub
{
    // Steam owns the save and account. We can observe process exit, not whether a
    // particular Steam client has uploaded every file. Record a review, never a sync.
    record CloudReview(string owner, string id, string key, string name);
    readonly List<CloudReview> cloudReviews = Env.Load("steam-review.json")?.Deserialize<List<CloudReview>>() ?? [];
    void ReviewSteam(GameSession session)
    {
        if (session.game.kind != "steam") return;
        cloudReviews.RemoveAll(x => x.owner == session.owner && x.id == session.game.id);
        cloudReviews.Add(new(session.owner, session.game.id, session.key, session.game.name));
        try { Env.Save("steam-review.json", cloudReviews); } catch (Exception ex) { Env.Log(ex); }
        if (Owns(session)) Send(new { notice = "Check Steam Cloud in your Steam Library before switching players." });
    }
    CloudReview[] PendingSteam() => cloudReviews.Where(x => x.owner == currentPlayer).ToArray();
    bool AcknowledgeSteam(JsonNode request)
    {
        var pending = PendingSteam();
        var key = request.S("key");
        if (request.S("reason") is not ("checked" or "local") || pending.Length == 0 ||
           sessions.Any(s => Owns(s) && s.game.kind == "steam") || pending[0].key != key)
            throw new IOException("The Steam games changed. Check the launcher and try again.");
        Env.Save("steam-review.json", cloudReviews.Where(x => x != pending[0]).ToArray());
        cloudReviews.Remove(pending[0]);
        return true;
    }
}
