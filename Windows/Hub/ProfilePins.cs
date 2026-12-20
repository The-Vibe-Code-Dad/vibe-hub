using System.Security.Cryptography;

// Device-only secrets never pass through the editable profile or export format.
static class ProfilePins
{
    record Pin(string salt, string hash, int misses = 0, long retryAt = 0);
    static string FileFor(string id) => Path.Combine(Profiles.Folder(id), "lock.json");
    static Pin? Read(string id)
    {
        var path = FileFor(id);
        if (!File.Exists(path) && !File.Exists(path + ".bak")) return null;
        return Env.Load(path)?.Deserialize<Pin>() ?? throw new IOException("The profile lock needs recovery.");
    }
    public static bool Locked(string id) => Read(id) is { hash.Length: > 0 };
    static byte[] Hash(string value, byte[] salt) => Rfc2898DeriveBytes.Pbkdf2(value, salt, 600000, HashAlgorithmName.SHA256, 32);
    static void Validate(string value)
    {
        if (value.Length != 4 || value.Any(c => !char.IsAsciiDigit(c))) throw new IOException("Enter a four-digit PIN.");
    }
    public static void Set(string id, string value)
    {
        if (value == "") { Env.Save(FileFor(id), new Pin("", "")); return; }
        Validate(value);
        var salt = RandomNumberGenerator.GetBytes(16);
        Env.Save(FileFor(id), new Pin(Convert.ToBase64String(salt), Convert.ToBase64String(Hash(value, salt))));
    }
    public static void Verify(string id, string value)
    {
        var pin = Read(id);
        if (pin == null || pin.hash.Length == 0) return;
        long now = DateTimeOffset.UtcNow.ToUnixTimeSeconds();
        if (pin.retryAt > now) throw new IOException($"Try again in {pin.retryAt - now} seconds.");
        Validate(value);
        if (!CryptographicOperations.FixedTimeEquals(Hash(value, Convert.FromBase64String(pin.salt)), Convert.FromBase64String(pin.hash)))
        {
            int count = pin.misses + 1;
            long next = count < 5 ? 0 : now + Math.Min(300, 30 * (count - 4));
            Env.Save(FileFor(id), pin with { misses = count, retryAt = next });
            throw new IOException(next > 0 ? $"Too many attempts. Try again in {next - now} seconds." : "Incorrect PIN. Try again.");
        }
        if (pin.misses != 0) Env.Save(FileFor(id), pin with { misses = 0, retryAt = 0 });
    }
}
