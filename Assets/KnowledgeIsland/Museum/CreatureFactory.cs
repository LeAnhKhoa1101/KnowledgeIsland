using System;
using System.Collections.Generic;
using UnityEngine;

namespace KnowledgeIsland
{
    // Builds the five museum creatures as real 3D models from low-poly meshes (spheres, capsules,
    // cylinders, cubes, cones) with a lit material, plus a procedural animation per species.
    // Written for this project (no third-party models), so licensing is clear and the models are tiny.
    // A designer can replace any creature with a prefab: MuseumScreen.modelOverrides (see Docs).
    public static class CreatureFactory
    {
        private static Material lit, silhouette;
        private static Mesh cone;
        private static readonly int ColorId = Shader.PropertyToID("_Color");
        private static readonly int GlossId = Shader.PropertyToID("_Glossiness");

        public static Material Lit
        {
            get
            {
                if (lit != null) return lit;
                var asset = Resources.Load<Material>("Museum/CreatureLit");
                lit = asset != null ? asset : new Material(Shader.Find("Standard"));
                return lit;
            }
        }

        public static Material Silhouette
        {
            get
            {
                if (silhouette != null) return silhouette;
                var asset = Resources.Load<Material>("Museum/Silhouette");
                silhouette = asset != null ? asset : new Material(Shader.Find("Unlit/Color")) { color = new Color(.05f, .07f, .06f) };
                return silhouette;
            }
        }

        // ------------------------------------------------------------ building blocks

        private static Transform Pivot(Transform parent, string name, Vector3 pos, Vector3 euler = default)
        {
            var t = new GameObject(name).transform;
            t.SetParent(parent, false);
            t.localPosition = pos;
            t.localEulerAngles = euler;
            return t;
        }

        private static Transform Shape(Transform parent, PrimitiveType type, string name, Vector3 pos, Vector3 scale, Color color, Vector3 euler = default, float gloss = .25f)
        {
            var go = GameObject.CreatePrimitive(type);
            go.name = name;
            var col = go.GetComponent<Collider>();
            if (col != null) UnityEngine.Object.Destroy(col);
            return Finish(go, parent, pos, scale, color, euler, gloss);
        }

        private static Transform Cone(Transform parent, string name, Vector3 pos, Vector3 scale, Color color, Vector3 euler = default, float gloss = .3f)
        {
            var go = new GameObject(name, typeof(MeshFilter), typeof(MeshRenderer));
            go.GetComponent<MeshFilter>().sharedMesh = ConeMesh;
            return Finish(go, parent, pos, scale, color, euler, gloss);
        }

        private static Transform Finish(GameObject go, Transform parent, Vector3 pos, Vector3 scale, Color color, Vector3 euler, float gloss)
        {
            var t = go.transform;
            t.SetParent(parent, false);
            t.localPosition = pos;
            t.localScale = scale;
            t.localEulerAngles = euler;
            var r = go.GetComponent<MeshRenderer>();
            r.sharedMaterial = Lit;
            var block = new MaterialPropertyBlock();
            block.SetColor(ColorId, color);
            block.SetFloat(GlossId, gloss);
            r.SetPropertyBlock(block);
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;
            return t;
        }

        // Unit cone: base radius .5 at y = 0, apex at y = 1 (14 sides).
        private static Mesh ConeMesh
        {
            get
            {
                if (cone != null) return cone;
                const int sides = 14;
                var verts = new List<Vector3>();
                var tris = new List<int>();
                for (int i = 0; i < sides; i++)
                {
                    float a0 = i * Mathf.PI * 2 / sides, a1 = (i + 1) * Mathf.PI * 2 / sides;
                    var p0 = new Vector3(Mathf.Cos(a0) * .5f, 0, Mathf.Sin(a0) * .5f);
                    var p1 = new Vector3(Mathf.Cos(a1) * .5f, 0, Mathf.Sin(a1) * .5f);
                    int b = verts.Count;
                    verts.Add(p0); verts.Add(Vector3.up); verts.Add(p1);         // side
                    tris.Add(b); tris.Add(b + 1); tris.Add(b + 2);
                    b = verts.Count;
                    verts.Add(p0); verts.Add(p1); verts.Add(Vector3.zero);       // base
                    tris.Add(b); tris.Add(b + 1); tris.Add(b + 2);
                }
                cone = new Mesh { name = "Museum Cone" };
                cone.SetVertices(verts);
                cone.SetTriangles(tris, 0);
                cone.RecalculateNormals();
                cone.RecalculateBounds();
                return cone;
            }
        }

