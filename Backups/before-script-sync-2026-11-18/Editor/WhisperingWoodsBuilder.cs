using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit.Interactables;

namespace NightmareToDream.EditorTools
{
    /// <summary>
    /// The two scenes of "The Whispering Woods":
    ///   TowerRoom        the prologue and epilogue (a tower room at the magic academy, Pip, the wand)
    ///   WhisperingWoods  both Virtual Subjectivenesses in one unchanging place
    ///
    /// Woods layout (metres, the player starts at the origin facing +Z):
    ///   z  0..23   the wake-up spot, glowflies, bushes to hide in, a trail north
    ///   z 24       the fallen tree across the trail; the Shrine of Courage just before it on the right
    ///   z 36..52   the frozen lake, wall to wall; stepping stones under the ice on the centre line
    ///   z 54..72   the Moon Clearing with the music box on a stump
    /// </summary>
    public static partial class NightmareBuilder
    {
        // ------------------------------------------------------------------ shared pieces

        static readonly Color TrunkColor = new Color(0.32f, 0.25f, 0.2f);
        static readonly Color LeafColor = new Color(0.16f, 0.3f, 0.19f);
        static readonly Color GroundColor = new Color(0.24f, 0.22f, 0.17f);
        static readonly Color StoneColor = new Color(0.42f, 0.42f, 0.46f);
        static readonly Color GrassColor = new Color(0.18f, 0.32f, 0.17f);
        static readonly Color BlossomColor = new Color(1f, 0.72f, 0.85f);

        const int TreeVariants = 10, BushVariants = 6, TuftVariants = 6, FlowerVariants = 4, RockVariants = 6;

        static float Smooth(float a, float b, float x) => Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(a, b, x));

        static void Systems(GameObject go)
        {
            go.AddComponent<PlayerRig>();
            go.AddComponent<WitchAvatar>();
            go.AddComponent<PromptUI>();
            go.AddComponent<ScreenFader>();
        }

        /// <summary>The apprentice's wand, pointing along +Z from the handle at the origin.</summary>
        static Wand BuildWand(Transform parent, Vector3 pos, Vector3 euler, bool attachToHand)
        {
            var root = Node("Wand", parent, pos, euler);
            var wood = new Color(0.36f, 0.22f, 0.13f);
            var body = M("Wand Body", () => MeshFactory.Lathe(new[]
            {
                new Vector2(0, 0f), new Vector2(0.012f, 0f), new Vector2(0.015f, 0.008f), new Vector2(0.013f, 0.02f),
                new Vector2(0.0125f, 0.06f), new Vector2(0.0145f, 0.075f), new Vector2(0.0125f, 0.09f), new Vector2(0.013f, 0.115f),
                new Vector2(0.0095f, 0.13f), new Vector2(0.0075f, 0.22f), new Vector2(0.0055f, 0.3f), new Vector2(0.004f, 0.335f), new Vector2(0, 0.338f),
            }, 14));
            Theme(Shape("Wand Body", root.transform, Vector3.zero, body, S(Mat.Wood), new Vector3(90, 0, 0)), wood, wood);
            var tip = Raw(PrimitiveType.Sphere, "Wand Tip", root.transform, new Vector3(0, 0, 0.345f), Vector3.one * 0.022f, glow);
            var tipLight = PointLight("Wand Light", tip.transform, Vector3.zero, new Color(1f, 0.92f, 0.6f), 0.1f, 1f);
            tipLight.renderMode = LightRenderMode.ForcePixel;
            var marks = new Renderer[3];
            for (int i = 0; i < 3; i++)
                marks[i] = Raw(PrimitiveType.Sphere, "Rune Mark " + (i + 1), root.transform, new Vector3(0, 0.009f, 0.15f + i * 0.04f), new Vector3(0.012f, 0.006f, 0.02f), glow).GetComponent<Renderer>();

            var cap = root.AddComponent<CapsuleCollider>();
            cap.direction = 2;
            cap.radius = 0.02f;
            cap.height = 0.36f;
            cap.center = new Vector3(0, 0, 0.17f);

            Wand wand = attachToHand ? root.AddComponent<Wand>() : Grabbable<Wand>(root);
            wand.tip = tip.transform;
            wand.tipRenderer = tip.GetComponent<Renderer>();
            wand.tipLight = tipLight;
            wand.runeMarks = marks;
            wand.attachToRightHand = attachToHand;
            if (attachToHand) Object.DestroyImmediate(cap);
            return wand;
        }

        /// <summary>Pip, the small glowing owl.</summary>
        static Pip BuildPip(Transform parent, Vector3 pos)
        {
            var root = Node("Pip", parent, pos);
            var pip = root.AddComponent<Pip>();
            var cream = new Color(0.95f, 0.85f, 0.65f);
            Theme(Shape("Body", root.transform, Vector3.zero, M("Pip Body", () => AnimalMeshes.OwlBody(5)), glow, null, Vector3.one * 0.8f), cream, cream, Themeable.Role.Static, 0.35f, 0.35f);
            var wing = M("Owl Wing", AnimalMeshes.OwlWing);
            var lw = Node("Left Wing", root.transform, new Vector3(-0.07f, 0.17f, -0.01f) * 0.8f);
            Theme(Shape("Wing", lw.transform, Vector3.zero, wing, glow, new Vector3(0, 0, 0), new Vector3(-0.8f, 0.8f, 0.8f)), cream * 0.9f, cream, Themeable.Role.Static, 0.3f, 0.3f);
            var rw = Node("Right Wing", root.transform, new Vector3(0.07f, 0.17f, -0.01f) * 0.8f);
            Theme(Shape("Wing", rw.transform, Vector3.zero, wing, glow, null, Vector3.one * 0.8f), cream * 0.9f, cream, Themeable.Role.Static, 0.3f, 0.3f);
            var eyes = new Renderer[2];
            for (int i = 0; i < 2; i++)
            {
                float s = i == 0 ? -1f : 1f;
                eyes[i] = Raw(PrimitiveType.Sphere, "Eye", root.transform, new Vector3(s * 0.035f, 0.268f, 0.068f) * 0.8f, Vector3.one * 0.026f, glow).GetComponent<Renderer>();
            }
            var light = PointLight("Pip Glow", root.transform, new Vector3(0, 0.18f, 0.1f), new Color(1f, 0.85f, 0.55f), 0.6f, 3f);
            pip.glow = light;
            pip.eyes = eyes;
            pip.leftWing = lw.transform;
            pip.rightWing = rw.transform;
            return pip;
        }

        static Mesh JarGlass => M("Jar Glass", () => MeshFactory.Lathe(new[]
        {
            new Vector2(0, -0.09f), new Vector2(0.052f, -0.09f), new Vector2(0.06f, -0.08f), new Vector2(0.06f, 0.05f), new Vector2(0.05f, 0.075f), new Vector2(0.05f, 0.09f),
        }, 24));

        static Mesh JarLid => M("Jar Lid", () => MeshFactory.Lathe(new[]
        {
            new Vector2(0, -0.012f), new Vector2(0.062f, -0.012f), new Vector2(0.062f, -0.012f), new Vector2(0.064f, 0.01f), new Vector2(0.055f, 0.014f), new Vector2(0, 0.014f),
        }, 24));

        static GameObject Glowfly(Transform parent, Vector3 pos)
        {
            var fly = Raw(PrimitiveType.Sphere, "Glowfly", parent, pos, Vector3.one * 0.04f, glow);
            fly.AddComponent<Firefly>();
            PointLight("Glowfly Light", fly.transform, Vector3.zero, new Color(1f, 0.95f, 0.5f), 0.4f, 1.5f);
            return fly;
        }

