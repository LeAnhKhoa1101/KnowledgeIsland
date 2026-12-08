using System.Collections;
using UnityEngine;
using UnityEngine.UI;

namespace KnowledgeIsland
{
    // Shop integration of the island screen (the "ItemEffectController"): gold rewards with flying coins,
    // the HUD gold counter, the quick item bar and every item effect in stages 1–6, outfits in gameplay,
    // and the shop overlay itself. Items are only taken from the bag when their effect really happens.
    public sealed partial class ForestBridgeScreen : IQuickItemHost
    {
        private ShopUI shop;
        private CoinFx coinFx;
        private GoldCounter hudGold, homeGold;
        private QuickInventoryUI quickBar;
        private RectTransform effectIcons, goldSource, hintBook;
        private Text hintText;

        // round state of the items
        private bool shieldArmed, crystalArmed, charmArmed;
        private int potionsUsed, questionSerial, clockUsedOn = -1, bookUsedOn = -1;
        private RectTransform shieldBubble, crystalAura;
        private RewardManager.StageReward stageReward;
        private int roundGold;

        private static ItemDatabase Db => ItemDatabase.Current;

        // ================================================================ setup (called from Awake)

        private void BuildShopSystems()
        {
            RewardManager.MigrateLegacySave();
            refundedGold = RewardManager.RefundRetiredItems(out refundedPieces);
            coinFx = CoinFx.Create(canvasRect);
            coinFx.CoinArrived = () => { if (Time.unscaledTime - lastCoinSound > .07f) { lastCoinSound = Time.unscaledTime; effectSource.PlayOneShot(ShopAudio.Coin, .6f); } };
            hudGold = GoldCounter.Create(hud, new Vector2(.625f, .878f), new Vector2(.738f, .958f), 22);
            effectIcons = Panel("Active Effects", hud, Color.clear, new Vector2(.625f, .815f), new Vector2(.738f, .872f));
            quickBar = QuickInventoryUI.Create(hud, this);
            quickBar.PlaySound = clip => Sfx(clip);
            quickBar.Show(false);
            BuildHintBook();
            BuildShopIntro();
            shop = ShopUI.Create(canvasRect, coinFx);
            shop.MusicVolume = () => musicVolume;
            shop.EffectsVolume = () => effectsVolume;
            shop.Muted = () => muted;
            shop.Closed += () => { if (home.activeSelf) RefreshHome(); };
            RewardManager.GoldAwarded += OnGoldAwarded;
            CloudSync.Instance.TransactionsRejected += OnTransactionsRejected;
        }

        private float lastCoinSound;
        private int refundedGold, refundedPieces;

        // Shown on the home screen once after the clock left the shop.
        private void ShowRefundNotice()
        {
            if (refundedGold <= 0 || homeNotice == null) return;
            homeNotice.text = "Đồng hồ thời gian đã ngừng bán (mọi màn đã có đếm giờ). Em được hoàn lại " + refundedGold + " vàng cho " + refundedPieces + " đồng hồ.";
            refundedGold = 0;
        }

        private void UnhookShopSystems()
        {
            RewardManager.GoldAwarded -= OnGoldAwarded;
            if (CloudSync.HasInstance) CloudSync.Instance.TransactionsRejected -= OnTransactionsRejected;
        }

        private void OpenShop(ShopUI.Tab tab)
        {
            if (shop == null) return;
            musicSource.Stop();
            shop.Open(tab);
        }

        private void OnTransactionsRejected(int count)
        {
            if (homeNotice != null && home.activeSelf)
                homeNotice.text = "Có " + count + " giao dịch bị hủy vì vàng trên máy chủ không đủ (đã đồng bộ lại số vàng và túi đồ).";
        }

        // ================================================================ gold rewards

        private void OnGoldAwarded(int amount, string label)
        {
            roundGold += amount;
            var target = hudGold != null && hudGold.gameObject.activeInHierarchy ? hudGold.Target : homeGold != null && homeGold.gameObject.activeInHierarchy ? homeGold.Target : null;
            if (target == null) return;
            coinFx.Fly(goldSource, target, amount);
            coinFx.Pulse(target);
            if (!string.IsNullOrEmpty(label) && label.Length > 4) FloatNear(target, label, new Color32(255, 226, 110, 255));
        }

