// Only section identifiers cross this boundary. No profile editor or file paths
// are exposed to the player. Profile saves elsewhere cannot undo a TV edit.
sealed class GrayjaySections
{
    readonly string file;
    readonly object gate = new();
    volatile string json = "{}";
    public string Json => json;
    record Layout(string start, string[] order, string[] hidden);
    public GrayjaySections(string player)
    {
        file = Path.Combine(Profiles.Folder(player), "grayjay-sections.json");
        try
        {
            if (Env.Load(file)?.Deserialize<Layout>() is { } saved && Valid(saved))
                json = JsonSerializer.Serialize(saved);
        }
        catch (JsonException) { }
    }
    static bool Known(string id) => id is "Following" or "Live" or "All" or "YouTube" or "Twitch" or "Kick" or "History" or "Later" ||
      id is { Length: > 2 and <= 66 } && id.StartsWith("p_", StringComparison.Ordinal) &&
      id.All(c => char.IsAsciiLetterOrDigit(c) || c is '-' or '_');
    static bool Valid(Layout v) => v.order is { Length: > 0 and <= 64 } && v.hidden != null &&
      v.order.All(Known) && v.order.Distinct().Count() == v.order.Length &&
      v.order.Contains(v.start) && !v.hidden.Contains(v.start) && v.hidden.All(v.order.Contains);
    public bool Save(string value)
    {
        if (value.Length > 4600 || value.Split('|') is not [string start, string rows]) return false;
        var items = rows.Split(',');
        var layout = new Layout(start, items.Select(s => s.StartsWith('-') ? s[1..] : s).ToArray(),
          items.Where(s => s.StartsWith('-')).Select(s => s[1..]).ToArray());
        if (!Valid(layout)) return false;
        lock (gate) try
            {
                Env.Save(file, layout);
                json = JsonSerializer.Serialize(layout);
                return true;
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException) { return false; }
    }
}
