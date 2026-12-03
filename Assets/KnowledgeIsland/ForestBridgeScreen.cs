using System;
using System.Collections;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace KnowledgeIsland
{
    // Entry point of the game (the only component in Assets/Scenes/ForestBridge.unity).
    // Builds the whole UI at runtime. Split into partial files:
    //   ForestBridgeScreen.cs         core: menu, HUD, overlays, saving, audio, shared effects
    //   ForestBridgeScreen.Stages.cs  stage worlds 1–5 and the learning phase
    //   ForestBridgeScreen.Boss.cs    boss battles (stages 1–5)
    //   ForestBridgeScreen.Boat.cs    stage 6, the boat river
    public sealed partial class ForestBridgeScreen : MonoBehaviour
    {
        // ------------------------------------------------------------ Inspector tuning
        [Header("Màn 1–6: phần học tập (màn 6 chỉ dùng tiêu đề)")]
        [SerializeField] private StageTuning[] stages = GameDefaults.Stages();
        [Header("Boss cuối màn 1–5")]
        [SerializeField] private BossTuning[] bosses = GameDefaults.Bosses();
        [Header("Màn 6: chèo thuyền")]
        [SerializeField] private BoatTuning boat = new BoatTuning();

        private const int StageCount = ProgressRules.StageCount;
        private const int BoatStage = 5;
        private const string SavePrefix = "KnowledgeIsland.Bridge.";   // settings (kept from earlier builds)
        private const string ProgressPrefix = "KnowledgeIsland.V2.";    // 6-stage progress

        private static readonly string[] StageActivities =
        {
            "Xây cầu • Boss: Cá sấu", "Phá bụi rậm • Boss: Nhện", "Đu dây • Boss: Tinh tinh",
            "Chặn bầy kiến • Boss: Kiến chúa", "Đuổi bầy chim • Boss: Kền kền mẹ", "Chèo thuyền • Không có boss"
        };

        private enum Phase { Home, Learning, BossIntro, Boss, Boat, Result }

        // ------------------------------------------------------------ colours
        private static readonly Color32 Cream = new Color32(251, 244, 222, 255);
        private static readonly Color32 DarkGreen = new Color32(29, 83, 65, 255);
        private static readonly Color32 BodyText = new Color32(43, 65, 57, 255);
        private static readonly Color32 LightText = new Color32(249, 243, 221, 255);
        private static readonly Color32 ButtonGreen = new Color32(48, 128, 92, 255);
        private static readonly Color32 AnswerIdle = new Color32(246, 240, 214, 255);
        private static readonly Color32 AnswerRight = new Color32(150, 214, 142, 255);
        private static readonly Color32 AnswerWrong = new Color32(247, 190, 146, 255);
        private static readonly Color32 Gold = new Color32(244, 190, 60, 255);
        private static readonly Color32 StarOff = new Color32(190, 194, 180, 255);

        // ------------------------------------------------------------ UI references
        private Font font, boldFont;
        private RectTransform canvasRect, worldRoot, hud, fxLayer, bubbleLayer;
        private Text breadcrumb, stageTitle, progressLabel, mistakesLabel, questionLabel, status;
        private Button soundButton, pauseButton, guideButton;
        private RectTransform questionPanel, statusRect, progressRect, mistakesRect, pauseRect;
        private readonly Button[] answerButtons = new Button[4];
        private readonly Text[] answerLabels = new Text[4];
        private readonly RectTransform[] answerRects = new RectTransform[4];
        private readonly Vector2[] answerAnchorMin = new Vector2[4], answerAnchorMax = new Vector2[4];
        private int visibleAnswers = 3;
        private RectTransform timerTrack, timerFill;
        private Text timerLabel;
        private RectTransform heartsRoot;
        private readonly Image[] hearts = new Image[6];
        private RectTransform bossPanel, bossHpFill;
        private Text bossNameLabel, bossHpLabel;

        private GameObject guide;
        private Text guideTitle, guideText;
        private Button guidePrimary, guideSecondary;
        private Action guidePrimaryAction, guideSecondaryAction;

        private GameObject resultOverlay;
        private Text resultTitle, resultSummary, resultMessage;
        private readonly Image[] resultStars = new Image[3];
        private Button resultPrimary, resultSecondary, resultHome;
        private Action resultPrimaryAction, resultSecondaryAction;

        private GameObject home;
        private CanvasGroup homeInteraction;
        private Text homeProgress, homeNotice;
        private RectTransform xpFill;
        private readonly Button[] stageButtons = new Button[StageCount];
        private readonly Image[,] stageStars = new Image[StageCount, 3];
        private Button homeSound;

        private GameObject settingsOverlay, pauseOverlay;
        private Button motionButton, previewMusicButton;

        // ------------------------------------------------------------ state
        private Phase phase = Phase.Home;
        private int activeStage;
        private bool started, animating, paused, failed;
        private bool muted, reduceMotion;
        private float musicVolume = .12f, effectsVolume = .35f;
        private QuestionDeck deck;
        private Question current;
        private float timerTotal, timerLeft;
        private bool timerActive;
        private bool resultRecorded, gainedLevel, openedNextStage, finishedGame, rewardFeedbackStarted;
        private int awardedXp;
        private GameObject activeBubble;
        private Coroutine bubbleRoutine;

        private bool GameplayPaused => paused || (guide != null && guide.activeSelf);

        // ------------------------------------------------------------ audio
        private AudioSource musicSource, effectSource;
        private AudioClip forestMusic, bossMusic, boatMusic;
        private AudioClip correctClip, retryClip, completeClip, failureClip, xpClip, levelUpClip, unlockClip;
        private AudioClip attackClip, bossHurtClip, playerHurtClip, splashClip, pickupClip, tearClip, roarClip;

        // ================================================================ lifecycle

        private void OnValidate() => EnsureTuning();

        private void EnsureTuning()
        {
            var defaultStages = GameDefaults.Stages();
            var defaultBosses = GameDefaults.Bosses();
            if (stages == null || stages.Length != StageCount)
            {
                var fixedStages = defaultStages;
                for (int i = 0; stages != null && i < Mathf.Min(stages.Length, StageCount); i++)
                    if (stages[i] != null) fixedStages[i] = stages[i];
                stages = fixedStages;
            }
            if (bosses == null || bosses.Length != StageCount - 1)
            {
                var fixedBosses = defaultBosses;
                for (int i = 0; bosses != null && i < Mathf.Min(bosses.Length, StageCount - 1); i++)
                    if (bosses[i] != null) fixedBosses[i] = bosses[i];
                bosses = fixedBosses;
            }
            for (int i = 0; i < StageCount; i++)
            {
                if (stages[i] == null) stages[i] = defaultStages[i];
                if (string.IsNullOrEmpty(stages[i].title)) stages[i].title = defaultStages[i].title;
            }
            for (int i = 0; i < StageCount - 1; i++)
            {
                if (bosses[i] == null) bosses[i] = defaultBosses[i];
                if (string.IsNullOrEmpty(bosses[i].bossName)) bosses[i].bossName = defaultBosses[i].bossName;
            }
            if (boat == null) boat = new BoatTuning();
        }

        private void Awake()
        {
            EnsureTuning();
            Application.targetFrameRate = 60;
            if (Camera.main == null)
            {
                var cameraObject = new GameObject("Main Camera", typeof(Camera));
                cameraObject.tag = "MainCamera";
                var cam = cameraObject.GetComponent<Camera>();
                cam.orthographic = true;
                cam.clearFlags = CameraClearFlags.SolidColor;
                cam.backgroundColor = new Color32(24, 65, 61, 255);
                cameraObject.transform.position = new Vector3(0, 0, -10);
            }
            font = Resources.Load<Font>("Fonts/BeVietnamPro-Medium");
            boldFont = Resources.Load<Font>("Fonts/BeVietnamPro-Bold");
            if (font == null) font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            if (boldFont == null) boldFont = font;
            muted = PlayerPrefs.GetInt(SavePrefix + "Muted", 0) == 1;
            musicVolume = Mathf.Clamp01(PlayerPrefs.GetFloat(SavePrefix + "MusicVolume", .12f));
            effectsVolume = Mathf.Clamp01(PlayerPrefs.GetFloat(SavePrefix + "EffectsVolume", .35f));
            reduceMotion = PlayerPrefs.GetInt(SavePrefix + "ReduceMotion", 0) == 1;
            SetupAudio();

            var canvasObject = new GameObject("Knowledge Island Canvas", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            var canvas = canvasObject.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            var scaler = canvasObject.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1280, 720);
            scaler.matchWidthOrHeight = .5f;
            canvasRect = (RectTransform)canvasObject.transform;

            worldRoot = Panel("World", canvasRect, new Color32(24, 65, 61, 255), Vector2.zero, Vector2.one);
            BuildHud(canvasRect);
            BuildGuide(canvasRect);
            BuildResultPanel(canvasRect);
            BuildHome(canvasRect);
            BuildSettings(canvasRect);
            BuildPause(canvasRect);
            if (FindAnyObjectByType<EventSystem>() == null)
                new GameObject("EventSystem", typeof(EventSystem), typeof(StandaloneInputModule));
            ApplySoundSetting();
            ShowHome();
        }

        private void Update()
        {
            if (musicSource != null)
                musicSource.volume = musicVolume * (guide != null && guide.activeSelf ? 1f / 3f : 1f);
            if (phase == Phase.Boat) BoatUpdate();
            if (timerActive && !GameplayPaused && !animating)
            {
                timerLeft -= Time.unscaledDeltaTime;
                if (phase == Phase.Boss) BossTick();
                if (timerLeft <= 0)
                {
                    timerLeft = 0;
                    timerActive = false;
                    UpdateTimerUI();
                    if (phase == Phase.Learning) LearningTimeout();
                    else if (phase == Phase.Boss) BossTimeout();
                }
                UpdateTimerUI();
            }
            if (phase == Phase.Boss || phase == Phase.BossIntro) BossIdle();
        }

        private void OnApplicationPause(bool pausing)
        {
            if (!pausing) return;
            SaveSettings();
            if (pauseOverlay != null) OpenPause();
        }

        private void OnDestroy()
        {
            SaveSettings();
            if (musicSource != null) musicSource.Stop();
            if (effectSource != null) effectSource.Stop();
            foreach (var clip in new[] { forestMusic, bossMusic, boatMusic, correctClip, retryClip, completeClip, failureClip, xpClip, levelUpClip, unlockClip, attackClip, bossHurtClip, playerHurtClip, splashClip, pickupClip, tearClip, roarClip })
                if (clip != null) Destroy(clip);
        }

        // ================================================================ HUD

        private void BuildHud(Transform canvas)
        {
            hud = Panel("Gameplay HUD", canvas, Color.clear, Vector2.zero, Vector2.one);
            hud.gameObject.AddComponent<ScreenSafeArea>();
            breadcrumb = Label("ĐẢO TRI THỨC", hud, 20, new Vector2(.04f, .89f), new Vector2(.72f, .96f));
            stageTitle = Label("", hud, 40, new Vector2(.04f, .79f), new Vector2(.77f, .9f), true);
            guideButton = MakeButton("Hướng dẫn", hud, new Vector2(.8f, .88f), new Vector2(.96f, .96f), OpenHelp);
            soundButton = MakeButton("Âm thanh: Bật", hud, new Vector2(.78f, .78f), new Vector2(.97f, .86f), ToggleSound);
            progressLabel = Label("", hud, 22, new Vector2(.03f, .68f), new Vector2(.19f, .77f));
            progressRect = progressLabel.rectTransform;
            pauseButton = MakeButton("Tạm dừng", hud, new Vector2(.04f, .58f), new Vector2(.18f, .66f), OpenPause);
            pauseRect = (RectTransform)pauseButton.transform;
            questionPanel = Panel("Question Panel", hud, new Color32(248, 239, 211, 255), new Vector2(.2f, .58f), new Vector2(.8f, .74f), Shapes.Rounded);
            questionPanel.gameObject.AddComponent<Shadow>().effectDistance = new Vector2(0, -5);
            questionLabel = Label("", questionPanel, 32, new Vector2(.03f, .05f), new Vector2(.97f, .95f), true);
            questionLabel.color = DarkGreen;
            questionLabel.alignment = TextAnchor.MiddleCenter;
            mistakesLabel = Label("", hud, 22, new Vector2(.2f, .52f), new Vector2(.8f, .575f));
            mistakesLabel.alignment = TextAnchor.MiddleCenter;
            mistakesRect = mistakesLabel.rectTransform;
            timerTrack = Panel("Timer Track", hud, new Color32(18, 48, 44, 200), new Vector2(.3f, .745f), new Vector2(.7f, .78f), Shapes.Rounded);
            timerFill = Panel("Timer Fill", timerTrack, new Color32(243, 202, 105, 255), Vector2.zero, Vector2.one, Shapes.Rounded);
            timerLabel = Label("", timerTrack, 18, new Vector2(0, -.1f), new Vector2(1, 1.1f), true);
            timerLabel.alignment = TextAnchor.MiddleCenter;
            timerLabel.gameObject.AddComponent<Outline>().effectColor = new Color(0, 0, 0, .6f);
            timerTrack.gameObject.SetActive(false);

            for (int i = 0; i < answerButtons.Length; i++)
            {
                var slot = Panel("Answer " + (i + 1), hud, AnswerIdle, Vector2.zero, Vector2.one, Shapes.Rounded);
                slot.gameObject.AddComponent<Shadow>().effectDistance = new Vector2(0, -5);
                var image = slot.GetComponent<Image>();
                image.raycastTarget = true;
                answerRects[i] = slot;
                answerLabels[i] = Label("", slot, 30, new Vector2(.04f, .06f), new Vector2(.96f, .94f), true);
                answerLabels[i].color = new Color32(46, 70, 58, 255);
                answerLabels[i].alignment = TextAnchor.MiddleCenter;
                answerButtons[i] = slot.gameObject.AddComponent<Button>();
                answerButtons[i].targetGraphic = image;
                int choice = i;
                answerButtons[i].onClick.AddListener(() => ChooseAnswer(choice));
            }
            LayoutAnswers(3);
            status = Label("", hud, 21, new Vector2(.04f, .025f), new Vector2(.96f, .11f));
            status.alignment = TextAnchor.MiddleCenter;
            statusRect = status.rectTransform;

            heartsRoot = Panel("Hearts", hud, Color.clear, new Vector2(.03f, .68f), new Vector2(.19f, .76f));
            for (int i = 0; i < hearts.Length; i++)
            {
                float x = i * .17f;
                hearts[i] = Panel("Heart " + (i + 1), heartsRoot, new Color32(232, 78, 92, 255), new Vector2(x, .1f), new Vector2(x + .16f, .9f), Shapes.Heart).GetComponent<Image>();
                hearts[i].preserveAspect = true;
            }
            heartsRoot.gameObject.SetActive(false);

            bossPanel = Panel("Boss Panel", hud, Color.clear, new Vector2(.81f, .62f), new Vector2(.97f, .77f));
            bossNameLabel = Label("", bossPanel, 22, new Vector2(0, .5f), new Vector2(1, 1), true);
            bossNameLabel.alignment = TextAnchor.MiddleCenter;
            foreach (var readable in new[] { progressLabel, mistakesLabel, status, bossNameLabel })
                readable.gameObject.AddComponent<Outline>().effectColor = new Color(0, .1f, .05f, .55f);
            var hpTrack = Panel("Boss HP Track", bossPanel, new Color32(18, 48, 44, 220), new Vector2(0, .08f), new Vector2(1, .45f), Shapes.Rounded);
            bossHpFill = Panel("Boss HP Fill", hpTrack, new Color32(226, 92, 76, 255), Vector2.zero, Vector2.one, Shapes.Rounded);
            bossHpLabel = Label("", hpTrack, 18, Vector2.zero, Vector2.one, true);
            bossHpLabel.alignment = TextAnchor.MiddleCenter;
            bossPanel.gameObject.SetActive(false);

            bubbleLayer = Panel("Feedback Layer", hud, Color.clear, Vector2.zero, Vector2.one);
        }

        private void LayoutAnswers(int count)
        {
            visibleAnswers = Mathf.Clamp(count, 2, 4);
            const float left = .14f, right = .86f, gap = .02f;
            float width = (right - left - gap * (visibleAnswers - 1)) / visibleAnswers;
            for (int i = 0; i < answerRects.Length; i++)
            {
                bool show = i < visibleAnswers;
                answerRects[i].gameObject.SetActive(show);
                float x = left + i * (width + gap);
                answerAnchorMin[i] = new Vector2(x, .12f);
                answerAnchorMax[i] = new Vector2(x + width, .23f);
                SetAnchors(answerRects[i], answerAnchorMin[i], answerAnchorMax[i]);
                answerRects[i].anchoredPosition = Vector2.zero;
            }
        }

        // Normal layout for stages 1–5, side columns for the boat river.
        private void LayoutHud(bool boatMode)
        {
            if (boatMode)
            {
                SetAnchors(questionPanel, new Vector2(.72f, .5f), new Vector2(.97f, .74f));
                SetAnchors(statusRect, new Vector2(.72f, .16f), new Vector2(.97f, .48f));
                SetAnchors(progressRect, new Vector2(.03f, .56f), new Vector2(.28f, .66f));
                SetAnchors(heartsRoot, new Vector2(.03f, .68f), new Vector2(.25f, .76f));
                SetAnchors(pauseRect, new Vector2(.04f, .44f), new Vector2(.2f, .52f));
                SetAnchors(mistakesRect, new Vector2(.03f, .2f), new Vector2(.28f, .42f));
                // Keep the title and breadcrumb on the left bank, away from the river.
                SetAnchors(stageTitle.rectTransform, new Vector2(.03f, .77f), new Vector2(.28f, .88f));
                SetAnchors(breadcrumb.rectTransform, new Vector2(.03f, .885f), new Vector2(.28f, .975f));
                stageTitle.fontSize = 30;
                breadcrumb.fontSize = 15;
                stageTitle.horizontalOverflow = breadcrumb.horizontalOverflow = HorizontalWrapMode.Wrap;
                status.alignment = TextAnchor.UpperCenter;
                mistakesLabel.alignment = TextAnchor.UpperLeft;
                foreach (var rect in answerRects) rect.gameObject.SetActive(false);
            }
            else
            {
                SetAnchors(questionPanel, new Vector2(.2f, .58f), new Vector2(.8f, .74f));
                SetAnchors(statusRect, new Vector2(.04f, .025f), new Vector2(.96f, .11f));
                SetAnchors(progressRect, new Vector2(.03f, .68f), new Vector2(.19f, .77f));
                SetAnchors(heartsRoot, new Vector2(.03f, .68f), new Vector2(.19f, .76f));
                SetAnchors(pauseRect, new Vector2(.04f, .58f), new Vector2(.18f, .66f));
                SetAnchors(mistakesRect, new Vector2(.2f, .52f), new Vector2(.8f, .575f));
                SetAnchors(stageTitle.rectTransform, new Vector2(.04f, .79f), new Vector2(.77f, .9f));
                SetAnchors(breadcrumb.rectTransform, new Vector2(.04f, .89f), new Vector2(.72f, .96f));
                stageTitle.fontSize = 40;
                breadcrumb.fontSize = 20;
                status.alignment = TextAnchor.MiddleCenter;
                mistakesLabel.alignment = TextAnchor.MiddleCenter;
            }
        }

        private void SetHearts(int currentHearts, int maxHearts)
        {
            heartsRoot.gameObject.SetActive(true);
            for (int i = 0; i < hearts.Length; i++)
            {
                hearts[i].gameObject.SetActive(i < maxHearts);
                hearts[i].color = i < currentHearts ? new Color32(232, 78, 92, 255) : new Color32(90, 110, 100, 160);
            }
        }

        private void StartTimer(float seconds)
        {
            timerTotal = timerLeft = Mathf.Max(1, seconds);
            timerActive = true;
            timerTrack.gameObject.SetActive(true);
            UpdateTimerUI();
        }

        private void StopTimer(bool hide)
        {
            timerActive = false;
            if (hide) timerTrack.gameObject.SetActive(false);
        }

        private void UpdateTimerUI()
        {
            float fraction = timerTotal > 0 ? Mathf.Clamp01(timerLeft / timerTotal) : 0;
            timerFill.anchorMax = new Vector2(fraction, 1);
            timerFill.GetComponent<Image>().color = fraction < .3f ? new Color32(236, 108, 84, 255) : new Color32(243, 202, 105, 255);
            timerLabel.text = "Còn " + Mathf.CeilToInt(timerLeft) + " giây";
        }

        // Shows the current question on the answer buttons (option i always lives on button i).
        private void ShowQuestionText(string prefix)
        {
            questionLabel.text = prefix + current.Prompt;
            LayoutAnswers(current.Options.Length);
            for (int i = 0; i < visibleAnswers; i++)
            {
                answerLabels[i].text = current.Options[i];
                answerButtons[i].interactable = true;
                answerRects[i].GetComponent<Image>().color = AnswerIdle;
            }
        }

        private void MarkAnswer(int choice, bool right)
        {
            answerLabels[choice].text = current.Options[choice] + (right ? " — Đúng" : " — Sai");
            answerRects[choice].GetComponent<Image>().color = right ? AnswerRight : AnswerWrong;
        }

        private void SetAnswersInteractable(bool on)
        {
            for (int i = 0; i < answerButtons.Length; i++) answerButtons[i].interactable = on;
        }

        private void ChooseAnswer(int choice)
        {
            if (choice >= visibleAnswers || current == null) return;
            if (phase == Phase.Learning) LearningAnswer(choice);
            else if (phase == Phase.Boss) BossAnswer(choice);
        }

        // ================================================================ guide

        private void BuildGuide(Transform canvas)
        {
            guide = Overlay("Guide Overlay", canvas, out var safe).gameObject;
            var card = Panel("Guide Card", safe, Cream, new Vector2(.17f, .1f), new Vector2(.83f, .9f), Shapes.Rounded);
            guideTitle = Label("", card, 38, new Vector2(.06f, .8f), new Vector2(.94f, .95f), true);
            guideTitle.color = DarkGreen;
            guideTitle.alignment = TextAnchor.MiddleCenter;
            guideText = Label("", card, 25, new Vector2(.07f, .25f), new Vector2(.93f, .8f));
            guideText.color = BodyText;
            guideText.alignment = TextAnchor.MiddleCenter;
            guidePrimary = MakeButton("Bắt đầu chơi", card, new Vector2(.25f, .06f), new Vector2(.75f, .21f), () => GuideButton(true));
            guideSecondary = MakeButton("", card, new Vector2(.52f, .06f), new Vector2(.94f, .21f), () => GuideButton(false));
            guide.SetActive(false);
        }

        private void ShowGuide(string title, string text, string primary, Action primaryAction, string secondary = null, Action secondaryAction = null)
        {
            guideTitle.text = title;
            guideText.text = text;
            guidePrimaryAction = primaryAction;
            guideSecondaryAction = secondaryAction;
            SetButtonText(guidePrimary, primary);
            bool two = !string.IsNullOrEmpty(secondary);
            guideSecondary.gameObject.SetActive(two);
            SetAnchors((RectTransform)guidePrimary.transform, two ? new Vector2(.06f, .06f) : new Vector2(.25f, .06f), two ? new Vector2(.48f, .21f) : new Vector2(.75f, .21f));
            if (two) SetButtonText(guideSecondary, secondary);
            guide.SetActive(true);
            ClearSelection();
        }

        private void GuideButton(bool primary)
        {
            var action = primary ? guidePrimaryAction : guideSecondaryAction;
            guide.SetActive(false);
            ClearSelection();
            action?.Invoke();
        }

        // "Hướng dẫn" during play: re-show the rules, pausing the round until it is closed.
        private void OpenHelp()
        {
            if (paused || home.activeSelf || resultOverlay.activeSelf || guide.activeSelf) return;
            string title, text;
            if (phase == Phase.Boss) { title = "Boss: " + bosses[activeStage].bossName; text = BossInstructions(activeStage); }
            else if (phase == Phase.Boat) { title = stages[BoatStage].title; text = BoatInstructions(); }
            else { title = stages[activeStage].title; text = LearningInstructions(activeStage); }
            ShowGuide(title, text, "Tiếp tục", null);
        }

        // ================================================================ home

        private void BuildHome(Transform canvas)
        {
            var root = Panel("Main Menu", canvas, new Color32(24, 65, 61, 255), Vector2.zero, Vector2.one);
            root.GetComponent<Image>().raycastTarget = true;
            home = root.gameObject;
            homeInteraction = home.AddComponent<CanvasGroup>();
            for (int i = 0; i < 9; i++)
            {
                float x = i / 8f;
                Panel("Menu Canopy", root, new Color32(31, 80, 66, 255), new Vector2(x - .07f, .86f), new Vector2(x + .07f, 1.08f), Shapes.Circle);
            }
            var safe = Panel("Home Safe Area", root, Color.clear, Vector2.zero, Vector2.one);
            safe.gameObject.AddComponent<ScreenSafeArea>();
            Label("ĐẢO TRI THỨC", safe, 52, new Vector2(.05f, .83f), new Vector2(.72f, .96f), true).color = new Color32(255, 236, 170, 255);
            MakeButton("Cài đặt", safe, new Vector2(.79f, .85f), new Vector2(.95f, .94f), () =>
            {
                settingsOverlay.SetActive(true);
                homeInteraction.interactable = homeInteraction.blocksRaycasts = false;
                ClearSelection();
            });
            homeProgress = Label("", safe, 21, new Vector2(.05f, .755f), new Vector2(.95f, .825f));
            var xpTrack = Panel("XP Track", safe, new Color32(49, 92, 78, 255), new Vector2(.05f, .735f), new Vector2(.95f, .752f), Shapes.Rounded);
            xpFill = Panel("XP Fill", xpTrack, new Color32(243, 202, 105, 255), Vector2.zero, Vector2.one, Shapes.Rounded);
            for (int i = 0; i < StageCount; i++)
            {
                int col = i % 3, row = i / 3;
                float x = .05f + col * .305f, y = row == 0 ? .47f : .21f;
                var card = Panel("Stage Card " + (i + 1), safe, new Color32(248, 239, 211, 255), new Vector2(x, y), new Vector2(x + .29f, y + .245f), Shapes.Rounded);
                card.gameObject.AddComponent<Shadow>().effectDistance = new Vector2(0, -5);
                var badge = Panel("Badge", card, StageColor(i), new Vector2(.04f, .62f), new Vector2(.17f, .94f), Shapes.Circle);
                badge.GetComponent<Image>().preserveAspect = true;
                var number = Label((i + 1).ToString(), badge, 26, Vector2.zero, Vector2.one, true);
                number.alignment = TextAnchor.MiddleCenter;
                var title = Label(stages[i].title, card, 23, new Vector2(.2f, .66f), new Vector2(.97f, .94f), true);
                title.color = DarkGreen;
                var description = Label(StageActivities[i], card, 18, new Vector2(.2f, .46f), new Vector2(.97f, .66f));
                description.color = BodyText;
                for (int s = 0; s < 3; s++)
                {
                    float sx = .05f + s * .1f;
                    stageStars[i, s] = Panel("Star", card, StarOff, new Vector2(sx, .3f), new Vector2(sx + .09f, .5f), Shapes.Star).GetComponent<Image>();
                    stageStars[i, s].preserveAspect = true;
                }
                int stage = i;
                stageButtons[i] = MakeButton("Chơi", card, new Vector2(.37f, .07f), new Vector2(.96f, .36f), () => SelectStage(stage));
            }
            homeSound = MakeButton("", safe, new Vector2(.05f, .085f), new Vector2(.33f, .18f), ToggleSound);
            MakeButton("Cách chơi", safe, new Vector2(.36f, .085f), new Vector2(.64f, .18f), () =>
                homeNotice.text = "Trả lời đúng để vượt thử thách, rồi đánh boss bằng câu hỏi khó hơn. Thắng boss mới mở màn tiếp theo. Màn 6: kéo ngang để lái thuyền và nhặt đáp án đúng.");
            MakeButton("Thành tích", safe, new Vector2(.67f, .085f), new Vector2(.95f, .18f), () =>
            {
                var best = ReadBestStars();
                var text = "Sao tốt nhất —";
                for (int i = 0; i < StageCount; i++) text += " M" + (i + 1) + ": " + best[i] + "/3";
                homeNotice.text = text + " • Mỗi màn thắng lần đầu: +100 XP.";
            });
            homeNotice = Label("", safe, 19, new Vector2(.05f, .005f), new Vector2(.95f, .08f));
        }

        private static Color32 StageColor(int stage)
        {
            switch (stage)
            {
                case 0: return new Color32(178, 123, 71, 255);
                case 1: return new Color32(76, 145, 82, 255);
                case 2: return new Color32(122, 160, 62, 255);
                case 3: return new Color32(196, 92, 60, 255);
                case 4: return new Color32(112, 96, 168, 255);
                default: return new Color32(57, 140, 180, 255);
            }
        }

        private void ShowHome()
        {
            ClearAnswerBubble();
            StopAllCoroutines();
            phase = Phase.Home;
            paused = started = animating = false;
            StopTimer(true);
            pauseOverlay.SetActive(false);
            musicSource.Stop();
            effectSource.Stop();
            guide.SetActive(false);
            resultOverlay.SetActive(false);
            home.SetActive(true);
            var best = ReadBestStars();
            int completed = 0, totalStars = 0;
            for (int i = 0; i < StageCount; i++)
            {
                totalStars += best[i];
                if (best[i] > 0) completed++;
                for (int s = 0; s < 3; s++) stageStars[i, s].color = s < best[i] ? (Color)Gold : (Color)StarOff;
                bool unlocked = ProgressRules.IsUnlocked(best, i, StageCount);
                stageButtons[i].interactable = unlocked;
                string label = !unlocked ? "Khóa • Thắng màn " + i
                    : best[i] > 0 ? "Chơi lại"
                    : i != BoatStage && Checkpoint(i) > 0 ? "Tiếp tục: Boss"
                    : "Chơi ngay";
                SetButtonText(stageButtons[i], label);
            }
            int totalXp = ProgressRules.TotalXp(best);
            homeProgress.text = "Cấp " + ProgressRules.Level(totalXp) + " • " + totalXp + " XP (" + totalXp % ProgressRules.XpPerLevel + "/" + ProgressRules.XpPerLevel + " tới cấp sau) • " + completed + "/" + StageCount + " màn • " + totalStars + "/" + StageCount * 3 + " sao";
            xpFill.anchorMax = new Vector2((totalXp % ProgressRules.XpPerLevel) / (float)ProgressRules.XpPerLevel, 1);
            xpFill.gameObject.SetActive(totalXp % ProgressRules.XpPerLevel > 0);
            homeNotice.text = ProgressRules.AllCleared(best)
                ? "Em đã hoàn thành cả 6 màn! Chơi lại để giành thêm sao nhé."
                : "Chọn một màn để bắt đầu. Thành tích được lưu trên thiết bị này.";
            ClearSelection();
        }

        // ================================================================ progress storage

        private int BestStars(int stage) => Mathf.Clamp(PlayerPrefs.GetInt(ProgressPrefix + "Stars" + stage, 0), 0, 3);

        private int[] ReadBestStars()
        {
            var values = new int[StageCount];
            for (int i = 0; i < StageCount; i++) values[i] = BestStars(i);
            return values;
        }

        // Boss checkpoint: stored as first-try count + 1 (0 = learning phase not yet passed).
        private int Checkpoint(int stage) => PlayerPrefs.GetInt(ProgressPrefix + "Checkpoint" + stage, 0);

        private void SaveCheckpoint(int stage, int learningFirstTry)
        {
            PlayerPrefs.SetInt(ProgressPrefix + "Checkpoint" + stage, learningFirstTry + 1);
            PlayerPrefs.Save();
        }

        // Saves a win once per round and prepares the reward announcements.
        private void RecordWin(int stars)
        {
            if (resultRecorded) return;
            var best = ReadBestStars();
            bool nextWasOpen = ProgressRules.IsUnlocked(best, activeStage + 1, StageCount);
            bool wasAllCleared = ProgressRules.AllCleared(best);
            int previousLevel = ProgressRules.Level(ProgressRules.TotalXp(best));
            awardedXp = ProgressRules.RecordStars(best, activeStage, stars);
            gainedLevel = ProgressRules.Level(ProgressRules.TotalXp(best)) > previousLevel;
            openedNextStage = !nextWasOpen && ProgressRules.IsUnlocked(best, activeStage + 1, StageCount);
            finishedGame = !wasAllCleared && ProgressRules.AllCleared(best);
            PlayerPrefs.SetInt(ProgressPrefix + "Stars" + activeStage, best[activeStage]);
            PlayerPrefs.Save();
            resultRecorded = true;
        }

        private void ResetRoundRewards()
        {
            resultRecorded = gainedLevel = openedNextStage = finishedGame = rewardFeedbackStarted = false;
            awardedXp = 0;
        }

        // ================================================================ result

        private void BuildResultPanel(Transform canvas)
        {
            resultOverlay = Overlay("Result Overlay", canvas, out var safe).gameObject;
            var card = Panel("Result Card", safe, Cream, new Vector2(.17f, .1f), new Vector2(.83f, .9f), Shapes.Rounded);
            resultTitle = Label("", card, 38, new Vector2(.06f, .8f), new Vector2(.94f, .95f), true);
            resultTitle.color = DarkGreen;
            resultTitle.alignment = TextAnchor.MiddleCenter;
            for (int i = 0; i < resultStars.Length; i++)
            {
                float x = .3f + i * .14f;
                resultStars[i] = Panel("Result Star", card, StarOff, new Vector2(x, .6f), new Vector2(x + .12f, .8f), Shapes.Star).GetComponent<Image>();
                resultStars[i].preserveAspect = true;
            }
            resultSummary = Label("", card, 24, new Vector2(.07f, .4f), new Vector2(.93f, .6f));
            resultSummary.color = BodyText;
            resultSummary.alignment = TextAnchor.MiddleCenter;
            resultMessage = Label("", card, 22, new Vector2(.07f, .24f), new Vector2(.93f, .4f), true);
            resultMessage.color = new Color32(150, 92, 20, 255);
            resultMessage.alignment = TextAnchor.MiddleCenter;
            resultPrimary = MakeButton("Chơi lại", card, new Vector2(.04f, .06f), new Vector2(.34f, .2f), () => ResultButton(true));
            resultSecondary = MakeButton("", card, new Vector2(.36f, .06f), new Vector2(.64f, .2f), () => ResultButton(false));
            resultHome = MakeButton("Về trang chính", card, new Vector2(.66f, .06f), new Vector2(.96f, .2f), ShowHome);
            resultOverlay.SetActive(false);
        }

        private void ShowResultPanel(string title, int stars, string summary, string message, string primary, Action primaryAction, string secondary = null, Action secondaryAction = null)
        {
            ClearAnswerBubble();
            StopTimer(false);
            phase = Phase.Result;
            resultTitle.text = title;
            resultSummary.text = summary;
            resultMessage.text = message;
            for (int i = 0; i < resultStars.Length; i++) resultStars[i].color = i < stars ? (Color)Gold : (Color)StarOff;
            resultPrimaryAction = primaryAction;
            resultSecondaryAction = secondaryAction;
            SetButtonText(resultPrimary, primary);
            bool two = !string.IsNullOrEmpty(secondary);
            resultSecondary.gameObject.SetActive(two);
            if (two) SetButtonText(resultSecondary, secondary);
            SetAnchors((RectTransform)resultPrimary.transform, new Vector2(.04f, .06f), two ? new Vector2(.34f, .2f) : new Vector2(.48f, .2f));
            SetAnchors((RectTransform)resultHome.transform, two ? new Vector2(.66f, .06f) : new Vector2(.52f, .06f), new Vector2(.96f, .2f));
            resultOverlay.SetActive(true);
            ClearSelection();
            if (stars > 0 && !rewardFeedbackStarted)
            {
                rewardFeedbackStarted = true;
                StartCoroutine(RewardFeedback());
            }
        }

        private void ResultButton(bool primary)
        {
            var action = primary ? resultPrimaryAction : resultSecondaryAction;
            StopAllCoroutines();
            effectSource.Stop();
            resultOverlay.SetActive(false);
            action?.Invoke();
        }

        // Victory melody first, then XP → level → unlock → game complete, never overlapping.
        private IEnumerator RewardFeedback()
        {
            while (effectSource.isPlaying) yield return null;
            int level = ProgressRules.Level(ProgressRules.TotalXp(ReadBestStars()));
            if (awardedXp > 0) yield return RewardNotice("Nhận +" + awardedXp + " XP cho lần đầu hoàn thành!", xpClip);
            if (gainedLevel) yield return RewardNotice("Lên cấp " + level + "! Em tiến bộ rồi!", levelUpClip);
            if (openedNextStage) yield return RewardNotice("Đã mở màn " + (activeStage + 2) + " — " + stages[activeStage + 1].title, unlockClip);
            if (finishedGame) yield return RewardNotice("Chúc mừng! Em đã hoàn thành cả Đảo Tri Thức!", levelUpClip);
            if (finishedGame) resultMessage.text = "Em đã chinh phục cả 6 màn! Chơi lại để giành đủ sao nhé.";
            else if (openedNextStage) resultMessage.text = "Màn " + (activeStage + 2) + " đã mở. Về trang chính để chọn chơi nhé!";
            else if (gainedLevel) resultMessage.text = "Đã lên cấp " + level + "! Thành tích đã được lưu.";
        }

        private IEnumerator RewardNotice(string message, AudioClip clip)
        {
            resultMessage.text = message;
            if (!reduceMotion) StartCoroutine(Pop(resultMessage.rectTransform, .35f));
            effectSource.PlayOneShot(clip);
            yield return new WaitForSecondsRealtime(Mathf.Max(1.2f, clip.length + .15f));
            while (effectSource.isPlaying) yield return null;
        }

        // ================================================================ settings & pause

        private void BuildSettings(Transform canvas)
        {
            settingsOverlay = Overlay("Settings Overlay", canvas, out var safe).gameObject;
            var card = Panel("Settings Card", safe, Cream, new Vector2(.17f, .08f), new Vector2(.83f, .92f), Shapes.Rounded);
            var title = Label("Cài đặt", card, 36, new Vector2(.07f, .85f), new Vector2(.93f, .97f), true);
            title.color = DarkGreen;
            title.alignment = TextAnchor.MiddleCenter;
            VolumeSlider("Nhạc nền", card, .65f, musicVolume, v => musicVolume = v);
            VolumeSlider("Hiệu ứng âm thanh", card, .43f, effectsVolume, v => effectsVolume = v);
            previewMusicButton = MakeButton("Nghe thử nhạc", card, new Vector2(.07f, .28f), new Vector2(.48f, .38f), () =>
            {
                if (musicSource.isPlaying) musicSource.Stop(); else { musicSource.clip = forestMusic; musicSource.Play(); }
                SetButtonText(previewMusicButton, musicSource.isPlaying ? "Dừng nghe thử" : "Nghe thử nhạc");
            });
            MakeButton("Thử âm báo", card, new Vector2(.52f, .28f), new Vector2(.93f, .38f), () => { effectSource.Stop(); effectSource.PlayOneShot(correctClip); });
            motionButton = MakeButton("", card, new Vector2(.07f, .15f), new Vector2(.66f, .25f), () =>
            {
                reduceMotion = !reduceMotion;
                UpdateMotionLabel();
                SaveSettings();
            });
            UpdateMotionLabel();
            MakeButton("Xong", card, new Vector2(.7f, .15f), new Vector2(.93f, .25f), CloseSettings);
            var note = Label("Nút Âm thanh: Tắt sẽ tắt cả nhạc và âm báo, kể cả nghe thử.", card, 18, new Vector2(.07f, .02f), new Vector2(.93f, .12f));
            note.color = BodyText;
            settingsOverlay.SetActive(false);
        }

        private void VolumeSlider(string title, Transform parent, float y, float value, Action<float> changed)
        {
            var label = Label(title + ": " + Mathf.RoundToInt(value * 100) + "%", parent, 25, new Vector2(.07f, y + .07f), new Vector2(.93f, y + .17f));
            label.color = BodyText;
            var rect = Panel(title + " Slider", parent, new Color32(199, 208, 185, 255), new Vector2(.09f, y), new Vector2(.91f, y + .065f), Shapes.Rounded);
            rect.GetComponent<Image>().raycastTarget = true;
            var fillArea = Panel("Fill Area", rect, Color.clear, Vector2.zero, Vector2.one);
            var fill = Panel("Fill", fillArea, new Color32(87, 150, 108, 255), Vector2.zero, Vector2.one, Shapes.Rounded);
            var handleArea = Panel("Handle Area", rect, Color.clear, Vector2.zero, Vector2.one);
            var handle = Panel("Handle", handleArea, DarkGreen, Vector2.zero, Vector2.one, Shapes.Circle);
            handle.sizeDelta = new Vector2(34, 18);
            var slider = rect.gameObject.AddComponent<Slider>();
            slider.fillRect = fill;
            slider.handleRect = handle;
            slider.targetGraphic = handle.GetComponent<Image>();
            slider.minValue = 0;
            slider.maxValue = 1;
            slider.SetValueWithoutNotify(value);
            slider.onValueChanged.AddListener(v =>
            {
                changed(v);
                label.text = title + ": " + Mathf.RoundToInt(v * 100) + "%";
                ApplySoundSetting();
            });
        }

        private void UpdateMotionLabel() => SetButtonText(motionButton, reduceMotion ? "Giảm chuyển động: Bật" : "Giảm chuyển động: Tắt");

        private void SaveSettings()
        {
            PlayerPrefs.SetFloat(SavePrefix + "MusicVolume", musicVolume);
            PlayerPrefs.SetFloat(SavePrefix + "EffectsVolume", effectsVolume);
            PlayerPrefs.SetInt(SavePrefix + "ReduceMotion", reduceMotion ? 1 : 0);
            PlayerPrefs.Save();
        }

        private void CloseSettings()
        {
            SaveSettings();
            musicSource.Stop();
            effectSource.Stop();
            SetButtonText(previewMusicButton, "Nghe thử nhạc");
            settingsOverlay.SetActive(false);
            homeInteraction.interactable = homeInteraction.blocksRaycasts = true;
            ClearSelection();
        }

        private void BuildPause(Transform canvas)
        {
            pauseOverlay = Overlay("Pause Overlay", canvas, out var safe).gameObject;
            var card = Panel("Pause Card", safe, Cream, new Vector2(.23f, .22f), new Vector2(.77f, .78f), Shapes.Rounded);
            var title = Label("Đang tạm dừng", card, 36, new Vector2(.07f, .73f), new Vector2(.93f, .93f), true);
            title.color = DarkGreen;
            title.alignment = TextAnchor.MiddleCenter;
            var note = Label("Tiếp tục để chơi tiếp từ chỗ đang dừng.\nVề trang chính sẽ hủy lượt đang chơi;\nsao, XP và điểm lưu boss vẫn được giữ.", card, 23, new Vector2(.07f, .39f), new Vector2(.93f, .73f));
            note.color = BodyText;
            note.alignment = TextAnchor.MiddleCenter;
            MakeButton("Tiếp tục", card, new Vector2(.08f, .12f), new Vector2(.46f, .32f), ResumeGame);
            MakeButton("Về trang chính", card, new Vector2(.5f, .12f), new Vector2(.92f, .32f), ShowHome);
            pauseOverlay.SetActive(false);
        }

        private void OpenPause()
        {
            if (paused || !started || home.activeSelf || resultOverlay.activeSelf || guide.activeSelf) return;
            if (phase != Phase.Learning && phase != Phase.Boss && phase != Phase.Boat) return;
            paused = true;
            musicSource.Pause();
            effectSource.Pause();
            pauseOverlay.SetActive(true);
            ClearSelection();
        }

        private void ResumeGame()
        {
            if (!paused) return;
            paused = false;
            pauseOverlay.SetActive(false);
            musicSource.UnPause();
            effectSource.UnPause();
            ClearSelection();
        }

        // ================================================================ audio

        private void SetupAudio()
        {
            if (FindAnyObjectByType<AudioListener>() == null) Camera.main.gameObject.AddComponent<AudioListener>();
            musicSource = gameObject.AddComponent<AudioSource>();
            effectSource = gameObject.AddComponent<AudioSource>();
            musicSource.playOnAwake = effectSource.playOnAwake = false;
            musicSource.spatialBlend = effectSource.spatialBlend = 0;
            musicSource.loop = true;
            forestMusic = MakeMelody("Forest melody", new float[] { 261.63f, 329.63f, 392, 329.63f, 293.66f, 349.23f, 440, 349.23f, 261.63f, 329.63f, 392, 523.25f, 392, 329.63f, 293.66f, 0 }, .45f);
            bossMusic = MakeMelody("Boss melody", new float[] { 220, 261.63f, 329.63f, 261.63f, 246.94f, 293.66f, 349.23f, 293.66f, 220, 261.63f, 329.63f, 392, 349.23f, 329.63f, 293.66f, 246.94f }, .26f);
            boatMusic = MakeMelody("River melody", new float[] { 392, 440, 523.25f, 440, 392, 329.63f, 293.66f, 329.63f, 392, 440, 523.25f, 587.33f, 523.25f, 440, 392, 0 }, .3f);
            correctClip = MakeMelody("Correct", new float[] { 523.25f, 659.25f, 783.99f }, .12f);
            retryClip = MakeMelody("Try again", new float[] { 349.23f, 293.66f }, .16f);
            completeClip = MakeMelody("Stage completed", new float[] { 523.25f, 659.25f, 783.99f, 659.25f, 783.99f, 1046.5f }, .21f);
            failureClip = MakeMelody("Stage failed", new float[] { 392, 329.63f, 293.66f, 196 }, .25f);
            xpClip = MakeMelody("XP earned", new float[] { 659.25f, 783.99f, 987.77f }, .13f);
            levelUpClip = MakeMelody("Level up", new float[] { 523.25f, 659.25f, 783.99f, 1046.5f, 1318.5f }, .18f);
            unlockClip = MakeMelody("Stage unlocked", new float[] { 392, 523.25f, 783.99f, 1046.5f }, .16f);
            attackClip = MakeMelody("Knowledge star", new float[] { 880, 1174.66f, 1567.98f }, .07f);
            bossHurtClip = MakeMelody("Boss hurt", new float[] { 330, 247 }, .1f, true);
            playerHurtClip = MakeMelody("Explorer hurt", new float[] { 294, 220, 175 }, .1f, true);
            splashClip = MakeMelody("Splash", new float[] { 180, 140 }, .09f, true);
            pickupClip = MakeMelody("Pickup", new float[] { 784, 1046.5f }, .08f);
            tearClip = MakeMelody("Web tear", new float[] { 660, 520 }, .05f, true);
            roarClip = MakeMelody("Boss appears", new float[] { 147, 175, 220, 175 }, .17f, true);
            musicSource.clip = forestMusic;
        }

        // Small original synthesized melodies: no downloaded audio assets needed.
        private AudioClip MakeMelody(string clipName, float[] notes, float beat, bool buzzy = false)
        {
            const int sampleRate = 22050;
            int noteSamples = Mathf.RoundToInt(sampleRate * beat);
            var samples = new float[noteSamples * notes.Length];
            for (int note = 0; note < notes.Length; note++)
                for (int i = 0; i < noteSamples; i++)
                {
                    float time = i / (float)sampleRate;
                    float envelope = Mathf.Min(1, time / .015f) * Mathf.Clamp01((beat - time) / .08f);
                    float phaseValue = 2 * Mathf.PI * notes[note] * time;
                    float wave = buzzy
                        ? .55f * Mathf.Sign(Mathf.Sin(phaseValue)) * .5f + .35f * Mathf.Sin(phaseValue)
                        : .75f * Mathf.Sin(phaseValue) + .15f * Mathf.Sin(phaseValue * 2);
                    samples[note * noteSamples + i] = wave * envelope;
                }
            var clip = AudioClip.Create(clipName, samples.Length, 1, sampleRate, false);
            clip.SetData(samples, 0);
            return clip;
        }

        private void PlayMusic(AudioClip clip)
        {
            if (musicSource.clip == clip && musicSource.isPlaying) return;
            musicSource.Stop();
            musicSource.clip = clip;
            musicSource.Play();
        }

        private void Sfx(AudioClip clip)
        {
            if (clip != null) effectSource.PlayOneShot(clip);
        }

        private void ToggleSound()
        {
            muted = !muted;
            PlayerPrefs.SetInt(SavePrefix + "Muted", muted ? 1 : 0);
            PlayerPrefs.Save();
            ApplySoundSetting();
        }

        private void ApplySoundSetting()
        {
            musicSource.mute = effectSource.mute = muted;
            effectSource.volume = effectsVolume;
            string text = muted ? "Âm thanh: Tắt" : "Âm thanh: Bật";
            if (soundButton != null) SetButtonText(soundButton, text);
            if (homeSound != null) SetButtonText(homeSound, text);
        }

        // ================================================================ shared effects

        // Waits the given time but stands still while paused or while the guide is open.
        private IEnumerator Wait(float seconds)
        {
            for (float t = 0; t < seconds;)
            {
                if (!GameplayPaused) t += Time.unscaledDeltaTime;
                yield return null;
            }
        }

        private IEnumerator Tween(float seconds, Action<float> step)
        {
            for (float t = 0; t < seconds;)
            {
                if (!GameplayPaused)
                {
                    t += Time.unscaledDeltaTime;
                    step(Mathf.Clamp01(t / seconds));
                }
                yield return null;
            }
            step(1);
            while (GameplayPaused) yield return null;
        }

        private IEnumerator Pop(RectTransform target, float seconds)
        {
            yield return Tween(seconds, p => target.localScale = Vector3.one * (1 + .18f * Mathf.Sin(p * Mathf.PI)));
            target.localScale = Vector3.one;
        }

        private IEnumerator Shake(RectTransform target, float seconds, float strength)
        {
            if (reduceMotion) yield break;
            Vector2 origin = target.anchoredPosition;
            yield return Tween(seconds, p => target.anchoredPosition = origin + new Vector2(Mathf.Sin(p * 60) * strength * (1 - p), 0));
            target.anchoredPosition = origin;
        }

        private IEnumerator Flash(Image image, Color flash, float seconds)
        {
            if (image == null) yield break;
            Color original = image.color;
            yield return Tween(seconds, p => image.color = Color.Lerp(flash, original, p));
            image.color = original;
        }

        // Small burst of coloured dots (leaves, sparks, splashes). Skipped with reduced motion.
        private void Burst(RectTransform anchor, Color color, int count, Sprite sprite = null)
        {
            if (reduceMotion || anchor == null) return;
            Vector2 center = WorldPoint(anchor);
            for (int i = 0; i < count; i++)
            {
                var dot = Panel("Particle", fxLayer != null ? fxLayer : worldRoot, color, new Vector2(.5f, .5f), new Vector2(.5f, .5f), sprite ? sprite : Shapes.Circle);
                dot.sizeDelta = Vector2.one * UnityEngine.Random.Range(10f, 20f);
                dot.anchoredPosition = center;
                float angle = UnityEngine.Random.Range(0, Mathf.PI * 2), speed = UnityEngine.Random.Range(90f, 210f);
                dot.gameObject.AddComponent<FxMotion>().Init(new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * speed, -160, .6f, 200);
            }
        }

        // Floating text such as "-1" above a character.
        private void FloatText(RectTransform anchor, string text, Color color)
        {
            var label = Label(text, fxLayer != null ? fxLayer : worldRoot, 34, new Vector2(.5f, .5f), new Vector2(.5f, .5f), true);
            label.rectTransform.sizeDelta = new Vector2(220, 60);
            label.rectTransform.anchoredPosition = WorldPoint(anchor) + new Vector2(0, 60);
            label.alignment = TextAnchor.MiddleCenter;
            label.color = color;
            label.gameObject.AddComponent<Outline>().effectColor = new Color(0, 0, 0, .5f);
            label.gameObject.AddComponent<FxMotion>().Init(new Vector2(0, reduceMotion ? 0 : 55), 0, 1f, 0, .5f);
        }

        // Centre of a rect expressed in the coordinates of the fx layer (centre-anchored).
        private Vector2 WorldPoint(RectTransform rect)
        {
            var parent = fxLayer != null ? fxLayer : worldRoot;
            Vector3 world = rect.TransformPoint(rect.rect.center);
            return parent.InverseTransformPoint(world);
        }

        // Moves a projectile between two characters along an arc.
        private IEnumerator Projectile(RectTransform from, RectTransform to, Color color, Sprite sprite, Vector2 size, float seconds, float arc, float spin)
        {
            var parent = fxLayer != null ? fxLayer : worldRoot;
            var shot = Panel("Projectile", parent, color, new Vector2(.5f, .5f), new Vector2(.5f, .5f), sprite);
            shot.sizeDelta = size;
            Vector2 a = WorldPoint(from), b = WorldPoint(to);
            if (reduceMotion) { shot.anchoredPosition = b; yield return Wait(seconds * .5f); }
            else yield return Tween(seconds, p =>
            {
                shot.anchoredPosition = Vector2.Lerp(a, b, p) + new Vector2(0, Mathf.Sin(p * Mathf.PI) * arc);
                shot.localRotation = Quaternion.Euler(0, 0, spin * p);
            });
            Destroy(shot.gameObject);
        }

        private void ShowAnswerBubble(int choice, bool isCorrect)
        {
            ClearAnswerBubble();
            var source = answerRects[choice];
            Vector3 position = bubbleLayer.InverseTransformPoint(source.TransformPoint(new Vector3(source.rect.center.x, source.rect.yMax + 12, 0)));
            var rect = Panel("Answer Feedback Bubble", bubbleLayer, isCorrect ? new Color32(219, 249, 204, 255) : new Color32(255, 226, 191, 255), new Vector2(.5f, .5f), new Vector2(.5f, .5f), Shapes.Rounded);
            rect.pivot = new Vector2(.5f, 0);
            rect.sizeDelta = new Vector2(230, 58);
            rect.anchoredPosition = position;
            var text = Label(isCorrect ? "Đúng rồi!" : "Thử lại nhé!", rect, 26, new Vector2(.05f, .08f), new Vector2(.95f, .92f), true);
            text.color = new Color32(35, 62, 48, 255);
            text.alignment = TextAnchor.MiddleCenter;
            var group = rect.gameObject.AddComponent<CanvasGroup>();
            group.blocksRaycasts = group.interactable = false;
            activeBubble = rect.gameObject;
            bubbleRoutine = StartCoroutine(AnimateAnswerBubble(rect, group));
        }

        private IEnumerator AnimateAnswerBubble(RectTransform rect, CanvasGroup group)
        {
            Vector2 origin = rect.anchoredPosition;
            const float duration = .75f;
            for (float elapsed = 0; elapsed < duration;)
            {
                if (!GameplayPaused)
                {
                    elapsed += Time.unscaledDeltaTime;
                    float progress = Mathf.Clamp01(elapsed / duration);
                    rect.anchoredPosition = origin + Vector2.up * (reduceMotion ? 0 : 64 * progress);
                    group.alpha = 1 - Mathf.Clamp01((progress - .45f) / .55f);
                }
                yield return null;
            }
            Destroy(rect.gameObject);
            activeBubble = null;
            bubbleRoutine = null;
        }

        private void ClearAnswerBubble()
        {
            if (bubbleRoutine != null) StopCoroutine(bubbleRoutine);
            if (activeBubble != null) { activeBubble.SetActive(false); Destroy(activeBubble); }
            bubbleRoutine = null;
            activeBubble = null;
        }

        private IEnumerator ShakeAnswer(int choice)
        {
            var target = answerRects[choice];
            if (!reduceMotion)
                yield return Tween(.35f, t => target.anchoredPosition = new Vector2(Mathf.Sin(t * .35f * 55) * 7 * (1 - t), 0));
            else yield return Wait(.35f);
            target.anchoredPosition = Vector2.zero;
        }

        // ================================================================ UI helpers

        private static void ClearSelection() => EventSystem.current?.SetSelectedGameObject(null);

        private static void SetAnchors(RectTransform rect, Vector2 min, Vector2 max)
        {
            rect.anchorMin = min;
            rect.anchorMax = max;
            rect.offsetMin = rect.offsetMax = Vector2.zero;
        }

        private static void SetButtonText(Button button, string text) => button.GetComponentInChildren<Text>().text = text;

        private RectTransform Overlay(string name, Transform canvas, out RectTransform safe)
        {
            var overlay = Panel(name, canvas, new Color(0, .06f, .05f, .82f), Vector2.zero, Vector2.one);
            overlay.GetComponent<Image>().raycastTarget = true;
            safe = Panel(name + " Safe Area", overlay, Color.clear, Vector2.zero, Vector2.one);
            safe.gameObject.AddComponent<ScreenSafeArea>();
            return overlay;
        }

        private RectTransform Panel(string name, Transform parent, Color color, Vector2 min, Vector2 max, Sprite sprite = null)
        {
            var obj = new GameObject(name, typeof(RectTransform), typeof(Image));
            obj.transform.SetParent(parent, false);
            var rect = (RectTransform)obj.transform;
            rect.anchorMin = min;
            rect.anchorMax = max;
            rect.offsetMin = rect.offsetMax = Vector2.zero;
            var image = obj.GetComponent<Image>();
            image.color = color;
            image.raycastTarget = false;
            if (sprite != null)
            {
                image.sprite = sprite;
                image.type = sprite.border.sqrMagnitude > 0 ? Image.Type.Sliced : Image.Type.Simple;
            }
            return rect;
        }

        // A centred shape of fixed size inside a parent (size in canvas units, position in parent units).
        private RectTransform Part(string name, Transform parent, Color color, Sprite sprite, Vector2 position, Vector2 size, float rotation = 0)
        {
            var rect = Panel(name, parent, color, new Vector2(.5f, .5f), new Vector2(.5f, .5f), sprite);
            rect.sizeDelta = size;
            rect.anchoredPosition = position;
            rect.localRotation = Quaternion.Euler(0, 0, rotation);
            return rect;
        }

        private Text Label(string value, Transform parent, int size, Vector2 min, Vector2 max, bool bold = false)
        {
            var obj = new GameObject("Text", typeof(RectTransform), typeof(Text));
            obj.transform.SetParent(parent, false);
            var rect = (RectTransform)obj.transform;
            rect.anchorMin = min;
            rect.anchorMax = max;
            rect.offsetMin = rect.offsetMax = Vector2.zero;
            var text = obj.GetComponent<Text>();
            text.font = bold ? boldFont : font;
            text.text = value;
            text.fontSize = size;
            text.color = LightText;
            text.alignment = TextAnchor.MiddleLeft;
            text.resizeTextForBestFit = true;
            text.resizeTextMinSize = 14;
            text.resizeTextMaxSize = size;
            text.raycastTarget = false;
            return text;
        }

        private Button MakeButton(string title, Transform parent, Vector2 min, Vector2 max, UnityEngine.Events.UnityAction action)
        {
            var rect = Panel(title, parent, ButtonGreen, min, max, Shapes.Rounded);
            rect.gameObject.AddComponent<Shadow>().effectDistance = new Vector2(0, -4);
            var image = rect.GetComponent<Image>();
            image.raycastTarget = true;
            var button = rect.gameObject.AddComponent<Button>();
            button.targetGraphic = image;
            var colors = button.colors;
            colors.disabledColor = new Color(.62f, .7f, .64f, .75f);
            colors.pressedColor = new Color(.8f, .9f, .82f, 1);
            button.colors = colors;
            button.onClick.AddListener(action);
            Label(title, rect, 26, new Vector2(.04f, .06f), new Vector2(.96f, .94f), true).alignment = TextAnchor.MiddleCenter;
            return button;
        }
    }

    // Self-contained cosmetic motion (particles, floating text): moves, fades and destroys itself,
    // so stopping the game's coroutines never leaves effects frozen on screen.
    public sealed class FxMotion : MonoBehaviour
    {
        private Vector2 start, velocity;
        private float gravity, duration, spin, fadeFrom, elapsed;
        private Graphic graphic;
        private Color color;

        public void Init(Vector2 velocity, float gravity, float duration, float spin, float fadeFrom = 0)
        {
            var rect = (RectTransform)transform;
            start = rect.anchoredPosition;
            this.velocity = velocity;
            this.gravity = gravity;
            this.duration = Mathf.Max(.05f, duration);
            this.spin = spin;
            this.fadeFrom = fadeFrom;
            graphic = GetComponent<Graphic>();
            color = graphic != null ? graphic.color : Color.white;
        }

        private void Update()
        {
            elapsed += Time.unscaledDeltaTime;
            float p = Mathf.Clamp01(elapsed / duration);
            var rect = (RectTransform)transform;
            rect.anchoredPosition = start + velocity * p + new Vector2(0, gravity * p * p);
            rect.localRotation = Quaternion.Euler(0, 0, spin * p);
            if (graphic != null)
            {
                var c = color;
                c.a = color.a * (1 - Mathf.Clamp01((p - fadeFrom) / Mathf.Max(.01f, 1 - fadeFrom)));
                graphic.color = c;
            }
            if (p >= 1) Destroy(gameObject);
        }
    }

    public sealed class ScreenSafeArea : MonoBehaviour
    {
        private Rect previous;
        private Vector2Int dimensions;

        private void Update()
        {
            var area = Screen.safeArea;
            var current = new Vector2Int(Screen.width, Screen.height);
            if (area == previous && dimensions == current) return;
            previous = area;
            dimensions = current;
            var rect = (RectTransform)transform;
            rect.anchorMin = new Vector2(area.xMin / Screen.width, area.yMin / Screen.height);
            rect.anchorMax = new Vector2(area.xMax / Screen.width, area.yMax / Screen.height);
        }
    }
}
