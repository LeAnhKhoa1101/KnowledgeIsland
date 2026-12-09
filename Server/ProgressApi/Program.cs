using System.Net.Http.Json;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Threading.RateLimiting;
using KnowledgeIsland.ProgressApi;
using Microsoft.AspNetCore.RateLimiting;

// Knowledge Island progress API.
//   POST /api/auth/register  {username, password, displayName}   -> token
//   POST /api/auth/login     {username, password}                -> token
//   GET  /api/me                         (Bearer token)
//   GET  /api/progress                   (Bearer token)          -> state + revision
//   POST /api/sync                       (Bearer token)          -> merged state
//   POST /api/recognize      strokes -> forwarded to the recognizer service (no account needed)
//   POST /api/cloud/sync                 (Bearer token)          -> mirror this player to Adafruit IO now
//   GET  /api/cloud/status               Adafruit IO connection, queue and rate-limit state (no secrets)
//   GET  /api/cloud/progress             (Bearer token)          -> the values stored on Adafruit IO for this player
//   GET  /api/stats                      (Bearer token)          -> gameplay + AI statistics
//   GET  /health                         GET /docs = Swagger UI
// Tools: `dotnet ProgressApi.dll adafruit-setup` creates the group, 10 feeds and the dashboard on Adafruit IO.
// A player can only reach their own data: every progress route takes the user id from the token,
// never from the request. There is no admin key anywhere in the game.
if (args.Length > 0 && args[0] == "healthcheck") return await HealthProbe.Run(args);
if (args.Length > 0 && args[0] == "adafruit-setup") return await AdafruitSetup.Run();

var builder = WebApplication.CreateBuilder(args);
builder.WebHost.ConfigureKestrel(k => k.Limits.MaxRequestBodySize = 512 * 1024);
builder.Services.ConfigureHttpJsonOptions(o => o.SerializerOptions.PropertyNamingPolicy = null);
// Port 8000 unless ASPNETCORE_URLS / --urls says otherwise (Docker sets it too).
if (string.IsNullOrEmpty(Environment.GetEnvironmentVariable("ASPNETCORE_URLS")) && !args.Any(a => a.StartsWith("--urls", StringComparison.Ordinal)))
    builder.WebHost.UseUrls("http://0.0.0.0:8000");
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen(o =>
{
    o.SwaggerDoc("v1", new Microsoft.OpenApi.Models.OpenApiInfo { Title = "Knowledge Island backend", Version = "v1", Description = "Tiến độ, đồng bộ, cửa hàng, nhận diện hình vẽ và cầu nối Adafruit IO. Bấm Authorize rồi dán token đăng nhập để thử các API cần đăng nhập." });
    var scheme = new Microsoft.OpenApi.Models.OpenApiSecurityScheme { Name = "Authorization", Type = Microsoft.OpenApi.Models.SecuritySchemeType.Http, Scheme = "bearer", In = Microsoft.OpenApi.Models.ParameterLocation.Header,
        Reference = new Microsoft.OpenApi.Models.OpenApiReference { Type = Microsoft.OpenApi.Models.ReferenceType.SecurityScheme, Id = "Bearer" } };
    o.AddSecurityDefinition("Bearer", scheme);
    o.AddSecurityRequirement(new Microsoft.OpenApi.Models.OpenApiSecurityRequirement { [scheme] = Array.Empty<string>() });
});

string dataDir = Environment.GetEnvironmentVariable("KI_DATA_DIR") ?? Path.Combine(AppContext.BaseDirectory, "data");
string recognizerUrl = (Environment.GetEnvironmentVariable("KI_RECOGNIZER_URL") ?? "http://localhost:8081").TrimEnd('/');
var store = new Store(dataDir);
var tokens = new Tokens(Environment.GetEnvironmentVariable("KI_TOKEN_SECRET"));
builder.Services.AddSingleton(store);
builder.Services.AddHttpClient("recognizer", c => { c.BaseAddress = new Uri(recognizerUrl); c.Timeout = TimeSpan.FromSeconds(6); });
var adafruit = AdafruitOptions.FromEnvironment();
builder.Services.AddSingleton(adafruit);
builder.Services.AddHttpClient("adafruit");
builder.Services.AddSingleton<CloudPublisher>();
builder.Services.AddHostedService(sp => sp.GetRequiredService<CloudPublisher>());
builder.Services.AddRateLimiter(o =>
{
    o.RejectionStatusCode = 429;
    // Brute-force protection for passwords: 10 attempts per minute per IP.
    o.AddPolicy("auth", ctx => RateLimitPartition.GetFixedWindowLimiter(ctx.Connection.RemoteIpAddress?.ToString() ?? "?",
        _ => new FixedWindowRateLimiterOptions { PermitLimit = 10, Window = TimeSpan.FromMinutes(1) }));
    o.AddPolicy("sync", ctx => RateLimitPartition.GetFixedWindowLimiter(ctx.Connection.RemoteIpAddress?.ToString() ?? "?",
        _ => new FixedWindowRateLimiterOptions { PermitLimit = 60, Window = TimeSpan.FromMinutes(1) }));
    o.AddPolicy("recognize", ctx => RateLimitPartition.GetFixedWindowLimiter(ctx.Connection.RemoteIpAddress?.ToString() ?? "?",
        _ => new FixedWindowRateLimiterOptions { PermitLimit = 30, Window = TimeSpan.FromMinutes(1) }));
    o.AddPolicy("cloud", ctx => RateLimitPartition.GetFixedWindowLimiter(ctx.Connection.RemoteIpAddress?.ToString() ?? "?",
        _ => new FixedWindowRateLimiterOptions { PermitLimit = 20, Window = TimeSpan.FromMinutes(1) }));
});

