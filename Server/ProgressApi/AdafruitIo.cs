using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace KnowledgeIsland.ProgressApi;

// Adafruit IO cloud mirror (https://io.adafruit.com/api/docs/).
// The game never talks to Adafruit IO and never holds the key: Unity -> this backend -> Adafruit IO (HTTPS).
// SQLite stays the full store (accounts, progress, shop ledger); Adafruit IO receives a few summary values
// for the online dashboard, within the free plan (10 feeds, 30 data points per minute, 1 KB per value).
public sealed class AdafruitOptions
{
    public string Username { get; init; } = "";
    public string Key { get; init; } = "";
    public string Group { get; init; } = "knowledge-island";
    public bool Enabled { get; init; }
    // Only this game account is mirrored (the feeds hold one player's numbers). Empty = whoever synced last.
    public string Player { get; init; } = "";
    public string BaseUrl { get; init; } = "https://io.adafruit.com";
    public int MinIntervalSeconds { get; init; } = 30;
    public int DataPointsPerMinute { get; init; } = 25;   // the free plan allows 30; keep a margin for other tools
    public int MaxAttempts { get; init; } = 5;
    public int RateLimitPauseSeconds { get; init; } = 60;   // Adafruit IO: "wait a minute and retry"
    public int BackoffBaseSeconds { get; init; } = 5;

    public bool Configured => Username.Length > 0 && Key.Length > 0;
    public bool Active => Enabled && Configured;

    public static AdafruitOptions FromEnvironment()
    {
        string Env(string name, string fallback = "") => (Environment.GetEnvironmentVariable(name) ?? fallback).Trim();
        int Num(string name, int fallback, int min, int max) => int.TryParse(Env(name), out var v) ? Math.Clamp(v, min, max) : fallback;
        string user = Env("ADAFRUIT_IO_USERNAME"), key = Env("ADAFRUIT_IO_KEY");
        // Template placeholders count as "not configured".
        if (user.StartsWith("your_", StringComparison.OrdinalIgnoreCase)) user = "";
        if (key.StartsWith("your_", StringComparison.OrdinalIgnoreCase) || key.StartsWith("aio_xxxx", StringComparison.OrdinalIgnoreCase)) key = "";
        string enabled = Env("ADAFRUIT_IO_ENABLED", "true").ToLowerInvariant();
        return new AdafruitOptions
        {
            Username = user,
            Key = key,
            Group = string.IsNullOrEmpty(Env("ADAFRUIT_IO_GROUP")) ? "knowledge-island" : Env("ADAFRUIT_IO_GROUP").ToLowerInvariant(),
            Enabled = enabled is "1" or "true" or "yes" or "on",
            Player = Env("ADAFRUIT_IO_PLAYER").ToLowerInvariant(),
            BaseUrl = Env("ADAFRUIT_IO_BASE_URL", "https://io.adafruit.com").TrimEnd('/'),
            MinIntervalSeconds = Num("ADAFRUIT_IO_MIN_INTERVAL_SECONDS", 30, 2, 3600),
            DataPointsPerMinute = Num("ADAFRUIT_IO_DATA_PER_MINUTE", 25, 1, 60),
            RateLimitPauseSeconds = Num("ADAFRUIT_IO_RATE_LIMIT_PAUSE_SECONDS", 60, 1, 600),
            BackoffBaseSeconds = Num("ADAFRUIT_IO_BACKOFF_SECONDS", 5, 1, 60),
        };
    }
}

// The 10 feeds (the free plan limit), all inside one group.
public static class CloudFeeds
{
    public const string Progress = "player-progress", Xp = "player-xp", Level = "player-level", Gold = "player-gold",
        Completed = "completed-levels", Stars = "total-stars", Correct = "correct-answers", Wrong = "wrong-answers",
        AiAccuracy = "ai-accuracy", SyncStatus = "sync-status";

