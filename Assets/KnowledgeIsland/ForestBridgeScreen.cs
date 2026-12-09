using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace KnowledgeIsland
{
    // Entry point of the island game (Assets/Scenes/ForestBridge.unity). Builds the whole UI at runtime
    // with the Jungle GUI art (UiKit). Split into partial files:
    //   ForestBridgeScreen.cs         core: HUD, guide, result, pause, saving, audio, shared effects
    //   ForestBridgeScreen.Menus.cs   home, level select, settings, profile & cloud sync, achievements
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
        // Raised when default tuning changes in a way old saved scenes must pick up (2 = countdown on stages 1, 2, 4, 5).
        [SerializeField, HideInInspector] private int tuningVersion;   // 0 in scenes saved before versioning
        private const int TuningVersion = 2;
        [Header("Màn 6: chèo thuyền")]
        [SerializeField] private BoatTuning boat = new BoatTuning();

        private const int StageCount = ProgressRules.StageCount;
        private const int BoatStage = 5;
        private const string SavePrefix = "KnowledgeIsland.Bridge.";   // settings (kept from earlier builds)
        public const string MuseumScene = "Museum";

        private static readonly string[] StageActivities =
        {
            "Xây cầu • Boss: Cá sấu", "Phá bụi rậm • Boss: Nhện", "Đu dây • Boss: Tinh tinh",
            "Chặn bầy kiến • Boss: Kiến chúa", "Đuổi bầy chim • Boss: Kền kền mẹ", "Chèo thuyền • Không có boss"
        };

        private enum Phase { Home, Learning, BossIntro, Boss, Boat, Result }

        // ------------------------------------------------------------ colours
        private static readonly Color32 Cream = new Color32(251, 244, 222, 255);
        private static readonly Color32 DarkGreen = UiKit.Title;
        private static readonly Color32 BodyText = UiKit.Ink;
        private static readonly Color32 LightText = new Color32(255, 250, 232, 255);
        private static readonly Color32 AnswerIdle = new Color32(255, 255, 255, 255);
        private static readonly Color32 AnswerRight = new Color32(168, 236, 140, 255);
        private static readonly Color32 AnswerWrong = new Color32(255, 178, 140, 255);
        private static readonly Color32 Gold = new Color32(255, 204, 64, 255);
        private static readonly Color32 StarOff = new Color32(190, 194, 180, 255);

        // ------------------------------------------------------------ UI references
        private Font font, boldFont;
        private RectTransform canvasRect, worldRoot, hud, fxLayer, bubbleLayer;
        private Text breadcrumb, stageTitle, progressLabel, mistakesLabel, questionLabel, status;
        private Button soundButton, pauseButton, guideButton;
        private RectTransform questionPanel, statusRect, progressRect, mistakesRect, pauseRect, titlePlate;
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

        private GameObject pauseOverlay;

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
        private bool resultRecorded, gainedLevel, openedNextStage, finishedGame, rewardFeedbackStarted, unlockedCreature, newBestScore;
        private int awardedXp, roundScore;
        private GameObject activeBubble;
        private Coroutine bubbleRoutine;

        private bool GameplayPaused => paused || (guide != null && guide.activeSelf);

        // ------------------------------------------------------------ audio
        private AudioSource musicSource, effectSource;
        private AudioClip forestMusic, bossMusic, boatMusic;
        private AudioClip correctClip, retryClip, completeClip, failureClip, xpClip, levelUpClip, unlockClip;
        private AudioClip attackClip, bossHurtClip, playerHurtClip, splashClip, pickupClip, tearClip, roarClip, warnClip, whooshClip;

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
            if (tuningVersion < TuningVersion)
            {
                // every learning stage now has a countdown (the time clock item was removed from the shop)
                for (int i = 0; i < StageCount; i++)
                    if (stages[i].secondsPerQuestion <= 0) stages[i].secondsPerQuestion = defaultStages[i].secondsPerQuestion;
                tuningVersion = TuningVersion;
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
            font = UiKit.Font;
            boldFont = UiKit.Bold;
            muted = PlayerPrefs.GetInt(SavePrefix + "Muted", 0) == 1;
            musicVolume = Mathf.Clamp01(PlayerPrefs.GetFloat(SavePrefix + "MusicVolume", .12f));
            effectsVolume = Mathf.Clamp01(PlayerPrefs.GetFloat(SavePrefix + "EffectsVolume", .35f));
            reduceMotion = PlayerPrefs.GetInt(SavePrefix + "ReduceMotion", 0) == 1;
            UiMotion.Reduced = reduceMotion;
            UiMotion.Frozen = false;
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
            BuildLevelSelect(canvasRect);
            BuildSettings(canvasRect);
            BuildCloudPanel(canvasRect);
            BuildProfile(canvasRect);
            BuildAchievements(canvasRect);
            BuildPause(canvasRect);
            BuildShopSystems();
            if (FindAnyObjectByType<EventSystem>() == null)
                new GameObject("EventSystem", typeof(EventSystem), typeof(StandaloneInputModule));
            ApplySoundSetting();
            CloudSync.Instance.StatusChanged += UpdateCloudChip;
            SaveData.Changed += OnSaveChanged;
            ShowHome();
            LoadingScreen.ShowOnce(canvasRect);   // start-up screen with the game logo (once per launch)
        }

        private void Update()
        {
            UiMotion.Frozen = GameplayPaused;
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
            if (Input.GetKeyDown(KeyCode.Escape)) BackButton();
        }

        // Android back button / Escape: close the top panel, pause the round, or go home.
        private void BackButton()
        {
            if (shop != null && shop.IsOpen) { shop.Back(); return; }
            if (ShopIntroOpen) { CloseShopIntro(false); return; }
            if (restoreOverlay.activeSelf) { CloseOverlay(restoreOverlay); return; }
            if (cloudOverlay.activeSelf) { CloseCloudPanel(); return; }
            if (profileOverlay.activeSelf) { CloseOverlay(profileOverlay); return; }
            if (achievementsOverlay.activeSelf) { CloseOverlay(achievementsOverlay); return; }
            if (settingsOverlay.activeSelf) { CloseSettings(); return; }
            if (levelSelect.activeSelf) { CloseOverlay(levelSelect); return; }
            if (pauseOverlay.activeSelf) { ResumeGame(); return; }
            if (phase == Phase.Learning || phase == Phase.Boss || phase == Phase.Boat) { OpenPause(); return; }
            if (resultOverlay.activeSelf || guide.activeSelf) ShowHome();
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
            if (CloudSync.HasInstance) CloudSync.Instance.StatusChanged -= UpdateCloudChip;
            SaveData.Changed -= OnSaveChanged;
            UnhookShopSystems();
            if (musicSource != null) musicSource.Stop();
            if (effectSource != null) effectSource.Stop();
            foreach (var clip in new[] { forestMusic, bossMusic, boatMusic, correctClip, retryClip, completeClip, failureClip, xpClip, levelUpClip, unlockClip, attackClip, bossHurtClip, playerHurtClip, splashClip, pickupClip, tearClip, roarClip, warnClip, whooshClip })
                if (clip != null) Destroy(clip);
        }

        // ================================================================ HUD

        private void BuildHud(Transform canvas)
        {
            hud = Panel("Gameplay HUD", canvas, Color.clear, Vector2.zero, Vector2.one);
            hud.gameObject.AddComponent<ScreenSafeArea>();
            titlePlate = UiKit.Panel("Title Plate", hud, new Color(1, 1, 1, .92f), new Vector2(.025f, .785f), new Vector2(.62f, .968f), Jungle.Get("plate_brown"), 1.4f);
            breadcrumb = Label("ĐẢO TRI THỨC", hud, 18, new Vector2(.045f, .893f), new Vector2(.6f, .955f));
            stageTitle = Label("", hud, 38, new Vector2(.045f, .795f), new Vector2(.6f, .895f), true);
            guideButton = UiKit.IconButton("icon_faq", hud, new Vector2(.745f, .85f), new Vector2(.81f, .97f), OpenHelp);
            soundButton = UiKit.IconButton("icon_sound", hud, new Vector2(.825f, .85f), new Vector2(.89f, .97f), ToggleSound);
            pauseButton = UiKit.IconButton("icon_pause", hud, new Vector2(.905f, .85f), new Vector2(.97f, .97f), OpenPause);
            pauseRect = (RectTransform)pauseButton.transform;
            progressLabel = Label("", hud, 22, new Vector2(.03f, .68f), new Vector2(.19f, .77f), true);
            progressRect = progressLabel.rectTransform;
            questionPanel = Panel("Question Panel", hud, Color.white, new Vector2(.2f, .57f), new Vector2(.8f, .75f), Jungle.Get("paper"));
            questionPanel.GetComponent<Image>().pixelsPerUnitMultiplier = 3.2f;
            questionLabel = Label("", questionPanel, 34, new Vector2(.05f, .1f), new Vector2(.95f, .9f), true);
            questionLabel.color = UiKit.Ink;
            questionLabel.alignment = TextAnchor.MiddleCenter;
            mistakesLabel = Label("", hud, 22, new Vector2(.2f, .515f), new Vector2(.8f, .57f), true);
            mistakesLabel.alignment = TextAnchor.MiddleCenter;
            mistakesRect = mistakesLabel.rectTransform;
            timerTrack = UiKit.Bar("Timer Track", hud, new Vector2(.33f, .748f), new Vector2(.72f, .79f), "bar_yellow", out timerFill);
            UiKit.Picture("Clock", "clock", timerTrack, new Vector2(-.09f, -.55f), new Vector2(.02f, 1.55f));
            timerLabel = Label("", timerTrack, 18, new Vector2(0, -.15f), new Vector2(1, 1.15f), true);
            timerLabel.alignment = TextAnchor.MiddleCenter;
            UiKit.AddOutline(timerLabel, new Color(0, 0, 0, .7f), 1.5f);
            timerTrack.gameObject.SetActive(false);

            for (int i = 0; i < answerButtons.Length; i++)
            {
                var slot = Panel("Answer " + (i + 1), hud, AnswerIdle, Vector2.zero, Vector2.one, Jungle.Get("tile"));
                var image = slot.GetComponent<Image>();
                image.pixelsPerUnitMultiplier = 3.4f;
                image.raycastTarget = true;
                answerRects[i] = slot;
                answerLabels[i] = Label("", slot, 32, new Vector2(.05f, .1f), new Vector2(.95f, .92f), true);
                answerLabels[i].color = UiKit.Ink;
                answerLabels[i].alignment = TextAnchor.MiddleCenter;
                answerButtons[i] = slot.gameObject.AddComponent<Button>();
                answerButtons[i].targetGraphic = image;
                var colors = answerButtons[i].colors;
                colors.disabledColor = new Color(.92f, .92f, .92f, 1);
                colors.pressedColor = new Color(.85f, .85f, .85f, 1);
                answerButtons[i].colors = colors;
                int choice = i;
                answerButtons[i].onClick.AddListener(() => ChooseAnswer(choice));
                slot.gameObject.AddComponent<ButtonFeedback>();
            }
            LayoutAnswers(3);
            statusRect = UiKit.Panel("Status Plate", hud, new Color(1, 1, 1, .85f), new Vector2(.04f, .02f), new Vector2(.96f, .108f), Jungle.Get("plate_brown"), 1.4f);
            status = Label("", statusRect, 21, new Vector2(.03f, .08f), new Vector2(.97f, .92f));
            status.alignment = TextAnchor.MiddleCenter;

            heartsRoot = Panel("Hearts", hud, Color.clear, new Vector2(.03f, .68f), new Vector2(.19f, .76f));
            for (int i = 0; i < hearts.Length; i++)
            {
                float x = i * .17f;
                hearts[i] = Panel("Heart " + (i + 1), heartsRoot, Color.white, new Vector2(x, .05f), new Vector2(x + .16f, .95f), Jungle.Get("heart")).GetComponent<Image>();
                hearts[i].preserveAspect = true;
            }
            heartsRoot.gameObject.SetActive(false);

            bossPanel = Panel("Boss Panel", hud, Color.clear, new Vector2(.79f, .62f), new Vector2(.975f, .8f));
            bossNameLabel = Label("", bossPanel, 22, new Vector2(0, .5f), new Vector2(1, 1), true);
            bossNameLabel.alignment = TextAnchor.MiddleCenter;
            foreach (var readable in new[] { progressLabel, mistakesLabel, bossNameLabel })
                UiKit.AddOutline(readable, new Color(0, .1f, .02f, .8f), 1.8f);
            var hpTrack = UiKit.Bar("Boss HP Track", bossPanel, new Vector2(0, .1f), new Vector2(1, .45f), "bar_red", out bossHpFill);
            bossHpLabel = Label("", hpTrack, 18, new Vector2(0, -.2f), new Vector2(1, 1.2f), true);
            bossHpLabel.alignment = TextAnchor.MiddleCenter;
            UiKit.AddOutline(bossHpLabel, new Color(0, 0, 0, .7f), 1.5f);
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
                answerAnchorMin[i] = new Vector2(x, .125f);
                answerAnchorMax[i] = new Vector2(x + width, .245f);
                SetAnchors(answerRects[i], answerAnchorMin[i], answerAnchorMax[i]);
                answerRects[i].anchoredPosition = Vector2.zero;
            }
        }

        // Normal layout for stages 1–5, side columns for the boat river.
        private void LayoutHud(bool boatMode)
        {
            if (boatMode)
            {
                SetAnchors(questionPanel, new Vector2(.72f, .5f), new Vector2(.975f, .76f));
                SetAnchors(statusRect, new Vector2(.72f, .14f), new Vector2(.975f, .48f));
                SetAnchors(progressRect, new Vector2(.03f, .56f), new Vector2(.28f, .66f));
                SetAnchors(heartsRoot, new Vector2(.03f, .68f), new Vector2(.25f, .76f));
                SetAnchors(mistakesRect, new Vector2(.03f, .2f), new Vector2(.28f, .44f));
                // Keep the title and breadcrumb on the left bank, away from the river.
                SetAnchors(titlePlate, new Vector2(.02f, .77f), new Vector2(.285f, .975f));
                SetAnchors(stageTitle.rectTransform, new Vector2(.035f, .78f), new Vector2(.275f, .88f));
                SetAnchors(breadcrumb.rectTransform, new Vector2(.035f, .885f), new Vector2(.275f, .965f));
                stageTitle.fontSize = 28;
                breadcrumb.fontSize = 14;
                stageTitle.horizontalOverflow = breadcrumb.horizontalOverflow = HorizontalWrapMode.Wrap;
                status.alignment = TextAnchor.UpperCenter;
                mistakesLabel.alignment = TextAnchor.UpperLeft;
                foreach (var rect in answerRects) rect.gameObject.SetActive(false);
            }
            else
            {
                SetAnchors(questionPanel, new Vector2(.2f, .57f), new Vector2(.8f, .75f));
                SetAnchors(statusRect, new Vector2(.04f, .02f), new Vector2(.96f, .108f));
                SetAnchors(progressRect, new Vector2(.03f, .68f), new Vector2(.19f, .77f));
                SetAnchors(heartsRoot, new Vector2(.03f, .68f), new Vector2(.19f, .76f));
                SetAnchors(mistakesRect, new Vector2(.2f, .515f), new Vector2(.8f, .57f));
                SetAnchors(titlePlate, new Vector2(.025f, .785f), new Vector2(.62f, .968f));
                SetAnchors(stageTitle.rectTransform, new Vector2(.045f, .795f), new Vector2(.6f, .895f));
                SetAnchors(breadcrumb.rectTransform, new Vector2(.045f, .893f), new Vector2(.6f, .955f));
                stageTitle.fontSize = 38;
                breadcrumb.fontSize = 18;
                status.alignment = TextAnchor.MiddleCenter;
                mistakesLabel.alignment = TextAnchor.MiddleCenter;
            }
            LayoutShopHud(boatMode);
        }

        private void SetHearts(int currentHearts, int maxHearts)
        {
            heartsRoot.gameObject.SetActive(true);
            for (int i = 0; i < hearts.Length; i++)
            {
                bool wasFull = hearts[i].sprite == Jungle.Get("heart");
                hearts[i].gameObject.SetActive(i < maxHearts);
                hearts[i].sprite = Jungle.Get(i < currentHearts ? "heart" : "heart_gray");
                if (wasFull && i >= currentHearts && i < maxHearts && hearts[i].gameObject.activeInHierarchy && !reduceMotion)
                    StartCoroutine(Pop(hearts[i].rectTransform, .3f));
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
            UiKit.SetBar(timerFill, fraction);
            timerFill.GetComponent<Image>().sprite = Jungle.Get(fraction < .3f ? "bar_red" : "bar_yellow");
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
            if (!reduceMotion) StartCoroutine(Pop(questionPanel, .25f));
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
            var safe = UiKit.Overlay("Guide Overlay", canvas);
            guide = safe.parent.gameObject;
            var paper = UiKit.Card("Guide Card", safe, new Vector2(.15f, .05f), new Vector2(.85f, .93f), "", out guideTitle);
            guideText = Label("", paper, 24, new Vector2(.07f, .25f), new Vector2(.93f, .9f));
            guideText.color = BodyText;
            guideText.alignment = TextAnchor.MiddleCenter;
            guidePrimary = UiKit.TextButton("Bắt đầu chơi", paper, new Vector2(.25f, .05f), new Vector2(.75f, .21f), () => GuideButton(true));
            guideSecondary = UiKit.TextButton("", paper, new Vector2(.52f, .05f), new Vector2(.94f, .21f), () => GuideButton(false), ButtonStyle.Orange);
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
            SetAnchors((RectTransform)guidePrimary.transform, two ? new Vector2(.06f, .05f) : new Vector2(.25f, .05f), two ? new Vector2(.48f, .21f) : new Vector2(.75f, .21f));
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

        // ================================================================ progress storage

        private int[] ReadBestStars() => SaveData.BestStars();
        private int Checkpoint(int stage) => SaveData.Checkpoint(stage);
        private void SaveCheckpoint(int stage, int learningFirstTry) => SaveData.SaveCheckpoint(stage, learningFirstTry + 1);

        // Score of a won round: 100 per first-try answer, 50 per heart/life left, 100 per star.
        private static int ScoreFor(int firstTry, int heartsLeft, int stars) => firstTry * 100 + heartsLeft * 50 + stars * 100;

        // Saves a win once per round and prepares the reward announcements.
        private void RecordWin(int stars, int score)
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
            roundScore = score;
            newBestScore = SaveData.RecordScore(activeStage, score);
            SaveData.SetStars(activeStage, best[activeStage]);
            // Beating a boss opens its creature in the 3D museum.
            unlockedCreature = activeStage < SaveData.CreatureIds.Length && SaveData.UnlockCreature(activeStage);
            SaveData.AddBadge("stage_" + (activeStage + 1));
            if (stars >= 3) SaveData.AddBadge("three_stars_" + (activeStage + 1));
            if (ProgressRules.AllCleared(best)) SaveData.AddBadge("island_complete");
            GrantStageGold(stars);   // completion gold (+ lucky charm) and first-time rewards, once per round
            resultRecorded = true;
        }

        private void ResetRoundRewards()
        {
            resultRecorded = gainedLevel = openedNextStage = finishedGame = rewardFeedbackStarted = unlockedCreature = newBestScore = false;
            awardedXp = roundScore = 0;
        }

        // After a win: the next stage exists and is open, so the result panel can offer it.
        private bool HasNextStage => activeStage + 1 < StageCount && ProgressRules.IsUnlocked(ReadBestStars(), activeStage + 1, StageCount);

        private void GoToNextStage()
        {
            if (HasNextStage) SelectStage(activeStage + 1);
            else ShowHome();
        }

        // Result panel of a won round: "Màn tiếp theo" first when there is one, then "Chơi lại".
        private void ShowWinPanel(string title, int stars, string summary, string message, Action replay)
        {
            if (HasNextStage) ShowResultPanel(title, stars, summary, message, "Màn tiếp theo", GoToNextStage, "Chơi lại", replay);
            else ShowResultPanel(title, stars, summary, message, "Chơi lại", replay);
        }

        private string ScoreLine() => "Điểm: " + roundScore + (newBestScore ? " • Kỷ lục mới!" : " • Cao nhất: " + SaveData.BestScore(activeStage));

        // ================================================================ result

        private void BuildResultPanel(Transform canvas)
        {
            var safe = UiKit.Overlay("Result Overlay", canvas);
            resultOverlay = safe.parent.gameObject;
            var paper = UiKit.Card("Result Card", safe, new Vector2(.14f, .04f), new Vector2(.86f, .93f), "", out resultTitle);
            for (int i = 0; i < resultStars.Length; i++)
            {
                float x = .32f + i * .125f;
                float lift = i == 1 ? .04f : 0;
                resultStars[i] = UiKit.Picture("Result Star", "star_gray", paper, new Vector2(x, .66f + lift), new Vector2(x + .11f, .88f + lift));
            }
            resultSummary = Label("", paper, 23, new Vector2(.07f, .4f), new Vector2(.93f, .66f));
            resultSummary.color = BodyText;
            resultSummary.alignment = TextAnchor.MiddleCenter;
            resultMessage = Label("", paper, 22, new Vector2(.07f, .24f), new Vector2(.93f, .4f), true);
            resultMessage.color = new Color32(160, 82, 14, 255);
            resultMessage.alignment = TextAnchor.MiddleCenter;
            resultPrimary = UiKit.TextButton("Chơi lại", paper, new Vector2(.03f, .05f), new Vector2(.34f, .2f), () => ResultButton(true), ButtonStyle.Green, 24);
            resultSecondary = UiKit.TextButton("", paper, new Vector2(.35f, .05f), new Vector2(.65f, .2f), () => ResultButton(false), ButtonStyle.Orange, 24);
            resultHome = UiKit.TextButton("Về trang chính", paper, new Vector2(.66f, .05f), new Vector2(.97f, .2f), ShowHome, ButtonStyle.Blue, 24);
            resultOverlay.SetActive(false);
        }

        private void ShowResultPanel(string title, int stars, string summary, string message, string primary, Action primaryAction, string secondary = null, Action secondaryAction = null)
        {
            ClearAnswerBubble();
            StopTimer(false);
            phase = Phase.Result;
            if (quickBar != null) quickBar.Show(false);
            HideHintBook();
            resultTitle.text = title;
            resultSummary.text = summary;
            resultMessage.text = message;
            for (int i = 0; i < resultStars.Length; i++) resultStars[i].sprite = Jungle.Get(i < stars ? "star" : "star_gray");
            resultPrimaryAction = primaryAction;
            resultSecondaryAction = secondaryAction;
            SetButtonText(resultPrimary, primary);
            bool two = !string.IsNullOrEmpty(secondary);
            resultSecondary.gameObject.SetActive(two);
            if (two) SetButtonText(resultSecondary, secondary);
            SetAnchors((RectTransform)resultPrimary.transform, new Vector2(.03f, .05f), two ? new Vector2(.34f, .2f) : new Vector2(.48f, .2f));
            SetAnchors((RectTransform)resultHome.transform, two ? new Vector2(.66f, .05f) : new Vector2(.52f, .05f), new Vector2(.97f, .2f));
            resultOverlay.SetActive(true);
            ClearSelection();
            if (stars > 0 && !reduceMotion) StartCoroutine(StarsAppear(stars));
            if (stars > 0 && !rewardFeedbackStarted)
            {
                rewardFeedbackStarted = true;
                StartCoroutine(RewardFeedback());
            }
        }

        // Earned stars pop in one after another.
        private IEnumerator StarsAppear(int stars)
        {
            for (int i = 0; i < stars; i++) resultStars[i].rectTransform.localScale = Vector3.zero;
            for (int i = 0; i < stars; i++)
            {
                yield return new WaitForSecondsRealtime(.18f);
                var rect = resultStars[i].rectTransform;
                for (float t = 0; t < .3f; t += Time.unscaledDeltaTime)
                {
                    float p = t / .3f;
                    rect.localScale = Vector3.one * (p < .7f ? Mathf.Lerp(0, 1.25f, p / .7f) : Mathf.Lerp(1.25f, 1, (p - .7f) / .3f));
                    yield return null;
                }
                rect.localScale = Vector3.one;
                Burst(rect, Gold, 6, Jungle.Get("star"), true);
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

        // Victory melody first, then XP → level → unlock → creature → game complete, never overlapping.
        private IEnumerator RewardFeedback()
        {
            while (effectSource.isPlaying) yield return null;
            int level = ProgressRules.Level(ProgressRules.TotalXp(ReadBestStars()));
            if (awardedXp > 0) yield return RewardNotice("Nhận +" + awardedXp + " XP cho lần đầu hoàn thành!", xpClip);
            if (stageReward.charmBonus > 0) yield return RewardNotice("Bùa may mắn: vàng hoàn thành ×2 (+" + stageReward.charmBonus + " vàng)!", ShopAudio.Charm);
            if (stageReward.firstClear > 0) yield return RewardNotice("Thưởng lần đầu hoàn thành màn: +" + stageReward.firstClear + " vàng!", ShopAudio.Buy);
            if (stageReward.finalBoss > 0) yield return RewardNotice("Đánh bại Boss cuối lần đầu: +" + stageReward.finalBoss + " vàng! Trang phục Chiến binh rồng đã mở khóa!", levelUpClip);
            if (gainedLevel) yield return RewardNotice("Lên cấp " + level + "! Em tiến bộ rồi!", levelUpClip);
            if (openedNextStage) yield return RewardNotice("Đã mở màn " + (activeStage + 2) + " — " + stages[activeStage + 1].title, unlockClip);
            if (unlockedCreature) yield return RewardNotice("Bảo tàng 3D: đã mở khóa " + bosses[activeStage].bossName + "!", unlockClip);
            if (finishedGame) yield return RewardNotice("Chúc mừng! Em đã hoàn thành cả Đảo Tri Thức!", levelUpClip);
            if (finishedGame) resultMessage.text = "Em đã chinh phục cả 6 màn! Chơi lại để giành đủ sao nhé.";
            else if (unlockedCreature) resultMessage.text = "Ghé Bảo tàng 3D để xem " + bosses[activeStage].bossName + " nhé!";
            else if (openedNextStage) resultMessage.text = "Màn " + (activeStage + 2) + " đã mở. Bấm \"Màn tiếp theo\" để chơi tiếp nhé!";
            else if (gainedLevel) resultMessage.text = "Đã lên cấp " + level + "! Thành tích đã được lưu.";
            MaybeShowShopIntro();
        }

        private IEnumerator RewardNotice(string message, AudioClip clip)
        {
            resultMessage.text = message;
            if (!reduceMotion) StartCoroutine(Pop(resultMessage.rectTransform, .35f));
            effectSource.PlayOneShot(clip);
            yield return new WaitForSecondsRealtime(Mathf.Max(1.2f, clip.length + .15f));
            while (effectSource.isPlaying) yield return null;
        }

        // ================================================================ pause

        private void BuildPause(Transform canvas)
        {
            var safe = UiKit.Overlay("Pause Overlay", canvas);
            pauseOverlay = safe.parent.gameObject;
            var paper = UiKit.Card("Pause Card", safe, new Vector2(.24f, .14f), new Vector2(.76f, .88f), "Tạm dừng", out _);
            var note = Label("Tiếp tục để chơi tiếp từ chỗ đang dừng.\nVề trang chính sẽ hủy lượt đang chơi;\nsao, XP và điểm lưu boss vẫn được giữ.", paper, 22, new Vector2(.07f, .36f), new Vector2(.93f, .88f));
            note.color = BodyText;
            note.alignment = TextAnchor.MiddleCenter;
            UiKit.TextButton("Tiếp tục", paper, new Vector2(.06f, .07f), new Vector2(.48f, .27f), ResumeGame);
            UiKit.TextButton("Về trang chính", paper, new Vector2(.52f, .07f), new Vector2(.94f, .27f), ShowHome, ButtonStyle.Orange, 22);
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
            warnClip = MakeMelody("Attack warning", new float[] { 988, 0, 988 }, .07f);
            whooshClip = MakeMelody("Whoosh", new float[] { 523, 392, 294 }, .05f, true);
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
            if (soundButton != null) UiKit.SetIcon(soundButton, muted ? "icon_sound_off" : "icon_sound");
            if (homeSound != null) UiKit.SetIcon(homeSound, muted ? "icon_sound_off" : "icon_sound");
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
            if (reduceMotion || target == null) yield break;
            Vector2 origin = target.anchoredPosition;
            yield return Tween(seconds, p => target.anchoredPosition = origin + new Vector2(Mathf.Sin(p * 60) * strength * (1 - p), 0));
            target.anchoredPosition = origin;
        }

        // Gentle, short screen shake (whole world layer); never with reduced motion.
        private IEnumerator CameraShake(float seconds, float strength)
        {
            if (reduceMotion || worldRoot == null) yield break;
            Vector2 origin = worldRoot.anchoredPosition;
            yield return Tween(seconds, p => worldRoot.anchoredPosition = origin + new Vector2(Mathf.Sin(p * 50) * strength * (1 - p), Mathf.Cos(p * 37) * strength * .5f * (1 - p)));
            worldRoot.anchoredPosition = origin;
        }

        private IEnumerator Flash(Image image, Color flash, float seconds)
        {
            if (image == null) yield break;
            Color original = image.color;
            yield return Tween(seconds, p => image.color = Color.Lerp(flash, original, p));
            image.color = original;
        }

        // Small burst of coloured dots (leaves, sparks, splashes). Skipped with reduced motion.
        private void Burst(RectTransform anchor, Color color, int count, Sprite sprite = null, bool onUi = false)
        {
            if (reduceMotion || anchor == null) return;
            // onUi: particles live next to a UI element (same parent, same anchor centre).
            var parent = onUi ? (RectTransform)anchor.parent : (fxLayer != null ? fxLayer : worldRoot);
            Vector2 anchorPoint = onUi ? (anchor.anchorMin + anchor.anchorMax) * .5f : new Vector2(.5f, .5f);
            Vector2 center = onUi ? Vector2.zero : WorldPoint(anchor);
            for (int i = 0; i < count; i++)
            {
                var dot = Particle(parent, color, anchorPoint, sprite ? sprite : Shapes.Circle);
                dot.sizeDelta = Vector2.one * UnityEngine.Random.Range(10f, 20f);
                dot.anchoredPosition = center;
                float angle = UnityEngine.Random.Range(0, Mathf.PI * 2), speed = UnityEngine.Random.Range(90f, 210f);
                var motion = dot.GetComponent<FxMotion>();
                if (motion == null) { motion = dot.gameObject.AddComponent<FxMotion>(); motion.Finished = ReturnParticle; }
                motion.Init(new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * speed, -160, .6f, 200);
            }
        }

        // Particle pool: bursts happen on every answer, so the dots are reused (max 64 kept).
        private readonly Stack<RectTransform> particlePool = new Stack<RectTransform>();

        private RectTransform Particle(RectTransform parent, Color color, Vector2 anchor, Sprite sprite)
        {
            while (particlePool.Count > 0)
            {
                var dot = particlePool.Pop();
                if (dot == null) continue;   // destroyed with its old parent
                dot.SetParent(parent, false);
                dot.anchorMin = dot.anchorMax = anchor;
                var image = dot.GetComponent<Image>();
                image.sprite = sprite;
                image.color = color;
                dot.localRotation = Quaternion.identity;
                dot.SetAsLastSibling();
                dot.gameObject.SetActive(true);
                return dot;
            }
            return Panel("Particle", parent, color, anchor, anchor, sprite);
        }

        private void ReturnParticle(FxMotion motion)
        {
            if (this == null || particlePool.Count >= 64) { Destroy(motion.gameObject); return; }
            motion.gameObject.SetActive(false);
            particlePool.Push((RectTransform)motion.transform);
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
            Vector3 position = bubbleLayer.InverseTransformPoint(source.TransformPoint(new Vector3(source.rect.center.x, source.rect.yMax + 8, 0)));
            var rect = Panel("Answer Feedback Bubble", bubbleLayer, isCorrect ? new Color32(226, 255, 210, 255) : new Color32(255, 236, 214, 255), new Vector2(.5f, .5f), new Vector2(.5f, .5f), Jungle.Get("bubble"));
            rect.GetComponent<Image>().type = Image.Type.Simple;
            rect.pivot = new Vector2(.82f, .05f);
            rect.sizeDelta = new Vector2(230, 96);
            rect.anchoredPosition = position;
            var text = Label(isCorrect ? "Đúng rồi!" : "Thử lại nhé!", rect, 28, new Vector2(.08f, .3f), new Vector2(.92f, .92f), true);
            text.color = isCorrect ? new Color32(36, 110, 30, 255) : new Color32(170, 70, 20, 255);
            text.alignment = TextAnchor.MiddleCenter;
            var group = rect.gameObject.AddComponent<CanvasGroup>();
            group.blocksRaycasts = group.interactable = false;
            activeBubble = rect.gameObject;
            bubbleRoutine = StartCoroutine(AnimateAnswerBubble(rect, group));
        }

        private IEnumerator AnimateAnswerBubble(RectTransform rect, CanvasGroup group)
        {
            Vector2 origin = rect.anchoredPosition;
            const float duration = .8f;
            for (float elapsed = 0; elapsed < duration;)
            {
                if (!GameplayPaused)
                {
                    elapsed += Time.unscaledDeltaTime;
                    float progress = Mathf.Clamp01(elapsed / duration);
                    rect.anchoredPosition = origin + Vector2.up * (reduceMotion ? 0 : 50 * progress);
                    rect.localScale = Vector3.one * (reduceMotion ? 1 : Mathf.Min(1, .6f + progress * 3));
                    group.alpha = 1 - Mathf.Clamp01((progress - .5f) / .5f);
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

        private static void SetAnchors(RectTransform rect, Vector2 min, Vector2 max) => UiKit.SetAnchors(rect, min, max);

        private static void SetButtonText(Button button, string text) => UiKit.SetText(button, text);

        private RectTransform Panel(string name, Transform parent, Color color, Vector2 min, Vector2 max, Sprite sprite = null) =>
            UiKit.Panel(name, parent, color, min, max, sprite);

        // A centred shape of fixed size inside a parent (size in canvas units, position in parent units).
        private RectTransform Part(string name, Transform parent, Color color, Sprite sprite, Vector2 position, Vector2 size, float rotation = 0)
        {
            var rect = Panel(name, parent, color, new Vector2(.5f, .5f), new Vector2(.5f, .5f), sprite);
            rect.sizeDelta = size;
            rect.anchoredPosition = position;
            rect.localRotation = Quaternion.Euler(0, 0, rotation);
            return rect;
        }

        private Text Label(string value, Transform parent, int size, Vector2 min, Vector2 max, bool bold = false) =>
            UiKit.Label(value, parent, size, min, max, bold, LightText);

        private Button MakeButton(string title, Transform parent, Vector2 min, Vector2 max, UnityEngine.Events.UnityAction action, ButtonStyle style = ButtonStyle.Green) =>
            UiKit.TextButton(title, parent, min, max, action, style);
    }

    // Self-contained cosmetic motion (particles, floating text): moves, fades and destroys itself,
    // so stopping the game's coroutines never leaves effects frozen on screen.
    public sealed class FxMotion : MonoBehaviour
    {
        public System.Action<FxMotion> Finished;   // set by a pool; otherwise the object destroys itself
        private Vector2 start, velocity;
        private float gravity, duration, spin, fadeFrom, elapsed;
        private Graphic graphic;
        private Color color;

        public void Init(Vector2 velocity, float gravity, float duration, float spin, float fadeFrom = 0)
        {
            elapsed = 0;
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
            if (p >= 1)
            {
                if (Finished != null) { elapsed = 0; Finished(this); }
                else Destroy(gameObject);
            }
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
