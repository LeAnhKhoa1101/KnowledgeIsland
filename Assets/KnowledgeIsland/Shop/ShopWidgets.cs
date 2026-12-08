using System.Collections;
using UnityEngine;
using UnityEngine.UI;

namespace KnowledgeIsland
{
    // Small reusable pieces of the shop look: gold counter, fancy buttons, price chips, the shopkeeper.
    public static class ShopWidgets
    {
        public static readonly Color32 GoldText = new Color32(255, 222, 96, 255);
        public static readonly Color32 Warm = new Color32(255, 236, 190, 255);

        // Jungle pill button with a golden outlined label and a soft drop shadow.
        public static Button FancyButton(string title, Transform parent, Vector2 min, Vector2 max, UnityEngine.Events.UnityAction action, ButtonStyle style = ButtonStyle.Green, int size = 24)
        {
            var button = UiKit.TextButton(title, parent, min, max, action, style, size);
            var shadow = button.gameObject.AddComponent<Shadow>();
            shadow.effectColor = new Color(0, 0, 0, .35f);
            shadow.effectDistance = new Vector2(0, -5);
            return button;
        }

        // "◉ 450" chip: coin icon + amount.
        public static Text PriceChip(Transform parent, Vector2 min, Vector2 max, int price, int fontSize = 20)
        {
            var chip = UiKit.Panel("Price Chip", parent, Color.white, min, max, Jungle.Get("plate_brown"), 1.6f);
            var coin = UiKit.Panel("Coin", chip, Color.white, new Vector2(.03f, .08f), new Vector2(.3f, .92f), ShopArt.Get("coin"));
            coin.GetComponent<Image>().preserveAspect = true;
            var label = UiKit.Label(CurrencyManager.Format(price), chip, fontSize, new Vector2(.3f, .05f), new Vector2(.96f, .95f), true, GoldText, TextAnchor.MiddleCenter);
            UiKit.AddOutline(label, new Color(0, 0, 0, .55f), 1.5f);
            return label;
        }

        public static Image Icon(string name, Transform parent, Vector2 min, Vector2 max)
        {
            var image = UiKit.Panel("Icon " + name, parent, Color.white, min, max, ShopArt.Get(name)).GetComponent<Image>();
            image.type = Image.Type.Simple;
            image.preserveAspect = true;
            return image;
        }

        public static Image Glow(Transform parent, Color color, Vector2 min, Vector2 max)
        {
            var image = UiKit.Panel("Glow", parent, color, min, max, ShopArt.Get("glow")).GetComponent<Image>();
            image.type = Image.Type.Simple;
            return image;
        }
    }

    // Gold counter (coin + amount) that follows the wallet and counts up/down smoothly.
    public sealed class GoldCounter : MonoBehaviour
    {
        private Text label;
        private long shown = -1;
        private float display;
        public RectTransform Target => (RectTransform)transform;

        public static GoldCounter Create(Transform parent, Vector2 min, Vector2 max, int fontSize = 24)
        {
            var plate = UiKit.Panel("Gold Counter", parent, Color.white, min, max, Jungle.Get("plate_brown"), 1.3f);
            var glow = ShopWidgets.Glow(plate, new Color(1, .85f, .3f, .0f), new Vector2(-.15f, -.5f), new Vector2(.45f, 1.5f));
            glow.name = "Counter Glow";
            var coin = UiKit.Panel("Coin", plate, Color.white, new Vector2(-.06f, -.12f), new Vector2(.3f, 1.12f), ShopArt.Get("coin"));
            coin.GetComponent<Image>().preserveAspect = true;
            Ambient.Add(coin, Ambient.Mode.Sway, 6, 1.6f);
            var counter = plate.gameObject.AddComponent<GoldCounter>();
            counter.label = UiKit.Label("0", plate, fontSize, new Vector2(.3f, .06f), new Vector2(.95f, .94f), true, ShopWidgets.GoldText, TextAnchor.MiddleCenter);
            UiKit.AddOutline(counter.label, new Color(0, 0, 0, .6f), 1.8f);
            counter.glow = glow;
            counter.label.text = CurrencyManager.Format(CurrencyManager.Gold);
            return counter;
        }

        private Image glow;
        private float glowTime = 1;

        private void OnEnable()
        {
            CurrencyManager.GoldChanged += OnGold;
            SaveData.Changed += OnSave;
            shown = CurrencyManager.Gold;
            display = shown;
            if (label != null) label.text = CurrencyManager.Format(shown);
        }

