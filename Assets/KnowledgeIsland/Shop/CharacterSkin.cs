using UnityEngine;
using UnityEngine.UI;

namespace KnowledgeIsland
{
    // The explorer rig (built from parts, same art style as the rest of the island) and its outfits.
    // Build() is used by every stage and by the shop preview, Apply() dresses it, so the outfit chosen
    // in the shop is exactly what appears in gameplay. ApplyBoat() dresses the rower of stage 6.
    public static class CharacterSkin
    {
        public static readonly Color32 SkinTone = new Color32(244, 191, 139, 255);
        private static readonly Color32 Dark = new Color32(70, 50, 42, 255);

        private static RectTransform Part(string name, Transform parent, Color color, Sprite sprite, Vector2 position, Vector2 size, float rotation = 0)
        {
            var rect = UiKit.Panel(name, parent, color, new Vector2(.5f, .5f), new Vector2(.5f, .5f), sprite);
            rect.sizeDelta = size;
            rect.anchoredPosition = position;
            rect.localRotation = Quaternion.Euler(0, 0, rotation);
            return rect;
        }

        // Root: 60 × 86 canvas units, pivot at the feet. Part names are used by gameplay (vine stage arms).
        public static RectTransform Build(Transform parent, string name = "Little Explorer")
        {
            var root = UiKit.Panel(name, parent, Color.clear, Vector2.zero, Vector2.zero);
            root.pivot = new Vector2(.5f, 0);
            root.sizeDelta = new Vector2(60, 86);
            Part("Backpack", root, new Color32(144, 95, 57, 255), Shapes.Rounded, new Vector2(-20, -2), new Vector2(18, 30));
            Part("Left Arm", root, SkinTone, Shapes.Rounded, new Vector2(-11, 29), new Vector2(8, 50), -14).gameObject.SetActive(false);
            Part("Right Arm", root, SkinTone, Shapes.Rounded, new Vector2(11, 26), new Vector2(8, 46), 14).gameObject.SetActive(false);
            Part("Left Boot", root, Dark, Shapes.Rounded, new Vector2(-9, -37), new Vector2(15, 12));
            Part("Right Boot", root, Dark, Shapes.Rounded, new Vector2(9, -37), new Vector2(15, 12));
            Part("Trousers", root, new Color32(55, 90, 100, 255), Shapes.Rounded, new Vector2(0, -24), new Vector2(30, 20));
            Part("Shirt", root, new Color32(239, 179, 56, 255), Shapes.Rounded, new Vector2(0, -4), new Vector2(36, 30));
            Part("Left Hand", root, SkinTone, Shapes.Circle, new Vector2(-20, -10), new Vector2(11, 11));
            Part("Right Hand", root, SkinTone, Shapes.Circle, new Vector2(20, -10), new Vector2(11, 11));
            Part("Face", root, SkinTone, Shapes.Circle, new Vector2(0, 20), new Vector2(34, 34));
            Part("Hat Brim", root, new Color32(240, 204, 128, 255), Shapes.Rounded, new Vector2(0, 33), new Vector2(54, 9));
            Part("Hat Crown", root, new Color32(204, 151, 80, 255), Shapes.Rounded, new Vector2(0, 39), new Vector2(32, 14));
            Part("Left Eye", root, Dark, Shapes.Circle, new Vector2(-6, 21), new Vector2(5, 6));
            Part("Right Eye", root, Dark, Shapes.Circle, new Vector2(7, 21), new Vector2(5, 6));
            Part("Cheek", root, new Color32(240, 150, 140, 255), Shapes.Circle, new Vector2(12, 14), new Vector2(6, 4));
            Part("Smile", root, Dark, Shapes.Rounded, new Vector2(1, 12), new Vector2(9, 3));
            // gentle breathing: the head bobs, the hands follow a little later
            foreach (Transform part in root)
            {
                string n = part.name;
                if (n.Contains("Face") || n.Contains("Hat") || n.Contains("Eye") || n == "Cheek" || n == "Smile")
                    Ambient.Add(part, Ambient.Mode.Bob, 1.6f, 2.2f, 0);
            }
            Ambient.Add(root.Find("Left Hand"), Ambient.Mode.Bob, 1.5f, 2.2f, .6f);
            Ambient.Add(root.Find("Right Hand"), Ambient.Mode.Bob, 1.5f, 2.2f, .6f);
            root.gameObject.AddComponent<CharacterAnimator>();
            root.gameObject.AddComponent<CharacterBlink>();
            return root;
        }

        private static void Tint(Transform root, string part, Color color)
        {
            var t = root.Find(part);
            if (t != null) t.GetComponent<Image>().color = color;
        }

