using UnityEngine;
using UnityEngine.UI;
using UnityEngine.EventSystems;
using System.Collections;

namespace KnowledgeIsland
{
    // First playable step: five questions, retry feedback, and bridge progress.
    public sealed class ForestBridgeScreen : MonoBehaviour
    {
        private Font font;
        private GameObject guide;
        private Text status;
        private Text questionLabel;
        private readonly Text[] answerLabels = new Text[3];
        private readonly Button[] answerButtons = new Button[3];
        private readonly Image[] planks = new Image[5];
        private Text bridgeProgress;
        private Button nextButton;
        private GameObject resultOverlay;
        private Text resultTitle, resultSummary, resultMessage;
        private readonly Text[] resultStars = new Text[3];
        private RectTransform explorer;
        private RectTransform rabbit;
        private bool rabbitCrossing;
        private int questionIndex;
        private bool started;
        private bool answered;
        private bool animating;
        private bool muted;
        private const int MaxMistakes = 5;
        private int mistakes;
        private int questionMistakes, firstTryCorrect, awardedXp;
        private bool resultRecorded, gainedLevel;
        private bool openedNextStage, rewardFeedbackStarted;
        private RectTransform xpFill;
        private RectTransform bubbleLayer;
        private GameObject activeBubble;
        private Coroutine bubbleRoutine;
        private Sprite bubbleSprite;
        private Texture2D bubbleTexture;
        private bool failed;
        private Text mistakesLabel;
        private RectTransform bridgeRope;
        private AudioSource musicSource;
        private AudioSource effectSource;
        private AudioClip musicClip, correctClip, retryClip, completeClip, failureClip;
        private AudioClip xpClip, levelUpClip, unlockClip;
        private Button soundButton;
        private GameObject home;
        private Text homeProgress, homeNotice;
        private Text stageTitle, guideTitle;
        private Button homeSound;
        private GameObject settingsOverlay;
        private GameObject pauseOverlay;
        private bool paused;
        private bool GameplayPaused => paused || (guide != null && guide.activeSelf);
        private CanvasGroup homeInteraction;
        private bool reduceMotion;
        private float musicVolume = .12f, effectsVolume = .35f;
        private Button motionButton, previewMusicButton;
        private readonly Button[] levelButtons = new Button[3];
        private readonly string[] levelTitles = { "Cây cầu trong rừng", "Cầu thử thách", "Cầu về đích" };
        private Text guideInstructions;
        private int activeLevel;
        private const string SavePrefix = "KnowledgeIsland.Bridge.";
        private readonly string[] questions = { "2 + 3 = ?", "1 + 4 = ?", "4 + 4 = ?", "3 + 4 = ?", "6 + 3 = ?" };
        private readonly int[,] options = { { 4, 5, 6 }, { 5, 4, 6 }, { 6, 9, 8 }, { 8, 7, 6 }, { 9, 8, 10 } };
        private readonly int[] correct = { 1, 0, 2, 1, 0 };
        private readonly string[] hints = {
            "Đếm thêm 3 từ số 2: 3, 4, 5.", "Bớt 2 từ số 7: 6, 5.",
            "Đếm thêm 4 từ số 4: 5, 6, 7, 8.", "Bớt 3 từ số 10: 9, 8, 7.",
            "Đếm thêm 3 từ số 6: 7, 8, 9."
        };

