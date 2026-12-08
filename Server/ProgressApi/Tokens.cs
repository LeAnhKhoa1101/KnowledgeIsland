using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace KnowledgeIsland.ProgressApi;

// Signed bearer tokens: "v1.<base64url(payload)>.<base64url(HMAC-SHA256)>".
// The secret comes from the environment (KI_TOKEN_SECRET) and never ships inside the game.
public sealed class Tokens
{
    private readonly byte[] key;
    public static readonly TimeSpan Lifetime = TimeSpan.FromDays(90);

    private sealed class Payload
    {
        public long sub { get; set; }
        public int ver { get; set; }
        public long exp { get; set; }
    }

    public Tokens(string secret)
    {
        if (string.IsNullOrEmpty(secret) || secret.Length < 32)
            throw new InvalidOperationException("KI_TOKEN_SECRET must be set to at least 32 random characters (see Server/.env.example).");
        key = Encoding.UTF8.GetBytes(secret);
    }

    public (string token, DateTime expires) Issue(Store.User user)
    {
        var expires = DateTime.UtcNow.Add(Lifetime);
        var payload = JsonSerializer.SerializeToUtf8Bytes(new Payload { sub = user.Id, ver = user.TokenVersion, exp = new DateTimeOffset(expires).ToUnixTimeSeconds() });
        string body = "v1." + B64(payload);
        return (body + "." + B64(Sign(body)), expires);
    }

    // Returns the user id, or null when the token is missing, forged, expired or revoked.
    public long? Validate(string token, Store store)
    {
        if (string.IsNullOrEmpty(token)) return null;
        var parts = token.Split('.');
        if (parts.Length != 3 || parts[0] != "v1") return null;
        string body = parts[0] + "." + parts[1];
        byte[] given;
        try { given = UnB64(parts[2]); } catch { return null; }
        if (!CryptographicOperations.FixedTimeEquals(given, Sign(body))) return null;
        Payload p;
        try { p = JsonSerializer.Deserialize<Payload>(UnB64(parts[1])); } catch { return null; }
        if (p == null || DateTimeOffset.FromUnixTimeSeconds(p.exp) < DateTimeOffset.UtcNow) return null;
        var user = store.FindUser(p.sub);
        if (user == null || user.TokenVersion != p.ver) return null;
        return user.Id;
    }

    private byte[] Sign(string body)
    {
        using var h = new HMACSHA256(key);
        return h.ComputeHash(Encoding.ASCII.GetBytes(body));
    }

    private static string B64(byte[] b) => Convert.ToBase64String(b).TrimEnd('=').Replace('+', '-').Replace('/', '_');

    private static byte[] UnB64(string s)
    {
        s = s.Replace('-', '+').Replace('_', '/');
        switch (s.Length % 4) { case 2: s += "=="; break; case 3: s += "="; break; }
        return Convert.FromBase64String(s);
    }
}