        // Answer counter + gold: +10 per correct answer, +20 for each 3 in a row (EconomyConfig).
        private void CountAnswer(bool right, RectTransform source = null)
        {
            SaveData.AddCounter(right ? "correct" : "wrong");
            if (!right) { RewardManager.WrongAnswer(); return; }
            goldSource = source != null ? source : explorer != null ? explorer : boatRect;
            RewardManager.CorrectAnswer();
        }

        private RectTransform AnswerRect(int choice) => choice >= 0 && choice < answerRects.Length ? answerRects[choice] : null;

        private void StartRoundItems()
        {
            shieldArmed = crystalArmed = charmArmed = false;
            potionsUsed = 0;
            clockUsedOn = bookUsedOn = -1;
            roundGold = 0;
            stageReward = default;
            RewardManager.StartRound();
            RemoveShieldBubble();
            RemoveCrystalAura();
            RefreshEffectIcons();
        }

        private void NewQuestionForItems()
        {
            questionSerial++;
            HideHintBook();
            if (quickBar != null && phase != Phase.Boat) quickBar.Layout(false, QuickBarOnLeft());
        }

        // Stage completion gold (+ lucky charm) and first-time rewards; once per won round.
        private void GrantStageGold(int stars)
        {
            goldSource = explorer != null ? explorer : boatRect;
            stageReward = RewardManager.StageCleared(activeStage, stars, charmArmed);
            if (charmArmed && stageReward.charmBonus > 0)
            {
                InventoryManager.Consume(Db.Item(ItemKind.Charm));
                charmArmed = false;
                RefreshEffectIcons();
            }
        }

        private string GoldLine()
        {
            var r = stageReward;
            string line = "Vàng: +" + r.stageGold + (r.charmBonus > 0 ? " (bùa may mắn +" + r.charmBonus + ")" : "");
            if (r.firstClear > 0) line += " • lần đầu +" + r.firstClear;
            if (r.finalBoss > 0) line += " • Boss cuối +" + r.finalBoss;
            return line + " • Cả lượt: +" + (roundGold) + " vàng";
        }

        // ================================================================ shop introduction (once, after the first won stage)

        private GameObject shopIntro;
        private Text shopIntroText;
        private ShopKeeper shopIntroKeeper;

        private void BuildShopIntro()
        {
            var safe = UiKit.Overlay("Shop Intro Overlay", canvasRect, .6f);
            shopIntro = safe.parent.gameObject;
            var paper = UiKit.Card("Shop Intro Card", safe, new Vector2(.16f, .1f), new Vector2(.84f, .9f), "Tiệm đồ đã mở cửa!", out _);
            var glow = ShopWidgets.Glow(paper, new Color(1, .85f, .4f, .45f), new Vector2(-.02f, .3f), new Vector2(.32f, 1.02f));
            Ambient.Add(glow, Ambient.Mode.Pulse, .06f, 1.8f);
            shopIntroKeeper = ShopKeeper.Build(paper, new Vector2(.15f, .3f), .9f);
            var text = Label("", paper, 23, new Vector2(.31f, .47f), new Vector2(.97f, .96f));
            text.color = BodyText;
            text.alignment = TextAnchor.MiddleLeft;
            text.supportRichText = true;
            shopIntroText = text;
            // the six support items, floating
            var items = ItemDatabase.Current.items;
            for (int i = 0; i < items.Count && i < 6; i++)
            {
                float x = .31f + i * .11f;
                var slot = UiKit.Panel("Intro " + items[i].id, paper, Color.white, new Vector2(x, .27f), new Vector2(x + .1f, .45f), Jungle.Get("tile"), 3.4f);
                var icon = UiKit.Panel("Icon", slot, Color.white, new Vector2(.1f, .1f), new Vector2(.9f, .9f), ShopArt.Icon(items[i])).GetComponent<Image>();
                icon.preserveAspect = true;
                Ambient.Add(icon, Ambient.Mode.Bob, 3, 1.6f, i * .5f);
            }
            UiKit.TextButton("Đến Tiệm đồ", paper, new Vector2(.31f, .05f), new Vector2(.63f, .21f), () => CloseShopIntro(true), ButtonStyle.Green, 24);
            UiKit.TextButton("Để sau", paper, new Vector2(.66f, .05f), new Vector2(.95f, .21f), () => CloseShopIntro(false), ButtonStyle.Gray, 24);
            shopIntro.SetActive(false);
        }

