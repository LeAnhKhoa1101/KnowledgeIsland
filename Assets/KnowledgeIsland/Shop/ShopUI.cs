using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace KnowledgeIsland
{
    // "Tiệm đồ nhà thám hiểm": a magic shop room (wooden walls, shelves with potions and crystals, lanterns,
    // treasure chest, the owl shopkeeper) and three tabs: support items, outfits, bag. Built at runtime from
    // independent UI elements (Jungle GUI + Resources/ShopArt) that always show the live wallet and bag.
    public sealed class ShopUI : MonoBehaviour
    {
        public enum Tab { Items, Skins, Bag }

        private static readonly Color32 Ink = UiKit.Ink;
        private static readonly Color32 Red = new Color32(196, 60, 40, 255);

        public Func<float> MusicVolume = () => .12f;
        public Func<float> EffectsVolume = () => .35f;
        public Func<bool> Muted = () => false;
        public event Action Closed;

        private RectTransform root, room, window, paper;
        private CanvasGroup group;
        private CoinFx coins;
        private AudioSource music, sfx;
        private ShopKeeper keeper;
        private Text bubbleText;
        private RectTransform bubble;
        private GoldCounter gold;
        private Tab tab;
        private readonly Button[] tabButtons = new Button[3];
        private readonly RectTransform[] pages = new RectTransform[3];
        private Coroutine fade, bubbleRoutine;

        public bool IsOpen => root != null && root.gameObject.activeSelf;
        public RectTransform GoldTarget => gold != null ? gold.Target : null;

        // ================================================================ creation

        public static ShopUI Create(RectTransform canvas, CoinFx coins)
        {
            var overlay = UiKit.Panel("Shop Overlay", canvas, new Color(0, 0, 0, .6f), Vector2.zero, Vector2.one);
            overlay.GetComponent<Image>().raycastTarget = true;
            var shop = overlay.gameObject.AddComponent<ShopUI>();
            shop.root = overlay;
            shop.coins = coins;
            shop.group = overlay.gameObject.AddComponent<CanvasGroup>();
            shop.music = overlay.gameObject.AddComponent<AudioSource>();
            shop.music.loop = true;
            shop.music.playOnAwake = false;
            shop.sfx = overlay.gameObject.AddComponent<AudioSource>();
            shop.sfx.playOnAwake = false;
            shop.Build();
            overlay.gameObject.SetActive(false);
            return shop;
        }

        private void Build()
        {
            room = UiKit.Panel("Shop Room", root, new Color32(84, 50, 30, 255), Vector2.zero, Vector2.one);
            BuildRoom();
            window = UiKit.Panel("Shop Safe Area", root, Color.clear, Vector2.zero, Vector2.one);
            window.gameObject.AddComponent<ScreenSafeArea>();
            var content = UiKit.Panel("Shop Content", window, Color.clear, Vector2.zero, Vector2.one);
            BuildCounterAndKeeper(content);
            BuildHeader(content);
            BuildTabs(content);
            var frame = UiKit.Panel("Shop Board", content, Color.white, new Vector2(.31f, .02f), new Vector2(.99f, .76f), Jungle.Get("panel_wood"), 2.4f);
            paper = UiKit.Panel("Shop Paper", frame, Color.white, new Vector2(.03f, .05f), new Vector2(.97f, .93f), Jungle.Get("paper"), 2.4f);
            for (int i = 0; i < pages.Length; i++)
            {
                pages[i] = UiKit.Panel("Page " + (Tab)i, paper, Color.clear, Vector2.zero, Vector2.one);
                pages[i].gameObject.AddComponent<CanvasGroup>();
            }
            BuildItemsPage(pages[0]);
            BuildSkinsPage(pages[1]);
            bag = pages[2].gameObject.AddComponent<InventoryUI>();
            bag.Build(pages[2], OnBagEquip, OnBagInfo);
            BuildConfirm();
        }

        // ---------------------------------------------------------------- the room (decor)

        private void BuildRoom()
        {
            // plank wall
            for (int i = 0; i < 12; i++)
            {
                float x = i / 12f;
                var plank = UiKit.Panel("Wall Plank", room, i % 2 == 0 ? new Color32(122, 76, 44, 255) : new Color32(110, 68, 40, 255), new Vector2(x + .002f, .12f), new Vector2(x + 1 / 12f - .002f, 1), Shapes.Rounded);
                plank.GetComponent<Image>().type = Image.Type.Sliced;
            }
            var beam = UiKit.Panel("Beam", room, new Color32(80, 48, 26, 255), new Vector2(0, .955f), new Vector2(1, 1), Shapes.Rounded);
            beam.GetComponent<Image>().type = Image.Type.Sliced;
            var floor = UiKit.Panel("Floor", room, Color.white, new Vector2(-.01f, -.02f), new Vector2(1.01f, .14f), Jungle.Get("plate_brown"), 1.2f);
            floor.GetComponent<Image>().color = new Color32(150, 110, 80, 255);
            // warm light from the lanterns
            var warm = ShopWidgets.Glow(room, new Color(1, .78f, .4f, .28f), new Vector2(-.25f, .2f), new Vector2(.6f, 1.25f));
            Ambient.Add(warm, Ambient.Mode.Pulse, .03f, 1.3f);
            var warm2 = ShopWidgets.Glow(room, new Color(1, .85f, .5f, .18f), new Vector2(.4f, .3f), new Vector2(1.3f, 1.3f));
            Ambient.Add(warm2, Ambient.Mode.Pulse, .03f, 1.1f, 1);
            // floating dust motes catching the light
            for (int i = 0; i < 10; i++)
            {
                var mote = UiKit.Panel("Dust Mote", room, new Color(1, .95f, .7f, .55f), new Vector2(.05f + i * .095f, .25f + (i * 37 % 60) / 100f), new Vector2(.05f + i * .095f, .25f + (i * 37 % 60) / 100f), ShopArt.Get("sparkle"));
                mote.sizeDelta = Vector2.one * (8 + i % 3 * 4);
                Ambient.Add(mote, Ambient.Mode.DriftX, 20 + i * 3, .25f + i * .03f, i);
                mote.gameObject.AddComponent<Ambient>().mode = Ambient.Mode.Pulse;
                var pulse = mote.GetComponents<Ambient>()[1];
                pulse.amplitude = .4f; pulse.speed = 1.5f + i * .2f; pulse.phase = i; pulse.Capture();
            }
        }

        private void BuildCounterAndKeeper(RectTransform content)
        {
            // shelf with potions, crystals and the crystal ball
            var shelf = UiKit.Panel("Shelf", content, Color.white, new Vector2(.005f, .66f), new Vector2(.3f, .71f), ShopArt.Get("shelf"), 1);
            shelf.GetComponent<Image>().type = Image.Type.Sliced;
            Decor("potion", content, .02f, .705f, .07f, new Color(1, .55f, .55f), 0);
            Decor("potion", content, .075f, .705f, .06f, new Color(.6f, .75f, 1f), 1);
            Decor("crystal", content, .135f, .705f, .07f, Color.white, 2, true);
            Decor("orb", content, .205f, .705f, .075f, Color.white, 3, true);
            Decor("book", content, .262f, .705f, .045f, new Color(.7f, 1f, .7f), 4);
            // hanging lanterns with a soft glow
            foreach (float x in new[] { .05f, .255f })
            {
                var glow = ShopWidgets.Glow(content, new Color(1, .8f, .4f, .55f), new Vector2(x - .07f, .72f), new Vector2(x + .07f, .97f));
                Ambient.Add(glow, Ambient.Mode.Pulse, .08f, 2.2f, x * 10);
                var lantern = UiKit.Panel("Lantern", content, Color.white, new Vector2(x, 1), new Vector2(x, 1), ShopArt.Get("lantern"));
                lantern.pivot = new Vector2(.5f, 1);
                lantern.sizeDelta = new Vector2(54, 72);
                lantern.anchoredPosition = new Vector2(0, -6);
                Ambient.Add(lantern, Ambient.Mode.Sway, 4, 1.4f, x * 7);
            }
            // speech bubble
            bubble = UiKit.Panel("Keeper Bubble", content, Color.white, new Vector2(.015f, .45f), new Vector2(.295f, .64f), Jungle.Get("bubble"));
            bubble.GetComponent<Image>().type = Image.Type.Simple;
            bubbleText = UiKit.Label("", bubble, 19, new Vector2(.08f, .3f), new Vector2(.92f, .92f), true, Ink, TextAnchor.MiddleCenter);
            // the owl behind the counter
            keeper = ShopKeeper.Build(content, new Vector2(.15f, .17f), .92f);
            var counter = UiKit.Panel("Counter", content, Color.white, new Vector2(-.01f, 0), new Vector2(.305f, .22f), Jungle.Get("plate_brown"), 1.1f);
            counter.GetComponent<Image>().color = new Color32(196, 140, 90, 255);
            UiKit.Panel("Counter Top", content, new Color32(120, 74, 40, 255), new Vector2(-.01f, .2f), new Vector2(.305f, .235f), Shapes.Rounded).GetComponent<Image>().type = Image.Type.Sliced;
            var chest = UiKit.Panel("Treasure Chest", content, Color.white, new Vector2(.195f, .225f), new Vector2(.3f, .35f), ShopArt.Get("chest"));
            chest.GetComponent<Image>().preserveAspect = true;
            var chestGlow = ShopWidgets.Glow(chest, new Color(1, .85f, .3f, .5f), new Vector2(-.2f, .3f), new Vector2(1.2f, 1.4f));
            chestGlow.transform.SetAsFirstSibling();
            Ambient.Add(chestGlow, Ambient.Mode.Pulse, .1f, 1.8f);
            var sign = UiKit.Label("Đồ tốt • Giá hời • Không cần tiền thật!", counter, 16, new Vector2(.05f, .2f), new Vector2(.95f, .7f), true, ShopWidgets.Warm, TextAnchor.MiddleCenter);
            UiKit.AddOutline(sign, new Color(0, 0, 0, .5f), 1.4f);
        }

        private static void Decor(string art, Transform parent, float x, float y, float width, Color tint, float phase, bool floaty = false)
        {
            var image = UiKit.Panel("Decor " + art, parent, tint, new Vector2(x, y), new Vector2(x + width, y + width * 1.9f), ShopArt.Get(art)).GetComponent<Image>();
            image.preserveAspect = true;
            if (floaty) Ambient.Add(image, Ambient.Mode.Bob, 3, 1.6f, phase);
        }

        // ---------------------------------------------------------------- header & tabs

        private void BuildHeader(RectTransform content)
        {
            var leaf = UiKit.Picture("Shop Title Leaf", "header_leaf", content, new Vector2(.3f, .845f), new Vector2(.77f, 1.01f));
            Ambient.Add(leaf, Ambient.Mode.Sway, .8f, .9f);
            var title = UiKit.Label("Tiệm đồ nhà thám hiểm", leaf.transform, 30, new Vector2(.04f, .26f), new Vector2(.96f, .8f), true, Color.white, TextAnchor.MiddleCenter);
            UiKit.AddOutline(title, new Color32(22, 60, 12, 255), 2.4f);
            title.gameObject.AddComponent<Shadow>().effectDistance = new Vector2(0, -3);
            gold = GoldCounter.Create(content, new Vector2(.775f, .885f), new Vector2(.915f, .965f), 24);
            UiKit.IconButton("icon_close", content, new Vector2(.925f, .87f), new Vector2(.985f, .985f), Close);
        }

        private void BuildTabs(RectTransform content)
        {
            string[] titles = { "Vật phẩm hỗ trợ", "Trang phục", "Túi đồ" };
            string[] icons = { "potion", "outfit", "bag" };
            for (int i = 0; i < 3; i++)
            {
                float x = .33f + i * .22f;
                var rect = UiKit.Panel("Tab " + titles[i], content, Color.white, new Vector2(x, .755f), new Vector2(x + .205f, .85f), Jungle.Get("btn_orange"), 2.2f);
                var image = rect.GetComponent<Image>();
                image.raycastTarget = true;
                var button = rect.gameObject.AddComponent<Button>();
                button.targetGraphic = image;
                int index = i;
                button.onClick.AddListener(() => SelectTab((Tab)index, true));
                rect.gameObject.AddComponent<ButtonFeedback>();
                var shadow = rect.gameObject.AddComponent<Shadow>();
                shadow.effectColor = new Color(0, 0, 0, .35f);
                shadow.effectDistance = new Vector2(0, -4);
                ShopWidgets.Icon(icons[i], rect, new Vector2(.03f, .02f), new Vector2(.28f, .98f));
                var label = UiKit.Label(titles[i], rect, i == 0 ? 18 : 21, new Vector2(.28f, .12f), new Vector2(.97f, .88f), true, Color.white, TextAnchor.MiddleCenter);
                UiKit.AddOutline(label, new Color(0, 0, 0, .5f), 1.6f);
                tabButtons[i] = button;
            }
        }

        private void SelectTab(Tab next, bool animate)
        {
            bool changed = next != tab;
            tab = next;
            for (int i = 0; i < 3; i++)
            {
                bool on = i == (int)tab;
                UiKit.SetStyle(tabButtons[i], on ? ButtonStyle.Green : ButtonStyle.Orange);
                tabButtons[i].transform.localScale = Vector3.one * (on ? 1.06f : 1);
                ((Image)tabButtons[i].targetGraphic).color = on ? Color.white : new Color(.88f, .84f, .8f, 1);
                pages[i].gameObject.SetActive(on);
            }
            if (changed && animate) Play(ShopAudio.Tab);
            RefreshAll();
            if (animate && !UiMotion.Reduced) StartCoroutine(PageIn(pages[(int)tab]));
            if (tab == Tab.Items) Say("Đồ hỗ trợ giúp em vượt màn khó. Chạm vào món đồ để xem chi tiết nhé!");
            else if (tab == Tab.Skins) Say("Thử đồ mới đi! Trang phục chỉ để đẹp, không thay đổi sức mạnh đâu.");
            else Say(InventoryManager.IsEmpty ? "Túi đồ còn trống. Mua vài món ở tab Vật phẩm hỗ trợ nhé!" : "Đây là túi đồ của em. Vật phẩm dùng được ngay trong màn chơi.");
        }

        private IEnumerator PageIn(RectTransform page)
        {
            var cg = page.GetComponent<CanvasGroup>();
            for (float t = 0; t < 1; t += Time.unscaledDeltaTime / .22f)
            {
                float e = 1 - (1 - t) * (1 - t);
                cg.alpha = e;
                page.anchoredPosition = new Vector2((1 - e) * 40, 0);
                yield return null;
            }
            cg.alpha = 1;
            page.anchoredPosition = Vector2.zero;
        }

        // ================================================================ items tab

        private sealed class ItemCard
        {
            public ItemData item;
            public RectTransform rect;
            public Image glow, icon;
            public Text count, price;
            public GameObject locked;
        }

        private readonly List<ItemCard> cards = new List<ItemCard>();
        private ItemData selected;
        private int quantity = 1;
        private Image detailIcon, detailGlow;
        private Text detailName, detailDescription, detailOwned, detailTotal, detailLock;
        private Button minusButton, plusButton;
        private Text quantityLabel;
        private Button buyButton;

        private void BuildItemsPage(RectTransform page)
        {
            var items = ItemDatabase.Current.items;
            for (int i = 0; i < items.Count && i < 6; i++)
            {
                int col = i % 3, row = i / 3;
                float x = .015f + col * .2f, y = row == 0 ? .51f : .03f;
                cards.Add(BuildCard(items[i], page, new Vector2(x, y), new Vector2(x + .19f, y + .46f), i));
            }
            // details panel
            var details = UiKit.Panel("Item Details", page, Color.white, new Vector2(.62f, .02f), new Vector2(.985f, .98f), Jungle.Get("tile"), 2.6f);
            details.GetComponent<Image>().color = new Color32(255, 248, 230, 255);
            detailGlow = ShopWidgets.Glow(details, new Color(1, .9f, .4f, .7f), new Vector2(.1f, .56f), new Vector2(.9f, 1.04f));
            Ambient.Add(detailGlow, Ambient.Mode.Pulse, .07f, 2);
            detailIcon = UiKit.Panel("Detail Icon", details, Color.white, new Vector2(.3f, .66f), new Vector2(.7f, .97f), ShopArt.Get("coin")).GetComponent<Image>();
            detailIcon.preserveAspect = true;
            Ambient.Add(detailIcon, Ambient.Mode.Bob, 5, 2.1f);
            detailName = UiKit.Label("", details, 25, new Vector2(.04f, .575f), new Vector2(.96f, .665f), true, UiKit.Title, TextAnchor.MiddleCenter);
            detailDescription = UiKit.Label("", details, 17, new Vector2(.06f, .36f), new Vector2(.94f, .575f), false, Ink, TextAnchor.MiddleCenter);
            detailOwned = UiKit.Label("", details, 17, new Vector2(.06f, .29f), new Vector2(.94f, .36f), true, UiKit.InkSoft, TextAnchor.MiddleCenter);
            UiKit.Label("Số lượng:", details, 17, new Vector2(.05f, .18f), new Vector2(.3f, .28f), true, Ink);
            // quantity stepper: each tap on − or + changes the amount by one (1 … MaxQuantityPerPurchase)
            minusButton = UiKit.TextButton("−", details, new Vector2(.32f, .175f), new Vector2(.49f, .285f), () => SetQuantity(quantity - 1), ButtonStyle.Orange, 30);
            var plate = UiKit.Panel("Quantity", details, Color.white, new Vector2(.51f, .18f), new Vector2(.74f, .28f), Jungle.Get("plate_brown"), 1.4f);
            quantityLabel = UiKit.Label("1", plate, 26, new Vector2(.05f, .05f), new Vector2(.95f, .95f), true, ShopWidgets.GoldText, TextAnchor.MiddleCenter);
            UiKit.AddOutline(quantityLabel, new Color(0, 0, 0, .6f), 1.6f);
            plusButton = UiKit.TextButton("+", details, new Vector2(.76f, .175f), new Vector2(.93f, .285f), () => SetQuantity(quantity + 1), ButtonStyle.Green, 30);
            detailTotal = ShopWidgets.PriceChip(details, new Vector2(.04f, .035f), new Vector2(.42f, .15f), 0, 21);
            buyButton = ShopWidgets.FancyButton("Mua", details, new Vector2(.46f, .02f), new Vector2(.97f, .16f), AskBuySelected, ButtonStyle.Green, 24);
            detailLock = UiKit.Label("", details, 17, new Vector2(.04f, .02f), new Vector2(.96f, .16f), true, Red, TextAnchor.MiddleCenter);
            Select(items.Count > 0 ? items[0] : null, false);
        }

        private ItemCard BuildCard(ItemData item, RectTransform page, Vector2 min, Vector2 max, int index)
        {
            var card = new ItemCard { item = item };
            card.rect = UiKit.Panel("Item " + item.id, page, Color.white, min, max, Jungle.Get("tile"), 2.8f);
            var image = card.rect.GetComponent<Image>();
            image.raycastTarget = true;
            var button = card.rect.gameObject.AddComponent<Button>();
            button.targetGraphic = image;
            button.onClick.AddListener(() => Select(item, true));
            card.rect.gameObject.AddComponent<ButtonFeedback>();
            card.glow = ShopWidgets.Glow(card.rect, item.glow, new Vector2(.05f, .3f), new Vector2(.95f, 1.02f));
            card.glow.color = new Color(item.glow.r, item.glow.g, item.glow.b, 0);
            Ambient.Add(card.glow, Ambient.Mode.Pulse, .08f, 2.4f);
            card.icon = UiKit.Panel("Icon", card.rect, Color.white, new Vector2(.2f, .43f), new Vector2(.8f, .93f), ShopArt.Icon(item)).GetComponent<Image>();
            card.icon.preserveAspect = true;
            Ambient.Add(card.icon, Ambient.Mode.Bob, 4, 1.8f, index * .9f);   // items float gently on the shelf
            if (item.price >= 120) Ambient.Add(UiKit.Panel("Sparkle", card.rect, Color.white, new Vector2(.72f, .78f), new Vector2(.86f, .92f), ShopArt.Get("sparkle")), Ambient.Mode.Pulse, .4f, 2.6f, index);
            UiKit.Label(item.displayName, card.rect, 18, new Vector2(.05f, .27f), new Vector2(.95f, .43f), true, Ink, TextAnchor.MiddleCenter);
            card.price = ShopWidgets.PriceChip(card.rect, new Vector2(.08f, .05f), new Vector2(.62f, .25f), item.price, 18);
            UiKit.TextButton("Mua", card.rect, new Vector2(.64f, .04f), new Vector2(.95f, .26f), () => { Select(item, true); AskBuySelected(); }, ButtonStyle.Green, 17);
            var badge = UiKit.Panel("Count Badge", card.rect, Color.white, new Vector2(.62f, .82f), new Vector2(.98f, .99f), Jungle.Get("plate_brown"), 1.4f);
            card.count = UiKit.Label("", badge, 16, new Vector2(.05f, .05f), new Vector2(.95f, .95f), true, Color.white, TextAnchor.MiddleCenter);
            var lockPanel = UiKit.Panel("Locked", card.rect, new Color(.15f, .1f, .05f, .62f), new Vector2(.03f, .03f), new Vector2(.97f, .97f), Shapes.Rounded);
            lockPanel.GetComponent<Image>().type = Image.Type.Sliced;
            UiKit.Picture("Lock", "lock", lockPanel, new Vector2(.32f, .45f), new Vector2(.68f, .85f));
            var lockText = UiKit.Label(ShopManager.UnlockText(item), lockPanel, 16, new Vector2(.05f, .08f), new Vector2(.95f, .42f), true, Color.white, TextAnchor.MiddleCenter);
            UiKit.AddOutline(lockText, new Color(0, 0, 0, .6f), 1.4f);
            card.locked = lockPanel.gameObject;
            return card;
        }

        private void Select(ItemData item, bool sound)
        {
            selected = item;
            quantity = 1;
            if (sound) Play(ShopAudio.Tab);
            foreach (var card in cards)
            {
                var c = card.glow.color;
                c.a = card.item == item ? .95f : 0;
                card.glow.color = c;
                card.rect.localScale = Vector3.one;
            }
            if (sound && item != null) Say(item.displayName + ": " + item.description);
            RefreshDetails();
        }

        private int MaxQuantity()
        {
            int room = EconomyRules.MaxStack - (selected != null ? InventoryManager.Count(selected) : 0);
            return Mathf.Clamp(room, 1, EconomyRules.MaxQuantityPerPurchase);
        }

        private void SetQuantity(int value)
        {
            int next = Mathf.Clamp(value, 1, MaxQuantity());
            if (next == quantity)
            {
                Play(ShopAudio.Fail);   // already at 1 or at the limit
                if (value > quantity) Say("Mỗi lần mua tối đa " + MaxQuantity() + " món nhé!");
                return;
            }
            quantity = next;
            Play(ShopAudio.Tab);
            if (!UiMotion.Reduced && isActiveAndEnabled) StartCoroutine(PopRect(quantityLabel.rectTransform.parent as RectTransform));
            RefreshDetails();
        }

        private void RefreshCards()
        {
            foreach (var card in cards)
            {
                int have = InventoryManager.Count(card.item);
                card.count.text = "×" + have;
                bool unlocked = ShopManager.IsUnlocked(card.item);
                card.locked.SetActive(!unlocked);
                card.price.color = CurrencyManager.CanAfford(card.item.price) ? (Color)ShopWidgets.GoldText : new Color32(255, 150, 130, 255);
            }
        }

        private void RefreshDetails()
        {
            var item = selected;
            if (item == null) return;
            quantity = Mathf.Clamp(quantity, 1, MaxQuantity());
            detailIcon.sprite = ShopArt.Icon(item);
            detailGlow.color = new Color(item.glow.r, item.glow.g, item.glow.b, .75f);
            detailName.text = item.displayName;
            detailDescription.text = item.description + "\n" + item.details;
            detailOwned.text = "Đang có: " + InventoryManager.Count(item) + (item.bossOnly ? " • Chỉ dùng khi đấu Boss" : "") + " • Giá " + CurrencyManager.Format(item.price) + " vàng/món";
            long total = EconomyRules.Cost(item.price, quantity);
            detailTotal.text = CurrencyManager.Format(total);
            detailTotal.color = CurrencyManager.CanAfford(total) ? (Color)ShopWidgets.GoldText : new Color32(255, 150, 130, 255);
            quantityLabel.text = quantity.ToString();
            minusButton.interactable = quantity > 1;
            plusButton.interactable = quantity < MaxQuantity();
            bool unlocked = ShopManager.IsUnlocked(item);
            buyButton.gameObject.SetActive(unlocked);
            detailTotal.transform.parent.gameObject.SetActive(unlocked);
            detailLock.gameObject.SetActive(!unlocked);
            detailLock.text = unlocked ? "" : "Chưa mở khóa: " + ShopManager.UnlockText(item);
            UiKit.SetText(buyButton, "Mua " + quantity);
        }

        private void AskBuySelected()
        {
            var item = selected;
            if (item == null || confirm.activeSelf) return;
            var check = ShopManager.CheckItem(item, quantity);
            if (check != PurchaseResult.Ok) { Refuse(check, EconomyRules.Cost(item.price, quantity)); return; }
            int count = quantity;
            long total = EconomyRules.Cost(item.price, count);
            ShowConfirm(ShopArt.Icon(item), "Mua " + count + " × " + item.displayName + "\nvới giá " + CurrencyManager.Format(total) + " vàng?",
                "Còn lại sau khi mua: " + CurrencyManager.Format(CurrencyManager.Gold - total) + " vàng", () => DoBuy(item, count));
        }

        private void DoBuy(ItemData item, int count)
        {
            var result = ShopManager.BuyItem(item, count);
            if (result != PurchaseResult.Ok) { Refuse(result, EconomyRules.Cost(item.price, count)); return; }
            Play(ShopAudio.Buy);
            keeper.Cheer();
            Say(item.displayName + " ×" + count + " đã vào túi đồ. Chúc em chơi vui!");
            var card = cards.Find(c => c.item == item);
            if (card != null) coins.Fly(gold.Target, card.rect, (int)EconomyRules.Cost(item.price, count) / 4);
            StartCoroutine(ReceiveItem(ShopArt.Icon(item), detailIcon.rectTransform, (RectTransform)tabButtons[2].transform, "+" + count));
            if (card != null) StartCoroutine(PopRect(card.rect));
            bag.MarkReceived(item.id);
            RefreshAll();
        }

        private void Refuse(PurchaseResult result, long cost)
        {
            if (result == PurchaseResult.Busy) return;
            Play(ShopAudio.Fail);
            keeper.Sad();
            Say(ShopManager.Message(result, Math.Max(0, cost - CurrencyManager.Gold)));
            if (!UiMotion.Reduced) StartCoroutine(ShakeRect(gold.Target));
        }

        // A copy of the icon flies into the bag tab, which bounces and shows "+n".
        private IEnumerator ReceiveItem(Sprite sprite, RectTransform from, RectTransform to, string label)
        {
            var layer = (RectTransform)window;
            var icon = UiKit.Panel("Received Item", layer, Color.white, new Vector2(.5f, .5f), new Vector2(.5f, .5f), sprite);
            icon.GetComponent<Image>().preserveAspect = true;
            icon.sizeDelta = new Vector2(90, 90);
            Vector2 a = layer.InverseTransformPoint(from.TransformPoint(from.rect.center));
            Vector2 b = layer.InverseTransformPoint(to.TransformPoint(to.rect.center));
            float time = UiMotion.Reduced ? .15f : .7f;
            for (float t = 0; t < 1; t += Time.unscaledDeltaTime / time)
            {
                float e = t * t;
                icon.anchoredPosition = Vector2.Lerp(a, b, e) + new Vector2(0, Mathf.Sin(t * Mathf.PI) * 120);
                icon.localScale = Vector3.one * Mathf.Lerp(1.1f, .4f, e);
                yield return null;
            }
            Destroy(icon.gameObject);
            StartCoroutine(PopRect(to));
            var plus = UiKit.Label(label, to, 30, new Vector2(.6f, .7f), new Vector2(1.2f, 1.5f), true, ShopWidgets.GoldText, TextAnchor.MiddleCenter);
            UiKit.AddOutline(plus, new Color(0, 0, 0, .6f), 2);
            plus.gameObject.AddComponent<FxMotion>().Init(new Vector2(0, 40), 0, 1f, 0, .4f);
        }

        // ================================================================ skins tab

        private sealed class SkinCard
        {
            public SkinData skin;
            public RectTransform rect, figure;
            public Image frame;
            public Text status;
            public Image statusPlate;
            public GameObject locked;
        }

        private readonly List<SkinCard> skinCards = new List<SkinCard>();
        private SkinData previewSkin;
        private RectTransform previewFigure, previewStage;
        private CharacterAnimator previewAnimator;
        private Text skinTitle, skinDescription, skinPrice;
        private Button skinAction;
        private GameObject skinPriceChip;
        private Image previewFlash;

        private void BuildSkinsPage(RectTransform page)
        {
            // preview stage with a spotlight and a pedestal
            previewStage = UiKit.Panel("Preview Stage", page, new Color32(64, 44, 70, 255), new Vector2(.015f, .02f), new Vector2(.45f, .98f), Jungle.Get("tile"), 2.6f);
            previewStage.GetComponent<Image>().color = new Color32(90, 70, 110, 255);
            var spot = ShopWidgets.Glow(previewStage, new Color(1, .95f, .75f, .55f), new Vector2(.05f, .12f), new Vector2(.95f, 1.05f));
            Ambient.Add(spot, Ambient.Mode.Pulse, .04f, 1.2f);
            var pedestal = UiKit.Panel("Pedestal", previewStage, new Color32(150, 100, 64, 255), new Vector2(.2f, .14f), new Vector2(.8f, .26f), Shapes.Circle);
            UiKit.Panel("Pedestal Top", pedestal, new Color32(196, 140, 90, 255), new Vector2(.04f, .3f), new Vector2(.96f, 1f), Shapes.Circle);
            skinTitle = UiKit.Label("", previewStage, 24, new Vector2(.04f, .87f), new Vector2(.96f, .985f), true, Color.white, TextAnchor.MiddleCenter);
            UiKit.AddOutline(skinTitle, new Color(0, 0, 0, .6f), 2);
            var holder = UiKit.Panel("Figure Holder", previewStage, Color.clear, new Vector2(.5f, .215f), new Vector2(.5f, .215f));
            previewFigure = CharacterSkin.Build(holder, "Preview Explorer");
            previewFigure.anchorMin = previewFigure.anchorMax = new Vector2(.5f, .5f);
            previewFigure.anchoredPosition = Vector2.zero;
            previewFigure.localScale = Vector3.one * 2.6f;
            previewAnimator = previewFigure.GetComponent<CharacterAnimator>();
            previewAnimator.MoveRoot = true;
            previewFlash = UiKit.Panel("Flash", previewStage, new Color(1, 1, 1, 0), Vector2.zero, Vector2.one).GetComponent<Image>();
            string[] poses = { "Đứng", "Đi", "Chạy", "Nhảy", "Đánh", "Thắng", "Thua" };
            for (int i = 0; i < poses.Length; i++)
            {
                float x = .02f + i * .137f;
                var pose = (CharacterPose)i;
                UiKit.TextButton(poses[i], previewStage, new Vector2(x, .02f), new Vector2(x + .13f, .12f), () => PlayPose(pose), ButtonStyle.Blue, 15);
            }
            // outfit cards
            var skins = ItemDatabase.Current.skins;
            for (int i = 0; i < skins.Count && i < 6; i++)
            {
                int col = i % 3, row = i / 3;
                float x = .47f + col * .175f, y = row == 0 ? .69f : .36f;
                skinCards.Add(BuildSkinCard(skins[i], page, new Vector2(x, y), new Vector2(x + .165f, y + .3f)));
            }
            skinDescription = UiKit.Label("", page, 17, new Vector2(.47f, .16f), new Vector2(.985f, .35f), false, Ink, TextAnchor.MiddleCenter);
            var chip = UiKit.Panel("Skin Price", page, Color.clear, new Vector2(.47f, .03f), new Vector2(.67f, .13f));
            skinPrice = ShopWidgets.PriceChip(chip, Vector2.zero, Vector2.one, 0, 20);
            skinPriceChip = chip.gameObject;
            skinAction = ShopWidgets.FancyButton("Mua", page, new Vector2(.69f, .02f), new Vector2(.985f, .145f), SkinActionPressed, ButtonStyle.Green, 23);
            PreviewSkin(SkinManager.Equipped, false);
        }

        private SkinCard BuildSkinCard(SkinData skin, RectTransform page, Vector2 min, Vector2 max)
        {
            var card = new SkinCard { skin = skin };
            card.rect = UiKit.Panel("Skin " + skin.id, page, Color.white, min, max, Jungle.Get("tile"), 3f);
            card.frame = card.rect.GetComponent<Image>();
            card.frame.raycastTarget = true;
            var button = card.rect.gameObject.AddComponent<Button>();
            button.targetGraphic = card.frame;
            button.onClick.AddListener(() => PreviewSkin(skin, true));
            card.rect.gameObject.AddComponent<ButtonFeedback>();
            var holder = UiKit.Panel("Mini Holder", card.rect, Color.clear, new Vector2(.5f, .3f), new Vector2(.5f, .3f));
            card.figure = CharacterSkin.Build(holder, "Mini Explorer");
            card.figure.anchorMin = card.figure.anchorMax = new Vector2(.5f, .5f);
            card.figure.anchoredPosition = Vector2.zero;
            card.figure.localScale = Vector3.one * .95f;
            CharacterSkin.Apply(card.figure, skin);
            UiKit.Label(skin.displayName, card.rect, 15, new Vector2(.04f, .02f), new Vector2(.96f, .2f), true, Ink, TextAnchor.MiddleCenter);
            card.statusPlate = UiKit.Panel("Status", card.rect, Color.white, new Vector2(.06f, .8f), new Vector2(.94f, .98f), Jungle.Get("plate_brown"), 1.4f).GetComponent<Image>();
            card.status = UiKit.Label("", card.statusPlate.transform, 14, new Vector2(.04f, .05f), new Vector2(.96f, .95f), true, Color.white, TextAnchor.MiddleCenter);
            var lockPanel = UiKit.Picture("Lock", "lock", card.rect, new Vector2(.62f, .22f), new Vector2(.95f, .5f));
            card.locked = lockPanel.gameObject;
            return card;
        }

        private void PreviewSkin(SkinData skin, bool sound)
        {
            if (skin == null) return;
            bool changed = previewSkin != skin;
            previewSkin = skin;
            if (sound) Play(ShopAudio.Tab);
            CharacterSkin.Apply(previewFigure, skin);
            if (changed && sound) PlayPose(CharacterPose.Jump);
            if (sound) Say(skin.displayName + ": " + skin.description);
            RefreshSkins();
        }

        private void PlayPose(CharacterPose pose)
        {
            bool loop = pose == CharacterPose.Walk || pose == CharacterPose.Run;
            if (pose == CharacterPose.Idle) previewAnimator.Stop();
            else previewAnimator.Play(pose, loop);
        }

        private void RefreshSkins()
        {
            foreach (var card in skinCards)
            {
                var s = card.skin;
                bool owned = SkinManager.Owns(s), worn = SkinManager.IsWorn(s), unlocked = SkinManager.IsUnlocked(s);
                card.status.text = worn ? "Đang sử dụng" : owned ? "Đã sở hữu" : !unlocked ? "Chưa mở khóa" : CurrencyManager.Format(s.price) + " vàng";
                card.statusPlate.color = worn ? new Color32(120, 220, 110, 255) : owned ? new Color32(150, 200, 255, 255) : Color.white;
                card.locked.SetActive(!owned && !unlocked);
                card.frame.color = s == previewSkin ? new Color32(255, 240, 170, 255) : Color.white;
                card.rect.localScale = Vector3.one * (s == previewSkin ? 1.04f : 1);
            }
            var skin = previewSkin;
            if (skin == null) return;
            bool own = SkinManager.Owns(skin), wear = SkinManager.IsWorn(skin), open = SkinManager.IsUnlocked(skin);
            skinTitle.text = skin.displayName;
            skinDescription.text = skin.description + (own ? "" : !open ? "\n" + SkinManager.RequirementText(skin) : "") + "\nChỉ thay đổi ngoại hình, không tăng sức mạnh.";
            skinPriceChip.SetActive(!own);
            skinPrice.text = CurrencyManager.Format(skin.price);
            skinPrice.color = CurrencyManager.CanAfford(skin.price) ? (Color)ShopWidgets.GoldText : new Color32(255, 150, 130, 255);
            skinAction.interactable = !wear && (own || open);
            UiKit.SetText(skinAction, wear ? "Đang sử dụng" : own ? "Trang bị" : !open ? "Chưa mở khóa" : "Mua");
            UiKit.SetStyle(skinAction, wear ? ButtonStyle.Gray : own ? ButtonStyle.Blue : !open ? ButtonStyle.Gray : ButtonStyle.Green);
        }

        private void SkinActionPressed()
        {
            var skin = previewSkin;
            if (skin == null || confirm.activeSelf) return;
            if (SkinManager.Owns(skin)) { EquipWithEffect(skin); return; }
            var check = ShopManager.CheckSkin(skin);
            if (check != PurchaseResult.Ok) { Refuse(check, skin.price); return; }
            ShowConfirm(ShopArt.Get("outfit"), "Mua trang phục\n\"" + skin.displayName + "\" với giá " + CurrencyManager.Format(skin.price) + " vàng?",
                "Còn lại sau khi mua: " + CurrencyManager.Format(CurrencyManager.Gold - skin.price) + " vàng", () => DoBuySkin(skin));
        }

        private void DoBuySkin(SkinData skin)
        {
            var result = ShopManager.BuySkin(skin);
            if (result != PurchaseResult.Ok) { Refuse(result, skin.price); return; }
            Play(ShopAudio.Unlock);
            keeper.Cheer();
            Say("Mở khóa \"" + skin.displayName + "\"! Bấm Trang bị để mặc ngay nhé.");
            coins.Fly(gold.Target, previewStage, skin.price / 20);
            StartCoroutine(UnlockEffect());
            RefreshAll();
        }

        private void EquipWithEffect(SkinData skin)
        {
            if (!SkinManager.Equip(skin)) return;
            Play(ShopAudio.Equip);
            Say("Trông em thật tuyệt! Trang phục mới sẽ xuất hiện trong mọi màn chơi.");
            StartCoroutine(SwapEffect(skin));
            RefreshAll();
        }

        // Outfit unlocked: white flash, sparkles burst around the figure, victory pose.
        private IEnumerator UnlockEffect()
        {
            Sparkles(previewStage, 16, new Color(1, .9f, .4f));
            previewAnimator.Play(CharacterPose.Victory);
            for (float t = 0; t < 1; t += Time.unscaledDeltaTime / .5f)
            {
                previewFlash.color = new Color(1, 1, 1, UiMotion.Reduced ? 0 : .8f * (1 - t));
                yield return null;
            }
            previewFlash.color = new Color(1, 1, 1, 0);
        }

        // Equipping: the figure spins (squashes to 0 width), changes outfit in the middle, sparkles.
        private IEnumerator SwapEffect(SkinData skin)
        {
            previewAnimator.Stop();
            var figure = previewFigure;
            float baseScale = 2.6f;
            if (!UiMotion.Reduced)
                for (float t = 0; t < 1; t += Time.unscaledDeltaTime / .2f) { figure.localScale = new Vector3(baseScale * (1 - t), baseScale * (1 + .1f * t), 1); yield return null; }
            CharacterSkin.Apply(figure, skin);
            Sparkles(previewStage, 10, Color.white);
            if (!UiMotion.Reduced)
                for (float t = 0; t < 1; t += Time.unscaledDeltaTime / .25f) { figure.localScale = new Vector3(baseScale * t, baseScale * (1.1f - .1f * t), 1); yield return null; }
            figure.localScale = Vector3.one * baseScale;
            previewAnimator.Play(CharacterPose.Victory);
        }

        // ================================================================ bag callbacks

        private InventoryUI bag;

        private void OnBagEquip(SkinData skin)
        {
            if (skin == null) return;
            PreviewSkin(skin, false);
            if (SkinManager.Owns(skin) && !SkinManager.IsWorn(skin)) EquipWithEffect(skin);
        }

        private void OnBagInfo(ItemData item)
        {
            if (item == null) return;
            Play(ShopAudio.Tab);
            Say(item.displayName + ": " + item.description + " Dùng ở thanh vật phẩm góc phải khi đang chơi.");
        }

        // ================================================================ confirm dialog

        private GameObject confirm;
        private Text confirmText, confirmNote;
        private Image confirmIcon;
        private Action confirmAction;
        private Button confirmYes;

        private void BuildConfirm()
        {
            var dim = UiKit.Panel("Confirm Overlay", root, new Color(0, 0, 0, .55f), Vector2.zero, Vector2.one);
            dim.GetComponent<Image>().raycastTarget = true;
            confirm = dim.gameObject;
            var safe = UiKit.Panel("Confirm Safe", dim, Color.clear, Vector2.zero, Vector2.one);
            safe.gameObject.AddComponent<ScreenSafeArea>();
            var card = UiKit.Card("Confirm Card", safe, new Vector2(.28f, .17f), new Vector2(.72f, .8f), "Xác nhận", out _);
            confirmIcon = UiKit.Panel("Icon", card, Color.white, new Vector2(.04f, .4f), new Vector2(.3f, .92f), ShopArt.Get("coin")).GetComponent<Image>();
            confirmIcon.preserveAspect = true;
            Ambient.Add(confirmIcon, Ambient.Mode.Bob, 4, 2);
            confirmText = UiKit.Label("", card, 24, new Vector2(.32f, .45f), new Vector2(.97f, .92f), true, Ink, TextAnchor.MiddleCenter);
            confirmNote = UiKit.Label("", card, 18, new Vector2(.05f, .3f), new Vector2(.95f, .42f), false, UiKit.InkSoft, TextAnchor.MiddleCenter);
            confirmYes = ShopWidgets.FancyButton("Đồng ý", card, new Vector2(.05f, .05f), new Vector2(.48f, .26f), () => CloseConfirm(true), ButtonStyle.Green, 24);
            ShopWidgets.FancyButton("Thôi", card, new Vector2(.52f, .05f), new Vector2(.95f, .26f), () => CloseConfirm(false), ButtonStyle.Gray, 24);
            confirm.SetActive(false);
        }

        private void ShowConfirm(Sprite icon, string text, string note, Action yes)
        {
            confirmIcon.sprite = icon;
            confirmText.text = text;
            confirmNote.text = note;
            confirmAction = yes;
            confirmYes.interactable = true;
            confirm.SetActive(true);
            confirm.transform.SetAsLastSibling();
            EventSystem.current?.SetSelectedGameObject(null);
        }

        // The dialog closes on the first tap, so a double tap can never buy twice.
        private void CloseConfirm(bool yes)
        {
            if (!confirm.activeSelf) return;
            var action = confirmAction;
            confirmAction = null;
            confirmYes.interactable = false;
            confirm.SetActive(false);
            if (yes) action?.Invoke();
            else Play(ShopAudio.Tab);
        }

        // ================================================================ open / close

        public void Open(Tab start = Tab.Items)
        {
            StopAllCoroutines();
            root.gameObject.SetActive(true);
            root.SetAsLastSibling();
            coins.BringToFront();
            confirm.SetActive(false);
            CurrencyManager.GoldChanged += OnWalletChanged;
            SaveData.Changed += OnWalletChanged;
            InventoryManager.Changed += OnWalletChanged;
            tab = (Tab)(-1);
            SelectTab(start, false);
            keeper.Greet();
            Say("Chào mừng nhà thám hiểm nhí đến Tiệm đồ của Bác Cú! Em có " + CurrencyManager.Format(CurrencyManager.Gold) + " vàng.");
            Play(ShopAudio.Open);
            music.clip = ShopAudio.Music;
            music.volume = MusicVolume();
            music.mute = sfx.mute = Muted();
            music.Play();
            fade = StartCoroutine(Fade(true));
        }

        public void Close()
        {
            if (!IsOpen) return;
            if (confirm.activeSelf) { CloseConfirm(false); return; }
            CurrencyManager.GoldChanged -= OnWalletChanged;
            SaveData.Changed -= OnWalletChanged;
            InventoryManager.Changed -= OnWalletChanged;
            Play(ShopAudio.Tab);
            if (fade != null) StopCoroutine(fade);
            fade = StartCoroutine(Fade(false));
        }

        // Android back button: close the dialog first, then the shop.
        public void Back() => Close();

        private IEnumerator Fade(bool opening)
        {
            float time = UiMotion.Reduced ? .01f : opening ? .28f : .2f;
            for (float t = 0; t < 1; t += Time.unscaledDeltaTime / time)
            {
                float e = opening ? 1 - (1 - t) * (1 - t) : 1 - t * t;
                group.alpha = e;
                window.localScale = Vector3.one * Mathf.Lerp(.9f, 1, e);
                room.localScale = Vector3.one * Mathf.Lerp(1.06f, 1, e);
                yield return null;
            }
            group.alpha = opening ? 1 : 0;
            window.localScale = room.localScale = Vector3.one;
            if (!opening)
            {
                music.Stop();
                root.gameObject.SetActive(false);
                Closed?.Invoke();
            }
        }

        private void OnWalletChanged() => RefreshAll();
        private void OnWalletChanged(long _) => RefreshAll();

        private void RefreshAll()
        {
            if (!IsOpen) return;
            RefreshCards();
            RefreshDetails();
            RefreshSkins();
            bag.Refresh();
        }

        // ================================================================ helpers

        private void Play(AudioClip clip)
        {
            if (clip == null || sfx == null) return;
            sfx.mute = Muted();
            sfx.PlayOneShot(clip, Mathf.Clamp01(EffectsVolume() * 2.2f));
        }

        private void Say(string text)
        {
            bubbleText.text = text;
            if (bubbleRoutine != null) StopCoroutine(bubbleRoutine);
            if (isActiveAndEnabled && !UiMotion.Reduced) bubbleRoutine = StartCoroutine(PopRect(bubble));
        }

        private static IEnumerator PopRect(RectTransform rect)
        {
            if (rect == null || UiMotion.Reduced) yield break;
            for (float t = 0; t < 1; t += Time.unscaledDeltaTime / .3f)
            {
                rect.localScale = Vector3.one * (1 + .12f * Mathf.Sin(t * Mathf.PI));
                yield return null;
            }
            rect.localScale = Vector3.one;
        }

        private static IEnumerator ShakeRect(RectTransform rect)
        {
            Vector2 origin = rect.anchoredPosition;
            for (float t = 0; t < 1; t += Time.unscaledDeltaTime / .35f)
            {
                rect.anchoredPosition = origin + new Vector2(Mathf.Sin(t * 40) * 8 * (1 - t), 0);
                yield return null;
            }
            rect.anchoredPosition = origin;
        }

        private static void Sparkles(RectTransform parent, int count, Color color)
        {
            if (UiMotion.Reduced) return;
            for (int i = 0; i < count; i++)
            {
                var s = UiKit.Panel("Sparkle Fx", parent, color, new Vector2(.5f, .45f), new Vector2(.5f, .45f), ShopArt.Get("sparkle"));
                s.sizeDelta = Vector2.one * UnityEngine.Random.Range(14f, 30f);
                float a = UnityEngine.Random.Range(0, Mathf.PI * 2), speed = UnityEngine.Random.Range(120f, 260f);
                s.gameObject.AddComponent<FxMotion>().Init(new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * speed, -80, .8f, 180, .3f);
            }
        }
    }
}
