using System.Collections;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using static KnowledgeIsland.UiKit;

namespace KnowledgeIsland
{
    // The 3D creature museum (its own scene, opened from the main menu). The main game stays 2D.
    // Each boss defeated unlocks one creature: a lit, animated 3D model the child can rotate and zoom,
    // with facts, a quiz, and an optional sketch-recognition game (needs the server).
    public sealed class MuseumScreen : MonoBehaviour
    {
        public const string GameScene = "ForestBridge";

        [Tooltip("Optional: drop a prefab here to replace the built-in procedural model (same order as SaveData.CreatureIds).")]
        public GameObject[] modelOverrides = new GameObject[5];

        private static readonly string[] StageNames = { "Màn 1 – Cây cầu", "Màn 2 – Bụi rậm", "Màn 3 – Dây leo", "Màn 4 – Đàn kiến", "Màn 5 – Bầy chim" };
        private static readonly string[] BossNames = { "Cá sấu", "Nhện khổng lồ", "Tinh tinh", "Kiến chúa", "Kền kền mẹ" };

        private Camera cam;
        private OrbitCamera orbit;
        private Transform stage, pedestal;
        private readonly CreatureRig[] rigs = new CreatureRig[5];
        private int selected;
        private int factIndex;

        private RectTransform canvasRect, info, quizBox, lockedBox, drawOverlay;
        private Text infoTitle, nameLabel, groupLabel, factLabel, factCounter, quizQuestion, quizFeedback, lockedText, unlockedCount, syncLabel, mystery;
        private readonly Button[] quizButtons = new Button[3];
        private readonly Button[] tiles = new Button[5];
        private Button drawButton;
        private Quiz quiz;

        // drawing
        private DrawingBoard board;
        private Text drawPrompt, drawResult;
        private Button submitButton, undoButton, clearButton;
        private bool recognizing;

        private void Start()
        {
            Application.targetFrameRate = 60;
            UiMotion.Reduced = PlayerPrefs.GetInt("KnowledgeIsland.Bridge.ReduceMotion", 0) == 1;
            UiMotion.Frozen = false;
            BuildWorld();
            BuildUi();
            for (int i = 0; i < rigs.Length; i++)
            {
                rigs[i] = BuildCreature(i);
                rigs[i].gameObject.SetActive(false);
            }
            int first = 0;
            for (int i = 0; i < 5; i++) if (SaveData.IsCreatureUnlocked(i)) { first = i; break; }
            Select(first);
            CloudSync.Instance.StatusChanged += UpdateSync;
            SaveData.Changed += RefreshTiles;
            UpdateSync();
        }

        private void OnDestroy()
        {
            if (CloudSync.HasInstance) CloudSync.Instance.StatusChanged -= UpdateSync;
            SaveData.Changed -= RefreshTiles;
        }

        private void Update()
        {
            if (UnityEngine.Input.GetKeyDown(KeyCode.Escape))
            {
                if (drawOverlay != null && drawOverlay.gameObject.activeSelf) CloseDrawing();
                else GoBack();
            }
            if (pedestal != null && !UiMotion.Reduced) pedestal.Rotate(0, 6 * Time.deltaTime, 0, Space.Self);
        }

        private void GoBack() => SceneManager.LoadScene(GameScene);

        // ------------------------------------------------------------ 3D world