        // ------------------------------------------------------------------ Tower Room (prologue + epilogue)

        static void BuildTowerRoom(GameObject rigPrefab)
        {
            NewScene();
            BeginMeshes(MeshDir + "/Tower Meshes.asset");
            RenderSettings.skybox = null;
            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat;
            RenderSettings.ambientLight = new Color(0.16f, 0.13f, 0.2f);
            RenderSettings.fog = false;

            var room = Node("Tower Room", null, Vector3.zero).transform;
            Material planks = S(Mat.Planks), masonry = S(Mat.Masonry), woodM = S(Mat.Wood), fabric = S(Mat.Fabric), metal = S(Mat.Metal), plaster = S(Mat.Plaster);
            Color stone = new Color(0.55f, 0.5f, 0.46f), wood = new Color(0.4f, 0.26f, 0.17f), velvet = new Color(0.35f, 0.15f, 0.4f);
            const float radius = 3.2f, height = 3.4f;
            const int segs = 20, windowSeg = 18;

            var floor = Box("Floor", room, new Vector3(0, -0.05f, 0), new Vector3(7.4f, 0.1f, 7.4f), planks, new Color(0.5f, 0.36f, 0.25f), true);
            MakeTeleportable(floor);
            Box("Ceiling", room, new Vector3(0, height + 0.05f, 0), new Vector3(7.4f, 0.1f, 7.4f), plaster, new Color(0.04f, 0.05f, 0.14f), true);

            // Round stone wall with one tall window.
            float segWidth = 2f * Mathf.PI * (radius + 0.15f) / segs + 0.06f;
            Transform windowSill = null, pipEntry = null;
            Renderer windowPane = null;
            for (int i = 0; i < segs; i++)
            {
                float a = i * 360f / segs;
                var dir = Quaternion.Euler(0, a, 0) * Vector3.forward;
                var seg = Node("Wall", room, dir * (radius + 0.15f), new Vector3(0, a, 0)).transform;
                if (i != windowSeg)
                {
                    Box("Stones", seg, new Vector3(0, height / 2f, 0), new Vector3(segWidth, height, 0.3f), masonry, stone, true);
                    continue;
                }
                Box("Below Window", seg, new Vector3(0, 0.5f, 0), new Vector3(segWidth, 1f, 0.3f), masonry, stone, true);
                Box("Above Window", seg, new Vector3(0, 2.85f, 0), new Vector3(segWidth, 1.1f, 0.3f), masonry, stone, true);
                Box("Jamb", seg, new Vector3(-0.48f, 1.65f, 0), new Vector3(0.12f, 1.3f, 0.3f), masonry, stone, true);
                Box("Jamb", seg, new Vector3(0.48f, 1.65f, 0), new Vector3(0.12f, 1.3f, 0.3f), masonry, stone, true);
                var pane = Raw(PrimitiveType.Quad, "Window", seg, new Vector3(0, 1.65f, 0.05f), new Vector3(0.84f, 1.3f, 1f), glow);
                windowPane = pane.GetComponent<Renderer>();
                WindowFrame(seg, new Vector3(0, 1.65f, -0.13f), Vector3.zero, 0.84f, 1.3f, woodM, wood, wood);
                windowSill = Node("Windowsill", seg, new Vector3(0, 0.96f, -0.22f), new Vector3(0, 180, 0)).transform;
                pipEntry = Node("Pip Outside", seg, new Vector3(0, 2.2f, 3.5f)).transform;
            }

            // Stars on the ceiling
            var stars = Node("Star Ceiling", room, new Vector3(0, height - 0.03f, 0)).transform;
            for (int i = 0; i < 90; i++)
            {
                float r = Mathf.Sqrt((float)rng.NextDouble()) * (radius - 0.2f), a = R(0, Mathf.PI * 2f);
                Raw(PrimitiveType.Sphere, "Star", stars, new Vector3(Mathf.Cos(a) * r, R(-0.04f, 0f), Mathf.Sin(a) * r), Vector3.one * R(0.018f, 0.045f), glow);
            }
            var starCeiling = stars.gameObject.AddComponent<StarCeiling>();

            Theme(Shape("Rug", room, new Vector3(-0.3f, 0.006f, -0.2f), RoundBox(new Vector3(2.3f, 0.012f, 1.7f), 0.005f), fabric), new Color(0.45f, 0.12f, 0.15f), new Color(0.45f, 0.12f, 0.15f));

            // Four-poster bed, head against the wall
            var bed = Node("Bed", room, new Vector3(1.45f, 0.2f, 0.85f), new Vector3(0, -20, 0));
            bed.AddComponent<BoxCollider>().size = new Vector3(1.1f, 0.4f, 2.1f);
            var b = bed.transform;
            Box("Side Rail", b, new Vector3(-0.53f, 0.05f, 0), new Vector3(0.05f, 0.18f, 2.1f), woodM, wood);
            Box("Side Rail", b, new Vector3(0.53f, 0.05f, 0), new Vector3(0.05f, 0.18f, 2.1f), woodM, wood);
            Box("Headboard", b, new Vector3(0, 0.45f, 1.07f), new Vector3(1.14f, 0.9f, 0.06f), woodM, wood);
            Box("Footboard", b, new Vector3(0, 0.22f, -1.07f), new Vector3(1.14f, 0.45f, 0.05f), woodM, wood);
            foreach (var x in new[] { -0.56f, 0.56f })
            foreach (var z in new[] { -1.07f, 1.07f })
                Box("Post", b, new Vector3(x, 0.85f, z), new Vector3(0.07f, 2.1f, 0.07f), woodM, wood);
            Box("Canopy Rail", b, new Vector3(-0.56f, 1.88f, 0), new Vector3(0.05f, 0.05f, 2.2f), woodM, wood);
            Box("Canopy Rail", b, new Vector3(0.56f, 1.88f, 0), new Vector3(0.05f, 0.05f, 2.2f), woodM, wood);
            Box("Canopy", b, new Vector3(0, 1.92f, 0), new Vector3(1.2f, 0.03f, 2.2f), fabric, velvet);
            foreach (var x in new[] { -0.6f, 0.6f })
            foreach (var z in new[] { -1.05f, 1.05f })
                Theme(Shape("Curtain", b, new Vector3(x, 1.25f, z), RoundBox(new Vector3(0.08f, 1.3f, 0.22f), 0.03f), fabric), velvet, velvet);
            var sheet = new Color(0.9f, 0.9f, 0.98f);
            var mattress = Shape("Mattress", b, new Vector3(0, 0.27f, 0), RoundBox(new Vector3(1f, 0.15f, 2f), 0.05f, 0.7f), fabric);
            Theme(mattress, sheet, sheet);
            BoxCol(mattress);
            Theme(Shape("Pillow", b, new Vector3(0, 0.4f, 0.75f), M("Pillow", () => MeshFactory.Blob(4, 0.05f, 3, 0f, 0.3f)), fabric, new Vector3(-6, 0, 0), new Vector3(0.62f, 0.14f, 0.38f)), Color.white, Color.white);
            Theme(Shape("Quilt", b, new Vector3(0, 0.36f, -0.3f), RoundBox(new Vector3(1.08f, 0.05f, 1.35f), 0.022f), fabric), new Color(0.2f, 0.22f, 0.5f), new Color(0.2f, 0.22f, 0.5f));

            // Nightstand with the wand and the empty jar
            var standPos = new Vector3(0.35f, 0f, 1.95f);
            Box("Nightstand", room, standPos + new Vector3(0, 0.27f, 0), new Vector3(0.48f, 0.54f, 0.42f), woodM, wood, true);
            Box("Nightstand Drawer", room, standPos + new Vector3(0, 0.38f, -0.215f), new Vector3(0.4f, 0.15f, 0.015f), woodM, wood * 1.1f);
            var wand = BuildWand(room, standPos + new Vector3(-0.12f, 0.565f, -0.08f), new Vector3(0, 70, 0), false);
            var jar = Node("Glass Jar", room, standPos + new Vector3(0.13f, 0.63f, 0.06f)).transform;
            Theme(Shape("Jar Lid", jar, new Vector3(0, 0.1f, 0), JarLid, metal), new Color(0.6f, 0.5f, 0.3f), new Color(0.6f, 0.5f, 0.3f));
            Shape("Jar Glass", jar, Vector3.zero, JarGlass, transparent);
            var jarFly = Raw(PrimitiveType.Sphere, "Glowfly", jar, Vector3.zero, Vector3.one * 0.035f, glow);
            var jarFirefly = jarFly.AddComponent<Firefly>();
            jarFirefly.catchable = false;
            jarFirefly.wanderRadius = 0.03f;
            jarFirefly.speed = 0.05f;
            PointLight("Glowfly Light", jarFly.transform, Vector3.zero, new Color(1f, 0.9f, 0.4f), 0.5f, 1.5f);

            // Desk with books and an hourglass
            var desk = Node("Desk", room, new Vector3(-2.15f, 0.375f, -0.9f), new Vector3(0, 70, 0));
            desk.AddComponent<BoxCollider>().size = new Vector3(1.3f, 0.75f, 0.6f);
            Box("Desk Top", desk.transform, new Vector3(0, 0.355f, 0), new Vector3(1.3f, 0.04f, 0.6f), woodM, wood);
            foreach (var x in new[] { -0.6f, 0.6f })
            foreach (var z in new[] { -0.25f, 0.25f })
                Box("Desk Leg", desk.transform, new Vector3(x, -0.02f, z), new Vector3(0.05f, 0.71f, 0.05f), woodM, wood);
            Color[] bookColors = { new Color(0.55f, 0.12f, 0.15f), new Color(0.15f, 0.25f, 0.5f), new Color(0.2f, 0.4f, 0.22f), new Color(0.7f, 0.55f, 0.25f) };
            for (int i = 0; i < 4; i++)
                Box("Spellbook", desk.transform, new Vector3(-0.35f, 0.39f + i * 0.04f, 0.05f), new Vector3(0.26f - i * 0.02f, 0.038f, 0.19f), fabric, bookColors[i], false, new Vector3(0, R(-12, 12), 0));
            var glassC = new Color(0.8f, 0.9f, 1f);
            Theme(Shape("Hourglass", desk.transform, new Vector3(0.3f, 0.48f, 0f), M("Hourglass", () => MeshFactory.Lathe(new[]
            {
                new Vector2(0, -0.1f), new Vector2(0.06f, -0.1f), new Vector2(0.055f, -0.05f), new Vector2(0.012f, 0f), new Vector2(0.055f, 0.05f), new Vector2(0.06f, 0.1f), new Vector2(0, 0.1f),
            }, 18)), transparent), glassC, glassC);

            // Floating candles
            var candles = new List<Candle>();
            for (int i = 0; i < 8; i++)
            {
                float a = i * 45f + R(-10, 10);
                float r = R(1.3f, 2.3f);
                var c = Node("Floating Candle", room, Quaternion.Euler(0, a, 0) * Vector3.forward * r + Vector3.up * R(2.0f, 2.6f));
                Theme(Shape("Wax", c.transform, Vector3.zero, CylinderMesh, lit, null, new Vector3(0.045f, 0.07f, 0.045f)), new Color(0.95f, 0.9f, 0.78f), new Color(0.95f, 0.9f, 0.78f));
                var flame = Raw(PrimitiveType.Sphere, "Flame", c.transform, new Vector3(0, 0.1f, 0), new Vector3(0.018f, 0.04f, 0.018f), glow);
                var candle = c.AddComponent<Candle>();
                candle.flame = flame.GetComponent<Renderer>();
                if (i % 3 == 0) candle.flameLight = PointLight("Candle Light", c.transform, new Vector3(0, 0.12f, 0), new Color(1f, 0.75f, 0.45f), 0.9f, 5f);
                candles.Add(candle);
            }

            var moonGo = Node("Moonlight", null, new Vector3(0, 5, 0), new Vector3(40, windowSeg * 360f / segs + 180f, 0));
            var moon = moonGo.AddComponent<Light>();
            moon.type = LightType.Directional;
            moon.intensity = 0.25f;
            moon.color = new Color(0.55f, 0.6f, 1f);
            moon.shadows = LightShadows.None;
            var sunGo = Node("Sunrise", null, new Vector3(0, 5, 0), new Vector3(18, windowSeg * 360f / segs + 180f, 0));
            var sun = sunGo.AddComponent<Light>();
            sun.type = LightType.Directional;
            sun.intensity = 1.2f;
            sun.color = new Color(1f, 0.85f, 0.65f);
            sun.enabled = false;

            PlaceRig(rigPrefab, new Vector3(-0.5f, 0f, -1.5f), 15f);
            var pip = BuildPip(null, pipEntry.position);
            pip.perch = pipEntry;

            var systems = Node("Game Systems", null, Vector3.zero);
            Systems(systems);
            var flow = systems.AddComponent<TowerFlow>();
            flow.candles = candles.ToArray();
            flow.stars = starCeiling;
            flow.moon = moon;
            flow.sunrise = sun;
            flow.bed = bed.transform;
            flow.windowSill = windowSill;
            flow.pipEntry = pipEntry;
            flow.wand = wand.GetComponent<XRGrabInteractable>();
            flow.jarGlowfly = jarFly;
            flow.window = windowPane;

            SaveScene(TowerPath);
        }