        private bool ShopIntroOpen => shopIntro != null && shopIntro.activeSelf;

        // New players see this after their first won stage; players from an older version after their next win.
        private void MaybeShowShopIntro()
        {
            if (shopIntro == null || SaveData.ShopIntroSeen || phase != Phase.Result || !resultOverlay.activeSelf) return;
            SaveData.ShopIntroSeen = true;
            shopIntroText.text = "Chúc mừng em đã hoàn thành màn chơi!\n"
                + "Mỗi câu trả lời đúng và mỗi màn thắng đều cho em <color=#A0520E><b>vàng</b></color>. "
                + "Em đang có <color=#A0520E><b>" + CurrencyManager.Format(CurrencyManager.Gold) + " vàng</b></color>.\n"
                + "Hãy ghé <b>Tiệm đồ của Bác Cú</b> để đổi vàng lấy đồ hỗ trợ: khiên bảo vệ, sách gợi ý, bình hồi phục, tinh thể sức mạnh…";
            shopIntro.transform.SetAsLastSibling();
            shopIntro.SetActive(true);
            shopIntroKeeper.Greet();
            Sfx(ShopAudio.Unlock);
        }

        private void CloseShopIntro(bool openShop)
        {
            if (shopIntro == null) return;
            shopIntro.SetActive(false);
            if (openShop) OpenShop(ShopUI.Tab.Items);
        }

        // ================================================================ quick bar host

        private bool InRound => started && !GameplayPaused && (phase == Phase.Learning || phase == Phase.Boss || phase == Phase.Boat);

        // A question is on screen, still open and not being animated.
        private bool QuestionLive
        {
            get
            {
                if (!InRound || current == null) return false;
                if (phase == Phase.Learning) return !answered && !failed && !animating;
                if (phase == Phase.Boss) return fight != null && !fight.Over && !animating;
                return !boatEnded;
            }
        }

        public bool IsAvailableHere(ItemData item)
        {
            if (item == null || phase == Phase.Home || phase == Phase.Result) return false;
            bool boss = phase == Phase.Boss || phase == Phase.BossIntro;
            bool boatPhase = phase == Phase.Boat;
            switch (item.kind)
            {
                case ItemKind.Clock: return boss || (phase == Phase.Learning && Stage.secondsPerQuestion > 0);
                case ItemKind.Crystal: return boss;
                case ItemKind.Shield:
                case ItemKind.Book:
                case ItemKind.Potion:
                case ItemKind.Charm: return boss || boatPhase || phase == Phase.Learning;
                default: return false;
            }
        }

        public bool IsActive(ItemData item)
        {
            if (item == null) return false;
            switch (item.kind)
            {
                case ItemKind.Shield: return shieldArmed;
                case ItemKind.Crystal: return crystalArmed;
                case ItemKind.Charm: return charmArmed;
                case ItemKind.Clock: return clockUsedOn == questionSerial && timerActive;
                case ItemKind.Book: return bookUsedOn == questionSerial && hintBook != null && hintBook.gameObject.activeSelf;
                default: return false;
            }
        }