        private void BuildWorld()
        {
            // a background camera clears the whole screen; the museum camera draws only the left area
            var backObject = new GameObject("Background Camera", typeof(Camera));
            var back = backObject.GetComponent<Camera>();
            back.clearFlags = CameraClearFlags.SolidColor;
            back.backgroundColor = new Color32(22, 52, 44, 255);
            back.cullingMask = 0;
            back.depth = -2;

            cam = Camera.main;
            if (cam == null)
            {
                var camObject = new GameObject("Museum Camera", typeof(Camera));
                camObject.tag = "MainCamera";
                cam = camObject.GetComponent<Camera>();
            }
            cam.orthographic = false;
            cam.fieldOfView = 38;
            cam.nearClipPlane = .1f;
            cam.farClipPlane = 60;
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color32(120, 182, 170, 255);
            cam.rect = new Rect(.014f, .205f, .572f, .675f);
            cam.depth = 0;
            orbit = cam.gameObject.GetComponent<OrbitCamera>();
            if (orbit == null) orbit = cam.gameObject.AddComponent<OrbitCamera>();

            // lighting: warm key light with soft shadows, cool fill, trilight ambient
            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(.62f, .72f, .78f);
            RenderSettings.ambientEquatorColor = new Color(.42f, .5f, .42f);
            RenderSettings.ambientGroundColor = new Color(.2f, .22f, .16f);
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.Linear;
            RenderSettings.fogColor = cam.backgroundColor;
            RenderSettings.fogStartDistance = 9;
            RenderSettings.fogEndDistance = 26;
            QualitySettings.shadowDistance = 10;
            var key = new GameObject("Key Light", typeof(Light)).GetComponent<Light>();
            key.type = LightType.Directional;
            key.color = new Color(1, .94f, .84f);
            key.intensity = 1.15f;
            key.shadows = LightShadows.Soft;
            key.shadowStrength = .6f;
            key.transform.rotation = Quaternion.Euler(48, -30, 0);
            var fill = new GameObject("Fill Light", typeof(Light)).GetComponent<Light>();
            fill.type = LightType.Directional;
            fill.color = new Color(.62f, .78f, 1f);
            fill.intensity = .35f;
            fill.shadows = LightShadows.None;
            fill.transform.rotation = Quaternion.Euler(20, 150, 0);

            stage = new GameObject("Museum Stage").transform;
            Prop(PrimitiveType.Cylinder, "Ground", stage, new Vector3(0, -.06f, 0), new Vector3(16, .05f, 16), new Color32(92, 150, 82, 255));
            pedestal = new GameObject("Turntable").transform;
            pedestal.SetParent(stage, false);
            Prop(PrimitiveType.Cylinder, "Pedestal", stage, new Vector3(0, -.03f, 0), new Vector3(2.3f, .06f, 2.3f), new Color32(176, 160, 128, 255));
            Prop(PrimitiveType.Cylinder, "Pedestal Rim", stage, new Vector3(0, -.045f, 0), new Vector3(2.5f, .04f, 2.5f), new Color32(120, 100, 76, 255));
            // jungle props around the scene (low-poly)
            var rnd = new System.Random(7);
            for (int i = 0; i < 14; i++)
            {
                float a = i / 14f * Mathf.PI * 2 + (float)rnd.NextDouble() * .3f;
                float r = 4.2f + (float)rnd.NextDouble() * 3.5f;
                var p = new Vector3(Mathf.Cos(a) * r, 0, Mathf.Sin(a) * r);
                float h = 1.4f + (float)rnd.NextDouble() * 1.6f;
                Prop(PrimitiveType.Cylinder, "Trunk", stage, p + new Vector3(0, h * .5f, 0), new Vector3(.18f, h * .5f, .18f), new Color32(110, 78, 52, 255));
                Prop(PrimitiveType.Sphere, "Crown", stage, p + new Vector3(0, h + .3f, 0), new Vector3(1.3f, 1f, 1.3f) * (.8f + (float)rnd.NextDouble() * .5f), new Color32((byte)(50 + rnd.Next(30)), (byte)(110 + rnd.Next(40)), 60, 255));
            }
            for (int i = 0; i < 10; i++)
            {
                float a = (float)rnd.NextDouble() * Mathf.PI * 2, r = 1.6f + (float)rnd.NextDouble() * 2;
                Prop(PrimitiveType.Sphere, "Bush", stage, new Vector3(Mathf.Cos(a) * r, .1f, Mathf.Sin(a) * r), new Vector3(.5f, .3f, .5f), new Color32(70, 130, 64, 255));
            }
        }