        // ------------------------------------------------------------------ The Whispering Woods

        const float WoodsSize = 180f, WoodsOffsetZ = 33f;
        const float TreeLineZ = 24f, LakeZ = 44f, LakeRX = 14f, LakeRZ = 7.5f, ClearingZ = 63f;
        const float WallX = 12.6f, SouthZ = -9f, NorthZ = 75f;
        static readonly Vector3 ShrinePos = new Vector3(3.6f, 0f, 21.2f);
        static readonly Vector3[] WoodsBushes =
        {
            new Vector3(-5f, 0, 6f), new Vector3(6f, 0, 10f), new Vector3(-6.5f, 0, 16.5f), new Vector3(7f, 0, 18.5f), new Vector3(-4f, 0, -4.5f),
            new Vector3(9f, 0, 3f), new Vector3(-9f, 0, 11f),
        };
        static readonly Vector3[] HidingTrees = { new Vector3(-3.4f, 0, 9.5f), new Vector3(3.6f, 0, 14f), new Vector3(-3.3f, 0, 20.5f) };

        static float LakeE(float x, float z) => Mathf.Sqrt((x / LakeRX) * (x / LakeRX) + ((z - LakeZ) / LakeRZ) * ((z - LakeZ) / LakeRZ));
        static float WoodsOutside(float x, float z) => Mathf.Max(Mathf.Abs(x) - (WallX - 0.3f), Mathf.Max(SouthZ + 0.5f - z, z - (NorthZ - 0.5f)));