        private void Awake()
        {
            if (Camera.main == null)
            {
                var camera = new GameObject("Main Camera", typeof(Camera));
                camera.tag = "MainCamera";
                camera.GetComponent<Camera>().orthographic = true;
                camera.transform.position = new Vector3(0, 0, -10);
            }
            font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            SetupAudio();
            var canvasObject = new GameObject("Forest Bridge Canvas", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            var canvas = canvasObject.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            var scaler = canvasObject.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1280, 720);
            scaler.matchWidthOrHeight = 0.5f;
            var background = Panel("Forest Background", canvas.transform, new Color32(24, 65, 61, 255), Vector2.zero, Vector2.one);
            for (int i = 0; i < 11; i++)
            {
                float x = i / 10f;
                Panel("Tree Trunk", background, new Color32(39, 84, 69, 255), new Vector2(x - .014f, .25f), new Vector2(x + .014f, 1));
                Panel("Tree Canopy", background, new Color32(31, 77, 63, 255), new Vector2(x - .055f, .72f), new Vector2(x + .055f, 1));
            }
            Panel("River", background, new Color32(57, 140, 157, 255), new Vector2(.27f, 0), new Vector2(.73f, .56f));
            Panel("Left Bank", background, new Color32(93, 131, 77, 255), new Vector2(0, .22f), new Vector2(.29f, .51f));
            Panel("Right Bank", background, new Color32(93, 131, 77, 255), new Vector2(.71f, .22f), new Vector2(1, .51f));
            bridgeRope = Panel("Bridge Rope", background, new Color32(224, 187, 116, 255), new Vector2(.23f, .43f), new Vector2(.77f, .442f));
            for (int i = 0; i < planks.Length; i++)
            {
                float x = .24f + i * .104f;
                Panel("Missing Plank Slot " + (i + 1), background, new Color32(224, 187, 116, 40), new Vector2(x, .31f), new Vector2(x + .096f, .39f));
                planks[i] = Panel("Bridge Plank " + (i + 1), background, new Color32(178, 123, 71, 255), new Vector2(x, .31f), new Vector2(x + .096f, .39f)).GetComponent<Image>();
                planks[i].gameObject.SetActive(false);
            }
            BuildCharacters(background);
            var safe = Panel("Safe Area", canvas.transform, Color.clear, Vector2.zero, Vector2.one);
            safe.gameObject.AddComponent<ScreenSafeArea>();
            bridgeProgress = Label("Đã sửa: 0/5", safe, 22, new Vector2(.04f, .68f), new Vector2(.19f, .77f));
            Button("Tạm dừng", safe, new Vector2(.04f, .58f), new Vector2(.18f, .66f), OpenPause);
            mistakesLabel = Label("Số lần sai: 0/5", safe, 22, new Vector2(.2f, .52f), new Vector2(.8f, .58f));
            mistakesLabel.alignment = TextAnchor.MiddleCenter;
            soundButton = Button("Âm thanh: Bật", safe, new Vector2(.78f, .78f), new Vector2(.97f, .85f), ToggleSound);
            Label("ĐẢO TRI THỨC  /  KHÁM PHÁ KHU RỪNG", safe, 20, new Vector2(.04f, .89f), new Vector2(.72f, .96f));
            stageTitle = Label("Cây cầu trong rừng", safe, 40, new Vector2(.04f, .79f), new Vector2(.77f, .9f));
            Button("Hướng dẫn", safe, new Vector2(.8f, .88f), new Vector2(.96f, .96f), OpenGuide);
            var question = Panel("Question Placeholder", safe, new Color32(248, 239, 211, 255), new Vector2(.2f, .58f), new Vector2(.8f, .74f));
            var questionText = Label("Câu hỏi sẽ xuất hiện tại đây", question, 28, Vector2.zero, Vector2.one);
            questionText.color = new Color32(37, 65, 56, 255);
            questionText.alignment = TextAnchor.MiddleCenter;
            questionLabel = questionText;
            for (int i = 0; i < 3; i++)
            {
                float x = .16f + i * .235f;
                var slot = Panel("Answer Placeholder " + (i + 1), safe, new Color32(231, 227, 200, 255), new Vector2(x, .13f), new Vector2(x + .21f, .23f));
                var label = Label("Đáp án " + (i + 1), slot, 26, Vector2.zero, Vector2.one);
                label.color = new Color32(57, 81, 68, 255);
                label.alignment = TextAnchor.MiddleCenter;
                answerLabels[i] = label;
                var answerImage = slot.GetComponent<Image>();
                answerImage.raycastTarget = true;
                answerButtons[i] = slot.gameObject.AddComponent<Button>();
                answerButtons[i].targetGraphic = answerImage;
                int choice = i;
                answerButtons[i].onClick.AddListener(() => ChooseAnswer(choice));
                answerButtons[i].interactable = false;
            }
            status = Label("Bản dựng bố cục • Chưa có câu hỏi", safe, 19, new Vector2(.04f, .03f), new Vector2(.96f, .1f));
            status.alignment = TextAnchor.MiddleCenter;
            bubbleLayer = Panel("Answer Bubble Layer", safe, Color.clear, Vector2.zero, Vector2.one);
            CreateBubbleSprite();
            guide = Panel("Introduction Overlay", canvas.transform, new Color(0, .06f, .05f, .82f), Vector2.zero, Vector2.one).gameObject;
            var guideSafe = Panel("Guide Safe Area", guide.transform, Color.clear, Vector2.zero, Vector2.one);
            guideSafe.gameObject.AddComponent<ScreenSafeArea>();
            var card = Panel("Instructions Card", guideSafe, new Color32(251, 244, 222, 255), new Vector2(.2f, .17f), new Vector2(.8f, .83f));
            var title = Label("Cây cầu trong rừng", card, 37, new Vector2(.06f, .77f), new Vector2(.94f, .94f));
            guideTitle = title;
            title.color = new Color32(29, 83, 65, 255);
            title.alignment = TextAnchor.MiddleCenter;
            var instructions = Label("Cùng khám phá cây cầu nhé!\n\n1. Đọc câu hỏi ở phía trên cây cầu.\n2. Chạm vào đáp án mà em chọn.\n3. Trả lời đúng để tiến qua cầu!", card, 27, new Vector2(.09f, .29f), new Vector2(.91f, .77f));
            instructions.color = new Color32(43, 65, 57, 255);
            guideInstructions = instructions;
            instructions.text = "Sửa cầu để giúp thỏ qua sông nhé!\nĐọc phép tính rồi chạm vào đáp án đúng.\nMỗi câu đúng lắp thêm 1 tấm ván.\nSai đủ 5 lần trong cả màn thì cầu sẽ gãy!";
            Button("Bắt đầu chơi", card, new Vector2(.24f, .08f), new Vector2(.76f, .24f), () =>
            {
                guide.SetActive(false);
                if (!started)
                {
                    started = true;
                    musicSource.Play();
                    foreach (var answer in answerButtons) answer.interactable = true;
                }
                RefreshStatus();
                EventSystem.current?.SetSelectedGameObject(null);
            });
            if (FindAnyObjectByType<EventSystem>() == null)
                new GameObject("EventSystem", typeof(EventSystem), typeof(StandaloneInputModule));
            BuildResultPanel(canvas.transform);
            BuildHome(canvas.transform);
            muted = PlayerPrefs.GetInt(SavePrefix + "Muted", 0) == 1;
            musicVolume = Mathf.Clamp01(PlayerPrefs.GetFloat(SavePrefix + "MusicVolume", .12f));
            effectsVolume = Mathf.Clamp01(PlayerPrefs.GetFloat(SavePrefix + "EffectsVolume", .35f));
            reduceMotion = PlayerPrefs.GetInt(SavePrefix + "ReduceMotion", 0) == 1;
            BuildSettings(canvas.transform);
            BuildPause(canvas.transform);
            ApplySoundSetting();
            ShowHome();
        }

        private void BuildHome(Transform canvas)
        {
            var root = Panel("Main Menu", canvas, new Color32(24, 65, 61, 255), Vector2.zero, Vector2.one);
            root.GetComponent<Image>().raycastTarget = true;
            home = root.gameObject;
            homeInteraction = home.AddComponent<CanvasGroup>();
            var safe = Panel("Home Safe Area", root, Color.clear, Vector2.zero, Vector2.one);
            safe.gameObject.AddComponent<ScreenSafeArea>();
            Label("ĐẢO TRI THỨC", safe, 48, new Vector2(.06f, .79f), new Vector2(.75f, .94f));
            Button("Cài đặt", safe, new Vector2(.77f, .83f), new Vector2(.94f, .93f), () =>
            {
                settingsOverlay.SetActive(true);
                homeInteraction.interactable = homeInteraction.blocksRaycasts = false;
                EventSystem.current?.SetSelectedGameObject(null);
            });
            Label("Mỗi câu trả lời là một bước khám phá!", safe, 24, new Vector2(.06f, .71f), new Vector2(.94f, .8f));
            homeProgress = Label("", safe, 22, new Vector2(.06f, .62f), new Vector2(.94f, .7f));
            var xpTrack = Panel("XP Track", safe, new Color32(49, 92, 78, 255), new Vector2(.06f, .602f), new Vector2(.94f, .615f));
            xpFill = Panel("XP Fill", xpTrack, new Color32(243, 202, 105, 255), Vector2.zero, Vector2.one);
            for (int i = 0; i < levelButtons.Length; i++)
            {
                float x = .06f + i * .30f;
                var card = Panel("Level Card " + i, safe, new Color32(248, 239, 211, 255), new Vector2(x, .28f), new Vector2(x + .28f, .59f));
                var title = Label("0" + (i + 1) + " • " + levelTitles[i], card, 27, new Vector2(.07f, .68f), new Vector2(.93f, .94f));
                title.color = new Color32(29, 83, 65, 255);
                var description = Label(i == 0 ? "Phép cộng trong phạm vi 10" : i == 1 ? "Cộng, trừ trong phạm vi 20" : "Tìm số còn thiếu", card, 21, new Vector2(.07f, .36f), new Vector2(.93f, .68f));
                description.color = new Color32(43, 65, 57, 255);
                int level = i;
                levelButtons[i] = Button("Chơi", card, new Vector2(.08f, .07f), new Vector2(.92f, .31f), () => SelectLevel(level));
            }
            homeSound = Button("", safe, new Vector2(.06f, .14f), new Vector2(.32f, .23f), ToggleSound);
            Button("Cách chơi", safe, new Vector2(.36f, .14f), new Vector2(.62f, .23f), () => homeNotice.text = "Chọn đáp án đúng để sửa cầu. Sai đủ 5 lần sẽ thua. Thắng màn trước để mở màn tiếp theo.");
            Button("Thành tích", safe, new Vector2(.66f, .14f), new Vector2(.92f, .23f), () => homeNotice.text = "Sao tốt nhất — Màn 1: " + BestStars(0) + "/3 • Màn 2: " + BestStars(1) + "/3 • Màn 3: " + BestStars(2) + "/3. Mỗi màn thắng lần đầu: 100 XP.");
            homeNotice = Label("", safe, 21, new Vector2(.06f, .02f), new Vector2(.94f, .12f));
        }