        private static void Prop(PrimitiveType type, string name, Transform parent, Vector3 pos, Vector3 scale, Color color)
        {
            var go = GameObject.CreatePrimitive(type);
            go.name = name;
            Destroy(go.GetComponent<Collider>());
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pos;
            go.transform.localScale = scale;
            var r = go.GetComponent<MeshRenderer>();
            r.sharedMaterial = CreatureFactory.Lit;
            var block = new MaterialPropertyBlock();
            block.SetColor("_Color", color);
            block.SetFloat("_Glossiness", .1f);
            r.SetPropertyBlock(block);
        }

        private CreatureRig BuildCreature(int index)
        {
            var prefab = modelOverrides != null && index < modelOverrides.Length ? modelOverrides[index] : null;
            if (prefab == null) return CreatureFactory.Build(index, pedestal);
            // replacement model: keep any Animator it has; normalise its size
            var root = new GameObject("Creature " + SaveData.CreatureIds[index]).transform;
            root.SetParent(pedestal, false);
            var model = Instantiate(prefab, root).transform;
            var rig = root.gameObject.AddComponent<CreatureRig>();
            rig.Model = model;
            CreatureFactory.Normalize(root, model, 1.55f);
            return rig;
        }

        // ------------------------------------------------------------ UI

        private void BuildUi()
        {
            var canvasObject = new GameObject("Museum Canvas", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            var canvas = canvasObject.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            var scaler = canvasObject.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1280, 720);
            scaler.matchWidthOrHeight = .5f;
            canvasRect = (RectTransform)canvasObject.transform;
            if (FindAnyObjectByType<EventSystem>() == null)
                new GameObject("EventSystem", typeof(EventSystem), typeof(StandaloneInputModule));

            var safe = Panel("Safe Area", canvasRect, Color.clear, Vector2.zero, Vector2.one);
            safe.gameObject.AddComponent<ScreenSafeArea>();

            // frame around the 3D view (the view itself is transparent UI: the camera draws there)
            var frame = Panel("View Frame", safe, Color.white, new Vector2(-.005f, .185f), new Vector2(.605f, .9f), Jungle.Get("panel_wood"), 2.2f);
            frame.GetComponent<Image>().fillCenter = false;
            frame.GetComponent<Image>().raycastTarget = false;
            mystery = Label("?", safe, 150, new Vector2(.2f, .4f), new Vector2(.4f, .8f), true, new Color(1, 1, 1, .85f), TextAnchor.MiddleCenter);
            AddOutline(mystery, new Color32(20, 40, 20, 255), 4);
            mystery.raycastTarget = false;
            Ambient.Add(mystery, Ambient.Mode.Pulse, .06f, 2);
            var hint = Label("Kéo để xoay • Chụm 2 ngón / cuộn chuột để phóng to • Chạm 2 lần để đặt lại", safe, 14, new Vector2(.02f, .195f), new Vector2(.58f, .24f), false, new Color(1, 1, 1, .92f), TextAnchor.MiddleCenter);
            AddOutline(hint, new Color(0, 0, 0, .7f), 1.5f);
            hint.raycastTarget = false;

            // top bar
            IconButton("icon_prew", safe, new Vector2(.01f, .9f), new Vector2(.07f, .995f), GoBack);
            var leaf = Picture("Title Leaf", "header_leaf", safe, new Vector2(.16f, .895f), new Vector2(.48f, 1.01f));
            var title = Label("BẢO TÀNG SINH VẬT", leaf.transform, 24, new Vector2(.1f, .2f), new Vector2(.9f, .82f), true, Color.white, TextAnchor.MiddleCenter);
            AddOutline(title, new Color32(22, 60, 12, 255), 2.5f);
            var countPlate = Panel("Unlocked Plate", safe, Color.white, new Vector2(.5f, .915f), new Vector2(.66f, .985f), Jungle.Get("plate_brown"), 2.4f);
            unlockedCount = Label("", countPlate, 20, new Vector2(.05f, 0), new Vector2(.95f, 1), true, Color.white, TextAnchor.MiddleCenter);
            var syncPlate = Panel("Sync Plate", safe, Color.white, new Vector2(.68f, .915f), new Vector2(.99f, .985f), Jungle.Get("plate_brown"), 2.4f);
            syncLabel = Label("", syncPlate, 16, new Vector2(.04f, 0), new Vector2(.96f, 1), false, Color.white, TextAnchor.MiddleCenter);

            // bottom: creature tiles
            for (int i = 0; i < 5; i++)
            {
                int index = i;
                float x0 = .01f + i * .118f;
                var b = TextButton("", safe, new Vector2(x0, .015f), new Vector2(x0 + .112f, .175f), () => Select(index), ButtonStyle.Gray, 18);
                tiles[i] = b;
            }

            // right: information card
            info = Card("Info Card", safe, new Vector2(.615f, .02f), new Vector2(.995f, .895f), "", out infoTitle, true);
            nameLabel = Label("", info, 30, new Vector2(.06f, .86f), new Vector2(.94f, .97f), true, Title, TextAnchor.MiddleLeft);
            groupLabel = Label("", info, 17, new Vector2(.06f, .74f), new Vector2(.94f, .86f), false, InkSoft, TextAnchor.UpperLeft);
            factCounter = Label("", info, 16, new Vector2(.06f, .675f), new Vector2(.6f, .745f), true, Ink, TextAnchor.MiddleLeft);
            factLabel = Label("", info, 18, new Vector2(.06f, .52f), new Vector2(.94f, .675f), false, Ink, TextAnchor.UpperLeft);
            TextButton("Điều tiếp ›", info, new Vector2(.6f, .665f), new Vector2(.94f, .745f), NextFact, ButtonStyle.Blue, 17);

            quizBox = Panel("Quiz", info, Color.clear, new Vector2(.04f, .15f), new Vector2(.96f, .52f));
            quizQuestion = Label("", quizBox, 18, new Vector2(.02f, .76f), new Vector2(.98f, 1), true, Ink, TextAnchor.MiddleLeft);
            for (int i = 0; i < 3; i++)
            {
                int index = i;
                float y1 = .76f - i * .245f;
                quizButtons[i] = TextButton("", quizBox, new Vector2(.02f, y1 - .225f), new Vector2(.98f, y1), () => Answer(index), ButtonStyle.Orange, 17);
            }
            quizFeedback = Label("", info, 15, new Vector2(.06f, .105f), new Vector2(.94f, .155f), true, Ink, TextAnchor.MiddleLeft);

            lockedBox = Panel("Locked", info, Color.clear, new Vector2(.05f, .13f), new Vector2(.95f, .74f));
            Picture("Lock", "lock", lockedBox, new Vector2(.36f, .6f), new Vector2(.64f, 1f)).preserveAspect = true;
            lockedText = Label("", lockedBox, 20, new Vector2(0, 0), new Vector2(1, .58f), false, Ink, TextAnchor.UpperCenter);

            drawButton = TextButton("Vẽ thử cho máy đoán", info, new Vector2(.06f, .0f), new Vector2(.94f, .1f), OpenDrawing, ButtonStyle.Green, 19);
            BuildDrawing();
        }