        private static void Clear(Transform root)
        {
            for (int i = root.childCount - 1; i >= 0; i--)
            {
                var child = root.GetChild(i);
                if (child.name.StartsWith("Skin ")) { child.gameObject.SetActive(false); child.SetParent(null, false); Object.Destroy(child.gameObject); }
            }
        }

        public static void Apply(RectTransform root, SkinData skin)
        {
            if (root == null || skin == null) return;
            Clear(root);
            Tint(root, "Shirt", skin.shirt);
            Tint(root, "Trousers", skin.trousers);
            Tint(root, "Left Boot", skin.boots);
            Tint(root, "Right Boot", skin.boots);
            Tint(root, "Backpack", skin.backpack);
            Tint(root, "Hat Brim", skin.headTrim);
            Tint(root, "Hat Crown", skin.headMain);
            bool hat = skin.headgear == SkinHeadgear.ExplorerHat;
            root.Find("Hat Brim").gameObject.SetActive(hat);
            root.Find("Hat Crown").gameObject.SetActive(hat);

            // behind the body: aura glow and cape
            int behind = 0;
            if (skin.aura.a > 0)
            {
                var aura = Part("Skin Aura", root, skin.aura, ShopArt.Get("glow"), new Vector2(0, 4), new Vector2(120, 140));
                aura.SetSiblingIndex(behind++);
                Ambient.Add(aura, Ambient.Mode.Pulse, .08f, 2f);
            }
            if (skin.cape)
            {
                var cape = Part("Skin Cape", root, skin.capeColor, Shapes.Rounded, new Vector2(0, -10), new Vector2(42, 46));
                cape.pivot = new Vector2(.5f, 1);
                cape.anchoredPosition = new Vector2(0, 12);
                cape.SetSiblingIndex(behind++);
                Part("Skin Cape Hem", cape, skin.accent, Shapes.Rounded, new Vector2(0, -21), new Vector2(42, 5));
                Ambient.Add(cape, Ambient.Mode.Sway, 4, 2.4f, .4f);
            }

            // on the body: belt / buttons / trim in the accent colour
            var trim = Part("Skin Trim", root, Color.clear, null, Vector2.zero, Vector2.zero);
            Part("Skin Belt", trim, skin.accent, Shapes.Rounded, new Vector2(0, -15), new Vector2(34, 5));
            switch (skin.headgear)
            {
                case SkinHeadgear.CaptainHat:
                    for (int i = 0; i < 3; i++) Part("Skin Button", trim, skin.accent, Shapes.Circle, new Vector2(0, 6 - i * 7), new Vector2(5, 5));
                    Part("Skin Epaulette", trim, skin.accent, Shapes.Rounded, new Vector2(-17, 9), new Vector2(10, 5));
                    Part("Skin Epaulette", trim, skin.accent, Shapes.Rounded, new Vector2(17, 9), new Vector2(10, 5));
                    break;
                case SkinHeadgear.KnightHelmet:
                case SkinHeadgear.DragonHelm:
                    Part("Skin Chest Plate", trim, skin.headMain, Shapes.Rounded, new Vector2(0, -2), new Vector2(24, 18));
                    Part("Skin Emblem", trim, skin.accent, Shapes.Star, new Vector2(0, -2), new Vector2(12, 12));
                    break;
                case SkinHeadgear.WizardHat:
                    Part("Skin Robe Star", trim, skin.accent, Shapes.Star, new Vector2(-8, -3), new Vector2(9, 9));
                    Part("Skin Robe Star", trim, skin.accent, Shapes.Star, new Vector2(9, 3), new Vector2(7, 7));
                    break;
                case SkinHeadgear.LeafHood:
                    Part("Skin Leaf Badge", trim, skin.accent, Shapes.Leaf, new Vector2(-9, 2), new Vector2(9, 14), 30);
                    break;
            }
            trim.SetSiblingIndex(root.Find("Shirt").GetSiblingIndex() + 1);

            // head: headgear in its own bobbing container, above the face
            var head = Part("Skin Headgear", root, Color.clear, null, Vector2.zero, Vector2.zero);
            Color darker = Color.Lerp(skin.headMain, Color.black, .25f);
            switch (skin.headgear)
            {
                case SkinHeadgear.LeafHood:
                {
                    var hood = Part("Skin Hood", root, skin.headMain, Shapes.Circle, new Vector2(0, 23), new Vector2(46, 44));
                    hood.SetSiblingIndex(root.Find("Face").GetSiblingIndex());
                    Ambient.Add(hood, Ambient.Mode.Bob, 1.6f, 2.2f, 0);
                    Part("Leaf", head, skin.headTrim, Shapes.Leaf, new Vector2(-9, 44), new Vector2(12, 24), 24);
                    Part("Leaf", head, skin.headMain, Shapes.Leaf, new Vector2(8, 46), new Vector2(12, 24), -20);
                    Part("Leaf", head, skin.headTrim, Shapes.Leaf, new Vector2(0, 39), new Vector2(34, 10), 90);
                    break;
                }
                case SkinHeadgear.KnightHelmet:
                    Part("Dome", head, skin.headMain, Shapes.Circle, new Vector2(0, 36), new Vector2(42, 26));
                    Part("Band", head, skin.headTrim, Shapes.Rounded, new Vector2(0, 27), new Vector2(42, 6));
                    Part("Guard", head, skin.headMain, Shapes.Rounded, new Vector2(-18, 18), new Vector2(7, 16));
                    Part("Guard", head, skin.headMain, Shapes.Rounded, new Vector2(18, 18), new Vector2(7, 16));
                    var plume = Part("Plume", head, skin.capeColor, Shapes.Leaf, new Vector2(2, 52), new Vector2(11, 26), -12);
                    Ambient.Add(plume, Ambient.Mode.Sway, 6, 3f);
                    Part("Shine", head, new Color(1, 1, 1, .55f), Shapes.Circle, new Vector2(-9, 41), new Vector2(9, 6));
                    break;
                case SkinHeadgear.CaptainHat:
                    Part("Cap Top", head, skin.headMain, Shapes.Rounded, new Vector2(0, 41), new Vector2(40, 17));
                    Part("Cap Band", head, skin.headTrim, Shapes.Rounded, new Vector2(0, 35), new Vector2(40, 4));
                    Part("Cap Brim", head, darker, Shapes.Rounded, new Vector2(4, 31), new Vector2(46, 7));
                    Part("Cap Badge", head, skin.headTrim, Shapes.Star, new Vector2(0, 42), new Vector2(11, 11));
                    break;
                case SkinHeadgear.WizardHat:
                    var cone = Part("Cone", head, skin.headMain, Shapes.Triangle, new Vector2(3, 55), new Vector2(36, 44), -10);
                    Ambient.Add(cone, Ambient.Mode.Sway, 3, 1.8f);
                    Part("Hat Band", head, skin.headTrim, Shapes.Rounded, new Vector2(0, 37), new Vector2(32, 5));
                    Part("Brim", head, darker, Shapes.Rounded, new Vector2(0, 33), new Vector2(56, 8));
                    Part("Hat Star", head, skin.headTrim, Shapes.Star, new Vector2(5, 50), new Vector2(11, 11));
                    break;
                case SkinHeadgear.DragonHelm:
                    Part("Horn", head, skin.headTrim, Shapes.Triangle, new Vector2(-15, 48), new Vector2(10, 22), 28);
                    Part("Horn", head, skin.headTrim, Shapes.Triangle, new Vector2(15, 48), new Vector2(10, 22), -28);
                    Part("Dome", head, skin.headMain, Shapes.Circle, new Vector2(0, 36), new Vector2(42, 26));
                    Part("Ridge", head, skin.accent, Shapes.Triangle, new Vector2(0, 49), new Vector2(10, 12));
                    Part("Band", head, skin.headTrim, Shapes.Rounded, new Vector2(0, 27), new Vector2(42, 6));
                    Part("Scale", head, darker, Shapes.Circle, new Vector2(-8, 37), new Vector2(7, 6));
                    Part("Scale", head, darker, Shapes.Circle, new Vector2(8, 37), new Vector2(7, 6));
                    break;
            }
            Ambient.Add(head, Ambient.Mode.Bob, 1.6f, 2.2f, 0);

            if (skin.sparkles)
                for (int i = 0; i < 3; i++)
                {
                    var spark = Part("Skin Sparkle", root, i == 1 ? (Color)skin.accent : Color.white, ShopArt.Get("sparkle"), new Vector2(-30 + i * 30, 40 + (i % 2) * 22), Vector2.one * (9 + i * 2));
                    Ambient.Add(spark, Ambient.Mode.Pulse, .45f, 3.2f + i, i * 1.7f);
                }
        }

