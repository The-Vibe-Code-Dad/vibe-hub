using System.Buffers.Binary;
using System.IO.Compression;
using System.Security.Cryptography;

// Native states are isolated from RetroArch, even for the same player and ROM.
// Check each format before committing it and bind the copy to the emulator build.
static class NativeState
{
    public static string FileName(string engine) => engine switch
    {
        "dolphin" => "Dolphin.s08",
        "mgba" => "mGBA.ss8",
        _ => throw new IOException("Unknown checkpoint format.")
    };
    public static string Engine(string exe) => Path.GetFileNameWithoutExtension(exe).ToLowerInvariant() switch
    {
        "dolphin" => "dolphin",
        "mgba" => "mgba",
        _ => ""
    };
    public static string VersionOf(string exe) => Library.Id(Path.GetFileName(exe) + "|" + File.GetLastWriteTimeUtc(exe).Ticks + "|" + new FileInfo(exe).Length);
    const int Max = 256 * 1024 * 1024;
    // Walk LZ4 sequences without expanding a Wii-sized payload in memory.
    static bool CompleteBlock(ReadOnlySpan<byte> b, long expected)
    {
        int i = 0; long written = 0;
        static int Length(ReadOnlySpan<byte> bytes, ref int pos, int value)
        {
            if (value == 15)
            {
                int next;
                do { next = bytes[pos++]; value = checked(value + next); } while (next == 255);
            }
            return value;
        }
        while (i < b.Length)
        {
            int token = b[i++];
            int literals = Length(b, ref i, token >> 4);
            if (literals > b.Length - i) return false;
            written += literals; i += literals;
            if (i == b.Length) return written == expected;
            if (i + 2 > b.Length) return false;
            int distance = b[i] | b[i + 1] << 8; i += 2;
            if (distance <= 0 || distance > written) return false;
            written += 4L + Length(b, ref i, token & 15);
            if (written > expected) return false;
        }
        return false;
    }
    static bool Dolphin(BinaryReader r, string? id)
    {
        var stream = r.BaseStream;
        var code = Encoding.ASCII.GetString(r.ReadBytes(6)).TrimEnd('\0');
        if (code.Length == 0 || code.Any(char.IsControl) || id != null && code != id[..Math.Min(6, id.Length)]) return false;
        stream.Position = 8;
        if (r.ReadUInt32() != 0) return false;
        stream.Position = 24;
        uint version = unchecked(r.ReadUInt32() - 0xBAADBABEu);
        int size = r.ReadInt32();
        if (version is 0 or > 10000 || size is < 1 or > 256) return false;
        string build = Encoding.UTF8.GetString(r.ReadBytes(size));
        if (!build.StartsWith("Dolphin", StringComparison.Ordinal) || r.ReadUInt16() != 1) return false;
        int compression = r.ReadUInt16();
        uint offset = r.ReadUInt32(); long length = r.ReadInt64();
        if (offset > 4096 || length is < 1048576 or > Max) return false;
        stream.Position += offset;
        if (compression == 0) return stream.Length - stream.Position == length;
        if (compression != 1) return false;
        int packed = r.ReadInt32();
        return packed > 0 && packed == stream.Length - stream.Position && CompleteBlock(r.ReadBytes(packed), length);
    }
    static bool Mgba(BinaryReader r)
    {
        // mGBA stores a raw GB/GBA state or a PNG carrying a zlib-compressed gbAs chunk.
        static bool Header(Stream source)
        {
            Span<byte> raw = stackalloc byte[4]; source.ReadExactly(raw);
            var magic = BinaryPrimitives.ReadUInt32LittleEndian(raw);
            int platform = (int)(magic & 0xffff0000u);
            if (platform is not (0x01000000 or 0x00400000)) return false;
            byte[] buffer = new byte[16384]; int total = 4;
            for (int n; (n = source.Read(buffer)) > 0;)
            {
                total += n; if (total > 4194304) return false;
            }
            return total >= (platform == 0x01000000 ? 0x61000 : 0x11800);
        }
        var s = r.BaseStream;
        if (r.ReadUInt64() != 0x0a1a0a0d474e5089UL) { s.Position = 0; return Header(s); }
        bool valid = false;
        for (int count = 0; count < 1024 && s.Position + 12 <= s.Length; count++)
        {
            int size = BinaryPrimitives.ReverseEndianness(r.ReadInt32());
            string kind = Encoding.ASCII.GetString(r.ReadBytes(4));
            if (size < 0 || size > s.Length - s.Position - 4) return false;
            if (kind == "IEND") return size == 0 && valid && s.Position + 4 == s.Length;
            if (kind == "gbAs")
            {
                if (size > 4194304 || valid) return false;
                using var chunk = new MemoryStream(r.ReadBytes(size), false);
                using var data = new ZLibStream(chunk, CompressionMode.Decompress);
                valid = Header(data);
            }
            else s.Position += size;
            s.Position += 4;
        }
        return false;
    }
    public static bool Valid(string engine, string path, string? id = null)
    {
        try
        {
            var f = new FileInfo(path);
            if (!f.Exists || f.Attributes.HasFlag(FileAttributes.ReparsePoint) || f.Length is < 64 or > Max) return false;
            using var file = File.OpenRead(path); using var reader = new BinaryReader(file);
            return engine switch { "dolphin" => Dolphin(reader, id), "mgba" => Mgba(reader), _ => false };
        }
        catch (Exception ex) when (ex is IOException or InvalidDataException or UnauthorizedAccessException or OverflowException or IndexOutOfRangeException or ArgumentException) { return false; }
    }
    static string Digest(string file) { using var src = File.OpenRead(file); return Convert.ToHexString(SHA256.HashData(src)); }
    public static bool SameFile(string left, string right) => Digest(left) == Digest(right);
    public static bool Verified(string engine, string file)
    {
        try
        {
            if (!Valid(engine, file)) return false;
            var tag = File.ReadAllLines(file + ".verified");
            return tag.Length == 2 && tag[1] == Digest(file);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { return false; }
    }
    public static bool Compatible(string file, string exe)
    {
        try { return File.Exists(exe) && File.ReadLines(file + ".verified").FirstOrDefault() == VersionOf(exe); }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { return false; }
    }
    static void Copy(string source, string target, string version, string hash)
    {
        string tmp = target + "." + Guid.NewGuid().ToString("N") + ".tmp";
        try
        {
            using (var input = File.OpenRead(source))
            using (var output = new FileStream(tmp, FileMode.CreateNew, FileAccess.Write, FileShare.None))
            {
                input.CopyTo(output); output.Flush(true);
            }
            if (Digest(tmp) != hash) throw new IOException("The checkpoint changed during copying.");
            File.WriteAllLines(tmp + ".verified", [version, hash]);
            File.Move(tmp, target, true); File.Move(tmp + ".verified", target + ".verified", true);
        }
        finally { File.Delete(tmp); File.Delete(tmp + ".verified"); }
    }
    public static void Commit(string engine, string file, string slot, string version, string? id)
    {
        using var locked = File.OpenRead(file);
        if (!Valid(engine, file, id)) throw new IOException("The emulator wrote an incomplete or unsupported save state. Save and quit manually.");
        var digest = Digest(file);
        if (Verified(engine, slot)) Copy(slot, slot + ".previous", File.ReadLines(slot + ".verified").First(), Digest(slot));
        Copy(file, slot + ".handoff", version, digest);
        Copy(slot + ".handoff", slot, version, digest);
        if (!Verified(engine, slot)) throw new IOException("Couldn’t verify the saved checkpoint. The game stays open.");
    }
    public static void Recover(string engine, string slot, bool previous, string exe)
    {
        string backup = slot + (previous ? ".previous" : ".handoff");
        if (!Verified(engine, backup) || !Compatible(backup, exe)) throw new IOException("No valid recovery copy for this game and emulator version.");
        if (Verified(engine, slot)) Copy(slot, slot + ".before-recovery", File.ReadLines(slot + ".verified").First(), Digest(slot));
        Copy(backup, slot, VersionOf(exe), Digest(backup));
    }
}
