using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace KnowledgeIsland
{
    // Coins that fly from where gold was earned to the gold counter, which then glows and bounces.
    // Coins are pooled (no allocation per reward); one instance per canvas.
    public sealed class CoinFx : MonoBehaviour
    {
        private sealed class Coin
        {
            public RectTransform rect;
            public Vector2 from, to, control;
            public float t, delay, duration;
        }

        private RectTransform layer;
        private readonly List<Coin> flying = new List<Coin>();
        private readonly Stack<RectTransform> pool = new Stack<RectTransform>();
        private readonly List<RectTransform> pulses = new List<RectTransform>();
        private readonly List<float> pulseTimes = new List<float>();
        public System.Action CoinArrived;   // sound hook (one call per coin)

        public static CoinFx Create(RectTransform canvas)
        {
            var layer = UiKit.Panel("Coin Fx Layer", canvas, Color.clear, Vector2.zero, Vector2.one);
            var fx = layer.gameObject.AddComponent<CoinFx>();
            fx.layer = layer;
            return fx;
        }

        // Keeps the coins above every panel that was opened after this layer was created.
        public void BringToFront() => layer.SetAsLastSibling();

        public void Fly(RectTransform from, RectTransform to, int amount)
        {
            if (to == null || !to.gameObject.activeInHierarchy) return;
            BringToFront();
            Vector2 a = from != null ? Local(from) : Vector2.zero, b = Local(to);
            int count = UiMotion.Reduced ? 1 : Mathf.Clamp(amount / 10 + 2, 3, 10);
            for (int i = 0; i < count; i++)
            {
                var rect = pool.Count > 0 ? pool.Pop() : MakeCoin();
                rect.gameObject.SetActive(true);
                rect.SetAsLastSibling();
                Vector2 spread = Random.insideUnitCircle * 40;
                var coin = new Coin
                {
                    rect = rect, from = a + spread, to = b,
                    control = Vector2.Lerp(a, b, .4f) + new Vector2(Random.Range(-140, 140), Random.Range(80, 200)),
                    delay = i * .06f, duration = UiMotion.Reduced ? .2f : Random.Range(.55f, .75f)
                };
                rect.anchoredPosition = coin.from;
                rect.localScale = Vector3.zero;
                flying.Add(coin);
            }
        }

        private RectTransform MakeCoin()
        {
            var rect = UiKit.Panel("Coin", layer, Color.white, new Vector2(.5f, .5f), new Vector2(.5f, .5f), ShopArt.Get("coin"));
            rect.sizeDelta = new Vector2(38, 38);
            rect.GetComponent<Image>().preserveAspect = true;
            return rect;
        }

        private Vector2 Local(RectTransform rect)
        {
            Vector3 world = rect.TransformPoint(rect.rect.center);
            return layer.InverseTransformPoint(world);
        }

        // Glow + bounce on the counter (also used when gold changes without coins).
        public void Pulse(RectTransform target)
        {
            if (target == null) return;
            int i = pulses.IndexOf(target);
            if (i >= 0) pulseTimes[i] = 0;
            else { pulses.Add(target); pulseTimes.Add(0); }
        }

        private void Update()
        {
            float dt = Time.unscaledDeltaTime;
            for (int i = flying.Count - 1; i >= 0; i--)
            {
                var c = flying[i];
                if (c.rect == null) { flying.RemoveAt(i); continue; }
                if (c.delay > 0) { c.delay -= dt; continue; }
                c.t += dt / c.duration;
                float p = Mathf.Clamp01(c.t);
                float e = p * p * (3 - 2 * p);
                Vector2 ab = Vector2.Lerp(c.from, c.control, e), bc = Vector2.Lerp(c.control, c.to, e);
                c.rect.anchoredPosition = Vector2.Lerp(ab, bc, e);
                c.rect.localScale = Vector3.one * (p < .15f ? p / .15f * 1.2f : Mathf.Lerp(1.2f, .7f, p));
                c.rect.localRotation = Quaternion.Euler(0, 0, p * 360);
                if (p >= 1)
                {
                    c.rect.gameObject.SetActive(false);
                    pool.Push(c.rect);
                    flying.RemoveAt(i);
                    CoinArrived?.Invoke();
                }
            }
            for (int i = pulses.Count - 1; i >= 0; i--)
            {
                var target = pulses[i];
                pulseTimes[i] += dt / .35f;
                float p = pulseTimes[i];
                if (target == null) { pulses.RemoveAt(i); pulseTimes.RemoveAt(i); continue; }
                target.localScale = Vector3.one * (1 + .16f * Mathf.Sin(Mathf.Clamp01(p) * Mathf.PI));
                if (p >= 1) { target.localScale = Vector3.one; pulses.RemoveAt(i); pulseTimes.RemoveAt(i); }
            }
        }
    }
}
