using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace KnowledgeIsland
{
    // Finger/mouse drawing surface. Keeps the strokes (board pixels, y pointing down, like the
    // training data) only in memory: they are sent once for recognition and never written to disk.
    public sealed class DrawingBoard : MonoBehaviour, IPointerDownHandler, IDragHandler, IPointerUpHandler
    {
        public const int Size = 256;
        private const float MinStep = 2.5f;
        private const int Brush = 4;
        private const int MaxPoints = 4000;   // the server refuses huge payloads anyway

        public event Action Changed;
        private readonly List<List<Vector2>> strokes = new List<List<Vector2>>();
        private List<Vector2> current;
        private Texture2D texture;
        private Color32[] pixels;
        private RectTransform rect;
        private int points;
        public bool Locked;

        public int StrokeCount => strokes.Count;
        public bool IsEmpty => strokes.Count == 0;

        public static DrawingBoard Create(Transform parent, Vector2 min, Vector2 max)
        {
            var go = new GameObject("Drawing Board", typeof(RectTransform), typeof(RawImage));
            var r = (RectTransform)go.transform;
            r.SetParent(parent, false);
            UiKit.SetAnchors(r, min, max);
            var board = go.AddComponent<DrawingBoard>();
            board.rect = r;
            board.texture = new Texture2D(Size, Size, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear, name = "Sketch (memory only)" };
            board.pixels = new Color32[Size * Size];
            go.GetComponent<RawImage>().texture = board.texture;
            board.Clear();
            return board;
        }

        private void OnDestroy()
        {
            if (texture != null) Destroy(texture);
            strokes.Clear();
        }

        public void Clear()
        {
            strokes.Clear();
            current = null;
            points = 0;
            Redraw();
            Changed?.Invoke();
        }

        public void Undo()
        {
            if (strokes.Count == 0) return;
            points -= strokes[strokes.Count - 1].Count;
            strokes.RemoveAt(strokes.Count - 1);
            Redraw();
            Changed?.Invoke();
        }

        public RecognizeRequest ToRequest()
        {
            var request = new RecognizeRequest { canvasSize = Size };
            foreach (var s in strokes)
            {
                var dto = new StrokeDto { x = new float[s.Count], y = new float[s.Count] };
                for (int i = 0; i < s.Count; i++) { dto.x[i] = Mathf.Round(s[i].x * 10) / 10; dto.y[i] = Mathf.Round(s[i].y * 10) / 10; }
                request.strokes.Add(dto);
            }
            return request;
        }

        // Is the drawing big enough to mean something? (the server checks too)
        public bool TooSmall()
        {
            if (strokes.Count == 0) return true;
            float minX = float.MaxValue, minY = float.MaxValue, maxX = float.MinValue, maxY = float.MinValue;
            foreach (var s in strokes) foreach (var p in s)
            {
                minX = Mathf.Min(minX, p.x); maxX = Mathf.Max(maxX, p.x);
                minY = Mathf.Min(minY, p.y); maxY = Mathf.Max(maxY, p.y);
            }
            return Mathf.Max(maxX - minX, maxY - minY) < Size * .08f;
        }

        // ------------------------------------------------------------ input

        private bool ToBoard(PointerEventData e, out Vector2 p)
        {
            p = default;
            if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(rect, e.position, e.pressEventCamera, out var local)) return false;
            var r = rect.rect;
            float u = (local.x - r.xMin) / r.width, v = (local.y - r.yMin) / r.height;
            if (u < 0 || u > 1 || v < 0 || v > 1) return false;
            p = new Vector2(u * Size, (1 - v) * Size);   // y down
            return true;
        }

        public void OnPointerDown(PointerEventData e)
        {
            if (Locked || points >= MaxPoints || !ToBoard(e, out var p)) return;
            current = new List<Vector2> { p };
            strokes.Add(current);
            points++;
            Stamp(p);
            texture.SetPixels32(pixels);
            texture.Apply(false);
        }

        public void OnDrag(PointerEventData e)
        {
            if (current == null || Locked || points >= MaxPoints) return;
            if (!ToBoard(e, out var p)) return;
            var last = current[current.Count - 1];
            if ((p - last).sqrMagnitude < MinStep * MinStep) return;
            Line(last, p);
            current.Add(p);
            points++;
            texture.SetPixels32(pixels);
            texture.Apply(false);
        }

        public void OnPointerUp(PointerEventData e)
        {
            if (current == null) return;
            current = null;
            Changed?.Invoke();
        }

        // ------------------------------------------------------------ painting

        private static readonly Color32 Paper = new Color32(252, 248, 236, 255);
        private static readonly Color32 Ink = new Color32(40, 32, 26, 255);

        private void Redraw()
        {
            for (int i = 0; i < pixels.Length; i++) pixels[i] = Paper;
            foreach (var s in strokes)
            {
                Stamp(s[0]);
                for (int i = 1; i < s.Count; i++) Line(s[i - 1], s[i]);
            }
            texture.SetPixels32(pixels);
            texture.Apply(false);
        }

        private void Line(Vector2 a, Vector2 b)
        {
            int steps = Mathf.CeilToInt(Vector2.Distance(a, b) / 1.5f);
            for (int i = 1; i <= steps; i++) Stamp(Vector2.Lerp(a, b, i / (float)steps));
        }

        private void Stamp(Vector2 p)
        {
            int cx = Mathf.RoundToInt(p.x), cy = Size - 1 - Mathf.RoundToInt(p.y);   // texture rows go up
            for (int y = -Brush; y <= Brush; y++)
                for (int x = -Brush; x <= Brush; x++)
                {
                    if (x * x + y * y > Brush * Brush) continue;
                    int px = cx + x, py = cy + y;
                    if (px < 0 || py < 0 || px >= Size || py >= Size) continue;
                    pixels[py * Size + px] = Ink;
                }
        }
    }
}

namespace KnowledgeIsland
{
    // Keeps a RectTransform square and centred inside its parent (the drawing board must not stretch).
    public sealed class SquareFit : MonoBehaviour
    {
        private void LateUpdate()
        {
            var rect = (RectTransform)transform;
            var parent = rect.parent as RectTransform;
            if (parent == null) return;
            float side = Mathf.Min(parent.rect.width, parent.rect.height);
            rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(.5f, .5f);
            rect.anchoredPosition = Vector2.zero;
            if (Mathf.Abs(rect.sizeDelta.x - side) > .5f || Mathf.Abs(rect.sizeDelta.y - side) > .5f) rect.sizeDelta = new Vector2(side, side);
        }
    }
}
