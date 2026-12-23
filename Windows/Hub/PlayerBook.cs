using System.Text.RegularExpressions;

// The companion launcher reads current and the original player IDs from profiles.json.
// Only a name, accent, and avatar cross the web bridge until someone selects a player.
static class Profiles
{
    public static JsonObject Read()
    {
        var raw = Env.Load("profiles.json") as JsonObject;
        if (raw == null && !File.Exists(Env.PathOf("profiles.json")) && !File.Exists(Env.PathOf("profiles.json.bak")))
        {
            var first = new { id = Guid.NewGuid().ToString(), name = "Player 1", color = "#c3a0ff", face = 0 };
            raw = JsonSerializer.SerializeToNode(new { current = Guid.Empty.ToString(), players = new[] { first } })!.AsObject();
            Write(raw);
        }
        if (raw?["players"] is not JsonArray { Count: > 0 } rows ||
           rows.Any(p => p is not JsonObject || p.S("id") == "" || p.S("name").Trim() == "") ||
           rows.Select(p => p.S("id")).Distinct(StringComparer.OrdinalIgnoreCase).Count() != rows.Count)
            throw new IOException("The player list needs recovery. Your existing files have been left in place.");
        return raw;
    }
    public static void Write(JsonObject book)
    {
        const string name = "profiles.json";
        var file = Env.PathOf(name);
        if (File.Exists(file))
        {
            // After fallback, normal backup rotation would replace the only readable
            // roster with the truncated primary. Keep both the backup and the evidence.
            // Match Env.Load's BOM handling, including backups from older tools.
            try { using var current = JsonDocument.Parse(File.ReadAllText(file)); }
            catch (JsonException)
            {
                if (!File.Exists(file + ".bak")) throw new IOException("The player list needs recovery.");
                using var backup = JsonDocument.Parse(File.ReadAllText(file + ".bak"));
                var temp = file + "." + Guid.NewGuid().ToString("N") + ".tmp";
                try
                {
                    File.WriteAllText(temp, book.ToJsonString());
                    File.Replace(temp, file, file + ".damaged-" + Guid.NewGuid().ToString("N"));
                }
                finally { File.Delete(temp); }
                return;
            }
        }
        Env.Save(name, book);
    }
    public static JsonObject Get(JsonObject book, string id) =>
     book["players"]!.AsArray().OfType<JsonObject>().SingleOrDefault(p => p.S("id") == id) ?? throw new IOException("Choose a player from the list.");
    public static object Roster(JsonObject book) => book["players"]!.AsArray().Select((p, i) => new
    {
        locked = ProfilePins.Locked(p.S("id")),
        id = p.S("id"),
        name = p.S("name"),
        color = p.S("color"),
        face = int.TryParse(p.S("face"), out var n) && n is >= 0 and < 8 ? n : i % 8
    }).ToArray();
    public static object One(JsonObject p) => new { current = p.S("id"), players = new[] { p } };
    public static string Folder(string id)
    {
        if (id == "") throw new IOException("Choose a player first.");
        return Directory.CreateDirectory(Env.PathOf(Path.Combine("Players", Library.Id(id)))).FullName;
    }
    public static object Edit(JsonNode d)
    {
        var book = Read(); var rows = book["players"]!.AsArray();
        string id = d.S("player"), name = d.S("name").Trim(), color = d.S("color");
        if (name.Length is 0 or > 26 || name.Any(char.IsControl) || !Regex.IsMatch(color, "^#[a-fA-F0-9]{6}$") ||
           !int.TryParse(d.S("face"), out var face) || face is < 0 or >= 8) throw new IOException("Check your player name and avatar.");
        if (rows.Any(p => p.S("id") != id && p.S("name").Trim().Equals(name, StringComparison.OrdinalIgnoreCase))) throw new IOException("That player name is taken.");
        JsonObject player;
        if (id == "") { id = Guid.NewGuid().ToString(); player = new JsonObject { { "id", id } }; rows.Add(player); }
        else player = Get(book, id);
        player["name"] = name; player["color"] = color; player["face"] = face;
        Write(book);
        return new { roster = Roster(book), id };
    }
    public static HashSet<string> Media(JsonNode p) => Regex.Matches(p.ToJsonString(), @"/media/([a-f0-9]{32}\.[a-z0-9]{2,4})\b")
     .Select(x => x.Groups[1].Value).ToHashSet();
    public static object SavePlayer(string owner, JsonNode? record, bool undo = false)
    {
        var book = Read();
        if (owner == "" || book.S("current") != owner || record is not JsonObject p || p.S("id") != owner)
            throw new IOException("This profile is no longer active.");
        var existing = Get(book, owner);
        if (undo) Env.Save(Path.Combine(Folder(owner), "before-restore.json"), existing);
        var next = p.DeepClone().AsObject();
        next["name"] = existing.S("name");
        if (existing["face"] != null) next["face"] = existing["face"]!.DeepClone();
        if (next["log"] is JsonArray log) for (int i = log.Count - 1; i >= 0; i--)
            if (log[i].S("owner") != "" && log[i].S("owner") != owner) log.RemoveAt(i);
        existing.ReplaceWith(next);
        Write(book);
        return One(next);
    }
    public static void Remember(GameRecord info)
    {
        var book = Read(); var player = Get(book, info.owner);
        var log = (player["log"] ??= new JsonArray()).AsArray();
        var row = log.FirstOrDefault(x => x.S("key") == info.key);
        if (row == null) log.Add(JsonSerializer.SerializeToNode(info)); else row.ReplaceWith(JsonSerializer.SerializeToNode(info));
        Write(book);
    }
}

record GameRecord(string owner, string key, string id, string name, long begin, long last, long seconds, bool managed, bool detached, bool needsCheck = false, string engine = "", bool opening = false);
