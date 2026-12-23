// Run VibeTests --credit-checks. Never opens a browser.
static class CreditChecks
{
    internal static async Task Run()
    {
        int links = 0, notices = 0;
        foreach (var (id, item) in Credits.Catalog)
        {
            foreach (string action in new[] { "site", "terms", "donate" })
            {
                if (item![action] is null) continue;
                var url = Credits.Destination(id, action);
                if (!url.StartsWith("https://", StringComparison.Ordinal) || url != item.S(action))
                    throw new Exception($"Unexpected destination for {id}/{action}.");
                links++;
            }
            if (item!["notices"] is not JsonArray files) continue;
            var text = await Credits.Notices(id);
            foreach (var file in files)
            {
                string path = Path.Combine(AppContext.BaseDirectory, file!.GetValue<string>());
                if (id == "sdl" && !File.Exists(path) && !File.Exists(Path.Combine(AppContext.BaseDirectory, "SDL2.dll")))
                    continue;
                var original = File.ReadAllText(path).Trim();
                if (original.Length == 0 || !text.Contains(original))
                    throw new Exception($"Missing notice for {id}.");
                notices++;
            }
        }
        if (Credits.Destination("vibe", "donate") != "https://thevibecodedad.com/donate")
            throw new Exception("Unexpected creator donation link.");

        foreach (var (id, action) in new[] {
            ("grayjay", "donate"), ("webview", "donate"), ("unknown", "site"),
            ("vibe", "name"), ("vibe", "https://example.org/"), ("file:///example", "site")
        })
        {
            try { Credits.Destination(id, action); }
            catch (InvalidDataException) { continue; }
            throw new Exception($"Unexpectedly accepted {id}/{action}.");
        }
        try { await Credits.Notices("../Common.cs"); }
        catch (InvalidDataException)
        {
            Console.WriteLine($"{links} links, {notices} notices and 7 rejections passed.");
            return;
        }
        throw new Exception("Accepted an unknown notice ID.");
    }
}