        static float WoodsHeight(float x, float z)
        {
            float h = Noise.Fbm3(new Vector3(x * 0.07f, 0.5f, z * 0.07f), 3, 7) * 0.08f;
            float hill = Smooth(0f, 40f, WoodsOutside(x, z));
            h += hill * hill * (9f + 5f * Noise.Fbm3(new Vector3(x * 0.03f, 1.5f, z * 0.03f), 3, 8));
            float lake = Smooth(1.12f, 0.88f, LakeE(x, z));
            return Mathf.Lerp(h, -0.7f, lake);
        }

        static float WoodsOcclusion(float x, float z)
        {
            float ao = 1f;
            if (z > -4f && z < 74f && LakeE(x, z) > 1.05f)
                ao -= 0.22f * Smooth(1.5f, 0.3f, Mathf.Abs(x + Mathf.Sin(z * 0.17f) * 0.5f));
            ao -= 0.2f * Smooth(1.2f, 1f, LakeE(x, z));
            return ao;
        }

        static Vector3 OnWoods(Vector3 p) => new Vector3(p.x, WoodsHeight(p.x, p.z), p.z);

        static bool WoodsBlocked(Vector3 p)
        {
            if (Mathf.Abs(p.x) < 2.6f) return true;                                            // the trail
            if (p.magnitude < 4.5f) return true;
            if (Vector3.Distance(p, ShrinePos) < 2.6f) return true;
            if (Mathf.Abs(p.x) < 6.5f && Mathf.Abs(p.z - TreeLineZ) < 3f) return true;          // the fallen tree
            if (LakeE(p.x, p.z) < 1.25f) return true;
            if (Vector3.Distance(p, new Vector3(0, 0, ClearingZ)) < 10.5f) return true;
            foreach (var b in WoodsBushes) if (Vector3.Distance(p, b) < 2.6f) return true;
            foreach (var t in HidingTrees) if (Vector3.Distance(p, t) < 2.2f) return true;
            return false;
        }

        static void BuildWoods(GameObject rigPrefab)
        {
            NewScene();
            BeginMeshes(MeshDir + "/Woods Meshes.asset");
            treeParts.Clear();
            RenderSettings.skybox = null;
            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat;
            RenderSettings.ambientLight = new Color(0.06f, 0.07f, 0.12f);
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.Exponential;
            RenderSettings.fogDensity = 0.07f;
            RenderSettings.fogColor = new Color(0.02f, 0.025f, 0.05f);

            var world = Node("Whispering Woods", null, Vector3.zero).transform;

            var groundMesh = M("Ground", () => MeshFactory.Terrain(WoodsSize, 180, (x, z) => WoodsHeight(x, z + WoodsOffsetZ), (x, z) => WoodsOcclusion(x, z + WoodsOffsetZ)));
            var ground = Shape("Ground", world, new Vector3(0, 0, WoodsOffsetZ), groundMesh, S(Mat.Ground));
            Theme(ground, GroundColor, GroundColor, Themeable.Role.Ground);
            ground.AddComponent<MeshCollider>().sharedMesh = groundMesh;
            MakeTeleportable(ground);

            // Invisible walls: the play area, and the tree line at the fallen tree.
            float midZ = (SouthZ + NorthZ) / 2f, lenZ = NorthZ - SouthZ + 1f;
            Collider("Boundary", world, new Vector3(-WallX, 2, midZ), new Vector3(0.6f, 8, lenZ));
            Collider("Boundary", world, new Vector3(WallX, 2, midZ), new Vector3(0.6f, 8, lenZ));
            Collider("Boundary", world, new Vector3(0, 2, SouthZ), new Vector3(2 * WallX, 8, 0.6f));
            Collider("Boundary", world, new Vector3(0, 2, NorthZ), new Vector3(2 * WallX, 8, 0.6f));
            Collider("Tree Line", world, new Vector3(-8.6f, 2, TreeLineZ), new Vector3(8f, 8, 0.6f));
            Collider("Tree Line", world, new Vector3(8.6f, 2, TreeLineZ), new Vector3(8f, 8, 0.6f));

            var moonGo = Node("Moon", null, new Vector3(0, 10, 0), new Vector3(42, -25, 0));
            var moon = moonGo.AddComponent<Light>();
            moon.type = LightType.Directional;
            moon.intensity = 0.12f;
            moon.color = new Color(0.55f, 0.6f, 0.95f);
            moon.shadows = LightShadows.None;

            var fallenTree = BuildFallenTree(world);
            var shrine = BuildShrine(world);
            var lake = BuildLake(world, out var lakeShore);
            BuildClearing(world, out var clearingCentre, out var unicornSpot);
            BuildUnicorn(world, unicornSpot);

            // Thicket along the tree line, either side of the fallen tree.
            foreach (float side in new[] { -1f, 1f })
                for (int i = 0; i < 4; i++)
                {
                    var p = new Vector3(side * (6.8f + i * 1.6f + R(-0.3f, 0.3f)), 0, TreeLineZ + R(-0.6f, 0.6f));
                    var t = MakeWoodsTree(world, p, R(4.5f, 6f), true);
                    if (i % 2 == 0) MakeWoodsBush(world, p + new Vector3(0, 0, -1.4f), false);
                }

            foreach (var p in WoodsBushes) MakeWoodsBush(world, p, true);
            foreach (var p in HidingTrees)
            {
                var t = MakeWoodsTree(world, p, R(5f, 6f), true);
                t.name = "Hiding Tree";
                t.AddComponent<HidingSpot>().radius = 1.9f;
            }

            int placed = 0;
            for (int tries = 0; tries < 4000 && placed < 120; tries++)
            {
                var p = new Vector3(R(-WallX + 0.8f, WallX - 0.8f), 0, R(SouthZ + 0.8f, NorthZ - 0.8f));
                if (WoodsBlocked(p)) continue;
                MakeWoodsTree(world, p, R(3.5f, 6f), true);
                placed++;
            }
            // The forest goes on beyond the walls.
            for (int i = 0, tries = 0; i < 170 && tries < 5000; tries++)
            {
                var p = new Vector3(R(-60, 60), 0, R(-40, 105));
                if (WoodsOutside(p.x, p.z) < 1.5f) continue;
                if (LakeE(p.x, p.z) < 1.2f) continue;
                MakeWoodsTree(world, p, R(4f, 6.5f), false);
                i++;
            }
            var grass = Node("Grass", world, Vector3.zero).transform;
            for (int i = 0, tries = 0; i < 700 && tries < 8000; tries++)
            {
                var p = new Vector3(R(-WallX, WallX), 0, R(SouthZ, NorthZ));
                if (LakeE(p.x, p.z) < 1.08f || p.magnitude < 2f || Mathf.Abs(p.x) < 0.7f) continue;
                MakeWoodsTuft(grass, p);
                i++;
            }
            BuildWoodsDebris(world);

            // The animals hide in the bushes. In the dream they come out when called and lead the way.
            Creature MakeAnimal(Creature.Kind kind, Vector3 home, float lane, float ahead)
            {
                var c = MakeWoodsAnimal(world, kind, home);
                c.laneOffset = lane;
                c.aheadDistance = ahead;
                return c;
            }
            MakeAnimal(Creature.Kind.Rabbit, WoodsBushes[0], -0.6f, 2.5f);
            MakeAnimal(Creature.Kind.Fox, WoodsBushes[1], 0.7f, 3.2f);
            MakeAnimal(Creature.Kind.Rabbit, WoodsBushes[2], 0.4f, 3.8f);
            MakeAnimal(Creature.Kind.Fox, WoodsBushes[3], -0.8f, 4.4f);
            MakeAnimal(Creature.Kind.Deer, WoodsBushes[6] + new Vector3(-1.5f, 0, 0), 0f, 5.2f);
            MakeAnimal(Creature.Kind.Owl, HidingTrees[0], 0.3f, 2f);
            MakeAnimal(Creature.Kind.Owl, HidingTrees[1], -0.3f, 5.8f);

            // The player, the wand (already in the right hand), the glowflies and Pip.
            PlaceRig(rigPrefab, Vector3.zero, 0f);
            BuildWand(null, new Vector3(0.2f, 1f, 0.3f), Vector3.zero, true);
            var flies = Node("Glowflies", world, Vector3.zero).transform;
            for (int i = 0; i < 9; i++) Glowfly(flies, new Vector3(R(-3f, 3f), R(0.9f, 1.7f), R(1.5f, 6f)));
            BuildPip(null, new Vector3(3f, 2.5f, 9f));

            // Systems
            var systems = Node("Game Systems", null, Vector3.zero);
            Systems(systems);
            var ws = systems.AddComponent<WorldState>();
            ws.moon = moon;
            systems.AddComponent<Stalker>();
            systems.AddComponent<HideController>();
            systems.AddComponent<BodyBehaviours>();
            systems.AddComponent<AmbientCalls>();
            var flow = systems.AddComponent<WoodsFlow>();
            flow.fallenTree = fallenTree;
            flow.shrine = shrine;
            flow.lakeShore = lakeShore;
            flow.clearingCentre = clearingCentre;
            var route = Node("Animal Route", world, Vector3.zero).transform;
            Transform P(string n, float z) => Node(n, route, OnWoods(new Vector3(0, 0, z))).transform;
            flow.routeToTree = new[] { P("Start", 3f), P("Trail", 12f), P("Before Tree", 22.3f) };
            flow.routeToLake = new[] { P("Before Tree", 22.3f), P("After Tree", 29f), P("Lake Shore", 35f) };
            flow.routeToClearing = new[] { P("Lake Shore", 35f), P("Lake Middle", 44f), P("Far Shore", 53f), P("Clearing", ClearingZ - 3f) };

            SaveScene(WoodsPath);
        }

