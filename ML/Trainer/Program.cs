using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Text;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using KnowledgeIsland.Shared;

// Trainer for the museum sketch challenge.
//   dotnet run -c Release -- download     fetch part of the Quick, Draw! dataset (CC BY 4.0)
//   dotnet run -c Release -- gradcheck    numeric check of the CNN gradients
//   dotnet run -c Release -- train [epochs]
//   dotnet run -c Release -- evaluate     re-evaluate the saved model on the test split
//   dotnet run -c Release -- smoketest [url] [n]  send n held-out TEST drawings per class (url = API base, or a full .../recognize endpoint)
// Paths are relative to the ML folder (one level above this project).
internal static partial class Program
{
    // Target classes. The dataset has no "chimpanzee" or "vulture" category, so the closest ones are used
    // and the game says so honestly: monkey ≈ tinh tinh (both primates), bird ≈ kền kền (a vulture is a bird).
    internal static readonly string[] Animals = { "crocodile", "spider", "monkey", "ant", "bird" };
    internal const string OtherClass = "other";
    // "Something else" examples so a random scribble or a house is not forced into an animal class.
    internal static readonly string[] OtherSources = { "house", "tree", "car", "sun", "flower", "face", "apple", "star", "cat", "fish", "cup", "umbrella" };
    internal static string[] Classes => Animals.Concat(new[] { OtherClass }).ToArray();

    private const string BaseUrl = "https://storage.googleapis.com/quickdraw_dataset/full/simplified/";
    private const long AnimalBytes = 42L * 1024 * 1024;
    private const long OtherBytes = 7L * 1024 * 1024;
    private const int MaxTrainPerAnimal = 20000;
    private const int MaxTrainPerOtherSource = 1800;
    private const int Seed = 20261204;

    private static string MlRoot;

    private static int Main(string[] args)
    {
        CultureInfo.DefaultThreadCurrentCulture = CultureInfo.InvariantCulture;
        Thread.CurrentThread.CurrentCulture = CultureInfo.InvariantCulture;
        MlRoot = FindMlRoot();
        string cmd = args.Length > 0 ? args[0] : "help";
        try
        {
            switch (cmd)
            {
                case "download": Download().GetAwaiter().GetResult(); return 0;
                case "gradcheck": return GradCheck.Run() ? 0 : 1;
                case "train": Train(args.Length > 1 ? int.Parse(args[1]) : 14); return 0;
                case "evaluate": EvaluateSaved(); return 0;
                case "smoketest": return SmokeTest(args.Length > 1 ? args[1] : "http://localhost:8080", args.Length > 2 ? int.Parse(args[2]) : 40).GetAwaiter().GetResult();
                default:
                    Console.WriteLine("Usage: download | gradcheck | train [epochs] | evaluate | smoketest [serverUrl] [perClass]");
                    return 2;
            }
        }
        catch (Exception e)
        {
            Console.Error.WriteLine("ERROR: " + e);
            return 1;
        }
    }

