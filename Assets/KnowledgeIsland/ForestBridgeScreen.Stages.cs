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
                case 0: return "Sửa cầu để giúp thỏ qua sông nhé!\nĐọc phép tính rồi chạm vào đáp án đúng.\nMỗi câu đúng lắp thêm 1 tấm ván.\nSai đủ " + s.maxMistakes + " lần trong cả màn thì cầu sẽ gãy!\nSửa xong cầu, cá sấu sẽ xuất hiện." + level;
                case 1: return "Bụi rậm chắn lối đi!\nMỗi câu đúng phát quang 1 bụi cây.\nMỗi câu sai làm bụi rậm mọc dày thêm.\nSai đủ " + s.maxMistakes + " lần thì rừng khép lại.\nMở xong đường, bạn Nhện sẽ chặn lối." + level;
                case 2: return "Đu dây qua khu rừng!\nMỗi câu đúng giúp em đu sang dây tiếp theo.\nMỗi câu có " + Mathf.RoundToInt(s.secondsPerQuestion) + " giây; hết giờ hoặc sai là trượt tay.\nTrượt tay " + s.maxMistakes + " lần thì rơi xuống đống lá mềm.\nCuối đường, Tinh tinh đang chờ!" + level;
                case 3: return "Bầy kiến đang tiến về lều trại!\nMỗi câu đúng đẩy lùi 1 đoàn kiến.\nMỗi câu sai, bầy kiến tiến gần lều hơn.\nKiến tới lều sau " + s.maxMistakes + " lần sai.\nĐẩy lùi hết, Kiến chúa sẽ xuất hiện." + level;
                default: return "Bầy chim muốn lấy giỏ trái cây!\nMỗi câu đúng đuổi 1 chú chim bay đi.\nMỗi câu sai, một chú chim lấy mất 1 trái cây.\nHết " + s.maxMistakes + " trái cây là thua.\nĐuổi hết bầy chim, Kền kền mẹ sẽ bay tới." + level;
            }
        }

        // ================================================================ learning flow

        private void NextLearningQuestion()
        {
            questionMistakes = 0;
            answered = false;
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
            ShowAnswerBubble(choice, right);
            if (right) StartCoroutine(LearningCorrect(choice));
            else RegisterMistake(choice);
        }

        private void LearningTimeout()
        {
            if (!started || failed || answered || animating) return;
            RegisterMistake(-1);
        }

        private void RegisterMistake(int choice)
        {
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
            string lead = choice < 0 ? "Hết giờ! Dây đu lắc mạnh, em trượt tay. " : "Chưa đúng. ";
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

        private void Trees(Color32 trunk, Color32 canopy, int count, float bottom)
        {
            for (int i = 0; i < count; i++)
            {
                float x = i / (float)(count - 1);
                Rect("Tree Trunk", trunk, x - .014f, bottom, x + .014f, 1);
                Rect("Tree Canopy", canopy, x - .07f, .74f, x + .07f, 1.05f, Shapes.Circle);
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

        private void BuildExplorer(float x, float y)
        {
            explorer = CharacterRoot("Little Explorer", worldRoot, new Vector2(60, 86));
            var skin = new Color32(244, 191, 139, 255);
            var dark = new Color32(70, 50, 42, 255);
            Part("Backpack", explorer, new Color32(144, 95, 57, 255), Shapes.Rounded, new Vector2(-20, -2), new Vector2(18, 30));
            Part("Left Boot", explorer, dark, Shapes.Rounded, new Vector2(-9, -37), new Vector2(15, 12));
            Part("Right Boot", explorer, dark, Shapes.Rounded, new Vector2(9, -37), new Vector2(15, 12));
            Part("Trousers", explorer, new Color32(55, 90, 100, 255), Shapes.Rounded, new Vector2(0, -24), new Vector2(30, 20));
            Part("Shirt", explorer, new Color32(239, 179, 56, 255), Shapes.Rounded, new Vector2(0, -4), new Vector2(36, 30));
            Part("Left Hand", explorer, skin, Shapes.Circle, new Vector2(-20, -10), new Vector2(11, 11));
            Part("Right Hand", explorer, skin, Shapes.Circle, new Vector2(20, -10), new Vector2(11, 11));
            Part("Face", explorer, skin, Shapes.Circle, new Vector2(0, 20), new Vector2(34, 34));
            Part("Hat Brim", explorer, new Color32(240, 204, 128, 255), Shapes.Rounded, new Vector2(0, 33), new Vector2(54, 9));
            Part("Hat Crown", explorer, new Color32(204, 151, 80, 255), Shapes.Rounded, new Vector2(0, 39), new Vector2(32, 14));
            Part("Left Eye", explorer, dark, Shapes.Circle, new Vector2(-6, 21), new Vector2(5, 6));
            Part("Right Eye", explorer, dark, Shapes.Circle, new Vector2(7, 21), new Vector2(5, 6));
            Part("Cheek", explorer, new Color32(240, 150, 140, 255), Shapes.Circle, new Vector2(12, 14), new Vector2(6, 4));
            Part("Smile", explorer, dark, Shapes.Rounded, new Vector2(1, 12), new Vector2(9, 3));
            PlaceAt(explorer, x, y);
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
            PlaceAt(rabbit, x, y);
        }

        // Stage 1 — bridge over the river (kept from the approved layout).
        private void BuildBridgeWorld()
        {
            worldRoot.GetComponent<Image>().color = new Color32(24, 65, 61, 255);
            Trees(new Color32(39, 84, 69, 255), new Color32(31, 77, 63, 255), 11, .25f);
            Rect("River", new Color32(57, 140, 157, 255), .27f, 0, .73f, .56f);
            for (int i = 0; i < 6; i++) Rect("Ripple", new Color32(120, 190, 205, 120), .3f + i * .07f, .08f + (i % 2) * .1f, .34f + i * .07f, .09f + (i % 2) * .1f, Shapes.Rounded);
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
            worldRoot.GetComponent<Image>().color = new Color32(22, 60, 44, 255);
            Trees(new Color32(36, 76, 52, 255), new Color32(30, 86, 56, 255), 9, .3f);
            Rect("Grass", new Color32(70, 120, 66, 255), 0, .2f, 1, .5f);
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
                PlaceAt(bush, x, .26f);
                items.Add(bush);
            }
            BuildExplorer(.18f, .28f);
        }

        // Stage 3 — vines between the trees.
        private void BuildVineWorld()
        {
            worldRoot.GetComponent<Image>().color = new Color32(40, 98, 70, 255);
            Rect("Soft Leaves", new Color32(120, 150, 70, 255), 0, 0, 1, .2f);
            for (int i = 0; i < 9; i++) Rect("Leaf Pile", new Color32(160, 176, 82, 255), i * .12f, .1f, i * .12f + .14f, .24f, Shapes.Circle);
            Rect("Left Tree", new Color32(98, 70, 44, 255), .02f, 0, .1f, 1);
            Rect("Right Tree", new Color32(98, 70, 44, 255), .9f, 0, .98f, 1);
            Rect("Left Platform", new Color32(150, 104, 62, 255), .02f, .33f, .2f, .36f, Shapes.Rounded);
            Rect("Right Platform", new Color32(150, 104, 62, 255), .8f, .33f, .98f, .36f, Shapes.Rounded);
            for (int i = 0; i < 10; i++) Rect("Canopy", new Color32(34, 104, 60, 255), i * .11f - .04f, .76f, i * .11f + .12f, 1.06f, Shapes.Circle);
            int n = Stage.questionCount;
            for (int i = 0; i < n; i++)
            {
                float x = .27f + i * (.46f / Mathf.Max(1, n - 1));
                var vine = Panel("Vine " + (i + 1), worldRoot, new Color32(118, 150, 58, 255), new Vector2(x, .82f), new Vector2(x, .82f), Shapes.Rounded);
                vine.pivot = new Vector2(.5f, 1);
                vine.sizeDelta = new Vector2(9, 310);
                for (int leaf = 0; leaf < 4; leaf++)
                    Part("Vine Leaf", vine, new Color32(86, 160, 70, 255), Shapes.Leaf, new Vector2(leaf % 2 == 0 ? -9 : 9, 90 - leaf * 60), new Vector2(14, 24), leaf % 2 == 0 ? 40 : -40);
                items.Add(vine);
            }
            BuildExplorer(.12f, .36f);
        }

        // Stage 4 — the ant column marching to the camp.
        private void BuildAntWorld()
        {
            worldRoot.GetComponent<Image>().color = new Color32(70, 118, 84, 255);
            Trees(new Color32(84, 96, 58, 255), new Color32(64, 120, 70, 255), 7, .45f);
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
                for (int a = 0; a < 3; a++) BuildAnt(group, new Vector2(-22 + a * 22, -4), .9f);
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
            Part("Leg", ant, body, Shapes.Rounded, new Vector2(0, -6) * scale, new Vector2(14, 2) * scale);
            return ant;
        }

        // Stage 5 — birds after the fruit basket.
        private void BuildBirdWorld()
        {
            worldRoot.GetComponent<Image>().color = new Color32(104, 156, 190, 255);
            Rect("Sun", new Color32(255, 222, 140, 255), .82f, .62f, .92f, .8f, Shapes.Circle).GetComponent<Image>().preserveAspect = true;
            for (int i = 0; i < 4; i++) Rect("Cloud", new Color32(236, 244, 250, 220), .3f + i * .17f, .6f + (i % 2) * .08f, .42f + i * .17f, .7f + (i % 2) * .08f, Shapes.Circle);
            Rect("Hills", new Color32(110, 160, 92, 255), -.2f, -.1f, .6f, .4f, Shapes.Circle);
            Rect("Hills", new Color32(96, 150, 84, 255), .4f, -.15f, 1.2f, .36f, Shapes.Circle);
            Rect("Ground", new Color32(88, 140, 80, 255), 0, 0, 1, .27f);
            Rect("Tree Trunk", new Color32(110, 78, 50, 255), .03f, .2f, .07f, .7f);
            Rect("Tree Crown", new Color32(60, 130, 70, 255), -.04f, .55f, .15f, .9f, Shapes.Circle);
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
            Part("Wing", bird, new Color32(72, 60, 120, 255), Shapes.Leaf, new Vector2(-12, 2), new Vector2(18, 34), 60);
            Part("Body", bird, body, Shapes.Circle, new Vector2(0, -2), new Vector2(42, 38));
            Part("Belly", bird, new Color32(232, 224, 246, 255), Shapes.Circle, new Vector2(4, -8), new Vector2(24, 20));
            Part("Beak", bird, new Color32(246, 160, 50, 255), Shapes.Triangle, new Vector2(24, 2), new Vector2(14, 14), -90);
            Part("Eye", bird, Color.white, Shapes.Circle, new Vector2(10, 7), new Vector2(12, 12));
            Part("Pupil", bird, new Color32(40, 30, 40, 255), Shapes.Circle, new Vector2(12, 6), new Vector2(6, 6));
            Part("Brow", bird, new Color32(40, 30, 40, 255), Shapes.Rounded, new Vector2(10, 14), new Vector2(13, 3), -18);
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
                    break;
                }
                case 1:
                {
                    var bush = items[index];
                    float startX = AnchorOf(explorer).x, endX = AnchorOf(bush).x - .03f;
                    yield return Tween(.45f, p => PlaceAt(explorer, Mathf.Lerp(startX, endX, reduceMotion ? 1 : p), .28f));
                    Burst(bush, new Color32(80, 160, 80, 255), 12, Shapes.Leaf);
                    yield return Tween(.35f, p => bush.localScale = Vector3.one * (reduceMotion ? 0 : 1 - p));
                    bush.gameObject.SetActive(false);
                    break;
                }
                case 2:
                {
                    var vine = items[index];
                    Vector2 from = AnchorOf(explorer), to = new Vector2(AnchorOf(vine).x, .3f);
                    yield return Tween(.7f, p =>
                    {
                        float s = Mathf.SmoothStep(0, 1, p);
                        Vector2 pos = Vector2.Lerp(from, to, reduceMotion ? 1 : s);
                        pos.y -= reduceMotion ? 0 : Mathf.Sin(s * Mathf.PI) * .07f;
                        PlaceAt(explorer, pos.x, pos.y);
                        vine.localRotation = Quaternion.Euler(0, 0, reduceMotion ? 0 : Mathf.Sin(p * Mathf.PI) * -10);
                    });
                    vine.localRotation = Quaternion.identity;
                    break;
                }
                case 3:
                {
                    var group = FrontAntGroup();
                    if (group == null) break;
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
                    yield return Shake(bridgeRope, .35f, 5);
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
                    Vector2 origin = AnchorOf(explorer);
                    yield return Tween(.4f, p =>
                    {
                        float sway = reduceMotion ? 0 : Mathf.Sin(p * Mathf.PI * 4) * (1 - p);
                        if (vine != null) vine.localRotation = Quaternion.Euler(0, 0, sway * 8);
                        explorer.anchoredPosition = new Vector2(sway * 10, reduceMotion ? 0 : -Mathf.Sin(p * Mathf.PI) * 10);
                    });
                    if (vine != null) vine.localRotation = Quaternion.identity;
                    explorer.anchoredPosition = Vector2.zero;
                    PlaceAt(explorer, origin.x, origin.y);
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
                    Vector2 start = AnchorOf(explorer);
                    yield return Tween(.9f, p => PlaceAt(explorer, start.x, Mathf.Lerp(start.y, .15f, reduceMotion ? 1 : p * p)));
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
                    Vector2 start = AnchorOf(explorer);
                    yield return Tween(.7f, p => PlaceAt(explorer, Mathf.Lerp(start.x, .88f, reduceMotion ? 1 : p), Mathf.Lerp(start.y, .36f, p) + (reduceMotion ? 0 : Mathf.Sin(p * Mathf.PI) * .08f)));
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
