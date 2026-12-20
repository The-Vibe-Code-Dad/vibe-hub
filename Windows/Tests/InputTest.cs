// A short synthetic 16:9 animation for the DirectShow preview. The test never
// binds to or opens any camera, microphone or physical capture device.
partial class Hub
{
    static string TestAvi()
    {
        string path = Env.PathOf("sample.avi");
        using var file = File.Create(path);
        using var b = new BinaryWriter(file, Encoding.ASCII);
        void tag(string t) => b.Write(Encoding.ASCII.GetBytes(t));
        void ints(params int[] v) { foreach (int n in v) b.Write(n); }
        void chunk(string key, Action put)
        {
            tag(key); var at = file.Position; b.Write(0); put();
            long end = file.Position; file.Position = at; b.Write((int)(end - at - 4)); file.Position = end;
        }
        const int w = 160, h = 90, f = 10, len = 400, bytes = w * h * 3;
        chunk("RIFF", () =>
        {
            tag("AVI ");
            chunk("LIST", () =>
            {
                tag("hdrl"); chunk("avih", () => ints(1000000 / f, bytes * f, 0, 16, len, 0, 1, bytes, w, h, 0, 0, 0, 0));
                chunk("LIST", () =>
                {
                    tag("strl"); chunk("strh", () => { tag("vids"); tag("DIB "); ints(0, 0, 0, 1, f, 0, len, bytes, -1, 0, 0, w | (h << 16)); });
                    chunk("strf", () => ints(40, w, h, 1 | (24 << 16), 0, bytes, 0, 0, 0, 0));
                });
            });
            var rgb = new byte[bytes];
            chunk("LIST", () =>
            {
                tag("movi");
                for (int i = 0; i < len; i++)
                {
                    for (int j = 0; j < bytes; j += 3) { rgb[j] = (byte)(i * 2); rgb[j + 1] = (byte)(j / 3 % w); rgb[j + 2] = 48; }
                    tag("00db"); b.Write(bytes); b.Write(rgb);
                }
            });
            chunk("idx1", () => { for (int i = 0; i < len; i++) { tag("00db"); ints(16, 4 + i * (bytes + 8), bytes); } });
        });
        return path;
    }
    async Task CheckInput()
    {
        var list = ShieldInput.ListInputs();
        Trial.Log("Windows DirectShow video inputs: " + list.Length);
        using (var none = new ShieldInput("absent", false, new Rectangle(0, 0, 640, 360)))
        {
            bool rejected = false;
            try { none.Start(); } catch (IOException) { rejected = true; }
            Expect(rejected && !none.Live, "An absent capture card never falls through to another device");
        }
        using var preview = new ShieldInput("test", false, new Rectangle(0, 0, 640, 360));
        preview.TestGraph(TestAvi()); preview.Show(); await Task.Delay(350);
        var pre = preview.TestTime(); preview.Bounds = new Rectangle(1130, 80, 320, 180);
        await Task.Delay(500);
        Expect(preview.Live && preview.Visible && preview.TestTime() > pre && preview.ClientSize == new Size(320, 180), "Embedded Windows video renderer advances through resizing");
        preview.Close();
    }
}
