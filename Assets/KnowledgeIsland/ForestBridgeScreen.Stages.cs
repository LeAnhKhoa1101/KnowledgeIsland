using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace KnowledgeIsland
{
    // Stage worlds 1–5 and the learning phase (answer questions to make progress).
    public sealed partial class ForestBridgeScreen
    {
        private RectTransform explorer, rabbit, bridgeRope;
        private readonly List<RectTransform> items = new List<RectTransform>();   // planks, bushes, vines, ant groups, birds
        private readonly List<RectTransform> extras = new List<RectTransform>();  // plank slots, fruits
        private RectTransform antColumn;
        private int learningCorrect, mistakes, questionMistakes, learningFirstTry;
        private bool answered;

        private StageTuning Stage => stages[activeStage];

        // ================================================================ entry

        private void SelectStage(int stage)
        {
            if (!ProgressRules.IsUnlocked(ReadBestStars(), stage, StageCount)) return;
            activeStage = stage;
            levelSelect.SetActive(false);
            resultOverlay.SetActive(false);
            home.SetActive(false);
            if (stage == BoatStage) PrepareBoat();
            else PrepareLearning();
        }

        private void PrepareLearning()
        {
            StopAllCoroutines();
            ClearAnswerBubble();
            phase = Phase.Learning;
            started = failed = answered = animating = paused = false;
            learningCorrect = mistakes = questionMistakes = learningFirstTry = 0;
            ResetRoundRewards();
            StartRoundItems();
            deck = new QuestionDeck(System.Environment.TickCount ^ (activeStage * 7919));
            current = null;
            musicSource.Stop();
            effectSource.Stop();
            BuildWorld(activeStage);
            SetGameplayHud(false);
            progressLabel.gameObject.SetActive(true);
            mistakesLabel.gameObject.SetActive(true);
            UpdateLearningLabels();
            questionLabel.text = "Đọc hướng dẫn rồi bấm Bắt đầu chơi";
            LayoutAnswers(Stage.optionCount);
            for (int i = 0; i < visibleAnswers; i++) { answerLabels[i].text = "?"; answerRects[i].GetComponent<Image>().color = AnswerIdle; }
            SetAnswersInteractable(false);
            status.text = "Mỗi câu đúng giúp em tiến thêm một bước.";
            int checkpoint = Checkpoint(activeStage);
            ShowGuide(Stage.title, LearningInstructions(activeStage), "Bắt đầu chơi", StartLearning,
                checkpoint > 0 ? "Đấu boss ngay" : null, () => EnterBossIntro(true));
        }

        private void SetGameplayHud(bool boatMode)
        {
            LayoutHud(boatMode);
            breadcrumb.text = "ĐẢO TRI THỨC  /  MÀN " + (activeStage + 1) + "  /  " + QuestionBank.Describe(boatMode ? boat.difficulty : Stage.difficulty).ToUpperInvariant();
            stageTitle.text = stages[activeStage].title;
            bossPanel.gameObject.SetActive(false);
            heartsRoot.gameObject.SetActive(boatMode);
            questionPanel.gameObject.SetActive(true);
            StopTimer(true);
            HideWebs();
        }

        private void StartLearning()
        {
            phase = Phase.Learning;
            started = true;
            PlayMusic(forestMusic);
            NextLearningQuestion();
        }

        private string LearningInstructions(int stage)
        {
            var s = stages[stage];
            string level = "\n\nCâu hỏi: " + QuestionBank.Describe(s.difficulty) + ". Boss: " + QuestionBank.Describe(QuestionBank.BossDifficulty(s.difficulty)) + ".";
            switch (stage)
            {
                case 0: return "Sửa cầu để giúp thỏ qua sông nhé!\nĐọc phép tính rồi chạm vào đáp án đúng.\nMỗi câu đúng lắp thêm 1 tấm ván.\nSai đủ " + s.maxMistakes + " lần trong cả màn thì cầu sẽ gãy!\nSửa xong cầu, cá sấu sẽ xuất hiện." + TimerRule(s) + level;
                case 1: return "Bụi rậm chắn lối đi!\nMỗi câu đúng phát quang 1 bụi cây.\nMỗi câu sai làm bụi rậm mọc dày thêm.\nSai đủ " + s.maxMistakes + " lần thì rừng khép lại.\nMở xong đường, bạn Nhện sẽ chặn lối." + TimerRule(s) + level;
                case 2: return "Đu dây qua khu rừng!\nMỗi câu đúng giúp em đu sang dây tiếp theo.\nMỗi câu có " + Mathf.RoundToInt(s.secondsPerQuestion) + " giây; hết giờ hoặc sai là trượt tay.\nTrượt tay " + s.maxMistakes + " lần thì rơi xuống đống lá mềm.\nCuối đường, Tinh tinh đang chờ!" + level;
                case 3: return "Bầy kiến đang tiến về lều trại!\nMỗi câu đúng đẩy lùi 1 đoàn kiến.\nMỗi câu sai, bầy kiến tiến gần lều hơn.\nKiến tới lều sau " + s.maxMistakes + " lần sai.\nĐẩy lùi hết, Kiến chúa sẽ xuất hiện." + TimerRule(s) + level;
                default: return "Bầy chim muốn lấy giỏ trái cây!\nMỗi câu đúng đuổi 1 chú chim bay đi.\nMỗi câu sai, một chú chim lấy mất 1 trái cây.\nHết " + s.maxMistakes + " trái cây là thua.\nĐuổi hết bầy chim, Kền kền mẹ sẽ bay tới." + TimerRule(s) + level;
            }
        }

        // ================================================================ learning flow

        private void NextLearningQuestion()
        {
            questionMistakes = 0;
            answered = false;
            NewQuestionForItems();
            current = deck.Next(QuestionBank.ClampStageDifficulty(Stage.difficulty), Stage.optionCount);
            ShowQuestionText("Câu " + (learningCorrect + 1) + "/" + Stage.questionCount + "  •  ");
            SetAnswersInteractable(true);
            status.text = DefaultLearningStatus();
            if (Stage.secondsPerQuestion > 0) StartTimer(Stage.secondsPerQuestion);
            else StopTimer(true);
        }

        private string DefaultLearningStatus()
        {
            switch (activeStage)
            {
                case 0: return "Chạm vào đáp án đúng để lắp ván cầu.";
                case 1: return "Chạm vào đáp án đúng để phát quang bụi rậm.";
                case 2: return "Trả lời trước khi hết giờ để đu sang dây tiếp theo.";
                case 3: return "Chạm vào đáp án đúng để đẩy lùi bầy kiến.";
                default: return "Chạm vào đáp án đúng để đuổi chim đi.";
            }
        }

        private void UpdateLearningLabels()
        {
            string[] progressWords = { "Đã sửa", "Phát quang", "Đã đu qua", "Đẩy lùi", "Đã đuổi" };
            string[] mistakeWords = { "Số lần sai", "Bụi rậm mọc lại", "Trượt tay", "Kiến tiến gần", "Trái cây bị lấy" };
            progressLabel.text = progressWords[activeStage] + ": " + learningCorrect + "/" + Stage.questionCount;
            mistakesLabel.text = mistakeWords[activeStage] + ": " + mistakes + "/" + Stage.maxMistakes;
            mistakesLabel.color = mistakes >= Stage.maxMistakes - 1 ? new Color32(255, 185, 137, 255) : (Color32)LightText;
        }

        private void LearningAnswer(int choice)
        {
            if (!started || failed || answered || animating || GameplayPaused) return;
            bool right = choice == current.CorrectIndex;
            CountAnswer(right, AnswerRect(choice));
            ShowAnswerBubble(choice, right);
            if (right) StartCoroutine(LearningCorrect(choice));
            else RegisterMistake(choice);
        }

        private string TimeoutLead()
        {
            switch (activeStage)
            {
                case 0: return "Hết giờ! Một tấm ván rơi xuống sông. ";
                case 1: return "Hết giờ! Bụi rậm mọc dày thêm. ";
                case 2: return "Hết giờ! Dây đu lắc mạnh, em trượt tay. ";
                case 3: return "Hết giờ! Bầy kiến tiến gần lều hơn. ";
                default: return "Hết giờ! Một chú chim lấy mất trái cây. ";
            }
        }

        // Time line in the guide of stages that count down (every learning stage by default).
        private string TimerRule(StageTuning s) => s.secondsPerQuestion > 0 ? "\nMỗi câu có " + Mathf.RoundToInt(s.secondsPerQuestion) + " giây; hết giờ tính là một lần sai." : "";

        private void LearningTimeout()
        {
            if (!started || failed || answered || animating) return;
            CountAnswer(false);
            RegisterMistake(-1);
        }

        private void RegisterMistake(int choice)
        {
            if (ShieldBlocks(choice >= 0 ? answerRects[choice] : explorer))
            {
                // Protection shield: the wrong answer does not cost a turn (no plank lost, no counter change).
                questionMistakes++;
                if (choice >= 0) MarkAnswer(choice, false);
                status.text = "Khiên bảo vệ đã chặn lượt sai! " + (questionMistakes >= 2 ? "Gợi ý: " + current.Hint : "Em thử tính lại nhé!");
                StartCoroutine(ShieldBlockedRoutine(choice));
                return;
            }
            mistakes++;
            questionMistakes++;
            UpdateLearningLabels();
            if (choice >= 0) MarkAnswer(choice, false);
            if (mistakes >= Stage.maxMistakes)
            {
                failed = true;
                StartCoroutine(LearningFail());
                return;
            }
            string remaining = " Còn " + (Stage.maxMistakes - mistakes) + " lượt sai.";
            string lead = choice < 0 ? TimeoutLead() : "Chưa đúng. ";
            status.text = lead + (questionMistakes >= 2 ? "Gợi ý: " + current.Hint : "Em thử tính lại nhé!") + remaining;
            Sfx(retryClip);
            StartCoroutine(LearningWrong(choice));
        }

        private IEnumerator LearningWrong(int choice)
        {
            animating = true;
            SetAnswersInteractable(false);
            if (choice >= 0) StartCoroutine(ShakeAnswer(choice));
            yield return StageWrongVisual();
            animating = false;
            if (phase != Phase.Learning || failed) yield break;
            SetAnswersInteractable(true);
            if (Stage.secondsPerQuestion > 0 && choice < 0) StartTimer(Stage.secondsPerQuestion);
        }

        private IEnumerator ShieldBlockedRoutine(int choice)
        {
            animating = true;
            SetAnswersInteractable(false);
            if (choice >= 0) StartCoroutine(ShakeAnswer(choice));
            yield return Wait(.6f);
            animating = false;
            if (phase != Phase.Learning || failed) yield break;
            SetAnswersInteractable(true);
            if (Stage.secondsPerQuestion > 0 && choice < 0) StartTimer(Stage.secondsPerQuestion);
        }

        private IEnumerator LearningCorrect(int choice)
        {
            answered = true;
            animating = true;
            StopTimer(false);
            if (questionMistakes == 0) learningFirstTry++;
            SetAnswersInteractable(false);
            MarkAnswer(choice, true);
            Sfx(correctClip);
            status.text = "Chính xác! Giỏi lắm!";
            yield return StageProgressVisual(learningCorrect);
            learningCorrect++;
            UpdateLearningLabels();
            if (learningCorrect >= Stage.questionCount)
            {
                StopTimer(true);
                questionLabel.text = "Hoàn thành thử thách!";
                status.text = "Tuyệt vời! Em đã hoàn thành phần thử thách.";
                yield return StageCompleteVisual();
                animating = false;
                SaveCheckpoint(activeStage, learningFirstTry);
                EnterBossIntro(false);
                yield break;
            }
            animating = false;
            NextLearningQuestion();
        }

        private IEnumerator LearningFail()
        {
            animating = true;
            StopTimer(false);
            SetAnswersInteractable(false);
            musicSource.Stop();
            effectSource.Stop();
            Sfx(failureClip);
            questionLabel.text = FailTitle();
            status.text = "Đừng nản nhé! Đọc kỹ câu hỏi và thử lại nào.";
            ExplorerPose(CharacterPose.Defeat);
            yield return StageFailVisual();
            while (GameplayPaused) yield return null;
            animating = false;
            ShowResultPanel(FailTitle(), 0,
                "Tiến độ: " + learningCorrect + "/" + Stage.questionCount + " • Đúng lần đầu: " + learningFirstTry + "\nSai: " + mistakes + "/" + Stage.maxMistakes,
                "Đừng nản nhé! Đọc kỹ câu hỏi và thử lại nào.", "Chơi lại", PrepareLearning);
        }

        private string FailTitle()
        {
            switch (activeStage)
            {
                case 0: return "Cầu đã gãy!";
                case 1: return "Rừng rậm đã khép lại!";
                case 2: return "Em rơi xuống đống lá mềm!";
                case 3: return "Bầy kiến đã tới lều!";
                default: return "Chim lấy hết trái cây rồi!";
            }
        }

        // ================================================================ world building

        private void BuildWorld(int stage)
        {
            for (int i = worldRoot.childCount - 1; i >= 0; i--) Destroy(worldRoot.GetChild(i).gameObject);
            items.Clear();
            extras.Clear();
            explorer = rabbit = bridgeRope = antColumn = null;
            bossRoot = bossBody = null;
            switch (stage)
            {
                case 0: BuildBridgeWorld(); break;
                case 1: BuildBushWorld(); break;
                case 2: BuildVineWorld(); break;
                case 3: BuildAntWorld(); break;
                case 4: BuildBirdWorld(); break;
                default: BuildBoatWorld(); break;
            }
            fxLayer = Panel("Effects", worldRoot, Color.clear, Vector2.zero, Vector2.one);
        }

        private RectTransform Rect(string name, Color32 color, float x0, float y0, float x1, float y1, Sprite sprite = null) =>
            Panel(name, worldRoot, color, new Vector2(x0, y0), new Vector2(x1, y1), sprite);

        // Jungle GUI landscape (Resources/JungleUI/bg_stage_*) behind the stage, cropped to 16:9 and
        // scaled to cover any screen ratio. The tint gives each stage its own mood from the same art.
        private RectTransform Backdrop(string sprite, Color32 tint)
        {
            worldRoot.GetComponent<Image>().color = new Color32(16, 56, 36, 255);
            var bg = Rect("Stage Backdrop", tint, 0, 0, 1, 1, Jungle.Get(sprite));
            bg.GetComponent<Image>().type = Image.Type.Simple;
            var fitter = bg.gameObject.AddComponent<AspectRatioFitter>();
            fitter.aspectMode = AspectRatioFitter.AspectMode.EnvelopeParent;
            fitter.aspectRatio = 1536f / 864f;
            return bg;
        }

        // Jungle GUI clouds drifting slowly across the sky.
        private void JungleClouds(int count, float y, float alpha = .9f)
        {
            for (int i = 0; i < count; i++)
            {
                var cloud = Rect("Cloud", new Color(1, 1, 1, alpha), 0, 0, 0, 0, Jungle.Get("cloud_" + (i % 4 + 1)));
                cloud.GetComponent<Image>().preserveAspect = true;
                cloud.sizeDelta = new Vector2(190 + (i % 3) * 50, 100 + (i % 3) * 20);
                PlaceAt(cloud, .12f + i * (.8f / Mathf.Max(1, count - 1)), y + (i % 2) * .09f);
                Ambient.Add(cloud, Ambient.Mode.DriftX, 30 + i * 8, .1f + i * .025f, i * 2);
            }
        }

        // Ambient helpers: tweened parts pause their loop while gameplay animates them.
        private static void SetAmbient(Component target, bool on)
        {
            if (target == null) return;
            var a = target.GetComponent<Ambient>();
            if (a != null) a.enabled = on;
        }

        // Gentle breathing of a character: the head parts bob together.
        private static void Breathe(RectTransform character, float phase)
        {
            foreach (Transform part in character)
            {
                string n = part.name;
                if (n.Contains("Face") || n.Contains("Hat") || n.Contains("Eye") || n == "Cheek" || n == "Smile" || n.Contains("Ear") || n == "Head" || n == "Nose")
                    Ambient.Add(part, Ambient.Mode.Bob, 1.6f, 2.2f, phase);
            }
        }

        // Character root anchored at a point, pivot at the feet.
        private RectTransform CharacterRoot(string name, Transform parent, Vector2 size)
        {
            var root = Panel(name, parent, Color.clear, Vector2.zero, Vector2.zero);
            root.pivot = new Vector2(.5f, 0);
            root.sizeDelta = size;
            return root;
        }

        private static void PlaceAt(RectTransform rect, float x, float y)
        {
            rect.anchorMin = rect.anchorMax = new Vector2(x, y);
        }

        private static Vector2 AnchorOf(RectTransform rect) => rect.anchorMin;

        // The explorer rig is shared with the shop preview (CharacterSkin) and wears the equipped outfit.
        private void BuildExplorer(float x, float y)
        {
            explorer = CharacterSkin.Build(worldRoot);
            CharacterSkin.Apply(explorer, SkinManager.Equipped);
            PlaceAt(explorer, x, y);
        }

        // Explorer hurt: short red tint on every part.
        private IEnumerator FlashExplorer()
        {
            if (explorer == null) yield break;
            var images = explorer.GetComponentsInChildren<Image>();
            var colors = new Color[images.Length];
            for (int i = 0; i < images.Length; i++) colors[i] = images[i].color;
            for (int k = 0; k < 2; k++)
            {
                for (int i = 0; i < images.Length; i++) if (images[i] != null && colors[i].a > 0) images[i].color = Color.Lerp(colors[i], new Color(1, .3f, .3f, colors[i].a), .6f);
                yield return Wait(.09f);
                for (int i = 0; i < images.Length; i++) if (images[i] != null) images[i].color = colors[i];
                yield return Wait(.09f);
            }
        }

        // Explorer celebrates: two happy hops.
        private IEnumerator ExplorerCheer()
        {
            if (explorer == null || reduceMotion) yield break;
            ExplorerPose(CharacterPose.Victory);
            yield return Tween(.7f, p => explorer.anchoredPosition = new Vector2(0, Mathf.Abs(Mathf.Sin(p * Mathf.PI * 2)) * 26));
            explorer.anchoredPosition = Vector2.zero;
        }

        private void BuildRabbit(float x, float y)
        {
            rabbit = CharacterRoot("Rabbit Friend", worldRoot, new Vector2(50, 74));
            var fur = new Color32(255, 246, 226, 255);
            var pink = new Color32(236, 159, 164, 255);
            var dark = new Color32(70, 50, 42, 255);
            Part("Tail", rabbit, fur, Shapes.Circle, new Vector2(-20, -18), new Vector2(13, 13));
            Part("Body", rabbit, fur, Shapes.Circle, new Vector2(0, -15), new Vector2(34, 32));
            Part("Left Ear", rabbit, fur, Shapes.Leaf, new Vector2(-8, 27), new Vector2(11, 30), 8);
            Part("Right Ear", rabbit, fur, Shapes.Leaf, new Vector2(8, 27), new Vector2(11, 30), -8);
            Part("Left Ear Inner", rabbit, pink, Shapes.Leaf, new Vector2(-8, 27), new Vector2(5, 20), 8);
            Part("Right Ear Inner", rabbit, pink, Shapes.Leaf, new Vector2(8, 27), new Vector2(5, 20), -8);
            Part("Head", rabbit, fur, Shapes.Circle, new Vector2(0, 6), new Vector2(34, 30));
            Part("Scarf", rabbit, new Color32(92, 173, 188, 255), Shapes.Rounded, new Vector2(0, -7), new Vector2(30, 6));
            Part("Left Eye", rabbit, dark, Shapes.Circle, new Vector2(-7, 9), new Vector2(5, 6));
            Part("Right Eye", rabbit, dark, Shapes.Circle, new Vector2(7, 9), new Vector2(5, 6));
            Part("Nose", rabbit, pink, Shapes.Circle, new Vector2(0, 2), new Vector2(6, 4));
            Breathe(rabbit, 1.1f);
            Ambient.Add(rabbit.Find("Left Ear"), Ambient.Mode.Sway, 6, 2.5f);
            Ambient.Add(rabbit.Find("Right Ear"), Ambient.Mode.Sway, 6, 2.5f, .8f);
            PlaceAt(rabbit, x, y);
        }

        // Stage 1 — bridge over the river (kept from the approved layout).
        private void BuildBridgeWorld()
        {
            Backdrop("bg_stage_forest", new Color32(255, 255, 255, 255));
            JungleClouds(3, .82f, .75f);
            Rect("River", new Color32(57, 140, 157, 255), .27f, 0, .73f, .56f);
            // flowing water: ripples drift and shimmer at different speeds
            for (int i = 0; i < 10; i++)
            {
                var ripple = Rect("Ripple", new Color32(140, 205, 220, 130), .29f + (i % 5) * .085f, .06f + (i / 5) * .14f + (i % 2) * .05f, .34f + (i % 5) * .085f, .07f + (i / 5) * .14f + (i % 2) * .05f, Shapes.Rounded);
                Ambient.Add(ripple, Ambient.Mode.DriftX, 14 + i % 3 * 4, .7f + i % 4 * .2f, i);
                var shine = Part("Shine", ripple, new Color32(220, 245, 250, 150), Shapes.Rounded, new Vector2(8, 0), new Vector2(14, 3));
                Ambient.Add(shine, Ambient.Mode.Pulse, .4f, 3 + i % 3, i * .5f);
            }
            Rect("Left Bank", new Color32(93, 131, 77, 255), 0, .22f, .29f, .51f);
            Rect("Right Bank", new Color32(93, 131, 77, 255), .71f, .22f, 1, .51f);
            bridgeRope = Rect("Bridge Rope", new Color32(224, 187, 116, 255), .23f, .43f, .77f, .442f);
            int n = Stage.questionCount;
            float span = .52f / n;
            for (int i = 0; i < n; i++)
            {
                float x = .24f + i * span;
                extras.Add(Rect("Missing Plank Slot " + (i + 1), new Color32(224, 187, 116, 40), x, .31f, x + span - .008f, .39f, Shapes.Rounded));
                var plank = Rect("Bridge Plank " + (i + 1), new Color32(178, 123, 71, 255), x, .31f, x + span - .008f, .39f, Shapes.Rounded);
                plank.gameObject.SetActive(false);
                items.Add(plank);
            }
            BuildRabbit(.16f, .39f);
            BuildExplorer(.24f, .39f);
        }

        // Stage 2 — bushes blocking the forest path.
        private void BuildBushWorld()
        {
            Backdrop("bg_stage_forest", new Color32(226, 240, 214, 255));
            Rect("Grass", new Color32(70, 120, 66, 255), 0, 0, 1, .46f);
            Rect("Grass Edge", new Color32(92, 150, 78, 255), 0, .44f, 1, .48f, Shapes.Rounded);
            Rect("Path", new Color32(166, 134, 88, 255), 0, .26f, 1, .38f, Shapes.Rounded);
            int n = Stage.questionCount;
            for (int i = 0; i < n; i++)
            {
                float x = .32f + i * (.52f / Mathf.Max(1, n - 1));
                var bush = CharacterRoot("Bush " + (i + 1), worldRoot, new Vector2(112, 96));
                Part("Leaves Back", bush, new Color32(34, 102, 56, 255), Shapes.Circle, new Vector2(0, 8), new Vector2(84, 74));
                Part("Leaves Left", bush, new Color32(46, 124, 64, 255), Shapes.Circle, new Vector2(-28, -10), new Vector2(60, 56));
                Part("Leaves Right", bush, new Color32(46, 124, 64, 255), Shapes.Circle, new Vector2(28, -10), new Vector2(60, 56));
                Part("Leaves Top", bush, new Color32(62, 146, 74, 255), Shapes.Circle, new Vector2(0, 18), new Vector2(50, 44));
                Part("Berry", bush, new Color32(220, 72, 88, 255), Shapes.Circle, new Vector2(-18, 4), new Vector2(11, 11));
                Part("Berry", bush, new Color32(220, 72, 88, 255), Shapes.Circle, new Vector2(20, 14), new Vector2(11, 11));
                Part("Berry", bush, new Color32(220, 72, 88, 255), Shapes.Circle, new Vector2(4, -16), new Vector2(11, 11));
                // leaves rustle: each clump breathes and shifts a little, out of step with its neighbours
                int k = 0;
                foreach (Transform part in bush)
                {
                    if (!part.name.StartsWith("Leaves")) continue;
                    Ambient.Add(part, Ambient.Mode.Pulse, .035f, 2.4f + k * .3f, i + k);
                    var leaf = Part("Loose Leaf", part, new Color32(84, 170, 86, 255), Shapes.Leaf, new Vector2(k % 2 == 0 ? 22 : -20, 18), new Vector2(12, 20), k * 50);
                    Ambient.Add(leaf, Ambient.Mode.Sway, 14, 3.2f, i * .9f + k);
                    k++;
                }
                PlaceAt(bush, x, .26f);
                items.Add(bush);
            }
            BuildExplorer(.18f, .28f);
        }

        // Stage 3 — vines between the trees.
        private void BuildVineWorld()
        {
            Backdrop("bg_stage_hills", new Color32(196, 222, 200, 255));
            JungleClouds(3, .62f, .7f);
            Rect("Soft Leaves", new Color32(120, 150, 70, 255), 0, 0, 1, .2f);
            for (int i = 0; i < 9; i++) Rect("Leaf Pile", new Color32(160, 176, 82, 255), i * .12f, .1f, i * .12f + .14f, .24f, Shapes.Circle);
            Rect("Left Tree", new Color32(98, 70, 44, 255), .02f, 0, .1f, 1);
            Rect("Right Tree", new Color32(98, 70, 44, 255), .9f, 0, .98f, 1);
            Rect("Left Platform", new Color32(150, 104, 62, 255), .02f, .33f, .2f, .36f, Shapes.Rounded);
            Rect("Right Platform", new Color32(150, 104, 62, 255), .8f, .33f, .98f, .36f, Shapes.Rounded);
            for (int i = 0; i < 10; i++) Rect("Canopy", new Color32(34, 104, 60, 255), i * .11f - .04f, .78f, i * .11f + .12f, 1.08f, Shapes.Circle);
            // the branch every vine is tied to, from one tree to the other
            Rect("Branch", new Color32(110, 76, 46, 255), .06f, .8f, .94f, .835f, Shapes.Rounded);
            int n = Stage.questionCount;
            for (int i = 0; i < n; i++)
            {
                float x = .27f + i * (.46f / Mathf.Max(1, n - 1));
                var vine = Panel("Vine " + (i + 1), worldRoot, new Color32(118, 150, 58, 255), new Vector2(x, .818f), new Vector2(x, .818f), Shapes.Rounded);
                vine.pivot = new Vector2(.5f, 1);
                vine.sizeDelta = new Vector2(9, VineLength);
                Part("Vine Knot", vine, new Color32(92, 120, 46, 255), Shapes.Circle, new Vector2(0, VineLength * .5f - 4), new Vector2(18, 14));
                for (int leaf = 0; leaf < 4; leaf++)
                {
                    var l = Part("Vine Leaf", vine, new Color32(86, 160, 70, 255), Shapes.Leaf, new Vector2(leaf % 2 == 0 ? -9 : 9, 90 - leaf * 60), new Vector2(14, 24), leaf % 2 == 0 ? 40 : -40);
                    Ambient.Add(l, Ambient.Mode.Sway, 10, 2.6f, leaf + i);
                }
                Part("Vine Loop", vine, new Color32(98, 128, 48, 255), Shapes.Circle, new Vector2(0, -VineLength * .5f + 5), new Vector2(15, 15));
                // vines hang from the top and sway; the swing animation pauses this while it moves the vine
                Ambient.Add(vine, Ambient.Mode.Sway, 3.5f, 1.1f, i * .8f);
                items.Add(vine);
            }
            BuildExplorer(.12f, .36f);
        }

        // ---- stage 3: hanging from a vine
        // The explorer is parented to the vine while hanging, so its raised hands stay on the
        // vine's end however the vine swings and whatever the screen size.

        private const float VineLength = 310f;   // canvas units
        private const float HandReach = 90f;     // feet to the middle of the raised hands

        private void HangPose(bool hanging)
        {
            if (explorer == null) return;
            // both hands wrap the vine, one just above the other
            MoveHand("Left Hand", hanging ? new Vector2(-5, 55) : new Vector2(-20, -10));
            MoveHand("Right Hand", hanging ? new Vector2(5, 49) : new Vector2(20, -10));
            foreach (var name in new[] { "Left Arm", "Right Arm" })
            {
                var arm = explorer.Find(name);
                if (arm != null) arm.gameObject.SetActive(hanging);
            }
        }

        private void MoveHand(string name, Vector2 position)
        {
            var hand = explorer.Find(name) as RectTransform;
            if (hand == null) return;
            hand.anchoredPosition = position;
            var ambient = hand.GetComponent<Ambient>();
            if (ambient != null) ambient.Capture();
        }

        private Vector2 ToWorldAnchor(Vector2 local)
        {
            var r = worldRoot.rect;
            return new Vector2((local.x - r.xMin) / r.width, (local.y - r.yMin) / r.height);
        }

        // Where the explorer's feet must be (as a worldRoot anchor) to hold the end of a resting vine.
        private Vector2 VineGrabAnchor(RectTransform vine)
        {
            Vector3 tip = vine.TransformPoint(new Vector3(0, -vine.rect.height + 4, 0));
            Vector2 local = worldRoot.InverseTransformPoint(tip);
            return ToWorldAnchor(local - new Vector2(0, HandReach));
        }

        private void AttachToVine(RectTransform vine)
        {
            explorer.SetParent(vine, false);
            explorer.anchorMin = explorer.anchorMax = new Vector2(.5f, 0);
            explorer.anchoredPosition = new Vector2(0, 4 - HandReach);
            explorer.localRotation = Quaternion.identity;
            HangPose(true);
        }

        // Lets go of the vine: back on the world layer at the same spot, under the effects layer.
        private void DetachExplorer()
        {
            if (explorer == null || explorer.parent == worldRoot) return;
            Vector3 feet = explorer.position;   // pivot is at the feet
            explorer.SetParent(worldRoot, false);
            explorer.localRotation = Quaternion.identity;
            explorer.anchoredPosition = Vector2.zero;
            var a = ToWorldAnchor(worldRoot.InverseTransformPoint(feet));
            PlaceAt(explorer, a.x, a.y);
            if (fxLayer != null) explorer.SetSiblingIndex(fxLayer.GetSiblingIndex());
        }

        // Stage 4 — the ant column marching to the camp.
        private void BuildAntWorld()
        {
            Backdrop("bg_stage_forest", new Color32(255, 236, 196, 255));   // warm afternoon light
            Rect("Ground", new Color32(160, 128, 82, 255), 0, 0, 1, .48f);
            Rect("Trail", new Color32(186, 154, 104, 255), 0, .26f, 1, .33f, Shapes.Rounded);
            var tent = Part("Tent", worldRoot, new Color32(214, 118, 72, 255), Shapes.Triangle, Vector2.zero, new Vector2(150, 120));
            tent.anchorMin = tent.anchorMax = new Vector2(.1f, .38f);
            var door = Part("Tent Door", tent, new Color32(120, 60, 40, 255), Shapes.Triangle, new Vector2(0, -24), new Vector2(46, 70));
            door.GetComponent<Image>().raycastTarget = false;
            var basket = CharacterRoot("Food Basket", worldRoot, new Vector2(60, 40));
            Part("Basket", basket, new Color32(176, 122, 64, 255), Shapes.Rounded, new Vector2(0, -6), new Vector2(56, 26));
            Part("Bread", basket, new Color32(240, 200, 110, 255), Shapes.Circle, new Vector2(-10, 10), new Vector2(24, 20));
            Part("Apple", basket, new Color32(220, 70, 70, 255), Shapes.Circle, new Vector2(12, 10), new Vector2(20, 20));
            PlaceAt(basket, .2f, .27f);
            antColumn = Panel("Ant Column", worldRoot, Color.clear, Vector2.zero, Vector2.one);
            int n = Stage.questionCount;
            for (int i = 0; i < n; i++)
            {
                var group = CharacterRoot("Ant Group " + (i + 1), antColumn, new Vector2(70, 26));
                for (int a = 0; a < 3; a++)
                {
                    var ant = BuildAnt(group, new Vector2(-22 + a * 22, -4), .9f);
                    Ambient.Add(ant, Ambient.Mode.Bob, 2.2f, 13, a * 1.4f + i);   // marching steps, kept in formation
                }
                PlaceAt(group, .55f + i * (.35f / Mathf.Max(1, n - 1)), .27f);
                items.Add(group);
            }
            BuildExplorer(.31f, .27f);
        }

        private RectTransform BuildAnt(Transform parent, Vector2 position, float scale)
        {
            var ant = Part("Ant", parent, Color.clear, null, position, new Vector2(24, 14) * scale);
            var body = new Color32(110, 38, 30, 255);
            Part("Abdomen", ant, body, Shapes.Circle, new Vector2(7, 0) * scale, new Vector2(11, 10) * scale);
            Part("Thorax", ant, body, Shapes.Circle, new Vector2(-1, 0) * scale, new Vector2(7, 7) * scale);
            Part("Head", ant, body, Shapes.Circle, new Vector2(-8, 1) * scale, new Vector2(8, 8) * scale);
            Part("Eye", ant, Color.white, Shapes.Circle, new Vector2(-10, 2) * scale, new Vector2(3, 3) * scale);
            var legs = Part("Leg", ant, body, Shapes.Rounded, new Vector2(0, -6) * scale, new Vector2(14, 2) * scale);
            Ambient.Add(legs, Ambient.Mode.Sway, 16, 14);
            Ambient.Add(Part("Antenna", ant, body, Shapes.Rounded, new Vector2(-12, 6) * scale, new Vector2(2, 7) * scale, 30), Ambient.Mode.Sway, 18, 6);
            return ant;
        }

        // Stage 5 — birds after the fruit basket.
        private void BuildBirdWorld()
        {
            Backdrop("bg_stage_hills", new Color32(255, 255, 255, 255));
            Rect("Sun", new Color32(255, 222, 140, 255), .82f, .7f, .92f, .88f, Shapes.Circle).GetComponent<Image>().preserveAspect = true;
            JungleClouds(4, .66f);
            Rect("Ground", new Color32(88, 140, 80, 255), 0, 0, 1, .27f);
            Rect("Ground Edge", new Color32(110, 165, 90, 255), 0, .25f, 1, .29f, Shapes.Rounded);
            var basket = CharacterRoot("Fruit Basket", worldRoot, new Vector2(96, 60));
            Part("Basket", basket, new Color32(176, 122, 64, 255), Shapes.Rounded, new Vector2(0, -14), new Vector2(92, 32));
            int fruits = Stage.maxMistakes;
            for (int i = 0; i < fruits; i++)
            {
                var color = i % 3 == 0 ? new Color32(226, 72, 72, 255) : i % 3 == 1 ? new Color32(250, 176, 60, 255) : new Color32(150, 90, 190, 255);
                extras.Add(Part("Fruit " + (i + 1), basket, color, Shapes.Circle, new Vector2(-34 + i * (68f / Mathf.Max(1, fruits - 1)), 6 + (i % 2) * 6), new Vector2(20, 20)));
            }
            PlaceAt(basket, .14f, .25f);
            int n = Stage.questionCount;
            for (int i = 0; i < n; i++)
            {
                var bird = BuildBird("Bird " + (i + 1));
                PlaceAt(bird, .42f + i * (.44f / Mathf.Max(1, n - 1)), .4f + (i % 2) * .06f);
                items.Add(bird);
            }
            BuildExplorer(.26f, .25f);
        }

        private RectTransform BuildBird(string name)
        {
            var bird = CharacterRoot(name, worldRoot, new Vector2(56, 46));
            var body = new Color32(98, 84, 150, 255);
            // All parts hover together; the wings flap fast (each bird slightly out of step).
            float phase = Random.Range(0f, 6f);
            var body2 = Part("Hover", bird, Color.clear, null, Vector2.zero, new Vector2(56, 46));
            var back = Part("Back Wing", body2, new Color32(60, 50, 104, 255), Shapes.Leaf, new Vector2(-4, 10), new Vector2(16, 30), 120);
            Part("Body", body2, body, Shapes.Circle, new Vector2(0, -2), new Vector2(42, 38));
            Part("Belly", body2, new Color32(232, 224, 246, 255), Shapes.Circle, new Vector2(4, -8), new Vector2(24, 20));
            var wing = Part("Wing", body2, new Color32(72, 60, 120, 255), Shapes.Leaf, new Vector2(-12, 2), new Vector2(18, 34), 60);
            Part("Beak", body2, new Color32(246, 160, 50, 255), Shapes.Triangle, new Vector2(24, 2), new Vector2(14, 14), -90);
            Part("Eye", body2, Color.white, Shapes.Circle, new Vector2(10, 7), new Vector2(12, 12));
            Part("Pupil", body2, new Color32(40, 30, 40, 255), Shapes.Circle, new Vector2(12, 6), new Vector2(6, 6));
            Part("Brow", body2, new Color32(40, 30, 40, 255), Shapes.Rounded, new Vector2(10, 14), new Vector2(13, 3), -18);
            Ambient.Add(wing, Ambient.Mode.Flap, 32, 13, phase);
            Ambient.Add(back, Ambient.Mode.Flap, 26, 13, phase + .4f);
            Ambient.Add(body2, Ambient.Mode.Bob, 5, 3.4f, phase);
            return bird;
        }

        // ================================================================ stage visuals

        private float StepFraction(int index) => (index + 1f) / Stage.questionCount;

        private IEnumerator StageProgressVisual(int index)
        {
            index = Mathf.Clamp(index, 0, items.Count - 1);
            switch (activeStage)
            {
                case 0:
                {
                    var plank = items[index];
                    plank.gameObject.SetActive(true);
                    var image = plank.GetComponent<Image>();
                    image.color = new Color32(243, 202, 105, 255);
                    float start = Mathf.Lerp(.24f, .74f, index / (float)Stage.questionCount), end = Mathf.Lerp(.24f, .74f, StepFraction(index));
                    yield return Tween(.8f, p =>
                    {
                        float s = Mathf.SmoothStep(0, 1, p);
                        PlaceAt(explorer, reduceMotion ? end : Mathf.Lerp(start, end, s), .39f);
                        explorer.anchoredPosition = reduceMotion ? Vector2.zero : new Vector2(0, Mathf.Sin(p * Mathf.PI * 2) * 12);
                        plank.anchoredPosition = reduceMotion ? Vector2.zero : new Vector2(0, 45 * (1 - Mathf.Clamp01(p * 2)));
                    });
                    explorer.anchoredPosition = plank.anchoredPosition = Vector2.zero;
                    image.color = new Color32(178, 123, 71, 255);
                    // the plank clicks into place: small squash and sawdust
                    Burst(plank, new Color32(236, 200, 140, 255), 6);
                    yield return Tween(.18f, p => plank.localScale = new Vector3(1 + .12f * Mathf.Sin(p * Mathf.PI), 1 - .2f * Mathf.Sin(p * Mathf.PI), 1));
                    plank.localScale = Vector3.one;
                    break;
                }
                case 1:
                {
                    var bush = items[index];
                    float startX = AnchorOf(explorer).x, endX = AnchorOf(bush).x - .03f;
                    ExplorerPose(CharacterPose.Walk, true);
                    yield return Tween(.45f, p => PlaceAt(explorer, Mathf.Lerp(startX, endX, reduceMotion ? 1 : p), .28f));
                    ExplorerPose(CharacterPose.Attack);
                    Burst(bush, new Color32(80, 160, 80, 255), 12, Shapes.Leaf);
                    yield return Tween(.35f, p => bush.localScale = Vector3.one * (reduceMotion ? 0 : 1 - p));
                    bush.gameObject.SetActive(false);
                    break;
                }
                case 2:
                {
                    var vine = items[index];
                    DetachExplorer();          // let go of the previous vine (or leave the platform)
                    HangPose(true);            // reach up for the next one
                    SetAmbient(vine, false);
                    vine.localRotation = Quaternion.identity;
                    Vector2 from = AnchorOf(explorer), to = VineGrabAnchor(vine);
                    Sfx(whooshClip);
                    yield return Tween(.7f, p =>
                    {
                        float s = Mathf.SmoothStep(0, 1, p);
                        Vector2 pos = Vector2.Lerp(from, to, reduceMotion ? 1 : s);
                        pos.y += reduceMotion ? 0 : Mathf.Sin(s * Mathf.PI) * .06f;   // small leap
                        PlaceAt(explorer, pos.x, pos.y);
                    });
                    // grab the end of the vine; it swings with the explorer hanging from it
                    AttachToVine(vine);
                    yield return Tween(.9f, p => vine.localRotation = Quaternion.Euler(0, 0, reduceMotion ? 0 : Mathf.Sin(p * Mathf.PI * 3) * 12 * (1 - p)));
                    vine.localRotation = Quaternion.identity;
                    SetAmbient(vine, true);
                    break;
                }
                case 3:
                {
                    var group = FrontAntGroup();
                    if (group == null) break;
                    ExplorerPose(CharacterPose.Attack);
                    yield return Projectile(explorer, group, new Color32(110, 180, 80, 255), Shapes.Leaf, new Vector2(18, 30), .35f, 40, 360);
                    Burst(group, new Color32(240, 220, 140, 255), 8);
                    float startX = AnchorOf(group).x;
                    yield return Tween(.5f, p =>
                    {
                        PlaceAt(group, Mathf.Lerp(startX, 1.1f, reduceMotion ? 1 : p), .27f);
                        group.localScale = new Vector3(-1, 1, 1);
                    });
                    group.gameObject.SetActive(false);
                    break;
                }
                default:
                {
                    var bird = items[index];
                    ExplorerPose(CharacterPose.Attack);
                    Burst(explorer, new Color32(255, 240, 160, 255), 6, Shapes.Star);
                    Vector2 start = AnchorOf(bird);
                    yield return Tween(.6f, p =>
                    {
                        PlaceAt(bird, start.x + (reduceMotion ? .6f : p * .6f), start.y + (reduceMotion ? .6f : p * .6f));
                        bird.localRotation = Quaternion.Euler(0, 0, reduceMotion ? 0 : Mathf.Sin(p * 30) * 12);
                    });
                    bird.gameObject.SetActive(false);
                    break;
                }
            }
        }

        private RectTransform FrontAntGroup()
        {
            RectTransform front = null;
            foreach (var g in items)
                if (g.gameObject.activeSelf && (front == null || AnchorOf(g).x < AnchorOf(front).x)) front = g;
            return front;
        }

        private IEnumerator StageWrongVisual()
        {
            switch (activeStage)
            {
                case 0:
                    // the whole bridge wobbles: rope and every plank already in place
                    foreach (var plank in items) if (plank.gameObject.activeSelf) StartCoroutine(Shake(plank, .4f, 4));
                    yield return Shake(bridgeRope, .4f, 6);
                    break;
                case 1:
                {
                    // The next bush grows thicker for a moment.
                    var bush = items[Mathf.Clamp(learningCorrect, 0, items.Count - 1)];
                    var leaves = bush.GetComponentsInChildren<Image>();
                    yield return Tween(.35f, p => bush.localScale = Vector3.one * (1 + (reduceMotion ? 0 : .14f * Mathf.Sin(p * Mathf.PI))));
                    foreach (var leaf in leaves) if (leaf.color.a > 0) leaf.color = Color.Lerp(leaf.color, new Color32(20, 70, 40, 255), .15f);
                    break;
                }
                case 2:
                {
                    var vine = learningCorrect > 0 ? items[learningCorrect - 1] : null;
                    if (vine != null && explorer.parent == vine)
                    {
                        // the vine jerks hard and the hands slip a little, but they still hold on
                        SetAmbient(vine, false);
                        Vector2 hold = explorer.anchoredPosition;
                        yield return Tween(.5f, p =>
                        {
                            float sway = reduceMotion ? 0 : Mathf.Sin(p * Mathf.PI * 4) * (1 - p);
                            vine.localRotation = Quaternion.Euler(0, 0, sway * 14);
                            explorer.anchoredPosition = hold - new Vector2(0, reduceMotion ? 0 : Mathf.Sin(p * Mathf.PI) * 5);
                        });
                        vine.localRotation = Quaternion.identity;
                        explorer.anchoredPosition = hold;
                        SetAmbient(vine, true);
                    }
                    else
                    {
                        // still on the platform: a wobble
                        yield return Tween(.4f, p =>
                        {
                            float sway = reduceMotion ? 0 : Mathf.Sin(p * Mathf.PI * 4) * (1 - p);
                            explorer.anchoredPosition = new Vector2(sway * 10, 0);
                        });
                        explorer.anchoredPosition = Vector2.zero;
                    }
                    break;
                }
                case 3:
                {
                    // The whole column marches one step closer to the camp.
                    float step = (.55f - .26f) / Stage.maxMistakes;
                    var starts = new List<float>();
                    foreach (var g in items) starts.Add(AnchorOf(g).x);
                    yield return Tween(.45f, p =>
                    {
                        for (int i = 0; i < items.Count; i++)
                            if (items[i].gameObject.activeSelf) PlaceAt(items[i], starts[i] - step * (reduceMotion ? 1 : p), .27f);
                    });
                    break;
                }
                default:
                {
                    var bird = NextActive(items);
                    var fruit = NextActive(extras);
                    if (bird == null || fruit == null) break;
                    Vector2 start = AnchorOf(bird), target = new Vector2(.14f, .3f);
                    yield return Tween(.35f, p => PlaceAt(bird, Mathf.Lerp(start.x, target.x, reduceMotion ? 1 : p), Mathf.Lerp(start.y, target.y, reduceMotion ? 1 : p)));
                    fruit.gameObject.SetActive(false);
                    yield return Tween(.35f, p => PlaceAt(bird, Mathf.Lerp(target.x, start.x, reduceMotion ? 1 : p), Mathf.Lerp(target.y, start.y, reduceMotion ? 1 : p)));
                    break;
                }
            }
        }

        private static RectTransform NextActive(List<RectTransform> list)
        {
            foreach (var r in list) if (r.gameObject.activeSelf) return r;
            return null;
        }

        private IEnumerator StageFailVisual()
        {
            switch (activeStage)
            {
                case 0:
                {
                    bridgeRope.gameObject.SetActive(false);
                    float startX = AnchorOf(explorer).x;
                    yield return Tween(1.1f, t =>
                    {
                        for (int i = 0; i < items.Count; i++)
                        {
                            float fall = Mathf.Clamp01((t * 1.1f - i * .035f) / .75f);
                            var plank = items[i];
                            var image = plank.GetComponent<Image>();
                            var color = image.color;
                            if (reduceMotion) { plank.anchoredPosition = Vector2.zero; plank.localRotation = Quaternion.identity; color.a = 0; }
                            else
                            {
                                plank.anchoredPosition = new Vector2((i - (items.Count - 1) / 2f) * fall * 12, -200 * fall * fall);
                                plank.localRotation = Quaternion.Euler(0, 0, (i % 2 == 0 ? 50 : -50) * fall);
                                color.a = 1 - fall;
                            }
                            image.color = color;
                        }
                        // Keep the explorer safe on the bank while the bridge collapses.
                        PlaceAt(explorer, reduceMotion ? .24f : Mathf.Lerp(startX, .24f, Mathf.Clamp01(t * 1.8f)), .39f);
                    });
                    break;
                }
                case 1:
                {
                    var growing = new List<RectTransform>();
                    foreach (var bush in items) if (!bush.gameObject.activeSelf) { bush.gameObject.SetActive(true); growing.Add(bush); }
                    float startX = AnchorOf(explorer).x;
                    yield return Tween(.9f, p =>
                    {
                        foreach (var bush in growing) bush.localScale = Vector3.one * (reduceMotion ? 1 : p);
                        PlaceAt(explorer, Mathf.Lerp(startX, .18f, reduceMotion ? 1 : p), .28f);
                    });
                    break;
                }
                case 2:
                {
                    DetachExplorer();   // the hands slip off the vine
                    Vector2 start = AnchorOf(explorer);
                    yield return Tween(.9f, p => PlaceAt(explorer, start.x, Mathf.Lerp(start.y, .15f, reduceMotion ? 1 : p * p)));
                    HangPose(false);
                    Burst(explorer, new Color32(170, 190, 90, 255), 12, Shapes.Leaf);
                    yield return Wait(.3f);
                    break;
                }
                case 3:
                {
                    var starts = new List<float>();
                    foreach (var g in items) starts.Add(AnchorOf(g).x);
                    yield return Tween(.8f, p =>
                    {
                        for (int i = 0; i < items.Count; i++)
                            if (items[i].gameObject.activeSelf) PlaceAt(items[i], Mathf.Lerp(starts[i], .17f + i * .02f, reduceMotion ? 1 : p), .27f);
                    });
                    break;
                }
                default:
                    foreach (var fruit in extras) fruit.gameObject.SetActive(false);
                    yield return Wait(.6f);
                    break;
            }
        }

        private IEnumerator StageCompleteVisual()
        {
            switch (activeStage)
            {
                case 0:
                {
                    // The rabbit crosses the finished bridge.
                    yield return Tween(1.6f, p =>
                    {
                        PlaceAt(rabbit, Mathf.Lerp(.16f, .84f, reduceMotion ? 1 : p), .39f);
                        rabbit.anchoredPosition = reduceMotion ? Vector2.zero : new Vector2(0, Mathf.Abs(Mathf.Sin(p * Mathf.PI * 6)) * 10);
                    });
                    rabbit.anchoredPosition = Vector2.zero;
                    PlaceAt(explorer, .8f, .4f);
                    break;
                }
                case 1:
                {
                    float startX = AnchorOf(explorer).x;
                    yield return Tween(.7f, p => PlaceAt(explorer, Mathf.Lerp(startX, .86f, reduceMotion ? 1 : p), .28f));
                    break;
                }
                case 2:
                {
                    DetachExplorer();   // let go of the last vine and land on the platform
                    Vector2 start = AnchorOf(explorer);
                    yield return Tween(.7f, p => PlaceAt(explorer, Mathf.Lerp(start.x, .88f, reduceMotion ? 1 : p), Mathf.Lerp(start.y, .36f, reduceMotion ? 1 : p) + (reduceMotion ? 0 : Mathf.Sin(p * Mathf.PI) * .08f)));
                    HangPose(false);
                    break;
                }
                default:
                    yield return Wait(.4f);
                    break;
            }
            Burst(explorer, Gold, 14, Shapes.Star);
            yield return Wait(.5f);
        }

        // World as it looks after the learning phase (used when starting directly at the boss).
        private void ApplyLearningCompleteState()
        {
            switch (activeStage)
            {
                case 0:
                    foreach (var plank in items) plank.gameObject.SetActive(true);
                    PlaceAt(rabbit, .84f, .39f);
                    PlaceAt(explorer, .8f, .4f);
                    break;
                case 1:
                    foreach (var bush in items) bush.gameObject.SetActive(false);
                    PlaceAt(explorer, .86f, .28f);
                    break;
                case 2:
                    PlaceAt(explorer, .88f, .36f);
                    break;
                default:
                    foreach (var item in items) item.gameObject.SetActive(false);
                    break;
            }
        }
    }
}
