using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Text;
using System.Text.Json;
using System.Threading.Tasks;

// End-to-end check: real held-out drawings (test split only, same hash rule as training) are sent
// as stroke JSON to POST /api/recognize of the running Progress API, which proxies to the recognizer.
// This exercises the network path and the shared preprocessing in the service, not just the model file.
internal static partial class Program
{
    private static async Task<int> SmokeTest(string server, int perClass)
    {
        using var http = new HttpClient { Timeout = TimeSpan.FromSeconds(10) };
        string url = server.Contains("/recognize") ? server : server.TrimEnd('/') + "/api/recognize";
        int total = 0, correct = 0, accepted = 0, acceptedCorrect = 0, failures = 0;
        var millis = new List<int>();
        foreach (var animal in Animals.Concat(new[] { "house", "tree" }))
        {
            string expect = Array.IndexOf(Animals, animal) >= 0 ? animal : OtherClass;
            int sent = 0, ok = 0;
            foreach (var line in File.ReadLines(Path.Combine(RawDir, animal + ".ndjson")))
            {
                if (sent >= perClass) break;
                using var doc = JsonDocument.Parse(line);
                var root = doc.RootElement;
                if (root.TryGetProperty("recognized", out var rec) && rec.ValueKind == JsonValueKind.False) continue;
                if (Fnv(root.GetProperty("key_id").GetString()) % 20 != 0) continue;   // test split only
                var strokes = root.GetProperty("drawing").EnumerateArray().Select(s => new
                {
                    x = s[0].EnumerateArray().Select(v => v.GetSingle()).ToArray(),
                    y = s[1].EnumerateArray().Select(v => v.GetSingle()).ToArray(),
                }).ToArray();
                var body = JsonSerializer.Serialize(new { canvasSize = 256f, strokes });
                sent++; total++;
                try
                {
                    var response = await http.PostAsync(url, new StringContent(body, Encoding.UTF8, "application/json"));
                    string text = await response.Content.ReadAsStringAsync();
                    if (!response.IsSuccessStatusCode) { failures++; Console.WriteLine($"  HTTP {(int)response.StatusCode}: {text}"); continue; }
                    using var r = JsonDocument.Parse(text);
                    string label = r.RootElement.GetProperty("label").GetString();
                    bool acc = r.RootElement.GetProperty("accepted").GetBoolean();
                    millis.Add(r.RootElement.GetProperty("millis").GetInt32());
                    if (label == expect) { correct++; ok++; }
                    if (acc) { accepted++; if (label == expect) acceptedCorrect++; }
                }
                catch (Exception e) { failures++; Console.WriteLine("  request failed: " + e.Message); }
            }
            Console.WriteLine($"{animal,-10} (expect {expect,-9}) {ok}/{sent} correct");
        }
        Console.WriteLine($"TOTAL {correct}/{total} correct ({100.0 * correct / Math.Max(1, total):0.0} %), accepted {accepted} of which correct {acceptedCorrect}, failures {failures}, median service time {(millis.Count > 0 ? millis.OrderBy(m => m).ElementAt(millis.Count / 2) : 0)} ms");
        return failures == 0 ? 0 : 1;
    }
}