        // ------------------------------------------------------------------ woods pieces

        static readonly Dictionary<int, MeshFactory.TreeParts> treeParts = new Dictionary<int, MeshFactory.TreeParts>();

        static MeshFactory.TreeParts TreeParts(int v)
        {
            if (!treeParts.TryGetValue(v, out var parts))
            {
                parts = MeshFactory.Tree(100 + v);
                treeParts[v] = parts;
            }
            return parts;
        }

        static Mesh RockMesh(int i) => M($"Rock {i % RockVariants}", () => MeshFactory.Rock(i % RockVariants + 1));

        /// <summary>A tree. touchable = it reacts to hands (only trees inside the play area).</summary>
        static GameObject MakeWoodsTree(Transform parent, Vector3 pos, float height, bool touchable, Color? leaves = null)
        {
            int v = rng.Next(TreeVariants);
            var parts = TreeParts(v);
            float s = height / parts.height;
            var root = Node("Tree", parent, OnWoods(pos), new Vector3(R(-4, 4), R(0, 360), R(-4, 4)));
            root.transform.localScale = Vector3.one * s;

            var trunk = Shape("Trunk", root.transform, Vector3.zero, M($"Tree Trunk {v}", () => parts.trunk), S(Mat.Bark));
            Theme(trunk, TrunkColor, TrunkColor, Themeable.Role.Trunk);
            var cap = trunk.AddComponent<CapsuleCollider>();
            cap.radius = parts.trunkRadius * 1.1f;
            cap.height = parts.height;
            cap.center = new Vector3(0, parts.height / 2f, 0);

            var canopy = Shape("Canopy", root.transform, Vector3.zero, M($"Tree Canopy {v}", () => parts.canopy), S(Mat.Foliage));
            Theme(canopy, LeafColor, leaves ?? LeafColor, Themeable.Role.Foliage);
            var sway = root.AddComponent<Swayer>();
            sway.trunk = trunk.transform;
            if (touchable) trunk.AddComponent<TouchReactive>().kind = TouchReactive.Surface.Wood;
            return root;
        }

        static void MakeWoodsBush(Transform parent, Vector3 pos, bool hidingSpot)
        {
            var root = Node(hidingSpot ? "Hiding Bush" : "Bush", parent, OnWoods(pos), new Vector3(0, R(0, 360), 0));
            int v = rng.Next(BushVariants);
            var leaves = Shape("Leaves", root.transform, Vector3.zero, M($"Bush {v}", () => MeshFactory.Bush(200 + v)), S(Mat.Foliage));
            var c = new Color(0.15f, 0.28f, 0.17f);
            Theme(leaves, c, c, Themeable.Role.Foliage);
            for (int i = 0; i < 3; i++)
            {
                float a = R(0, Mathf.PI * 2);
                var p = new Vector3(Mathf.Cos(a) * 1.05f, 0, Mathf.Sin(a) * 0.85f);
                int tv = rng.Next(TuftVariants);
                var tuft = Shape("Grass", root.transform, p, M($"Grass Tuft {tv}", () => MeshFactory.GrassTuft(300 + tv)), S(Mat.Grass), new Vector3(0, R(0, 360), 0), Vector3.one * R(0.8f, 1.3f));
                Theme(tuft, GrassColor, GrassColor, Themeable.Role.Foliage);
            }
            if (hidingSpot) root.AddComponent<HidingSpot>();
        }

        static void MakeWoodsTuft(Transform parent, Vector3 pos)
        {
            int v = rng.Next(TuftVariants);
            var tuft = Shape("Grass", parent, OnWoods(pos), M($"Grass Tuft {v}", () => MeshFactory.GrassTuft(300 + v)), S(Mat.Grass), new Vector3(0, R(0, 360), 0), Vector3.one * R(0.8f, 1.35f));
            Theme(tuft, GrassColor, GrassColor, Themeable.Role.Foliage);
        }

        static void MakeWoodsFlower(Transform parent, Vector3 pos)
        {
            var root = Node("Flower", parent, OnWoods(pos), new Vector3(0, R(0, 360), 0));
            int v = rng.Next(FlowerVariants);
            Theme(Shape("Stem", root.transform, Vector3.zero, M($"Flower Stem {v}", () => MeshFactory.FlowerStem(400 + v)), S(Mat.Grass)), GrassColor, GrassColor);
            Color petal = Color.HSVToRGB(R(0.5f, 1f) % 1f, 0.4f, 0.9f);
            Theme(Shape("Blossom", root.transform, new Vector3(0, 0.3f, 0), M($"Blossom {v}", () => MeshFactory.Blossom(500 + v, 5 + v % 3)), glow), petal, petal, Themeable.Role.Flower, 0.25f, 0.25f);
            root.AddComponent<Swayer>().degrees = 15f;
        }