        public bool CanUse(ItemData item, out string reason)
        {
            reason = "";
            if (item == null) return false;
            if (InventoryManager.Count(item) <= 0) { reason = "Em chưa có món này. Mua ở Tiệm đồ nhé!"; return false; }
            if (!InRound) { reason = "Chỉ dùng được khi đang chơi."; return false; }
            switch (item.kind)
            {
                case ItemKind.Clock:
                    if (clockUsedOn == questionSerial) { reason = "Mỗi câu chỉ dùng đồng hồ 1 lần."; return false; }
                    if (!QuestionLive || !timerActive || timerLeft <= 0) { reason = "Chỉ dùng khi câu hỏi đang đếm ngược."; return false; }
                    return true;
                case ItemKind.Shield:
                    if (shieldArmed) { reason = "Khiên đang bật rồi."; return false; }
                    if (phase == Phase.Boat ? boatEnded : !QuestionLive && phase != Phase.Learning) { reason = "Chờ câu hỏi tiếp theo nhé."; return false; }
                    if (phase == Phase.Learning && (failed || current == null)) { reason = "Chờ câu hỏi tiếp theo nhé."; return false; }
                    return true;
                case ItemKind.Book:
                    if (bookUsedOn == questionSerial) { reason = "Mỗi câu chỉ mở sách 1 lần."; return false; }
                    if (!QuestionLive) { reason = "Chỉ dùng khi đang có câu hỏi."; return false; }
                    return true;
                case ItemKind.Charm:
                    if (charmArmed) { reason = "Bùa may mắn đang có hiệu lực (không cộng dồn)."; return false; }
                    if (stageReward.Total > 0 || resultRecorded) { reason = "Lượt chơi đã kết thúc."; return false; }
                    return true;
                case ItemKind.Potion:
                    if (item.maxPerRound > 0 && potionsUsed >= item.maxPerRound) { reason = "Mỗi màn dùng tối đa " + item.maxPerRound + " bình."; return false; }
                    if (LostTurns() <= 0) { reason = "Em chưa mất lượt nào."; return false; }
                    if (phase == Phase.Learning ? failed : phase == Phase.Boss ? fight == null || fight.Over : boatEnded) { reason = "Lượt chơi đã kết thúc."; return false; }
                    return true;
                case ItemKind.Crystal:
                    if (phase != Phase.Boss) { reason = "Chỉ dùng trong trận Boss."; return false; }
                    if (crystalArmed) { reason = "Tinh thể đang tích năng lượng rồi."; return false; }
                    if (fight == null || fight.Over) { reason = "Trận đấu đã kết thúc."; return false; }
                    return true;
            }
            return false;
        }

        private int LostTurns()
        {
            if (phase == Phase.Learning) return mistakes;
            if (phase == Phase.Boss) return fight != null ? fight.MaxHearts - fight.Hearts : 0;
            if (phase == Phase.Boat) return boat.lives - boatLives;
            return 0;
        }

        public bool Use(ItemData item)
        {
            if (!CanUse(item, out _)) return false;
            switch (item.kind)
            {
                case ItemKind.Clock:
                    if (!InventoryManager.Consume(item)) return false;
                    clockUsedOn = questionSerial;
                    timerLeft += Mathf.Max(1, item.value);
                    timerTotal = Mathf.Max(timerTotal, timerLeft);
                    UpdateTimerUI();
                    Sfx(ShopAudio.Clock);
                    StartCoroutine(Pop(timerTrack, .35f));
                    ItemFlash(timerTrack, item, "+" + item.value + " giây");
                    status.text = "Đồng hồ thời gian: thêm " + item.value + " giây!";
                    break;
                case ItemKind.Shield:
                    shieldArmed = true;   // taken from the bag only when it breaks
                    AddShieldBubble();
                    Sfx(ShopAudio.Shield);
                    status.text = phase == Phase.Boat ? "Khiên bảo vệ đã bật: chặn một lần va chạm!" : phase == Phase.Boss ? "Khiên bảo vệ đã bật: chặn một đòn phản công!" : "Khiên bảo vệ đã bật: chặn một lần trả lời sai!";
                    break;
                case ItemKind.Book:
                    if (!InventoryManager.Consume(item)) return false;
                    bookUsedOn = questionSerial;
                    ShowHintBook(HintBook.Strategy(current.Prompt, current.CorrectText, current.Hint));
                    Sfx(ShopAudio.Book);
                    break;
                case ItemKind.Charm:
                    charmArmed = true;    // taken from the bag only when the win gold is doubled
                    Sfx(ShopAudio.Charm);
                    ItemFlash(hudGold.Target, item, "Vàng ×2 khi thắng!");
                    status.text = "Bùa may mắn: thắng màn này sẽ nhận gấp đôi vàng hoàn thành!";
                    break;
                case ItemKind.Potion:
                    if (!InventoryManager.Consume(item)) return false;
                    potionsUsed++;
                    if (phase == Phase.Learning) { mistakes = Mathf.Max(0, mistakes - 1); UpdateLearningLabels(); }
                    else if (phase == Phase.Boss) { fight.RestoreHeart(); SetHearts(fight.Hearts, fight.MaxHearts); }
                    else { boatLives = Mathf.Min(boat.lives, boatLives + 1); SetHearts(boatLives, boat.lives); }
                    Sfx(ShopAudio.Potion);
                    StartCoroutine(HealEffect());
                    status.text = "Bình hồi phục: lấy lại 1 lượt! (đã dùng " + potionsUsed + "/" + item.maxPerRound + " bình màn này)";
                    break;
                case ItemKind.Crystal:
                    crystalArmed = true;  // taken from the bag only when a correct answer hits the boss
                    AddCrystalAura();
                    Sfx(ShopAudio.Crystal);
                    status.text = "Tinh thể sức mạnh đang tích năng lượng: trả lời đúng để gây gấp đôi sát thương!";
                    break;
            }
            RefreshEffectIcons();
            return true;
        }

