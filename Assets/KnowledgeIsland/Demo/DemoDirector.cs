#if KI_DEMO || UNITY_EDITOR
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace KnowledgeIsland
{
    // Self-running feature tour used to record the demo video (OBS records the window; ~9.5 minutes).
    // Compiled only into the Editor and into Windows builds made with the extra scripting define KI_DEMO
    // (BuildPlayerOptions.extraScriptingDefines = { "KI_DEMO" }, target StandaloneWindows64). The exe waits for a file
    // demo_go.flag next to it, plays the tour, then writes demo_done.flag. Progress is logged to demo_log.txt.
    // Normal game builds (APK, release) never contain it. It taps the real buttons of the game (a finger marker shows
    // where), types into the real fields, draws on the real board and shows short captions.
    public sealed class DemoDirector : MonoBehaviour
    {
        private const BindingFlags All = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Static;
        public static DemoDirector Instance { get; private set; }
        public static string Step = "", Errors = "";
        private static string folder;
        private static bool waitForGo;

        private RectTransform overlay, finger, ripple, captionBox;
        private Image cover, rippleImage;
        private CanvasGroup coverGroup, captionGroup;
        private Text coverTitle, coverSub, caption;
        private float captionUntil;
        private const float CaptionHeight = 42;
        private StreamWriter log;
        private float started;

        // A held-out (test split) Quick, Draw! crocodile that the game's CNN recognizes (ML/data/raw, key 6040778528784384).
        private static readonly int[][][] Crocodile =
        {
            new[] { new[] { 0,6,11,34,38,48,55,64,67,93,110,132,135,140,147,155,155,153 }, new[] { 41,37,39,31,34,31,34,32,36,31,34,29,32,19,16,21,30,31 } },
            new[] { new[] { 154,214,220,229,239,238,213,170,250,254,254,238,2 }, new[] { 32,17,3,0,11,18,29,40,38,42,49,58,62 } },
            new[] { new[] { 238,237,222,204,188 }, new[] { 16,21,28,33,32 } },
            new[] { new[] { 206,228,231,243,249 }, new[] { 38,32,37,34,38 } },
        };

#if KI_DEMO
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void BeforeFirstScene()
        {
            PlayerPrefs.DeleteAll();   // the tour starts as a brand-new player
            PlayerPrefs.SetString("KnowledgeIsland.Cloud.Server", "http://localhost:8000");
            PlayerPrefs.Save();
            folder = Path.GetFullPath(Path.Combine(Application.dataPath, ".."));
            waitForGo = true;
            Create();
        }
#endif

        // Editor test entry (AgentScripts): runs the tour immediately in Play Mode.
        public static string BeginInEditor()
        {
            folder = Directory.GetCurrentDirectory();
            waitForGo = false;
            if (Instance != null) Destroy(Instance.gameObject);
            Create();
            return "demo started";
        }

        // Editor test entry: only the boat stage (stages 1–5 must already be won in the save).
        private static bool boatOnly;
        public static string BoatOnlyInEditor()
        {
            boatOnly = true;
            string r = BeginInEditor();
            boatOnly = false;
            return r + " (boat only)";
        }

        private static void Create()
        {
            var go = new GameObject("Demo Director");
            DontDestroyOnLoad(go);
            Instance = go.AddComponent<DemoDirector>();
        }

        private void Awake()
        {
            started = Time.realtimeSinceStartup;
            try { log = new StreamWriter(Path.Combine(folder, "demo_log.txt"), false) { AutoFlush = true }; } catch { }
            BuildOverlay();
            Application.runInBackground = true;
            StartCoroutine(boatOnly ? Protect("boat test", Boat()) : Protect("tour", Tour()));
        }

        private void Update()
        {
            float a = captionGroup.alpha, target = Time.realtimeSinceStartup < captionUntil ? 1 : 0;
            captionGroup.alpha = Mathf.MoveTowards(a, target, Time.unscaledDeltaTime * 4);
            if (ripple.gameObject.activeSelf)
            {
                ripple.localScale += Vector3.one * Time.unscaledDeltaTime * 2.6f;
                var c = rippleImage.color; c.a -= Time.unscaledDeltaTime * 2.4f; rippleImage.color = c;
                if (c.a <= 0) ripple.gameObject.SetActive(false);
            }
        }

        private void Log(string s)
        {
            string line = $"[{Time.realtimeSinceStartup - started,7:0.0}s] {s}";
            Debug.Log("[Demo] " + line);
            log?.WriteLine(line);
        }

        // ================================================================ the tour
        private IEnumerator Tour()
        {
            if (waitForGo)
            {
                string flag = Path.Combine(folder, "demo_go.flag");
                Log("waiting for " + flag);
                while (!File.Exists(flag)) yield return null;
                try { File.Delete(flag); } catch { }
            }
            Log("go");
            // Title card, then restart the scene so the real start-up screen (logo + loading bar) is filmed.
            coverGroup.alpha = 1;
            coverTitle.text = "ĐẢO TRI THỨC";
            coverSub.text = "Video giới thiệu chức năng\nGame học toán 2D cho học sinh 6 – 13 tuổi";
            yield return Wait(4.5f);
            var shown = typeof(LoadingScreen).GetField("shown", All);
            if (shown != null) shown.SetValue(null, false);
            SceneManager.LoadScene("ForestBridge");
            yield return null; yield return null;
            coverTitle.text = coverSub.text = "";
            yield return Fade(coverGroup, 0, .5f);
            yield return Wait(3.4f);

            yield return Protect("home", HomeTour());
            yield return Protect("profile", Profile());
            yield return Protect("stage 1", Stage1());
            yield return Protect("shop", ShopTour());
            yield return Protect("stage 2", Stage2());
            yield return Protect("stage 3", Stage3());
            yield return Protect("skin", BuySkin());
            yield return Protect("stage 4", OtherStage(3, "Màn 4 – Cuộc tấn công của bầy kiến: mỗi câu đúng đẩy lùi đàn kiến. Đồng hồ đếm ngược 30 giây.",
                "Boss Kiến chúa: đàn kiến bò dần lại chính là đồng hồ của câu hỏi.", true));
            yield return Protect("stage 5", OtherStage(4, "Màn 5 – Bầy chim hung ác: 4 đáp án, câu hỏi khó hơn. Trả lời đúng để đuổi chim.",
                "Boss Kền kền mẹ: bay cao, 6 máu – boss khó nhất của trò chơi.", true));
            yield return Protect("stage 6", Boat());
            yield return Protect("achievements", Achievements());
            yield return Protect("museum", Museum());
            yield return Protect("settings", SettingsAndCloud());
            yield return Protect("outro", Outro());
            Log("DONE" + (Errors.Length > 0 ? " with errors: " + Errors : " without errors"));
            try { File.WriteAllText(Path.Combine(folder, "demo_done.flag"), Errors.Length > 0 ? Errors : "ok"); } catch { }
        }

        private IEnumerator HomeTour()
        {
            yield return WaitUntil(() => Screen() != null && Active("home"), 15, "home");
            Say("Trang chính: cấp độ – XP – sao, số vàng, trạng thái đồng bộ và các nút chức năng.", 5);
            yield return Wait(5.5f);
            yield return Tap(ByText("Cách chơi"));
            Say("Cách chơi: trả lời đúng để vượt thử thách, rồi đánh boss bằng câu hỏi khó hơn.", 4.5f);
            yield return Wait(4.5f);
        }

        private IEnumerator Profile()
        {
            yield return Tap(ByText("Hồ sơ"));
            yield return WaitUntil(() => Active("profileOverlay"), 5, "profile");
            Say("Hồ sơ: tạo tài khoản bằng tên đăng nhập + mật khẩu (không cần email) để lưu tiến độ lên máy chủ.", 6);
            yield return Wait(1.5f);
            string user = "demo" + DateTime.Now.ToString("ddHHmm");
            yield return Type(Get<InputField>("userField"), user);
            yield return Type(Get<InputField>("passwordField"), "demo1234");
            yield return Type(Get<InputField>("nameField"), "Bé Na");
            yield return Tap(ByText("Tạo hồ sơ"));
            yield return WaitUntil(() => CloudSync.Instance.SignedIn, 15, "sign in");
            Log("signed in as " + user);
            Say("Đã tạo hồ sơ và đăng nhập – từ giờ tiến độ tự đồng bộ lên máy chủ (Docker) và Adafruit IO.", 4.5f);
            yield return Wait(4f);
            yield return Tap(CloseIn(Get<GameObject>("profileOverlay")));
            yield return Wait(.8f);
        }

        private IEnumerator Stage1()
        {
            yield return OpenStage(0, "Bản đồ 6 màn chơi: thắng màn trước mới mở màn sau. Bắt đầu với màn 1!");
            yield return Guide("Màn 1 – Cây cầu trong rừng: mỗi câu đúng lắp thêm một tấm ván. Mỗi câu có 25 giây.");
            yield return Round(new Plan
            {
                bossLine = "Boss Cá sấu: trả lời đúng để tấn công, sai thì bị cá sấu phản công. Cá sấu há miệng là sắp hết giờ!",
            });
            yield return Result("Thắng màn! Sao tính theo tỉ lệ đúng ngay lần đầu, cộng XP và vàng. Thắng boss mở sinh vật trong bảo tàng.");
            yield return WaitUntil(() => Active("shopIntro"), 12, "shop intro");
            yield return Wait(.6f);
            Say("Lần đầu thắng màn 1, Bác Cú giới thiệu Tiệm đồ: đổi vàng lấy vật phẩm hỗ trợ.", 5);
            yield return Wait(5.5f);
            yield return Tap(ByText("Đến Tiệm đồ"));
        }

        private IEnumerator ShopTour()
        {
            var shop = Get<ShopUI>("shop");
            yield return WaitUntil(() => shop != null && shop.gameObject.activeInHierarchy, 6, "shop open");
            yield return Wait(1f);
            Say("Tiệm đồ: 5 vật phẩm hỗ trợ. Chọn món, chỉnh số lượng bằng nút − / + rồi bấm Mua.", 5.5f);
            yield return Wait(2f);
            Transform t = shop.transform;
            yield return Tap(CardOf("Sách thông thái", t));
            yield return Wait(1.2f);
            yield return Tap(ByText("+", t));
            yield return Tap(ByText("+", t));
            yield return Wait(.6f);
            yield return Tap(ByTextStart("Mua ", t));
            yield return WaitUntil(() => ByText("Đồng ý", t) != null, 4, "confirm");
            Say("Hộp xác nhận hiện giá; máy chủ kiểm tra lại giá và số dư (chống gian lận).", 4);
            yield return Wait(2f);
            yield return Tap(ByText("Đồng ý", t));
            yield return Wait(2.5f);
            yield return Tap(CardOf("Khiên bảo vệ", t));
            yield return Wait(.8f);
            for (int i = 0; i < 2; i++) { var minus = ByText("−", t); if (minus != null && minus.interactable) yield return Tap(minus, .2f); }
            yield return Tap(ByTextStart("Mua ", t));
            yield return WaitUntil(() => ByText("Đồng ý", t) != null, 4, "confirm");
            yield return Tap(ByText("Đồng ý", t));
            yield return Wait(2.2f);
            yield return Tap(ByText("Trang phục", t));
            Say("6 trang phục cho nhân vật, xem trước bằng các tư thế. Chiến binh rồng chỉ mở khi thắng boss cuối.", 5.5f);
            yield return Wait(1.5f);
            yield return Tap(CardOf("Hộ vệ rừng xanh", t));
            yield return Wait(1f);
            yield return Tap(ByText("Chạy", t));
            yield return Wait(1.5f);
            yield return Tap(ByText("Thắng", t));
            yield return Wait(2f);
            yield return Tap(ByText("Túi đồ", t));
            Say("Túi đồ: những món đã mua, dùng được ngay trong màn chơi.", 3.5f);
            yield return Wait(3.5f);
            yield return Tap(CloseIn(t.gameObject));
            yield return Wait(1f);
        }

        private IEnumerator Stage2()
        {
            yield return NextStage(1);
            yield return Guide("Màn 2 – Phá bụi rậm mở đường. Thử trả lời sai để xem game giúp đỡ thế nào.");
            yield return Round(new Plan
            {
                wrongAt = 1, wrongCount = 2,
                pauseAt = 2,
                itemAt = 3, item = "book",
                bossItem = "shield",
                bossLine = "Boss Nhện giăng tơ che đáp án: chạm vào mạng nhện để xé rồi mới chọn được.",
            });
            yield return Result("Hoàn thành màn 2!");
        }

        private IEnumerator Stage3()
        {
            yield return NextStage(2);
            yield return Guide("Màn 3 – Đu dây giữa các cây: 20 giây mỗi câu.");
            yield return Round(new Plan { bossLine = "Boss Tinh tinh tinh nghịch: thỉnh thoảng đổi chỗ các đáp án!" });
            yield return Result("Hoàn thành màn 3! Đã có đủ vàng để mua trang phục.");
            yield return Tap(Get<Button>("resultHome"));
            yield return Wait(1.2f);
        }

        private IEnumerator BuySkin()
        {
            yield return Tap(ByText("Tiệm đồ"));
            var shop = Get<ShopUI>("shop");
            yield return WaitUntil(() => shop.gameObject.activeInHierarchy, 6, "shop open");
            Transform t = shop.transform;
            yield return Wait(.8f);
            yield return Tap(ByText("Trang phục", t));
            yield return Wait(.8f);
            yield return Tap(CardOf("Hộ vệ rừng xanh", t));
            yield return Wait(1f);
            if (!CurrencyManager.CanAfford(450)) { Log("not enough gold for the outfit: " + CurrencyManager.Gold); }
            else
            {
                Say("Mua trang phục Hộ vệ rừng xanh (450 vàng) rồi trang bị cho nhân vật.", 5);
                yield return Tap(ByText("Mua", t));
                yield return WaitUntil(() => ByText("Đồng ý", t) != null, 4, "confirm");
                yield return Wait(1f);
                yield return Tap(ByText("Đồng ý", t));
                yield return Wait(2.5f);
                yield return Tap(ByText("Trang bị", t));
                yield return Wait(2f);
            }
            yield return Tap(CloseIn(t.gameObject));
            yield return Wait(1f);
        }

        private IEnumerator OtherStage(int stage, string intro, string boss, bool next)
        {
            if (Active("resultOverlay")) yield return NextStage(stage);
            else yield return OpenStage(stage, null);
            yield return Guide(intro);
            yield return Round(new Plan { bossLine = boss, itemAt = stage == 3 ? 1 : -1, item = "book" });
            yield return Result(stage == 4 ? "Đã thắng cả 5 boss! Còn màn 6 – chèo thuyền." : "Hoàn thành màn " + (stage + 1) + "!");
        }

        private IEnumerator Boat()
        {
            yield return NextStage(5);
            yield return Guide("Màn 6 – Chèo thuyền vượt sông: đổi làn để né đá, khúc gỗ và nhặt phao có đáp án đúng.");
            Say("Vuốt trái/phải (hoặc phím mũi tên) để đổi làn. Đâm vào vật cản hay nhặt phao sai sẽ mất tim.", 6);
            for (int attempt = 1; attempt <= 3; attempt++)
            {
                yield return Steer();
                yield return WaitUntil(() => Active("resultOverlay"), 30, "boat result");
                var stars = (int[])typeof(ForestBridgeScreen).GetMethod("ReadBestStars", All).Invoke(Screen(), null);
                Log("boat attempt " + attempt + ": stars=" + stars[5]);
                if (stars[5] > 0) break;
                if (attempt == 3) throw new Exception("boat stage not won");
                yield return Wait(2.5f);
                yield return Tap(Get<Button>("resultPrimary"));   // "Chơi lại"
                yield return WaitUntil(() => Active("guide"), 8, "boat guide");
                yield return Wait(.8f);
                yield return Tap(Get<Button>("guidePrimary"));
            }
            yield return Result("Về đích! Đã hoàn thành cả 6 màn – mở khóa trang phục Chiến binh rồng.");
            yield return Wait(1f);
            yield return Tap(Get<Button>("resultHome"));
            yield return Wait(1.5f);
        }

        // Autopilot for the boat: hazards are rocks/logs and wrong buoys; the boat sits at y = .14 and is hit within ±.075.
        private IEnumerator Steer()
        {
            var screen = Screen();
            var objType = screen.GetType().GetNestedType("BoatObject", All);
            var move = screen.GetType().GetMethod("MoveLane", All);
            FieldInfo fAlive = objType.GetField("alive"), fPassed = objType.GetField("passed"), fY = objType.GetField("y"),
                fLane = objType.GetField("lane"), fCell = objType.GetField("cell"), fQ = objType.GetField("questionId");
            float end = Time.realtimeSinceStartup + 240, nextMove = 0;
            var hazard = new float[3];
            while (Time.realtimeSinceStartup < end && !(bool)F("boatEnded") && !Active("resultOverlay"))
            {
                if ((bool)F("paused") || Active("guide")) { yield return null; continue; }
                var list = (IList)F("boatObjects");
                int qid = (int)F("boatQuestionId"), cur = (int)F("boatLane"), goal = -1;
                float goalY = 9;
                for (int l = 0; l < 3; l++) hazard[l] = 9;
                foreach (var o in list)
                {
                    if (!(bool)fAlive.GetValue(o) || (bool)fPassed.GetValue(o)) continue;
                    float y = (float)fY.GetValue(o);
                    if (y < .05f) continue;
                    int lane = (int)fLane.GetValue(o);
                    var cell = (BoatCell)fCell.GetValue(o);
                    if (cell == BoatCell.Obstacle || cell == BoatCell.Wrong) hazard[lane] = Mathf.Min(hazard[lane], y);
                    else if (cell == BoatCell.Correct && (int)fQ.GetValue(o) == qid && y > .07f && y < goalY) { goalY = y; goal = lane; }
                }
                bool PathClear(int from, int to, float margin)
                {
                    int step = to > from ? 1 : -1;
                    for (int l = from + step; l != to + step; l += step) if (hazard[l] < margin) return false;
                    return true;
                }
                int target = cur;
                if (goal >= 0 && hazard[goal] > goalY && (goal == cur || PathClear(cur, goal, .3f))) target = goal;
                if (hazard[target] < .38f)
                {
                    float bestRoom = hazard[target];
                    for (int l = 0; l < 3; l++)
                        if (l != cur && PathClear(cur, l, .26f) && hazard[l] > bestRoom) { bestRoom = hazard[l]; target = l; }
                }
                if (target != cur && Time.realtimeSinceStartup > nextMove)
                {
                    move.Invoke(screen, new object[] { target > cur ? 1 : -1 });
                    nextMove = Time.realtimeSinceStartup + .12f;
                }
                yield return null;
            }
        }

        private IEnumerator Achievements()
        {
            yield return WaitUntil(() => Active("home"), 6, "home");
            yield return Tap(ByText("Thành tích"));
            yield return WaitUntil(() => Active("achievementsOverlay"), 4, "achievements");
            Say("Thành tích: huy hiệu và thống kê của người chơi.", 4.5f);
            yield return Wait(5f);
            yield return Tap(CloseIn(Get<GameObject>("achievementsOverlay")));
            yield return Wait(.8f);
        }

        private IEnumerator Museum()
        {
            yield return Tap(ByText("Bảo tàng sinh vật 3D"));
            MuseumScreen m = null;
            yield return WaitUntil(() => (m = FindAnyObjectByType<MuseumScreen>()) != null, 10, "museum");
            yield return Wait(1.5f);
            Say("Bảo tàng sinh vật 3D: 5 sinh vật mở khóa khi thắng boss. Xoay, phóng to để quan sát.", 6);
            var orbit = (OrbitCamera)MF(m, "orbit");
            float yaw0 = orbit.Yaw, dist0 = orbit.Distance;
            for (float t = 0; t < 6; t += Time.unscaledDeltaTime)
            {
                orbit.Yaw = yaw0 + 360 * Mathf.SmoothStep(0, 1, t / 6);
                orbit.Distance = dist0 - Mathf.Sin(t / 6 * Mathf.PI) * 1.1f;
                yield return null;
            }
            Say("Mỗi con vật có thông tin khoa học và câu đố nhỏ.", 5);
            yield return Tap(ByText("Điều tiếp ›"));
            yield return Wait(2.2f);
            yield return Tap(ByText("Điều tiếp ›"));
            yield return Wait(2f);
            var quiz = (Quiz)MF(m, "quiz");
            var quizButtons = (Button[])MF(m, "quizButtons");
            if (quiz != null && quizButtons[quiz.Correct] != null && quizButtons[quiz.Correct].isActiveAndEnabled)
            {
                yield return Tap(quizButtons[quiz.Correct]);
                yield return Wait(3f);
            }
            var tiles = (Button[])MF(m, "tiles");
            yield return Tap(tiles[1]);
            Say("Sinh vật chưa mở thì hiện bóng đen và gợi ý boss cần thắng. Ở đây cả 5 con đã mở.", 4.5f);
            yield return Wait(3.5f);
            yield return Tap(tiles[4]);
            yield return Wait(3f);
            yield return Tap(tiles[0]);
            yield return Wait(2f);
            yield return Tap(ByText("Vẽ thử cho máy đoán"));
            yield return Wait(1f);
            Say("Bảng vẽ: bé vẽ con vật, máy chủ nhận diện bằng mạng nơ-ron tích chập (CNN) và phản hồi.", 6);
            yield return Wait(1.5f);
            yield return Draw((DrawingBoard)MF(m, "board"), Crocodile);
            yield return Wait(.8f);
            yield return Tap(ByText("Gửi"));
            var result = (Text)MF(m, "drawResult");
            yield return WaitUntil(() => !(bool)MF(m, "recognizing") && result.text.Length > 0, 15, "recognition");
            Log("recognition: " + result.text.Replace("\n", " | "));
            yield return Wait(5f);
            yield return Tap(CloseIn(((RectTransform)MF(m, "drawOverlay")).gameObject));
            yield return Wait(1f);
            yield return Tap(ByName("Icon icon_prew"));
            yield return WaitUntil(() => Screen() != null && Active("home"), 10, "back home");
            yield return Wait(1.5f);
        }

        private IEnumerator SettingsAndCloud()
        {
            yield return Tap(ByText("Cài đặt"));
            var settings = Get<GameObject>("settingsOverlay");
            yield return WaitUntil(() => settings.activeSelf, 4, "settings");
            Say("Cài đặt: âm lượng nhạc nền và hiệu ứng, nghe thử, chế độ giảm chuyển động.", 5.5f);
            var sliders = settings.GetComponentsInChildren<Slider>();
            if (sliders.Length > 0)
            {
                var s = sliders[0];
                float v0 = s.value;
                for (float t = 0; t < 1.6f; t += Time.unscaledDeltaTime) { s.value = Mathf.Lerp(v0, .45f, t / 1.6f); yield return null; }
                for (float t = 0; t < 1.2f; t += Time.unscaledDeltaTime) { s.value = Mathf.Lerp(.45f, v0, t / 1.2f); yield return null; }
            }
            yield return Tap(ByText("Thử âm báo"));
            yield return Wait(.8f);
            yield return Tap(Get<Button>("motionButton"));
            yield return Wait(1.2f);
            yield return Tap(Get<Button>("motionButton"));
            yield return Wait(1f);
            yield return Tap(ByText("Lưu trữ và đồng bộ dữ liệu"));
            var cloud = Get<GameObject>("cloudOverlay");
            yield return WaitUntil(() => cloud.activeSelf, 4, "cloud panel");
            Say("Lưu trữ và đồng bộ dữ liệu: trạng thái máy chủ game, Adafruit IO Cloud, lần đồng bộ gần nhất.", 6);
            yield return Wait(4.5f);
            yield return Tap(ByText("Kiểm tra kết nối", cloud.transform));
            yield return Wait(3f);
            Say("Đồng bộ ngay: gửi tiến độ lên máy chủ, máy chủ gửi số liệu tóm tắt lên Adafruit IO Dashboard.", 5.5f);
            yield return Tap(ByText("Đồng bộ ngay", cloud.transform));
            yield return Wait(5f);
            yield return Tap(ByText("Khôi phục tiến trình", cloud.transform));
            var restore = Get<GameObject>("restoreOverlay");
            yield return WaitUntil(() => restore.activeSelf, 10, "restore dialog");
            Say("Khôi phục tiến trình: so sánh bản trên máy và bản trên máy chủ trước khi chọn.", 5.5f);
            yield return Wait(5.5f);
            yield return Tap(ByText("Giữ bản trên máy", restore.transform));
            yield return Wait(1f);
            yield return Tap(CloseIn(cloud));
            yield return Wait(1.5f);
        }

        private IEnumerator Outro()
        {
            Say("Tiến độ đã lưu trên máy và trên máy chủ – chơi tiếp được ở thiết bị khác.", 4);
            finger.gameObject.SetActive(false);
            yield return Wait(4.5f);
            coverTitle.text = "ĐẢO TRI THỨC";
            coverSub.text = "6 màn chơi • 5 boss • Tiệm đồ & trang phục • Bảo tàng 3D\nNhận diện hình vẽ bằng CNN • Đồng bộ cloud (Docker + Adafruit IO)\n\nCảm ơn thầy cô và các bạn đã theo dõi!";
            yield return Fade(coverGroup, 1, .8f);
            yield return Wait(7f);
        }

        // ================================================================ rounds
        private sealed class Plan
        {
            public int wrongAt = -1, wrongCount = 0, pauseAt = -1, itemAt = -1;
            public string item, bossItem, bossLine;
        }

        private IEnumerator OpenStage(int stage, string mapLine)
        {
            if (!Active("home")) { yield return Tap(Get<Button>("resultHome")); yield return Wait(1f); }
            yield return Tap(ByName("Icon big_play"));
            yield return WaitUntil(() => Active("levelSelect"), 4, "level select");
            if (mapLine != null) { Say(mapLine, 4.5f); yield return Wait(4f); } else yield return Wait(1.2f);
            yield return Tap(Get<Button[]>("stageButtons")[stage]);
        }

        private IEnumerator NextStage(int stage)
        {
            if (Active("resultOverlay") && Get<Button>("resultPrimary").GetComponentInChildren<Text>().text.Contains("tiếp"))
                yield return Tap(Get<Button>("resultPrimary"));
            else yield return OpenStage(stage, null);
        }

        private IEnumerator Guide(string line)
        {
            yield return WaitUntil(() => Active("guide"), 8, "guide");
            yield return Wait(.5f);
            Say(line, 5.5f);
            yield return Wait(5f);
            yield return Tap(Get<Button>("guidePrimary"));
            yield return Wait(.8f);
        }

        private IEnumerator Result(string line)
        {
            yield return WaitUntil(() => Active("resultOverlay"), 60, "result");
            yield return Wait(1.2f);
            Say(line, 5.5f);
            yield return Wait(6f);
        }

        private bool Ready()
        {
            string ph = F("phase").ToString();
            if (ph != "Learning" && ph != "Boss") return false;
            if ((bool)F("animating") || (bool)F("paused") || Active("guide")) return false;
            var q = F("current") as Question;
            if (q == null) return false;
            var buttons = Get<Button[]>("answerButtons");
            return q.CorrectIndex < buttons.Length && buttons[q.CorrectIndex].interactable;
        }

        private IEnumerator Round(Plan plan)
        {
            int question = 0, wrongDone = 0, bossTurns = 0;
            bool pausedOnce = false, itemUsed = false, bossItemUsed = false;
            float end = Time.realtimeSinceStartup + 300;
            while (Time.realtimeSinceStartup < end)
            {
                if (Active("resultOverlay")) yield break;
                string ph = F("phase").ToString();
                if (Active("guide") && ph == "BossIntro")
                {
                    yield return Wait(.6f);
                    Say(plan.bossLine, 6);
                    yield return Wait(4.5f);
                    yield return Tap(Get<Button>("guidePrimary"));
                    yield return Wait(1f);
                    continue;
                }
                if (!Ready()) { yield return null; continue; }

                if (ph == "Learning" && question == plan.pauseAt && !pausedOnce)
                {
                    pausedOnce = true;
                    yield return Wait(1f);
                    yield return Tap(Get<Button>("pauseButton"));
                    Say("Tạm dừng được bất cứ lúc nào – đồng hồ cũng dừng.", 3.5f);
                    yield return Wait(3.2f);
                    yield return Tap(ByText("Tiếp tục"));
                    yield return Wait(.8f);
                    continue;
                }
                if (ph == "Learning" && question == plan.itemAt && !itemUsed && plan.item != null)
                {
                    itemUsed = true;
                    yield return UseItem(plan.item, "Dùng Sách thông thái từ thanh vật phẩm nhanh: hiện gợi ý cách tính cho câu này.");
                    continue;
                }
                if (ph == "Boss" && !bossItemUsed && plan.bossItem != null)
                {
                    bossItemUsed = true;
                    yield return UseItem(plan.bossItem, "Bật Khiên bảo vệ: chặn một đòn phản công của boss.");
                    continue;
                }

                yield return Wait(ph == "Boss" ? 1.3f : 1.5f);
                if (!Ready()) continue;
                var q = (Question)F("current");
                bool wrong = ph == "Learning" && question == plan.wrongAt && wrongDone < plan.wrongCount;
                int choice = q.CorrectIndex;
                if (wrong)
                {
                    var answers = Get<Button[]>("answerButtons");
                    for (int k = 1; k < q.Options.Length; k++)
                    {
                        int c = (q.CorrectIndex + k) % q.Options.Length;
                        if (answers[c].interactable) { choice = c; break; }
                    }
                    if (choice == q.CorrectIndex) wrong = false;
                }
                var webs = F("webs") as GameObject[];
                for (int guard = 0; webs != null && choice < webs.Length && webs[choice] != null && webs[choice].activeSelf && guard < 12; guard++)
                    yield return Tap(webs[choice].GetComponent<Button>(), .12f);
                if (!Ready()) continue;
                q = (Question)F("current");
                if (!wrong) choice = q.CorrectIndex;
                yield return Tap(Get<Button[]>("answerButtons")[choice], .1f);
                Log($"{ph} q{question}: {q.Prompt} -> {q.Options[choice]}{(wrong ? " (wrong on purpose)" : "")}");
                if (wrong)
                {
                    wrongDone++;
                    if (wrongDone == 1) Say("Trả lời sai hoặc hết giờ đều tính là một lần sai…", 3);
                    if (wrongDone == plan.wrongCount) { yield return Wait(1.2f); Say("…sai lần thứ 2 trong một câu, game hiện gợi ý cách tính (không lộ đáp án).", 5); yield return Wait(4f); }
                }
                else if (ph == "Learning") question++;
                else bossTurns++;
                float wait = Time.realtimeSinceStartup + 2;
                while (Ready() && Time.realtimeSinceStartup < wait) yield return null;
            }
            throw new TimeoutException("round did not finish");
        }

        private IEnumerator UseItem(string id, string line)
        {
            var bar = F("quickBar");
            if (bar == null) yield break;
            var slots = (IList)bar.GetType().GetField("slots", All).GetValue(bar);
            Button button = null;
            foreach (var s in slots)
            {
                var item = (ItemData)s.GetType().GetField("item").GetValue(s);
                var b = (Button)s.GetType().GetField("button").GetValue(s);
                if (item != null && item.id == id && b != null && b.isActiveAndEnabled && b.interactable) button = b;
            }
            if (button == null) { Log("item " + id + " not available"); yield break; }
            Say(line, 5);
            yield return Tap(button);
            yield return Wait(1f);
            var use = ByText("Dùng", ((Component)bar).transform);
            if (use != null) yield return Tap(use);
            yield return Wait(2.5f);
        }

        // ================================================================ drawing
        private IEnumerator Draw(DrawingBoard board, int[][][] strokes)
        {
            var rect = (RectTransform)board.transform;
            var corners = new Vector3[4];
            rect.GetWorldCorners(corners);   // overlay canvas: world = screen
            Vector2 min = corners[0], max = corners[2];
            Vector2 ToScreen(float x, float y)
            {
                // fit the 256 × 256 sketch inside the board with a margin, centred vertically
                float u = (16 + x * .875f) / 256f, v = (96 + y * .875f) / 256f;
                return new Vector2(Mathf.Lerp(min.x, max.x, u), Mathf.Lerp(max.y, min.y, v));
            }
            foreach (var s in strokes)
            {
                var xs = s[0]; var ys = s[1];
                var start = ToScreen(xs[0], ys[0]);
                yield return MoveFinger(start, .35f);
                var e = Ped(start);
                ExecuteEvents.Execute(board.gameObject, e, ExecuteEvents.pointerDownHandler);
                Press(true);
                for (int i = 1; i < xs.Length; i++)
                {
                    Vector2 a = ToScreen(xs[i - 1], ys[i - 1]), b = ToScreen(xs[i], ys[i]);
                    int steps = Mathf.Max(1, Mathf.CeilToInt(Vector2.Distance(a, b) / 9f));
                    for (int k = 1; k <= steps; k++)
                    {
                        var p = Vector2.Lerp(a, b, k / (float)steps);
                        e.position = p;
                        ExecuteEvents.Execute(board.gameObject, e, ExecuteEvents.dragHandler);
                        finger.position = p;
                        yield return null;
                    }
                }
                ExecuteEvents.Execute(board.gameObject, e, ExecuteEvents.pointerUpHandler);
                Press(false);
                yield return Wait(.15f);
            }
        }

        // ================================================================ input helpers
        private PointerEventData Ped(Vector2 p) =>
            new PointerEventData(EventSystem.current) { position = p, pressPosition = p, button = PointerEventData.InputButton.Left, clickCount = 1 };

        private static Vector2 ScreenPos(RectTransform rt)
        {
            var canvas = rt.GetComponentInParent<Canvas>();
            Camera cam = canvas != null && canvas.rootCanvas.renderMode != RenderMode.ScreenSpaceOverlay ? canvas.rootCanvas.worldCamera : null;
            return RectTransformUtility.WorldToScreenPoint(cam, rt.TransformPoint(rt.rect.center));
        }

        private IEnumerator Tap(Component target, float after = .35f)
        {
            if (target == null) throw new Exception("tap target not found");
            var p = ScreenPos((RectTransform)target.transform);
            yield return MoveFinger(p, .45f);
            var go = target.gameObject;
            var e = Ped(p);
            ExecuteEvents.Execute(go, e, ExecuteEvents.pointerEnterHandler);
            ExecuteEvents.Execute(go, e, ExecuteEvents.pointerDownHandler);
            Press(true);
            yield return Wait(.13f);
            ExecuteEvents.Execute(go, e, ExecuteEvents.pointerUpHandler);
            ExecuteEvents.Execute(go, e, ExecuteEvents.pointerClickHandler);
            ExecuteEvents.Execute(go, e, ExecuteEvents.pointerExitHandler);
            Press(false);
            ripple.position = p;
            ripple.localScale = Vector3.one * .5f;
            rippleImage.color = new Color(1, 1, 1, .9f);
            ripple.gameObject.SetActive(true);
            yield return Wait(after);
        }

        private IEnumerator Type(InputField field, string text)
        {
            if (field == null) throw new Exception("input field not found");
            yield return Tap(field, .2f);
            field.text = "";
            foreach (char c in text) { field.text += c; yield return Wait(.09f); }
            yield return Wait(.3f);
        }

        private IEnumerator MoveFinger(Vector2 to, float seconds)
        {
            finger.gameObject.SetActive(true);
            Vector2 from = finger.position;
            for (float t = 0; t < seconds; t += Time.unscaledDeltaTime)
            {
                float k = Mathf.SmoothStep(0, 1, t / seconds);
                finger.position = Vector2.Lerp(from, to, k);
                yield return null;
            }
            finger.position = to;
        }

        private void Press(bool down) => finger.localScale = Vector3.one * (down ? .8f : 1);

        // ================================================================ finding things
        private static ForestBridgeScreen Screen() => FindAnyObjectByType<ForestBridgeScreen>();
        private static object F(string name) => typeof(ForestBridgeScreen).GetField(name, All)?.GetValue(Screen());
        private static T Get<T>(string name) where T : class => F(name) as T;
        private static object MF(object owner, string name) => owner.GetType().GetField(name, All)?.GetValue(owner);
        private static bool Active(string name) { var g = F(name) as GameObject; return g != null && g.activeInHierarchy; }

        private static IEnumerable<Button> Buttons()
        {
            foreach (var b in FindObjectsByType<Button>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
                if (b.isActiveAndEnabled) yield return b;
        }

        private static Button ByText(string text, Transform within = null) => FindButton(t => t.Trim() == text, within);
        private static Button ByTextStart(string text, Transform within = null) => FindButton(t => t.StartsWith(text), within);

        private static Button FindButton(Func<string, bool> match, Transform within)
        {
            foreach (var b in Buttons())
            {
                if (within != null && !b.transform.IsChildOf(within)) continue;
                foreach (var t in b.GetComponentsInChildren<Text>())
                    if (t.isActiveAndEnabled && match(t.text)) return b;
            }
            return null;
        }

        private static Button ByName(string name)
        {
            foreach (var b in Buttons()) if (b.name == name) return b;
            return null;
        }

        // The card (or row) that shows this title: the nearest Button above the title text.
        private static Button CardOf(string title, Transform within)
        {
            foreach (var t in within.GetComponentsInChildren<Text>())
                if (t.isActiveAndEnabled && t.text.Trim() == title)
                {
                    var b = t.GetComponentInParent<Button>();
                    if (b != null && b.isActiveAndEnabled) return b;
                }
            return null;
        }

        private static Button CloseIn(GameObject root)
        {
            if (root == null) return null;
            foreach (var b in root.GetComponentsInChildren<Button>())
                if (b.isActiveAndEnabled && (b.name == "Icon icon_close" || b.name == "Icon icon_prew")) return b;
            return null;
        }

        // ================================================================ flow helpers
        private IEnumerator Wait(float seconds) { yield return new WaitForSecondsRealtime(seconds); }

        private IEnumerator WaitUntil(Func<bool> condition, float timeout, string what)
        {
            float end = Time.realtimeSinceStartup + timeout;
            while (true)
            {
                bool ok;
                try { ok = condition(); } catch { ok = false; }
                if (ok) yield break;
                if (Time.realtimeSinceStartup > end) throw new TimeoutException("waiting for " + what);
                yield return null;
            }
        }

        private IEnumerator Fade(CanvasGroup g, float to, float seconds)
        {
            float from = g.alpha;
            for (float t = 0; t < seconds; t += Time.unscaledDeltaTime) { g.alpha = Mathf.Lerp(from, to, t / seconds); yield return null; }
            g.alpha = to;
        }

        // Runs a step; an exception inside it (or inside any nested step) is logged and ends only that step.
        private IEnumerator Protect(string name, IEnumerator body)
        {
            Step = name;
            Log("STEP " + name);
            var stack = new Stack<IEnumerator>();
            stack.Push(body);
            while (stack.Count > 0)
            {
                object current = null;
                bool moved;
                try { moved = stack.Peek().MoveNext(); if (moved) current = stack.Peek().Current; }
                catch (Exception e)
                {
                    Log("ERROR in " + name + ": " + e.Message + "\n" + e.StackTrace);
                    Errors += (Errors.Length > 0 ? "; " : "") + name + ": " + e.Message;
                    yield break;
                }
                if (!moved) { stack.Pop(); continue; }
                if (current is IEnumerator inner && !(current is CustomYieldInstruction)) { stack.Push(inner); continue; }
                yield return current;
            }
        }

        private void Say(string text, float seconds)
        {
            if (string.IsNullOrEmpty(text)) return;
            caption.text = text;
            // The pill hugs the text (one line) so it covers as little of the game as possible.
            captionBox.sizeDelta = new Vector2(Mathf.Min(caption.preferredWidth + 44, 1840), CaptionHeight);
            captionUntil = Time.realtimeSinceStartup + seconds;
            Log("caption: " + text);
        }

        // ================================================================ overlay (finger, captions, cover)
        private void BuildOverlay()
        {
            var canvasGo = new GameObject("Demo Overlay", typeof(Canvas), typeof(CanvasScaler));
            canvasGo.transform.SetParent(transform, false);
            var canvas = canvasGo.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 32000;
            var scaler = canvasGo.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920, 1080);
            scaler.matchWidthOrHeight = .5f;
            overlay = (RectTransform)canvasGo.transform;

            // caption: a slim, semi-transparent dark pill in the thin free strip at the very top of the screen,
            // above the game's title bar, coin counter and buttons.
            captionBox = UiKit.Panel("Caption", overlay, new Color(.05f, .07f, .06f, .78f), new Vector2(.5f, 1), new Vector2(.5f, 1), Shapes.Rounded);
            captionBox.pivot = new Vector2(.5f, 1);
            captionBox.anchoredPosition = new Vector2(0, -3);
            captionBox.sizeDelta = new Vector2(600, CaptionHeight);
            captionGroup = captionBox.gameObject.AddComponent<CanvasGroup>();
            captionGroup.alpha = 0;
            captionGroup.blocksRaycasts = false;
            caption = UiKit.Label("", captionBox, 24, new Vector2(0, 0), new Vector2(1, 1), false, new Color(1, 1, 1, .96f), TextAnchor.MiddleCenter);
            caption.resizeTextForBestFit = true;
            caption.resizeTextMinSize = 17;
            caption.resizeTextMaxSize = 24;
            caption.raycastTarget = false;

            // cover (title / end cards)
            var coverRect = UiKit.Panel("Cover", overlay, new Color(.04f, .13f, .1f, 1), Vector2.zero, Vector2.one);
            cover = coverRect.GetComponent<Image>();
            cover.raycastTarget = false;
            coverGroup = coverRect.gameObject.AddComponent<CanvasGroup>();
            coverGroup.blocksRaycasts = false;
            if (Branding.Logo != null)
            {
                var logo = UiKit.Panel("Logo", coverRect, Color.white, new Vector2(.35f, .55f), new Vector2(.65f, .93f), Branding.Logo).GetComponent<Image>();
                logo.preserveAspect = true;
                logo.raycastTarget = false;
            }
            coverTitle = UiKit.Label("", coverRect, 64, new Vector2(.1f, .42f), new Vector2(.9f, .54f), true, new Color(1, .86f, .4f), TextAnchor.MiddleCenter);
            coverSub = UiKit.Label("", coverRect, 34, new Vector2(.1f, .08f), new Vector2(.9f, .42f), true, Color.white, TextAnchor.UpperCenter);
            coverTitle.raycastTarget = coverSub.raycastTarget = false;

            // finger marker + tap ripple (drawn above everything)
            var circle = Circle();
            ripple = UiKit.Panel("Ripple", overlay, Color.white, new Vector2(0, 0), new Vector2(0, 0), circle);
            ripple.sizeDelta = new Vector2(90, 90);
            rippleImage = ripple.GetComponent<Image>();
            rippleImage.raycastTarget = false;
            ripple.gameObject.SetActive(false);
            finger = UiKit.Panel("Finger", overlay, new Color(1, .93f, .55f, 1), new Vector2(0, 0), new Vector2(0, 0), circle);
            finger.sizeDelta = new Vector2(76, 76);
            finger.GetComponent<Image>().raycastTarget = false;
            var fingerOutline = finger.gameObject.AddComponent<Outline>();
            fingerOutline.effectColor = new Color(.1f, .2f, .15f, .85f);
            fingerOutline.effectDistance = new Vector2(2.5f, -2.5f);
            finger.position = new Vector2(UnityEngine.Screen.width * .5f, UnityEngine.Screen.height * .3f);
            finger.gameObject.SetActive(false);
        }

        private static Sprite Circle()
        {
            const int n = 128;
            var tex = new Texture2D(n, n, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            var px = new Color32[n * n];
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    float d = Vector2.Distance(new Vector2(x + .5f, y + .5f), new Vector2(n / 2f, n / 2f)) / (n / 2f);
                    float a = Mathf.Clamp01((1 - d) * n / 2f);
                    float ring = d > .74f ? 1 : d > .62f ? .25f : .08f;   // hollow ring: the label under it stays readable
                    px[y * n + x] = new Color(1, 1, 1, a * ring);
                }
            tex.SetPixels32(px);
            tex.Apply();
            return Sprite.Create(tex, new Rect(0, 0, n, n), new Vector2(.5f, .5f), 100);
        }
    }
}
#endif