        // The rower of stage 6 (seen from above): shirt, hat colours, cape and a headgear hint.
        public static void ApplyBoat(RectTransform boat, SkinData skin)
        {
            if (boat == null || skin == null) return;
            Clear(boat);
            Tint(boat, "Shirt", skin.shirt);
            Tint(boat, "Hat", skin.headMain);
            Tint(boat, "Hat Top", skin.headTrim);
            var shirt = boat.Find("Shirt");
            if (skin.cape)
            {
                var cape = Part("Skin Cape", boat, skin.capeColor, Shapes.Rounded, new Vector2(0, -16), new Vector2(34, 22));
                cape.SetSiblingIndex(shirt.GetSiblingIndex());
                Ambient.Add(cape, Ambient.Mode.Sway, 5, 3f);
            }
            switch (skin.headgear)
            {
                case SkinHeadgear.WizardHat:
                    Part("Skin Hat Star", boat, skin.headTrim, Shapes.Star, new Vector2(0, 24), new Vector2(14, 14));
                    break;
                case SkinHeadgear.DragonHelm:
                    Part("Skin Horn", boat, skin.headTrim, Shapes.Triangle, new Vector2(-14, 30), new Vector2(8, 14), 25);
                    Part("Skin Horn", boat, skin.headTrim, Shapes.Triangle, new Vector2(14, 30), new Vector2(8, 14), -25);
                    break;
                case SkinHeadgear.KnightHelmet:
                    Part("Skin Plume", boat, skin.capeColor, Shapes.Leaf, new Vector2(0, 32), new Vector2(9, 18));
                    break;
                case SkinHeadgear.CaptainHat:
                    Part("Skin Badge", boat, skin.headTrim, Shapes.Star, new Vector2(0, 22), new Vector2(10, 10));
                    break;
                case SkinHeadgear.LeafHood:
                    Part("Skin Leaf", boat, skin.headTrim, Shapes.Leaf, new Vector2(-6, 30), new Vector2(9, 16), 20);
                    Part("Skin Leaf", boat, skin.headTrim, Shapes.Leaf, new Vector2(6, 30), new Vector2(9, 16), -20);
                    break;
            }
        }
    }