var app = builder.Build();
app.UseRateLimiter();
app.UseSwagger();
app.UseSwaggerUI(o => { o.RoutePrefix = "docs"; o.SwaggerEndpoint("/swagger/v1/swagger.json", "Knowledge Island v1"); o.DocumentTitle = "Knowledge Island API"; });
var publisher = app.Services.GetRequiredService<CloudPublisher>();
var log = app.Logger;
var usernamePattern = new Regex("^[a-z0-9_]{3,20}$");

long? CurrentUser(HttpContext ctx)
{
    string header = ctx.Request.Headers.Authorization.ToString();
    return header.StartsWith("Bearer ", StringComparison.Ordinal) ? tokens.Validate(header.Substring(7).Trim(), store) : null;
}

IResult Problem(int status, string error, string message) => Results.Json(new ErrorResponse(error, message), statusCode: status);

app.MapGet("/", () => Results.Redirect("/docs"));

app.MapGet("/health", () => store.Healthy()
    ? Results.Json(new { status = "ok", service = "progress-api", db = "ok", adafruit = publisher.Status().state, time = DateTime.UtcNow.ToString("o") })
    : Problem(503, "db_unavailable", "Database is not reachable."));

app.MapPost("/api/auth/register", (AuthRequest req) =>
{
    string username = (req?.username ?? "").Trim().ToLowerInvariant();
    if (!usernamePattern.IsMatch(username)) return Problem(400, "bad_username", "Tên đăng nhập gồm 3–20 chữ thường, số hoặc dấu gạch dưới.");
    if (string.IsNullOrEmpty(req.password) || req.password.Length < 6 || req.password.Length > 64) return Problem(400, "bad_password", "Mật khẩu cần 6–64 ký tự.");
    string display = string.IsNullOrWhiteSpace(req.displayName) ? username : req.displayName.Trim();
    if (display.Length > 24) display = display.Substring(0, 24);
    var user = store.CreateUser(username, display, req.password);
    if (user == null) return Problem(409, "username_taken", "Tên đăng nhập đã có người dùng.");
    var (token, expires) = tokens.Issue(user);
    log.LogInformation("registered user {Id}", user.Id);
    return Results.Json(new AuthResponse { token = token, username = user.Username, displayName = user.DisplayName, expires = expires.ToString("o") });
}).RequireRateLimiting("auth");

app.MapPost("/api/auth/login", (AuthRequest req) =>
{
    string username = (req?.username ?? "").Trim().ToLowerInvariant();
    var user = usernamePattern.IsMatch(username) && !string.IsNullOrEmpty(req.password) ? store.CheckPassword(username, req.password) : null;
    if (user == null) return Problem(401, "bad_credentials", "Sai tên đăng nhập hoặc mật khẩu.");
    var (token, expires) = tokens.Issue(user);
    return Results.Json(new AuthResponse { token = token, username = user.Username, displayName = user.DisplayName, expires = expires.ToString("o") });
}).RequireRateLimiting("auth");

app.MapGet("/api/me", (HttpContext ctx) =>
{
    var id = CurrentUser(ctx);
    if (id == null) return Problem(401, "unauthorized", "Cần đăng nhập.");
    var user = store.FindUser(id.Value);
    return Results.Json(new { username = user.Username, displayName = user.DisplayName });
});

app.MapGet("/api/progress", (HttpContext ctx) =>
{
    var id = CurrentUser(ctx);
    if (id == null) return Problem(401, "unauthorized", "Cần đăng nhập.");
    var (state, revision) = store.Load(id.Value);
    return Results.Json(new SyncResponse { state = state, revision = revision, serverTime = DateTime.UtcNow.ToString("o"), updatedAt = store.UpdatedAt(id.Value) });
});

