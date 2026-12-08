using System.Diagnostics;
using System.Text.Json;
using KnowledgeIsland.Shared;

// Sketch recognition service: runs the trained CNN (ML/model) on strokes sent by the game.
//   POST /recognize { "canvasSize": 512, "strokes": [ { "x": [...], "y": [...] }, ... ] }   (y grows downwards)
//   GET  /health
// Preprocessing = DrawingRaster.Rasterize, the exact code used for training.
// Drawings are processed in memory only and never stored.
if (args.Length > 0 && args[0] == "healthcheck")
{
    try
    {
        using var http = new HttpClient { Timeout = TimeSpan.FromSeconds(3) };
        var r = await http.GetAsync(args.Length > 1 ? args[1] : "http://localhost:8081/health");
        return r.IsSuccessStatusCode ? 0 : 1;
    }
    catch { return 1; }
}

var builder = WebApplication.CreateBuilder(args);
builder.WebHost.ConfigureKestrel(k => k.Limits.MaxRequestBodySize = 512 * 1024);
builder.Services.ConfigureHttpJsonOptions(o => o.SerializerOptions.PropertyNamingPolicy = null);
var app = builder.Build();
var log = app.Logger;

string modelDir = Environment.GetEnvironmentVariable("KI_MODEL_DIR") ?? Path.Combine(AppContext.BaseDirectory, "model");
var model = ModelBundle.Load(modelDir);
log.LogInformation("Loaded model {Arch} with classes [{Classes}], threshold {Threshold}", model.Architecture, string.Join(", ", model.Net.Classes), model.Threshold);

app.MapGet("/health", () => Results.Json(new { status = "ok", service = "recognizer", classes = model.Net.Classes, threshold = model.Threshold }));

app.MapPost("/recognize", (RecognizeRequest req) =>
{
    var sw = Stopwatch.StartNew();
    if (req?.strokes == null || req.strokes.Count == 0) return Results.Json(RecognizeResponse.Status("empty", "Bảng vẽ đang trống."));
    if (req.strokes.Count > 300) return Results.Json(RecognizeResponse.Status("too_complex", "Hình vẽ có quá nhiều nét."), statusCode: 413);
    var strokes = new List<Stroke>();
    int points = 0;
    foreach (var s in req.strokes)
    {
        if (s?.x == null || s.y == null || s.x.Length != s.y.Length || s.x.Length == 0) continue;
        points += s.x.Length;
        strokes.Add(new Stroke(s.x, s.y));
    }
    if (points > 20000) return Results.Json(RecognizeResponse.Status("too_complex", "Hình vẽ có quá nhiều điểm."), statusCode: 413);
    var input = DrawingRaster.Rasterize(strokes, out var status, req.canvasSize);
    if (input == null)
        return Results.Json(status == RasterStatus.TooSmall
            ? RecognizeResponse.Status("too_small", "Hình vẽ quá nhỏ, em vẽ to hơn nhé.")
            : RecognizeResponse.Status("empty", "Bảng vẽ đang trống."));

    var probs = model.Net.Predict(input);
    var order = Enumerable.Range(0, probs.Length).OrderByDescending(i => probs[i]).ToArray();
    int best = order[0];
    bool isOther = model.Net.Classes[best] == "other";
    bool accepted = !isOther && probs[best] >= model.Threshold;
    var response = new RecognizeResponse
    {
        status = accepted ? "ok" : "uncertain",
        label = model.Net.Classes[best],
        labelVi = model.LabelsVi[best],
        creature = model.Creature[best],
        confidence = MathF.Round(probs[best], 4),
        threshold = model.Threshold,
        accepted = accepted,
        message = accepted ? "Mô hình đoán đây là: " + model.LabelsVi[best] + "."
            : isOther ? "Mô hình chưa nhận ra con vật nào trong bảo tàng. Em thử vẽ lại nhé!"
            : "Mô hình chưa chắc chắn (" + MathF.Round(probs[best] * 100) + "%). Em vẽ rõ hơn rồi thử lại nhé!",
        top = order.Take(3).Select(i => new TopGuess { label = model.Net.Classes[i], labelVi = model.LabelsVi[i], p = MathF.Round(probs[i], 4) }).ToList(),
        millis = (int)sw.ElapsedMilliseconds,
    };
    log.LogInformation("recognize: {Strokes} strokes, {Points} points -> {Label} {Conf:0.00} accepted={Accepted}", strokes.Count, points, response.label, response.confidence, accepted);
    return Results.Json(response);
});

app.Run();
return 0;

sealed class ModelBundle
{
    public SimpleCnn Net;
    public string[] LabelsVi;
    public int[] Creature;
    public float Threshold;
    public string Architecture;

    public static ModelBundle Load(string dir)
    {
        var net = SimpleCnn.Load(Path.Combine(dir, "sketch_cnn.bin"));
        using var doc = JsonDocument.Parse(File.ReadAllText(Path.Combine(dir, "model.json")));
        var root = doc.RootElement;
        var labels = root.GetProperty("labelsVi").EnumerateArray().Select(e => e.GetString()).ToArray();
        var creature = root.GetProperty("museumCreature").EnumerateArray().Select(e => e.GetInt32()).ToArray();
        var classes = root.GetProperty("classes").EnumerateArray().Select(e => e.GetString()).ToArray();
        if (!classes.SequenceEqual(net.Classes)) throw new InvalidDataException("model.json classes do not match sketch_cnn.bin");
        return new ModelBundle
        {
            Net = net, LabelsVi = labels, Creature = creature,
            Threshold = (float)root.GetProperty("confidenceThreshold").GetDouble(),
            Architecture = root.GetProperty("architecture").GetString(),
        };
    }
}

sealed class StrokeDto { public float[] x { get; set; } public float[] y { get; set; } }
sealed class RecognizeRequest { public float canvasSize { get; set; } public List<StrokeDto> strokes { get; set; } }
sealed class TopGuess { public string label { get; set; } public string labelVi { get; set; } public float p { get; set; } }
sealed class RecognizeResponse
{
    public string status { get; set; }
    public string label { get; set; }
    public string labelVi { get; set; }
    public int creature { get; set; } = -1;
    public float confidence { get; set; }
    public float threshold { get; set; }
    public bool accepted { get; set; }
    public string message { get; set; }
    public List<TopGuess> top { get; set; } = new List<TopGuess>();
    public int millis { get; set; }
    public static RecognizeResponse Status(string status, string message) => new RecognizeResponse { status = status, message = message };
}
