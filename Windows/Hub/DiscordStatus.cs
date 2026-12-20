using System.IO.Pipes;
using System.Buffers.Binary;
using System.Security.Principal;

// The pipe is scoped to a player. Closing it removes that client's activity.
sealed class DiscordStatus
{
    NamedPipeClientStream? pipe;
    int generation;
    readonly SemaphoreSlim gate = new(1);
    public void Clear() { generation++; pipe?.Dispose(); pipe = null; }
    static async Task Send(Stream s, int op, byte[] b, CancellationToken token)
    {
        var header = new byte[8];
        BinaryPrimitives.WriteInt32LittleEndian(header, op);
        BinaryPrimitives.WriteInt32LittleEndian(header.AsSpan(4), b.Length);
        await s.WriteAsync(header, token); await s.WriteAsync(b, token); await s.FlushAsync(token);
    }
    static async Task Exchange(Stream s, int op, object body, string? nonce, CancellationToken token)
    {
        await Send(s, op, JsonSerializer.SerializeToUtf8Bytes(body), token);
        for (int i = 0; i < 16; i++)
        {
            byte[] header = new byte[8]; await s.ReadExactlyAsync(header, token);
            int type = BinaryPrimitives.ReadInt32LittleEndian(header), size = BinaryPrimitives.ReadInt32LittleEndian(header.AsSpan(4));
            if (size is < 1 or > 65536 || type == 2) throw new IOException();
            byte[] data = new byte[size]; await s.ReadExactlyAsync(data, token);
            if (type == 3) { await Send(s, 4, data, token); continue; }
            if (type != 1) continue;
            var j = JsonNode.Parse(data);
            if (j.S("evt") == "ERROR") throw new IOException();
            if (nonce == null ? j.S("evt") == "READY" : j.S("nonce") == nonce) return;
        }
        throw new IOException();
    }
    static string Clip(string text) => string.Concat(text.EnumerateRunes().Take(95).Select(r => r.ToString()));
    public async Task<string> Show(string id, string title, string platform)
    {
        var epoch = generation; await gate.WaitAsync();
        try
        {
            if (epoch != generation) return "Off";
            using var limit = new CancellationTokenSource(4000); var ct = limit.Token;
            if (pipe == null)
            {
                for (int i = 0; i < 10; i++)
                {
                    var client = new NamedPipeClientStream(".", "discord-ipc-" + i, PipeDirection.InOut, PipeOptions.Asynchronous, TokenImpersonationLevel.Identification);
                    try { await client.ConnectAsync(125, ct); }
                    catch { client.Dispose(); continue; }
                    if (epoch != generation) { client.Dispose(); return "Off"; }
                    pipe = client; break;
                }
                if (pipe == null) return "Waiting for Discord desktop";
                await Exchange(pipe, 0, new { v = 1, client_id = id }, null, ct);
            }
            if (epoch != generation || pipe == null) return "Off";
            string nonce = Guid.NewGuid().ToString("N");
            await Exchange(pipe, 1, new { cmd = "SET_ACTIVITY", args = new { pid = Environment.ProcessId, activity = new { details = Clip(title), state = Clip(platform) } }, nonce }, nonce, ct);
            return "Sharing current game";
        }
        catch { if (epoch == generation) Clear(); return "Check Discord and application ID"; }
        finally { gate.Release(); }
    }
}
