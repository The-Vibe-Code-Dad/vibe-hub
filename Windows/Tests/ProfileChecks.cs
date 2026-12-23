static class ProfileChecks
{
    public static int Run()
    {
        if (!Env.Test || Directory.EnumerateFileSystemEntries(Env.Data).Any()) return 2;
        void Check(bool ok, string label)
        {
            if (!ok) throw new Exception(label);
            Console.WriteLine("PASS " + label);
        }
        var file = Env.PathOf("profiles.json");
        var book = JsonNode.Parse("""{"current":"one","players":[{"id":"one","name":"One","fav":["x"]},{"id":"two","name":"Two"}]}""")!.AsObject();
        File.WriteAllText(file, book.ToJsonString(), new UTF8Encoding(true));
        book["current"] = "two";
        Profiles.Write(book);
        Check(Profiles.Read().S("current") == "two" && !Directory.GetFiles(Env.Data, "*.damaged-*").Any(),
          "A valid roster with a byte order mark rotates normally");
        bool rejected = false;
        try { Profiles.SavePlayer("one", new JsonObject { { "id", "one" } }); } catch (IOException) { rejected = true; }
        Check(rejected, "A late save from the previous player is rejected");
        Profiles.SavePlayer("two", JsonNode.Parse("""{"id":"two","log":[{"owner":"one"},{"owner":"two"}]}"""));
        var saved = Profiles.Read();
        Check(Profiles.Get(saved, "one")["fav"]![0]!.ToString() == "x" &&
          Profiles.Get(saved, "two")["log"] is JsonArray { Count: 1 } log && log[0].S("owner") == "two", "Switch keeps favorites and activity with their owner");
        var good = File.ReadAllText(file + ".bak");
        File.WriteAllText(file + ".bak", good, new UTF8Encoding(true));
        File.WriteAllText(file, "{\"current\":");
        var recovered = Profiles.Read();
        Check(recovered.S("current") == "two", "Truncated primary falls back to the prior roster");
        Profiles.Get(recovered, "two")["name"] = "Updated";
        Profiles.Write(recovered);
        Check(Profiles.Get(Profiles.Read(), "two").S("name") == "Updated" && File.ReadAllText(file + ".bak") == good,
          "First recovery write leaves the last good backup intact");
        Check(File.ReadAllText(Directory.GetFiles(Env.Data, "profiles.json.damaged-*").Single()) == "{\"current\":", "Damaged primary retained separately");
        File.WriteAllText(file, "{");
        Check(Profiles.Get(Profiles.Read(), "two").S("name") == "Two", "A second interruption is recoverable");
        Profiles.Write(recovered);
        Profiles.Write(book);
        Check(JsonNode.Parse(File.ReadAllText(file + ".bak"))!["players"]![1].S("name") == "Updated", "Normal backup rotation resumes");
        File.WriteAllText(file, "{}");
        rejected = false;
        try { Profiles.Read(); } catch (IOException) { rejected = true; }
        Check(rejected && File.ReadAllText(file) == "{}", "An invalid roster with valid syntax needs manual review");
        File.WriteAllText(file, "{"); File.WriteAllText(file + ".bak", "[");
        rejected = false;
        try { Profiles.Read(); } catch (IOException) { rejected = true; }
        Check(rejected && File.ReadAllText(file) == "{" && File.ReadAllText(file + ".bak") == "[", "Two corrupt files stay untouched for manual recovery");
        return 0;
    }
}
