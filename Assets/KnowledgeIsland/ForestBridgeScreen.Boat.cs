using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace KnowledgeIsland
{
    // Stage 6: a river scrolling downwards in three lanes (landscape screen, river in the middle).
    // Drag sideways (touch or mouse) or press ←/→ (A/D) to change lanes, dodge rocks and logs,
    // and steer into the buoy with the right answer. Rules chosen for the open questions:
    //   wrong buoy      -> no life lost; the question stays, a hint appears, that question loses its star credit
    //   missed answers  -> no penalty; the same question comes back on the next answer row
    //   obstacle hit    -> lose 1 life, then `invulnerableSeconds` of protection (boat blinks)
    //   finish          -> `questionsToWin` correct answers reach the dock; 0 lives = fail
    // Answer rows never contain obstacles and every obstacle row leaves a free lane (BoatPlanner).
    public sealed partial class ForestBridgeScreen
    {
        private sealed class BoatObject
        {
            public RectTransform rect;
            public int lane;
            public float y;
            public BoatCell cell;
            public int questionId;
            public bool alive = true;
            public bool passed;
        }

        private const float BoatY = .14f;
        private const float HitRange = .075f;
        private readonly List<BoatObject> boatObjects = new List<BoatObject>();
        private readonly List<RectTransform> riverDecor = new List<RectTransform>();
        private RectTransform river, boatRect;
        private BoatPlanner planner;
        private float boatX, spawnTimer, invulnerable, dragOrigin;
        private int boatRowsSpawned;
        private int boatLane, boatLives, boatCorrect, boatFirstTry, boatQuestionId, boatWrongThisQuestion, boatWrongTotal, boatHits;
        private bool boatEnded, dragging, missedNotice;

        private float BoatSpeed => BoatRules.Speed(boat.startSpeed, boat.speedPerCorrect, boat.maxSpeed, boatCorrect);

        // ================================================================ flow

        private void PrepareBoat()
        {
            StopAllCoroutines();
            ClearAnswerBubble();
            phase = Phase.Boat;
            started = failed = animating = paused = boatEnded = dragging = false;
            ResetRoundRewards();
            StartRoundItems();
            musicSource.Stop();
            effectSource.Stop();
            deck = new QuestionDeck(System.Environment.TickCount ^ 6151);
            planner = new BoatPlanner(System.Environment.TickCount);
            BuildWorld(BoatStage);
            SetGameplayHud(true);
            boatLives = boat.lives;
            boatCorrect = boatFirstTry = boatQuestionId = boatWrongThisQuestion = boatWrongTotal = boatHits = 0;
            boatLane = 1;
            boatX = 1;
            invulnerable = 0;
            PlaceBoat();
            SetHearts(boatLives, boat.lives);
            progressLabel.gameObject.SetActive(true);
            mistakesLabel.gameObject.SetActive(true);
            mistakesLabel.color = LightText;
            mistakesLabel.text = "Kéo ngang (hoặc phím ← →) để đổi làn.\nNhặt phao có đáp án đúng.\nNé đá và khúc gỗ!";
            UpdateBoatProgress();
            questionLabel.text = "Sẵn sàng chèo thuyền!";
            status.text = "Đọc hướng dẫn rồi bấm Bắt đầu chèo.";
            ShowGuide(stages[BoatStage].title, BoatInstructions(), "Bắt đầu chèo", StartBoat);
        }

        private string BoatInstructions()
        {
            return "Chèo thuyền vượt sông về bến!\n"
                + "Kéo ngang trên màn hình (hoặc giữ chuột kéo, phím ← →) để đổi làn.\n"
                + "Nhặt phao có đáp án đúng cho câu hỏi bên phải.\n"
                + "Phao sai không mất mạng nhưng mất sao; lỡ đáp án đúng thì chờ lượt sau.\n"
                + "Va vào đá hoặc khúc gỗ mất 1 mạng (có " + boat.lives + " mạng).\n"
                + "Đúng " + boat.questionsToWin + " câu để về đích. Câu hỏi: " + QuestionBank.Describe(boat.difficulty) + ".";
        }

        private void StartBoat()
        {
            phase = Phase.Boat;
            started = true;
            spawnTimer = 1.2f;
            boatRowsSpawned = 0;
            PlayMusic(boatMusic);
            NextBoatQuestion();
        }

        private void NextBoatQuestion()
        {
            boatQuestionId++;
            boatWrongThisQuestion = 0;
            NewQuestionForItems();
            missedNotice = false;
            current = deck.Next(boat.difficulty, 2);
            questionLabel.text = "Câu " + (boatCorrect + 1) + "/" + boat.questionsToWin + "\n" + current.Prompt;
            status.text = "Lái thuyền vào phao có đáp án đúng!";
            // Buoys of the previous question float away.
            foreach (var obj in boatObjects)
                if (obj.alive && obj.cell != BoatCell.Obstacle && obj.questionId != boatQuestionId) RemoveBoatObject(obj, false);
        }

        private void UpdateBoatProgress()
        {
            progressLabel.text = "Đúng: " + boatCorrect + "/" + boat.questionsToWin;
        }

        // ================================================================ per frame

        private void BoatUpdate()
        {
            if (!started || boatEnded || GameplayPaused || boatRect == null) return;
            float dt = Mathf.Min(Time.unscaledDeltaTime, .05f);
            HandleBoatInput();
            boatX = Mathf.MoveTowards(boatX, boatLane, dt / Mathf.Max(.05f, boat.laneChangeSeconds));
            PlaceBoat();
            float speed = BoatSpeed;
            foreach (var decor in riverDecor)
            {
                var a = decor.anchorMin;
                // parallax: far shore bushes drift slower, water ripples faster than the near shore
                float layer = decor.name == "Ripple" ? 1.3f : (a.x < .15f || a.x > .85f) ? .6f : 1f;
                float y = a.y - speed * layer * dt;
                if (y < -.1f) y += 1.2f;
                decor.anchorMin = decor.anchorMax = new Vector2(a.x, y);
            }
            spawnTimer -= dt;
            if (spawnTimer <= 0)
            {
                SpawnRow();
                float gap = Mathf.Max(boat.rowGapSeconds, BoatRules.MinGapSeconds(boat.laneChangeSeconds));
                spawnTimer = gap * Random.Range(1f, 1.3f);
            }
            int boatLaneNow = Mathf.RoundToInt(boatX);
            for (int i = boatObjects.Count - 1; i >= 0; i--)
            {
                var obj = boatObjects[i];
                if (!obj.alive) { boatObjects.RemoveAt(i); continue; }
                obj.y -= speed * dt;
                PlaceOnRiver(obj.rect, obj.lane, obj.y);
                if (!obj.passed && obj.lane == boatLaneNow && Mathf.Abs(obj.y - BoatY) < HitRange)
                {
                    if (obj.cell == BoatCell.Obstacle)
                    {
                        if (invulnerable <= 0) HitObstacle(obj);
                        if (boatEnded) return;
                    }
                    else if (obj.questionId == boatQuestionId)
                    {
                        if (obj.cell == BoatCell.Correct) PickCorrect(obj);
                        else PickWrong(obj);
                        if (boatEnded) return;
                    }
                }
                if (!obj.passed && obj.y < BoatY - HitRange)
                {
                    obj.passed = true;
                    if (obj.cell == BoatCell.Correct && obj.questionId == boatQuestionId && !missedNotice)
                    {
                        missedNotice = true;
                        status.text = "Đáp án đúng đã trôi qua — không sao, chờ lượt phao sau nhé!";
                    }
                }
                if (obj.y < -.15f) RemoveBoatObject(obj, false);
            }
            if (invulnerable > 0)
            {
                invulnerable -= dt;
                var group = boatRect.GetComponent<CanvasGroup>();
                group.alpha = invulnerable > 0 ? (Mathf.Repeat(invulnerable * 8, 1) < .5f ? .35f : 1) : 1;
            }
        }

        private void HandleBoatInput()
        {
            if (Input.GetKeyDown(KeyCode.LeftArrow) || Input.GetKeyDown(KeyCode.A)) MoveLane(-1);
            if (Input.GetKeyDown(KeyCode.RightArrow) || Input.GetKeyDown(KeyCode.D)) MoveLane(1);
            bool down, held;
            Vector2 position;
            if (Input.touchCount > 0)
            {
                var touch = Input.GetTouch(0);
                position = touch.position;
                down = touch.phase == TouchPhase.Began;
                held = touch.phase != TouchPhase.Ended && touch.phase != TouchPhase.Canceled;
                if (down && EventSystem.current != null && EventSystem.current.IsPointerOverGameObject(touch.fingerId)) return;
            }
            else
            {
                position = Input.mousePosition;
                down = Input.GetMouseButtonDown(0);
                held = Input.GetMouseButton(0);
                if (down && EventSystem.current != null && EventSystem.current.IsPointerOverGameObject()) return;
            }
            if (down) { dragging = true; dragOrigin = position.x; }
            if (!held) { dragging = false; return; }
            if (!dragging) return;
            float threshold = Screen.width * boat.swipeThreshold;
            float dx = position.x - dragOrigin;
            if (Mathf.Abs(dx) >= threshold)
            {
                MoveLane(dx > 0 ? 1 : -1);
                dragOrigin = position.x;
            }
        }

        private void MoveLane(int direction)
        {
            boatLane = Mathf.Clamp(boatLane + direction, 0, BoatRules.LaneCount - 1);
        }

        private void PlaceBoat()
        {
            if (boatRect == null) return;
            boatRect.anchorMin = boatRect.anchorMax = new Vector2((boatX + .5f) / BoatRules.LaneCount, BoatY);
            boatRect.localRotation = Quaternion.Euler(0, 0, reduceMotion ? 0 : (boatX - boatLane) * 14);
        }

        private static void PlaceOnRiver(RectTransform rect, int lane, float y)
        {
            rect.anchorMin = rect.anchorMax = new Vector2((lane + .5f) / BoatRules.LaneCount, y);
        }

        private void SpawnRow()
        {
            bool answerAllowed = true;
            foreach (var obj in boatObjects)
                if (obj.alive && !obj.passed && obj.cell != BoatCell.Obstacle && obj.questionId == boatQuestionId) answerAllowed = false;
            var row = planner.Next(answerAllowed, boatCorrect / (float)Mathf.Max(1, boat.questionsToWin));
            boatRowsSpawned++;
            // Warm-up: the first two rows never put an obstacle in the boat's lane, so a new player is not hit before steering.
            if (boatRowsSpawned <= 2 && row.Lanes[boatLane] == BoatCell.Obstacle)
            {
                row.Lanes[boatLane] = BoatCell.Empty;
                for (int l = 0; l < BoatRules.LaneCount; l++)
                    if (l != boatLane && row.Lanes[l] == BoatCell.Empty) { row.Lanes[l] = BoatCell.Obstacle; break; }
            }
            int wrongIndex = current.CorrectIndex == 0 ? 1 : 0;
            for (int lane = 0; lane < BoatRules.LaneCount; lane++)
            {
                var cell = row.Lanes[lane];
                if (cell == BoatCell.Empty) continue;
                RectTransform rect = cell == BoatCell.Obstacle
                    ? BuildObstacle()
                    : BuildBuoy(cell == BoatCell.Correct ? current.CorrectText : current.Options[wrongIndex]);
                var obj = new BoatObject { rect = rect, lane = lane, y = 1.12f, cell = cell, questionId = boatQuestionId };
                PlaceOnRiver(rect, lane, obj.y);
                boatObjects.Add(obj);
            }
            boatRect.SetAsLastSibling();
        }

        private void RemoveBoatObject(BoatObject obj, bool burst)
        {
            if (!obj.alive) return;
            obj.alive = false;
            if (burst) Burst(obj.rect, obj.cell == BoatCell.Obstacle ? new Color32(200, 230, 250, 255) : (Color)Gold, 10);
            Recycle(obj.rect);
        }

        // ---- object pool: rocks, logs and buoys are reused instead of created and destroyed every row
        private readonly Dictionary<string, Stack<RectTransform>> boatPool = new Dictionary<string, Stack<RectTransform>>();

        private void Recycle(RectTransform rect)
        {
            if (rect == null) return;
            if (river == null || rect.parent != river) { Destroy(rect.gameObject); return; }
            rect.gameObject.SetActive(false);
            rect.localScale = Vector3.one;
            rect.localRotation = Quaternion.identity;
            if (!boatPool.TryGetValue(rect.name, out var stack)) boatPool[rect.name] = stack = new Stack<RectTransform>();
            stack.Push(rect);
        }

        private RectTransform FromPool(string name)
        {
            if (!boatPool.TryGetValue(name, out var stack)) return null;
            while (stack.Count > 0)
            {
                var rect = stack.Pop();
                if (rect == null) continue;   // the river was rebuilt
                rect.gameObject.SetActive(true);
                rect.SetAsLastSibling();
                return rect;
            }
            return null;
        }

        private void PickCorrect(BoatObject obj)
        {
            RemoveBoatObject(obj, true);
            CountAnswer(true, boatRect);
            if (!reduceMotion) StartCoroutine(Pop(boatRect, .3f));
            Sfx(pickupClip);
            Sfx(correctClip);
            if (boatWrongThisQuestion == 0) boatFirstTry++;
            boatCorrect++;
            UpdateBoatProgress();
            FloatText(boatRect, "Đúng rồi!", new Color32(200, 255, 190, 255));
            if (boatCorrect >= boat.questionsToWin)
            {
                StartCoroutine(BoatWin());
                return;
            }
            NextBoatQuestion();
        }

        private void PickWrong(BoatObject obj)
        {
            RemoveBoatObject(obj, true);
            CountAnswer(false);
            Sfx(retryClip);
            boatWrongThisQuestion++;
            boatWrongTotal++;
            FloatText(boatRect, "Sai rồi", new Color32(255, 210, 170, 255));
            status.text = "Chưa đúng! Gợi ý: " + current.Hint + " Chờ phao đúng ở lượt sau nhé.";
            // The paired correct buoy of this row cannot be reached any more; allow a new row.
            foreach (var other in boatObjects)
                if (other.alive && other.cell == BoatCell.Correct && other.questionId == boatQuestionId && Mathf.Abs(other.y - obj.y) < .02f) other.passed = true;
        }

        private void HitObstacle(BoatObject obj)
        {
            if (shieldArmed)
            {
                // Protection shield: the hit breaks the shield instead of costing a life.
                RemoveBoatObject(obj, true);
                ShieldBlocks(boatRect);
                Sfx(splashClip);
                invulnerable = boat.invulnerableSeconds * .6f;
                status.text = "Khiên bảo vệ đã đỡ cú va chạm! Thuyền không bị hư hại.";
                return;
            }
            RemoveBoatObject(obj, true);
            boatLives--;
            boatHits++;
            Sfx(splashClip);
            Sfx(playerHurtClip);
            SetHearts(boatLives, boat.lives);
            FloatText(boatRect, "-1 mạng", new Color32(255, 160, 160, 255));
            StartCoroutine(Shake(river, .3f, 8));
            StartCoroutine(CameraShake(.25f, 4));
            Burst(boatRect, new Color32(200, 235, 255, 255), 14);
            if (boatLives <= 0)
            {
                StartCoroutine(BoatLose());
                return;
            }
            invulnerable = boat.invulnerableSeconds;
            status.text = "Ối! Thuyền va phải vật cản. Em được bảo vệ " + boat.invulnerableSeconds.ToString("0.#") + " giây.";
        }

        private IEnumerator BoatWin()
        {
            boatEnded = true;
            phase = Phase.Result;
            foreach (var obj in boatObjects) RemoveBoatObject(obj, false);
            boatObjects.Clear();
            questionLabel.text = "Về đích!";
            status.text = "Thuyền đã cập bến an toàn!";
            boatRect.GetComponent<CanvasGroup>().alpha = 1;
            var dock = Panel("Dock", river, new Color32(160, 112, 70, 255), new Vector2(.05f, 1.05f), new Vector2(.95f, 1.2f), Shapes.Rounded);
            for (int i = 0; i < 6; i++) Part("Dock Post", dock, new Color32(120, 80, 50, 255), Shapes.Rounded, new Vector2(-200 + i * 80, -10), new Vector2(14, 40));
            musicSource.Stop();
            yield return Tween(1.2f, p =>
            {
                float y = Mathf.Lerp(1.05f, .62f, reduceMotion ? 1 : p);
                dock.anchorMin = new Vector2(.05f, y);
                dock.anchorMax = new Vector2(.95f, y + .15f);
                dock.offsetMin = dock.offsetMax = Vector2.zero;
            });
            Vector2 start = boatRect.anchorMin;
            yield return Tween(.8f, p => boatRect.anchorMin = boatRect.anchorMax = new Vector2(Mathf.Lerp(start.x, .5f, p), Mathf.Lerp(BoatY, .5f, reduceMotion ? 1 : p)));
            int stars = ProgressRules.BoatStars(true, boatFirstTry, boat.questionsToWin, boatLives);
            RecordWin(stars, ScoreFor(boatFirstTry, boatLives, stars));
            Sfx(completeClip);
            Burst(boatRect, Gold, 18, Shapes.Star);
            ShowWinPanel("Về đích thành công!", stars,
                "Đúng ngay lần nhặt đầu: " + boatFirstTry + "/" + boat.questionsToWin + " • Phao sai: " + boatWrongTotal
                + "\nCòn " + boatLives + "/" + boat.lives + " mạng • Va chạm: " + boatHits + "\n" + stars + "/3 sao • +" + awardedXp + " XP • " + ScoreLine() + "\n" + GoldLine(),
                stars == 3 ? "Tuyệt vời! Em vừa chèo thuyền vừa giải toán giỏi!" : "Em đã về đích! Giữ đủ mạng và nhặt đúng ngay để được 3 sao.",
                PrepareBoat);
        }

        private IEnumerator BoatLose()
        {
            boatEnded = true;
            phase = Phase.Result;
            musicSource.Stop();
            Sfx(failureClip);
            boatRect.GetComponent<CanvasGroup>().alpha = 1;
            questionLabel.text = "Thuyền hết mạng!";
            yield return Tween(.8f, p => boatRect.localRotation = Quaternion.Euler(0, 0, reduceMotion ? 0 : Mathf.Sin(p * Mathf.PI * 3) * 15));
            ShowResultPanel("Thuyền hết mạng!", 0,
                "Đã đúng: " + boatCorrect + "/" + boat.questionsToWin + " • Va chạm: " + boatHits,
                "Đừng nản! Nhìn trước làn đường và chuyển làn sớm hơn nhé.", "Chơi lại", PrepareBoat);
        }

        // ================================================================ building

        private void BuildBoatWorld()
        {
            Backdrop("bg_stage_forest", new Color32(170, 205, 170, 255));   // jungle on both banks, darker so the river stands out
            riverDecor.Clear();
            boatObjects.Clear();
            boatPool.Clear();
            for (int i = 0; i < 12; i++)
            {
                float y = i / 10f;
                riverDecor.Add(Decor(i % 2 == 0 ? .08f : .2f, y, new Color32(52, 112, 62, 255), new Vector2(90, 80)));
                riverDecor.Add(Decor(i % 2 == 0 ? .9f : .8f, y + .05f, new Color32(52, 112, 62, 255), new Vector2(90, 80)));
            }
            river = Rect("River", new Color32(56, 134, 176, 255), .3f, 0, .7f, 1);
            Panel("Left Shore", river, new Color32(222, 204, 150, 255), new Vector2(-.03f, 0), new Vector2(0, 1));
            Panel("Right Shore", river, new Color32(222, 204, 150, 255), new Vector2(1, 0), new Vector2(1.03f, 1));
            for (int lane = 1; lane < BoatRules.LaneCount; lane++)
                Panel("Lane Line", river, new Color32(255, 255, 255, 40), new Vector2(lane / 3f - .004f, 0), new Vector2(lane / 3f + .004f, 1));
            for (int i = 0; i < 14; i++)
            {
                var ripple = Panel("Ripple", river, new Color32(150, 210, 235, 110), Vector2.zero, Vector2.zero, Shapes.Rounded);
                ripple.sizeDelta = new Vector2(Random.Range(30, 60), 7);
                ripple.anchorMin = ripple.anchorMax = new Vector2(Random.Range(.08f, .92f), i / 12f);
                riverDecor.Add(ripple);
            }
            boatRect = CharacterRoot("Boat", river, new Vector2(76, 116));
            boatRect.pivot = new Vector2(.5f, .5f);
            boatRect.gameObject.AddComponent<CanvasGroup>();
            var wake = Part("Wake", boatRect, new Color32(210, 236, 248, 150), Shapes.Triangle, new Vector2(0, -66), new Vector2(70, 40), 180);
            Ambient.Add(wake, Ambient.Mode.Squash, .18f, 6);
            for (int i = 0; i < 2; i++) Ambient.Add(Part("Wake Foam", wake, new Color32(240, 250, 255, 180), Shapes.Circle, new Vector2(i == 0 ? -22 : 22, -8), new Vector2(14, 10)), Ambient.Mode.Pulse, .35f, 7, i * 1.5f);
            Part("Hull", boatRect, new Color32(150, 94, 52, 255), Shapes.Leaf, new Vector2(0, 0), new Vector2(70, 116));
            Part("Inside", boatRect, new Color32(196, 140, 88, 255), Shapes.Leaf, new Vector2(0, 0), new Vector2(50, 92));
            var oar = Part("Oar", boatRect, new Color32(120, 80, 50, 255), Shapes.Rounded, new Vector2(0, -4), new Vector2(96, 6), 20);
            Part("Oar Blade", oar, new Color32(120, 80, 50, 255), Shapes.Leaf, new Vector2(46, 4), new Vector2(14, 24), 0);
            Part("Oar Blade", oar, new Color32(120, 80, 50, 255), Shapes.Leaf, new Vector2(-46, -4), new Vector2(14, 24), 0);
            Ambient.Add(oar, Ambient.Mode.Sway, 22, 5.5f);   // paddling
            Part("Shirt", boatRect, new Color32(239, 179, 56, 255), Shapes.Circle, new Vector2(0, -4), new Vector2(34, 30));
            Part("Head", boatRect, new Color32(244, 191, 139, 255), Shapes.Circle, new Vector2(0, 14), new Vector2(28, 28));
            Part("Hat", boatRect, new Color32(204, 151, 80, 255), Shapes.Circle, new Vector2(0, 20), new Vector2(34, 20));
            Part("Hat Top", boatRect, new Color32(240, 204, 128, 255), Shapes.Circle, new Vector2(0, 22), new Vector2(18, 12));
            CharacterSkin.ApplyBoat(boatRect, SkinManager.Equipped);   // the rower wears the equipped outfit
        }

        private RectTransform Decor(float x, float y, Color32 color, Vector2 size)
        {
            var bush = Panel("Shore Bush", worldRoot, color, Vector2.zero, Vector2.zero, Shapes.Circle);
            bush.sizeDelta = size;
            bush.anchorMin = bush.anchorMax = new Vector2(x, y);
            Part("Bush Light", bush, new Color32(80, 150, 84, 255), Shapes.Circle, new Vector2(-10, 10), size * .55f);
            return bush;
        }

        private RectTransform BuildObstacle()
        {
            bool rock = Random.value < .5f;
            var pooled = FromPool(rock ? "Obstacle Rock" : "Obstacle Log");
            if (pooled != null) return pooled;
            var root = Panel(rock ? "Obstacle Rock" : "Obstacle Log", river, Color.clear, Vector2.zero, Vector2.zero);
            root.sizeDelta = new Vector2(120, 70);
            if (rock)
            {
                Part("Rock", root, new Color32(122, 128, 136, 255), Shapes.Circle, new Vector2(-14, 0), new Vector2(76, 60));
                Part("Rock", root, new Color32(146, 152, 160, 255), Shapes.Circle, new Vector2(22, -4), new Vector2(56, 48));
                Part("Rock Shine", root, new Color32(186, 192, 198, 255), Shapes.Circle, new Vector2(-24, 12), new Vector2(20, 12));
                Part("Foam", root, new Color32(230, 246, 252, 200), Shapes.Rounded, new Vector2(0, -28), new Vector2(110, 10));
            }
            else
            {
                Part("Log", root, new Color32(140, 92, 54, 255), Shapes.Rounded, Vector2.zero, new Vector2(124, 40));
                Part("Log End", root, new Color32(206, 160, 104, 255), Shapes.Circle, new Vector2(56, 0), new Vector2(30, 40));
                Part("Ring", root, new Color32(160, 110, 66, 255), Shapes.Circle, new Vector2(56, 0), new Vector2(14, 20));
                Part("Branch", root, new Color32(120, 78, 46, 255), Shapes.Rounded, new Vector2(-20, 22), new Vector2(34, 8), 30);
            }
            return root;
        }

        private RectTransform BuildBuoy(string text)
        {
            var pooled = FromPool("Answer Buoy");
            if (pooled != null) { pooled.GetComponentInChildren<Text>().text = text; return pooled; }
            var root = Panel("Answer Buoy", river, Color.clear, Vector2.zero, Vector2.zero);
            root.sizeDelta = new Vector2(104, 104);
            Part("Ring", root, new Color32(244, 120, 70, 255), Shapes.Circle, Vector2.zero, new Vector2(104, 104));
            Part("Stripe", root, Color.white, Shapes.Rounded, Vector2.zero, new Vector2(104, 18), 45);
            Part("Stripe", root, Color.white, Shapes.Rounded, Vector2.zero, new Vector2(104, 18), -45);
            Part("Center", root, new Color32(255, 250, 236, 255), Shapes.Circle, Vector2.zero, new Vector2(74, 74));
            var label = Label(text, root, 30, new Vector2(.15f, .2f), new Vector2(.85f, .8f), true);
            label.color = DarkGreen;
            label.alignment = TextAnchor.MiddleCenter;
            return root;
        }
    }
}