    public static readonly (string key, string name, string description)[] All =
    {
        (Xp, "Player XP", "Tổng XP (100 XP mỗi màn thắng lần đầu)"),
        (Level, "Player Level", "Cấp độ = 1 + XP / 300"),
        (Gold, "Player Gold", "Số vàng hiện có"),
        (Completed, "Completed Levels", "Số màn đã hoàn thành (0–6)"),
        (Stars, "Total Stars", "Tổng số sao (tối đa 18)"),
        (Correct, "Correct Answers", "Tổng số câu trả lời đúng"),
        (Wrong, "Wrong Answers", "Tổng số câu trả lời sai"),
        (AiAccuracy, "AI Accuracy", "% hình vẽ máy đoán trúng con vật bé chọn vẽ (không phải độ chính xác trên tập test)"),
        (SyncStatus, "Sync Status", "Trạng thái và thời gian đồng bộ gần nhất"),
        (Progress, "Player Progress", "Bản sao tiến trình rút gọn dạng JSON (< 1 KB)"),
    };
}

// Values sent for one player. Built only from the merged SQLite state, never from client claims alone.
public static class CloudMetrics
{
    public const int XpPerStage = 100, XpPerLevel = 300;

    public static string PlayerTag(long userId) => "P" + userId;

    public static Dictionary<string, string> Build(long userId, ProgressState s, DateTime utc)
    {
        int completed = s.stars.Count(v => v > 0), stars = s.stars.Sum();
        int xp = completed * XpPerStage, level = 1 + xp / XpPerLevel;
        var values = new Dictionary<string, string>
        {
            [CloudFeeds.Xp] = xp.ToString(),
            [CloudFeeds.Level] = level.ToString(),
            [CloudFeeds.Gold] = s.gold.ToString(),
            [CloudFeeds.Completed] = completed.ToString(),
            [CloudFeeds.Stars] = stars.ToString(),
            [CloudFeeds.Correct] = s.correct.ToString(),
            [CloudFeeds.Wrong] = s.wrong.ToString(),
            [CloudFeeds.Progress] = ProgressJson(userId, s, xp, level, utc),
        };
        long judged = s.aiMatch + s.aiMiss;
        if (judged > 0) values[CloudFeeds.AiAccuracy] = Math.Round(100.0 * s.aiMatch / judged, 1).ToString(System.Globalization.CultureInfo.InvariantCulture);
        return values;
    }

    // Compact progress copy (data version 2). Must stay under 1 KB, the per-value limit of feeds with history.
    public static string ProgressJson(long userId, ProgressState s, int xp, int level, DateTime utc)
    {
        var o = new JsonObject
        {
            ["v"] = 2,
            ["player"] = PlayerTag(userId),
            ["xp"] = xp,
            ["level"] = level,
            ["gold"] = s.gold,
            ["stars"] = new JsonArray(s.stars.Select(v => (JsonNode)v).ToArray()),
            ["unlocked"] = s.unlockedStages,
            ["correct"] = s.correct,
            ["wrong"] = s.wrong,
            ["creatures"] = new JsonArray(s.creatures.Select(c => (JsonNode)c).ToArray()),
            ["items"] = new JsonObject(s.items.Where(i => i.count > 0).Select(i => KeyValuePair.Create(i.id, (JsonNode)i.count))),
            ["skins"] = new JsonArray(s.skins.Select(k => (JsonNode)k).ToArray()),
            ["skin"] = s.equippedSkin,
            ["rewards"] = s.claimed.Count,
            ["saved"] = utc.ToString("yyyy-MM-ddTHH:mm:ssZ"),
        };
        string json = o.ToJsonString();
        if (Encoding.UTF8.GetByteCount(json) > 1000) { o.Remove("creatures"); o.Remove("skins"); json = o.ToJsonString(); }
        return json;
    }

    public static string SyncText(long userId, DateTime utc) =>
        "OK • " + PlayerTag(userId) + " • " + utc.AddHours(7).ToString("HH:mm:ss dd/MM/yyyy") + " (UTC+7)";
}

public enum CloudCallResult { Ok, NotFound, RateLimited, AuthFailed, Invalid, Failed }

// Thin HTTPS client. The key is only sent in the X-AIO-Key header and is never logged.
public sealed class AdafruitClient
{
    private readonly HttpClient http;
    private readonly AdafruitOptions options;
    private readonly ILogger log;