        private static void Eye(Transform parent, Vector3 pos, float size)
        {
            Shape(parent, PrimitiveType.Sphere, "Eye", pos, Vector3.one * size, Color.white, default, .9f);
            Shape(parent, PrimitiveType.Sphere, "Pupil", pos + new Vector3(size * .32f, size * .05f, 0), Vector3.one * size * .55f, new Color(.06f, .05f, .05f), default, .95f);
        }

        // ------------------------------------------------------------ public API

        public static CreatureRig Build(int index, Transform parent)
        {
            var root = new GameObject("Creature " + SaveData.CreatureIds[index]).transform;
            root.SetParent(parent, false);
            var body = Pivot(root, "Model", Vector3.zero);
            var rig = root.gameObject.AddComponent<CreatureRig>();
            switch (index)
            {
                case 0: rig.Animate = Crocodile(body); break;
                case 1: rig.Animate = Spider(body); break;
                case 2: rig.Animate = Chimpanzee(body); break;
                case 3: rig.Animate = QueenAnt(body); break;
                default: rig.Animate = Vulture(body); break;
            }
            rig.Model = body;
            Normalize(root, body, 1.55f);
            return rig;
        }

        // Scales the model so its largest side is `size` and stands it on y = 0, centred.
        public static void Normalize(Transform root, Transform model, float size)
        {
            var renderers = model.GetComponentsInChildren<Renderer>();
            if (renderers.Length == 0) return;
            var b = renderers[0].bounds;
            foreach (var r in renderers) b.Encapsulate(r.bounds);
            float largest = Mathf.Max(b.size.x, Mathf.Max(b.size.y, b.size.z));
            float k = largest > 0 ? size / largest : 1;
            model.localScale *= k;
            Vector3 offset = root.position - b.center;
            model.localPosition += new Vector3(offset.x, 0, offset.z) * k + new Vector3(0, (root.position.y - b.min.y) * k, 0);
        }

        public static void SetLocked(CreatureRig rig, bool locked)
        {
            // Locked = flat black unlit silhouette (no colours, no eyes, no animation).
            foreach (var r in rig.GetComponentsInChildren<Renderer>())
            {
                if (!rig.Original.ContainsKey(r))
                {
                    var saved = new MaterialPropertyBlock();
                    r.GetPropertyBlock(saved);
                    rig.Original[r] = (r.sharedMaterials, saved);
                }
                var original = rig.Original[r];
                if (locked)
                {
                    var mats = new Material[original.Item1.Length];
                    for (int i = 0; i < mats.Length; i++) mats[i] = Silhouette;
                    r.sharedMaterials = mats;
                    r.SetPropertyBlock(null);
                }
                else
                {
                    r.sharedMaterials = original.Item1;
                    r.SetPropertyBlock(original.Item2.isEmpty ? null : original.Item2);
                }
            }
            rig.Locked = locked;
        }

        // ------------------------------------------------------------ creatures (all face +x)

