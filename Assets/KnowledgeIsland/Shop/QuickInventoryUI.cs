using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace KnowledgeIsland
{
    // What gameplay must answer for the quick item bar.
    public interface IQuickItemHost
    {
        bool IsAvailableHere(ItemData item);              // relevant to the stage/phase being played
        bool CanUse(ItemData item, out string reason);    // usable right now (reason = why not)
        bool IsActive(ItemData item);                     // armed / in effect (shield, crystal, charm)
        bool Use(ItemData item);                          // performs the effect; true when it happened
    }

    // Quick item bar in the bottom-right corner during play: icon + quantity per relevant item, dimmed when
    // it cannot be used now, a glow + "Đang bật" ribbon while an effect is active. First tap shows a short
    // tooltip with a Dùng button (so a stray tap never wastes an item); tapping the same item again uses it.
    // Mouse and touch both work (uGUI buttons); the boat stage ignores drags that start on the bar.
    public sealed class QuickInventoryUI : MonoBehaviour
    {
        private sealed class Slot
        {
            public ItemData item;
            public RectTransform rect;
            public CanvasGroup group;
            public Image glow;
            public Text count;
            public GameObject ribbon;
            public Button button;
        }

        private IQuickItemHost host;
        private RectTransform bar, tooltip;
        private readonly List<Slot> slots = new List<Slot>();
        private Image tipIcon;
        private Text tipName, tipText;
        private Button tipUse;
        private ItemData tipItem;
        private bool boatLayout;
        private float nextRefresh;
        public System.Action<AudioClip> PlaySound;

        public static QuickInventoryUI Create(RectTransform hud, IQuickItemHost host)
        {
            var bar = UiKit.Panel("Quick Inventory", hud, Color.clear, new Vector2(.866f, .125f), new Vector2(.996f, .5f));
            var quick = bar.gameObject.AddComponent<QuickInventoryUI>();
            quick.host = host;
            quick.bar = bar;
            foreach (var item in ItemDatabase.Current.items) quick.slots.Add(quick.BuildSlot(item));
            quick.BuildTooltip(hud);
            return quick;
        }

        private Slot BuildSlot(ItemData item)
        {
            var s = new Slot { item = item };
            s.rect = UiKit.Panel("Quick " + item.id, bar, Color.white, Vector2.zero, Vector2.one, Jungle.Get("tile"), 3.4f);
            s.group = s.rect.gameObject.AddComponent<CanvasGroup>();
            var image = s.rect.GetComponent<Image>();
            image.raycastTarget = true;
            s.button = s.rect.gameObject.AddComponent<Button>();
            s.button.targetGraphic = image;
            s.button.onClick.AddListener(() => Tap(item));
            s.rect.gameObject.AddComponent<ButtonFeedback>();
            s.glow = ShopWidgets.Glow(s.rect, item.glow, new Vector2(-.25f, -.25f), new Vector2(1.25f, 1.25f));
            s.glow.transform.SetAsFirstSibling();
            Ambient.Add(s.glow, Ambient.Mode.Pulse, .12f, 4);
            var icon = UiKit.Panel("Icon", s.rect, Color.white, new Vector2(.1f, .12f), new Vector2(.9f, .92f), ShopArt.Icon(item)).GetComponent<Image>();
            icon.preserveAspect = true;
            var badge = UiKit.Panel("Count", s.rect, Color.white, new Vector2(.5f, -.06f), new Vector2(1.06f, .36f), Jungle.Get("plate_brown"), 1.6f);
            s.count = UiKit.Label("", badge, 18, new Vector2(.05f, .05f), new Vector2(.95f, .95f), true, ShopWidgets.GoldText, TextAnchor.MiddleCenter);
            UiKit.AddOutline(s.count, new Color(0, 0, 0, .6f), 1.4f);
            var ribbon = UiKit.Panel("Active", s.rect, Color.white, new Vector2(-.05f, .74f), new Vector2(1.05f, 1.04f), Jungle.Get("btn_green"), 4f);
            var on = UiKit.Label("Đang bật", ribbon, 13, new Vector2(.05f, .05f), new Vector2(.95f, .95f), true, Color.white, TextAnchor.MiddleCenter);
            UiKit.AddOutline(on, new Color(0, 0, 0, .5f), 1.2f);
            s.ribbon = ribbon.gameObject;
            return s;
        }

        private void BuildTooltip(RectTransform hud)
        {
            tooltip = UiKit.Panel("Quick Tooltip", hud, Color.white, new Vector2(.6f, .26f), new Vector2(.862f, .5f), Jungle.Get("paper"), 3.2f);
            tooltip.GetComponent<Image>().raycastTarget = true;
            tipIcon = UiKit.Panel("Icon", tooltip, Color.white, new Vector2(.03f, .52f), new Vector2(.25f, .95f), ShopArt.Get("coin")).GetComponent<Image>();
            tipIcon.preserveAspect = true;
            tipName = UiKit.Label("", tooltip, 19, new Vector2(.27f, .72f), new Vector2(.86f, .95f), true, UiKit.Title);
            tipText = UiKit.Label("", tooltip, 15, new Vector2(.27f, .3f), new Vector2(.97f, .73f), false, UiKit.Ink);
            tipText.alignment = TextAnchor.UpperLeft;
            tipUse = UiKit.TextButton("Dùng", tooltip, new Vector2(.5f, .04f), new Vector2(.96f, .28f), () => { if (tipItem != null) TryUse(tipItem); }, ButtonStyle.Green, 18);
            UiKit.IconButton("icon_close", tooltip, new Vector2(.86f, .74f), new Vector2(.99f, .99f), HideTooltip);
            tooltip.gameObject.SetActive(false);
        }

        // Normal stages: 2 × 3 grid at the bottom right, beside the answers. Boat: a row under the status.
        // left = true puts the grid on the left edge (used when the character stands on the right side).
        public void Layout(bool boat, bool left = false)
        {
            boatLayout = boat;
            if (boat)
            {
                UiKit.SetAnchors(bar, new Vector2(.72f, .015f), new Vector2(.975f, .13f));
                UiKit.SetAnchors(tooltip, new Vector2(.72f, .14f), new Vector2(.975f, .4f));
            }
            else if (left)
            {
                UiKit.SetAnchors(bar, new Vector2(.004f, .125f), new Vector2(.134f, .5f));
                UiKit.SetAnchors(tooltip, new Vector2(.138f, .26f), new Vector2(.4f, .5f));
            }
            else
            {
                UiKit.SetAnchors(bar, new Vector2(.866f, .125f), new Vector2(.996f, .5f));
                UiKit.SetAnchors(tooltip, new Vector2(.6f, .26f), new Vector2(.862f, .5f));
            }
            Refresh(true);
        }

        public void Show(bool on)
        {
            gameObject.SetActive(on);
            if (!on) HideTooltip();
            else Refresh(true);
        }

        public void HideTooltip()
        {
            tipItem = null;
            if (tooltip != null) tooltip.gameObject.SetActive(false);
        }

        private void Tap(ItemData item)
        {
            if (tipItem == item && tooltip.gameObject.activeSelf) { TryUse(item); return; }
            tipItem = item;
            tooltip.gameObject.SetActive(true);
            tooltip.SetAsLastSibling();
            RefreshTooltip();
            PlaySound?.Invoke(ShopAudio.Tab);
        }

        private void TryUse(ItemData item)
        {
            if (!host.CanUse(item, out string reason))
            {
                tipItem = item;
                tooltip.gameObject.SetActive(true);
                RefreshTooltip();
                PlaySound?.Invoke(ShopAudio.Fail);
                var slot = slots.Find(s => s.item == item);
                if (slot != null && !UiMotion.Reduced) StartCoroutine(Shake(slot.rect));
                return;
            }
            if (host.Use(item))
            {
                var slot = slots.Find(s => s.item == item);
                if (slot != null && !UiMotion.Reduced) StartCoroutine(Pop(slot.rect));
                HideTooltip();
            }
            Refresh(true);
        }

        private void RefreshTooltip()
        {
            var item = tipItem;
            if (item == null) return;
            bool usable = host.CanUse(item, out string reason);
            tipIcon.sprite = ShopArt.Icon(item);
            tipName.text = item.displayName + " (×" + InventoryManager.Count(item) + ")";
            tipText.text = item.description + "\n" + (host.IsActive(item) ? "<color=#2E7D32>Đang có hiệu lực.</color>" : usable ? "Chạm Dùng (hoặc chạm lại biểu tượng) để dùng." : "<color=#B23B1E>" + reason + "</color>");
            tipText.supportRichText = true;
            tipUse.interactable = usable;
        }

        private void Update()
        {
            if (Time.unscaledTime < nextRefresh) return;
            nextRefresh = Time.unscaledTime + .15f;
            Refresh(false);
        }

        public void Refresh(bool relayout)
        {
            if (host == null) return;
            var visible = new List<Slot>();
            foreach (var s in slots)
            {
                bool show = host.IsAvailableHere(s.item);
                if (s.rect.gameObject.activeSelf != show) { s.rect.gameObject.SetActive(show); relayout = true; }
                if (!show) continue;
                visible.Add(s);
                int have = InventoryManager.Count(s.item);
                bool active = host.IsActive(s.item);
                bool usable = host.CanUse(s.item, out _);
                s.count.text = have.ToString();
                s.group.alpha = usable || active ? 1 : .42f;
                s.ribbon.SetActive(active);
                var c = s.glow.color;
                c.a = active ? .95f : 0;
                s.glow.color = c;
            }
            if (relayout)
            {
                for (int i = 0; i < visible.Count; i++)
                {
                    Vector2 min, max;
                    if (boatLayout)
                    {
                        float w = 1f / Mathf.Max(4, visible.Count);
                        min = new Vector2(i * w + .01f, .04f); max = new Vector2((i + 1) * w - .01f, .96f);
                    }
                    else
                    {
                        int col = i % 2, row = i / 2;
                        min = new Vector2(col * .5f + .04f, 1 - (row + 1) * .333f + .03f);
                        max = new Vector2(col * .5f + .46f, 1 - row * .333f - .03f);
                    }
                    UiKit.SetAnchors(visible[i].rect, min, max);
                }
            }
            if (tooltip.gameObject.activeSelf) RefreshTooltip();
        }

        private static IEnumerator Pop(RectTransform rect)
        {
            for (float t = 0; t < 1; t += Time.unscaledDeltaTime / .3f) { rect.localScale = Vector3.one * (1 + .25f * Mathf.Sin(t * Mathf.PI)); yield return null; }
            rect.localScale = Vector3.one;
        }

        private static IEnumerator Shake(RectTransform rect)
        {
            for (float t = 0; t < 1; t += Time.unscaledDeltaTime / .3f) { rect.localRotation = Quaternion.Euler(0, 0, Mathf.Sin(t * 40) * 10 * (1 - t)); yield return null; }
            rect.localRotation = Quaternion.identity;
        }
    }
}
