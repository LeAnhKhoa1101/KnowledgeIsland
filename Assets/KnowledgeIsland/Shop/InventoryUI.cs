using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace KnowledgeIsland
{
    // "Túi đồ" tab: a grid of owned support items (icon, name, use, quantity, category, how to use) and
    // the owned outfits (with Trang bị / Đang sử dụng). Shows a friendly note when the bag is empty and
    // pops the slot of an item that was just received.
    public sealed class InventoryUI : MonoBehaviour
    {
        private sealed class Slot
        {
            public ItemData item;
            public RectTransform rect;
            public Text count, status;
        }

        private sealed class OutfitSlot
        {
            public SkinData skin;
            public RectTransform rect;
            public Button button;
            public Text label;
        }

        private readonly List<Slot> slots = new List<Slot>();
        private readonly List<OutfitSlot> outfits = new List<OutfitSlot>();
        private Text empty;
        private RectTransform itemArea;
        private string received;
        private Action<SkinData> equip;
        private Action<ItemData> info;

        public static string Category(ItemData item)
        {
            switch (item.kind)
            {
                case ItemKind.Clock:
                case ItemKind.Book: return "Hỗ trợ trả lời";
                case ItemKind.Shield:
                case ItemKind.Potion: return "Bảo vệ & hồi phục";
                case ItemKind.Crystal: return "Chiến đấu Boss";
                default: return "Phần thưởng";
            }
        }

        public void Build(RectTransform page, Action<SkinData> onEquip, Action<ItemData> onInfo)
        {
            equip = onEquip;
            info = onInfo;
            var itemsTitle = UiKit.Label("Vật phẩm hỗ trợ", page, 22, new Vector2(.02f, .9f), new Vector2(.6f, .99f), true, UiKit.Title);
            itemsTitle.alignment = TextAnchor.MiddleLeft;
            itemArea = UiKit.Panel("Bag Items", page, Color.clear, new Vector2(.01f, .4f), new Vector2(.99f, .9f));
            var items = ItemDatabase.Current.items;
            for (int i = 0; i < items.Count && i < 6; i++)
            {
                float x = i * (1f / 6) + .005f;
                slots.Add(BuildSlot(items[i], itemArea, new Vector2(x, 0), new Vector2(x + 1f / 6 - .01f, 1), i));
            }
            empty = UiKit.Label("Túi đồ còn trống.\nGhé tab \"Vật phẩm hỗ trợ\" để mua khiên, sách, bình hồi phục… nhé!", itemArea, 22, new Vector2(.05f, .1f), new Vector2(.95f, .9f), true, UiKit.InkSoft, TextAnchor.MiddleCenter);
            var outfitTitle = UiKit.Label("Trang phục đã có", page, 22, new Vector2(.02f, .31f), new Vector2(.6f, .39f), true, UiKit.Title);
            outfitTitle.alignment = TextAnchor.MiddleLeft;
            var skins = ItemDatabase.Current.skins;
            for (int i = 0; i < skins.Count && i < 6; i++)
            {
                outfits.Add(BuildOutfit(skins[i], page, new Vector2(0, .02f), new Vector2(.3f, .3f)));
            }
        }

        private Slot BuildSlot(ItemData item, RectTransform parent, Vector2 min, Vector2 max, int index)
        {
            var slot = new Slot { item = item };
            slot.rect = UiKit.Panel("Bag " + item.id, parent, Color.white, min, max, Jungle.Get("tile"), 3f);
            var image = slot.rect.GetComponent<Image>();
            image.raycastTarget = true;
            var button = slot.rect.gameObject.AddComponent<Button>();
            button.targetGraphic = image;
            button.onClick.AddListener(() => info?.Invoke(item));
            slot.rect.gameObject.AddComponent<ButtonFeedback>();
            var glow = ShopWidgets.Glow(slot.rect, new Color(item.glow.r, item.glow.g, item.glow.b, .45f), new Vector2(.05f, .42f), new Vector2(.95f, 1));
            Ambient.Add(glow, Ambient.Mode.Pulse, .06f, 2, index);
            var icon = UiKit.Panel("Icon", slot.rect, Color.white, new Vector2(.18f, .5f), new Vector2(.82f, .95f), ShopArt.Icon(item)).GetComponent<Image>();
            icon.preserveAspect = true;
            Ambient.Add(icon, Ambient.Mode.Bob, 3, 1.7f, index);
            UiKit.Label(item.displayName, slot.rect, 16, new Vector2(.04f, .38f), new Vector2(.96f, .5f), true, UiKit.Ink, TextAnchor.MiddleCenter);
            UiKit.Label(Category(item), slot.rect, 13, new Vector2(.04f, .29f), new Vector2(.96f, .38f), false, UiKit.InkSoft, TextAnchor.MiddleCenter);
            var badge = UiKit.Panel("Count", slot.rect, Color.white, new Vector2(.55f, .82f), new Vector2(1.02f, 1.02f), Jungle.Get("plate_brown"), 1.4f);
            slot.count = UiKit.Label("", badge, 18, new Vector2(.05f, .05f), new Vector2(.95f, .95f), true, ShopWidgets.GoldText, TextAnchor.MiddleCenter);
            var use = UiKit.TextButton("Dùng trong màn", slot.rect, new Vector2(.05f, .04f), new Vector2(.95f, .26f), () => info?.Invoke(item), ButtonStyle.Gray, 14);
            slot.status = use.GetComponentInChildren<Text>();
            return slot;
        }

        private OutfitSlot BuildOutfit(SkinData skin, RectTransform page, Vector2 min, Vector2 max)
        {
            var slot = new OutfitSlot { skin = skin };
            slot.rect = UiKit.Panel("Outfit " + skin.id, page, Color.white, min, max, Jungle.Get("tile"), 3f);
            var holder = UiKit.Panel("Holder", slot.rect, Color.clear, new Vector2(.17f, .5f), new Vector2(.17f, .5f));
            var mini = CharacterSkin.Build(holder, "Bag Explorer");
            mini.anchorMin = mini.anchorMax = new Vector2(.5f, .5f);
            mini.anchoredPosition = new Vector2(0, -30);
            mini.localScale = Vector3.one * .75f;
            CharacterSkin.Apply(mini, skin);
            UiKit.Label(skin.displayName, slot.rect, 17, new Vector2(.34f, .55f), new Vector2(.98f, .95f), true, UiKit.Ink, TextAnchor.MiddleCenter);
            slot.button = UiKit.TextButton("Trang bị", slot.rect, new Vector2(.36f, .08f), new Vector2(.96f, .5f), () => equip?.Invoke(skin), ButtonStyle.Blue, 17);
            slot.label = slot.button.GetComponentInChildren<Text>();
            return slot;
        }

        public void MarkReceived(string itemId) => received = itemId;

        public void Refresh()
        {
            bool any = false;
            int shown = 0;
            foreach (var slot in slots)
            {
                int have = InventoryManager.Count(slot.item);
                slot.rect.gameObject.SetActive(have > 0);
                if (have > 0) { float x = shown++ * (1f / 6) + .005f; UiKit.SetAnchors(slot.rect, new Vector2(x, 0), new Vector2(x + 1f / 6 - .01f, 1)); }
                slot.count.text = "×" + have;
                slot.status.text = slot.item.bossOnly ? "Dùng khi đấu Boss" : "Dùng trong màn";
                any |= have > 0;
                if (have > 0 && slot.item.id == received && isActiveAndEnabled) { received = null; StartCoroutine(Receive(slot.rect)); }
            }
            empty.gameObject.SetActive(!any);
            int worn0 = 0, ownedCount = outfits.FindAll(o => SkinManager.Owns(o.skin)).Count;
            float w = ownedCount > 3 ? 1f / 6 : .33f;
            foreach (var o in outfits)
            {
                bool owned = SkinManager.Owns(o.skin), worn = SkinManager.IsWorn(o.skin);
                o.rect.gameObject.SetActive(owned);
                if (owned) { float x = worn0++ * w + .005f; UiKit.SetAnchors(o.rect, new Vector2(x, .02f), new Vector2(x + w - .01f, .3f)); }
                o.label.text = worn ? "Đang sử dụng" : "Trang bị";
                o.button.interactable = !worn;
                UiKit.SetStyle(o.button, worn ? ButtonStyle.Green : ButtonStyle.Blue);
            }
        }

        private void OnEnable()
        {
            if (slots.Count > 0) Refresh();
        }

        // New item in the bag: the slot grows in with a bounce.
        private static IEnumerator Receive(RectTransform rect)
        {
            if (UiMotion.Reduced) yield break;
            for (float t = 0; t < 1; t += Time.unscaledDeltaTime / .45f)
            {
                float s = t < .6f ? Mathf.Lerp(.4f, 1.15f, t / .6f) : Mathf.Lerp(1.15f, 1, (t - .6f) / .4f);
                rect.localScale = Vector3.one * s;
                yield return null;
            }
            rect.localScale = Vector3.one;
        }
    }
}
