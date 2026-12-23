using System.Text.Json;
using System.Text.RegularExpressions;
using System.Xml;
using System.Xml.Linq;

partial class Library
{
    const string Series = "Xbox Series X|S", PS5 = "PlayStation 5", PS4 = "PlayStation 4", PS3 = "PlayStation 3";
    const int MetadataLimit = 1024 * 1024;
    const RegexOptions MatchCase = RegexOptions.IgnoreCase | RegexOptions.CultureInvariant;
    const string SeriesTag = @"(?:xbox[ ._+-]*(?:series[ ._+-]*(?:x[ ._+&|-]*s|s[ ._+&|-]*x|[xs])?|s[ ._+&|-]*x|x[ ._+&|-]*s)|xb?s[xs]|scarlett)";
    const string FiveTag = @"(?:play[ ._-]*station[ ._-]*5|ps[ ._-]*5)";
    static readonly Regex SeriesFolder = new(@"^(?:microsoft[ ._-]+)?" + SeriesTag + @"(?:[ ._-]+(?:games|roms|isos))?$", MatchCase);
    static readonly Regex FiveFolder = new(@"^(?:sony[ ._-]+)?" + FiveTag + @"(?:[ ._-]+(?:games|roms|isos))?$", MatchCase);
    static readonly Regex SeriesToken = new(@"(?<![a-z0-9])" + SeriesTag + @"(?![a-z0-9])", MatchCase);
    static readonly Regex FiveToken = new(@"(?<![a-z0-9])" + FiveTag + @"(?![a-z0-9])", MatchCase);
    static bool Modern(string path) => Ext(path) is "pkg" or "xvc" or "msixvc" ||
     Path.GetFileName(path).Equals("MicrosoftGame.config", StringComparison.OrdinalIgnoreCase) ||
     Path.GetFileName(path).Equals("eboot.bin", StringComparison.OrdinalIgnoreCase) ||
     (Ext(path) == "exe" && Regex.IsMatch(Path.GetFileName(path), @"(?:^|[._-])scarlett(?:[._-]|$)", MatchCase));