        private int BestStars(int level) => Mathf.Clamp(PlayerPrefs.GetInt(SavePrefix + "Stars" + level, 0), 0, 3);

        private void BuildSettings(Transform canvas)
        {
            var overlay = Panel("Settings Overlay", canvas, new Color(0, .06f, .05f, .85f), Vector2.zero, Vector2.one);
            overlay.GetComponent<Image>().raycastTarget = true;
            settingsOverlay = overlay.gameObject;
            var safe = Panel("Settings Safe Area", overlay, Color.clear, Vector2.zero, Vector2.one);
            safe.gameObject.AddComponent<ScreenSafeArea>();
            var card = Panel("Settings Card", safe, new Color32(251, 244, 222, 255), new Vector2(.17f, .09f), new Vector2(.83f, .91f));
            var title = Label("Cài đặt", card, 36, new Vector2(.07f, .85f), new Vector2(.93f, .97f));
            title.color = new Color32(29, 83, 65, 255);
            title.alignment = TextAnchor.MiddleCenter;
            VolumeSlider("Nhạc nền", card, .65f, musicVolume, value => musicVolume = value);
            VolumeSlider("Hiệu ứng âm thanh", card, .43f, effectsVolume, value => effectsVolume = value);
            previewMusicButton = Button("Nghe thử nhạc", card, new Vector2(.07f, .28f), new Vector2(.48f, .38f), () =>
            {
                if (musicSource.isPlaying) musicSource.Stop(); else musicSource.Play();
                previewMusicButton.GetComponentInChildren<Text>().text = musicSource.isPlaying ? "Dừng nghe thử" : "Nghe thử nhạc";
            });
            Button("Thử âm báo", card, new Vector2(.52f, .28f), new Vector2(.93f, .38f), () => { effectSource.Stop(); effectSource.PlayOneShot(correctClip); });
            motionButton = Button("", card, new Vector2(.07f, .15f), new Vector2(.66f, .25f), () =>
            {
                reduceMotion = !reduceMotion;
                UpdateMotionLabel();
                SaveSettings();
            });
            UpdateMotionLabel();
            Button("Xong", card, new Vector2(.70f, .15f), new Vector2(.93f, .25f), CloseSettings);
            var note = Label("Nút Âm thanh: Tắt sẽ tắt cả nhạc và âm báo, kể cả nghe thử.", card, 18, new Vector2(.07f, .02f), new Vector2(.93f, .12f));
            note.color = new Color32(43, 65, 57, 255);
            settingsOverlay.SetActive(false);
        }

        private void VolumeSlider(string title, Transform parent, float y, float value, UnityEngine.Events.UnityAction<float> changed)
        {
            var label = Label(title + ": " + Mathf.RoundToInt(value * 100) + "%", parent, 25, new Vector2(.07f, y + .07f), new Vector2(.93f, y + .17f));
            label.color = new Color32(43, 65, 57, 255);
            var rect = Panel(title + " Slider", parent, new Color32(199, 208, 185, 255), new Vector2(.09f, y), new Vector2(.91f, y + .065f));
            rect.GetComponent<Image>().raycastTarget = true;
            var fill = Panel("Fill", rect, new Color32(87, 150, 108, 255), Vector2.zero, Vector2.one);
            var handle = Panel("Handle", rect, new Color32(29, 83, 65, 255), Vector2.zero, Vector2.one);
            handle.sizeDelta = new Vector2(30, 12);
            var slider = rect.gameObject.AddComponent<Slider>();
            slider.fillRect = fill; slider.handleRect = handle;
            slider.targetGraphic = handle.GetComponent<Image>();
            slider.minValue = 0; slider.maxValue = 1;
            slider.SetValueWithoutNotify(value);
            slider.onValueChanged.AddListener(v =>
            {
                changed(v);
                label.text = title + ": " + Mathf.RoundToInt(v * 100) + "%";
                ApplySoundSetting();
                // Flush on closing the panel or pausing the app, not on every drag frame.
                PlayerPrefs.SetFloat(SavePrefix + "MusicVolume", musicVolume);
                PlayerPrefs.SetFloat(SavePrefix + "EffectsVolume", effectsVolume);
            });
        }

        private void UpdateMotionLabel() => motionButton.GetComponentInChildren<Text>().text = reduceMotion ? "Giảm chuyển động: Bật" : "Giảm chuyển động: Tắt";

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
            musicSource.Stop(); effectSource.Stop();
            previewMusicButton.GetComponentInChildren<Text>().text = "Nghe thử nhạc";
            settingsOverlay.SetActive(false);
            homeInteraction.interactable = homeInteraction.blocksRaycasts = true;
            EventSystem.current?.SetSelectedGameObject(null);
        }

        private void OnApplicationPause(bool paused)
        {
            if (paused)
            {
                SaveSettings();
                if (pauseOverlay != null) OpenPause();
            }
        }

        private void BuildPause(Transform canvas)
        {
            var overlay = Panel("Pause Overlay", canvas, new Color(0, .06f, .05f, .85f), Vector2.zero, Vector2.one);
            overlay.GetComponent<Image>().raycastTarget = true;
            pauseOverlay = overlay.gameObject;
            var safe = Panel("Pause Safe Area", overlay, Color.clear, Vector2.zero, Vector2.one);
            safe.gameObject.AddComponent<ScreenSafeArea>();
            var card = Panel("Pause Card", safe, new Color32(251, 244, 222, 255), new Vector2(.23f, .22f), new Vector2(.77f, .78f));
            var title = Label("Đang tạm dừng", card, 36, new Vector2(.07f, .73f), new Vector2(.93f, .93f));
            title.color = new Color32(29, 83, 65, 255);
            title.alignment = TextAnchor.MiddleCenter;
            var note = Label("Tiếp tục để chơi tiếp từ chỗ đang dừng.\nVề trang chính sẽ hủy lượt đang chơi;\nsao và XP đã lưu vẫn được giữ.", card, 24, new Vector2(.07f, .39f), new Vector2(.93f, .73f));
            note.color = new Color32(43, 65, 57, 255);
            note.alignment = TextAnchor.MiddleCenter;
            Button("Tiếp tục", card, new Vector2(.08f, .12f), new Vector2(.46f, .32f), ResumeGame);
            Button("Về trang chính", card, new Vector2(.5f, .12f), new Vector2(.92f, .32f), ShowHome);
            pauseOverlay.SetActive(false);
        }