        /// <summary>Rocks and stumps; the bigger rocks can be levitated in the dream and touched in both.</summary>
        static void BuildWoodsDebris(Transform world)
        {
            var debris = Node("Rocks", world, Vector3.zero).transform;
            for (int i = 0, tries = 0; i < 26 && tries < 2000; tries++)
            {
                var p = new Vector3(R(-WallX + 1, WallX - 1), 0, R(SouthZ + 1, NorthZ - 1));
                if (WoodsBlocked(p)) continue;
                float s = R(0.35f, 1.1f);
                var rock = Shape("Rock", debris, OnWoods(p) + Vector3.up * s * 0.12f, RockMesh(rng.Next(RockVariants)), S(Mat.Stone),
                    new Vector3(R(-10, 10), R(0, 360), R(-10, 10)), new Vector3(s * R(0.9f, 1.4f), s * R(0.5f, 0.8f), s));
                Theme(rock, StoneColor, StoneColor);
                if (s > 0.5f)
                {
                    rock.AddComponent<SphereCollider>().radius = 0.45f;
                    rock.AddComponent<TouchReactive>().kind = TouchReactive.Surface.Stone;
                    rock.AddComponent<Levitatable>();
                }
                i++;
            }
        }

        static Transform BuildFallenTree(Transform world)
        {
            var root = Node("Fallen Tree", world, OnWoods(new Vector3(0.3f, 0, TreeLineZ)) + Vector3.up * 0.45f, new Vector3(0, 4, 0));
            var log = M("Great Log", () =>
            {
                var path = new List<Vector3>();
                for (int k = 0; k <= 14; k++) path.Add(new Vector3(-5.6f + k * 0.8f, Noise.Perlin3(new Vector3(k * 0.35f, 0, 0), 9) * 0.12f, Noise.Perlin3(new Vector3(k * 0.3f, 2, 0), 9) * 0.2f));
                var mb = MeshFactory.Tube(path, (t, a) => Mathf.Lerp(0.62f, 0.42f, t) * (1f + 0.08f * Noise.Perlin3(new Vector3(Mathf.Cos(a) * 3, t * 14, Mathf.Sin(a) * 3), 4)), 16,
                    p => Mathf.Lerp(0.45f, 1f, Smooth(-0.5f, 0.3f, p.y)));
                // Torn roots at the thick end and two broken branches.
                for (int r = 0; r < 7; r++)
                {
                    float a = r * Mathf.PI * 2f / 7f;
                    var root = new List<Vector3> { new Vector3(-5.6f, 0, 0), new Vector3(-6.1f, Mathf.Sin(a) * 0.7f, Mathf.Cos(a) * 0.7f), new Vector3(-6.5f, Mathf.Sin(a) * 1.15f, Mathf.Cos(a) * 1.15f) };
                    mb.Append(MeshFactory.Tube(root, (t, aa) => Mathf.Lerp(0.16f, 0.03f, t), 6), Matrix4x4.identity);
                }
                foreach (var (x, side) in new[] { (-1.5f, 1f), (2.2f, -1f) })
                {
                    var br = new List<Vector3> { new Vector3(x, 0.3f, side * 0.3f), new Vector3(x + 0.4f, 1.1f, side * 0.6f), new Vector3(x + 0.9f, 1.6f, side * 0.7f) };
                    mb.Append(MeshFactory.Tube(br, (t, aa) => Mathf.Lerp(0.14f, 0.04f, t), 7), Matrix4x4.identity);
                }
                return mb;
            });
            Theme(Shape("Trunk", root.transform, Vector3.zero, log, S(Mat.Bark)), TrunkColor * 0.9f, TrunkColor * 0.9f, Themeable.Role.Trunk);
            var cap = root.AddComponent<CapsuleCollider>();
            cap.direction = 0;
            cap.radius = 0.6f;
            cap.height = 12.5f;
            cap.center = new Vector3(-0.3f, 0, 0);
            root.AddComponent<TouchReactive>().kind = TouchReactive.Surface.Wood;
            var lev = root.AddComponent<Levitatable>();
            lev.moveAside = true;
            lev.asideOffset = new Vector3(6.8f, 0f, 6f);
            lev.asideYaw = -75f;
            return root.transform;
        }

        static Transform BuildShrine(Transform world)
        {
            var root = Node("Shrine of Courage", world, OnWoods(ShrinePos), new Vector3(0, 90, 0));
            var t = root.transform;
            var stoneM = S(Mat.Stone);
            var mossy = new Color(0.4f, 0.42f, 0.4f);
            Theme(Shape("Pedestal", t, new Vector3(0, 0.6f, 0), M("Shrine Pedestal", () => MeshFactory.StandingStone(new Vector3(0.9f, 1.2f, 0.7f), 41, 0.85f)), stoneM), mossy, mossy);
            Theme(Shape("Capstone", t, new Vector3(0, 1.27f, 0), RoundBox(new Vector3(1.05f, 0.14f, 0.85f), 0.04f), stoneM), StoneColor, StoneColor);
            Theme(Shape("Base", t, new Vector3(0, 0.06f, 0), RoundBox(new Vector3(1.3f, 0.12f, 1.1f), 0.04f), stoneM), StoneColor * 0.9f, StoneColor * 0.9f);
            var box = root.AddComponent<BoxCollider>();
            box.center = new Vector3(0, 0.67f, 0);
            box.size = new Vector3(1.05f, 1.34f, 0.85f);
            var hollows = new Renderer[3];
            Vector3[] hp = { new Vector3(-0.25f, 0.85f, -0.33f), new Vector3(0f, 0.98f, -0.33f), new Vector3(0.25f, 0.85f, -0.33f) };
            for (int i = 0; i < 3; i++)
            {
                Theme(Shape("Hollow Rim", t, hp[i] + new Vector3(0, 0, 0.01f), M("Hollow Rim", () => MeshFactory.Torus(0.075f, 0.018f, 18, 6)), stoneM, new Vector3(90, 0, 0)), StoneColor * 0.7f, StoneColor * 0.7f);
                hollows[i] = Raw(PrimitiveType.Sphere, "Hollow " + (i + 1), t, hp[i], new Vector3(0.12f, 0.12f, 0.06f), glow).GetComponent<Renderer>();
            }
            var shrine = root.AddComponent<Shrine>();
            shrine.hollows = hollows;
            shrine.touchPoint = Node("Touch Point", t, new Vector3(0, 0.92f, -0.42f)).transform;
            shrine.shrineLight = PointLight("Shrine Light", t, new Vector3(0, 1.1f, -0.7f), new Color(0.7f, 0.85f, 1f), 0f, 7f);
            return t;
        }

