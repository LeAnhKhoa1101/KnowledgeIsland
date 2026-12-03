using UnityEngine;

namespace KnowledgeIsland
{
    // Small white sprites generated once at runtime and tinted by UI Images.
    // No downloaded art: every character and prop is built from these shapes.
    public static class Shapes
    {
        private static Sprite circle, rounded, triangle, heart, star, web, leaf;

        public static Sprite Circle => circle ? circle : circle = Make("Circle", 96, (x, y) => x * x + y * y <= 1);
        public static Sprite Triangle => triangle ? triangle : triangle = Make("Triangle", 96, (x, y) => y >= -1 && y <= 1 && Mathf.Abs(x) <= (1 - y) * .5f);
        public static Sprite Leaf => leaf ? leaf : leaf = Make("Leaf", 96, (x, y) => (x - .8f) * (x - .8f) + y * y <= 1.64f && (x + .8f) * (x + .8f) + y * y <= 1.64f);
        public static Sprite Heart => heart ? heart : heart = Make("Heart", 96, (x, y) =>
        {
            float hx = x * 1.25f, hy = y * 1.25f + .25f;
            float a = hx * hx + hy * hy - 1;
            return a * a * a - hx * hx * hy * hy * hy <= 0;
        });
        public static Sprite Star => star ? star : star = Make("Star", 96, InsideStar);
        public static Sprite Web => web ? web : web = MakeWeb();

        // Nine-sliced rounded rectangle for panels, cards and buttons.
        public static Sprite Rounded
        {
            get
            {
                if (rounded) return rounded;
                const int size = 64; const float radius = 20;
                var tex = NewTexture("Rounded", size);
                var pixels = new Color32[size * size];
                for (int y = 0; y < size; y++)
                    for (int x = 0; x < size; x++)
                    {
                        float dx = Mathf.Max(Mathf.Abs(x + .5f - size / 2f) - (size / 2f - radius), 0);
                        float dy = Mathf.Max(Mathf.Abs(y + .5f - size / 2f) - (size / 2f - radius), 0);
                        byte a = (byte)(255 * Mathf.Clamp01(radius - Mathf.Sqrt(dx * dx + dy * dy)));
                        pixels[y * size + x] = new Color32(255, 255, 255, a);
                    }
                tex.SetPixels32(pixels);
                tex.Apply(false, true);
                return rounded = Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(.5f, .5f), 100, 0, SpriteMeshType.FullRect, new Vector4(22, 22, 22, 22));
            }
        }

        private static bool InsideStar(float x, float y)
        {
            // Point-in-polygon test for a five-pointed star.
            var pts = new Vector2[10];
            for (int i = 0; i < 10; i++)
            {
                float angle = Mathf.PI / 2 + i * Mathf.PI / 5;
                float r = i % 2 == 0 ? 1f : .45f;
                pts[i] = new Vector2(Mathf.Cos(angle) * r, Mathf.Sin(angle) * r - .05f);
            }
            bool inside = false;
            for (int i = 0, j = 9; i < 10; j = i++)
                if ((pts[i].y > y) != (pts[j].y > y) && x < (pts[j].x - pts[i].x) * (y - pts[i].y) / (pts[j].y - pts[i].y) + pts[i].x)
                    inside = !inside;
            return inside;
        }

        private static Texture2D NewTexture(string name, int size)
        {
            return new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                name = "Knowledge Island " + name,
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear,
                hideFlags = HideFlags.DontSave
            };
        }

        // Supersampled (4x4) inside test in the -1..1 square gives smooth edges.
        private static Sprite Make(string name, int size, System.Func<float, float, bool> inside)
        {
            var tex = NewTexture(name, size);
            var pixels = new Color32[size * size];
            for (int py = 0; py < size; py++)
                for (int px = 0; px < size; px++)
                {
                    int hits = 0;
                    for (int sy = 0; sy < 4; sy++)
                        for (int sx = 0; sx < 4; sx++)
                        {
                            float x = (px + (sx + .5f) / 4f) / size * 2 - 1;
                            float y = (py + (sy + .5f) / 4f) / size * 2 - 1;
                            if (inside(x * 1.02f, y * 1.02f)) hits++;
                        }
                    pixels[py * size + px] = new Color32(255, 255, 255, (byte)(hits * 255 / 16));
                }
            tex.SetPixels32(pixels);
            tex.Apply(false, true);
            var sprite = Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(.5f, .5f), 100, 0, SpriteMeshType.FullRect);
            sprite.name = name;
            sprite.hideFlags = HideFlags.DontSave;
            return sprite;
        }

        private static Sprite MakeWeb()
        {
            return Make("Web", 128, (x, y) =>
            {
                float r = Mathf.Sqrt(x * x + y * y);
                if (r > 1) return false;
                float angle = Mathf.Atan2(y, x);
                float spoke = Mathf.Abs(Mathf.Sin(angle * 4)) * r;
                if (spoke < .035f) return true;
                for (int ring = 1; ring <= 4; ring++)
                    if (Mathf.Abs(r - ring * .24f) < .022f) return true;
                return false;
            });
        }
    }
}