        private void OpenPause()
        {
            if (paused || !started || home.activeSelf || resultOverlay.activeSelf || guide.activeSelf) return;
            paused = true;
            musicSource.Pause();
            effectSource.Pause();
            pauseOverlay.SetActive(true);
            EventSystem.current?.SetSelectedGameObject(null);
        }

        private void ResumeGame()
        {
            if (!paused) return;
            paused = false;
            pauseOverlay.SetActive(false);
            musicSource.UnPause();
            effectSource.UnPause();
            EventSystem.current?.SetSelectedGameObject(null);
        }

        private int[] ReadBestStars()
        {
            var values = new int[ProgressRules.PlannedStageCount];
            for (int i = 0; i < values.Length; i++) values[i] = BestStars(i);
            return values;
        }

        private void ShowHome()
        {
            ClearAnswerBubble();
            StopAllCoroutines();
            paused = false;
            pauseOverlay.SetActive(false);
            started = false;
            animating = false;
            musicSource.Stop();
            effectSource.Stop();
            guide.SetActive(false);
            resultOverlay.SetActive(false);
            home.SetActive(true);
            int completed = 0, totalStars = 0;
            for (int i = 0; i < levelButtons.Length; i++)
            {
                int best = BestStars(i);
                totalStars += best;
                if (best > 0) completed++;
                bool unlocked = ProgressRules.IsUnlocked(ReadBestStars(), i, levelButtons.Length);
                levelButtons[i].interactable = unlocked;
                levelButtons[i].GetComponentInChildren<Text>().text = !unlocked ? "Khóa • Thắng màn " + i : best > 0 ? "Chơi lại • " + best + "/3 sao" : "Đã mở • Chơi ngay";
            }
            int totalXp = ProgressRules.TotalXp(ReadBestStars());
            homeProgress.text = "Cấp " + ProgressRules.Level(totalXp) + " • " + totalXp + " XP • " + totalXp % ProgressRules.XpPerLevel + "/300 tới cấp sau • " + completed + "/3 màn • " + totalStars + "/9 sao";
            xpFill.anchorMax = new Vector2((totalXp % ProgressRules.XpPerLevel) / (float)ProgressRules.XpPerLevel, 1);
            homeNotice.text = "Chọn một màn để bắt đầu. Thành tích được lưu trên thiết bị này.";
            EventSystem.current?.SetSelectedGameObject(null);
        }

        private void SelectLevel(int level)
        {
            if (!ProgressRules.IsUnlocked(ReadBestStars(), level, levelButtons.Length)) return;
            activeLevel = level;
            stageTitle.text = guideTitle.text = levelTitles[level];
            guideInstructions.text = level == 2
                ? "Tìm số còn thiếu để giúp thỏ qua sông!\nChạm vào số thay cho dấu ? để phép tính đúng.\nMỗi câu đúng lắp thêm 1 tấm ván.\nSai đủ 5 lần trong cả màn thì cầu sẽ gãy!"
                : "Sửa cầu để giúp thỏ qua sông nhé!\nĐọc phép tính rồi chạm vào đáp án đúng.\nMỗi câu đúng lắp thêm 1 tấm ván.\nSai đủ 5 lần trong cả màn thì cầu sẽ gãy!";
            string[] prompts = level == 0 ? new[] { "2 + 3 = ?", "1 + 4 = ?", "4 + 4 = ?", "3 + 4 = ?", "6 + 3 = ?" } : new[] { "8 + 7 = ?", "16 - 7 = ?", "9 + 8 = ?", "20 - 6 = ?", "12 + 7 = ?" };
            int[,] choices = level == 0 ? new int[,] { {4,5,6}, {5,4,6}, {6,9,8}, {8,7,6}, {9,8,10} } : new int[,] { {14,15,16}, {9,8,10}, {16,18,17}, {13,14,15}, {19,18,20} };
            string[] tips = level == 0 ? new[] { "Đếm thêm 3 từ 2.", "Đếm thêm 4 từ 1.", "Đếm thêm 4 từ 4.", "Đếm thêm 4 từ 3.", "Đếm thêm 3 từ 6." } : new[] { "Tách 7 thành 2 và 5: 8 + 2 + 5.", "16 - 6 = 10, rồi bớt thêm 1.", "9 + 1 = 10, rồi thêm 7.", "20 - 5 = 15, rồi bớt thêm 1.", "12 + 5 = 17, rồi thêm 2." };
            if (level == 2)
            {
                prompts = new[] { "6 + ? = 10", "? + 5 = 13", "12 - ? = 7", "? - 4 = 5", "8 + ? = 14" };
                choices = new int[,] { {3,4,5}, {8,7,9}, {4,6,5}, {8,9,10}, {6,5,7} };
                tips = new[] { "Từ 6, đếm thêm bao nhiêu để tới 10?", "Lấy 13 bớt 5 để tìm số còn thiếu.", "Từ 7 tới 12 cách nhau bao nhiêu?", "Thêm lại 4 vào 5 để tìm số ban đầu.", "Từ 8, đếm thêm bao nhiêu để tới 14?" };
            }
            for (int i = 0; i < questions.Length; i++)
            {
                questions[i] = prompts[i]; hints[i] = tips[i];
                for (int j = 0; j < 3; j++) options[i, j] = choices[i, j];
            }
            home.SetActive(false);
            PrepareRound();
        }

        private void OpenGuide()
        {
            if (paused || home.activeSelf || resultOverlay.activeSelf) return;
            guide.SetActive(true);
            EventSystem.current?.SetSelectedGameObject(null);
        }

        private void PrepareRound()
        {
            ClearAnswerBubble();
            StopAllCoroutines();
            StartRound();
            started = false;
            musicSource.Stop();
            foreach (var answer in answerButtons) answer.interactable = false;
            OpenGuide();
        }

        private void BuildResultPanel(Transform canvas)
        {
            var overlay = Panel("Result Overlay", canvas, new Color(0, .06f, .05f, .85f), Vector2.zero, Vector2.one);
            overlay.GetComponent<Image>().raycastTarget = true;
            resultOverlay = overlay.gameObject;
            var safe = Panel("Result Safe Area", overlay, Color.clear, Vector2.zero, Vector2.one);
            safe.gameObject.AddComponent<ScreenSafeArea>();
            var card = Panel("Result Card", safe, new Color32(251, 244, 222, 255), new Vector2(.2f, .13f), new Vector2(.8f, .87f));
            resultTitle = Label("", card, 36, new Vector2(.06f, .79f), new Vector2(.94f, .94f));
            resultTitle.color = new Color32(29, 83, 65, 255);
            resultTitle.alignment = TextAnchor.MiddleCenter;
            for (int i = 0; i < resultStars.Length; i++)
            {
                float x = .25f + i * .18f;
                resultStars[i] = Label("★", card, 52, new Vector2(x, .59f), new Vector2(x + .14f, .78f));
                resultStars[i].alignment = TextAnchor.MiddleCenter;
            }
            resultSummary = Label("", card, 26, new Vector2(.08f, .39f), new Vector2(.92f, .6f));
            resultSummary.color = new Color32(43, 65, 57, 255);
            resultSummary.alignment = TextAnchor.MiddleCenter;
            resultMessage = Label("", card, 22, new Vector2(.08f, .25f), new Vector2(.92f, .39f));
            resultMessage.color = new Color32(43, 65, 57, 255);
            resultMessage.alignment = TextAnchor.MiddleCenter;
            nextButton = Button("Chơi lại", card, new Vector2(.06f, .07f), new Vector2(.43f, .22f), RestartRound);
            Button("Về trang chính", card, new Vector2(.47f, .07f), new Vector2(.94f, .22f), ShowHome);
            resultOverlay.SetActive(false);
        }

