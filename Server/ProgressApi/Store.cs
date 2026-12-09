using System.Security.Cryptography;
using System.Text.Json;
using Microsoft.Data.Sqlite;

namespace KnowledgeIsland.ProgressApi;

// SQLite storage. The database file lives in KI_DATA_DIR (a Docker volume), so data survives restarts.
public sealed class Store
{
    private readonly string connectionString;
    private static readonly JsonSerializerOptions Json = new JsonSerializerOptions();

    public Store(string dataDir)
    {
        Directory.CreateDirectory(dataDir);
        connectionString = new SqliteConnectionStringBuilder
        {
            DataSource = Path.Combine(dataDir, "progress.db"),
            Mode = SqliteOpenMode.ReadWriteCreate,
            Cache = SqliteCacheMode.Shared,
        }.ToString();
        using var c = Open();
        Exec(c, @"PRAGMA journal_mode=WAL;
            CREATE TABLE IF NOT EXISTS users (
                id INTEGER PRIMARY KEY AUTOINCREMENT,
                username TEXT NOT NULL UNIQUE COLLATE NOCASE,
                display_name TEXT NOT NULL,
                password_hash BLOB NOT NULL,
                password_salt BLOB NOT NULL,
                token_version INTEGER NOT NULL DEFAULT 1,
                created_at TEXT NOT NULL);
            CREATE TABLE IF NOT EXISTS progress (
                user_id INTEGER PRIMARY KEY REFERENCES users(id) ON DELETE CASCADE,
                state_json TEXT NOT NULL,
                revision INTEGER NOT NULL,
                last_device TEXT,
                updated_at TEXT NOT NULL);
            CREATE TABLE IF NOT EXISTS applied_ops (
                user_id INTEGER NOT NULL REFERENCES users(id) ON DELETE CASCADE,
                op_id TEXT NOT NULL,
                applied_at TEXT NOT NULL,
                PRIMARY KEY (user_id, op_id));
            CREATE TABLE IF NOT EXISTS ai_stats (
                id INTEGER PRIMARY KEY CHECK (id = 1),
                requests INTEGER NOT NULL DEFAULT 0,
                recognized INTEGER NOT NULL DEFAULT 0,
                accepted INTEGER NOT NULL DEFAULT 0,
                total_ms INTEGER NOT NULL DEFAULT 0);
            INSERT OR IGNORE INTO ai_stats(id) VALUES (1);");
    }

    private SqliteConnection Open()
    {
        var c = new SqliteConnection(connectionString);
        c.Open();
        Exec(c, "PRAGMA foreign_keys=ON; PRAGMA busy_timeout=5000;");
        return c;
    }

    private static void Exec(SqliteConnection c, string sql, SqliteTransaction tx = null)
    {
        using var cmd = c.CreateCommand();
        cmd.Transaction = tx;
        cmd.CommandText = sql;
        cmd.ExecuteNonQuery();
    }

    public bool Healthy()
    {
        try { using var c = Open(); using var cmd = c.CreateCommand(); cmd.CommandText = "SELECT 1"; return Convert.ToInt32(cmd.ExecuteScalar()) == 1; }
        catch { return false; }
    }

    // ------------------------------------------------------------ users

    public sealed record User(long Id, string Username, string DisplayName, int TokenVersion);

    public User CreateUser(string username, string displayName, string password)
    {
        var salt = RandomNumberGenerator.GetBytes(16);
        var hash = Hash(password, salt);
        using var c = Open();
        using var cmd = c.CreateCommand();
        cmd.CommandText = "INSERT INTO users(username, display_name, password_hash, password_salt, created_at) VALUES ($u, $d, $h, $s, $t) RETURNING id";
        cmd.Parameters.AddWithValue("$u", username);
        cmd.Parameters.AddWithValue("$d", displayName);
        cmd.Parameters.AddWithValue("$h", hash);
        cmd.Parameters.AddWithValue("$s", salt);
        cmd.Parameters.AddWithValue("$t", DateTime.UtcNow.ToString("o"));
        try
        {
            long id = Convert.ToInt64(cmd.ExecuteScalar());
            return new User(id, username, displayName, 1);
        }
        catch (SqliteException e) when (e.SqliteErrorCode == 19) // UNIQUE constraint
        {
            return null;
        }
    }

    public User CheckPassword(string username, string password)
    {
        using var c = Open();
        using var cmd = c.CreateCommand();
        cmd.CommandText = "SELECT id, username, display_name, password_hash, password_salt, token_version FROM users WHERE username = $u";
        cmd.Parameters.AddWithValue("$u", username);
        using var r = cmd.ExecuteReader();
        if (!r.Read())
        {
            Hash(password, new byte[16]); // same work for unknown users (timing)
            return null;
        }
        var stored = (byte[])r["password_hash"];
        var salt = (byte[])r["password_salt"];
        if (!CryptographicOperations.FixedTimeEquals(stored, Hash(password, salt))) return null;
        return new User(r.GetInt64(0), r.GetString(1), r.GetString(2), r.GetInt32(5));
    }

    public User FindUser(long id)
    {
        using var c = Open();
        using var cmd = c.CreateCommand();
        cmd.CommandText = "SELECT id, username, display_name, token_version FROM users WHERE id = $id";
        cmd.Parameters.AddWithValue("$id", id);
        using var r = cmd.ExecuteReader();
        return r.Read() ? new User(r.GetInt64(0), r.GetString(1), r.GetString(2), r.GetInt32(3)) : null;
    }

    private static byte[] Hash(string password, byte[] salt) =>
        Rfc2898DeriveBytes.Pbkdf2(password, salt, 120_000, HashAlgorithmName.SHA256, 32);

    // ------------------------------------------------------------ progress

    public (ProgressState state, long revision) Load(long userId)
    {
        using var c = Open();
        return Load(c, null, userId);
    }

    private static (ProgressState, long) Load(SqliteConnection c, SqliteTransaction tx, long userId)
    {
        using var cmd = c.CreateCommand();
        cmd.Transaction = tx;
        cmd.CommandText = "SELECT state_json, revision FROM progress WHERE user_id = $id";
        cmd.Parameters.AddWithValue("$id", userId);
        using var r = cmd.ExecuteReader();
        ProgressState state = null;
        long revision = 0;
        if (r.Read())
        {
            state = JsonSerializer.Deserialize<ProgressState>(r.GetString(0), Json);
            revision = r.GetInt64(1);
        }
        state ??= new ProgressState();
        state.Normalize();
        return (state, revision);
    }

    // One transaction per sync: counters are applied once per op id, then the snapshot is merged.
    public SyncResponse Sync(long userId, SyncRequest request)
    {
        using var c = Open();
        using var tx = c.BeginTransaction(System.Data.IsolationLevel.Serializable);
        var (state, revision) = Load(c, tx, userId);
        var response = new SyncResponse();
        bool changed = false;
        foreach (var op in request.ops ?? new List<CounterOp>())
        {
            if (op == null || string.IsNullOrWhiteSpace(op.id) || op.id.Length > 64) continue;
            using var ins = c.CreateCommand();
            ins.Transaction = tx;
            ins.CommandText = "INSERT OR IGNORE INTO applied_ops(user_id, op_id, applied_at) VALUES ($u, $o, $t)";
            ins.Parameters.AddWithValue("$u", userId);
            ins.Parameters.AddWithValue("$o", op.id);
            ins.Parameters.AddWithValue("$t", DateTime.UtcNow.ToString("o"));
            bool fresh = ins.ExecuteNonQuery() == 1;
            if (!fresh) response.duplicates++;
            else if (state.ApplyCounter(op.key, op.delta)) changed = true;
            else
            {
                // Shop ops (gold, buy, use). A refused op is still recorded as applied, so a retry can never
                // succeed later behind the player's back; the client drops it and takes the server state.
                var result = Economy.Apply(state, op);
                if (result == Economy.Result.Applied) changed = true;
                else if (result == Economy.Result.Rejected) response.rejected.Add(op.id);
            }
            response.acknowledged.Add(op.id); // acknowledged either way, so the client can drop it
        }
        changed |= state.MergeSnapshot(request.snapshot);
        if (changed || revision == 0)
        {
            revision++;
            using var up = c.CreateCommand();
            up.Transaction = tx;
            up.CommandText = @"INSERT INTO progress(user_id, state_json, revision, last_device, updated_at) VALUES ($u, $j, $r, $d, $t)
                ON CONFLICT(user_id) DO UPDATE SET state_json = $j, revision = $r, last_device = $d, updated_at = $t";
            up.Parameters.AddWithValue("$u", userId);
            up.Parameters.AddWithValue("$j", JsonSerializer.Serialize(state, Json));
            up.Parameters.AddWithValue("$r", revision);
            up.Parameters.AddWithValue("$d", (object)Trim(request.deviceId, 64) ?? DBNull.Value);
            up.Parameters.AddWithValue("$t", DateTime.UtcNow.ToString("o"));
            up.ExecuteNonQuery();
        }
        tx.Commit();
        response.state = state;
        response.revision = revision;
        response.serverTime = DateTime.UtcNow.ToString("o");
        return response;
    }

    public string UpdatedAt(long userId)
    {
        using var c = Open();
        using var cmd = c.CreateCommand();
        cmd.CommandText = "SELECT updated_at FROM progress WHERE user_id = $id";
        cmd.Parameters.AddWithValue("$id", userId);
        return cmd.ExecuteScalar() as string;
    }

    // ------------------------------------------------------------ AI statistics (no drawing is ever stored)

    // recognized = the model ran (not empty / too small); accepted = confidence above the threshold.
    public void RecordRecognition(long milliseconds, bool recognized, bool accepted)
    {
        using var c = Open();
        using var cmd = c.CreateCommand();
        cmd.CommandText = "UPDATE ai_stats SET requests = requests + 1, recognized = recognized + $r, accepted = accepted + $a, total_ms = total_ms + $m WHERE id = 1";
        cmd.Parameters.AddWithValue("$r", recognized ? 1 : 0);
        cmd.Parameters.AddWithValue("$a", accepted ? 1 : 0);
        cmd.Parameters.AddWithValue("$m", Math.Max(0, milliseconds));
        cmd.ExecuteNonQuery();
    }

    public AiStats LoadAiStats()
    {
        using var c = Open();
        using var cmd = c.CreateCommand();
        cmd.CommandText = "SELECT requests, recognized, accepted, total_ms FROM ai_stats WHERE id = 1";
        using var r = cmd.ExecuteReader();
        if (!r.Read()) return new AiStats();
        long requests = r.GetInt64(0);
        return new AiStats { requests = requests, recognized = r.GetInt64(1), accepted = r.GetInt64(2), averageMs = requests > 0 ? Math.Round((double)r.GetInt64(3) / requests, 1) : 0 };
    }

    private static string Trim(string s, int max) => s == null ? null : s.Length <= max ? s : s.Substring(0, max);
}