        // ================================================================ effects triggered by gameplay

        // Learning phase: a wrong answer / timeout while the shield is on. Returns true when blocked.
        private bool ShieldBlocks(RectTransform where)
        {
            if (!shieldArmed) return false;
            shieldArmed = false;
            InventoryManager.Consume(Db.Item(ItemKind.Shield));
            Sfx(ShopAudio.ShieldBreak);
            BreakShieldBubble();
            FloatText(where != null ? where : explorer, "Khiên đã chặn!", new Color32(170, 220, 255, 255));
            RefreshEffectIcons();
            return true;
        }

        // Boss: damage multiplier of the next correct answer (consumes the crystal).
        private int CrystalMultiplier()
        {
            if (!crystalArmed) return 1;
            crystalArmed = false;
            InventoryManager.Consume(Db.Item(ItemKind.Crystal));
            RemoveCrystalAura();
            RefreshEffectIcons();
            Sfx(ShopAudio.CrystalHit);
            return Mathf.Max(2, Db.Item(ItemKind.Crystal).value);
        }

        private void RefreshEffectIcons()
        {
            if (effectIcons == null) return;
            for (int i = effectIcons.childCount - 1; i >= 0; i--) Destroy(effectIcons.GetChild(i).gameObject);
            int n = 0;
            foreach (var kind in new[] { ItemKind.Shield, ItemKind.Crystal, ItemKind.Charm })
            {
                bool on = kind == ItemKind.Shield ? shieldArmed : kind == ItemKind.Crystal ? crystalArmed : charmArmed;
                if (!on) continue;
                var icon = UiKit.Panel("Effect " + kind, effectIcons, Color.white, new Vector2(n * .34f, 0), new Vector2(n * .34f + .32f, 1), ShopArt.Icon(Db.Item(kind))).GetComponent<Image>();
                icon.preserveAspect = true;
                Ambient.Add(icon, Ambient.Mode.Pulse, .1f, 4, n);
                n++;
            }
            if (quickBar != null) quickBar.Refresh(false);
        }

        // ---------------------------------------------------------------- visuals

        private RectTransform Holder => phase == Phase.Boat ? boatRect : explorer;

        private void AddShieldBubble()
        {
            RemoveShieldBubble();
            var holder = Holder;
            if (holder == null) return;
            shieldBubble = Panel("Shield Bubble", holder, new Color(.55f, .8f, 1f, .55f), new Vector2(.5f, .5f), new Vector2(.5f, .5f), ShopArt.Get("glow"));
            shieldBubble.sizeDelta = phase == Phase.Boat ? new Vector2(150, 170) : new Vector2(110, 130);
            var ring = Panel("Ring", shieldBubble, new Color(.7f, .9f, 1f, .35f), new Vector2(.12f, .12f), new Vector2(.88f, .88f), Shapes.Circle);
            ring.gameObject.AddComponent<Outline>().effectColor = new Color(.85f, .95f, 1f, .9f);
            Ambient.Add(shieldBubble, Ambient.Mode.Pulse, .05f, 3);
            if (!reduceMotion) StartCoroutine(GrowIn(shieldBubble));
        }

