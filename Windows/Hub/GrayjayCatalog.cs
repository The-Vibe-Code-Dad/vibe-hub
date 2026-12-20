// Desktop plugin IDs from the official Grayjay configurations. Only these
// exact preset URLs can use an optional source. Never read plugin accounts.
static class GrayjayCatalog
{
    static readonly Dictionary<string, string> sources = new(StringComparer.Ordinal)
    {
        ["https://podcasts.apple.com/"] = "p_89ae4889-0420-4d16-ad6c-19c776b28f99",
        ["https://www.bilibili.com/"] = "p_cf8ea74d-ad9b-489e-a083-539b6aa8648c",
        ["https://www.bitchute.com/"] = "p_e8b1ad5f-0c6d-497d-a5fa-0a785a16d902",
        ["https://www.crunchyroll.com/"] = "p_9bb33039-8580-48d4-9849-21319ae845a4",
        ["https://curiositystream.com/"] = "p_273b6523-5438-44e2-9f5d-78e0325a8fd9",
        ["https://www.dailymotion.com/"] = "p_9c87e8db-e75d-48f4-afe5-2d203d4b95c5",
        ["https://video.fosdem.org/"] = "p_d890ff43-7d9f-4f0e-a52d-239014fd512d",
        ["https://archive.org/details/movies"] = "p_902c1d65-0a2a-4ee9-be3b-cc5ac76e3df0",
        ["https://www.mixcloud.com/"] = "p_84331338-b045-419c-88e4-c86036f4cbf5",
        ["https://plus.nasa.gov/"] = "p_a1b2c3d4-5e6f-7890-abcd-ef1234567890",
        ["https://nebula.tv/"] = "p_9d703ff5-c556-4962-a990-4f000829cb87",
        ["https://www.nicovideo.jp/"] = "p_99224109-ac6d-426f-a1c1-4c8051f946fd",
        ["https://odysee.com/"] = "p_1c05bfc3-08b9-42d0-93d3-6d52e0fd34d8",
        ["https://www.patreon.com/"] = "p_aac9e9f0-24b5-11ee-be56-0242ac120002",
        ["https://sepiasearch.org/"] = "p_1c291164-294c-4c2d-800d-7bc6d31d0019",
        ["https://www.radio-browser.info/"] = "p_009775f8-9173-48a2-8df3-d730d08d198d",
        ["https://www.redbull.com/int-en/tv"] = "p_5f6658bb-96cc-4965-ba04-c81f8686ab67",
        ["https://rumble.com/"] = "p_2ce7b35e-d2b2-4adb-a728-a34a30d30359",
        ["https://soundcloud.com/"] = "p_5fb74e28-2fba-406a-9418-38af04f63c08",
        ["https://www.ted.com/talks"] = "p_8d029a7f-5507-4e36-8bd8-c19a3b77d383",
    };
    public static bool Known(string source) => sources.ContainsValue(source);
    public static string? Source(Uri url) => sources.GetValueOrDefault(url.AbsoluteUri);
    public static string[] Enabled()
    {
        try
        {
            string path = Path.Combine(GrayjayView.Folder, "enabledClients");
            if (!File.Exists(path) || new FileInfo(path).Length > 65536) return [];
            var ids = JsonSerializer.Deserialize<string[]>(File.ReadAllText(path)) ?? [];
            return sources.Where(pair => ids.Contains(pair.Value[2..], StringComparer.OrdinalIgnoreCase)).Select(pair => pair.Key).ToArray();
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException) { return []; }
    }
}
