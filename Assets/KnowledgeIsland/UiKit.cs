using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;

namespace KnowledgeIsland
{
    // Jungle GUI sprites (Resources/JungleUI, imported by Editor/JungleUIImporter) and the shared
    // runtime UI factory used by the island screen and the museum. Art: see Docs/Asset-credits.md.
    public static class Jungle
    {
        private static readonly Dictionary<string, Sprite> cache = new Dictionary<string, Sprite>();

        public static Sprite Get(string name)
        {
            if (cache.TryGetValue(name, out var sprite) && sprite != null) return sprite;
            sprite = Resources.Load<Sprite>("JungleUI/" + name);
            if (sprite == null) Debug.LogWarning("Missing Jungle UI sprite: " + name);
            cache[name] = sprite;
            return sprite;
        }
    }

    public enum ButtonStyle { Green, Orange, Blue, Gray, Red }

    public static class UiKit
    {
        public static readonly Color32 Ink = new Color32(70, 44, 22, 255);        // text on paper
        public static readonly Color32 InkSoft = new Color32(104, 74, 46, 255);
        public static readonly Color32 Title = new Color32(38, 92, 30, 255);
        public static readonly Color32 Outline = new Color32(28, 58, 18, 230);

        private static Font font, bold;
        public static Font Font => font != null ? font : font = LoadFont("Fonts/BeVietnamPro-Medium");
        public static Font Bold => bold != null ? bold : bold = LoadFont("Fonts/BeVietnamPro-Bold");

        private static Font LoadFont(string path)
        {
            var f = Resources.Load<Font>(path);
            return f != null ? f : Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        }

        public static void SetAnchors(RectTransform rect, Vector2 min, Vector2 max)
        {
            rect.anchorMin = min;
            rect.anchorMax = max;
            rect.offsetMin = rect.offsetMax = Vector2.zero;
        }

        public static RectTransform Panel(string name, Transform parent, Color color, Vector2 min, Vector2 max, Sprite sprite = null, float ppu = 1)
        {
            var obj = new GameObject(name, typeof(RectTransform), typeof(Image));
            obj.transform.SetParent(parent, false);
            var rect = (RectTransform)obj.transform;
            SetAnchors(rect, min, max);
            var image = obj.GetComponent<Image>();
            image.color = color;
            image.raycastTarget = false;
            if (sprite != null)
            {
                image.sprite = sprite;
                image.type = sprite.border.sqrMagnitude > 0 ? Image.Type.Sliced : Image.Type.Simple;
                image.pixelsPerUnitMultiplier = ppu;
            }
            return rect;
        }

        // A Jungle image that keeps its aspect ratio inside the given anchors.
        public static Image Picture(string name, string sprite, Transform parent, Vector2 min, Vector2 max)
        {
            var image = Panel(name, parent, Color.white, min, max, Jungle.Get(sprite)).GetComponent<Image>();
            image.type = Image.Type.Simple;
            image.preserveAspect = true;
            return image;
        }

        public static Text Label(string value, Transform parent, int size, Vector2 min, Vector2 max, bool isBold = false, Color? color = null, TextAnchor align = TextAnchor.MiddleLeft)
        {
            var obj = new GameObject("Text", typeof(RectTransform), typeof(Text));
            obj.transform.SetParent(parent, false);
            SetAnchors((RectTransform)obj.transform, min, max);
            var text = obj.GetComponent<Text>();
            text.font = isBold ? Bold : Font;
            text.text = value;
            text.fontSize = size;
            text.color = color ?? Ink;
            text.alignment = align;
            text.resizeTextForBestFit = true;
            text.resizeTextMinSize = 12;
            text.resizeTextMaxSize = size;
            text.raycastTarget = false;
            return text;
        }

        public static Outline AddOutline(Graphic g, Color? color = null, float distance = 2)
        {
            var o = g.gameObject.AddComponent<Outline>();
            o.effectColor = color ?? Outline;
            o.effectDistance = new Vector2(distance, -distance);
            return o;
        }

        public static string StyleSprite(ButtonStyle style)
        {
            switch (style)
            {
                case ButtonStyle.Orange: return "btn_orange";
                case ButtonStyle.Blue: return "btn_blue";
                case ButtonStyle.Gray: return "btn_gray";
                case ButtonStyle.Red: return "btn_red";
                default: return "btn_green";
            }
        }

        // Rounded jungle "pill" button with a white outlined label and press feedback.
        public static Button TextButton(string title, Transform parent, Vector2 min, Vector2 max, UnityAction action, ButtonStyle style = ButtonStyle.Green, int fontSize = 26)
        {
            var rect = Panel(title, parent, Color.white, min, max, Jungle.Get(StyleSprite(style)), 2.1f);
            var image = rect.GetComponent<Image>();
            image.raycastTarget = true;
            var button = rect.gameObject.AddComponent<Button>();
            button.targetGraphic = image;
            var colors = button.colors;
            colors.highlightedColor = new Color(1, 1, 1, 1);
            colors.pressedColor = new Color(.86f, .86f, .86f, 1);
            colors.disabledColor = new Color(.55f, .55f, .55f, .8f);
            button.colors = colors;
            if (action != null) button.onClick.AddListener(action);
            var label = Label(title, rect, fontSize, new Vector2(.08f, .14f), new Vector2(.92f, .9f), true, Color.white, TextAnchor.MiddleCenter);
            AddOutline(label, new Color(0, 0, 0, .45f), 1.6f);
            rect.gameObject.AddComponent<ButtonFeedback>();
            return button;
        }

