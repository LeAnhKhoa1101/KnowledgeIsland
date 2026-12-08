using System;
using System.IO;
using System.Text;

namespace KnowledgeIsland.Shared
{
    // Small convolutional neural network for 28x28 sketches, written without external libraries
    // so the same code trains the model (ML/Trainer) and serves it (Server/Recognizer).
    //
    //   input 1x28x28
    //   conv 3x3 (C1) + ReLU -> maxpool 2 -> C1x14x14
    //   conv 3x3 (C2) + ReLU -> maxpool 2 -> C2x7x7
    //   conv 3x3 (C3) + ReLU -> maxpool 2 -> C3x3x3
    //   dense (Hidden) + ReLU + dropout (training only)
    //   dense (classes) -> softmax
    //
    // Trained with mini-batch Adam and softmax cross-entropy; gradients are verified numerically
    // by `Trainer gradcheck`.
    public sealed class SimpleCnn
    {
        public const int InputSize = DrawingRaster.Size;
        private const string Magic = "KICNN1";

        public readonly string[] Classes;
        public readonly int C1, C2, C3, Hidden;
        public int K => Classes.Length;
        public int FlatSize => C3 * 3 * 3;

        // Parameters (index order documented by the loops below).
        public readonly float[] W1, B1, W2, B2, W3, B3, W4, B4, W5, B5;
        public float[][] Params => new[] { W1, B1, W2, B2, W3, B3, W4, B4, W5, B5 };

        public SimpleCnn(string[] classes, int c1 = 16, int c2 = 32, int c3 = 64, int hidden = 128)
        {
            Classes = classes; C1 = c1; C2 = c2; C3 = c3; Hidden = hidden;
            W1 = new float[C1 * 1 * 9]; B1 = new float[C1];
            W2 = new float[C2 * C1 * 9]; B2 = new float[C2];
            W3 = new float[C3 * C2 * 9]; B3 = new float[C3];
            W4 = new float[Hidden * FlatSize]; B4 = new float[Hidden];
            W5 = new float[K * Hidden]; B5 = new float[K];
        }

        public void InitRandom(int seed)
        {
            var rng = new Random(seed);
            He(W1, 9, rng); He(W2, C1 * 9, rng); He(W3, C2 * 9, rng); He(W4, FlatSize, rng); He(W5, Hidden, rng);
        }

        private static void He(float[] w, int fanIn, Random rng)
        {
            double std = Math.Sqrt(2.0 / fanIn);
            for (int i = 0; i < w.Length; i++)
            {
                double u1 = 1 - rng.NextDouble(), u2 = rng.NextDouble();
                w[i] = (float)(std * Math.Sqrt(-2 * Math.Log(u1)) * Math.Cos(2 * Math.PI * u2));
            }
        }

        // ------------------------------------------------------------ workspace (one per thread)

        public sealed class Workspace
        {
            public readonly float[] X, A1, P1, A2, P2, A3, P3, H, Z, Prob, Mask;
            public readonly int[] I1, I2, I3;
            public readonly float[] dZ, dH, dP3, dA3, dP2, dA2, dP1, dA1;
            public Workspace(SimpleCnn n)
            {
                X = new float[784];
                A1 = new float[n.C1 * 28 * 28]; P1 = new float[n.C1 * 14 * 14]; I1 = new int[P1.Length];
                A2 = new float[n.C2 * 14 * 14]; P2 = new float[n.C2 * 7 * 7]; I2 = new int[P2.Length];
                A3 = new float[n.C3 * 7 * 7]; P3 = new float[n.C3 * 3 * 3]; I3 = new int[P3.Length];
                H = new float[n.Hidden]; Mask = new float[n.Hidden]; Z = new float[n.K]; Prob = new float[n.K];
                dZ = new float[n.K]; dH = new float[n.Hidden]; dP3 = new float[P3.Length]; dA3 = new float[A3.Length];
                dP2 = new float[P2.Length]; dA2 = new float[A2.Length]; dP1 = new float[P1.Length]; dA1 = new float[A1.Length];
            }
        }