        private void BreakShieldBubble()
        {
            if (shieldBubble == null) return;
            Burst(shieldBubble, new Color(.7f, .9f, 1f), 14, Shapes.Triangle);
            StartCoroutine(CameraShake(.15f, 3));
            RemoveShieldBubble();
        }

        private void RemoveShieldBubble()
        {
            if (shieldBubble != null) Destroy(shieldBubble.gameObject);
            shieldBubble = null;
        }

        private void AddCrystalAura()
        {
            RemoveCrystalAura();
            if (explorer == null) return;
            crystalAura = Panel("Crystal Aura", explorer, new Color(1, .5f, 1, .7f), new Vector2(.5f, .5f), new Vector2(.5f, .5f), ShopArt.Get("glow"));
            crystalAura.sizeDelta = new Vector2(120, 140);
            crystalAura.SetAsFirstSibling();
            Ambient.Add(crystalAura, Ambient.Mode.Pulse, .18f, 6);
            var gem = Panel("Crystal", explorer, Color.white, new Vector2(.5f, .5f), new Vector2(.5f, .5f), ShopArt.Get("crystal"));
            gem.sizeDelta = new Vector2(30, 30);
            gem.anchoredPosition = new Vector2(30, 52);
            gem.SetParent(crystalAura, true);
            Ambient.Add(gem, Ambient.Mode.Bob, 5, 3);
            if (!reduceMotion) StartCoroutine(ChargeSparks());
        }

        private IEnumerator ChargeSparks()
        {
            for (int i = 0; i < 4 && crystalAura != null; i++)
            {
                Burst(explorer, new Color(1, .6f, 1), 6, ShopArt.Get("sparkle"));
                yield return Wait(.12f);
            }
        }

        private void RemoveCrystalAura()
        {
            if (crystalAura != null) Destroy(crystalAura.gameObject);
            crystalAura = null;
        }

        private IEnumerator HealEffect()
        {
            var holder = Holder;
            if (holder == null) yield break;
            var glow = Panel("Heal Glow", holder, new Color(.4f, 1, .5f, 0), new Vector2(.5f, .5f), new Vector2(.5f, .5f), ShopArt.Get("glow"));
            glow.sizeDelta = new Vector2(130, 150);
            FloatText(holder, "+1 lượt", new Color32(150, 255, 160, 255));
            Burst(holder, new Color(.5f, 1, .6f), 10, ShopArt.Get("sparkle"));
            yield return Tween(.6f, p => glow.GetComponent<Image>().color = new Color(.4f, 1, .5f, Mathf.Sin(p * Mathf.PI) * .8f));
            Destroy(glow.gameObject);
        }

        private IEnumerator GrowIn(RectTransform rect)
        {
            yield return Tween(.25f, p => { if (rect != null) rect.localScale = Vector3.one * Mathf.Lerp(.3f, 1, p); });
            if (rect != null) rect.localScale = Vector3.one;
        }

        // Icon of the item pops up over a HUD element with a short caption.
        private void ItemFlash(RectTransform anchor, ItemData item, string caption)
        {
            if (anchor == null) return;
            var icon = Panel("Item Flash", bubbleLayer, Color.white, new Vector2(.5f, .5f), new Vector2(.5f, .5f), ShopArt.Icon(item));
            icon.GetComponent<Image>().preserveAspect = true;
            icon.sizeDelta = new Vector2(70, 70);
            icon.anchoredPosition = bubbleLayer.InverseTransformPoint(anchor.TransformPoint(anchor.rect.center));
            var label = Label(caption, icon, 24, new Vector2(-1.2f, -.7f), new Vector2(2.2f, -.05f), true);
            label.alignment = TextAnchor.MiddleCenter;
            label.color = new Color32(255, 236, 140, 255);
            UiKit.AddOutline(label, new Color(0, 0, 0, .7f), 2);
            icon.gameObject.AddComponent<FxMotion>().Init(new Vector2(0, reduceMotion ? 0 : 60), 0, 1.3f, 0, .6f);
        }