        private void RefreshTiles()
        {
            int unlocked = 0;
            for (int i = 0; i < 5; i++)
            {
                bool open = SaveData.IsCreatureUnlocked(i);
                if (open) unlocked++;
                SetText(tiles[i], open ? CreatureCatalog.All[i].Name : "???\n<size=13>" + StageNames[i].Split('–')[0].Trim() + "</size>");
                tiles[i].GetComponentInChildren<Text>().supportRichText = true;
                SetStyle(tiles[i], i == selected ? ButtonStyle.Green : open ? ButtonStyle.Orange : ButtonStyle.Gray);
            }
            if (unlockedCount != null) unlockedCount.text = "Đã mở " + unlocked + "/5";
            // a creature may have been unlocked by a sync while the museum is open
            if (rigs[selected] != null && rigs[selected].Locked == SaveData.IsCreatureUnlocked(selected)) Select(selected);
        }

        private void UpdateSync()
        {
            if (syncLabel == null) return;
            var c = CloudSync.Instance;
            syncLabel.text = c.SignedIn ? "☁ " + c.Username + ": " + c.StatusText : "☁ Chưa đăng nhập (lưu trên máy)";
        }

        private void Select(int index)
        {
            selected = index;
            factIndex = 0;
            bool open = SaveData.IsCreatureUnlocked(index);
            for (int i = 0; i < rigs.Length; i++) if (rigs[i] != null) rigs[i].gameObject.SetActive(i == index);
            var rig = rigs[index];
            if (rig != null)
            {
                CreatureFactory.SetLocked(rig, !open);
                StopAllCoroutines();
                recognizing = false;
                StartCoroutine(PopIn(rig.transform));
            }
            orbit.ResetView();
            if (rig != null) { orbit.Target = new Vector3(0, ModelHeight(rig) * .5f, 0); orbit.DefaultDistance = index == 0 ? 2.5f : 3.1f; orbit.ResetView(); }
            var c = CreatureCatalog.All[index];
            infoTitle.text = open ? c.Name.ToUpperInvariant() : "BỊ KHÓA";
            nameLabel.text = open ? c.Name : "???";
            groupLabel.text = open ? "Nhóm: " + c.Group + "\nNơi sống: " + c.Habitat : "";
            mystery.gameObject.SetActive(!open);
            factLabel.gameObject.SetActive(open);
            factCounter.gameObject.SetActive(open);
            SetFactButtonVisible(open);
            quizBox.gameObject.SetActive(open);
            quizFeedback.gameObject.SetActive(open);
            lockedBox.gameObject.SetActive(!open);
            drawButton.gameObject.SetActive(open);
            lockedText.text = "Đánh bại <b>" + BossNames[index] + "</b> ở <b>" + StageNames[index] + "</b> để mở khóa sinh vật này.\n\nBóng đen chỉ là gợi ý: em đoán được đó là con gì không?";
            lockedText.supportRichText = true;
            if (open) { ShowFact(); NewQuiz(); }
            RefreshTiles();
        }

