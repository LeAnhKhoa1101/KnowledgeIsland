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
//   GET  /health
// A player can only reach their own data: every progress route takes the user id from the token,
// never from the request. There is no admin key anywhere in the game.
if (args.Length > 0 && args[0] == "healthcheck") return await HealthProbe.Run(args);

var builder = WebApplication.CreateBuilder(args);
builder.WebHost.ConfigureKestrel(k => k.Limits.MaxRequestBodySize = 512 * 1024);
builder.Services.ConfigureHttpJsonOptions(o => o.SerializerOptions.PropertyNamingPolicy = null);

string dataDir = Environment.GetEnvironmentVariable("KI_DATA_DIR") ?? Path.Combine(AppContext.BaseDirectory, "data");
string recognizerUrl = (Environment.GetEnvironmentVariable("KI_RECOGNIZER_URL") ?? "http://localhost:8081").TrimEnd('/');
var store = new Store(dataDir);
var tokens = new Tokens(Environment.GetEnvironmentVariable("KI_TOKEN_SECRET"));
builder.Services.AddSingleton(store);
builder.Services.AddHttpClient("recognizer", c => { c.BaseAddress = new Uri(recognizerUrl); c.Timeout = TimeSpan.FromSeconds(6); });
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
});

var app = builder.Build();
app.UseRateLimiter();
var log = app.Logger;
var usernamePattern = new Regex("^[a-z0-9_]{3,20}$");

long? CurrentUser(HttpContext ctx)
{
    string header = ctx.Request.Headers.Authorization.ToString();
    return header.StartsWith("Bearer ", StringComparison.Ordinal) ? tokens.Validate(header.Substring(7).Trim(), store) : null;
}

IResult Problem(int status, string error, string message) => Results.Json(new ErrorResponse(error, message), statusCode: status);

app.MapGet("/", () => Results.Text("Knowledge Island progress API. See /health."));

app.MapGet("/health", () => store.Healthy()
    ? Results.Json(new { status = "ok", service = "progress-api", db = "ok", time = DateTime.UtcNow.ToString("o") })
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
    return Results.Json(new SyncResponse { state = state, revision = revision, serverTime = DateTime.UtcNow.ToString("o") });
});

app.MapPost("/api/sync", (HttpContext ctx, SyncRequest req) =>
{
    var id = CurrentUser(ctx);
    if (id == null) return Problem(401, "unauthorized", "Cần đăng nhập.");
    if (req == null) return Problem(400, "bad_request", "Thiếu dữ liệu đồng bộ.");
    if (req.ops != null && req.ops.Count > 500) return Problem(413, "too_many_ops", "Quá nhiều thay đổi trong một lần gửi.");
    var result = store.Sync(id.Value, req);
    log.LogInformation("sync user {Id}: {Ops} ops ({Dup} duplicates), revision {Rev}", id.Value, req.ops?.Count ?? 0, result.duplicates, result.revision);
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
        using var response = await client.PostAsync("/recognize", content, ctx.RequestAborted);
        string text = await response.Content.ReadAsStringAsync();
        return Results.Content(text, "application/json", System.Text.Encoding.UTF8, (int)response.StatusCode);
    }
    catch (Exception e) when (e is HttpRequestException || e is TaskCanceledException)
    {
        log.LogWarning("recognizer unavailable: {Message}", e.Message);
        return Problem(503, "recognizer_unavailable", "Dịch vụ nhận diện đang bận hoặc chưa chạy.");
    }
}).RequireRateLimiting("recognize");

log.LogInformation("Progress API data dir {Dir}, recognizer {Url}", dataDir, recognizerUrl);
app.Run();
return 0;

// `dotnet ProgressApi.dll healthcheck [url]`: used by the Docker HEALTHCHECK (the image has no curl).
static class HealthProbe
{
    public static async Task<int> Run(string[] args)
    {
        string url = args.Length > 1 ? args[1] : "http://localhost:8080/health";
        try
        {
            using var http = new HttpClient { Timeout = TimeSpan.FromSeconds(3) };
            var r = await http.GetAsync(url);
            return r.IsSuccessStatusCode ? 0 : 1;
        }
        catch { return 1; }
    }
}