    // Never follow a path referenced by a manifest. Only use adjacent, ordinary local files.
    static bool Regular(string path)
    {
        try { return (File.GetAttributes(path) & (FileAttributes.Offline | FileAttributes.ReparsePoint | FileAttributes.System)) == 0; }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { return false; }
    }
    static byte[]? Metadata(string path)
    {
        if (!Regular(path)) return null;
        using var f = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
        if (f.Length is < 1 or > MetadataLimit) return null;
        var bytes = new byte[(int)f.Length]; f.ReadExactly(bytes); return bytes;
    }
    static string? DisplayName(string? s)
    {
        s = s?.Trim();
        return s is { Length: > 0 and <= 256 } && !s.StartsWith("ms-resource:", StringComparison.OrdinalIgnoreCase)
         && !s.Any(char.IsControl) ? s : null;
    }
    static (string? system, string? title) XboxManifest(string path)
    {
        try
        {
            if (Metadata(path) is not byte[] bytes) return default;
            using var xml = XmlReader.Create(new MemoryStream(bytes), new XmlReaderSettings { DtdProcessing = DtdProcessing.Prohibit, XmlResolver = null, MaxCharactersInDocument = MetadataLimit });
            var targets = new List<string>(); var files = new List<string>(); string? title = null;
            while (xml.Read())
            {
                if (xml.NodeType != XmlNodeType.Element) continue;
                if (xml.LocalName == "ShellVisuals") title = DisplayName(xml.GetAttribute("DefaultDisplayName"));
                if (xml.LocalName == "Executable")
                {
                    targets.Add(xml.GetAttribute("TargetDeviceFamily") ?? ""); files.Add(xml.GetAttribute("Name") ?? "");
                }
                if (xml.LocalName == "TargetDeviceFamily") targets.Add(xml.GetAttribute("Name") ?? "");
            }
            foreach (var tags in new[] { targets, files })
            {
                if (tags.Any(t => SeriesToken.IsMatch(t))) return (Series, title);
                if (tags.Any(t => Regex.IsMatch(t, @"durango|xbox[ ._-]*one", MatchCase))) return ("Xbox One", title);
                if (tags.Any(t => Regex.IsMatch(t, @"^(?:PC|Windows\.Desktop)$", MatchCase))) return ("PC", title);
            }
            return (null, title);
        }
        catch (Exception e) when (e is IOException or XmlException or UnauthorizedAccessException) { return default; }
    }
    static string? PlayStationTitle(string path)
    {
        try
        {
            if (Metadata(path) is not byte[] bytes) return null;
            using var json = JsonDocument.Parse(Encoding.UTF8.GetString(bytes).TrimStart('\uFEFF'));
            static JsonElement Field(JsonElement obj, string key) => obj.ValueKind == JsonValueKind.Object && obj.TryGetProperty(key, out var value) ? value : default;
            static string? Text(JsonElement obj, string key) => Field(obj, key) is { ValueKind: JsonValueKind.String } v ? DisplayName(v.GetString()) : null;
            var root = json.RootElement; var localized = Field(root, "localizedParameters");
            var lang = Text(localized, "defaultLanguage") ?? Text(root, "defaultLanguage") ?? "en-US";
            return Text(Field(localized, lang), "titleName") ?? Text(Field(localized, "en-US"), "titleName") ?? Text(root, "titleName");
        }
        catch (Exception e) when (e is IOException or JsonException or UnauthorizedAccessException) { return null; }
    }
    static string? PSLabel(string name)
    {
        if (Regex.IsMatch(name, @"PPSA[ _-]?\d{5}", MatchCase)) return PS5;
        if (Regex.IsMatch(name, @"CUSA[ _-]?\d{5}", MatchCase)) return PS4;
        if (Regex.IsMatch(name, @"(?:BLUS|BLES|BCUS|BCES|NPUB|NPEB)\d{5}", MatchCase)) return PS3;
        return FiveToken.IsMatch(name) ? PS5 : null;
    }
    bool InspectModern(string path, string? platform, string preset)
    {
        var id = GameId(path); var ext = Ext(path); var dir = Path.GetDirectoryName(path)!;
        var name = Path.GetFileName(path); var title = Clean(path);
        string? guess = null;
        if (ext is "pkg" or "bin")
        {
            if (ext == "bin")
            {
                title = Path.GetFileName(dir);
                var meta = Path.Combine(dir, "sce_sys"); var json = Path.Combine(meta, "param.json");
                if (Regular(meta) && Regular(json)) { guess = PS5; title = PlayStationTitle(json) ?? title; }
                else if (Regular(meta) && Regular(Path.Combine(meta, "param.sfo"))) guess = platform == "PS Vita" ? "PS Vita" : PS4;
                else if (dir.EndsWith(@"\PS3_GAME\USRDIR", StringComparison.OrdinalIgnoreCase))
                {
                    guess = PS3; title = Directory.GetParent(dir)?.Parent?.Name ?? title;
                }
            }
            guess ??= PSLabel(name);
            for (var d = new DirectoryInfo(dir); guess == null && d != null; d = d.Parent)
            {
                guess = PSLabel(d.Name);
                if (guess == null && d.Name.Equals("PS3_GAME", StringComparison.OrdinalIgnoreCase)) guess = PS3;
            }
            if (platform is PS3 or PS4 or PS5 or "PS Vita" or "PSP") guess ??= platform;
            if (preset is PS3 or PS4 or PS5 or "PS Vita" or "PSP") guess = preset;
        }
        else if (ext == "msixvc") guess = "PC";
        else
        {
            if (ext == "exe")
            {
                if (Regular(Path.Combine(dir, "MicrosoftGame.config"))) return false;
                title = Path.GetFileName(dir); guess = Series;
            }
            else if (ext == "config")
            {
                var data = XboxManifest(path); guess = data.system; title = data.title ?? Path.GetFileName(dir);
                if (guess == "PC" && !overrides.ContainsKey(id)) return false;
            }
            if (guess == null)
            {
                static string? XboxLabel(string text) => SeriesToken.IsMatch(text) ? Series :
                 Regex.IsMatch(text, @"xbox[ ._-]*one|durango", MatchCase) ? "Xbox One" : null;
                guess = XboxLabel(name);
                for (var d = new DirectoryInfo(dir); guess == null && d != null; d = d.Parent) guess = XboxLabel(d.Name);
            }
            if (platform is Series or "Xbox One") guess ??= platform;
            if (preset is Series or "Xbox One") guess = preset;
        }
        guess = overrides.GetValueOrDefault(id) ?? guess;
        if (guess == null) { review[id] = path; return false; }
        Rom(path, guess, title, "Local " + guess + " file. Choose a compatible external launcher in Settings. Compatibility depends on the game and file format.");
        return games.ContainsKey(id);
    }
}