        static FrozenLake BuildLake(Transform world, out Transform shore)
        {
            var root = Node("Frozen Lake", world, new Vector3(0, 0, LakeZ));
            var t = root.transform;
            MeshBuilder Ellipse(float rx, float rz, float y)
            {
                var mb = new MeshBuilder();
                int c = mb.Add(new Vector3(0, y, 0), Vector3.up);
                const int n = 64;
                for (int i = 0; i < n; i++)
                {
                    float a = i * Mathf.PI * 2f / n;
                    mb.Add(new Vector3(Mathf.Cos(a) * rx, y, Mathf.Sin(a) * rz), Vector3.up);
                }
                for (int i = 0; i < n; i++) mb.Tri(c, 1 + i, 1 + (i + 1) % n);
                return mb;
            }
            var waterC = new Color(0.08f, 0.12f, 0.2f);
            Theme(Shape("Water", t, Vector3.zero, M("Lake Water", () => Ellipse(LakeRX * 1.08f, LakeRZ * 1.08f, -0.12f)), S(Mat.Water)), waterC, waterC, Themeable.Role.Water, 0.05f, 0.05f);
            var ice = Shape("Ice", t, Vector3.zero, M("Lake Ice", () => Ellipse(LakeRX * 1.06f, LakeRZ * 1.06f, -0.02f)), transparent);

            var stones = new List<Transform>();
            for (int i = 0; i < 13; i++)
            {
                float z = -LakeRZ + 0.9f + i * ((2f * LakeRZ - 1.8f) / 12f);
                var s = Shape("Stepping Stone", t, new Vector3(R(-0.25f, 0.25f), -0.2f, z), RockMesh(rng.Next(RockVariants)), S(Mat.Stone),
                    new Vector3(0, R(0, 360), 0), new Vector3(0.8f, 0.3f, 0.65f));
                Theme(s, StoneColor * 0.75f, StoneColor * 0.75f);
                stones.Add(s.transform);
            }

            // Barriers: the water either side of the stone path, and a gate on the path until spring.
            float blockW = WallX - 1f;
            Collider("Lake Block", t, new Vector3(-(1f + blockW / 2f), 1f, 0), new Vector3(blockW, 3f, 2f * LakeRZ + 1.2f));
            Collider("Lake Block", t, new Vector3(1f + blockW / 2f, 1f, 0), new Vector3(blockW, 3f, 2f * LakeRZ + 1.2f));
            var gate = Collider("Ice Gate", t, new Vector3(0, 1f, -LakeRZ + 0.1f), new Vector3(2.2f, 3f, 0.4f));
            var path = Node("Stone Path", t, Vector3.zero);
            var floor = Collider("Path Floor", path.transform, new Vector3(0, 0.05f, 0), new Vector3(2f, 0.1f, 2f * LakeRZ + 1.5f));
            MakeTeleportable(floor);

            // Cherry trees around the shore blossom when spring comes.
            var blossom = new List<Themeable>();
            Vector3[] cherry = { new Vector3(-4.5f, 0, 34.6f), new Vector3(4.8f, 0, 34.8f), new Vector3(-9f, 0, 35.5f), new Vector3(9.2f, 0, 35.4f), new Vector3(-4.6f, 0, 53.4f), new Vector3(5f, 0, 53.2f) };
            foreach (var p in cherry)
            {
                var tree = MakeWoodsTree(world, p, R(4f, 5f), true, BlossomColor);
                tree.name = "Cherry Tree";
                blossom.Add(tree.transform.Find("Canopy").GetComponent<Themeable>());
            }

            shore = Node("Lake Shore", world, OnWoods(new Vector3(0, 0, LakeZ - LakeRZ - 1.5f))).transform;
            var lake = root.AddComponent<FrozenLake>();
            lake.ice = ice.GetComponent<Renderer>();
            lake.stones = stones.ToArray();
            lake.gate = gate;
            lake.springPath = path;
            lake.meditateSpot = shore;
            lake.blossomTrees = blossom.ToArray();
            return lake;
        }

        static void BuildClearing(Transform world, out Transform centre, out Transform unicornSpot)
        {
            var c = new Vector3(0, 0, ClearingZ);
            var root = Node("Moon Clearing", world, OnWoods(c));
            centre = root.transform;

            var stump = M("Clearing Stump", () =>
            {
                var path = new List<Vector3> { new Vector3(0, -0.15f, 0), new Vector3(0, 0.15f, 0), new Vector3(0, 0.35f, 0), new Vector3(0.01f, 0.55f, 0) };
                return MeshFactory.Tube(path, (t, a) => 0.36f * (1f + Smooth(0.4f, 0f, t) * 0.5f * Mathf.Pow(Mathf.Abs(Mathf.Sin(a * 2.5f)), 3f)), 16,
                    p => Mathf.Lerp(0.4f, 1f, Smooth(-0.15f, 0.5f, p.y)), false, true);
            });
            var st = Shape("Stump", root.transform, Vector3.zero, stump, S(Mat.Bark));
            Theme(st, TrunkColor, TrunkColor);
            BoxCol(st);

            // The music box on the stump.
            var boxRoot = Node("Music Box", root.transform, new Vector3(0, 0.63f, 0), new Vector3(0, 180, 0));
            var bt = boxRoot.transform;
            var walnut = new Color(0.35f, 0.2f, 0.12f);
            var brass = new Color(0.8f, 0.65f, 0.35f);
            Theme(Shape("Box", bt, Vector3.zero, RoundBox(new Vector3(0.3f, 0.16f, 0.22f), 0.015f), S(Mat.Wood)), walnut, walnut);
            Theme(Shape("Inlay", bt, new Vector3(0, 0, -0.111f), RoundBox(new Vector3(0.24f, 0.1f, 0.004f), 0.002f), S(Mat.Metal)), brass, brass);
            var lid = Node("Lid Hinge", bt, new Vector3(0, 0.08f, 0.11f)).transform;
            Theme(Shape("Lid", lid, new Vector3(0, 0.012f, -0.11f), RoundBox(new Vector3(0.3f, 0.024f, 0.22f), 0.01f), S(Mat.Wood)), walnut, walnut);
            var crank = Node("Crank", bt, new Vector3(0.16f, 0f, 0f), new Vector3(0, 90, 0)).transform;
            Theme(Shape("Crank Arm", crank, new Vector3(0, 0.025f, 0.012f), RoundBox(new Vector3(0.01f, 0.05f, 0.008f), 0.003f), S(Mat.Metal)), brass, brass);
            Theme(Shape("Crank Knob", crank, new Vector3(0, 0.05f, 0.022f), SphereMesh, S(Mat.Metal), null, Vector3.one * 0.016f), brass, brass);
            var dancer = Node("Dancer", bt, new Vector3(0, 0.085f, 0)).transform;
            Theme(Shape("Dancer Skirt", dancer, new Vector3(0, 0.02f, 0), M("Dancer Skirt", () => MeshFactory.Lathe(new[] { new Vector2(0, 0), new Vector2(0.028f, 0), new Vector2(0.006f, 0.05f), new Vector2(0, 0.05f) }, 14)), glow),
                new Color(0.9f, 0.8f, 1f), new Color(0.9f, 0.8f, 1f), Themeable.Role.Static, 0.3f, 0.3f);
            Theme(Shape("Dancer Head", dancer, new Vector3(0, 0.078f, 0), SphereMesh, glow, null, Vector3.one * 0.016f), new Color(1f, 0.9f, 0.8f), new Color(1f, 0.9f, 0.8f), Themeable.Role.Static, 0.3f, 0.3f);
            var music = boxRoot.AddComponent<MusicBox>();
            music.lid = lid;
            music.crank = crank;
            music.dancer = dancer;

            // Moonbeam over the clearing, flowers around it, glowflies.
            var beam = Node("Moonbeam", root.transform, new Vector3(0, 9f, 0), new Vector3(90, 0, 0)).AddComponent<Light>();
            beam.type = LightType.Spot;
            beam.spotAngle = 75f;
            beam.range = 14f;
            beam.intensity = 1.4f;
            beam.color = new Color(0.75f, 0.8f, 1f);
            beam.shadows = LightShadows.None;
            beam.renderMode = LightRenderMode.ForcePixel;
            for (int i = 0; i < 36; i++)
            {
                float a = i * 10f * Mathf.Deg2Rad + R(-0.05f, 0.05f), r = R(6.5f, 9f);
                MakeWoodsFlower(root.transform, c + new Vector3(Mathf.Cos(a) * r, 0, Mathf.Sin(a) * r));
            }
            var flies = Node("Clearing Glowflies", root.transform, Vector3.zero).transform;
            for (int i = 0; i < 12; i++) Glowfly(flies, c + new Vector3(R(-6f, 6f), R(0.8f, 2.2f), R(-6f, 6f)));

            unicornSpot = Node("Unicorn Spot", root.transform, new Vector3(6f, 0, 6f)).transform;
        }

