using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace KnowledgeIsland
{
    // Boss battles for stages 1–5: one shared fight loop (BossFight), five different bosses.
    //   Correct answer  -> the explorer throws a knowledge star (boss loses HP)
    //   Wrong / timeout -> the boss attacks in its own way (explorer loses a heart) and the right answer is shown
    // Boss questions always use the stage difficulty + 2 (QuestionBank.BossDifficulty).
    public sealed partial class ForestBridgeScreen
    {
        private BossFight fight;
        private RectTransform bossRoot, bossBody;
        private readonly List<Image> bossImages = new List<Image>();
        private readonly List<Color> bossColors = new List<Color>();
        private RectTransform crocJaw, spiderThread, vultureWingLeft, vultureWingRight;
        private readonly List<RectTransform> marchingAnts = new List<RectTransform>();
        private Vector2 bossHome, explorerBattle;
        private int bossQuestionNumber, antHitsInRow, bossLearningFirstTry;
        private bool pendingWeb, answersSwapped, crocWarned, highFlight;
        private readonly GameObject[] webs = new GameObject[4];
        private readonly int[] webTaps = new int[4];

        private BossTuning Boss => bosses[activeStage];

        // ================================================================ flow

        private void EnterBossIntro(bool fromCheckpoint)
        {
            StopAllCoroutines();
            ClearAnswerBubble();
            phase = Phase.BossIntro;
            started = failed = animating = paused = false;
            ResetRoundRewards();
            effectSource.Stop();
            if (fromCheckpoint)
            {
                StartRoundItems();
                // Retry or "Đấu boss ngay": the learning phase stays done, only the boss restarts.
                bossLearningFirstTry = Mathf.Max(0, Checkpoint(activeStage) - 1);
                deck = new QuestionDeck(System.Environment.TickCount ^ (activeStage * 104729));
                BuildWorld(activeStage);
                SetGameplayHud(false);
                ApplyLearningCompleteState();
            }
            else bossLearningFirstTry = learningFirstTry;
            learningCorrect = Stage.questionCount;
            progressLabel.gameObject.SetActive(false);
            mistakesLabel.gameObject.SetActive(false);
            StopTimer(true);
            HideWebs();
            BuildBoss(activeStage);
            fight = new BossFight(Boss.bossHp, Boss.playerHearts, Boss.damagePerCorrect, Boss.comboBonus);
            SetHearts(fight.Hearts, fight.MaxHearts);
            bossPanel.gameObject.SetActive(true);
            bossNameLabel.text = Boss.bossName;
            UpdateBossHp();
            questionLabel.text = Boss.bossName + " xuất hiện!";
            LayoutAnswers(Boss.optionCount);
            for (int i = 0; i < visibleAnswers; i++) { answerLabels[i].text = "?"; answerRects[i].GetComponent<Image>().color = AnswerIdle; }
            SetAnswersInteractable(false);
            status.text = "Trả lời đúng để tấn công, trả lời sai thì boss phản công.";
            musicSource.Stop();
            Sfx(roarClip);
            StartCoroutine(BossEntrance());
            ShowGuide("Boss: " + Boss.bossName, BossInstructions(activeStage), "Bắt đầu đấu boss", StartBoss);
        }

        private string BossInstructions(int stage)
        {
            var b = bosses[stage];
            string common = "Trả lời đúng: ném ngôi sao tri thức, boss mất máu.\nTrả lời sai hoặc hết giờ: boss phản công, em mất 1 tim.\nBoss có " + b.bossHp + " máu, em có " + b.playerHearts + " tim, mỗi câu " + Mathf.RoundToInt(b.secondsPerQuestion) + " giây.\n";
            string level = "\nCâu hỏi boss khó hơn 2 cấp: " + QuestionBank.Describe(QuestionBank.BossDifficulty(stages[stage].difficulty)) + ".";
            switch (stage)
            {
                case 0: return common + "Cá sấu bơi qua lại dưới sông. Khi nó há miệng là sắp hết giờ, nhanh lên nhé!" + level;
                case 1: return common + "Nhện phun tơ khi em trả lời sai: lần sau mạng nhện phủ lên đáp án, chạm " + b.webTapsToClear + " lần để gỡ (được thêm " + Mathf.RoundToInt(b.webExtraSeconds) + " giây)." + level;
                case 2: return common + "Tinh tinh đu dây và ném chuối. Giữa chừng nó rung dây làm các đáp án đổi chỗ: nhìn kỹ trước khi chạm!" + level;
                case 3: return common + "Kiến chúa sai đàn kiến hành quân về phía em: thanh thời gian chính là đàn kiến. Mỗi lần bị tấn công, đàn kiến đi nhanh hơn; trả lời đúng để chúng chậm lại." + level;
                default: return common + "Kền kền mẹ bổ nhào khi em sai. Đúng liên tiếp tạo chuỗi: từ câu đúng thứ hai liên tiếp, sát thương tăng thêm " + b.comboBonus + ". Cứ " + b.highFlightEvery + " câu, kền kền bay cao và thời gian ngắn hơn." + level;
            }
        }

        private void StartBoss()
        {
            phase = Phase.Boss;
            started = true;
            bossQuestionNumber = antHitsInRow = 0;
            pendingWeb = false;
            PlayMusic(bossMusic);
            NextBossQuestion();
        }

        private void NextBossQuestion()
        {
            if (phase != Phase.Boss) return;
            bossQuestionNumber++;
            animating = false;
            NewQuestionForItems();
            answersSwapped = crocWarned = highFlight = false;
            HideWebs();
            current = deck.Next(QuestionBank.BossDifficulty(Stage.difficulty), Boss.optionCount);
            ShowQuestionText("Câu boss " + bossQuestionNumber + "  •  ");
            SetAnswersInteractable(true);
            float seconds = Boss.secondsPerQuestion;
            string note = "Trả lời đúng để tấn công " + Boss.bossName + "!";
            switch (activeStage)
            {
                case 0:
                    SetCrocMouth(0);
                    break;
                case 1:
                    if (pendingWeb)
                    {
                        CoverWithWebs();
                        seconds += Boss.webExtraSeconds;
                        note = "Mạng nhện phủ đáp án! Chạm " + Boss.webTapsToClear + " lần để gỡ.";
                        pendingWeb = false;
                    }
                    break;
                case 3:
                    seconds = BossRules.AntMarchSeconds(Boss.secondsPerQuestion, antHitsInRow, Boss.speedupAfterHit, Boss.minimumSeconds);
                    if (antHitsInRow > 0) note = "Đàn kiến đi nhanh hơn! Trả lời đúng để chúng chậm lại.";
                    PlaceMarch(0);
                    break;
                case 4:
                    highFlight = BossRules.VultureHighFlight(bossQuestionNumber, Boss.highFlightEvery);
                    if (highFlight)
                    {
                        seconds *= Boss.highFlightTimeScale;
                        note = "Kền kền bay cao! Thời gian ngắn hơn, nhanh tay nào!";
                    }
                    else if (fight.Streak >= 1 && Boss.comboBonus > 0) note = "Chuỗi đúng! Câu đúng tiếp theo gây " + fight.NextDamage + " sát thương.";
                    StartCoroutine(MoveBossHome(highFlight ? new Vector2(.05f, .07f) : Vector2.zero));
                    break;
            }
            status.text = note;
            StartTimer(seconds);
        }

        private void BossAnswer(int choice)
        {
            if (phase != Phase.Boss || animating || GameplayPaused || fight == null || fight.Over) return;
            if (webs[choice] != null && webs[choice].activeSelf) return;
            bool right = choice == current.CorrectIndex;
            CountAnswer(right, AnswerRect(choice));
            ShowAnswerBubble(choice, right);
            if (right) StartCoroutine(BossCorrect(choice));
            else StartCoroutine(BossWrong(choice));
        }

        private void BossTimeout()
        {
            if (phase != Phase.Boss || animating || fight == null || fight.Over) return;
            CountAnswer(false);
            StartCoroutine(BossWrong(-1));
        }

        private IEnumerator BossCorrect(int choice)
        {
            animating = true;
            StopTimer(false);
            SetAnswersInteractable(false);
            MarkAnswer(choice, true);
            Sfx(attackClip);
            int multiplier = CrystalMultiplier();   // power crystal: only a correct answer releases it
            int damage = fight.AnswerCorrect(multiplier);
            antHitsInRow = 0;
            status.text = multiplier > 1 ? "Tinh thể sức mạnh! Đòn tấn công gây " + damage + " sát thương!"
                : damage > 1 ? "Chuỗi đúng! Ngôi sao tri thức gây " + damage + " sát thương!" : "Chính xác! Ngôi sao tri thức trúng " + Boss.bossName + "!";
            ExplorerPose(CharacterPose.Attack);
            if (multiplier > 1)
            {
                // charge, cast, impact: a big magic crystal flies to the boss
                Burst(explorer, new Color(1, .55f, 1), 12, ShopArt.Get("sparkle"));
                yield return Wait(.25f);
                yield return Projectile(explorer, bossBody, Color.white, ShopArt.Get("crystal"), new Vector2(80, 80), .5f, 90, 720);
                Burst(bossBody, new Color(1, .5f, 1), 22, ShopArt.Get("sparkle"));
                StartCoroutine(CameraShake(.35f, 8));
            }
            else yield return Projectile(explorer, bossBody, Gold, Shapes.Star, new Vector2(46, 46), .45f, 60, 540);
            Sfx(bossHurtClip);
            Burst(bossBody, Gold, 12, Shapes.Star);
            FloatText(bossBody, "-" + damage, new Color32(255, 230, 120, 255));
            StartCoroutine(FlashBoss());
            if (activeStage == 3) PlaceMarch(0);
            yield return BossHurtMove();
            UpdateBossHp();
            yield return Wait(.35f);
            if (fight.BossDefeated) yield return BossWin();
            else NextBossQuestion();
        }

        private IEnumerator BossWrong(int choice)
        {
            animating = true;
            StopTimer(false);
            SetAnswersInteractable(false);
            HideWebs();
            if (choice >= 0) MarkAnswer(choice, false);
            int right = current.CorrectIndex;
            answerLabels[right].text = current.Options[right] + " — Đáp án đúng";
            answerRects[right].GetComponent<Image>().color = AnswerRight;
            status.text = (choice < 0 ? "Hết giờ! " : "Chưa đúng! ") + "Đáp án đúng là " + current.CorrectText + ". " + current.Hint;
            bool blocked = shieldArmed;   // protection shield takes this counter-attack
            if (blocked) fight.AnswerWrongBlocked(); else fight.AnswerWrong();
            antHitsInRow++;
            // Wind-up first, so the child sees the attack coming; damage lands exactly on impact.
            yield return BossTelegraph();
            yield return BossAttack();
            if (blocked)
            {
                ShieldBlocks(explorer);
                status.text += " Khiên bảo vệ đã chặn đòn phản công!";
            }
            else
            {
                Sfx(playerHurtClip);
                FloatText(explorer, "-1 tim", new Color32(255, 150, 150, 255));
                StartCoroutine(Shake(explorer, .35f, 8));
                StartCoroutine(FlashExplorer());
                StartCoroutine(CameraShake(.25f, 5));
            }
            SetHearts(fight.Hearts, fight.MaxHearts);
            if (activeStage == 1) pendingWeb = true;
            yield return Wait(1.6f);
            if (fight.PlayerDefeated) yield return BossLose();
            else NextBossQuestion();
        }

        private IEnumerator BossWin()
        {
            phase = Phase.Result;
            StopTimer(true);
            musicSource.Stop();
            yield return BossDefeated();
            yield return BossRunsAway();
            int firstTry = bossLearningFirstTry + fight.Correct;
            int total = Stage.questionCount + fight.Asked;
            int stars = ProgressRules.Stars(true, firstTry, total);
            RecordWin(stars, ScoreFor(firstTry, fight.Hearts, stars));
            Sfx(completeClip);
            Burst(explorer, Gold, 18, Shapes.Star);
            yield return ExplorerCheer();
            string summary = "Thử thách: đúng lần đầu " + bossLearningFirstTry + "/" + Stage.questionCount
                + "\nĐánh boss: đúng " + fight.Correct + "/" + fight.Asked + " câu • còn " + fight.Hearts + "/" + fight.MaxHearts + " tim"
                + "\n" + stars + "/3 sao • +" + awardedXp + " XP • " + ScoreLine()
                + "\n" + GoldLine();
            string message = stars == 3 ? "Xuất sắc! " + Boss.bossName + " đã bỏ chạy!" : Boss.bossName + " đã bỏ chạy! Chơi lại để giành 3 sao nhé.";
            if (awardedXp == 0) message = "Luyện tập để cải thiện sao! Màn đã nhận XP lần đầu.";
            ShowWinPanel("Hoàn thành màn " + (activeStage + 1) + "!", stars, summary, message, PrepareLearning);
        }

        private IEnumerator BossLose()
        {
            phase = Phase.Result;
            StopTimer(true);
            musicSource.Stop();
            Sfx(failureClip);
            ExplorerPose(CharacterPose.Defeat);
            yield return BossCelebrate();
            ShowResultPanel(Boss.bossName + " thắng lượt này!", 0,
                "Đánh boss: đúng " + fight.Correct + "/" + fight.Asked + " câu • " + Boss.bossName + " còn " + fight.BossHp + "/" + fight.MaxBossHp + " máu",
                "Đừng nản! Đấu lại boss ngay, không cần làm lại phần thử thách.",
                "Đấu lại boss", () => EnterBossIntro(true), "Chơi lại cả màn", PrepareLearning);
        }

        private void UpdateBossHp()
        {
            float fraction = fight.BossHp / (float)fight.MaxBossHp;
            bossHpFill.anchorMax = new Vector2(Mathf.Max(.001f, fraction), 1);
            bossHpFill.gameObject.SetActive(fight.BossHp > 0);
            bossHpLabel.text = "Máu " + fight.BossHp + "/" + fight.MaxBossHp;
        }

        // ================================================================ per-frame boss behaviour

        // Called while the answer timer runs (not while paused or animating).
        private void BossTick()
        {
            if (fight == null || animating) return;
            float fraction = timerTotal > 0 ? timerLeft / timerTotal : 0;
            switch (activeStage)
            {
                case 0:
                    if (fraction < .35f)
                    {
                        SetCrocMouth(1);
                        if (!crocWarned) { crocWarned = true; status.text = "Cá sấu há miệng rồi — nhanh lên!"; }
                    }
                    break;
                case 2:
                    if (!answersSwapped && 1 - fraction >= Boss.swapAtFraction)
                    {
                        answersSwapped = true;
                        StartCoroutine(SwapAnswers());
                    }
                    break;
                case 3:
                    PlaceMarch(1 - fraction);
                    break;
            }
        }

        // Idle movement (none with reduced motion, frozen while paused).
        private void BossIdle()
        {
            if (bossBody == null || reduceMotion || GameplayPaused) return;
            float t = Time.unscaledTime;
            switch (activeStage)
            {
                case 0:
                    // swims to and fro; while calm it chomps lazily (the wide-open mouth is the time warning)
                    bossBody.anchoredPosition = new Vector2(Mathf.Sin(t * .8f) * 24, Mathf.Sin(t * 2.2f) * 3);
                    // turns smoothly at each end of its swim (no instant flip)
                    bossBody.localScale = new Vector3(Mathf.Clamp(Mathf.Cos(t * .8f) * 3, -1, 1), 1, 1);
                    if (!crocWarned && !animating) SetCrocMouth(.1f + .14f * Mathf.Max(0, Mathf.Sin(t * 2.6f)));
                    break;
                case 1:
                    bossBody.anchoredPosition = new Vector2(Mathf.Sin(t * .7f) * 6, Mathf.Sin(t * 1.4f) * 12);
                    break;
                case 2:
                    // swings on the vine and hops
                    bossBody.localRotation = Quaternion.Euler(0, 0, Mathf.Sin(t * 1.6f) * 9);
                    bossBody.anchoredPosition = new Vector2(0, Mathf.Abs(Mathf.Sin(t * 2.2f)) * 9);
                    break;
                case 3:
                    bossBody.localScale = Vector3.one * (1 + Mathf.Sin(t * 2.4f) * .03f);
                    break;
                default:
                    bossBody.anchoredPosition = new Vector2(Mathf.Sin(t * .9f) * 18, Mathf.Sin(t * 1.8f) * 8);
                    if (vultureWingLeft != null)
                    {
                        float flap = Mathf.Sin(t * 7) * 18;
                        vultureWingLeft.localRotation = Quaternion.Euler(0, 0, 30 + flap);
                        vultureWingRight.localRotation = Quaternion.Euler(0, 0, -30 - flap);
                    }
                    break;
            }
        }

        // ================================================================ boss-specific mechanics

        private void SetCrocMouth(float open)
        {
            if (crocJaw != null) crocJaw.localRotation = Quaternion.Euler(0, 0, open * 26);
        }

        private void EnsureWebs()
        {
            for (int i = 0; i < webs.Length; i++)
            {
                if (webs[i] != null) continue;
                var web = Panel("Spider Web", answerRects[i], new Color(1, 1, 1, .92f), new Vector2(-.04f, -.15f), new Vector2(1.04f, 1.15f), Shapes.Web);
                var image = web.GetComponent<Image>();
                image.raycastTarget = true;
                var label = Label("", web, 18, new Vector2(.05f, .02f), new Vector2(.95f, .35f), true);
                label.alignment = TextAnchor.MiddleCenter;
                label.color = new Color32(70, 50, 100, 255);
                label.gameObject.AddComponent<Outline>().effectColor = new Color(1, 1, 1, .8f);
                var button = web.gameObject.AddComponent<Button>();
                button.targetGraphic = image;
                int index = i;
                button.onClick.AddListener(() => TearWeb(index));
                webs[i] = web.gameObject;
                web.gameObject.SetActive(false);
            }
        }

        // Covers two of the answers (the correct one may or may not be among them).
        private void CoverWithWebs()
        {
            EnsureWebs();
            var order = new List<int>();
            for (int i = 0; i < visibleAnswers; i++) order.Add(i);
            for (int i = order.Count - 1; i > 0; i--) { int j = deck.Rng.Next(i + 1); int tmp = order[i]; order[i] = order[j]; order[j] = tmp; }
            for (int k = 0; k < Mathf.Min(2, order.Count); k++)
            {
                int i = order[k];
                webTaps[i] = 0;
                webs[i].SetActive(true);
                webs[i].GetComponent<Image>().color = new Color(1, 1, 1, .92f);
                webs[i].GetComponentInChildren<Text>().text = "Chạm để gỡ (" + Boss.webTapsToClear + ")";
            }
        }

        private void TearWeb(int index)
        {
            if (phase != Phase.Boss || animating || GameplayPaused) return;
            webTaps[index]++;
            Sfx(tearClip);
            int left = Boss.webTapsToClear - webTaps[index];
            if (left <= 0)
            {
                webs[index].SetActive(false);
                Burst(answerRects[index], Color.white, 8);
                return;
            }
            webs[index].GetComponent<Image>().color = new Color(1, 1, 1, .45f + .45f * left / Boss.webTapsToClear);
            webs[index].GetComponentInChildren<Text>().text = "Chạm để gỡ (" + left + ")";
        }

        private void HideWebs()
        {
            foreach (var web in webs) if (web != null) web.SetActive(false);
        }

        // Chimpanzee shakes the vines: answers rotate one place (the right answer always moves).
        private IEnumerator SwapAnswers()
        {
            status.text = "Tinh tinh rung dây! Các đáp án đã đổi chỗ — nhìn kỹ nhé!";
            Sfx(roarClip);
            int n = visibleAnswers;
            var fromMin = new Vector2[n];
            var fromMax = new Vector2[n];
            for (int i = 0; i < n; i++) { fromMin[i] = answerRects[i].anchorMin; fromMax[i] = answerRects[i].anchorMax; }
            var toMin = new Vector2[n];
            var toMax = new Vector2[n];
            for (int i = 0; i < n; i++) { toMin[i] = fromMin[(i + 1) % n]; toMax[i] = fromMax[(i + 1) % n]; }
            float seconds = reduceMotion ? .01f : .4f;
            for (float t = 0; t < seconds;)
            {
                if (!GameplayPaused) t += Time.unscaledDeltaTime;
                float p = Mathf.SmoothStep(0, 1, Mathf.Clamp01(t / seconds));
                for (int i = 0; i < n; i++)
                {
                    answerRects[i].anchorMin = Vector2.Lerp(fromMin[i], toMin[i], p);
                    answerRects[i].anchorMax = Vector2.Lerp(fromMax[i], toMax[i], p);
                    answerRects[i].offsetMin = answerRects[i].offsetMax = Vector2.zero;
                }
                yield return null;
            }
            if (bossBody != null) StartCoroutine(Shake(bossBody, .4f, 10));
        }

        private void PlaceMarch(float progress)
        {
            if (marchingAnts.Count == 0) return;
            float from = AnchorOf(bossRoot).x - .07f, to = explorerBattle.x + .04f;
            for (int i = 0; i < marchingAnts.Count; i++)
            {
                float x = Mathf.Lerp(from, to, Mathf.Clamp01(progress)) + i * .028f;
                PlaceAt(marchingAnts[i], x, .265f);
                marchingAnts[i].anchoredPosition = reduceMotion ? Vector2.zero : new Vector2(0, Mathf.Abs(Mathf.Sin(Time.unscaledTime * 10 + i)) * 3);
            }
        }

        // ================================================================ boss animation

        private IEnumerator BossEntrance()
        {
            if (bossRoot == null) yield break;
            Vector2 target = bossHome;
            Vector2 start = activeStage switch
            {
                0 => target + new Vector2(0, -.2f),
                1 => target + new Vector2(0, .5f),
                2 => target + new Vector2(.4f, .2f),
                3 => target + new Vector2(0, -.15f),
                _ => target + new Vector2(.4f, .4f)
            };
            yield return null;
            for (float t = 0; t < 1.1f; t += Time.unscaledDeltaTime)
            {
                float p = reduceMotion ? 1 : Mathf.SmoothStep(0, 1, t / 1.1f);
                PlaceAt(bossRoot, Mathf.Lerp(start.x, target.x, p), Mathf.Lerp(start.y, target.y, p));
                yield return null;
            }
            PlaceAt(bossRoot, target.x, target.y);
        }

        private IEnumerator MoveBossHome(Vector2 offset)
        {
            Vector2 from = AnchorOf(bossRoot), to = bossHome + offset;
            yield return Tween(.5f, p =>
            {
                float s = reduceMotion ? 1 : Mathf.SmoothStep(0, 1, p);
                PlaceAt(bossRoot, Mathf.Lerp(from.x, to.x, s), Mathf.Lerp(from.y, to.y, s));
            });
        }

        private IEnumerator FlashBoss()
        {
            for (int k = 0; k < 2; k++)
            {
                for (int i = 0; i < bossImages.Count; i++) bossImages[i].color = Color.Lerp(bossColors[i], Color.white, .7f);
                yield return Wait(.08f);
                for (int i = 0; i < bossImages.Count; i++) bossImages[i].color = bossColors[i];
                yield return Wait(.08f);
            }
        }

        private IEnumerator BossHurtMove()
        {
            Vector2 home = AnchorOf(bossRoot);
            Vector2 knock = activeStage switch
            {
                0 => new Vector2(0, -.05f),
                1 => new Vector2(0, .08f),
                3 => new Vector2(.03f, 0),
                _ => new Vector2(.04f, .02f)
            };
            yield return Tween(.35f, p =>
            {
                float k = reduceMotion ? 0 : Mathf.Sin(p * Mathf.PI);
                PlaceAt(bossRoot, home.x + knock.x * k, home.y + knock.y * k);
                bossRoot.localScale = new Vector3(1 + .14f * k, 1 - .16f * k, 1);   // squash on impact
            });
            PlaceAt(bossRoot, home.x, home.y);
            bossRoot.localScale = Vector3.one;
        }

        // "!" bubble above the boss during its wind-up.
        private RectTransform WarningBubble()
        {
            var parent = fxLayer != null ? fxLayer : worldRoot;
            var bubble = Panel("Attack Warning", parent, Color.white, new Vector2(.5f, .5f), new Vector2(.5f, .5f), Jungle.Get("bubble_think"));
            bubble.GetComponent<Image>().type = Image.Type.Simple;
            bubble.sizeDelta = new Vector2(92, 76);
            bubble.anchoredPosition = WorldPoint(bossBody) + new Vector2(80, 110);
            var mark = Label("!", bubble, 46, new Vector2(.1f, .25f), new Vector2(.9f, .95f), true);
            mark.color = new Color32(214, 40, 30, 255);
            mark.alignment = TextAnchor.MiddleCenter;
            Ambient.Add(bubble, Ambient.Mode.Pulse, .12f, 14);
            return bubble;
        }

        // Every boss has its own readable wind-up before it attacks.
        private IEnumerator BossTelegraph()
        {
            if (bossRoot == null) yield break;
            Sfx(warnClip);
            var warn = WarningBubble();
            Vector2 home = AnchorOf(bossRoot);
            float m = reduceMotion ? 0 : 1;
            switch (activeStage)
            {
                case 0: // crocodile sinks a little and opens its jaws wide
                    yield return Tween(.55f, p =>
                    {
                        SetCrocMouth(Mathf.SmoothStep(.2f, 1f, p));
                        PlaceAt(bossRoot, home.x, home.y - .03f * m * Mathf.Sin(p * Mathf.PI * .5f));
                    });
                    PlaceAt(bossRoot, home.x, home.y);
                    break;
                case 1: // spider climbs its thread, then drops
                    yield return Tween(.45f, p => PlaceAt(bossRoot, home.x, home.y + .07f * m * Mathf.SmoothStep(0, 1, p)));
                    yield return Tween(.12f, p => PlaceAt(bossRoot, home.x, home.y + .07f * m * (1 - p)));
                    PlaceAt(bossRoot, home.x, home.y);
                    break;
                case 2: // chimpanzee beats its chest three times
                    Sfx(roarClip);
                    yield return Tween(.6f, p => bossRoot.localScale = Vector3.one * (1 + .09f * m * Mathf.Abs(Mathf.Sin(p * Mathf.PI * 3))));
                    bossRoot.localScale = Vector3.one;
                    break;
                case 3: // queen rears up and points; her soldiers flash red
                    foreach (var ant in marchingAnts) foreach (var img in ant.GetComponentsInChildren<Image>()) if (img.color.a > 0) StartCoroutine(Flash(img, new Color(1, .2f, .1f, 1), .5f));
                    yield return Tween(.55f, p => bossRoot.localScale = new Vector3(1 - .05f * m * Mathf.Sin(p * Mathf.PI), 1 + .14f * m * Mathf.Sin(p * Mathf.PI), 1));
                    bossRoot.localScale = Vector3.one;
                    break;
                default: // vulture climbs high; its shadow grows on the ground under the explorer
                {
                    var parent = fxLayer != null ? fxLayer : worldRoot;
                    var shadow = Panel("Swoop Shadow", parent, new Color(0, 0, 0, .3f), new Vector2(.5f, .5f), new Vector2(.5f, .5f), Shapes.Circle);
                    shadow.anchoredPosition = WorldPoint(explorer) + new Vector2(0, -42);
                    shadow.SetAsFirstSibling();
                    yield return Tween(.55f, p =>
                    {
                        PlaceAt(bossRoot, home.x, home.y + .06f * m * Mathf.Sin(p * Mathf.PI * .5f));
                        shadow.sizeDelta = new Vector2(Mathf.Lerp(20, 110, p), Mathf.Lerp(6, 24, p));
                    });
                    shadow.gameObject.AddComponent<FxMotion>().Init(Vector2.zero, 0, .9f, 0, .5f);
                    break;
                }
            }
            if (warn != null) Destroy(warn.gameObject);
        }

        // The boss won the round: it celebrates in its own way.
        private IEnumerator BossCelebrate()
        {
            if (bossRoot == null || !bossRoot.gameObject.activeSelf) { yield return Wait(.6f); yield break; }
            Sfx(roarClip);
            Vector2 home = AnchorOf(bossRoot);
            float m = reduceMotion ? 0 : 1;
            yield return Tween(1f, p =>
            {
                float hop = Mathf.Abs(Mathf.Sin(p * Mathf.PI * 2)) * .04f * m;
                PlaceAt(bossRoot, home.x, home.y + hop);
                switch (activeStage)
                {
                    case 0: SetCrocMouth(Mathf.Abs(Mathf.Sin(p * Mathf.PI * 4))); break;
                    case 1: bossBody.localRotation = Quaternion.Euler(0, 0, 360 * p * m); break;
                    case 2: bossRoot.localRotation = Quaternion.Euler(0, 0, Mathf.Sin(p * Mathf.PI * 4) * 12 * m); break;
                    case 3: bossRoot.localScale = Vector3.one * (1 + .08f * Mathf.Sin(p * Mathf.PI * 4) * m); break;
                    default: bossRoot.localRotation = Quaternion.Euler(0, 0, Mathf.Sin(p * Mathf.PI * 2) * 15 * m); break;
                }
            });
            PlaceAt(bossRoot, home.x, home.y);
            bossRoot.localRotation = Quaternion.identity;
            bossRoot.localScale = Vector3.one;
            if (bossBody != null) bossBody.localRotation = Quaternion.identity;
        }

        // Last hit: the boss is dizzy (stars) before it runs away.
        private IEnumerator BossDefeated()
        {
            if (bossRoot == null) yield break;
            Sfx(bossHurtClip);
            Burst(bossBody, Gold, 14, Shapes.Star);
            FloatText(bossBody, "Choáng rồi!", new Color32(255, 236, 140, 255));
            yield return Tween(.7f, p => bossRoot.localRotation = Quaternion.Euler(0, 0, reduceMotion ? 0 : Mathf.Sin(p * Mathf.PI * 5) * 14 * (1 - p)));
            bossRoot.localRotation = Quaternion.identity;
        }

        // Each boss counter-attacks differently.
        private IEnumerator BossAttack()
        {
            Vector2 home = AnchorOf(bossRoot);
            Vector2 target = explorerBattle;
            switch (activeStage)
            {
                case 0: // crocodile leaps out of the water and snaps
                    SetCrocMouth(1);
                    yield return Tween(.35f, p => PlaceAt(bossRoot, Mathf.Lerp(home.x, target.x - .1f, reduceMotion ? 0 : p), home.y + (reduceMotion ? 0 : Mathf.Sin(p * Mathf.PI * .5f) * .1f)));
                    SetCrocMouth(0);
                    Sfx(bossHurtClip);
                    yield return Tween(.4f, p => PlaceAt(bossRoot, Mathf.Lerp(target.x - .1f, home.x, reduceMotion ? 1 : p), Mathf.Lerp(home.y + .1f, home.y, reduceMotion ? 1 : p)));
                    PlaceAt(bossRoot, home.x, home.y);
                    break;
                case 1: // spider spits a web ball
                    yield return Tween(.25f, p => bossBody.localScale = Vector3.one * (1 + (reduceMotion ? 0 : .12f * Mathf.Sin(p * Mathf.PI))));
                    yield return Projectile(bossBody, explorer, Color.white, Shapes.Web, new Vector2(54, 54), .5f, 40, 180);
                    Burst(explorer, Color.white, 10);
                    break;
                case 2: // chimpanzee throws a banana
                    yield return Projectile(bossBody, explorer, new Color32(250, 214, 70, 255), Shapes.Leaf, new Vector2(20, 46), .55f, 90, 720);
                    Burst(explorer, new Color32(250, 214, 70, 255), 8);
                    break;
                case 3: // the ant march reaches the explorer
                    yield return Tween(.3f, p => PlaceMarch(Mathf.Max(1 - timerLeft / Mathf.Max(.01f, timerTotal), p)));
                    Burst(explorer, new Color32(120, 40, 30, 255), 10);
                    yield return Wait(.2f);
                    PlaceMarch(0);
                    break;
                default: // vulture swoops down
                    yield return Tween(.4f, p => PlaceAt(bossRoot, Mathf.Lerp(home.x, target.x + .08f, reduceMotion ? 0 : p), Mathf.Lerp(home.y, target.y + .05f, reduceMotion ? 0 : p)));
                    Burst(explorer, new Color32(110, 78, 58, 255), 10, Shapes.Leaf);
                    yield return Tween(.45f, p => PlaceAt(bossRoot, Mathf.Lerp(target.x + .08f, home.x, reduceMotion ? 1 : p), Mathf.Lerp(target.y + .05f, home.y, reduceMotion ? 1 : p)));
                    PlaceAt(bossRoot, home.x, home.y);
                    break;
            }
        }

        // Defeated bosses run away (kid-friendly: nobody gets hurt).
        private IEnumerator BossRunsAway()
        {
            status.text = Boss.bossName + " bỏ chạy rồi!";
            questionLabel.text = "Em đã thắng " + Boss.bossName + "!";
            SetAnswersInteractable(false);
            foreach (var ant in marchingAnts) ant.gameObject.SetActive(false);
            Vector2 home = AnchorOf(bossRoot);
            Vector2 away = activeStage switch
            {
                0 => new Vector2(home.x - .5f, home.y - .1f),
                1 => new Vector2(home.x, 1.3f),
                2 => new Vector2(-.3f, home.y + .4f),
                3 => new Vector2(home.x, home.y - .1f),
                _ => new Vector2(1.3f, 1.2f)
            };
            yield return Tween(1.1f, p =>
            {
                float s = reduceMotion ? 1 : p * p;
                PlaceAt(bossRoot, Mathf.Lerp(home.x, away.x, s), Mathf.Lerp(home.y, away.y, s));
                if (activeStage == 3) bossBody.localScale = Vector3.one * (1 - s);
            });
            bossRoot.gameObject.SetActive(false);
        }

        // ================================================================ boss construction

        private RectTransform BossPart(string name, Color32 color, Sprite sprite, Vector2 position, Vector2 size, float rotation = 0, Transform parent = null)
        {
            var part = Part(name, parent != null ? parent : bossBody, color, sprite, position, size, rotation);
            var image = part.GetComponent<Image>();
            bossImages.Add(image);
            bossColors.Add(color);
            return part;
        }

        private void Eye(Vector2 position, float size, Transform parent = null)
        {
            BossPart("Eye", new Color32(255, 255, 255, 255), Shapes.Circle, position, new Vector2(size, size), 0, parent);
            BossPart("Pupil", new Color32(36, 30, 40, 255), Shapes.Circle, position + new Vector2(size * .12f, -size * .05f), new Vector2(size * .5f, size * .5f), 0, parent);
            BossPart("Sparkle", new Color32(255, 255, 255, 255), Shapes.Circle, position + new Vector2(size * .22f, size * .12f), new Vector2(size * .17f, size * .17f), 0, parent);
        }

        private void BuildBoss(int stage)
        {
            if (bossRoot != null) Destroy(bossRoot.gameObject);
            foreach (var ant in marchingAnts) if (ant != null) Destroy(ant.gameObject);
            marchingAnts.Clear();
            bossImages.Clear();
            bossColors.Clear();
            crocJaw = spiderThread = vultureWingLeft = vultureWingRight = null;
            bossRoot = CharacterRoot("Boss " + bosses[stage].bossName, worldRoot, new Vector2(220, 160));
            if (fxLayer != null) fxLayer.SetAsLastSibling();
            bossBody = Part("Boss Body", bossRoot, Color.clear, null, Vector2.zero, new Vector2(220, 160));
            switch (stage)
            {
                case 0: BuildCrocodile(); bossHome = new Vector2(.47f, .2f); explorerBattle = new Vector2(.8f, .4f); break;
                case 1: BuildSpider(); bossHome = new Vector2(.6f, .3f); explorerBattle = new Vector2(.84f, .28f); break;
                case 2: BuildChimp(); bossHome = new Vector2(.6f, .3f); explorerBattle = new Vector2(.88f, .36f); break;
                case 3: BuildAntQueen(); bossHome = new Vector2(.76f, .22f); explorerBattle = new Vector2(.31f, .27f); break;
                default: BuildVulture(); bossHome = new Vector2(.66f, .3f); explorerBattle = new Vector2(.26f, .25f); break;
            }
            PlaceAt(bossRoot, bossHome.x, bossHome.y);
            PlaceAt(explorer, explorerBattle.x, explorerBattle.y);
            explorer.SetAsLastSibling();
            if (fxLayer != null) fxLayer.SetAsLastSibling();
        }

        private void BuildCrocodile()
        {
            var green = new Color32(86, 162, 92, 255);
            var light = new Color32(176, 214, 128, 255);
            BossPart("Water Ripple", new Color32(130, 200, 215, 160), Shapes.Circle, new Vector2(0, -42), new Vector2(240, 34));
            Ambient.Add(BossPart("Tail", green, Shapes.Triangle, new Vector2(-98, -16), new Vector2(46, 70), 90), Ambient.Mode.Sway, 12, 3);
            BossPart("Body", green, Shapes.Rounded, new Vector2(-20, -16), new Vector2(150, 54));
            BossPart("Belly", light, Shapes.Rounded, new Vector2(-20, -32), new Vector2(130, 18));
            for (int i = 0; i < 5; i++) BossPart("Back Bump", new Color32(66, 136, 74, 255), Shapes.Circle, new Vector2(-78 + i * 26, 10), new Vector2(18, 16));
            BossPart("Lower Jaw", light, Shapes.Rounded, new Vector2(72, -26), new Vector2(86, 22));
            // Upper jaw reaches as far forward as the lower jaw (x 22 to 118), so the snout is not set back into the head.
            // It hinges at its back (pivot x 0), just behind the eye, so the mouth can open.
            var upperCentre = new Vector2(70, -8);
            var upperSize = new Vector2(96, 26);
            crocJaw = BossPart("Upper Jaw", green, Shapes.Rounded, upperCentre, upperSize);
            crocJaw.pivot = new Vector2(0, .3f);
            crocJaw.anchoredPosition = upperCentre + Vector2.Scale(crocJaw.pivot - new Vector2(.5f, .5f), upperSize);
            // Teeth and nostril are anchored to the centre of the jaw.
            for (int i = 0; i < 4; i++) BossPart("Tooth", new Color32(255, 255, 255, 255), Shapes.Triangle, new Vector2(-24 + i * 18, -15), new Vector2(10, 11), 180, crocJaw);
            BossPart("Nostril", new Color32(40, 80, 50, 255), Shapes.Circle, new Vector2(38, 6), new Vector2(7, 6), 0, crocJaw);
            BossPart("Eye Bump", green, Shapes.Circle, new Vector2(34, 20), new Vector2(38, 34));
            Eye(new Vector2(34, 24), 26);
            BossPart("Cheek", new Color32(236, 150, 140, 255), Shapes.Circle, new Vector2(54, -14), new Vector2(14, 8));
        }

        private void BuildSpider()
        {
            var body = new Color32(124, 88, 176, 255);
            var legs = new Color32(84, 58, 128, 255);
            spiderThread = BossPart("Thread", new Color32(236, 236, 246, 220), null, new Vector2(0, 260), new Vector2(3, 440));
            for (int side = -1; side <= 1; side += 2)
                for (int i = 0; i < 4; i++)
                {
                    float angle = side * (20 + i * 22);
                    Ambient.Add(BossPart("Leg", legs, Shapes.Rounded, new Vector2(side * (44 + i * 3), 18 - i * 16), new Vector2(66, 9), angle), Ambient.Mode.Sway, 9, 7, i * 1.6f + (side > 0 ? 0 : 1.6f));   // crawling legs
                }
            BossPart("Abdomen", body, Shapes.Circle, new Vector2(0, 26), new Vector2(96, 90));
            BossPart("Stripe", new Color32(170, 130, 210, 255), Shapes.Rounded, new Vector2(0, 40), new Vector2(50, 10));
            BossPart("Head", new Color32(150, 112, 200, 255), Shapes.Circle, new Vector2(0, -22), new Vector2(76, 64));
            Eye(new Vector2(-15, -14), 26);
            Eye(new Vector2(15, -14), 26);
            BossPart("Small Eye", new Color32(36, 30, 40, 255), Shapes.Circle, new Vector2(-30, 0), new Vector2(8, 8));
            BossPart("Small Eye", new Color32(36, 30, 40, 255), Shapes.Circle, new Vector2(30, 0), new Vector2(8, 8));
            BossPart("Smile", new Color32(60, 30, 70, 255), Shapes.Rounded, new Vector2(0, -38), new Vector2(18, 4));
            BossPart("Cheek", new Color32(240, 150, 190, 255), Shapes.Circle, new Vector2(-26, -32), new Vector2(12, 7));
            BossPart("Cheek", new Color32(240, 150, 190, 255), Shapes.Circle, new Vector2(26, -32), new Vector2(12, 7));
        }

        private void BuildChimp()
        {
            var fur = new Color32(122, 80, 52, 255);
            var face = new Color32(234, 198, 152, 255);
            BossPart("Vine", new Color32(118, 150, 58, 255), Shapes.Rounded, new Vector2(16, 200), new Vector2(9, 280));
            Ambient.Add(BossPart("Raised Arm", fur, Shapes.Rounded, new Vector2(14, 64), new Vector2(18, 70), -10), Ambient.Mode.Bob, 5, 3);
            Ambient.Add(BossPart("Hand", face, Shapes.Circle, new Vector2(16, 98), new Vector2(18, 18)), Ambient.Mode.Bob, 5, 3);
            BossPart("Leg", fur, Shapes.Rounded, new Vector2(-16, -64), new Vector2(18, 44), 15);
            BossPart("Leg", fur, Shapes.Rounded, new Vector2(16, -64), new Vector2(18, 44), -15);
            BossPart("Body", fur, Shapes.Circle, new Vector2(0, -24), new Vector2(70, 82));
            BossPart("Tummy", face, Shapes.Circle, new Vector2(0, -28), new Vector2(40, 48));
            BossPart("Arm", fur, Shapes.Rounded, new Vector2(-34, -20), new Vector2(16, 56), 25);
            BossPart("Ear", face, Shapes.Circle, new Vector2(-38, 32), new Vector2(24, 24));
            BossPart("Ear", face, Shapes.Circle, new Vector2(38, 32), new Vector2(24, 24));
            BossPart("Head", fur, Shapes.Circle, new Vector2(0, 32), new Vector2(72, 66));
            BossPart("Face", face, Shapes.Circle, new Vector2(0, 26), new Vector2(54, 44));
            Eye(new Vector2(-11, 34), 18);
            Eye(new Vector2(11, 34), 18);
            BossPart("Nose", new Color32(100, 64, 44, 255), Shapes.Circle, new Vector2(0, 22), new Vector2(12, 7));
            BossPart("Grin", new Color32(90, 50, 40, 255), Shapes.Rounded, new Vector2(0, 12), new Vector2(22, 5));
        }

        private void BuildAntQueen()
        {
            var shell = new Color32(198, 72, 54, 255);
            var dark = new Color32(150, 48, 38, 255);
            BossPart("Anthill", new Color32(150, 104, 62, 255), Shapes.Circle, new Vector2(10, -64), new Vector2(240, 120));
            BossPart("Anthill Hole", new Color32(80, 52, 32, 255), Shapes.Circle, new Vector2(60, -40), new Vector2(30, 18));
            Ambient.Add(BossPart("Wing", new Color32(255, 255, 255, 140), Shapes.Leaf, new Vector2(-20, 34), new Vector2(40, 90), 60), Ambient.Mode.Flap, 10, 16);
            Ambient.Add(BossPart("Wing", new Color32(255, 255, 255, 140), Shapes.Leaf, new Vector2(-6, 38), new Vector2(36, 80), 35), Ambient.Mode.Flap, 10, 16, .5f);
            for (int i = 0; i < 3; i++) BossPart("Leg", dark, Shapes.Rounded, new Vector2(-10 + i * 18, -38), new Vector2(8, 34), -20 + i * 20);
            BossPart("Abdomen", shell, Shapes.Circle, new Vector2(-52, -6), new Vector2(104, 74));
            BossPart("Abdomen Stripe", dark, Shapes.Rounded, new Vector2(-52, -6), new Vector2(12, 60));
            BossPart("Thorax", shell, Shapes.Circle, new Vector2(4, 4), new Vector2(48, 44));
            Ambient.Add(BossPart("Antenna", dark, Shapes.Rounded, new Vector2(44, 70), new Vector2(5, 40), -25), Ambient.Mode.Sway, 12, 4);   // commanding antennae
            Ambient.Add(BossPart("Antenna", dark, Shapes.Rounded, new Vector2(66, 66), new Vector2(5, 40), -50), Ambient.Mode.Sway, 12, 4, 1.2f);
            BossPart("Head", new Color32(214, 90, 66, 255), Shapes.Circle, new Vector2(52, 30), new Vector2(64, 60));
            Eye(new Vector2(44, 34), 20);
            Eye(new Vector2(64, 34), 20);
            BossPart("Smile", new Color32(110, 30, 30, 255), Shapes.Rounded, new Vector2(56, 14), new Vector2(16, 4));
            for (int i = 0; i < 3; i++) BossPart("Crown", new Color32(250, 204, 70, 255), Shapes.Triangle, new Vector2(38 + i * 14, 66), new Vector2(16, 22));
            BossPart("Crown Band", new Color32(250, 204, 70, 255), Shapes.Rounded, new Vector2(52, 58), new Vector2(46, 8));
            // Marching soldier ants are the visible answer timer.
            for (int i = 0; i < 5; i++)
            {
                var march = CharacterRoot("Marching Ant", worldRoot, new Vector2(30, 18));
                BuildAnt(march, new Vector2(0, 4), 1.1f);
                marchingAnts.Add(march);
            }
            PlaceMarch(0);
        }

        private void BuildVulture()
        {
            var feathers = new Color32(104, 74, 58, 255);
            vultureWingLeft = BossPart("Left Wing", new Color32(88, 62, 50, 255), Shapes.Leaf, new Vector2(-54, 18), new Vector2(54, 130), 30);
            vultureWingRight = BossPart("Right Wing", new Color32(88, 62, 50, 255), Shapes.Leaf, new Vector2(54, 18), new Vector2(54, 130), -30);
            BossPart("Foot", new Color32(246, 168, 60, 255), Shapes.Rounded, new Vector2(-12, -60), new Vector2(10, 20));
            BossPart("Foot", new Color32(246, 168, 60, 255), Shapes.Rounded, new Vector2(12, -60), new Vector2(10, 20));
            BossPart("Body", feathers, Shapes.Circle, new Vector2(0, -10), new Vector2(86, 100));
            BossPart("Belly", new Color32(170, 136, 108, 255), Shapes.Circle, new Vector2(0, -20), new Vector2(50, 60));
            BossPart("Ruff", new Color32(244, 238, 228, 255), Shapes.Circle, new Vector2(0, 34), new Vector2(64, 30));
            BossPart("Head", new Color32(234, 156, 150, 255), Shapes.Circle, new Vector2(0, 56), new Vector2(48, 46));
            Eye(new Vector2(-9, 60), 16);
            Eye(new Vector2(9, 60), 16);
            BossPart("Brow", new Color32(90, 50, 50, 255), Shapes.Rounded, new Vector2(-9, 70), new Vector2(14, 3), -15);
            BossPart("Brow", new Color32(90, 50, 50, 255), Shapes.Rounded, new Vector2(9, 70), new Vector2(14, 3), 15);
            BossPart("Beak", new Color32(246, 186, 70, 255), Shapes.Triangle, new Vector2(0, 44), new Vector2(18, 16), 180);
        }
    }
}