        private static Action<float> Crocodile(Transform m)
        {
            var green = new Color32(78, 140, 70, 255);
            var dark = new Color32(52, 104, 52, 255);
            var belly = new Color32(214, 214, 150, 255);
            var torso = Pivot(m, "Torso", new Vector3(0, .26f, 0));
            Shape(torso, PrimitiveType.Sphere, "Body", Vector3.zero, new Vector3(1.0f, .32f, .5f), green);
            Shape(torso, PrimitiveType.Sphere, "Belly", new Vector3(0, -.05f, 0), new Vector3(.94f, .22f, .44f), belly);
            for (int i = 0; i < 6; i++)
                Shape(torso, PrimitiveType.Cube, "Scute", new Vector3(-.38f + i * .14f, .15f, (i % 2 == 0 ? .06f : -.06f)), new Vector3(.08f, .07f, .08f), dark, new Vector3(0, 45, 0));
            var head = Pivot(torso, "Head", new Vector3(.45f, .02f, 0));
            Shape(head, PrimitiveType.Sphere, "Skull", new Vector3(.08f, 0, 0), new Vector3(.32f, .2f, .32f), green);
            Eye(head, new Vector3(.1f, .12f, .09f), .1f);
            Eye(head, new Vector3(.1f, .12f, -.09f), .1f);
            var upper = Pivot(head, "Upper Jaw", new Vector3(.14f, .02f, 0));
            Shape(upper, PrimitiveType.Cube, "Snout", new Vector3(.24f, .02f, 0), new Vector3(.48f, .08f, .22f), green);
            Shape(upper, PrimitiveType.Sphere, "Snout Tip", new Vector3(.47f, .02f, 0), new Vector3(.12f, .09f, .21f), green);
            Shape(upper, PrimitiveType.Sphere, "Nostril", new Vector3(.47f, .07f, .04f), Vector3.one * .03f, new Color(.1f, .15f, .1f));
            Shape(upper, PrimitiveType.Sphere, "Nostril", new Vector3(.47f, .07f, -.04f), Vector3.one * .03f, new Color(.1f, .15f, .1f));
            var lower = Pivot(head, "Lower Jaw", new Vector3(.14f, -.03f, 0));
            Shape(lower, PrimitiveType.Cube, "Jaw", new Vector3(.23f, -.02f, 0), new Vector3(.46f, .06f, .2f), belly);
            Shape(lower, PrimitiveType.Cube, "Mouth", new Vector3(.22f, .015f, 0), new Vector3(.4f, .01f, .16f), new Color32(200, 90, 90, 255));
            for (int i = 0; i < 5; i++)
                for (int s = -1; s <= 1; s += 2)
                {
                    Cone(upper, "Tooth", new Vector3(.08f + i * .085f, -.03f, s * .09f), new Vector3(.035f, .05f, .035f), Color.white, new Vector3(180, 0, 0));
                    Cone(lower, "Tooth", new Vector3(.12f + i * .08f, .01f, s * .08f), new Vector3(.03f, .045f, .03f), Color.white);
                }
            var tail = new Transform[3];
            var parentT = Pivot(torso, "Tail Root", new Vector3(-.46f, 0, 0));
            float[] len = { .42f, .36f, .3f };
            float[] wid = { .3f, .22f, .14f };
            for (int i = 0; i < 3; i++)
            {
                tail[i] = parentT;
                if (i < 2) Shape(parentT, PrimitiveType.Sphere, "Tail", new Vector3(-len[i] * .5f, 0, 0), new Vector3(len[i] + .08f, wid[i] * .7f, wid[i]), green);
                else Cone(parentT, "Tail Tip", Vector3.zero, new Vector3(.12f, len[i], .12f), green, new Vector3(0, 0, 90));
                Shape(parentT, PrimitiveType.Cube, "Tail Scute", new Vector3(-len[i] * .5f, wid[i] * .36f, 0), new Vector3(.06f, .06f, .06f), dark, new Vector3(0, 45, 0));
                if (i < 2) parentT = Pivot(parentT, "Tail Joint", new Vector3(-len[i], 0, 0));
            }
            var legs = new Transform[4];
            for (int i = 0; i < 4; i++)
            {
                float x = i < 2 ? .3f : -.28f, z = i % 2 == 0 ? .24f : -.24f;
                legs[i] = Pivot(torso, "Leg", new Vector3(x, -.06f, z));
                Shape(legs[i], PrimitiveType.Capsule, "Leg", new Vector3(0, -.09f, 0), new Vector3(.09f, .1f, .09f), green);
                Shape(legs[i], PrimitiveType.Sphere, "Foot", new Vector3(.04f, -.19f, 0), new Vector3(.14f, .05f, .12f), dark);
            }
            return t =>
            {
                for (int i = 0; i < 3; i++) tail[i].localRotation = Quaternion.Euler(0, Mathf.Sin(t * 2f - i * .8f) * (10 + i * 6), 0);
                float open = Mathf.Pow(Mathf.Max(0, Mathf.Sin(t * .9f)), 3);
                upper.localRotation = Quaternion.Euler(0, 0, open * 24);
                lower.localRotation = Quaternion.Euler(0, 0, -open * 8);
                torso.localPosition = new Vector3(0, .26f + Mathf.Sin(t * 1.6f) * .008f, 0);
                head.localRotation = Quaternion.Euler(0, Mathf.Sin(t * .5f) * 8, 0);
                for (int i = 0; i < 4; i++) legs[i].localRotation = Quaternion.Euler(0, 0, Mathf.Sin(t * 2f + (i % 3 == 0 ? 0 : Mathf.PI)) * 14);
            };
        }

