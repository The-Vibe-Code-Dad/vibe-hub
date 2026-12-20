partial class Hub
{
    (string player, string intent, string token, long expires)? access;
    string Unlock(JsonNode d)
    {
        var id = d.S("player"); Profiles.Get(Profiles.Read(), id);
        var intent = d.S("intent");
        if (intent is not ("open" or "edit")) throw new IOException("Choose a player.");
        access = null;
        ProfilePins.Verify(id, d.S("pin"));
        var token = Guid.NewGuid().ToString("N");
        access = (id, intent, token, Environment.TickCount64 + 300000);
        return token;
    }
    void Authorize(JsonNode d, string intent)
    {
        string id = d.S("player");
        if (id == "" && intent == "edit") return;
        Profiles.Get(Profiles.Read(), id);
        if (ProfilePins.Locked(id) && (access is not { } grant || grant.player != id || grant.intent != intent ||
           grant.token != d.S("ticket") || grant.expires < Environment.TickCount64))
            throw new IOException("Unlock this player again from the picker.");
    }
    object EditProfile(JsonNode d)
    {
        Authorize(d, "edit");
        if (d.S("player") != "" && d["newPin"] != null)
        {
            var pin = d.S("newPin");
            if (pin != "" && (pin.Length != 4 || pin.Any(c => !char.IsAsciiDigit(c)))) throw new IOException("Enter a four-digit PIN.");
            var result = Profiles.Edit(d);
            ProfilePins.Set(d.S("player"), pin);
            access = null;
            return new { roster = Profiles.Roster(Profiles.Read()), id = d.S("player") };
        }
        var saved = Profiles.Edit(d);
        access = null; return saved;
    }
}