        private void OnDisable()
        {
            CurrencyManager.GoldChanged -= OnGold;
            SaveData.Changed -= OnSave;
        }

        private void OnSave() => OnGold(CurrencyManager.Gold);

        private void OnGold(long gold)
        {
            if (gold == shown) return;
            if (gold > shown) glowTime = 0;
            shown = gold;
        }

        private void Update()
        {
            if (Mathf.Abs(display - shown) > .5f)
            {
                float speed = Mathf.Max(60, Mathf.Abs(shown - display) * 3);
                display = Mathf.MoveTowards(display, shown, speed * Time.unscaledDeltaTime);
                if (UiMotion.Reduced) display = shown;
                label.text = CurrencyManager.Format((long)Mathf.Round(display));
            }
            if (glowTime < 1)
            {
                glowTime += Time.unscaledDeltaTime / .8f;
                var c = glow.color;
                c.a = UiMotion.Reduced ? 0 : Mathf.Sin(Mathf.Clamp01(glowTime) * Mathf.PI) * .9f;
                glow.color = c;
            }
        }
    }

    // The shopkeeper: Bác Cú (a wise owl). Idle bob, blinking, greeting wave, happy hop, sad tilt.
    public sealed class ShopKeeper : MonoBehaviour
    {
        private RectTransform body, wingRight, wingLeft, head;
        private Coroutine acting;

        public static ShopKeeper Build(Transform parent, Vector2 anchor, float scale)
        {
            var root = UiKit.Panel("Shopkeeper Owl", parent, Color.clear, anchor, anchor);
            root.sizeDelta = new Vector2(200, 240);
            root.pivot = new Vector2(.5f, 0);
            root.localScale = Vector3.one * scale;
            var k = root.gameObject.AddComponent<ShopKeeper>();
            Color32 brown = new Color32(150, 98, 58, 255), dark = new Color32(104, 64, 36, 255), belly = new Color32(246, 222, 176, 255);
            k.body = P("Body", root, Color.clear, null, new Vector2(0, 0), new Vector2(200, 240));
            k.wingLeft = P("Wing Left", k.body, dark, Shapes.Leaf, new Vector2(-70, 70), new Vector2(46, 110), 18);
            k.wingLeft.pivot = new Vector2(.5f, .9f);
            k.wingRight = P("Wing Right", k.body, dark, Shapes.Leaf, new Vector2(70, 70), new Vector2(46, 110), -18);
            k.wingRight.pivot = new Vector2(.5f, .9f);
            P("Torso", k.body, brown, Shapes.Circle, new Vector2(0, 0), new Vector2(160, 170));
            P("Belly", k.body, belly, Shapes.Circle, new Vector2(0, -12), new Vector2(110, 120));
            for (int i = 0; i < 3; i++) P("Belly Mark", k.body, new Color32(220, 186, 140, 255), Shapes.Leaf, new Vector2(-24 + i * 24, -6 - (i % 2) * 18), new Vector2(10, 18), 90);
            P("Apron", k.body, new Color32(70, 130, 80, 255), Shapes.Rounded, new Vector2(0, -50), new Vector2(104, 50));
            P("Apron Pocket", k.body, new Color32(90, 160, 100, 255), Shapes.Rounded, new Vector2(0, -50), new Vector2(40, 24));
            P("Apron Coin", k.body, Color.white, ShopArt.Get("coin"), new Vector2(0, -50), new Vector2(20, 20));
            P("Foot", k.body, new Color32(240, 160, 60, 255), Shapes.Rounded, new Vector2(-28, -86), new Vector2(34, 14));
            P("Foot", k.body, new Color32(240, 160, 60, 255), Shapes.Rounded, new Vector2(28, -86), new Vector2(34, 14));
            k.head = P("Head", k.body, Color.clear, null, new Vector2(0, 92), new Vector2(150, 120));
            P("Ear Tuft", k.head, dark, Shapes.Triangle, new Vector2(-50, 50), new Vector2(34, 46), 24);
            P("Ear Tuft", k.head, dark, Shapes.Triangle, new Vector2(50, 50), new Vector2(34, 46), -24);
            P("Skull", k.head, brown, Shapes.Circle, new Vector2(0, 0), new Vector2(150, 118));
            P("Mask", k.head, belly, Shapes.Circle, new Vector2(-28, -2), new Vector2(66, 66));
            P("Mask", k.head, belly, Shapes.Circle, new Vector2(28, -2), new Vector2(66, 66));
            var eyes = P("Eyes", k.head, Color.clear, null, Vector2.zero, new Vector2(150, 118));
            foreach (var side in new[] { -1, 1 })
            {
                var eye = P(side < 0 ? "Left Eye" : "Right Eye", eyes, Color.white, Shapes.Circle, new Vector2(28 * side, 0), new Vector2(46, 46));
                P("Pupil", eye, new Color32(40, 28, 20, 255), Shapes.Circle, new Vector2(4, -2), new Vector2(24, 24));
                P("Sparkle", eye, Color.white, Shapes.Circle, new Vector2(10, 6), new Vector2(8, 8));
            }
            // round spectacles of a wise owl
            foreach (var side in new[] { -1, 1 })
            {
                var lens = P("Lens", k.head, new Color(1, 1, 1, .08f), Shapes.Circle, new Vector2(28 * side, 0), new Vector2(58, 58));
                var outline = lens.gameObject.AddComponent<Outline>();
                outline.effectColor = new Color32(200, 150, 50, 255);
                outline.effectDistance = new Vector2(3, -3);
            }
            P("Bridge", k.head, new Color32(200, 150, 50, 255), Shapes.Rounded, new Vector2(0, 4), new Vector2(14, 5));
            P("Beak", k.head, new Color32(246, 166, 50, 255), Shapes.Triangle, new Vector2(0, -32), new Vector2(26, 24), 180);
            // little merchant hat
            P("Hat Brim", k.head, new Color32(120, 60, 150, 255), Shapes.Rounded, new Vector2(0, 54), new Vector2(92, 14));
            P("Hat Top", k.head, new Color32(140, 74, 176, 255), Shapes.Rounded, new Vector2(0, 70), new Vector2(60, 32));
            P("Hat Band", k.head, new Color32(255, 214, 90, 255), Shapes.Rounded, new Vector2(0, 61), new Vector2(60, 8));
            Ambient.Add(k.body, Ambient.Mode.Bob, 4, 1.8f);
            Ambient.Add(k.wingLeft, Ambient.Mode.Sway, 4, 1.8f);
            eyes.gameObject.AddComponent<CharacterBlink>();
            return k;
        }