        private static float ModelHeight(CreatureRig rig)
        {
            float top = 0;
            foreach (var r in rig.GetComponentsInChildren<Renderer>()) top = Mathf.Max(top, r.bounds.max.y);
            return Mathf.Clamp(top / Mathf.Max(.05f, rig.transform.lossyScale.y), .4f, 1.6f);
        }

        private void SetFactButtonVisible(bool on)
        {
            foreach (var b in info.GetComponentsInChildren<Button>(true))
                if (b.GetComponentInChildren<Text>()?.text == "Điều tiếp ›") b.gameObject.SetActive(on);
        }

        private IEnumerator PopIn(Transform t)
        {
            if (UiMotion.Reduced) { t.localScale = Vector3.one; yield break; }
            for (float e = 0; e < .45f; e += Time.deltaTime)
            {
                float p = e / .45f;
                float s = 1 + Mathf.Sin(p * Mathf.PI) * .12f * (1 - p);
                t.localScale = Vector3.one * Mathf.Lerp(.2f, 1, Mathf.SmoothStep(0, 1, Mathf.Min(1, p * 1.6f))) * s;
                yield return null;
            }
            t.localScale = Vector3.one;
        }

        private void ShowFact()
        {
            var c = CreatureCatalog.All[selected];
            factCounter.text = "Điều thú vị " + (factIndex + 1) + "/" + c.Facts.Length;
            factLabel.text = c.Facts[factIndex];
        }

        private void NextFact()
        {
            factIndex = (factIndex + 1) % CreatureCatalog.All[selected].Facts.Length;
            ShowFact();
        }

        private void NewQuiz()
        {
            var c = CreatureCatalog.All[selected];
            quiz = c.Quizzes[Random.Range(0, c.Quizzes.Length)];
            quizQuestion.text = "Đố em: " + quiz.Question;
            for (int i = 0; i < 3; i++)
            {
                quizButtons[i].interactable = true;
                SetText(quizButtons[i], quiz.Options[i]);
                SetStyle(quizButtons[i], ButtonStyle.Orange);
            }
            quizFeedback.text = SaveData.HasBadge("quiz_" + c.Id) ? "★ Em đã có huy hiệu đố vui của " + c.Name : "";
        }