    public enum CharacterPose { Idle, Walk, Run, Jump, Attack, Victory, Defeat }

    // Pose animation of the explorer rig: Idle (breathing via Ambient), Walk, Run, Jump, Attack, Victory,
    // Defeat. Works on the root's rotation/scale and the limbs, so it never fights the gameplay code that
    // places the explorer (anchors / anchoredPosition). MoveRoot = also hop vertically (shop preview).
    public sealed class CharacterAnimator : MonoBehaviour
    {
        public bool MoveRoot;
        public CharacterPose Pose { get; private set; }
        private bool loop, playing;
        private float t, duration;
        private Quaternion baseRotation;
        private Vector3 baseScale;
        private Vector2 basePosition;
        private RectTransform leftBoot, rightBoot, leftArm, rightArm;
        private Vector2 leftBootBase, rightBootBase;
        private bool armsShown;

        public static float Length(CharacterPose pose)
        {
            switch (pose)
            {
                case CharacterPose.Jump: return .65f;
                case CharacterPose.Attack: return .5f;
                case CharacterPose.Victory: return 1.3f;
                case CharacterPose.Defeat: return 1.2f;
                default: return 1f;
            }
        }

        public void Play(CharacterPose pose, bool repeat = false)
        {
            if (playing) Restore();
            var rect = (RectTransform)transform;
            baseRotation = rect.localRotation;
            baseScale = rect.localScale;
            basePosition = rect.anchoredPosition;
            leftBoot = transform.Find("Left Boot") as RectTransform;
            rightBoot = transform.Find("Right Boot") as RectTransform;
            leftArm = transform.Find("Left Arm") as RectTransform;
            rightArm = transform.Find("Right Arm") as RectTransform;
            if (leftBoot != null) leftBootBase = leftBoot.anchoredPosition;
            if (rightBoot != null) rightBootBase = rightBoot.anchoredPosition;
            armsShown = leftArm != null && leftArm.gameObject.activeSelf;
            Pose = pose;
            loop = repeat;
            t = 0;
            duration = Length(pose);
            playing = pose != CharacterPose.Idle;
            if (pose == CharacterPose.Victory && leftArm != null && !UiMotion.Reduced) { leftArm.gameObject.SetActive(true); rightArm.gameObject.SetActive(true); }
        }

        public void Stop()
        {
            if (playing) Restore();
            playing = false;
            Pose = CharacterPose.Idle;
        }

        private void Restore()
        {
            var rect = (RectTransform)transform;
            rect.localRotation = baseRotation;
            rect.localScale = baseScale;
            if (MoveRoot) rect.anchoredPosition = basePosition;
            if (leftBoot != null) leftBoot.anchoredPosition = leftBootBase;
            if (rightBoot != null) rightBoot.anchoredPosition = rightBootBase;
            if (leftArm != null && Pose == CharacterPose.Victory) { leftArm.gameObject.SetActive(armsShown); rightArm.gameObject.SetActive(armsShown); }
        }