        // Square icon button (pause, sound, help...). Optional caption under the icon.
        public static Button IconButton(string icon, Transform parent, Vector2 min, Vector2 max, UnityAction action, string caption = null)
        {
            var rect = Panel("Icon " + icon, parent, Color.clear, min, max);
            var image = Picture("Icon", icon, rect, Vector2.zero, Vector2.one);
            image.raycastTarget = true;
            var button = rect.gameObject.AddComponent<Button>();
            button.targetGraphic = image;
            var colors = button.colors;
            colors.pressedColor = new Color(.85f, .85f, .85f, 1);
            colors.disabledColor = new Color(.6f, .6f, .6f, .7f);
            button.colors = colors;
            if (action != null) button.onClick.AddListener(action);
            if (!string.IsNullOrEmpty(caption))
            {
                var label = Label(caption, rect, 18, new Vector2(-.4f, -.42f), new Vector2(1.4f, -.02f), true, Color.white, TextAnchor.UpperCenter);
                AddOutline(label, new Color(0, 0, 0, .6f), 1.5f);
            }
            rect.gameObject.AddComponent<ButtonFeedback>();
            return button;
        }

        public static void SetIcon(Button button, string icon) => button.targetGraphic.GetComponent<Image>().sprite = Jungle.Get(icon);
        public static void SetText(Button button, string text) => button.GetComponentInChildren<Text>().text = text;

        public static void SetStyle(Button button, ButtonStyle style)
        {
            var image = button.targetGraphic as Image;
            if (image != null) image.sprite = Jungle.Get(StyleSprite(style));
        }

        // Wooden board + paper sheet + leaf banner with the title. Returns the paper area for content.
        public static RectTransform Card(string name, Transform parent, Vector2 min, Vector2 max, string title, out Text titleLabel, bool tall = false)
        {
            var frame = Panel(name, parent, Color.white, min, max, Jungle.Get(tall ? "panel_wood_tall" : "panel_wood"), tall ? 2.6f : 2.2f);
            var paper = Panel("Paper", frame, Color.white, new Vector2(.045f, .05f), new Vector2(.955f, .84f), Jungle.Get(tall ? "paper_square" : "paper"), tall ? 2.6f : 2.1f);
            var leaf = Picture("Title Leaf", "header_leaf", frame, new Vector2(.12f, .76f), new Vector2(.88f, 1.13f));
            titleLabel = Label(title, leaf.transform, 40, new Vector2(.14f, .22f), new Vector2(.86f, .8f), true, Color.white, TextAnchor.MiddleCenter);
            AddOutline(titleLabel, new Color32(22, 60, 12, 255), 2.5f);
            titleLabel.gameObject.AddComponent<Shadow>().effectDistance = new Vector2(0, -4);
            frame.gameObject.AddComponent<PanelAppear>();
            return paper;
        }

        public static RectTransform Overlay(string name, Transform canvas, float alpha = .72f)
        {
            var overlay = Panel(name, canvas, new Color(0, .05f, .02f, alpha), Vector2.zero, Vector2.one);
            overlay.GetComponent<Image>().raycastTarget = true;
            var safe = Panel(name + " Safe Area", overlay, Color.clear, Vector2.zero, Vector2.one);
            safe.gameObject.AddComponent<ScreenSafeArea>();
            return safe;
        }

        // Fill bar with a jungle track (timer, boss HP, XP). Set fraction via SetBar.
        public static RectTransform Bar(string name, Transform parent, Vector2 min, Vector2 max, string fill, out RectTransform fillRect)
        {
            var track = Panel(name, parent, Color.white, min, max, Jungle.Get("bar_track"), 2.4f);
            var area = Panel("Fill Area", track, Color.clear, new Vector2(.015f, .2f), new Vector2(.985f, .8f));
            fillRect = Panel("Fill", area, Color.white, Vector2.zero, Vector2.one, Jungle.Get(fill), 2.4f);
            return track;
        }

        public static void SetBar(RectTransform fill, float fraction)
        {
            fraction = Mathf.Clamp01(fraction);
            fill.anchorMax = new Vector2(Mathf.Max(.0001f, fraction), 1);
            fill.gameObject.SetActive(fraction > .001f);
        }

        public static InputField Input(Transform parent, Vector2 min, Vector2 max, string placeholder, bool password = false, int limit = 64)
        {
            var rect = Panel("Input " + placeholder, parent, Color.white, min, max, Jungle.Get("tile"), 3.2f);
            var image = rect.GetComponent<Image>();
            image.raycastTarget = true;
            var text = Label("", rect, 24, new Vector2(.05f, .1f), new Vector2(.95f, .9f), false, Ink);
            text.supportRichText = false;
            text.resizeTextForBestFit = false;
            var hint = Label(placeholder, rect, 22, new Vector2(.05f, .1f), new Vector2(.95f, .9f), false, new Color32(150, 128, 104, 255));
            hint.fontStyle = FontStyle.Italic;
            hint.resizeTextForBestFit = false;
            var field = rect.gameObject.AddComponent<InputField>();
            field.targetGraphic = image;
            field.textComponent = text;
            field.placeholder = hint;
            field.characterLimit = limit;
            field.contentType = password ? InputField.ContentType.Password : InputField.ContentType.Standard;
            return field;
        }
    }
}