        private void Answer(int index)
        {
            if (quiz == null || !quizButtons[index].interactable) return;
            var c = CreatureCatalog.All[selected];
            bool right = index == quiz.Correct;
            SetStyle(quizButtons[index], right ? ButtonStyle.Green : ButtonStyle.Red);
            if (right)
            {
                for (int i = 0; i < 3; i++) quizButtons[i].interactable = false;
                bool first = SaveData.AddBadge("quiz_" + c.Id);
                quizFeedback.text = "Đúng rồi! " + quiz.Explain + (first ? " (+ huy hiệu)" : "");
                quizFeedback.color = Title;
                StartCoroutine(NextQuizLater());
            }
            else
            {
                quizButtons[index].interactable = false;
                quizFeedback.text = "Chưa đúng, em thử đáp án khác nhé!";
                quizFeedback.color = new Color32(170, 40, 30, 255);
            }
        }

        private IEnumerator NextQuizLater()
        {
            yield return new WaitForSeconds(2.6f);
            quizFeedback.color = Ink;
            NewQuiz();
        }

        // ------------------------------------------------------------ sketch recognition

        private void BuildDrawing()
        {
            drawOverlay = Overlay("Drawing Overlay", canvasRect, .78f);
            var paper = Card("Drawing Card", drawOverlay, new Vector2(.08f, .03f), new Vector2(.92f, .95f), "VẼ CHO MÁY ĐOÁN", out _, true);
            var boardArea = Panel("Board Area", paper, Color.clear, new Vector2(.03f, .04f), new Vector2(.5f, .96f));
            var boardFrame = Panel("Board Frame", boardArea, new Color32(120, 90, 60, 255), Vector2.zero, Vector2.one);
            boardFrame.gameObject.AddComponent<SquareFit>();
            board = DrawingBoard.Create(boardFrame, new Vector2(.015f, .015f), new Vector2(.985f, .985f));
            board.Changed += () => { if (!recognizing) drawResult.text = board.IsEmpty ? "" : "Vẽ xong thì bấm \"Gửi\"."; RefreshDrawButtons(); };
            drawPrompt = Label("", paper, 22, new Vector2(.53f, .74f), new Vector2(.97f, .96f), true, Ink, TextAnchor.UpperLeft);
            drawResult = Label("", paper, 19, new Vector2(.53f, .3f), new Vector2(.97f, .73f), false, Ink, TextAnchor.UpperLeft);
            drawResult.supportRichText = true;
            submitButton = TextButton("Gửi", paper, new Vector2(.53f, .17f), new Vector2(.97f, .28f), Submit, ButtonStyle.Green, 22);
            undoButton = TextButton("Hoàn tác", paper, new Vector2(.53f, .05f), new Vector2(.74f, .15f), () => board.Undo(), ButtonStyle.Blue, 18);
            clearButton = TextButton("Xóa / vẽ lại", paper, new Vector2(.76f, .05f), new Vector2(.97f, .15f), () => { board.Clear(); drawResult.text = ""; }, ButtonStyle.Orange, 18);
            IconButton("icon_close", drawOverlay, new Vector2(.89f, .86f), new Vector2(.96f, .98f), CloseDrawing);
            drawOverlay.parent.gameObject.SetActive(false);
        }

        private void OpenDrawing()
        {
            var c = CreatureCatalog.All[selected];
            drawPrompt.text = "Em hãy vẽ: " + c.DrawTarget.ToUpperInvariant() + "\n<size=15>Vẽ to, rõ, chiếm gần hết bảng. Hình vẽ chỉ dùng để đoán rồi bỏ đi, không lưu lại.</size>";
            drawPrompt.supportRichText = true;
            board.Clear();
            drawResult.text = "";
            board.Locked = false;
            recognizing = false;
            orbit.InputEnabled = false;
            drawOverlay.parent.gameObject.SetActive(true);
            RefreshDrawButtons();
        }

        private void CloseDrawing()
        {
            board.Clear();   // forget the drawing
            drawOverlay.parent.gameObject.SetActive(false);
            orbit.InputEnabled = true;
        }