    public AdafruitClient(HttpClient http, AdafruitOptions options, ILogger log)
    {
        this.http = http;
        this.options = options;
        this.log = log;
        http.BaseAddress = new Uri(options.BaseUrl + "/");
        http.Timeout = TimeSpan.FromSeconds(10);
        http.DefaultRequestHeaders.Add("X-AIO-Key", options.Key);
        http.DefaultRequestHeaders.UserAgent.ParseAdd("KnowledgeIsland-Backend/1.0");
    }

    private string U(string path) => "api/v2/" + Uri.EscapeDataString(options.Username) + "/" + path;
    private string FeedKey(string feed) => options.Group + "." + feed;

    public static CloudCallResult Classify(HttpStatusCode code) => (int)code switch
    {
        >= 200 and < 300 => CloudCallResult.Ok,
        404 => CloudCallResult.NotFound,
        429 => CloudCallResult.RateLimited,
        401 or 403 => CloudCallResult.AuthFailed,
        400 or 422 => CloudCallResult.Invalid,
        _ => CloudCallResult.Failed,
    };

    private async Task<(CloudCallResult result, string body)> Send(HttpMethod method, string path, object json, CancellationToken ct)
    {
        using var request = new HttpRequestMessage(method, path);
        if (json != null) request.Content = JsonContent.Create(json);
        try
        {
            using var response = await http.SendAsync(request, ct);
            string body = await response.Content.ReadAsStringAsync(ct);
            var result = Classify(response.StatusCode);
            if (result != CloudCallResult.Ok && result != CloudCallResult.NotFound)
                log.LogWarning("Adafruit IO {Method} {Path} -> {Status}", method, path.Replace(options.Username, "<user>"), (int)response.StatusCode);
            return (result, body);
        }
        catch (Exception e) when (e is HttpRequestException || e is TaskCanceledException)
        {
            if (ct.IsCancellationRequested) throw;
            log.LogWarning("Adafruit IO {Method} unreachable: {Type}", method, e.GetType().Name);
            return (CloudCallResult.Failed, null);
        }
    }

    public async Task<CloudCallResult> CheckKey(CancellationToken ct)
    {
        var (r, body) = await Send(HttpMethod.Get, "api/v2/user", null, ct);
        if (r != CloudCallResult.Ok) return r;
        // The key must belong to the configured username.
        try
        {
            var root = JsonNode.Parse(body);
            // The real API nests the account under "user" ({ user: { username }, profile, sidebar, throttle, ... }).
            string name = (root?["user"]?["username"] ?? root?["username"])?.GetValue<string>() ?? "";
            return string.Equals(name, options.Username, StringComparison.OrdinalIgnoreCase) ? CloudCallResult.Ok : CloudCallResult.AuthFailed;
        }
        catch { return CloudCallResult.Ok; }
    }

    // Creates the group and the 10 feeds if they are missing (idempotent). Feeds are private (the default).
    public async Task<(CloudCallResult result, List<string> created)> EnsureFeeds(CancellationToken ct)
    {
        var created = new List<string>();
        var (g, _) = await Send(HttpMethod.Get, U("groups/" + options.Group), null, ct);
        if (g == CloudCallResult.NotFound)
        {
            (g, _) = await Send(HttpMethod.Post, U("groups"), new { group = new { name = options.Group, key = options.Group, description = "Knowledge Island – Đảo Tri Thức game data" } }, ct);
            if (g == CloudCallResult.Ok) created.Add("group " + options.Group);
        }
        if (g != CloudCallResult.Ok) return (g, created);
        foreach (var (key, name, description) in CloudFeeds.All)
        {
            var (f, _) = await Send(HttpMethod.Get, U("feeds/" + FeedKey(key)), null, ct);
            if (f == CloudCallResult.NotFound)
            {
                (f, _) = await Send(HttpMethod.Post, U("groups/" + options.Group + "/feeds"), new { feed = new { name, key, description, visibility = "private" } }, ct);
                if (f == CloudCallResult.Ok) created.Add(FeedKey(key));
            }
            if (f != CloudCallResult.Ok) return (f, created);
        }
        return (CloudCallResult.Ok, created);
    }