        private static Action<float> Spider(Transform m)
        {
            var body = new Color32(110, 76, 160, 255);
            var light = new Color32(170, 130, 214, 255);
            var legColor = new Color32(78, 54, 118, 255);
            var torso = Pivot(m, "Torso", new Vector3(0, .42f, 0));
            Shape(torso, PrimitiveType.Sphere, "Abdomen", new Vector3(-.32f, .06f, 0), new Vector3(.62f, .52f, .56f), body);
            for (int i = 0; i < 3; i++) Shape(torso, PrimitiveType.Sphere, "Spot", new Vector3(-.44f + i * .12f, .3f, 0), new Vector3(.1f, .04f, .1f), light);
            Shape(torso, PrimitiveType.Sphere, "Cephalothorax", new Vector3(.08f, 0, 0), new Vector3(.4f, .3f, .36f), light);
            Eye(torso, new Vector3(.25f, .07f, .07f), .1f);
            Eye(torso, new Vector3(.25f, .07f, -.07f), .1f);
            for (int i = 0; i < 6; i++) Shape(torso, PrimitiveType.Sphere, "Small Eye", new Vector3(.22f + (i % 3) * .01f, .13f - (i / 3) * .03f, (i % 3 - 1) * .06f + (i < 3 ? .0f : .0f)), Vector3.one * .035f, new Color(.05f, .04f, .06f), default, .95f);
            Cone(torso, "Fang", new Vector3(.27f, -.1f, .04f), new Vector3(.04f, .08f, .04f), new Color32(60, 40, 80, 255), new Vector3(180, 0, 0));
            Cone(torso, "Fang", new Vector3(.27f, -.1f, -.04f), new Vector3(.04f, .08f, .04f), new Color32(60, 40, 80, 255), new Vector3(180, 0, 0));
            var hips = new List<Transform>();
            var phases = new List<float>();
            for (int s = -1; s <= 1; s += 2)
                for (int i = 0; i < 4; i++)
                {
                    float alpha = (i - 1.5f) * 34 * Mathf.Deg2Rad;
                    var dir = new Vector3(Mathf.Sin(alpha), 0, s * Mathf.Cos(alpha));
                    var hip = Pivot(torso, "Hip", new Vector3(.08f + (i - 1.5f) * .07f, 0, s * .12f));
                    hip.localRotation = Quaternion.FromToRotation(Vector3.right, dir);
                    var thigh = Pivot(hip, "Thigh", Vector3.zero, new Vector3(0, 0, 38));
                    Shape(thigh, PrimitiveType.Capsule, "Upper Leg", new Vector3(.17f, 0, 0), new Vector3(.055f, .19f, .055f), legColor, new Vector3(0, 0, 90));
                    var knee = Pivot(thigh, "Knee", new Vector3(.34f, 0, 0), new Vector3(0, 0, -82));
                    Shape(knee, PrimitiveType.Sphere, "Knee", Vector3.zero, Vector3.one * .07f, body);
                    Shape(knee, PrimitiveType.Capsule, "Lower Leg", new Vector3(.2f, 0, 0), new Vector3(.045f, .21f, .045f), legColor, new Vector3(0, 0, 90));
                    hips.Add(thigh);
                    phases.Add((i % 2 == 0 ? 0 : Mathf.PI) + (s > 0 ? 0 : Mathf.PI));
                }
            return t =>
            {
                for (int i = 0; i < hips.Count; i++)
                {
                    float p = t * 5 + phases[i];
                    hips[i].localRotation = Quaternion.Euler(0, Mathf.Cos(p) * 12, 38 + Mathf.Max(0, Mathf.Sin(p)) * 14);
                }
                torso.localPosition = new Vector3(0, .42f + Mathf.Abs(Mathf.Sin(t * 5)) * .015f, 0);
                torso.localRotation = Quaternion.Euler(0, Mathf.Sin(t * .6f) * 10, 0);
            };
        }