        private void ShowResult()
        {
            ClearAnswerBubble();
            int stars = ProgressRules.Stars(!failed, firstTryCorrect);
            int completed = failed ? questionIndex : questions.Length;
            if (!resultRecorded)
            {
                var best = ReadBestStars();
                bool nextWasOpen = ProgressRules.IsUnlocked(best, activeLevel + 1, levelButtons.Length);
                int previousLevel = ProgressRules.Level(ProgressRules.TotalXp(best));
                awardedXp = ProgressRules.RecordResult(best, activeLevel, !failed, firstTryCorrect);
                gainedLevel = ProgressRules.Level(ProgressRules.TotalXp(best)) > previousLevel;
                openedNextStage = !failed && !nextWasOpen && ProgressRules.IsUnlocked(best, activeLevel + 1, levelButtons.Length);
                if (!failed)
                {
                    PlayerPrefs.SetInt(SavePrefix + "Stars" + activeLevel, best[activeLevel]);
                    PlayerPrefs.Save();
                }
                resultRecorded = true;
            }
            resultTitle.text = failed ? "Cầu đã gãy!" : "Vượt cầu thành công!";
            resultSummary.text = "Vượt qua: " + completed + "/5 • Đúng lần đầu: " + firstTryCorrect + "/5\nSai: " + mistakes + "/5 • " + stars + "/3 sao • +" + awardedXp + " XP";
            resultMessage.text = failed ? "Đừng nản nhé! Đọc kỹ câu hỏi và thử lại nào." : stars == 3 ? "Tuyệt vời! Em không sai câu nào!" : "Em làm được rồi! Thử lại để giành 3 sao nhé.";
            if (!failed && awardedXp == 0) resultMessage.text = "Luyện tập để cải thiện sao! Màn đã nhận XP lần đầu.";
            if (gainedLevel) resultMessage.text = "Lên cấp " + ProgressRules.Level(ProgressRules.TotalXp(ReadBestStars())) + "! Cùng tiếp tục khám phá nhé!";
            for (int i = 0; i < resultStars.Length; i++)
                resultStars[i].color = i < stars ? new Color32(207, 143, 26, 255) : new Color32(173, 179, 166, 255);
            nextButton.gameObject.SetActive(true);
            resultOverlay.SetActive(true);
            EventSystem.current?.SetSelectedGameObject(null);
            if (!failed && !rewardFeedbackStarted)
            {
                rewardFeedbackStarted = true;
                StartCoroutine(RewardFeedback());
            }
        }

        private IEnumerator RewardFeedback()
        {
            // Wait for the victory melody; never overlap reward jingles with it.
            while (effectSource.isPlaying) yield return null;
            if (awardedXp > 0)
                yield return RewardNotice("Nhận +" + awardedXp + " XP cho lần đầu hoàn thành!", xpClip);
            if (gainedLevel)
                yield return RewardNotice("Lên cấp " + ProgressRules.Level(ProgressRules.TotalXp(ReadBestStars())) + "! Em tiến bộ rồi!", levelUpClip);
            if (openedNextStage)
                yield return RewardNotice("Đã mở màn " + (activeLevel + 2) + " — " + levelTitles[activeLevel + 1], unlockClip);

            if (openedNextStage)
                resultMessage.text = "Màn " + (activeLevel + 2) + " đã mở. Về trang chính để chọn chơi nhé!";
            else if (gainedLevel)
                resultMessage.text = "Đã lên cấp " + ProgressRules.Level(ProgressRules.TotalXp(ReadBestStars())) + "! Thành tích đã được lưu.";
        }

        private IEnumerator RewardNotice(string message, AudioClip clip)
        {
            resultMessage.text = message;
            effectSource.PlayOneShot(clip);
            // Keep text visible even when audio is muted; returning home cancels this coroutine.
            yield return new WaitForSecondsRealtime(Mathf.Max(1.2f, clip.length + .15f));
            while (effectSource.isPlaying) yield return null;
        }

        private void StartRound()
        {
            resultOverlay.SetActive(false);
            started = true;
            animating = false;
            failed = false;
            mistakes = 0;
            firstTryCorrect = 0;
            awardedXp = 0;
            resultRecorded = gainedLevel = false;
            openedNextStage = rewardFeedbackStarted = false;
            UpdateMistakes();
            effectSource.Stop();
            bridgeRope.gameObject.SetActive(true);
            explorer.anchoredPosition = Vector2.zero;
            explorer.localScale = Vector3.one;
            rabbitCrossing = false;
            MoveRabbit(0);
            rabbit.anchoredPosition = Vector2.zero;
            if (!musicSource.isPlaying) musicSource.Play();
            questionIndex = 0;
            bridgeProgress.text = "Đã sửa: 0/5";
            foreach (var plank in planks)
            {
                plank.gameObject.SetActive(false);
                plank.rectTransform.localScale = Vector3.one;
                plank.color = new Color32(178, 123, 71, 255);
                plank.rectTransform.anchoredPosition = Vector2.zero;
                plank.rectTransform.localRotation = Quaternion.identity;
            }
            foreach (var answer in answerButtons)
                ((RectTransform)answer.transform).anchoredPosition = Vector2.zero;
            MoveExplorer(0);
            ShowQuestion();
        }

        private void ShowQuestion()
        {
            questionMistakes = 0;
            answered = false;
            nextButton.gameObject.SetActive(false);
            questionLabel.text = "Câu " + (questionIndex + 1) + "/" + questions.Length + "   •   " + questions[questionIndex];
            for (int i = 0; i < 3; i++)
            {
                answerLabels[i].text = options[questionIndex, i].ToString();
                answerButtons[i].interactable = true;
                answerButtons[i].GetComponent<Image>().color = new Color32(231, 227, 200, 255);
            }
            RefreshStatus();
        }

        private void ChooseAnswer(int choice)
        {
            if (!started || failed || answered || animating || GameplayPaused) return;
            ShowAnswerBubble(choice, choice == correct[questionIndex]);
            if (choice != correct[questionIndex])
            {
                mistakes++;
                questionMistakes++;
                UpdateMistakes();
                answerLabels[choice].text = options[questionIndex, choice] + " — Sai";
                answerButtons[choice].GetComponent<Image>().color = new Color32(245, 190, 143, 255);
                if (mistakes >= MaxMistakes)
                {
                    failed = true;
                    StartCoroutine(BreakBridge());
                    return;
                }
                status.text = WrongAnswerFeedback();
                effectSource.PlayOneShot(retryClip);
                StartCoroutine(RetryAnimation((RectTransform)answerButtons[choice].transform));
                return;
            }
            answered = true;
            if (questionMistakes == 0) firstTryCorrect++;
            foreach (var button in answerButtons) button.interactable = false;
            answerButtons[choice].GetComponent<Image>().color = new Color32(144, 205, 139, 255);
            answerLabels[choice].text = options[questionIndex, choice] + " — Đúng";
            effectSource.PlayOneShot(correctClip);
            StartCoroutine(CrossBridge());
        }