app.MapPost("/api/sync", (HttpContext ctx, SyncRequest req) =>
{
    var id = CurrentUser(ctx);
    if (id == null) return Problem(401, "unauthorized", "Cần đăng nhập.");
    if (req == null) return Problem(400, "bad_request", "Thiếu dữ liệu đồng bộ.");
    if (req.ops != null && req.ops.Count > 500) return Problem(413, "too_many_ops", "Quá nhiều thay đổi trong một lần gửi.");
    var result = store.Sync(id.Value, req);
    log.LogInformation("sync user {Id}: {Ops} ops ({Dup} duplicates), revision {Rev}", id.Value, req.ops?.Count ?? 0, result.duplicates, result.revision);
    var syncUser = store.FindUser(id.Value);
    if (syncUser != null) publisher.Enqueue(id.Value, syncUser.Username, result.state);   // queued, never blocks the game
    return Results.Json(result);
}).RequireRateLimiting("sync");

// The drawing is only passed through in memory; it is never written to disk or the database.
app.MapPost("/api/recognize", async (HttpContext ctx, IHttpClientFactory factory) =>
{
    using var reader = new StreamReader(ctx.Request.Body);
    string body = await reader.ReadToEndAsync();
    try
    {
        var client = factory.CreateClient("recognizer");
        using var content = new StringContent(body, System.Text.Encoding.UTF8, "application/json");
        var watch = System.Diagnostics.Stopwatch.StartNew();
        using var response = await client.PostAsync("/recognize", content, ctx.RequestAborted);
        string text = await response.Content.ReadAsStringAsync();
        if (response.IsSuccessStatusCode) RecordAi(text, watch.ElapsedMilliseconds);
        return Results.Content(text, "application/json", System.Text.Encoding.UTF8, (int)response.StatusCode);
    }
    catch (Exception e) when (e is HttpRequestException || e is TaskCanceledException)
    {
        log.LogWarning("recognizer unavailable: {Message}", e.Message);
        return Problem(503, "recognizer_unavailable", "Dịch vụ nhận diện đang bận hoặc chưa chạy.");
    }
}).RequireRateLimiting("recognize");

// Only the outcome is counted (status, accepted, time). The drawing itself is never stored or sent to the cloud.
void RecordAi(string json, long ms)
{
    try
    {
        using var doc = JsonDocument.Parse(json);
        string status = doc.RootElement.TryGetProperty("status", out var st) ? st.GetString() : "";
        bool accepted = doc.RootElement.TryGetProperty("accepted", out var ac) && ac.ValueKind == JsonValueKind.True;
        store.RecordRecognition(ms, status == "ok", accepted);
    }
    catch (JsonException) { }
}

// ------------------------------------------------------------ Adafruit IO cloud mirror and statistics

app.MapGet("/api/cloud/status", () => Results.Json(new { backend = "ok", adafruit = publisher.Status() }))
    .RequireRateLimiting("sync");

app.MapPost("/api/cloud/sync", (HttpContext ctx) =>
{
    var id = CurrentUser(ctx);
    if (id == null) return Problem(401, "unauthorized", "Cần đăng nhập.");
    var user = store.FindUser(id.Value);
    var status = publisher.Status();
    if (!adafruit.Active) return Results.Json(new { queued = false, message = status.message, adafruit = status });
    if (!publisher.Mirrors(user.Username))
        return Results.Json(new { queued = false, message = "Dashboard Adafruit IO đang hiển thị tài khoản khác (ADAFRUIT_IO_PLAYER). Tiến độ của em vẫn được lưu an toàn trên máy chủ.", adafruit = status });
    var (state, _) = store.Load(id.Value);
    publisher.Enqueue(id.Value, user.Username, state, force: true);
    publisher.Hurry();
    return Results.Json(new { queued = true, message = "Đã xếp hàng gửi lên Adafruit IO (tối đa " + adafruit.DataPointsPerMinute + " điểm dữ liệu/phút).", adafruit = publisher.Status() });
}).RequireRateLimiting("cloud");

app.MapGet("/api/cloud/progress", async (HttpContext ctx, CancellationToken ct) =>
{
    var id = CurrentUser(ctx);
    if (id == null) return Problem(401, "unauthorized", "Cần đăng nhập.");
    if (!adafruit.Active) return Problem(503, "cloud_disabled", publisher.Status().message);
    var (result, values) = await publisher.Client.LastValues(ct);
    if (result == CloudCallResult.RateLimited) return Problem(429, "cloud_rate_limited", "Adafruit IO đang giới hạn tốc độ, thử lại sau một phút.");
    if (result != CloudCallResult.Ok) return Problem(502, "cloud_unavailable", "Không đọc được dữ liệu từ Adafruit IO.");
    // The feeds hold one player at a time: only show them to that player.
    string tag = CloudMetrics.PlayerTag(id.Value);
    bool mine = values.TryGetValue(CloudFeeds.Progress, out var p) && p.value != null && p.value.Contains("\"player\":\"" + tag + "\"", StringComparison.Ordinal);
    if (!mine) return Problem(404, "cloud_not_yours", "Adafruit IO chưa có dữ liệu của em (hoặc đang hiển thị người chơi khác).");
    return Results.Json(new { player = tag, feeds = values });
}).RequireRateLimiting("cloud");