        // ------------------------------------------------------------------ animals

        /// <summary>A four-legged animal in parts: torso, four legs (pivoting at the hip) and a head pivot.</summary>
        static GameObject MakeQuadruped(Transform parent, string name, Vector3 pos, AnimalMeshes.Build b, Material mat, Color coat,
            out Transform[] legs, out Transform headPivot, out Renderer[] coatRenderers)
        {
            var root = Node(name, parent, pos);
            var rends = new List<Renderer>();
            string key = name + " " + b.seed;
            var torso = Shape("Torso", root.transform, Vector3.zero, M(key + " Torso", () => AnimalMeshes.Torso(b)), mat);
            rends.Add(torso.GetComponent<Renderer>());
            legs = new Transform[4];
            int k = 0;
            foreach (float z in new[] { 1f, -1f })
            foreach (float x in new[] { -1f, 1f })
            {
                bool front = z > 0f;
                var hip = Node(front ? "Front Leg" : "Hind Leg", root.transform, new Vector3(x * b.width * 0.3f, b.Hip, z * b.length * 0.33f)).transform;
                var leg = Shape("Leg", hip, Vector3.zero, M(key + (front ? " Front Leg" : " Hind Leg"), () => AnimalMeshes.Leg(b, front)), mat);
                rends.Add(leg.GetComponent<Renderer>());
                legs[k++] = hip;
            }
            headPivot = Node("Head Pivot", root.transform, b.NeckBase).transform;
            var head = Shape("Neck and Head", headPivot, Vector3.zero, M(key + " Head", () => AnimalMeshes.NeckHead(b)), mat);
            rends.Add(head.GetComponent<Renderer>());
            foreach (var r in rends) Theme(r.gameObject, coat, coat);
            coatRenderers = rends.ToArray();
            return root;
        }

        static Creature MakeWoodsAnimal(Transform world, Creature.Kind kind, Vector3 home)
        {
            GameObject root;
            Transform[] legs = null;
            var eyeC = new Color(0.08f, 0.06f, 0.05f);
            switch (kind)
            {
                case Creature.Kind.Fox:
                {
                    var b = AnimalMeshes.Fox;
                    root = MakeQuadruped(world, "Fox", home, b, S(Mat.Fur), new Color(0.75f, 0.38f, 0.14f), out legs, out var head, out _);
                    foreach (float s in new[] { -1f, 1f })
                        Theme(Shape("Eye", head, AnimalMeshes.EyePosition(b, s), SphereMesh, glow, null, Vector3.one * 0.022f), eyeC, eyeC, Themeable.Role.Static, 0.2f, 0.2f);
                    break;
                }
                case Creature.Kind.Deer:
                {
                    var b = AnimalMeshes.Deer;
                    root = MakeQuadruped(world, "Deer", home, b, S(Mat.Fur), new Color(0.55f, 0.38f, 0.24f), out legs, out var head, out _);
                    foreach (float s in new[] { -1f, 1f })
                        Theme(Shape("Eye", head, AnimalMeshes.EyePosition(b, s), SphereMesh, glow, null, Vector3.one * 0.03f), eyeC, eyeC, Themeable.Role.Static, 0.2f, 0.2f);
                    break;
                }
                case Creature.Kind.Owl:
                {
                    root = Node("Owl", world, home + Vector3.up * 2.4f);
                    var brown = new Color(0.45f, 0.35f, 0.25f);
                    Theme(Shape("Body", root.transform, Vector3.zero, M("Owl Body", () => AnimalMeshes.OwlBody(9)), S(Mat.Feathers)), brown, brown);
                    foreach (float s in new[] { -1f, 1f })
                    {
                        Theme(Shape("Wing", root.transform, new Vector3(s * 0.08f, 0.17f, -0.01f), M("Owl Wing", AnimalMeshes.OwlWing), S(Mat.Feathers), null, new Vector3(s, 1f, 1f)), brown * 0.85f, brown);
                        Theme(Shape("Eye", root.transform, new Vector3(s * 0.035f, 0.268f, 0.068f), SphereMesh, glow, null, Vector3.one * 0.026f), new Color(1f, 0.75f, 0.2f), new Color(1f, 0.75f, 0.2f), Themeable.Role.Static, 0.6f, 0.6f);
                    }
                    break;
                }
                default:
                {
                    root = Node("Rabbit", world, home);
                    int v = rng.Next(3);
                    var grey = new Color(0.55f, 0.5f, 0.45f);
                    Theme(Shape("Body", root.transform, Vector3.zero, M($"Hare {v}", () => MeshFactory.Hare(600 + v)), S(Mat.Fur)), grey, grey);
                    foreach (float s in new[] { -1f, 1f })
                        Theme(Shape("Eye", root.transform, new Vector3(s * 0.07f, 0.405f, 0.305f), SphereMesh, glow, null, Vector3.one * 0.04f), eyeC, eyeC, Themeable.Role.Static, 0.2f, 0.2f);
                    break;
                }
            }
            root.transform.position = new Vector3(home.x, root.transform.position.y + WoodsHeight(home.x, home.z), home.z);
            root.transform.localEulerAngles = new Vector3(0, R(0, 360), 0);
            var creature = root.AddComponent<Creature>();
            creature.kind = kind;
            creature.legs = legs;
            creature.speed = kind == Creature.Kind.Deer ? 1.8f : kind == Creature.Kind.Owl ? 2.2f : 1.6f;
            return creature;
        }

        static void BuildUnicorn(Transform world, Transform spot)
        {
            var b = AnimalMeshes.Unicorn;
            var white = new Color(0.95f, 0.95f, 1f);
            var root = MakeQuadruped(world, "Unicorn", spot.position, b, S(Mat.Fur), white, out var legs, out var head, out var coat);
            root.transform.rotation = Quaternion.LookRotation(new Vector3(0, 0, ClearingZ) - new Vector3(spot.position.x, 0, spot.position.z));
            var mane = Shape("Mane", head, Vector3.zero, M("Unicorn Mane", () => AnimalMeshes.Mane(b)), S(Mat.Fur));
            Theme(mane, white, white);
            AnimalMeshes.HornBase(b, out var hornPos, out var hornRot);
            var hornNode = Node("Horn", head, hornPos);
            hornNode.transform.localRotation = hornRot;
            var horn = Shape("Horn", hornNode.transform, Vector3.zero, M("Unicorn Horn", AnimalMeshes.Horn), glow, null, new Vector3(0.9f, 0.48f, 0.9f));
            var hornTip = Node("Horn Tip", hornNode.transform, new Vector3(0, 0.48f, 0)).transform;
            var hornLight = PointLight("Horn Light", hornNode.transform, new Vector3(0, 0.3f, 0), new Color(1f, 0.9f, 0.7f), 1.2f, 4f);
            var eyes = new Renderer[2];
            for (int i = 0; i < 2; i++)
                eyes[i] = Raw(PrimitiveType.Sphere, "Eye", head, AnimalMeshes.EyePosition(b, i == 0 ? -1f : 1f), Vector3.one * 0.05f, glow).GetComponent<Renderer>();

            var u = root.AddComponent<Unicorn>();
            u.headPivot = head;
            u.hornTip = hornTip;
            u.legs = legs;
            u.coat = coat;
            u.mane = new[] { mane.GetComponent<Renderer>() };
            u.eyes = eyes;
            u.horn = horn.GetComponent<Renderer>();
            u.hornLight = hornLight;
            u.clearingSpot = spot;
        }
    }
}
