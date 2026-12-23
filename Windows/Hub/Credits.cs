// Only compiled project IDs and actions cross the WebView boundary.
// The catalog is shared by the page, the browser launcher and the notice reader.
static class Credits
{
    public static readonly JsonObject Catalog = Load();

    static JsonObject Load()
    {
        using var stream = typeof(Credits).Assembly.GetManifestResourceStream("Credits.json")
            ?? throw new InvalidDataException("Missing project credits.");
        return JsonNode.Parse(stream)!.AsObject();
    }

    public static string Destination(string project, string action)
    {
        if (action is not ("site" or "terms" or "donate") ||
            Catalog[project]?[action] is not JsonValue value ||
            !Uri.TryCreate(value.GetValue<string>(), UriKind.Absolute, out var uri) ||
            uri.Scheme != Uri.UriSchemeHttps || uri.UserInfo.Length != 0 || !uri.IsDefaultPort)
            throw new InvalidDataException("This project link is unavailable.");
        return uri.AbsoluteUri;
    }

    public static async Task<string> Notices(string project)
    {
        if (Catalog[project]?["notices"] is not JsonArray files)
            throw new InvalidDataException("No local notices for this project.");

        var sections = new List<string>();
        foreach (var file in files)
        {
            // Paths come exclusively from the embedded resource, never from the request.
            string name = file!.GetValue<string>();
            try
            {
                string body = await File.ReadAllTextAsync(Path.Combine(Env.Root, name));
                sections.Add(Path.GetFileName(name) + "\n\n" + body.Trim());
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                sections.Add($"Could not read {Path.GetFileName(name)}. Check your installation.");
            }
        }
        return string.Join("\n\n────────────\n\n", sections);
    }
}