        private void CreateBubbleSprite()
        {
            // Small nine-sliced rounded UI shape, generated once and reused.
            const int size = 64;
            const float radius = 16;
            bubbleTexture = new Texture2D(size, size, TextureFormat.RGBA32, false);
            bubbleTexture.name = "Answer Bubble Rounded Shape";
            bubbleTexture.wrapMode = TextureWrapMode.Clamp;
            var pixels = new Color[size * size];
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    float dx = Mathf.Max(Mathf.Abs(x + .5f - size / 2f) - (size / 2f - radius), 0);
                    float dy = Mathf.Max(Mathf.Abs(y + .5f - size / 2f) - (size / 2f - radius), 0);
                    pixels[y * size + x] = new Color(1, 1, 1, Mathf.Clamp01(radius - Mathf.Sqrt(dx * dx + dy * dy)));
                }
            bubbleTexture.SetPixels(pixels);
            bubbleTexture.Apply(false, true);
            bubbleSprite = Sprite.Create(bubbleTexture, new Rect(0, 0, size, size), new Vector2(.5f, .5f), 100, 0, SpriteMeshType.FullRect, new Vector4(16, 16, 16, 16));
        }

        private void ShowAnswerBubble(int choice, bool isCorrect)
        {
            ClearAnswerBubble();
            var source = (RectTransform)answerButtons[choice].transform;
            Vector3 position = bubbleLayer.InverseTransformPoint(source.TransformPoint(new Vector3(source.rect.center.x, source.rect.yMax + 12, 0)));
            var rect = Panel("Answer Feedback Bubble", bubbleLayer,
                isCorrect ? new Color32(219, 249, 204, 255) : new Color32(255, 226, 191, 255),
                new Vector2(.5f, .5f), new Vector2(.5f, .5f));
            rect.pivot = new Vector2(.5f, 0);
            rect.sizeDelta = new Vector2(220, 56);
            rect.anchoredPosition = position;
            var background = rect.GetComponent<Image>();
            background.sprite = bubbleSprite;
            background.type = Image.Type.Sliced;
            var text = Label(isCorrect ? "Đúng rồi!" : "Thử lại nhé!", rect, 26, new Vector2(.05f, .08f), new Vector2(.95f, .92f));
            text.color = new Color32(35, 62, 48, 255);
            text.alignment = TextAnchor.MiddleCenter;
            var group = rect.gameObject.AddComponent<CanvasGroup>();
            group.blocksRaycasts = false;
            group.interactable = false;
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

        private string WrongAnswerFeedback()
        {
            string remaining = " Còn " + (MaxMistakes - mistakes) + " lượt sai trước khi cầu gãy.";
            return questionMistakes >= 2
                ? "Gợi ý: " + hints[questionIndex] + remaining
                : "Chưa đúng. Em thử tính lại nhé!" + remaining;
        }

        private void RefreshStatus()
        {
            if (rabbitCrossing)
            {
                status.text = "Cầu đã sửa xong! Bạn thỏ đang qua sông.";
                return;
            }
            if (failed)
            {
                questionLabel.text = "Cầu đã gãy! Màn chơi thất bại.";
                status.text = "Em đã trả lời sai 5 lần. Nhấn Chơi lại để thử lần nữa nhé!";
                return;
            }
            if (animating)
            {
                status.text = answered ? "Chính xác! Cùng tiến qua cầu nhé!" : WrongAnswerFeedback();
                return;
            }
            if (answered && questionIndex == questions.Length - 1)
            {
                questionLabel.text = "Hoàn thành! Em đã vượt qua cây cầu!";
                status.text = "Giỏi lắm! Em đã giải đúng cả 5 câu hỏi.";
            }
            else status.text = answered ? "Chính xác! Chuẩn bị câu tiếp theo nhé." : questionMistakes > 0 ? WrongAnswerFeedback() : "Chạm vào đáp án đúng để tiến qua cầu.";
        }

        private void RestartRound()
        {
            if (animating || GameplayPaused) return;
            if (failed || (answered && questionIndex == questions.Length - 1)) PrepareRound();
        }

        private void MoveExplorer(float progress)
        {
            float x = Mathf.Lerp(.24f, .74f, progress);
            explorer.anchorMin = explorer.anchorMax = new Vector2(x, .39f);
        }

        private RectTransform CharacterRoot(string name, Transform parent, Vector2 size)
        {
            var root = Panel(name, parent, Color.clear, Vector2.zero, Vector2.zero);
            root.pivot = new Vector2(.5f, 0);
            root.sizeDelta = size;
            return root;
        }

        // Original block-style prototype characters built from UI shapes.
        private void BuildCharacters(Transform parent)
        {
            explorer = CharacterRoot("Little Explorer", parent, new Vector2(58, 82));
            var skin = new Color32(244, 191, 139, 255);
            var boots = new Color32(78, 56, 46, 255);
            Panel("Backpack", explorer, new Color32(144, 95, 57, 255), new Vector2(.05f, .25f), new Vector2(.29f, .65f));
            Panel("Left Boot", explorer, boots, new Vector2(.23f, 0), new Vector2(.46f, .17f));
            Panel("Right Boot", explorer, boots, new Vector2(.57f, 0), new Vector2(.8f, .17f));
            Panel("Trousers", explorer, new Color32(55, 90, 100, 255), new Vector2(.24f, .14f), new Vector2(.78f, .34f));
            Panel("Shirt", explorer, new Color32(239, 179, 56, 255), new Vector2(.2f, .30f), new Vector2(.82f, .62f));
            Panel("Left Hand", explorer, skin, new Vector2(.09f, .3f), new Vector2(.23f, .53f));
            Panel("Right Hand", explorer, skin, new Vector2(.8f, .3f), new Vector2(.94f, .53f));
            Panel("Face", explorer, skin, new Vector2(.24f, .59f), new Vector2(.8f, .87f));
            Panel("Hat Crown", explorer, new Color32(204, 151, 80, 255), new Vector2(.18f, .83f), new Vector2(.84f, 1));
            Panel("Hat Brim", explorer, new Color32(240, 204, 128, 255), new Vector2(.04f, .8f), new Vector2(.98f, .87f));
            Panel("Left Eye", explorer, boots, new Vector2(.36f, .72f), new Vector2(.43f, .77f));
            Panel("Right Eye", explorer, boots, new Vector2(.64f, .72f), new Vector2(.71f, .77f));
            Panel("Smile", explorer, boots, new Vector2(.47f, .64f), new Vector2(.62f, .67f));
            rabbit = CharacterRoot("Rabbit Friend", parent, new Vector2(50, 74));
            var fur = new Color32(255, 246, 226, 255);
            var pink = new Color32(236, 159, 164, 255);
            Panel("Tail", rabbit, fur, new Vector2(.02f, .15f), new Vector2(.23f, .31f));
            Panel("Body", rabbit, fur, new Vector2(.16f, .1f), new Vector2(.79f, .48f));
            Panel("Left Paw", rabbit, pink, new Vector2(.17f, 0), new Vector2(.42f, .11f));
            Panel("Right Paw", rabbit, pink, new Vector2(.57f, 0), new Vector2(.88f, .11f));
            Panel("Left Ear", rabbit, fur, new Vector2(.26f, .65f), new Vector2(.43f, 1));
            Panel("Right Ear", rabbit, fur, new Vector2(.6f, .65f), new Vector2(.77f, 1));
            Panel("Left Ear Inner", rabbit, pink, new Vector2(.3f, .73f), new Vector2(.39f, .95f));
            Panel("Right Ear Inner", rabbit, pink, new Vector2(.64f, .73f), new Vector2(.73f, .95f));
            Panel("Head", rabbit, fur, new Vector2(.15f, .38f), new Vector2(.87f, .73f));
            Panel("Scarf", rabbit, new Color32(92, 173, 188, 255), new Vector2(.2f, .34f), new Vector2(.83f, .4f));
            Panel("Left Eye", rabbit, boots, new Vector2(.31f, .57f), new Vector2(.39f, .63f));
            Panel("Right Eye", rabbit, boots, new Vector2(.65f, .57f), new Vector2(.73f, .63f));
            Panel("Nose", rabbit, pink, new Vector2(.47f, .48f), new Vector2(.58f, .54f));
            MoveExplorer(0);
            MoveRabbit(0);
        }

        private void MoveRabbit(float progress)
        {
            rabbit.anchorMin = rabbit.anchorMax = new Vector2(Mathf.Lerp(.16f, .84f, progress), .39f);
        }

        private IEnumerator RabbitCrossesBridge()
        {
            rabbitCrossing = true;
            RefreshStatus();
            for (float t = 0; t < 1.6f;)
            {
                if (!GameplayPaused)
                {
                    t += Time.unscaledDeltaTime;
                    float progress = Mathf.Clamp01(t / 1.6f);
                    MoveRabbit(reduceMotion ? 1 : progress);
                    rabbit.anchoredPosition = reduceMotion ? Vector2.zero : new Vector2(0, Mathf.Abs(Mathf.Sin(progress * Mathf.PI * 6)) * 10);
                }
                yield return null;
            }
            while (GameplayPaused) yield return null;
            MoveRabbit(1);
            rabbit.anchoredPosition = Vector2.zero;
            while (GameplayPaused) yield return null;
            rabbitCrossing = false;
        }

        private void UpdateMistakes()
        {
            mistakesLabel.text = "Số lần sai: " + mistakes + "/" + MaxMistakes;
            mistakesLabel.color = mistakes >= MaxMistakes - 1
                ? new Color32(255, 185, 137, 255) : new Color32(249, 243, 221, 255);
        }

        private IEnumerator BreakBridge()
        {
            animating = true;
            foreach (var button in answerButtons) button.interactable = false;
            nextButton.gameObject.SetActive(false);
            musicSource.Stop();
            effectSource.Stop();
            effectSource.PlayOneShot(failureClip);
            bridgeRope.gameObject.SetActive(false);
            RefreshStatus();
            for (float t = 0; t < 1.1f;)
            {
                if (!GameplayPaused)
                {
                    t += Time.unscaledDeltaTime;
                    for (int i = 0; i < planks.Length; i++)
                    {
                        float fall = Mathf.Clamp01((t - i * .035f) / .75f);
                        var rect = planks[i].rectTransform;
                        rect.anchoredPosition = new Vector2((i - (planks.Length - 1) / 2f) * fall * 12, -200 * fall * fall);
                        rect.localRotation = Quaternion.Euler(0, 0, (i % 2 == 0 ? 50 : -50) * fall);
                        var color = planks[i].color;
                        color.a = 1 - fall;
                        if (reduceMotion) { rect.anchoredPosition = Vector2.zero; rect.localRotation = Quaternion.identity; color.a = 0; }
                        planks[i].color = color;
                    }
                    // Keep the player marker safe on the bank while the bridge collapses.
                    MoveExplorer(reduceMotion ? 0 : Mathf.Lerp(questionIndex / (float)questions.Length, 0, Mathf.Clamp01(t / .6f)));
                }
                yield return null;
            }
            MoveExplorer(0);
            while (GameplayPaused) yield return null;
            animating = false;
            nextButton.GetComponentInChildren<Text>().text = "Chơi lại";
            ShowResult();
        }

        private IEnumerator RetryAnimation(RectTransform target)
        {
            animating = true;
            foreach (var button in answerButtons) button.interactable = false;
            for (float t = 0; t < .35f;)
            {
                if (!GameplayPaused)
                {
                    t += Time.unscaledDeltaTime;
                    target.anchoredPosition = reduceMotion ? Vector2.zero : new Vector2(Mathf.Sin(t * 55) * 7 * (1 - Mathf.Clamp01(t / .35f)), 0);
                }
                yield return null;
            }
            while (GameplayPaused) yield return null;
            target.anchoredPosition = Vector2.zero;
            foreach (var button in answerButtons) button.interactable = true;
            animating = false;
        }

        private IEnumerator CrossBridge()
        {
            animating = true;
            status.text = "Chính xác! Cùng tiến qua cầu nhé!";
            float start = questionIndex / (float)questions.Length;
            float end = (questionIndex + 1f) / questions.Length;
            var newPlank = planks[questionIndex];
            newPlank.gameObject.SetActive(true);
            newPlank.color = new Color32(243, 202, 105, 255);
            for (float t = 0; t < .8f;)
            {
                if (!GameplayPaused)
                {
                    t += Time.unscaledDeltaTime;
                    float fraction = Mathf.Clamp01(t / .8f);
                    MoveExplorer(reduceMotion ? end : Mathf.Lerp(start, end, Mathf.SmoothStep(0, 1, fraction)));
                    explorer.anchoredPosition = reduceMotion ? Vector2.zero : new Vector2(0, Mathf.Sin(fraction * Mathf.PI * 2) * 12);
                    newPlank.rectTransform.anchoredPosition = reduceMotion ? Vector2.zero : new Vector2(0, 45 * (1 - Mathf.Clamp01(fraction * 2)));
                }
                yield return null;
            }
            while (GameplayPaused) yield return null;
            MoveExplorer(end);
            newPlank.rectTransform.anchoredPosition = Vector2.zero;
            bridgeProgress.text = "Đã sửa: " + (questionIndex + 1) + "/" + planks.Length;
            explorer.anchoredPosition = Vector2.zero;
            if (questionIndex == questions.Length - 1)
            {
                yield return RabbitCrossesBridge();
                musicSource.Stop();
                effectSource.PlayOneShot(completeClip);
                for (float t = 0; t < .65f;)
                {
                    if (!GameplayPaused)
                    {
                        t += Time.unscaledDeltaTime;
                        explorer.localScale = reduceMotion ? Vector3.one : Vector3.one * (1 + .22f * Mathf.Sin(Mathf.Clamp01(t / .65f) * Mathf.PI));
                    }
                    yield return null;
                }
                explorer.localScale = Vector3.one;
            }
            // Advance only after movement finishes; the last question stays on the result.
            while (GameplayPaused) yield return null;
            animating = false;
            if (questionIndex < questions.Length - 1)
            {
                questionIndex++;
                ShowQuestion();
            }
            else
            {
                RefreshStatus();
                ShowResult();
            }
        }

        private void SetupAudio()
        {
            if (FindAnyObjectByType<AudioListener>() == null) Camera.main.gameObject.AddComponent<AudioListener>();
            musicSource = gameObject.AddComponent<AudioSource>();
            effectSource = gameObject.AddComponent<AudioSource>();
            musicSource.playOnAwake = effectSource.playOnAwake = false;
            musicSource.spatialBlend = effectSource.spatialBlend = 0;
            musicSource.loop = true;
            musicSource.volume = .12f;
            effectSource.volume = .35f;
            musicClip = MakeMelody("Forest melody", new float[] { 261.63f, 329.63f, 392, 329.63f, 293.66f, 349.23f, 440, 349.23f, 261.63f, 329.63f, 392, 523.25f, 392, 329.63f, 293.66f, 0 }, .45f);
            correctClip = MakeMelody("Correct", new float[] { 523.25f, 659.25f, 783.99f }, .12f);
            retryClip = MakeMelody("Try again", new float[] { 349.23f, 293.66f }, .16f);
            completeClip = MakeMelody("Bridge completed", new float[] { 523.25f, 659.25f, 783.99f, 659.25f, 783.99f, 1046.5f }, .21f);
            musicSource.clip = musicClip;
            failureClip = MakeMelody("Bridge broken", new float[] { 392, 329.63f, 293.66f, 196 }, .25f);
            xpClip = MakeMelody("XP earned", new float[] { 659.25f, 783.99f, 987.77f }, .13f);
            levelUpClip = MakeMelody("Character level up", new float[] { 523.25f, 659.25f, 783.99f, 1046.5f, 1318.5f }, .18f);
            unlockClip = MakeMelody("Stage unlocked", new float[] { 392, 523.25f, 783.99f, 1046.5f }, .16f);
        }

        // Small original synthesized melodies: no downloaded audio assets needed.
        private AudioClip MakeMelody(string clipName, float[] notes, float beat)
        {
            const int sampleRate = 22050;
            int noteSamples = Mathf.RoundToInt(sampleRate * beat);
            var samples = new float[noteSamples * notes.Length];
            for (int note = 0; note < notes.Length; note++)
            {
                for (int i = 0; i < noteSamples; i++)
                {
                    float time = i / (float)sampleRate;
                    float envelope = Mathf.Min(1, time / .015f) * Mathf.Clamp01((beat - time) / .08f);
                    float phase = 2 * Mathf.PI * notes[note] * time;
                    samples[note * noteSamples + i] = (.75f * Mathf.Sin(phase) + .15f * Mathf.Sin(phase * 2)) * envelope;
                }
            }
            var clip = AudioClip.Create(clipName, samples.Length, 1, sampleRate, false);
            clip.SetData(samples, 0);
            return clip;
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
            soundButton.GetComponentInChildren<Text>().text = muted ? "Âm thanh: Tắt" : "Âm thanh: Bật";
            if (homeSound != null) homeSound.GetComponentInChildren<Text>().text = muted ? "Âm thanh: Tắt" : "Âm thanh: Bật";
        }

        private void Update()
        {
            if (musicSource != null) musicSource.volume = musicVolume * (guide != null && guide.activeSelf ? 1f / 3f : 1f);
        }

        private void OnDestroy()
        {
            if (bubbleSprite != null) Destroy(bubbleSprite);
            if (bubbleTexture != null) Destroy(bubbleTexture);
            SaveSettings();
            if (musicSource != null) musicSource.Stop();
            if (effectSource != null) effectSource.Stop();
            if (musicClip != null) Destroy(musicClip);
            if (correctClip != null) Destroy(correctClip);
            if (retryClip != null) Destroy(retryClip);
            if (completeClip != null) Destroy(completeClip);
            if (failureClip != null) Destroy(failureClip);
            if (xpClip != null) Destroy(xpClip);
            if (levelUpClip != null) Destroy(levelUpClip);
            if (unlockClip != null) Destroy(unlockClip);
        }

        private RectTransform Panel(string name, Transform parent, Color color, Vector2 min, Vector2 max)
        {
            var obj = new GameObject(name, typeof(RectTransform), typeof(Image));
            obj.transform.SetParent(parent, false);
            var rect = (RectTransform)obj.transform;
            rect.anchorMin = min; rect.anchorMax = max;
            rect.offsetMin = rect.offsetMax = Vector2.zero;
            obj.GetComponent<Image>().color = color;
            obj.GetComponent<Image>().raycastTarget = name == "Introduction Overlay";
            return rect;
        }

        private Text Label(string value, Transform parent, int size, Vector2 min, Vector2 max)
        {
            var obj = new GameObject("Text", typeof(RectTransform), typeof(Text));
            obj.transform.SetParent(parent, false);
            var rect = (RectTransform)obj.transform;
            rect.anchorMin = min; rect.anchorMax = max;
            rect.offsetMin = rect.offsetMax = Vector2.zero;
            var text = obj.GetComponent<Text>();
            text.font = font; text.text = value; text.fontSize = size;
            text.color = new Color32(249, 243, 221, 255);
            text.alignment = TextAnchor.MiddleLeft;
            text.resizeTextForBestFit = true;
            text.resizeTextMinSize = 16; text.resizeTextMaxSize = size;
            text.raycastTarget = false;
            return text;
        }

        private Button Button(string title, Transform parent, Vector2 min, Vector2 max, UnityEngine.Events.UnityAction action)
        {
            var rect = Panel(title, parent, new Color32(41, 112, 81, 255), min, max);
            var image = rect.GetComponent<Image>(); image.raycastTarget = true;
            var button = rect.gameObject.AddComponent<Button>(); button.targetGraphic = image;
            button.onClick.AddListener(action);
            Label(title, rect, 27, new Vector2(.03f, .05f), new Vector2(.97f, .95f)).alignment = TextAnchor.MiddleCenter;
            return button;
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
            previous = area; dimensions = current;
            var rect = (RectTransform)transform;
            rect.anchorMin = new Vector2(area.xMin / Screen.width, area.yMin / Screen.height);
            rect.anchorMax = new Vector2(area.xMax / Screen.width, area.yMax / Screen.height);
        }
    }
}