        private static Action<float> Chimpanzee(Transform m)
        {
            var fur = new Color32(48, 36, 30, 255);
            var furLight = new Color32(78, 60, 48, 255);
            var skin = new Color32(222, 186, 148, 255);
            var torso = Pivot(m, "Torso", new Vector3(0, .58f, 0));
            Shape(torso, PrimitiveType.Capsule, "Body", Vector3.zero, new Vector3(.4f, .3f, .34f), fur);
            Shape(torso, PrimitiveType.Sphere, "Chest", new Vector3(.1f, -.02f, 0), new Vector3(.24f, .32f, .24f), furLight);
            var head = Pivot(torso, "Head", new Vector3(.02f, .38f, 0));
            Shape(head, PrimitiveType.Sphere, "Skull", Vector3.zero, new Vector3(.32f, .3f, .3f), fur);
            Shape(head, PrimitiveType.Sphere, "Face", new Vector3(.1f, -.03f, 0), new Vector3(.2f, .22f, .24f), skin);
            Shape(head, PrimitiveType.Sphere, "Muzzle", new Vector3(.17f, -.08f, 0), new Vector3(.13f, .11f, .17f), skin);
            Shape(head, PrimitiveType.Cube, "Brow", new Vector3(.18f, .05f, 0), new Vector3(.05f, .035f, .2f), fur);
            Shape(head, PrimitiveType.Sphere, "Ear", new Vector3(0, .01f, .17f), new Vector3(.07f, .11f, .05f), skin);
            Shape(head, PrimitiveType.Sphere, "Ear", new Vector3(0, .01f, -.17f), new Vector3(.07f, .11f, .05f), skin);
            Eye(head, new Vector3(.19f, .015f, .055f), .055f);
            Eye(head, new Vector3(.19f, .015f, -.055f), .055f);
            Shape(head, PrimitiveType.Cube, "Mouth", new Vector3(.235f, -.11f, 0), new Vector3(.01f, .015f, .08f), new Color32(90, 50, 40, 255));
            var shoulders = new Transform[2];
            var elbows = new Transform[2];
            for (int s = 0; s < 2; s++)
            {
                float z = s == 0 ? .22f : -.22f;
                shoulders[s] = Pivot(torso, "Shoulder", new Vector3(0, .18f, z));
                Shape(shoulders[s], PrimitiveType.Capsule, "Upper Arm", new Vector3(0, -.17f, 0), new Vector3(.09f, .17f, .09f), fur);
                elbows[s] = Pivot(shoulders[s], "Elbow", new Vector3(0, -.34f, 0));
                Shape(elbows[s], PrimitiveType.Capsule, "Forearm", new Vector3(0, -.17f, 0), new Vector3(.08f, .17f, .08f), fur);
                Shape(elbows[s], PrimitiveType.Sphere, "Hand", new Vector3(.01f, -.36f, 0), new Vector3(.1f, .08f, .1f), skin);
            }
            for (int s = 0; s < 2; s++)
            {
                var hip = Pivot(torso, "Hip", new Vector3(0, -.28f, s == 0 ? .11f : -.11f));
                Shape(hip, PrimitiveType.Capsule, "Leg", new Vector3(0, -.12f, 0), new Vector3(.1f, .14f, .1f), fur);
                Shape(hip, PrimitiveType.Sphere, "Foot", new Vector3(.06f, -.27f, 0), new Vector3(.16f, .05f, .1f), skin);
            }
            return t =>
            {
                torso.localScale = new Vector3(1, 1 + Mathf.Sin(t * 2.2f) * .015f, 1);
                head.localRotation = Quaternion.Euler(0, Mathf.Sin(t * .7f) * 25, Mathf.Sin(t * 1.3f) * 4);
                // every 5 s: a big wave with the near arm; otherwise the arms swing gently
                float cycle = Mathf.Repeat(t, 5f);
                float wave = cycle < 1.6f ? Mathf.Sin(cycle / 1.6f * Mathf.PI) : 0;
                shoulders[0].localRotation = Quaternion.Euler(0, 0, Mathf.Lerp(Mathf.Sin(t * 1.5f) * 8, 160, wave));
                elbows[0].localRotation = Quaternion.Euler(0, 0, wave * Mathf.Sin(t * 12) * 25);
                shoulders[1].localRotation = Quaternion.Euler(0, 0, -Mathf.Sin(t * 1.5f) * 8);
                elbows[1].localRotation = Quaternion.identity;
                // a little hop now and then
                float hop = Mathf.Repeat(t + 2.5f, 6f);
                torso.localPosition = new Vector3(0, .58f + (hop < .5f ? Mathf.Sin(hop / .5f * Mathf.PI) * .12f : 0), 0);
            };
        }