        public sealed class Gradients
        {
            public readonly float[][] G;
            public Gradients(SimpleCnn n)
            {
                var p = n.Params;
                G = new float[p.Length][];
                for (int i = 0; i < p.Length; i++) G[i] = new float[p[i].Length];
            }
            public void Clear() { foreach (var g in G) Array.Clear(g, 0, g.Length); }
        }

        // ------------------------------------------------------------ inference

        public float[] Predict(float[] input)
        {
            var ws = new Workspace(this);
            Forward(input, ws, null, 0);
            return (float[])ws.Prob.Clone();
        }

        // dropout = 0 at inference. rng is only used when dropout > 0.
        public void Forward(float[] input, Workspace ws, Random rng, float dropout)
        {
            Array.Copy(input, ws.X, 784);
            Conv(ws.X, 1, 28, 28, W1, B1, C1, ws.A1);
            Pool(ws.A1, C1, 28, 28, ws.P1, ws.I1);
            Conv(ws.P1, C1, 14, 14, W2, B2, C2, ws.A2);
            Pool(ws.A2, C2, 14, 14, ws.P2, ws.I2);
            Conv(ws.P2, C2, 7, 7, W3, B3, C3, ws.A3);
            Pool(ws.A3, C3, 7, 7, ws.P3, ws.I3);
            int f = FlatSize;
            float keep = 1 - dropout;
            for (int o = 0; o < Hidden; o++)
            {
                float s = B4[o];
                int row = o * f;
                for (int i = 0; i < f; i++) s += W4[row + i] * ws.P3[i];
                if (s < 0) s = 0;
                float m = 1;
                if (dropout > 0) m = rng.NextDouble() < keep ? 1 / keep : 0;
                ws.Mask[o] = m;
                ws.H[o] = s * m;
            }
            float max = float.MinValue;
            for (int k = 0; k < K; k++)
            {
                float s = B5[k];
                int row = k * Hidden;
                for (int i = 0; i < Hidden; i++) s += W5[row + i] * ws.H[i];
                ws.Z[k] = s;
                if (s > max) max = s;
            }
            float sum = 0;
            for (int k = 0; k < K; k++) { ws.Prob[k] = (float)Math.Exp(ws.Z[k] - max); sum += ws.Prob[k]; }
            for (int k = 0; k < K; k++) ws.Prob[k] /= sum;
        }

        // Accumulates the gradient of cross-entropy(label) into g; returns the loss.
        public float Backward(Workspace ws, int label, Gradients g)
        {
            float loss = -(float)Math.Log(Math.Max(1e-7f, ws.Prob[label]));
            for (int k = 0; k < K; k++) ws.dZ[k] = ws.Prob[k] - (k == label ? 1 : 0);
            var gW5 = g.G[8]; var gB5 = g.G[9];
            Array.Clear(ws.dH, 0, Hidden);
            for (int k = 0; k < K; k++)
            {
                float d = ws.dZ[k];
                gB5[k] += d;
                int row = k * Hidden;
                for (int i = 0; i < Hidden; i++) { gW5[row + i] += d * ws.H[i]; ws.dH[i] += d * W5[row + i]; }
            }
            var gW4 = g.G[6]; var gB4 = g.G[7];
            int f = FlatSize;
            Array.Clear(ws.dP3, 0, f);
            for (int o = 0; o < Hidden; o++)
            {
                if (ws.H[o] <= 0) continue; // ReLU (or dropped)
                float d = ws.dH[o] * ws.Mask[o];
                gB4[o] += d;
                int row = o * f;
                for (int i = 0; i < f; i++) { gW4[row + i] += d * ws.P3[i]; ws.dP3[i] += d * W4[row + i]; }
            }
            Unpool(ws.dP3, ws.I3, ws.dA3);
            ConvBack(ws.P2, C2, 7, 7, W3, C3, ws.A3, ws.dA3, g.G[4], g.G[5], ws.dP2);
            Unpool(ws.dP2, ws.I2, ws.dA2);
            ConvBack(ws.P1, C1, 14, 14, W2, C2, ws.A2, ws.dA2, g.G[2], g.G[3], ws.dP1);
            Unpool(ws.dP1, ws.I1, ws.dA1);
            ConvBack(ws.X, 1, 28, 28, W1, C1, ws.A1, ws.dA1, g.G[0], g.G[1], null);
            return loss;
        }

