using System;
using System.Collections.Generic;

namespace KnowledgeIsland.Shared
{
    // One pen stroke: points in drawing coordinates, y grows DOWNWARDS (top-left origin),
    // the same convention as the Quick, Draw! dataset. The game flips Unity's y before sending.
    public sealed class Stroke
    {
        public float[] X;
        public float[] Y;
        public Stroke(float[] x, float[] y) { X = x; Y = y; }
        public int Count => Math.Min(X?.Length ?? 0, Y?.Length ?? 0);
    }

    // Optional random distortion used only while training (never at inference time).
    public sealed class RasterAugment
    {
        public float Rotation;      // radians
        public float Scale = 1;     // multiplies the normalized size
        public float ShiftX, ShiftY; // fraction of the canvas
        public float StrokeWidth = DrawingRaster.StrokeWidth;
        public float Stretch = 1;   // x-only scale (aspect jitter)
    }

    public enum RasterStatus { Ok, Empty, TooSmall }

    // THE preprocessing used by both the trainer and the recognition service. Keeping it in one
    // file guarantees that what the model saw while training is what it sees from the game.
    //   1. bounding box of all points, centred, longest side scaled to (1 - 2*Padding) of the canvas
    //   2. strokes drawn as anti-aliased lines on a 112x112 canvas (4x supersampling)
    //   3. 4x4 box average -> 28x28 floats in [0,1], ink = 1, background = 0
    public static class DrawingRaster
    {
        public const int Size = 28;
        public const int Super = 4;
        public const int Big = Size * Super;
        public const float Padding = .12f;
        public const float StrokeWidth = .06f;     // fraction of the canvas width
        public const float MinRelativeExtent = .04f; // vs the game canvas size, when known
        public const int MinPoints = 2;

        public static float[] Rasterize(IList<Stroke> strokes, out RasterStatus status, float canvasSize = 0, RasterAugment augment = null)
        {
            status = RasterStatus.Empty;
            if (strokes == null) return null;
            int points = 0;
            float minX = float.MaxValue, minY = float.MaxValue, maxX = float.MinValue, maxY = float.MinValue;
            foreach (var s in strokes)
            {
                if (s == null) continue;
                for (int i = 0; i < s.Count; i++)
                {
                    float x = s.X[i], y = s.Y[i];
                    if (float.IsNaN(x) || float.IsNaN(y) || float.IsInfinity(x) || float.IsInfinity(y)) continue;
                    points++;
                    if (x < minX) minX = x; if (x > maxX) maxX = x;
                    if (y < minY) minY = y; if (y > maxY) maxY = y;
                }
            }
            if (points < MinPoints) return null;
            float extent = Math.Max(maxX - minX, maxY - minY);
            if (extent <= 1e-5f || (canvasSize > 0 && extent < canvasSize * MinRelativeExtent))
            {
                status = RasterStatus.TooSmall;
                return null;
            }

            float cx = (minX + maxX) * .5f, cy = (minY + maxY) * .5f;
            float scale = (1 - 2 * Padding) / extent;
            float rot = 0, extraScale = 1, shiftX = 0, shiftY = 0, stretch = 1, width = StrokeWidth;
            if (augment != null)
            {
                rot = augment.Rotation; extraScale = augment.Scale; shiftX = augment.ShiftX; shiftY = augment.ShiftY;
                stretch = augment.Stretch; width = augment.StrokeWidth;
            }
            float cos = (float)Math.Cos(rot), sin = (float)Math.Sin(rot);

            var big = new float[Big * Big];
            float radius = width * Big * .5f;
            foreach (var s in strokes)
            {
                if (s == null || s.Count == 0) continue;
                float px = 0, py = 0;
                for (int i = 0; i < s.Count; i++)
                {
                    float ux = (s.X[i] - cx) * scale * extraScale * stretch;
                    float uy = (s.Y[i] - cy) * scale * extraScale;
                    float rx = ux * cos - uy * sin, ry = ux * sin + uy * cos;
                    float bx = (rx + .5f + shiftX) * Big, by = (ry + .5f + shiftY) * Big;
                    if (i == 0) DrawSegment(big, bx, by, bx, by, radius);
                    else DrawSegment(big, px, py, bx, by, radius);
                    px = bx; py = by;
                }
            }

            var result = new float[Size * Size];
            const float norm = 1f / (Super * Super);
            for (int y = 0; y < Size; y++)
                for (int x = 0; x < Size; x++)
                {
                    float sum = 0;
                    for (int sy = 0; sy < Super; sy++)
                    {
                        int row = (y * Super + sy) * Big + x * Super;
                        for (int sx = 0; sx < Super; sx++) sum += big[row + sx];
                    }
                    result[y * Size + x] = sum * norm;
                }
            status = RasterStatus.Ok;
            return result;
        }

        // Anti-aliased capsule: coverage = clamp(radius + .5 - distance, 0, 1), combined with max.
        private static void DrawSegment(float[] img, float x0, float y0, float x1, float y1, float r)
        {
            int minX = Math.Max(0, (int)Math.Floor(Math.Min(x0, x1) - r - 1));
            int maxX = Math.Min(Big - 1, (int)Math.Ceiling(Math.Max(x0, x1) + r + 1));
            int minY = Math.Max(0, (int)Math.Floor(Math.Min(y0, y1) - r - 1));
            int maxY = Math.Min(Big - 1, (int)Math.Ceiling(Math.Max(y0, y1) + r + 1));
            float dx = x1 - x0, dy = y1 - y0;
            float len2 = dx * dx + dy * dy;
            for (int y = minY; y <= maxY; y++)
            {
                float py = y + .5f;
                for (int x = minX; x <= maxX; x++)
                {
                    float px = x + .5f;
                    float t = len2 > 0 ? ((px - x0) * dx + (py - y0) * dy) / len2 : 0;
                    if (t < 0) t = 0; else if (t > 1) t = 1;
                    float ex = px - (x0 + t * dx), ey = py - (y0 + t * dy);
                    float d = (float)Math.Sqrt(ex * ex + ey * ey);
                    float c = r + .5f - d;
                    if (c <= 0) continue;
                    if (c > 1) c = 1;
                    int i = y * Big + x;
                    if (c > img[i]) img[i] = c;
                }
            }
        }

        // Coarse fingerprint of a 28x28 raster (used to drop near-identical drawings across splits).
        public static ulong Fingerprint(float[] raster)
        {
            ulong h = 1469598103934665603UL;
            for (int i = 0; i < raster.Length; i++)
            {
                byte q = (byte)(raster[i] * 7.99f);
                h ^= q;
                h *= 1099511628211UL;
            }
            return h;
        }
    }
}