    // One request for several feeds of the group. Adafruit IO rejects the whole batch (429) if it does not
    // fit in the remaining data rate, so nothing is half-written.
    public async Task<CloudCallResult> PublishGroup(IReadOnlyDictionary<string, string> values, CancellationToken ct)
    {
        var feeds = values.Select(p => new { key = p.Key, value = p.Value }).ToArray();
        var (r, _) = await Send(HttpMethod.Post, U("groups/" + options.Group + "/data"), new { feeds }, ct);
        return r;
    }

    // Last value of every feed in the group (one request).
    public async Task<(CloudCallResult result, Dictionary<string, CloudValue> values)> LastValues(CancellationToken ct)
    {
        var (r, body) = await Send(HttpMethod.Get, U("groups/" + options.Group), null, ct);
        var values = new Dictionary<string, CloudValue>();
        if (r != CloudCallResult.Ok) return (r, values);
        try
        {
            var feeds = JsonNode.Parse(body)?["feeds"]?.AsArray();
            if (feeds != null)
                foreach (var f in feeds)
                {
                    string key = f?["key"]?.GetValue<string>() ?? "";
                    int dot = key.IndexOf('.');
                    if (dot >= 0) key = key.Substring(dot + 1);
                    if (key.Length == 0) continue;
                    values[key] = new CloudValue { value = f?["last_value"]?.ToString(), updated = f?["updated_at"]?.ToString() };
                }
        }
        catch (JsonException) { return (CloudCallResult.Invalid, values); }
        return (CloudCallResult.Ok, values);
    }

    // ------------------------------------------------------------ dashboard (setup tool)

    public async Task<(CloudCallResult result, string message)> CreateDashboard(string name, CancellationToken ct)
    {
        string dashKey = "knowledgeisland-game-monitoring";
        var (d, _) = await Send(HttpMethod.Get, U("dashboards/" + dashKey), null, ct);
        if (d == CloudCallResult.Ok) return (CloudCallResult.Ok, "Dashboard đã có sẵn (" + dashKey + "), không tạo lại.");
        if (d != CloudCallResult.NotFound) return (d, "Không đọc được danh sách dashboard.");
        (d, _) = await Send(HttpMethod.Post, U("dashboards"), new { dashboard = new { name, key = dashKey, description = "Theo dõi tiến trình và đồng bộ của game Đảo Tri Thức", visibility = "private", show_header = true, color_mode = "light" } }, ct);
        if (d != CloudCallResult.Ok) return (d, "Tạo dashboard thất bại.");
        var blocks = new (string type, string feed, object props, int w, int h)[]
        {
            ("text", CloudFeeds.SyncStatus, new { label = "Đồng bộ gần nhất", fontSize = "small" }, 6, 1),
            ("gauge", CloudFeeds.Xp, new { label = "Tổng XP", minValue = "0", maxValue = "600" }, 3, 3),
            ("gauge", CloudFeeds.Level, new { label = "Cấp độ", minValue = "1", maxValue = "3" }, 3, 3),
            ("text", CloudFeeds.Gold, new { label = "Vàng", fontSize = "large" }, 2, 2),
            ("gauge", CloudFeeds.Completed, new { label = "Màn đã hoàn thành", minValue = "0", maxValue = "6" }, 2, 2),
            ("gauge", CloudFeeds.Stars, new { label = "Tổng số sao", minValue = "0", maxValue = "18" }, 2, 2),
            ("line_chart", CloudFeeds.Correct, new { label = "Câu đúng / câu sai", xAxisLabel = "Thời gian", yAxisLabel = "Số câu", historyHours = "24" }, 6, 3),
            ("gauge", CloudFeeds.AiAccuracy, new { label = "AI đoán trúng (%)", minValue = "0", maxValue = "100" }, 3, 3),
            ("indicator", CloudFeeds.SyncStatus, new { label = "Kết nối", onColor = "#2ECC40", offColor = "#FF4136", conditional = "contains", value = "OK" }, 3, 2),
            ("text", CloudFeeds.Progress, new { label = "Bản sao tiến trình (JSON)", fontSize = "small" }, 6, 2),
        };
        int made = 0;
        var failed = new List<string>();
        foreach (var (type, feed, props, w, h) in blocks)
        {
            object block_feeds = type == "line_chart"
                ? new object[] { new { feed_id = FeedKey(CloudFeeds.Correct) }, new { feed_id = FeedKey(CloudFeeds.Wrong) } }
                : new object[] { new { feed_id = FeedKey(feed) } };
            var (b, _) = await Send(HttpMethod.Post, U("dashboards/" + dashKey + "/blocks"), new { block = new { visual_type = type, block_feeds, properties = props, size_x = w, size_y = h } }, ct);
            if (b == CloudCallResult.Ok) made++; else failed.Add(type + ":" + feed);
        }
        return (CloudCallResult.Ok, "Đã tạo dashboard \"" + name + "\" với " + made + "/" + blocks.Length + " khối"
            + (failed.Count > 0 ? "; khối lỗi (thêm tay trên web): " + string.Join(", ", failed) : "") + ".");
    }
}