        // 3x3 convolution, padding 1, stride 1, fused ReLU.
        private static void Conv(float[] input, int cin, int h, int w, float[] W, float[] B, int cout, float[] output)
        {
            int plane = h * w;
            for (int co = 0; co < cout; co++)
            {
                int outBase = co * plane;
                float bias = B[co];
                for (int i = 0; i < plane; i++) output[outBase + i] = bias;
                for (int ci = 0; ci < cin; ci++)
                {
                    int inBase = ci * plane;
                    int wBase = (co * cin + ci) * 9;
                    for (int ky = 0; ky < 3; ky++)
                    {
                        for (int kx = 0; kx < 3; kx++)
                        {
                            float k = W[wBase + ky * 3 + kx];
                            int oy0 = Math.Max(0, 1 - ky), oy1 = Math.Min(h, h + 1 - ky);
                            int ox0 = Math.Max(0, 1 - kx), ox1 = Math.Min(w, w + 1 - kx);
                            for (int y = oy0; y < oy1; y++)
                            {
                                int o = outBase + y * w;
                                int iRow = inBase + (y + ky - 1) * w + kx - 1;
                                for (int x = ox0; x < ox1; x++) output[o + x] += k * input[iRow + x];
                            }
                        }
                    }
                }
                for (int i = 0; i < plane; i++) if (output[outBase + i] < 0) output[outBase + i] = 0;
            }
        }

        // dOut is the gradient w.r.t. the ReLU output; masked by output > 0 here.
        private static void ConvBack(float[] input, int cin, int h, int w, float[] W, int cout, float[] output, float[] dOut, float[] gW, float[] gB, float[] dIn)
        {
            int plane = h * w;
            if (dIn != null) Array.Clear(dIn, 0, cin * plane);
            for (int co = 0; co < cout; co++)
            {
                int outBase = co * plane;
                float gb = 0;
                for (int i = 0; i < plane; i++)
                {
                    if (output[outBase + i] <= 0) dOut[outBase + i] = 0;
                    gb += dOut[outBase + i];
                }
                gB[co] += gb;
                for (int ci = 0; ci < cin; ci++)
                {
                    int inBase = ci * plane;
                    int wBase = (co * cin + ci) * 9;
                    for (int ky = 0; ky < 3; ky++)
                        for (int kx = 0; kx < 3; kx++)
                        {
                            float k = W[wBase + ky * 3 + kx];
                            float gk = 0;
                            int oy0 = Math.Max(0, 1 - ky), oy1 = Math.Min(h, h + 1 - ky);
                            int ox0 = Math.Max(0, 1 - kx), ox1 = Math.Min(w, w + 1 - kx);
                            for (int y = oy0; y < oy1; y++)
                            {
                                int o = outBase + y * w;
                                int iRow = inBase + (y + ky - 1) * w + kx - 1;
                                if (dIn != null)
                                    for (int x = ox0; x < ox1; x++)
                                    {
                                        float d = dOut[o + x];
                                        gk += d * input[iRow + x];
                                        dIn[iRow + x] += d * k;
                                    }
                                else
                                    for (int x = ox0; x < ox1; x++) gk += dOut[o + x] * input[iRow + x];
                            }
                            gW[wBase + ky * 3 + kx] += gk;
                        }
                }
            }
        }