    private static string FindMlRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir != null && !File.Exists(Path.Combine(dir.FullName, "ML.README.md"))) dir = dir.Parent;
        if (dir == null) throw new DirectoryNotFoundException("Cannot find the ML folder (ML.README.md).");
        return dir.FullName;
    }

    private static string RawDir => Path.Combine(MlRoot, "data", "raw");
    private static string ModelDir => Path.Combine(MlRoot, "model");
    private static string ResultDir => Path.Combine(MlRoot, "results");

    // ================================================================ download

    private static async Task Download()
    {
        Directory.CreateDirectory(RawDir);
        using var http = new HttpClient { Timeout = TimeSpan.FromMinutes(10) };
        http.DefaultRequestHeaders.UserAgent.ParseAdd("KnowledgeIsland-Trainer/1.0");
        foreach (var name in Animals) await Fetch(http, name, AnimalBytes);
        foreach (var name in OtherSources) await Fetch(http, name, OtherBytes);
        Console.WriteLine("DOWNLOAD_OK");
    }

    // Range request: only the first `bytes` of the ndjson file; the last partial line is dropped.
    private static async Task Fetch(HttpClient http, string name, long bytes)
    {
        string path = Path.Combine(RawDir, name + ".ndjson");
        if (File.Exists(path) && new FileInfo(path).Length > bytes / 2) { Console.WriteLine("cached " + name); return; }
        var request = new HttpRequestMessage(HttpMethod.Get, BaseUrl + Uri.EscapeDataString(name) + ".ndjson");
        request.Headers.Range = new System.Net.Http.Headers.RangeHeaderValue(0, bytes - 1);
        var sw = Stopwatch.StartNew();
        using var response = await http.SendAsync(request, HttpCompletionOption.ResponseHeadersRead);
        response.EnsureSuccessStatusCode();
        var data = await response.Content.ReadAsByteArrayAsync();
        int end = Array.LastIndexOf(data, (byte)'\n');
        if (end < 0) throw new InvalidDataException("No complete line for " + name);
        using (var f = File.Create(path)) f.Write(data, 0, end + 1);
        Console.WriteLine($"downloaded {name}: {(end + 1) / 1048576.0:0.0} MB in {sw.Elapsed.TotalSeconds:0}s (HTTP {(int)response.StatusCode})");
    }

    // ================================================================ dataset

    internal sealed class Sample
    {
        public Stroke[] Strokes;
        public int Label;
        public string Source;
        public string KeyId;
        public float[] Raster; // cached for val/test only
    }

    internal sealed class Dataset
    {
        public List<Sample> Train = new List<Sample>(), Val = new List<Sample>(), Test = new List<Sample>();
        public Dictionary<string, int> RawCounts = new Dictionary<string, int>();
        public int DroppedUnrecognized, DroppedDuplicates, DroppedUnusable;
    }

    private static Dataset LoadDataset()
    {
        var ds = new Dataset();
        var classes = Classes;
        var sources = Animals.Select((a, i) => (a, i)).Concat(OtherSources.Select(o => (o, Array.IndexOf(classes, OtherClass)))).ToList();
        foreach (var (source, label) in sources)
        {
            string path = Path.Combine(RawDir, source + ".ndjson");
            if (!File.Exists(path)) throw new FileNotFoundException("Run `download` first: missing " + path);
            int kept = 0, trainCount = 0;
            bool isOther = label == classes.Length - 1;
            int maxTrain = isOther ? MaxTrainPerOtherSource : MaxTrainPerAnimal;
            int maxHeld = isOther ? MaxTrainPerOtherSource / 9 : MaxTrainPerAnimal / 9;
            int valCount = 0, testCount = 0;
            foreach (var line in File.ReadLines(path))
            {
                if (line.Length < 10) continue;
                using var doc = JsonDocument.Parse(line);
                var root = doc.RootElement;
                if (root.TryGetProperty("recognized", out var rec) && rec.ValueKind == JsonValueKind.False) { ds.DroppedUnrecognized++; continue; }
                string key = root.GetProperty("key_id").GetString();
                var strokes = ParseStrokes(root.GetProperty("drawing"));
                if (strokes.Length == 0) { ds.DroppedUnusable++; continue; }
                var sample = new Sample { Strokes = strokes, Label = label, Source = source, KeyId = key };
                // Split by a hash of the drawing id, so a drawing can only ever be in one split.
                int bucket = (int)(Fnv(key) % 20);
                if (bucket == 0) { if (testCount < maxHeld) { ds.Test.Add(sample); testCount++; } }
                else if (bucket == 1) { if (valCount < maxHeld) { ds.Val.Add(sample); valCount++; } }
                else if (trainCount < maxTrain) { ds.Train.Add(sample); trainCount++; }
                kept++;
                if (trainCount >= maxTrain && valCount >= maxHeld && testCount >= maxHeld) break;
            }
            ds.RawCounts[source] = kept;
            Console.WriteLine($"  {source,-10} -> {classes[label],-9} train {trainCount}, val {valCount}, test {testCount}");
        }

        // Cache deterministic rasters for val/test and drop drawings that render identically to a training drawing.
        var trainPrints = new HashSet<ulong>();
        foreach (var s in ds.Train)
        {
            var r = DrawingRaster.Rasterize(s.Strokes, out var status);
            if (r != null) trainPrints.Add(DrawingRaster.Fingerprint(r));
        }
        foreach (var list in new[] { ds.Val, ds.Test })
        {
            var seen = new HashSet<ulong>();
            for (int i = list.Count - 1; i >= 0; i--)
            {
                var r = DrawingRaster.Rasterize(list[i].Strokes, out var status);
                if (r == null) { list.RemoveAt(i); ds.DroppedUnusable++; continue; }
                ulong fp = DrawingRaster.Fingerprint(r);
                if (trainPrints.Contains(fp) || !seen.Add(fp)) { list.RemoveAt(i); ds.DroppedDuplicates++; continue; }
                list[i].Raster = r;
            }
        }
        // Val vs test overlap check (should be impossible: different id buckets and fingerprints removed).
        var valPrints = new HashSet<ulong>(ds.Val.Select(s => DrawingRaster.Fingerprint(s.Raster)));
        int before = ds.Test.Count;
        ds.Test.RemoveAll(s => valPrints.Contains(DrawingRaster.Fingerprint(s.Raster)));
        ds.DroppedDuplicates += before - ds.Test.Count;
        return ds;
    }

    private static Stroke[] ParseStrokes(JsonElement drawing)
    {
        var list = new List<Stroke>();
        foreach (var stroke in drawing.EnumerateArray())
        {
            var xs = stroke[0].EnumerateArray().Select(v => (float)v.GetDouble()).ToArray();
            var ys = stroke[1].EnumerateArray().Select(v => (float)v.GetDouble()).ToArray();
            if (xs.Length > 0 && xs.Length == ys.Length) list.Add(new Stroke(xs, ys));
        }
        return list.ToArray();
    }

    private static ulong Fnv(string s)
    {
        ulong h = 1469598103934665603UL;
        foreach (char c in s) { h ^= c; h *= 1099511628211UL; }
        return h;
    }

    private static RasterAugment RandomAugment(Random rng)
    {
        float U(float a, float b) => a + (float)rng.NextDouble() * (b - a);
        return new RasterAugment
        {
            Rotation = U(-.21f, .21f),
            Scale = U(.85f, 1.08f),
            ShiftX = U(-.05f, .05f),
            ShiftY = U(-.05f, .05f),
            StrokeWidth = U(.045f, .085f),
            Stretch = U(.85f, 1.15f),
        };
    }

    // ================================================================ training

    private static void Train(int epochs)
    {
        Directory.CreateDirectory(ModelDir);
        Directory.CreateDirectory(ResultDir);
        Console.WriteLine("Loading dataset...");
        var sw = Stopwatch.StartNew();
        var ds = LoadDataset();
        Console.WriteLine($"train {ds.Train.Count}, val {ds.Val.Count}, test {ds.Test.Count} (loaded in {sw.Elapsed.TotalSeconds:0}s)");

        var classes = Classes;
        var net = new SimpleCnn(classes);
        net.InitRandom(Seed);
        var adam = new AdamOptimizer(net) { LearningRate = 2e-3f, WeightDecay = 1e-4f };
        int threads = Math.Max(1, Environment.ProcessorCount);
        var workspaces = Enumerable.Range(0, threads).Select(_ => new SimpleCnn.Workspace(net)).ToArray();
        var grads = Enumerable.Range(0, threads).Select(_ => new SimpleCnn.Gradients(net)).ToArray();
        var rngs = Enumerable.Range(0, threads).Select(i => new Random(Seed + 17 * i)).ToArray();
        var total = new SimpleCnn.Gradients(net);
        const int batch = 128;
        const float dropout = .3f;
        var order = Enumerable.Range(0, ds.Train.Count).ToArray();
        var shuffle = new Random(Seed);
        var log = new StringBuilder("epoch,train_loss,train_acc,val_acc,val_loss,lr,seconds\n");
        float bestVal = -1;
        int bestEpoch = 0;
        string bestPath = Path.Combine(ModelDir, "sketch_cnn.bin");
        int steps = (ds.Train.Count + batch - 1) / batch * epochs, step = 0;

        for (int epoch = 1; epoch <= epochs; epoch++)
        {
            var esw = Stopwatch.StartNew();
            for (int i = order.Length - 1; i > 0; i--) { int j = shuffle.Next(i + 1); (order[i], order[j]) = (order[j], order[i]); }
            double lossSum = 0; int correct = 0, seen = 0;
            for (int start = 0; start < order.Length; start += batch)
            {
                int count = Math.Min(batch, order.Length - start);
                // cosine learning-rate schedule with a short warm-up
                float progress = step / (float)steps;
                adam.LearningRate = 1e-4f + (2e-3f - 1e-4f) * .5f * (1 + (float)Math.Cos(Math.PI * progress));
                if (step < 200) adam.LearningRate *= (step + 1) / 200f;
                step++;
                var losses = new double[threads];
                var hits = new int[threads];
                Parallel.For(0, threads, t =>
                {
                    var ws = workspaces[t]; var g = grads[t]; var rng = rngs[t];
                    g.Clear();
                    for (int k = t; k < count; k += threads)
                    {
                        var s = ds.Train[order[start + k]];
                        var x = DrawingRaster.Rasterize(s.Strokes, out var status, 0, RandomAugment(rng));
                        if (x == null) continue;
                        net.Forward(x, ws, rng, dropout);
                        if (ArgMax(ws.Prob) == s.Label) hits[t]++;
                        losses[t] += net.Backward(ws, s.Label, g);
                    }
                });
                total.Clear();
                for (int t = 0; t < threads; t++)
                    for (int p = 0; p < total.G.Length; p++)
                    {
                        var dst = total.G[p]; var src = grads[t].G[p];
                        for (int q = 0; q < dst.Length; q++) dst[q] += src[q];
                    }
                adam.Step(net, total, 1f / count);
                lossSum += losses.Sum(); correct += hits.Sum(); seen += count;
            }
            var (valAcc, valLoss, _) = Evaluate(net, ds.Val, threads);
            double secs = esw.Elapsed.TotalSeconds;
            Console.WriteLine($"epoch {epoch}/{epochs}: train loss {lossSum / seen:0.000} acc {correct / (double)seen:P1} | val acc {valAcc:P2} loss {valLoss:0.000} | lr {adam.LearningRate:0.00000} | {secs:0}s");
            log.AppendLine($"{epoch},{lossSum / seen:0.0000},{correct / (double)seen:0.0000},{valAcc:0.0000},{valLoss:0.0000},{adam.LearningRate:0.000000},{secs:0.0}");
            File.WriteAllText(Path.Combine(ResultDir, "training_log.csv"), log.ToString());
            if (valAcc > bestVal) { bestVal = (float)valAcc; bestEpoch = epoch; net.Save(bestPath); }
        }

        Console.WriteLine($"best val acc {bestVal:P2} at epoch {bestEpoch}; evaluating on the test split");
        var best = SimpleCnn.Load(bestPath);
        WriteReport(best, ds, bestEpoch, epochs, threads);
        Console.WriteLine("TRAIN_OK");
    }

    internal static int ArgMax(float[] v)
    {
        int best = 0;
        for (int i = 1; i < v.Length; i++) if (v[i] > v[best]) best = i;
        return best;
    }

    private static (double acc, double loss, float[][] probs) Evaluate(SimpleCnn net, List<Sample> data, int threads)
    {
        var probs = new float[data.Count][];
        Parallel.For(0, threads, t =>
        {
            var ws = new SimpleCnn.Workspace(net);
            for (int i = t; i < data.Count; i += threads)
            {
                net.Forward(data[i].Raster, ws, null, 0);
                probs[i] = (float[])ws.Prob.Clone();
            }
        });
        int correct = 0; double loss = 0;
        for (int i = 0; i < data.Count; i++)
        {
            if (ArgMax(probs[i]) == data[i].Label) correct++;
            loss -= Math.Log(Math.Max(1e-7, probs[i][data[i].Label]));
        }
        return (correct / (double)Math.Max(1, data.Count), loss / Math.Max(1, data.Count), probs);
    }

    private static void EvaluateSaved()
    {
        var ds = LoadDataset();
        var net = SimpleCnn.Load(Path.Combine(ModelDir, "sketch_cnn.bin"));
        WriteReport(net, ds, -1, -1, Environment.ProcessorCount);
    }

    // ================================================================ report

    private static void WriteReport(SimpleCnn net, Dataset ds, int bestEpoch, int epochs, int threads)
    {
        var classes = net.Classes;
        int k = classes.Length, other = k - 1;
        var (valAcc, _, valProbs) = Evaluate(net, ds.Val, threads);
        var (testAcc, testLoss, testProbs) = Evaluate(net, ds.Test, threads);

        // Confidence threshold chosen on VALIDATION only: the smallest threshold for which accepted animal
        // predictions are at least 95% precise. Below it, the game asks the child to try again.
        float threshold = .9f;
        foreach (var candidate in Enumerable.Range(30, 66).Select(v => v / 100f))
        {
            var (precision, coverage) = Acceptance(valProbs, ds.Val, candidate, other);
            if (precision >= .95) { threshold = candidate; break; }
        }
        var (testPrecision, testCoverage) = Acceptance(testProbs, ds.Test, threshold, other);

        var confusion = new int[k, k];
        for (int i = 0; i < ds.Test.Count; i++) confusion[ds.Test[i].Label, ArgMax(testProbs[i])]++;
        var perClass = new List<object>();
        var md = new StringBuilder();
        md.AppendLine("# Kết quả đánh giá mô hình nhận diện hình vẽ");
        md.AppendLine();
        md.AppendLine($"Sinh tự động bởi `ML/Trainer` lúc {DateTime.Now:yyyy-MM-dd HH:mm}. Số liệu đo trên tập **kiểm tra (test)**, không dùng để huấn luyện hay chọn ngưỡng.");
        md.AppendLine();
        md.AppendLine($"- Số mẫu: train {ds.Train.Count}, validation {ds.Val.Count}, test {ds.Test.Count}");
        md.AppendLine($"- Loại bỏ: {ds.DroppedUnrecognized} hình không được Quick Draw công nhận, {ds.DroppedDuplicates} hình trùng giữa các tập, {ds.DroppedUnusable} hình không dùng được");
        if (bestEpoch > 0) md.AppendLine($"- Epoch tốt nhất (theo validation): {bestEpoch}/{epochs}");
        md.AppendLine($"- Độ chính xác validation: {valAcc:P2}");
        md.AppendLine($"- **Độ chính xác test (6 lớp, gồm lớp 'other'): {testAcc:P2}**, cross-entropy {testLoss:0.000}");
        md.AppendLine($"- Ngưỡng tin cậy (chọn trên validation, độ chính xác ≥ 95% cho dự đoán được chấp nhận): **{threshold:0.00}**");
        md.AppendLine($"- Trên test với ngưỡng này: chấp nhận {testCoverage:P1} hình vẽ con vật, độ chính xác của các dự đoán được chấp nhận {testPrecision:P2}. Phần còn lại: game mời vẽ lại.");
        md.AppendLine();
        md.AppendLine("| Lớp | Precision | Recall | F1 | Số mẫu test |");
        md.AppendLine("|---|---|---|---|---|");
        for (int c = 0; c < k; c++)
        {
            int tp = confusion[c, c], fp = 0, fn = 0, support = 0;
            for (int j = 0; j < k; j++) { if (j != c) { fp += confusion[j, c]; fn += confusion[c, j]; } support += confusion[c, j]; }
            double p = tp / (double)Math.Max(1, tp + fp), r = tp / (double)Math.Max(1, tp + fn), f1 = 2 * p * r / Math.Max(1e-9, p + r);
            md.AppendLine($"| {classes[c]} | {p:0.000} | {r:0.000} | {f1:0.000} | {support} |");
            perClass.Add(new { label = classes[c], precision = Math.Round(p, 4), recall = Math.Round(r, 4), f1 = Math.Round(f1, 4), support });
        }
        md.AppendLine();
        md.AppendLine("Ma trận nhầm lẫn (hàng = nhãn thật, cột = dự đoán):");
        md.AppendLine();
        md.AppendLine("| thật \\ dự đoán | " + string.Join(" | ", classes) + " |");
        md.AppendLine("|---|" + string.Concat(Enumerable.Repeat("---|", k)));
        var matrix = new int[k][];
        for (int r = 0; r < k; r++)
        {
            matrix[r] = new int[k];
            for (int c = 0; c < k; c++) matrix[r][c] = confusion[r, c];
            md.AppendLine($"| {classes[r]} | " + string.Join(" | ", matrix[r]) + " |");
        }
        File.WriteAllText(Path.Combine(ResultDir, "report.md"), md.ToString());

        var metrics = new
        {
            generated = DateTime.Now.ToString("s"),
            classes,
            train = ds.Train.Count, validation = ds.Val.Count, test = ds.Test.Count,
            bestEpoch, epochs,
            validationAccuracy = Math.Round(valAcc, 4),
            testAccuracy = Math.Round(testAcc, 4),
            testCrossEntropy = Math.Round(testLoss, 4),
            confidenceThreshold = threshold,
            testAcceptedCoverage = Math.Round(testCoverage, 4),
            testAcceptedPrecision = Math.Round(testPrecision, 4),
            perClass,
            confusion = matrix,
        };
        var json = new JsonSerializerOptions { WriteIndented = true };
        File.WriteAllText(Path.Combine(ResultDir, "metrics.json"), JsonSerializer.Serialize(metrics, json));

        var modelInfo = new
        {
            file = "sketch_cnn.bin",
            architecture = $"conv{net.C1}-pool-conv{net.C2}-pool-conv{net.C3}-pool-dense{net.Hidden}-dense{k}",
            classes,
            labelsVi = new[] { "Cá sấu", "Nhện", "Khỉ (họ hàng của tinh tinh)", "Kiến", "Chim (kền kền là một loài chim)", "Chưa nhận ra" },
            museumCreature = new[] { 0, 1, 2, 3, 4, -1 },
            confidenceThreshold = threshold,
            preprocessing = new
            {
                description = "bbox centred, longest side = 1-2*padding, anti-aliased lines on 112x112, 4x4 average to 28x28, ink=1",
                size = DrawingRaster.Size, supersample = DrawingRaster.Super, padding = DrawingRaster.Padding,
                strokeWidth = DrawingRaster.StrokeWidth, yAxis = "down", minRelativeExtent = DrawingRaster.MinRelativeExtent,
            },
            dataset = "Quick, Draw! (Google), simplified drawings, CC BY 4.0 — https://github.com/googlecreativelab/quickdraw-dataset",
            testAccuracy = Math.Round(testAcc, 4),
        };
        File.WriteAllText(Path.Combine(ModelDir, "model.json"), JsonSerializer.Serialize(modelInfo, json));
        Console.WriteLine(md.ToString());
    }

    // precision of accepted (non-"other", prob >= threshold) predictions on animal drawings, and the share accepted
    private static (double precision, double coverage) Acceptance(float[][] probs, List<Sample> data, float threshold, int other)
    {
        int accepted = 0, right = 0, animals = 0, acceptedAnimals = 0;
        for (int i = 0; i < data.Count; i++)
        {
            int pred = ArgMax(probs[i]);
            bool accept = pred != other && probs[i][pred] >= threshold;
            if (data[i].Label != other) { animals++; if (accept) acceptedAnimals++; }
            if (!accept) continue;
            accepted++;
            if (pred == data[i].Label) right++;
        }
        return (right / (double)Math.Max(1, accepted), acceptedAnimals / (double)Math.Max(1, animals));
    }
}