        private void OnDisable() { if (playing) Stop(); }

        private void LateUpdate()
        {
            if (!playing || UiMotion.Frozen) return;
            t += Time.unscaledDeltaTime;
            if (!loop && t >= duration) { Stop(); return; }
            if (UiMotion.Reduced) return;   // poses still time out, without movement
            var rect = (RectTransform)transform;
            float p = loop ? Mathf.Repeat(t, duration) / duration : t / duration;
            float rot = 0, sx = 1, sy = 1, lift = 0;
            Vector2 lb = Vector2.zero, rb = Vector2.zero;
            switch (Pose)
            {
                case CharacterPose.Walk:
                {
                    float s = Mathf.Sin(t * 9);
                    lb = new Vector2(s * 2, Mathf.Max(0, s) * 4); rb = new Vector2(-s * 2, Mathf.Max(0, -s) * 4);
                    rot = s * 3; lift = Mathf.Abs(s) * 2;
                    break;
                }
                case CharacterPose.Run:
                {
                    float s = Mathf.Sin(t * 15);
                    lb = new Vector2(s * 4, Mathf.Max(0, s) * 7); rb = new Vector2(-s * 4, Mathf.Max(0, -s) * 7);
                    rot = -9 + s * 2; sy = 1 + Mathf.Abs(s) * .05f; lift = Mathf.Abs(s) * 5;
                    break;
                }
                case CharacterPose.Jump:
                    if (p < .2f) { float k = p / .2f; sx = 1 + .14f * k; sy = 1 - .16f * k; }
                    else if (p < .8f) { float k = (p - .2f) / .6f; sx = .92f; sy = 1.1f; lift = Mathf.Sin(k * Mathf.PI) * 46; lb = rb = new Vector2(0, 5); }
                    else { float k = (p - .8f) / .2f; sx = 1 + .1f * (1 - k); sy = 1 - .1f * (1 - k); }
                    break;
                case CharacterPose.Attack:
                    if (p < .35f) { float k = p / .35f; rot = 12 * k; sx = sy = 1 - .05f * k; }
                    else if (p < .6f) { float k = (p - .35f) / .25f; rot = Mathf.Lerp(12, -16, k); sx = sy = 1 + .1f * k; }
                    else { float k = (p - .6f) / .4f; rot = Mathf.Lerp(-16, 0, k); sx = sy = 1 + .1f * (1 - k); }
                    break;
                case CharacterPose.Victory:
                {
                    float hop = Mathf.Abs(Mathf.Sin(p * Mathf.PI * 3));
                    lift = hop * 22; rot = Mathf.Sin(t * 11) * 6;
                    sy = 1 + hop * .06f; sx = 1 - hop * .04f;
                    break;
                }
                case CharacterPose.Defeat:
                {
                    float k = Mathf.SmoothStep(0, 1, Mathf.Clamp01(p / .35f));
                    rot = 16 * k + Mathf.Sin(t * 20) * 2 * (1 - k); sy = 1 - .12f * k; sx = 1 + .05f * k;
                    break;
                }
            }
            rect.localRotation = baseRotation * Quaternion.Euler(0, 0, rot);
            rect.localScale = new Vector3(baseScale.x * sx, baseScale.y * sy, baseScale.z);
            if (MoveRoot) rect.anchoredPosition = basePosition + new Vector2(0, lift);
            if (leftBoot != null) leftBoot.anchoredPosition = leftBootBase + lb;
            if (rightBoot != null) rightBoot.anchoredPosition = rightBootBase + rb;
        }
    }

    // Eyes close for a moment every few seconds (explorer and shopkeeper).
    public sealed class CharacterBlink : MonoBehaviour
    {
        private RectTransform left, right;
        private float next = 2, closedUntil = -1;

        private void Start()
        {
            left = transform.Find("Left Eye") as RectTransform;
            right = transform.Find("Right Eye") as RectTransform;
            next = Random.Range(1.5f, 4f);
        }

        private void Update()
        {
            if (left == null || right == null) return;
            float now = Time.unscaledTime;
            if (closedUntil < 0 && now >= next)
            {
                closedUntil = now + .12f;
                left.localScale = right.localScale = new Vector3(1.2f, .15f, 1);
            }
            else if (closedUntil >= 0 && now >= closedUntil)
            {
                closedUntil = -1;
                next = now + Random.Range(2.2f, 5f);
                left.localScale = right.localScale = Vector3.one;
            }
        }
    }
}