        private static Action<float> QueenAnt(Transform m)
        {
            var shell = new Color32(176, 60, 46, 255);
            var dark = new Color32(120, 36, 30, 255);
            var gold = new Color32(250, 200, 60, 255);
            var torso = Pivot(m, "Torso", new Vector3(0, .3f, 0));
            Shape(torso, PrimitiveType.Sphere, "Gaster", new Vector3(-.44f, .03f, 0), new Vector3(.64f, .42f, .42f), shell);
            Shape(torso, PrimitiveType.Sphere, "Band", new Vector3(-.36f, .03f, 0), new Vector3(.08f, .44f, .44f), dark);
            Shape(torso, PrimitiveType.Sphere, "Band", new Vector3(-.52f, .03f, 0), new Vector3(.08f, .4f, .4f), dark);
            Shape(torso, PrimitiveType.Sphere, "Waist", new Vector3(-.1f, 0, 0), Vector3.one * .1f, dark);
            Shape(torso, PrimitiveType.Sphere, "Thorax", new Vector3(.05f, .03f, 0), new Vector3(.3f, .2f, .2f), shell);
            var wings = new Transform[2];
            for (int s = 0; s < 2; s++)
            {
                float z = s == 0 ? .06f : -.06f;
                wings[s] = Pivot(torso, "Wing", new Vector3(.02f, .13f, z));
                Shape(wings[s], PrimitiveType.Sphere, "Wing", new Vector3(-.26f, 0, z * 1.6f), new Vector3(.55f, .015f, .2f), new Color32(226, 238, 246, 255), new Vector3(0, s == 0 ? -10 : 10, 0), .8f);
            }
            var head = Pivot(torso, "Head", new Vector3(.27f, .08f, 0));
            Shape(head, PrimitiveType.Sphere, "Head", Vector3.zero, new Vector3(.26f, .24f, .26f), new Color32(196, 76, 56, 255));
            Shape(head, PrimitiveType.Sphere, "Eye", new Vector3(.06f, .03f, .11f), new Vector3(.07f, .09f, .06f), new Color(.06f, .05f, .05f), default, .95f);
            Shape(head, PrimitiveType.Sphere, "Eye", new Vector3(.06f, .03f, -.11f), new Vector3(.07f, .09f, .06f), new Color(.06f, .05f, .05f), default, .95f);
            Cone(head, "Mandible", new Vector3(.12f, -.07f, .04f), new Vector3(.04f, .09f, .04f), dark, new Vector3(0, 0, -100));
            Cone(head, "Mandible", new Vector3(.12f, -.07f, -.04f), new Vector3(.04f, .09f, .04f), dark, new Vector3(0, 0, -100));
            Shape(head, PrimitiveType.Cylinder, "Crown Band", new Vector3(-.01f, .12f, 0), new Vector3(.18f, .02f, .18f), gold, default, .85f);
            for (int i = 0; i < 5; i++)
            {
                float a = i * Mathf.PI * 2 / 5;
                Cone(head, "Crown Point", new Vector3(-.01f + Mathf.Cos(a) * .075f, .14f, Mathf.Sin(a) * .075f), new Vector3(.04f, .07f, .04f), gold, default, .85f);
            }
            var antennae = new Transform[2];
            for (int s = 0; s < 2; s++)
            {
                antennae[s] = Pivot(head, "Antenna", new Vector3(.08f, .08f, s == 0 ? .06f : -.06f), new Vector3(0, 0, 40));
                Shape(antennae[s], PrimitiveType.Capsule, "Scape", new Vector3(0, .09f, 0), new Vector3(.025f, .09f, .025f), dark);
                var tip = Pivot(antennae[s], "Antenna Tip", new Vector3(0, .18f, 0), new Vector3(0, 0, -70));
                Shape(tip, PrimitiveType.Capsule, "Flagellum", new Vector3(0, .09f, 0), new Vector3(.02f, .09f, .02f), dark);
            }
            var legs = new List<Transform>();
            for (int s = -1; s <= 1; s += 2)
                for (int i = 0; i < 3; i++)
                {
                    float alpha = (i - 1) * 40 * Mathf.Deg2Rad;
                    var hip = Pivot(torso, "Hip", new Vector3(.05f + (i - 1) * .07f, -.04f, s * .08f));
                    hip.localRotation = Quaternion.FromToRotation(Vector3.right, new Vector3(Mathf.Sin(alpha), 0, s * Mathf.Cos(alpha)));
                    var thigh = Pivot(hip, "Thigh", Vector3.zero, new Vector3(0, 0, 30));
                    Shape(thigh, PrimitiveType.Capsule, "Upper Leg", new Vector3(.13f, 0, 0), new Vector3(.035f, .14f, .035f), dark, new Vector3(0, 0, 90));
                    var knee = Pivot(thigh, "Knee", new Vector3(.26f, 0, 0), new Vector3(0, 0, -75));
                    Shape(knee, PrimitiveType.Capsule, "Lower Leg", new Vector3(.14f, 0, 0), new Vector3(.03f, .15f, .03f), dark, new Vector3(0, 0, 90));
                    legs.Add(thigh);
                }
            return t =>
            {
                for (int s = 0; s < 2; s++) antennae[s].localRotation = Quaternion.Euler(Mathf.Sin(t * 3 + s) * 15, 0, 40 + Mathf.Sin(t * 2.2f + s * 1.3f) * 14);
                for (int s = 0; s < 2; s++) wings[s].localRotation = Quaternion.Euler((s == 0 ? 1 : -1) * Mathf.Abs(Mathf.Sin(t * 18)) * 6, 0, 0);
                // every 5 s the queen rears up and "gives orders"
                float cycle = Mathf.Repeat(t, 5f);
                float command = cycle < 1.4f ? Mathf.Sin(cycle / 1.4f * Mathf.PI) : 0;
                torso.localRotation = Quaternion.Euler(0, Mathf.Sin(t * .5f) * 8, command * 12);
                head.localRotation = Quaternion.Euler(0, 0, command * 10);
                for (int i = 0; i < legs.Count; i++)
                {
                    bool front = i % 3 == 2;
                    float lift = front ? command * 35 : Mathf.Max(0, Mathf.Sin(t * 4 + i * 2.1f)) * 8;
                    legs[i].localRotation = Quaternion.Euler(0, Mathf.Cos(t * 4 + i * 2.1f) * 6, 30 + lift);
                }
            };
        }