public sealed class CloudValue
{
    public string value { get; set; }
    public string updated { get; set; }
}

public sealed class CloudStatus
{
    public bool enabled { get; set; }
    public bool configured { get; set; }
    public string state { get; set; }          // disabled, not_configured, starting, connected, auth_failed, rate_limited, offline
    public string message { get; set; }
    public string group { get; set; }
    public bool feedsReady { get; set; }
    public string lastPublishUtc { get; set; }
    public string lastAttemptUtc { get; set; }
    public string lastError { get; set; }
    public int pendingValues { get; set; }
    public int dataPointsLastMinute { get; set; }
    public int dataPointsPerMinuteLimit { get; set; }
    public int minIntervalSeconds { get; set; }
    public string retryAtUtc { get; set; }
    public long published { get; set; }
    public string mirroredPlayer { get; set; }
}

// Background queue between the game syncs and Adafruit IO.
// - Coalescing: only the newest value per feed waits; ten syncs in a row become one upload.
// - Pacing: at most one upload per MinIntervalSeconds and DataPointsPerMinute data points in any minute.
// - Only values that changed since the last upload are sent (sync-status always, as the heartbeat).
// - Errors: timeout/5xx -> exponential backoff 5, 10, 20, 40 … s, at most MaxAttempts, then wait for new data;
//   429 -> pause 60 s; 401/403 -> stop until the key is fixed (restart).
public sealed class CloudPublisher : BackgroundService
{
    private readonly AdafruitOptions options;
    private readonly AdafruitClient client;
    private readonly ILogger<CloudPublisher> log;
    private readonly object gate = new object();
    private readonly Dictionary<string, string> pending = new Dictionary<string, string>();
    private readonly Dictionary<string, string> lastSent = new Dictionary<string, string>();
    private readonly Queue<(DateTime at, int points)> window = new Queue<(DateTime, int)>();
    private readonly SemaphoreSlim signal = new SemaphoreSlim(0);
    private DateTime nextAllowed = DateTime.MinValue, retryAt = DateTime.MinValue, lastPublish, lastAttempt;
    private int attempts;
    private long published;
    private bool feedsReady, authFailed;
    private string state, message, lastError, mirrored;

    public CloudPublisher(AdafruitOptions options, IHttpClientFactory factory, ILogger<CloudPublisher> log)
    {
        this.options = options;
        this.log = log;
        client = new AdafruitClient(factory.CreateClient("adafruit"), options, log);
        state = !options.Enabled ? "disabled" : !options.Configured ? "not_configured" : "starting";
        message = !options.Enabled ? "Adafruit IO đang tắt (ADAFRUIT_IO_ENABLED=false)."
            : !options.Configured ? "Chưa cấu hình ADAFRUIT_IO_USERNAME / ADAFRUIT_IO_KEY trong Server/.env."
            : "Đang kết nối Adafruit IO…";
    }

    public AdafruitClient Client => client;
    public AdafruitOptions Options => options;

    // True if this account's data goes to the feeds.
    public bool Mirrors(string username) => options.Player.Length == 0 || string.Equals(options.Player, username, StringComparison.OrdinalIgnoreCase);