        private void FloatNear(RectTransform anchor, string text, Color color)
        {
            var label = Label(text, bubbleLayer, 22, new Vector2(.5f, .5f), new Vector2(.5f, .5f), true);
            label.rectTransform.sizeDelta = new Vector2(340, 40);
            label.rectTransform.anchoredPosition = (Vector2)bubbleLayer.InverseTransformPoint(anchor.TransformPoint(anchor.rect.center)) + new Vector2(0, -50);
            label.alignment = TextAnchor.MiddleCenter;
            label.color = color;
            UiKit.AddOutline(label, new Color(0, 0, 0, .7f), 2);
            label.gameObject.AddComponent<FxMotion>().Init(new Vector2(0, reduceMotion ? 0 : -30), 0, 1.4f, 0, .6f);
        }

        // ---------------------------------------------------------------- the wisdom book popup

        private void BuildHintBook()
        {
            hintBook = UiKit.Panel("Wisdom Book", hud, Color.white, new Vector2(.22f, .26f), new Vector2(.78f, .5f), Jungle.Get("paper"), 3f);
            hintBook.GetComponent<Image>().raycastTarget = true;
            var glow = UiKit.Panel("Magic Light", hintBook, new Color(1, .9f, .5f, .55f), new Vector2(-.05f, -.2f), new Vector2(1.05f, 1.2f), ShopArt.Get("glow"));
            glow.SetAsFirstSibling();
            Ambient.Add(glow, Ambient.Mode.Pulse, .06f, 2);
            var icon = UiKit.Panel("Book", hintBook, Color.white, new Vector2(.02f, .15f), new Vector2(.17f, .85f), ShopArt.Get("book")).GetComponent<Image>();
            icon.preserveAspect = true;
            Ambient.Add(icon, Ambient.Mode.Bob, 3, 2);
            UiKit.Label("Sách thông thái gợi ý:", hintBook, 18, new Vector2(.19f, .66f), new Vector2(.88f, .94f), true, UiKit.Title);
            hintText = UiKit.Label("", hintBook, 24, new Vector2(.19f, .08f), new Vector2(.97f, .68f), true, UiKit.Ink);
            UiKit.IconButton("icon_close", hintBook, new Vector2(.9f, .66f), new Vector2(.99f, .98f), HideHintBook);
            hintBook.gameObject.SetActive(false);
        }

        private void ShowHintBook(string hint)
        {
            hintText.text = hint;
            hintBook.gameObject.SetActive(true);
            hintBook.SetAsLastSibling();
            if (!reduceMotion) StartCoroutine(OpenBook());
            Burst(hintBook, new Color(1, .9f, .5f), 8, ShopArt.Get("sparkle"), true);
        }

        // The book "opens": the panel unfolds horizontally.
        private IEnumerator OpenBook()
        {
            yield return Tween(.3f, p => { if (hintBook != null) hintBook.localScale = new Vector3(Mathf.SmoothStep(0, 1, p), 1, 1); });
            if (hintBook != null) hintBook.localScale = Vector3.one;
        }

        private void HideHintBook()
        {
            if (hintBook != null) { hintBook.gameObject.SetActive(false); hintBook.localScale = Vector3.one; }
        }

        // ---------------------------------------------------------------- outfits and poses in gameplay

        private void ExplorerPose(CharacterPose pose, bool loop = false)
        {
            if (explorer == null) return;
            var animator = explorer.GetComponent<CharacterAnimator>();
            if (animator == null) return;
            if (pose == CharacterPose.Idle) animator.Stop();
            else animator.Play(pose, loop);
        }

        // The quick bar never covers the explorer: it moves to the left edge when the explorer stands on the right.
        private bool QuickBarOnLeft() => phase != Phase.Boat && explorer != null && explorer.anchorMin.x > .6f;

        // HUD pieces of the shop follow the gameplay layout (boat stage: right column).
        private void LayoutShopHud(bool boatMode)
        {
            if (hudGold == null) return;
            SetAnchors(hudGold.Target, boatMode ? new Vector2(.72f, .775f) : new Vector2(.625f, .878f), boatMode ? new Vector2(.85f, .845f) : new Vector2(.738f, .958f));
            SetAnchors(effectIcons, boatMode ? new Vector2(.86f, .775f) : new Vector2(.625f, .815f), boatMode ? new Vector2(.975f, .845f) : new Vector2(.738f, .872f));
            quickBar.Layout(boatMode, QuickBarOnLeft());
            quickBar.Show(true);
        }
    }
}