        private void RefreshDrawButtons()
        {
            submitButton.interactable = !recognizing && !board.IsEmpty;
            undoButton.interactable = !recognizing && !board.IsEmpty;
            clearButton.interactable = !recognizing;
            SetText(submitButton, recognizing ? "Đang đoán…" : "Gửi");
        }

        private void Submit()
        {
            if (recognizing) return;
            if (board.IsEmpty) { drawResult.text = "Bảng còn trống, em vẽ một con vật trước nhé."; return; }
            if (board.TooSmall()) { drawResult.text = "Hình hơi nhỏ, em vẽ to hơn để máy nhìn rõ nhé."; return; }
            recognizing = true;
            board.Locked = true;
            drawResult.text = "Máy đang đoán…";
            RefreshDrawButtons();
            int target = selected;
            CloudSync.Instance.Recognize(board.ToRequest(), (response, error) =>
            {
                if (this == null) return;
                recognizing = false;
                board.Locked = false;
                RefreshDrawButtons();
                if (error != null)
                {
                    bool network = error.Contains("kết nối") || error.Contains("thời gian chờ") || error.Contains("bận");
                    drawResult.text = "<color=#A0281E>Chưa đoán được: " + error + "</color>"
                        + (network ? "\n\nNhận diện hình vẽ cần máy chủ. Phần chơi chính vẫn chạy bình thường khi không có mạng." : "");
                    return;
                }
                ShowRecognition(response, target);
            });
        }

        private void ShowRecognition(RecognizeResponse r, int target)
        {
            switch (r.status)
            {
                case "empty":
                    drawResult.text = "Máy không thấy nét vẽ nào. Em vẽ lại nhé.";
                    return;
                case "too_small":
                    drawResult.text = "Hình hơi nhỏ, em vẽ to hơn nhé.";
                    return;
                case "too_complex":
                    drawResult.text = "Hình có quá nhiều nét. Em bấm \"Xóa / vẽ lại\" rồi vẽ đơn giản hơn nhé.";
                    return;
            }
            SaveData.AddCounter("drawings");
            // AI statistics for the dashboard: an accepted guess either matches the creature the child chose to draw or not.
            // (Not the model's test-set accuracy; unsure guesses below the threshold are not counted.)
            if (r.accepted) SaveData.AddCounter(r.creature == target ? "ai_match" : "ai_miss");
            string guesses = "";
            if (r.top != null)
                foreach (var g in r.top) guesses += "\n• " + g.labelVi + ": " + Mathf.RoundToInt(g.p * 100) + "%";
            var c = CreatureCatalog.All[target];
            string text;
            if (!r.accepted)
                text = "<b>Máy chưa chắc chắn</b> (độ tin cậy " + Mathf.RoundToInt(r.confidence * 100) + "%, cần ≥ " + Mathf.RoundToInt(r.threshold * 100) + "%).\nEm vẽ lại rõ hơn nhé: thêm chi tiết đặc trưng như chân, đuôi, mỏ…";
            else if (r.creature == target)
            {
                bool first = SaveData.AddBadge("artist_" + c.Id);
                // First discovery of this creature (replaces the "AR discovery" reward: the project has no AR).
                int gold = RewardManager.CreatureDiscovered(c.Id);
                text = "<b><color=#2A6A1E>Máy đoán đúng: " + r.labelVi + "!</color></b>" + (first ? "\nEm nhận huy hiệu Họa sĩ " + c.Name + "." : "\nEm vẽ giỏi quá!")
                    + (gold > 0 ? "\n<color=#A0520E>Khám phá lần đầu: +" + gold + " vàng!</color>" : "");
            }
            else if (r.creature < 0)
                text = "<b>Máy nghĩ đây không phải con vật trong bảo tàng.</b>\nEm thử vẽ " + c.DrawTarget + " lại nhé.";
            else
                text = "<b>Máy đoán là: " + r.labelVi + "</b>, chưa phải " + c.Name + ".\nEm thử vẽ lại nhé!";
            drawResult.text = text + "\n<size=15>Các khả năng:" + guesses + "</size>";
        }
    }
}
