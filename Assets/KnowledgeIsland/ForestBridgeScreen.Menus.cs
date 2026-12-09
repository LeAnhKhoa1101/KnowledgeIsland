using System;
using System.Text;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace KnowledgeIsland
{
    // Home screen, level select, settings, profile & cloud sync, achievements (Jungle GUI art).
    public sealed partial class ForestBridgeScreen
    {
        private GameObject home, levelSelect, settingsOverlay, profileOverlay, achievementsOverlay;
        private Text homeProgress, homeNotice, cloudChipText, profileStatus, achievementsText;
        private RectTransform xpFill;
        private Button homeSound, motionButton, previewMusicButton, loginButton, registerButton, syncButton, logoutButton;
        private InputField serverField, userField, passwordField, nameField;
        private Image motionToggle;
        private readonly Button[] stageButtons = new Button[StageCount];
        private readonly Image[,] stageStars = new Image[StageCount, 3];
        private readonly Text[] stageStatus = new Text[StageCount];
        private readonly GameObject[] stageLocks = new GameObject[StageCount];
        private readonly Image[] stageBadges = new Image[StageCount];

        // ================================================================ home

        private void BuildHome(Transform canvas)
        {
            var root = Panel("Main Menu", canvas, new Color32(24, 65, 61, 255), Vector2.zero, Vector2.one);
            root.GetComponent<Image>().raycastTarget = true;
            home = root.gameObject;
            // Portrait jungle art covering the landscape screen (cropped top/bottom, never stretched).
            var bg = UiKit.Panel("Jungle Background", root, Color.white, Vector2.zero, Vector2.one, Jungle.Get("bg_jungle"));
            bg.GetComponent<Image>().type = Image.Type.Simple;
            var fitter = bg.gameObject.AddComponent<AspectRatioFitter>();
            fitter.aspectMode = AspectRatioFitter.AspectMode.EnvelopeParent;
            fitter.aspectRatio = 1536f / 2048f;
            bg.pivot = new Vector2(.5f, .42f);
            Ambient.Add(bg, Ambient.Mode.Pulse, .012f, .35f);   // slow "breathing" of the jungle

            var safe = Panel("Home Safe Area", root, Color.clear, Vector2.zero, Vector2.one);
            safe.gameObject.AddComponent<ScreenSafeArea>();

            // Player chip (level, XP, stars) and cloud status chip.
            var playerChip = UiKit.Panel("Player Chip", safe, Color.white, new Vector2(.02f, .87f), new Vector2(.4f, .975f), Jungle.Get("plate_brown"), 1.3f);
            homeProgress = UiKit.Label("", playerChip, 20, new Vector2(.05f, .38f), new Vector2(.95f, .95f), true, LightText);
            UiKit.Bar("XP Bar", playerChip, new Vector2(.05f, .1f), new Vector2(.95f, .36f), "bar_yellow", out xpFill);
            var cloudChip = UiKit.Panel("Cloud Chip", safe, Color.white, new Vector2(.6f, .87f), new Vector2(.98f, .975f), Jungle.Get("plate_brown"), 1.3f);
            cloudChip.GetComponent<Image>().raycastTarget = true;
            var chipButton = cloudChip.gameObject.AddComponent<Button>();
            chipButton.targetGraphic = cloudChip.GetComponent<Image>();
            chipButton.onClick.AddListener(() => OpenOverlay(profileOverlay));
            cloudChip.gameObject.AddComponent<ButtonFeedback>();
            UiKit.Picture("Cloud Icon", "icon_upgrade", cloudChip, new Vector2(.02f, .08f), new Vector2(.16f, .92f));
            cloudChipText = UiKit.Label("", cloudChip, 17, new Vector2(.18f, .08f), new Vector2(.97f, .92f), true, LightText);
            // Gold (Vàng) under the level/XP chip: gold buys items, XP gives levels, stars rate stages.
            homeGold = GoldCounter.Create(safe, new Vector2(.02f, .785f), new Vector2(.16f, .86f), 22);

            // Shop entrance: a little market stall on the left side of the jungle.
            var shopButton = UiKit.IconButton("icon_play", safe, new Vector2(.06f, .37f), new Vector2(.19f, .62f), () => OpenShop(ShopUI.Tab.Items), "Tiệm đồ");
            var stall = shopButton.targetGraphic as Image;
            stall.sprite = ShopArt.Get("shop");
            var stallGlow = ShopWidgets.Glow(shopButton.transform, new Color(1, .85f, .4f, .55f), new Vector2(-.3f, -.25f), new Vector2(1.3f, 1.25f));
            stallGlow.transform.SetAsFirstSibling();
            Ambient.Add(stallGlow, Ambient.Mode.Pulse, .08f, 1.8f);
            Ambient.Add(stall, Ambient.Mode.Bob, 3, 1.6f);

            // Game logo (logo/logo_game.png, prepared by Tools/PrepareLogos.ps1). Falls back to the text title if missing.
            var logoSprite = Branding.Logo;
            if (logoSprite != null)
            {
                var logo = UiKit.Panel("Game Logo", safe, Color.white, new Vector2(.3f, .6f), new Vector2(.7f, .975f), logoSprite).GetComponent<Image>();
                logo.preserveAspect = true;
                Ambient.Add(logo, Ambient.Mode.Bob, 4, .9f);
            }
            else
            {
                var leaf = UiKit.Picture("Title Leaf", "header_leaf", safe, new Vector2(.26f, .6f), new Vector2(.74f, .9f));
                Ambient.Add(leaf, Ambient.Mode.Sway, 1.2f, .8f);
                var title = UiKit.Label("ĐẢO TRI THỨC", leaf.transform, 54, new Vector2(.12f, .3f), new Vector2(.88f, .84f), true, Color.white, TextAnchor.MiddleCenter);
                UiKit.AddOutline(title, new Color32(22, 60, 12, 255), 3);
            }

            var play = UiKit.IconButton("big_play", safe, new Vector2(.43f, .355f), new Vector2(.57f, .6f), () => OpenOverlay(levelSelect));
            Ambient.Add(play.transform.GetChild(0), Ambient.Mode.Pulse, .035f, 2.4f);
            var playCaption = UiKit.Label("CHƠI NGAY", safe, 26, new Vector2(.38f, .305f), new Vector2(.62f, .355f), true, Color.white, TextAnchor.MiddleCenter);
            UiKit.AddOutline(playCaption, new Color(0, 0, 0, .65f), 2);
            UiKit.TextButton("Bảo tàng sinh vật 3D", safe, new Vector2(.34f, .205f), new Vector2(.66f, .3f), OpenMuseum, ButtonStyle.Orange, 26);

            homeNotice = UiKit.Label("", safe, 19, new Vector2(.05f, .155f), new Vector2(.95f, .2f), true, Color.white, TextAnchor.MiddleCenter);
            UiKit.AddOutline(homeNotice, new Color(0, 0, 0, .7f), 1.5f);

            float[] xs = { .27f, .37f, .47f, .57f, .67f };
            UiKit.IconButton("icon_settings", safe, new Vector2(xs[0], .055f), new Vector2(xs[0] + .062f, .145f), () => OpenOverlay(settingsOverlay), "Cài đặt");
            homeSound = UiKit.IconButton("icon_sound", safe, new Vector2(xs[1], .055f), new Vector2(xs[1] + .062f, .145f), ToggleSound, "Âm thanh");
            UiKit.IconButton("icon_faq", safe, new Vector2(xs[2], .055f), new Vector2(xs[2] + .062f, .145f), () =>
                homeNotice.text = "Trả lời đúng để vượt thử thách, rồi đánh boss bằng câu hỏi khó hơn. Thắng boss mới mở màn tiếp và mở sinh vật trong bảo tàng.", "Cách chơi");
            UiKit.IconButton("icon_prize", safe, new Vector2(xs[3], .055f), new Vector2(xs[3] + .062f, .145f), OpenAchievements, "Thành tích");
            UiKit.IconButton("icon_upgrade", safe, new Vector2(xs[4], .055f), new Vector2(xs[4] + .062f, .145f), () => OpenOverlay(profileOverlay), "Hồ sơ");
        }

        private void OpenMuseum()
        {
            SaveSettings();
            SceneManager.LoadScene(MuseumScene);
        }

        private void OpenOverlay(GameObject overlay)
        {
            if (overlay == profileOverlay) RefreshProfile();
            overlay.SetActive(true);
            ClearSelection();
        }

        private void CloseOverlay(GameObject overlay)
        {
            overlay.SetActive(false);
            ClearSelection();
        }

        private void ShowHome()
        {
            ClearAnswerBubble();
            StopAllCoroutines();
            phase = Phase.Home;
            paused = started = animating = false;
            StopTimer(true);
            if (quickBar != null) quickBar.Show(false);
            HideHintBook();
            StartRoundItems();
            pauseOverlay.SetActive(false);
            musicSource.Stop();
            effectSource.Stop();
            guide.SetActive(false);
            resultOverlay.SetActive(false);
            home.SetActive(true);
            RefreshHome();
            homeNotice.text = ProgressRules.AllCleared(ReadBestStars())
                ? "Em đã hoàn thành cả 6 màn! Chơi lại để giành thêm sao nhé."
                : "Bấm CHƠI NGAY để chọn màn. Thắng boss để mở sinh vật trong bảo tàng!";
            ShowRefundNotice();
            UpdateCloudChip();
            ClearSelection();
        }

        private void OnSaveChanged()
        {
            if (home != null && home.activeSelf) RefreshHome();
        }

        private void RefreshHome()
        {
            var best = ReadBestStars();
            int completed = 0, totalStars = 0;
            for (int i = 0; i < StageCount; i++)
            {
                totalStars += best[i];
                if (best[i] > 0) completed++;
                for (int s = 0; s < 3; s++) stageStars[i, s].sprite = Jungle.Get(s < best[i] ? "star" : "star_gray");
                bool unlocked = ProgressRules.IsUnlocked(best, i, StageCount);
                stageButtons[i].interactable = unlocked;
                stageLocks[i].SetActive(!unlocked);
                stageBadges[i].sprite = Jungle.Get(unlocked ? "dot_on" : "dot_off");
                stageStatus[i].text = !unlocked ? "Thắng màn " + i + " để mở"
                    : best[i] > 0 ? "Chơi lại • Kỷ lục " + SaveData.BestScore(i)
                    : i != BoatStage && Checkpoint(i) > 0 ? "Tiếp tục: đấu boss"
                    : "Chơi ngay!";
            }
            int totalXp = ProgressRules.TotalXp(best);
            homeProgress.text = "Cấp " + ProgressRules.Level(totalXp) + " • " + totalXp + " XP • " + totalStars + "/" + StageCount * 3 + " sao • " + completed + "/" + StageCount + " màn";
            UiKit.SetBar(xpFill, (totalXp % ProgressRules.XpPerLevel) / (float)ProgressRules.XpPerLevel);
        }

        private void UpdateCloudChip()
        {
            if (cloudChipText == null) return;
            var cloud = CloudSync.Instance;
            cloudChipText.text = cloud.SignedIn || cloud.Status != CloudSync.State.SignedOut ? cloud.StatusText : "Chưa đăng nhập • Bấm để tạo hồ sơ";
            cloudChipText.color = cloud.Status == CloudSync.State.Offline || cloud.Status == CloudSync.State.Error ? new Color32(255, 196, 150, 255) : (Color32)LightText;
            if (profileStatus != null) profileStatus.text = cloud.StatusText;
            if (profileOverlay != null && profileOverlay.activeSelf) RefreshProfileButtons();
            RefreshCloudPanel();
        }

        // ================================================================ level select

        private void BuildLevelSelect(Transform canvas)
        {
            var safe = UiKit.Overlay("Level Select", canvas, .55f);
            levelSelect = safe.parent.gameObject;
            var paper = UiKit.Card("Level Card", safe, new Vector2(.06f, .03f), new Vector2(.94f, .94f), "Chọn màn", out _);
            UiKit.IconButton("icon_close", paper.parent, new Vector2(.905f, .82f), new Vector2(.975f, .96f), () => CloseOverlay(levelSelect));
            var mapShop = UiKit.IconButton("icon_play", paper.parent, new Vector2(.02f, .82f), new Vector2(.1f, .97f), () => OpenShop(ShopUI.Tab.Items));
            ((Image)mapShop.targetGraphic).sprite = ShopArt.Get("shop");
            for (int i = 0; i < StageCount; i++)
            {
                int col = i % 3, row = i / 3;
                float x = .035f + col * .315f, y = row == 0 ? .51f : .04f;
                var tile = UiKit.Panel("Stage Tile " + (i + 1), paper, Color.white, new Vector2(x, y), new Vector2(x + .3f, y + .45f), Jungle.Get("tile"), 2.6f);
                var image = tile.GetComponent<Image>();
                image.raycastTarget = true;
                var button = tile.gameObject.AddComponent<Button>();
                button.targetGraphic = image;
                var colors = button.colors;
                colors.disabledColor = new Color(.72f, .72f, .72f, 1);
                button.colors = colors;
                int stage = i;
                button.onClick.AddListener(() => SelectStage(stage));
                tile.gameObject.AddComponent<ButtonFeedback>();
                stageButtons[i] = button;
                stageBadges[i] = UiKit.Picture("Badge", "dot_on", tile, new Vector2(.04f, .58f), new Vector2(.24f, .95f));
                var number = UiKit.Label((i + 1).ToString(), stageBadges[i].transform, 30, Vector2.zero, Vector2.one, true, Color.white, TextAnchor.MiddleCenter);
                UiKit.AddOutline(number, new Color(0, 0, 0, .5f), 1.5f);
                UiKit.Label(stages[i].title, tile, 22, new Vector2(.27f, .7f), new Vector2(.96f, .95f), true, UiKit.Title);
                UiKit.Label(StageActivities[i], tile, 17, new Vector2(.27f, .52f), new Vector2(.96f, .7f), false, UiKit.InkSoft);
                for (int s = 0; s < 3; s++)
                {
                    float sx = .07f + s * .14f;
                    stageStars[i, s] = UiKit.Picture("Star", "star_gray", tile, new Vector2(sx, .27f + (s == 1 ? .03f : 0)), new Vector2(sx + .13f, .5f + (s == 1 ? .03f : 0)));
                }
                stageStatus[i] = UiKit.Label("", tile, 18, new Vector2(.06f, .05f), new Vector2(.95f, .26f), true, UiKit.Ink, TextAnchor.MiddleCenter);
                var lockImage = UiKit.Picture("Lock", "lock", tile, new Vector2(.7f, .24f), new Vector2(.92f, .5f));
                lockImage.preserveAspect = true;
                lockImage.color = new Color(1, 1, 1, .8f);
                stageLocks[i] = lockImage.gameObject;
            }
            levelSelect.SetActive(false);
        }

        // ================================================================ settings

        private void BuildSettings(Transform canvas)
        {
            var safe = UiKit.Overlay("Settings Overlay", canvas);
            settingsOverlay = safe.parent.gameObject;
            var paper = UiKit.Card("Settings Card", safe, new Vector2(.17f, .04f), new Vector2(.83f, .94f), "Cài đặt", out _);
            VolumeSlider("Nhạc nền", paper, .7f, musicVolume, v => musicVolume = v);
            VolumeSlider("Hiệu ứng âm thanh", paper, .5f, effectsVolume, v => effectsVolume = v);
            previewMusicButton = UiKit.TextButton("Nghe thử nhạc", paper, new Vector2(.06f, .33f), new Vector2(.48f, .46f), () =>
            {
                if (musicSource.isPlaying) musicSource.Stop(); else { musicSource.clip = forestMusic; musicSource.Play(); }
                SetButtonText(previewMusicButton, musicSource.isPlaying ? "Dừng nghe thử" : "Nghe thử nhạc");
            }, ButtonStyle.Blue, 22);
            UiKit.TextButton("Thử âm báo", paper, new Vector2(.52f, .33f), new Vector2(.94f, .46f), () => { effectSource.Stop(); effectSource.PlayOneShot(correctClip); }, ButtonStyle.Blue, 22);
            var motionLabel = UiKit.Label("Giảm chuyển động (tắt rung, hạt, nhấp nháy)", paper, 21, new Vector2(.07f, .2f), new Vector2(.66f, .31f), true);
            motionLabel.color = UiKit.Ink;
            motionToggle = UiKit.Picture("Motion Toggle", reduceMotion ? "toggle_on" : "toggle_off", paper, new Vector2(.68f, .2f), new Vector2(.93f, .31f));
            motionToggle.raycastTarget = true;
            motionButton = motionToggle.gameObject.AddComponent<Button>();
            motionButton.targetGraphic = motionToggle;
            motionButton.onClick.AddListener(() =>
            {
                reduceMotion = !reduceMotion;
                UiMotion.Reduced = reduceMotion;
                UpdateMotionLabel();
                SaveSettings();
            });
            motionToggle.gameObject.AddComponent<ButtonFeedback>();
            UiKit.TextButton("Xong", paper, new Vector2(.05f, .05f), new Vector2(.33f, .18f), CloseSettings);
            // Storage & sync (backend + Adafruit IO cloud). The home screen keeps no separate cloud button.
            var cloudButton = UiKit.TextButton("Lưu trữ và đồng bộ dữ liệu", paper, new Vector2(.36f, .05f), new Vector2(.95f, .18f), () => { CloseSettings(); OpenCloudPanel(); }, ButtonStyle.Blue, 20);
            var cloudLabel = cloudButton.GetComponentInChildren<Text>().rectTransform;
            cloudLabel.anchorMin = new Vector2(.17f, cloudLabel.anchorMin.y);
            var cloudPic = UiKit.Picture("Cloud", "cloud_2", cloudButton.transform, new Vector2(.03f, .14f), new Vector2(.17f, .86f));
            cloudPic.preserveAspect = true;
            cloudPic.color = new Color(.85f, .95f, 1f);
            cloudPic.raycastTarget = false;
            settingsOverlay.SetActive(false);
        }

        private void VolumeSlider(string title, Transform parent, float y, float value, Action<float> changed)
        {
            var label = UiKit.Label(title + ": " + Mathf.RoundToInt(value * 100) + "%", parent, 23, new Vector2(.07f, y + .07f), new Vector2(.93f, y + .16f), true);
            var track = UiKit.Bar(title + " Slider", parent, new Vector2(.1f, y), new Vector2(.9f, y + .065f), "bar_green", out var fill);
            track.GetComponent<Image>().raycastTarget = true;
            var handleArea = Panel("Handle Area", track, Color.clear, new Vector2(.02f, 0), new Vector2(.98f, 1));
            var handle = UiKit.Panel("Handle", handleArea, Color.white, Vector2.zero, Vector2.one, Jungle.Get("star"));
            handle.GetComponent<Image>().preserveAspect = true;
            handle.sizeDelta = new Vector2(46, 30);
            var slider = track.gameObject.AddComponent<Slider>();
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

        private void UpdateMotionLabel() => motionToggle.sprite = Jungle.Get(reduceMotion ? "toggle_on" : "toggle_off");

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
            ClearSelection();
        }

        // ================================================================ profile & cloud sync

        private void BuildProfile(Transform canvas)
        {
            var safe = UiKit.Overlay("Profile Overlay", canvas);
            profileOverlay = safe.parent.gameObject;
            var paper = UiKit.Card("Profile Card", safe, new Vector2(.12f, .02f), new Vector2(.88f, .95f), "Hồ sơ & đồng bộ", out _);
            UiKit.IconButton("icon_close", paper.parent, new Vector2(.9f, .82f), new Vector2(.97f, .96f), () => CloseOverlay(profileOverlay));
            UiKit.Label("Lưu tiến độ lên máy chủ để chơi tiếp trên máy khác. Không cần email; chỉ lưu tên đăng nhập, tên hiển thị và tiến độ chơi. Nên nhờ bố mẹ hoặc thầy cô cùng tạo hồ sơ.", paper, 18, new Vector2(.05f, .82f), new Vector2(.95f, .97f), false, UiKit.InkSoft, TextAnchor.MiddleCenter);
            Field("Máy chủ", paper, .7f, out serverField, "http://192.168.1.x:8000", false, 120);
            Field("Tên đăng nhập", paper, .58f, out userField, "vd: be_an (chữ thường, số, _)", false, 20);
            Field("Mật khẩu", paper, .46f, out passwordField, "ít nhất 6 ký tự", true, 64);
            Field("Tên hiển thị", paper, .34f, out nameField, "khi tạo hồ sơ mới (không bắt buộc)", false, 24);
            loginButton = UiKit.TextButton("Đăng nhập", paper, new Vector2(.04f, .17f), new Vector2(.27f, .3f), () => DoAuth(false), ButtonStyle.Green, 22);
            registerButton = UiKit.TextButton("Tạo hồ sơ", paper, new Vector2(.28f, .17f), new Vector2(.51f, .3f), () => DoAuth(true), ButtonStyle.Orange, 22);
            syncButton = UiKit.TextButton("Đồng bộ ngay", paper, new Vector2(.52f, .17f), new Vector2(.75f, .3f), () => { SaveServer(); CloudSync.Instance.SyncNow(); }, ButtonStyle.Blue, 22);
            logoutButton = UiKit.TextButton("Đăng xuất", paper, new Vector2(.76f, .17f), new Vector2(.96f, .3f), () => CloudSync.Instance.Logout(RefreshProfile), ButtonStyle.Gray, 22);
            profileStatus = UiKit.Label("", paper, 20, new Vector2(.05f, .03f), new Vector2(.95f, .16f), true, UiKit.Title, TextAnchor.MiddleCenter);
            profileOverlay.SetActive(false);
        }

        private void Field(string caption, Transform parent, float y, out InputField field, string hint, bool password, int limit)
        {
            UiKit.Label(caption, parent, 21, new Vector2(.05f, y), new Vector2(.27f, y + .1f), true);
            field = UiKit.Input(parent, new Vector2(.28f, y), new Vector2(.95f, y + .1f), hint, password, limit);
        }

        private void RefreshProfile()
        {
            var cloud = CloudSync.Instance;
            serverField.text = cloud.ServerUrl;
            if (cloud.SignedIn) { userField.text = cloud.Username; nameField.text = cloud.DisplayName; }
            passwordField.text = "";
            profileStatus.text = cloud.StatusText;
            RefreshProfileButtons();
        }

        private void RefreshProfileButtons()
        {
            var cloud = CloudSync.Instance;
            bool busy = cloud.Status == CloudSync.State.Syncing;
            loginButton.interactable = registerButton.interactable = !busy;
            syncButton.interactable = cloud.SignedIn && !busy;
            logoutButton.interactable = cloud.SignedIn && !busy;
        }

        private void SaveServer()
        {
            if (!string.IsNullOrWhiteSpace(serverField.text)) CloudSync.Instance.ServerUrl = serverField.text;
        }

        private void DoAuth(bool register)
        {
            SaveServer();
            string user = userField.text.Trim().ToLowerInvariant(), pass = passwordField.text;
            if (user.Length < 3) { profileStatus.text = "Nhập tên đăng nhập (ít nhất 3 ký tự)."; return; }
            if (pass.Length < 6) { profileStatus.text = "Mật khẩu cần ít nhất 6 ký tự."; return; }
            Action<bool, string> done = (ok, message) =>
            {
                profileStatus.text = message;
                passwordField.text = "";
                if (ok) RefreshHome();
            };
            if (register) CloudSync.Instance.Register(user, pass, nameField.text, done);
            else CloudSync.Instance.Login(user, pass, done);
        }

        // ================================================================ achievements

        private void BuildAchievements(Transform canvas)
        {
            var safe = UiKit.Overlay("Achievements Overlay", canvas);
            achievementsOverlay = safe.parent.gameObject;
            var paper = UiKit.Card("Achievements Card", safe, new Vector2(.15f, .03f), new Vector2(.85f, .94f), "Thành tích", out _);
            UiKit.IconButton("icon_close", paper.parent, new Vector2(.9f, .82f), new Vector2(.97f, .96f), () => CloseOverlay(achievementsOverlay));
            achievementsText = UiKit.Label("", paper, 21, new Vector2(.06f, .05f), new Vector2(.94f, .95f));
            achievementsText.alignment = TextAnchor.UpperLeft;
            achievementsText.resizeTextMinSize = 14;
            achievementsOverlay.SetActive(false);
        }

        private void OpenAchievements()
        {
            var best = ReadBestStars();
            var sb = new StringBuilder();
            for (int i = 0; i < StageCount; i++)
                sb.Append("Màn ").Append(i + 1).Append(" — ").Append(stages[i].title).Append(": ").Append(best[i]).Append("/3 sao • kỷ lục ").Append(SaveData.BestScore(i)).Append('\n');
            long right = SaveData.Correct, wrong = SaveData.Wrong;
            long total = right + wrong;
            sb.Append("\nĐã trả lời ").Append(total).Append(" câu: đúng ").Append(right).Append(", sai ").Append(wrong);
            if (total > 0) sb.Append(" (").Append(Mathf.RoundToInt(100f * right / total)).Append("% đúng)");
            int creatures = 0;
            for (int i = 0; i < SaveData.CreatureIds.Length; i++) if (SaveData.IsCreatureUnlocked(i)) creatures++;
            sb.Append("\nSinh vật trong bảo tàng: ").Append(creatures).Append("/").Append(SaveData.CreatureIds.Length);
            sb.Append(" • Hình vẽ được nhận ra: ").Append(SaveData.Drawings);
            var badges = SaveData.Badges();
            sb.Append("\nHuy hiệu (").Append(badges.Count).Append("): ");
            sb.Append(badges.Count == 0 ? "chưa có — thắng một màn để nhận huy hiệu đầu tiên!" : string.Join(", ", badges.ConvertAll(BadgeName)));
            achievementsText.text = sb.ToString();
            OpenOverlay(achievementsOverlay);
        }

        public static string BadgeName(string id)
        {
            if (id == "island_complete") return "Chinh phục đảo";
            if (id.StartsWith("stage_")) return "Vượt màn " + id.Substring(6);
            if (id.StartsWith("three_stars_")) return "3 sao màn " + id.Substring(12);
            if (id.StartsWith("artist_")) return "Họa sĩ nhí: " + id.Substring(7);
            if (id.StartsWith("quiz_")) return "Nhà thám hiểm: " + id.Substring(5);
            return id;
        }
    }
}
