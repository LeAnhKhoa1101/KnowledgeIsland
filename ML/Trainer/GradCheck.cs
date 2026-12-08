using System;
using KnowledgeIsland.Shared;

// Numerical gradient check of SimpleCnn.Backward on a tiny network (central differences).
internal static class GradCheck
{
    public static bool Run()
    {
        var rng = new Random(7);
        var net = new SimpleCnn(new[] { "a", "b", "c" }, 2, 3, 4, 6);
        net.InitRandom(3);
        var x = new float[784];
        for (int i = 0; i < x.Length; i++) x[i] = (float)rng.NextDouble();
        const int label = 1;
        var ws = new SimpleCnn.Workspace(net);
        var g = new SimpleCnn.Gradients(net);
        net.Forward(x, ws, null, 0);
        net.Backward(ws, label, g);

        string[] names = { "W1", "B1", "W2", "B2", "W3", "B3", "W4", "B4", "W5", "B5" };
        var p = net.Params;
        int checkedCount = 0, failed = 0;
        double worst = 0;
        for (int a = 0; a < p.Length; a++)
        {
            for (int n = 0; n < Math.Min(12, p[a].Length); n++)
            {
                int idx = rng.Next(p[a].Length);
                float orig = p[a][idx];
                const float eps = 1e-3f;
                p[a][idx] = orig + eps; double lp = Loss(net, x, label);
                p[a][idx] = orig - eps; double lm = Loss(net, x, label);
                p[a][idx] = orig;
                double numeric = (lp - lm) / (2 * eps);
                double analytic = g.G[a][idx];
                double rel = Math.Abs(numeric - analytic) / Math.Max(1e-4, Math.Abs(numeric) + Math.Abs(analytic));
                checkedCount++;
                if (rel > worst) worst = rel;
                if (rel > 2e-2) { failed++; Console.WriteLine($"  mismatch {names[a]}[{idx}] numeric {numeric:E3} analytic {analytic:E3} rel {rel:0.0000}"); }
            }
        }
        Console.WriteLine($"gradcheck: {checkedCount} parameters, {failed} mismatches (ReLU kinks can cause rare ones), worst relative error {worst:0.00000}");
        bool ok = failed <= checkedCount / 40;
        Console.WriteLine(ok ? "GRADCHECK_OK" : "GRADCHECK_FAILED");
        return ok;
    }

    private static double Loss(SimpleCnn net, float[] x, int label)
    {
        var ws = new SimpleCnn.Workspace(net);
        net.Forward(x, ws, null, 0);
        return -Math.Log(Math.Max(1e-12, ws.Prob[label]));
    }
}