    // Called after every successful /api/sync. Never blocks the request.
    // force = the player pressed "sync now": send the status heartbeat even when no number changed.
    public void Enqueue(long userId, string username, ProgressState s, bool force = false)
    {
        if (!options.Active || !Mirrors(username)) return;
        var now = DateTime.UtcNow;
        var values = CloudMetrics.Build(userId, s, now);
        lock (gate)
        {
            if (mirrored != null && mirrored != CloudMetrics.PlayerTag(userId)) lastSent.Clear();   // another player: resend all
            mirrored = CloudMetrics.PlayerTag(userId);
            foreach (var p in values)
            {
                // player-progress carries a time stamp, so compare it without that part
                bool changed = !lastSent.TryGetValue(p.Key, out var old)
                    || (p.Key == CloudFeeds.Progress ? StripTime(old) != StripTime(p.Value) : old != p.Value);
                if (changed || pending.ContainsKey(p.Key)) pending[p.Key] = p.Value;
            }
            if (pending.Count > 0 || force) pending[CloudFeeds.SyncStatus] = CloudMetrics.SyncText(userId, now);
            attempts = 0;
        }
        signal.Release();
    }

    private static string StripTime(string json)
    {
        int i = json.IndexOf("\"saved\"", StringComparison.Ordinal);
        return i < 0 ? json : json.Substring(0, i);
    }

    public CloudStatus Status()
    {
        lock (gate)
        {
            Trim(DateTime.UtcNow);
            return new CloudStatus
            {
                enabled = options.Enabled,
                configured = options.Configured,
                state = state,
                message = message,
                group = options.Group,
                feedsReady = feedsReady,
                lastPublishUtc = lastPublish == default ? null : lastPublish.ToString("o"),
                lastAttemptUtc = lastAttempt == default ? null : lastAttempt.ToString("o"),
                lastError = lastError,
                pendingValues = pending.Count,
                dataPointsLastMinute = window.Sum(w => w.points),
                dataPointsPerMinuteLimit = options.DataPointsPerMinute,
                minIntervalSeconds = options.MinIntervalSeconds,
                retryAtUtc = retryAt > DateTime.UtcNow ? retryAt.ToString("o") : null,
                published = published,
                mirroredPlayer = mirrored,
            };
        }
    }

    private void Trim(DateTime now)
    {
        while (window.Count > 0 && (now - window.Peek().at).TotalSeconds >= 60) window.Dequeue();
    }

    private void Set(string newState, string text, string error = null)
    {
        lock (gate) { state = newState; message = text; if (error != null) lastError = error; }
    }

    protected override async Task ExecuteAsync(CancellationToken ct)
    {
        if (!options.Active) { log.LogInformation("Adafruit IO mirror: {State}", state); return; }
        log.LogInformation("Adafruit IO mirror enabled: group {Group}, player filter {Player}, every >= {Interval}s, <= {Rate} points/min",
            options.Group, options.Player.Length > 0 ? options.Player : "(any)", options.MinIntervalSeconds, options.DataPointsPerMinute);
        await Prepare(ct);
        while (!ct.IsCancellationRequested)
        {
            try { await signal.WaitAsync(TimeSpan.FromSeconds(5), ct); }
            catch (OperationCanceledException) { break; }
            if (authFailed) continue;
            if (!feedsReady) { if (DateTime.UtcNow >= retryAt) await Prepare(ct); continue; }
            await TryPublish(ct);
        }
    }

    private async Task Prepare(CancellationToken ct)
    {
        var key = await client.CheckKey(ct);
        if (key == CloudCallResult.AuthFailed) { authFailed = true; Set("auth_failed", "Adafruit IO từ chối Username/Key. Kiểm tra lại Server/.env rồi khởi động lại backend.", "auth_failed"); return; }
        if (key != CloudCallResult.Ok) { retryAt = DateTime.UtcNow.AddSeconds(30); Set("offline", "Chưa kết nối được Adafruit IO, sẽ thử lại sau 30 giây.", key.ToString()); return; }
        var (r, created) = await client.EnsureFeeds(ct);
        if (r == CloudCallResult.Ok)
        {
            feedsReady = true;
            Set("connected", "Đã kết nối Adafruit IO (nhóm " + options.Group + ", 10 feeds).");
            log.LogInformation("Adafruit IO ready, created: {Created}", created.Count == 0 ? "nothing (all existed)" : string.Join(", ", created));
            signal.Release();
        }
        else
        {
            retryAt = DateTime.UtcNow.AddSeconds(r == CloudCallResult.RateLimited ? options.RateLimitPauseSeconds : 30);
            Set(r == CloudCallResult.AuthFailed ? "auth_failed" : "offline",
                r == CloudCallResult.Invalid ? "Không tạo được feeds (gói miễn phí tối đa 10 feeds – xóa bớt feed cũ trên io.adafruit.com)." : "Không chuẩn bị được feeds, sẽ thử lại.",
                r.ToString());
            if (r == CloudCallResult.AuthFailed) authFailed = true;
        }
    }