        private static RectTransform P(string name, Transform parent, Color color, Sprite sprite, Vector2 position, Vector2 size, float rotation = 0)
        {
            var rect = UiKit.Panel(name, parent, color, new Vector2(.5f, .5f), new Vector2(.5f, .5f), sprite);
            rect.sizeDelta = size;
            rect.anchoredPosition = position;
            rect.localRotation = Quaternion.Euler(0, 0, rotation);
            return rect;
        }

        public void Greet() => Act(Wave(3));
        public void Cheer() => Act(Hop());
        public void Sad() => Act(Tilt());

        private void Act(IEnumerator routine)
        {
            if (!isActiveAndEnabled) return;
            if (acting != null) StopCoroutine(acting);
            wingRight.localRotation = Quaternion.Euler(0, 0, -18);
            head.localRotation = Quaternion.identity;
            ((RectTransform)transform).anchoredPosition = Vector2.zero;
            acting = StartCoroutine(routine);
        }

        private IEnumerator Wave(int times)
        {
            if (UiMotion.Reduced) yield break;
            for (float t = 0; t < times * .5f; t += Time.unscaledDeltaTime)
            {
                wingRight.localRotation = Quaternion.Euler(0, 0, 110 + Mathf.Sin(t * Mathf.PI * 4) * 25);
                yield return null;
            }
            wingRight.localRotation = Quaternion.Euler(0, 0, -18);
        }

        private IEnumerator Hop()
        {
            if (UiMotion.Reduced) yield break;
            var rect = (RectTransform)transform;
            for (float t = 0; t < .8f; t += Time.unscaledDeltaTime)
            {
                rect.anchoredPosition = new Vector2(0, Mathf.Abs(Mathf.Sin(t / .8f * Mathf.PI * 2)) * 24);
                wingRight.localRotation = Quaternion.Euler(0, 0, 70 + Mathf.Sin(t * 30) * 20);
                yield return null;
            }
            rect.anchoredPosition = Vector2.zero;
            wingRight.localRotation = Quaternion.Euler(0, 0, -18);
        }

        private IEnumerator Tilt()
        {
            if (UiMotion.Reduced) yield break;
            for (float t = 0; t < 1f; t += Time.unscaledDeltaTime)
            {
                head.localRotation = Quaternion.Euler(0, 0, Mathf.Sin(Mathf.Clamp01(t / 1f) * Mathf.PI) * 14);
                yield return null;
            }
            head.localRotation = Quaternion.identity;
        }
    }
}