        // 2x2 max pool, stride 2 (floor), remembers the winning index.
        private static void Pool(float[] input, int c, int h, int w, float[] output, int[] index)
        {
            int oh = h / 2, ow = w / 2;
            for (int ch = 0; ch < c; ch++)
                for (int y = 0; y < oh; y++)
                    for (int x = 0; x < ow; x++)
                    {
                        int i0 = (ch * h + y * 2) * w + x * 2;
                        int best = i0;
                        float v = input[i0];
                        if (input[i0 + 1] > v) { v = input[i0 + 1]; best = i0 + 1; }
                        if (input[i0 + w] > v) { v = input[i0 + w]; best = i0 + w; }
                        if (input[i0 + w + 1] > v) { v = input[i0 + w + 1]; best = i0 + w + 1; }
                        int o = (ch * oh + y) * ow + x;
                        output[o] = v;
                        index[o] = best;
                    }
        }

        private static void Unpool(float[] dOut, int[] index, float[] dIn)
        {
            Array.Clear(dIn, 0, dIn.Length);
            for (int i = 0; i < dOut.Length; i++) dIn[index[i]] += dOut[i];
        }

        // ------------------------------------------------------------ persistence

        public void Save(string path)
        {
            using (var stream = File.Create(path))
            using (var w = new BinaryWriter(stream, Encoding.UTF8))
            {
                w.Write(Magic);
                w.Write(C1); w.Write(C2); w.Write(C3); w.Write(Hidden);
                w.Write(Classes.Length);
                foreach (var c in Classes) w.Write(c);
                foreach (var p in Params)
                {
                    w.Write(p.Length);
                    foreach (var v in p) w.Write(v);
                }
            }
        }

        public static SimpleCnn Load(string path)
        {
            using (var stream = File.OpenRead(path))
            using (var r = new BinaryReader(stream, Encoding.UTF8))
            {
                if (r.ReadString() != Magic) throw new InvalidDataException("Not a Knowledge Island CNN file: " + path);
                int c1 = r.ReadInt32(), c2 = r.ReadInt32(), c3 = r.ReadInt32(), hidden = r.ReadInt32();
                var classes = new string[r.ReadInt32()];
                for (int i = 0; i < classes.Length; i++) classes[i] = r.ReadString();
                var net = new SimpleCnn(classes, c1, c2, c3, hidden);
                foreach (var p in net.Params)
                {
                    int n = r.ReadInt32();
                    if (n != p.Length) throw new InvalidDataException("Parameter size mismatch in " + path);
                    for (int i = 0; i < n; i++) p[i] = r.ReadSingle();
                }
                return net;
            }
        }
    }

    // Adam with optional decoupled weight decay (AdamW) on weights only.
    public sealed class AdamOptimizer
    {
        private readonly float[][] m, v;
        private readonly bool[] decay;
        private int t;
        public float LearningRate = 1e-3f, Beta1 = .9f, Beta2 = .999f, Epsilon = 1e-8f, WeightDecay = 1e-4f;

        public AdamOptimizer(SimpleCnn net)
        {
            var p = net.Params;
            m = new float[p.Length][]; v = new float[p.Length][]; decay = new bool[p.Length];
            for (int i = 0; i < p.Length; i++) { m[i] = new float[p[i].Length]; v[i] = new float[p[i].Length]; decay[i] = i % 2 == 0; }
        }

        public void Step(SimpleCnn net, SimpleCnn.Gradients g, float scale)
        {
            t++;
            var p = net.Params;
            float c1 = 1 - (float)Math.Pow(Beta1, t), c2 = 1 - (float)Math.Pow(Beta2, t);
            for (int i = 0; i < p.Length; i++)
            {
                var w = p[i]; var gi = g.G[i]; var mi = m[i]; var vi = v[i];
                for (int j = 0; j < w.Length; j++)
                {
                    float grad = gi[j] * scale;
                    mi[j] = Beta1 * mi[j] + (1 - Beta1) * grad;
                    vi[j] = Beta2 * vi[j] + (1 - Beta2) * grad * grad;
                    float step = LearningRate * (mi[j] / c1) / ((float)Math.Sqrt(vi[j] / c2) + Epsilon);
                    if (decay[i]) step += LearningRate * WeightDecay * w[j];
                    w[j] -= step;
                }
            }
        }
    }
}
