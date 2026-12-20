using Windows.Media.Control;
using Windows.Storage.Streams;
using Session = Windows.Media.Control.GlobalSystemMediaTransportControlsSession;
using Manager = Windows.Media.Control.GlobalSystemMediaTransportControlsSessionManager;
sealed class GuideMusic
{
    Manager? manager;
    readonly Dictionary<Session, int> keys = new();
    public Session? Selected;
    int next;
    public string App = "", Title = "", Artist = "", Art = "";
    public bool Playing;
    public Image? Bitmap;
    bool pause, play, prev, skip, updating;
    int revision;
    public string Id => Selected?.SourceAppUserModelId ?? "";
    public static string Name(string id)
    {
        foreach (var key in new[] { "Spotify", "TIDAL", "Plex", "Firefox", "Chrome", "msedge", "Brave", "MusicBee", "VLC" })
            if (id.Contains(key, StringComparison.OrdinalIgnoreCase)) return key == "msedge" ? "Edge" : key;
        return id.Split('!')[0].Split('_')[0];
    }
    public object Info() => new
    {
        sessions = keys.Select(t => new { key = t.Value, name = Name(t.Key.SourceAppUserModelId) }),
        selected = Selected != null ? keys.GetValueOrDefault(Selected) : 0,
        name = App,
        title = Title,
        artist = Artist,
        art = Art,
        playing = Playing,
        play = Playing ? pause : play,
        prev,
        next = skip
    };
    public void Reset()
    {
        ++revision; keys.Clear(); Clear(); manager = null;
    }
    void Clear()
    {
        Selected = null; App = Title = Artist = Art = ""; pause = play = prev = skip = Playing = false;
        Bitmap?.Dispose(); Bitmap = null;
    }
    public void Select(int key)
    {
        var s = keys.FirstOrDefault(x => x.Value == key).Key;
        if (s == null) throw new IOException("Music session ended. Reopen the player.");
        if (Selected != s) { ++revision; Clear(); Selected = s; App = Name(Id); }
    }
    public async Task Refresh()
    {
        if (updating) return;
        int v = revision; updating = true;
        try
        {
            var mgr = manager ?? await Manager.RequestAsync();
            if (v != revision || mgr == null) return;
            manager = mgr;
            var list = mgr.GetSessions().ToList();
            foreach (var old in keys.Keys.Except(list).ToList()) keys.Remove(old);
            foreach (var s in list) if (!keys.ContainsKey(s)) keys.Add(s, ++next);
            if (Selected != null && !keys.ContainsKey(Selected)) { Clear(); return; }
            if (Selected == null && list.Count == 1 && Name(list[0].SourceAppUserModelId) is "Spotify" or "TIDAL" or "MusicBee" or "VLC")
            {
                Selected = list[0]; App = Name(Id);
            }
            var session = Selected; if (session == null) return;
            var status = session.GetPlaybackInfo(); var c = status.Controls;
            Playing = status.PlaybackStatus == GlobalSystemMediaTransportControlsSessionPlaybackStatus.Playing;
            play = c.IsPlayEnabled; pause = c.IsPauseEnabled; prev = c.IsPreviousEnabled; skip = c.IsNextEnabled;
            var p = await session.TryGetMediaPropertiesAsync();
            if (v != revision || session != Selected || p == null) return;
            if (Title == p.Title && Artist == p.Artist && Bitmap != null) return;
            Title = p.Title; Artist = p.Artist; Art = ""; Bitmap?.Dispose(); Bitmap = null;
            if (p.Thumbnail == null) return;
            using var input = await p.Thumbnail.OpenReadAsync();
            if (input.Size == 0 || input.Size > 4000000) return;
            using var reader = new DataReader(input.GetInputStreamAt(0));
            var n = await reader.LoadAsync((uint)input.Size); if (v != revision || session != Selected) return;
            var buf = new byte[n]; reader.ReadBytes(buf); using var memory = new MemoryStream(buf);
            using var source = Image.FromStream(memory);
            Bitmap = new Bitmap(source, 128, 128);
            using var output = new MemoryStream(); Bitmap.Save(output, System.Drawing.Imaging.ImageFormat.Png); Art = Convert.ToBase64String(output.ToArray());
        }
        catch (Exception) {/* Windows can drop a session or provide unusable album art. */}
        finally { updating = false; }
    }
    public async Task Transport(string action)
    {
        var s = Selected ?? throw new IOException("Select an active player first.");
        bool done = action switch
        {
            "prev" when prev => await s.TrySkipPreviousAsync(),
            "next" when skip => await s.TrySkipNextAsync(),
            "toggle" when Playing && pause => await s.TryPauseAsync(),
            "toggle" when !Playing && play => await s.TryPlayAsync(),
            _ => false
        };
        if (!done) throw new IOException("Use the playback controls in the selected app.");
    }
}