app.MapGet("/api/stats", (HttpContext ctx) =>
{
    var id = CurrentUser(ctx);
    if (id == null) return Problem(401, "unauthorized", "Cần đăng nhập.");
    var (s, revision) = store.Load(id.Value);
    var metrics = CloudMetrics.Build(id.Value, s, DateTime.UtcNow);
    long judged = s.aiMatch + s.aiMiss;
    return Results.Json(new
    {
        player = new
        {
            xp = int.Parse(metrics[CloudFeeds.Xp]), level = int.Parse(metrics[CloudFeeds.Level]), gold = s.gold,
            completedLevels = int.Parse(metrics[CloudFeeds.Completed]), totalStars = int.Parse(metrics[CloudFeeds.Stars]),
            correct = s.correct, wrong = s.wrong, drawings = s.drawings, creatures = s.creatures.Count, revision,
        },
        // Share of accepted museum guesses that matched the creature the child chose to draw. This is NOT the model's
        // accuracy on a labelled test set (94.40 %, see Docs/04).
        ai = new { playerMatches = s.aiMatch, playerMisses = s.aiMiss, playerMatchPercent = judged > 0 ? Math.Round(100.0 * s.aiMatch / judged, 1) : (double?)null, server = store.LoadAiStats(), modelTestAccuracyPercent = 94.40 },
        cloud = publisher.Status(),
    });
});

log.LogInformation("Progress API data dir {Dir}, recognizer {Url}", dataDir, recognizerUrl);
app.Run();
return 0;

// `dotnet ProgressApi.dll healthcheck [url]`: used by the Docker HEALTHCHECK (the image has no curl).
static class HealthProbe
{
    public static async Task<int> Run(string[] args)
    {
        string url = args.Length > 1 ? args[1] : "http://localhost:" + (Environment.GetEnvironmentVariable("KI_PORT") ?? "8000") + "/health";
        try
        {
            using var http = new HttpClient { Timeout = TimeSpan.FromSeconds(3) };
            var r = await http.GetAsync(url);
            return r.IsSuccessStatusCode ? 0 : 1;
        }
        catch { return 1; }
    }
}

// `dotnet ProgressApi.dll adafruit-setup`: checks the key, creates the group + 10 feeds and the dashboard.
// Reads the same ADAFRUIT_IO_* environment variables as the server (Server/.env).
static class AdafruitSetup
{
    public static async Task<int> Run()
    {
        var options = AdafruitOptions.FromEnvironment();
        if (!options.Configured) { Console.WriteLine("Thiếu ADAFRUIT_IO_USERNAME / ADAFRUIT_IO_KEY (xem Server/.env.example)."); return 2; }
        using var loggerFactory = LoggerFactory.Create(b => b.AddSimpleConsole(o => o.SingleLine = true));
        var client = new AdafruitClient(new HttpClient(), options, loggerFactory.CreateLogger("adafruit-setup"));
        using var cts = new CancellationTokenSource(TimeSpan.FromMinutes(2));
        var key = await client.CheckKey(cts.Token);
        Console.WriteLine("1. Kiểm tra Username/Key: " + key);
        if (key != CloudCallResult.Ok) return 1;
        var (feeds, created) = await client.EnsureFeeds(cts.Token);
        Console.WriteLine("2. Nhóm '" + options.Group + "' và 10 feeds: " + feeds + (created.Count > 0 ? " (mới tạo: " + string.Join(", ", created) + ")" : " (đã có sẵn)"));
        if (feeds != CloudCallResult.Ok) { Console.WriteLine("   Gói miễn phí cho tối đa 10 feeds: xóa bớt feed không dùng trên io.adafruit.com rồi chạy lại."); return 1; }
        var (dash, message) = await client.CreateDashboard("KnowledgeIsland – Game Monitoring", cts.Token);
        Console.WriteLine("3. Dashboard: " + dash + " – " + message);
        Console.WriteLine("Mở: https://io.adafruit.com/" + options.Username + "/dashboards/knowledgeisland-game-monitoring");
        return dash == CloudCallResult.Ok ? 0 : 1;
    }
}
