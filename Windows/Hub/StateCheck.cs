using System.IO.Compression;
using System.Buffers.Binary;

// Structural check on the staged handoff copy. Only the core can verify its MEM payload.
static class StateCheck
{
    const int MaxState = 256 * 1024 * 1024, MaxChunk = 4 * 1024 * 1024;

    // ZLibStream can read ahead, and a short trailer can look like a clean EOF.
    // Withhold the final byte until needed and fail if the decoder needs another.
    sealed class Frame(byte[] data, int size) : MemoryStream(data, 0, size, false)
    {
        public override int Read(byte[] buffer, int offset, int count)
        {
            int left = (int)(Length - Position);
            if (left == 0) throw new EndOfStreamException();
            return base.Read(buffer, offset, Math.Min(count, left == 1 ? 1 : left - 1));
        }
    }

    static IEnumerable<ArraySegment<byte>> Chunks(FileStream file)
    {
        using var reader = new BinaryReader(file);
        bool packed = reader.ReadBytes(8).AsSpan().SequenceEqual("#RZIPv\x01#"u8);
        if (!packed) file.Position = 0;
        uint chunk = packed ? reader.ReadUInt32() : 128 * 1024;
        ulong total = packed ? reader.ReadUInt64() : (ulong)file.Length;
        if (chunk is 0 or > MaxChunk || total is < 32 or > MaxState || total % 8 != 0 || total > 65536UL * chunk)
            throw new InvalidDataException();
        byte[] plain = new byte[Math.Min((int)chunk, (int)total)];
        byte[] compressed = packed ? new byte[chunk * 2] : [];
        for (int left = (int)total; left > 0; left -= plain.Length)
        {
            int n = Math.Min(left, plain.Length);
            if (!packed) file.ReadExactly(plain, 0, n);
            else
            {
                uint size = reader.ReadUInt32();
                if (size == 0 || size > compressed.Length) throw new InvalidDataException();
                file.ReadExactly(compressed, 0, (int)size);
                using var frame = new Frame(compressed, (int)size);
                using var z = new ZLibStream(frame, CompressionMode.Decompress);
                z.ReadExactly(plain, 0, n);
                if (z.ReadByte() != -1 || frame.Position != size) throw new InvalidDataException();
            }
            yield return new ArraySegment<byte>(plain, 0, n);
        }
        if (file.ReadByte() != -1) throw new InvalidDataException();
    }

    public static bool Valid(string path)
    {
        try
        {
            if (File.GetAttributes(path).HasFlag(FileAttributes.ReparsePoint)) return false;
            using var file = File.OpenRead(path);
            if (file.Length is < 24 or > MaxState) return false;
            using var chunks = Chunks(file).GetEnumerator();
            ArraySegment<byte> part = default;
            // A header may straddle chunks. Skip large core data without buffering it.
            void Take(int count, Span<byte> dest = default)
            {
                while (count > 0)
                {
                    if (part.Count == 0)
                    {
                        if (!chunks.MoveNext()) throw new EndOfStreamException();
                        part = chunks.Current;
                    }
                    int n = Math.Min(count, part.Count);
                    if (!dest.IsEmpty) { part.AsSpan(0, n).CopyTo(dest); dest = dest[n..]; }
                    part = part.Slice(n); count -= n;
                }
            }
            Span<byte> header = stackalloc byte[8];
            Take(8, header);
            if (!header.SequenceEqual("RASTATE\x01"u8)) return false;
            bool mem = false;
            for (int i = 0; i < 1024; i++)
            {
                Take(8, header);
                var tag = header[..4];
                uint size = BinaryPrimitives.ReadUInt32LittleEndian(header[4..]);
                if (tag.SequenceEqual("END "u8)) return mem && size == 0 && part.Count == 0 && !chunks.MoveNext();
                if (size is 0 or > MaxState) return false;
                if (tag.SequenceEqual("MEM "u8))
                {
                    if (mem) return false;
                    mem = true;
                }
                else if (!tag.SequenceEqual("RPLY"u8) && !tag.SequenceEqual("ACHV"u8) &&
                         !tag.SequenceEqual("CONS"u8) && !tag.SequenceEqual("LINK"u8)) return false;
                Take((int)size);
                int pad = (-(int)size) & 7;
                Take(pad, header);
                if (header[..pad].ContainsAnyExcept((byte)0)) return false;
            }
            return false;
        }
        catch (Exception e) when (e is IOException or InvalidDataException or UnauthorizedAccessException or ArgumentException or NotSupportedException) { return false; }
    }
}