    private async Task TryPublish(CancellationToken ct)
    {
        Dictionary<string, string> batch;
        var now = DateTime.UtcNow;
        lock (gate)
        {
            if (pending.Count == 0 || now < nextAllowed || now < retryAt) return;
            Trim(now);
            int used = window.Sum(w => w.points);
            if (used + pending.Count > options.DataPointsPerMinute) return;   // wait until the minute frees up
            batch = new Dictionary<string, string>(pending);
            pending.Clear();
            lastAttempt = now;
        }
        var r = await client.PublishGroup(batch, ct);
        now = DateTime.UtcNow;
        lock (gate)
        {
            if (r == CloudCallResult.Ok)
            {
                foreach (var p in batch) lastSent[p.Key] = p.Value;
                window.Enqueue((now, batch.Count));
                published += batch.Count;
                lastPublish = now;
                attempts = 0;
                nextAllowed = now.AddSeconds(options.MinIntervalSeconds);
                state = "connected";
                message = "Đã gửi " + batch.Count + " giá trị lên Adafruit IO lúc " + now.AddHours(7).ToString("HH:mm:ss") + " (UTC+7).";
                lastError = null;
                log.LogInformation("Adafruit IO: published {Count} values ({Feeds})", batch.Count, string.Join(",", batch.Keys));
                return;
            }
            // Put the values back unless newer ones arrived meanwhile.
            foreach (var p in batch) if (!pending.ContainsKey(p.Key)) pending[p.Key] = p.Value;
            lastError = r.ToString();
            switch (r)
            {
                case CloudCallResult.RateLimited:
                    retryAt = now.AddSeconds(options.RateLimitPauseSeconds);
                    state = "rate_limited";
                    message = "Adafruit IO báo vượt giới hạn 30 điểm/phút; tạm dừng " + options.RateLimitPauseSeconds + " giây rồi gửi tiếp (dữ liệu vẫn an toàn trong SQLite).";
                    break;
                case CloudCallResult.AuthFailed:
                    authFailed = true;
                    state = "auth_failed";
                    message = "Adafruit IO từ chối Key. Sửa Server/.env rồi khởi động lại backend.";
                    break;
                case CloudCallResult.NotFound:
                    feedsReady = false;   // feeds deleted on the website: recreate
                    state = "offline";
                    message = "Không thấy nhóm/feeds trên Adafruit IO, đang tạo lại.";
                    break;
                case CloudCallResult.Invalid:
                    pending.Clear();      // the values themselves were refused; retrying would fail the same way
                    state = "connected";
                    message = "Adafruit IO từ chối dữ liệu (422). Đã bỏ lượt này.";
                    break;
                default:
                    attempts++;
                    if (attempts >= options.MaxAttempts)
                    {
                        attempts = 0;
                        pending.Clear();  // no endless retries; the next game sync brings fresh values
                        state = "offline";
                        message = "Không gửi được lên Adafruit IO sau " + options.MaxAttempts + " lần thử. Sẽ gửi lại ở lần đồng bộ sau.";
                    }
                    else
                    {
                        int delay = options.BackoffBaseSeconds * (1 << (attempts - 1));
                        retryAt = now.AddSeconds(delay);
                        state = "offline";
                        message = "Mất kết nối Adafruit IO, thử lại sau " + delay + " giây (lần " + attempts + "/" + options.MaxAttempts + ").";
                    }
                    break;
            }
        }
    }

    // Manual "sync now" from the game: skip the waiting interval (rate limits still apply).
    public void Hurry()
    {
        lock (gate) { nextAllowed = DateTime.MinValue; }
        signal.Release();
    }
}
