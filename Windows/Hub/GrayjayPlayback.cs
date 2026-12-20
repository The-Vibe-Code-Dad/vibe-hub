// One instance per Grayjay launch. No URLs, titles or persistent identifiers.
// The TV view reports state. Only Hub can request an action, and only on the
// same loaded item. A lost reply expires instead of toggling twice.
sealed class GrayjayPlayback
{
    readonly object gate = new();
    long seen;
    string item = "", state = "unknown";
    bool quiet;
    public volatile bool VideoOnly;
    sealed class Request(string action, string clip)
    {
        public readonly string Action = action, Clip = clip, Id = Guid.NewGuid().ToString("N");
        public readonly long Until = Environment.TickCount64 + 2300;
        public readonly TaskCompletionSource<string> Reply = new(TaskCreationOptions.RunContinuationsAsynchronously);
    }
    Request? pending;
    bool Fresh => state != "unknown" && Environment.TickCount64 - seen < 3600;
    public string State { get { lock (gate) return Fresh ? state : "unknown"; } }
    public string Item { get { lock (gate) return Fresh ? item : ""; } }
    public bool Audible { get { lock (gate) return Fresh && state == "playing" && !quiet; } }
    public void Reset()
    {
        lock (gate) { state = "unknown"; item = ""; Cancel(); }
    }
    void Cancel() { pending?.Reply.TrySetResult("unknown"); pending = null; }
    static bool Token(string s) => s.Length == 32 && s.All(char.IsAsciiHexDigit);
    public byte[]? Report(string path)
    {
        if (path.Length > 100) return null;
        var parts = path.Split('/');
        if (parts.Length != 4) return null;
        var clip = parts[0]; var status = parts[1]; var sound = parts[2]; var ack = parts[3];
        if (status is not ("idle" or "playing" or "paused" or "waiting") || sound is not ("0" or "1") ||
           (status == "idle" ? clip != "-" : !Token(clip)) || ack != "-" && !Token(ack)) return null;
        lock (gate)
        {
            seen = Environment.TickCount64; item = clip; state = status; quiet = sound == "0";
            if (pending is { } p)
            {
                if (clip != p.Clip || seen >= p.Until) Cancel();
                else if (ack == p.Id)
                {
                    pending = null;
                    bool applied = p.Action == "pause" ? status == "paused" : status is "playing" or "waiting";
                    p.Reply.TrySetResult(applied ? status : "unknown");
                }
                else return JsonSerializer.SerializeToUtf8Bytes(new { pip = VideoOnly, id = p.Id, action = p.Action, item, ttl = p.Until - seen });
            }
            return VideoOnly ? "{\"pip\":true}"u8.ToArray() : "{\"pip\":false}"u8.ToArray();
        }
    }
    public async Task<string> Transport(string action, string expected = "")
    {
        Request request;
        lock (gate)
        {
            if (!Fresh || state == "idle" || pending != null || expected != "" && expected != item) return "unknown";
            if (action == "toggle") action = state == "paused" ? "play" : "pause";
            if (action is not ("play" or "pause")) return "unknown";
            pending = request = new(action, item);
        }
        try { return await request.Reply.Task.WaitAsync(TimeSpan.FromMilliseconds(2350)); }
        catch (TimeoutException) { return "unknown"; }
        finally { lock (gate) if (request == pending) Cancel(); }
    }
}