        private static Action<float> Vulture(Transform m)
        {
            var feather = new Color32(72, 54, 44, 255);
            var featherLight = new Color32(124, 96, 74, 255);
            var tip = new Color32(36, 28, 24, 255);
            var skin = new Color32(226, 146, 140, 255);
            var torso = Pivot(m, "Torso", new Vector3(0, .58f, 0), new Vector3(0, 0, -12));
            Shape(torso, PrimitiveType.Sphere, "Body", Vector3.zero, new Vector3(.52f, .56f, .42f), feather);
            Shape(torso, PrimitiveType.Sphere, "Belly", new Vector3(.08f, -.05f, 0), new Vector3(.36f, .42f, .34f), featherLight);
            Shape(torso, PrimitiveType.Sphere, "Ruff", new Vector3(.1f, .26f, 0), new Vector3(.32f, .18f, .34f), new Color32(240, 232, 218, 255));
            Shape(torso, PrimitiveType.Cube, "Tail", new Vector3(-.3f, -.24f, 0), new Vector3(.28f, .04f, .22f), tip, new Vector3(0, 0, 35));
            var neck = Pivot(torso, "Neck", new Vector3(.14f, .3f, 0));
            Shape(neck, PrimitiveType.Capsule, "Neck", new Vector3(0, .09f, 0), new Vector3(.07f, .1f, .07f), skin);
            var head = Pivot(neck, "Head", new Vector3(.02f, .21f, 0));
            Shape(head, PrimitiveType.Sphere, "Head", Vector3.zero, new Vector3(.18f, .15f, .15f), skin);
            Shape(head, PrimitiveType.Cube, "Beak", new Vector3(.11f, -.01f, 0), new Vector3(.09f, .05f, .06f), new Color32(232, 206, 130, 255));
            Cone(head, "Beak Hook", new Vector3(.15f, -.015f, 0), new Vector3(.045f, .06f, .045f), new Color32(90, 80, 70, 255), new Vector3(0, 0, 200));
            Eye(head, new Vector3(.05f, .03f, .06f), .04f);
            Eye(head, new Vector3(.05f, .03f, -.06f), .04f);
            var wings = new Transform[2];
            var outer = new Transform[2];
            for (int s = 0; s < 2; s++)
            {
                float side = s == 0 ? 1 : -1;
                wings[s] = Pivot(torso, "Shoulder", new Vector3(.02f, .12f, side * .2f));
                Shape(wings[s], PrimitiveType.Sphere, "Inner Wing", new Vector3(-.2f, -.02f, side * .03f), new Vector3(.56f, .07f, .3f), feather);
                outer[s] = Pivot(wings[s], "Outer Wing", new Vector3(-.42f, -.02f, side * .04f));
                for (int f = 0; f < 4; f++)
                    Shape(outer[s], PrimitiveType.Cube, "Primary Feather", new Vector3(-.12f - f * .03f, 0, side * (f * .045f - .06f)), new Vector3(.3f, .025f, .07f), f < 2 ? feather : tip, new Vector3(0, side * (8 + f * 6), 0));
            }
            for (int s = 0; s < 2; s++)
            {
                var leg = Pivot(torso, "Leg", new Vector3(.02f, -.26f, s == 0 ? .09f : -.09f), new Vector3(0, 0, 12));
                Shape(leg, PrimitiveType.Capsule, "Leg", new Vector3(0, -.08f, 0), new Vector3(.045f, .1f, .045f), new Color32(190, 180, 170, 255));
                Shape(leg, PrimitiveType.Sphere, "Foot", new Vector3(.05f, -.18f, 0), new Vector3(.12f, .035f, .08f), new Color32(170, 160, 150, 255));
            }
            return t =>
            {
                // every 6 s it spreads its wings and flaps three times, otherwise it perches and looks around
                float cycle = Mathf.Repeat(t, 6f);
                float spread = cycle < 2.4f ? Mathf.Sin(cycle / 2.4f * Mathf.PI) : 0;
                float flap = spread * Mathf.Sin(cycle / 2.4f * Mathf.PI * 6) * 18;
                for (int s = 0; s < 2; s++)
                {
                    float side = s == 0 ? 1 : -1;
                    wings[s].localRotation = Quaternion.Euler(-side * (spread * 75 + flap), side * spread * 25, 0);
                    outer[s].localRotation = Quaternion.Euler(-side * spread * 15, side * spread * 30, 0);
                }
                head.localRotation = Quaternion.Euler(0, Mathf.Sin(t * .9f) * 35, Mathf.Sin(t * 2.3f) * 6);
                neck.localRotation = Quaternion.Euler(0, 0, Mathf.Sin(t * 1.1f) * 5);
                torso.localPosition = new Vector3(0, .58f + spread * .05f + Mathf.Sin(t * 2) * .006f, 0);
            };
        }
    }

    // Drives one creature's procedural animation. Locked creatures stand still as a silhouette.
    public sealed class CreatureRig : MonoBehaviour
    {
        public Action<float> Animate;
        public Transform Model;
        public bool Locked;
        public bool Paused;
        public readonly Dictionary<Renderer, (Material[], MaterialPropertyBlock)> Original = new Dictionary<Renderer, (Material[], MaterialPropertyBlock)>();
        private float time;

        private void Update()
        {
            if (Animate == null || Locked || Paused || UiMotion.Reduced) return;
            time += Time.deltaTime;
            Animate(time);
        }
    }
}
