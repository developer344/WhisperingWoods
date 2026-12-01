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
    ///   z 37..51   the frozen river, winding from wall to wall (River.cs); stepping stones under the ice where it crosses the trail
    ///   z 54..72   the Moon Clearing with the music box on a stump
    /// </summary>
    public static partial class NightmareBuilder
    {
        // ------------------------------------------------------------------ shared pieces

        static readonly Color TrunkColor = new Color(0.32f, 0.25f, 0.2f);
        static readonly Color LeafColor = new Color(0.16f, 0.3f, 0.19f);
        static readonly Color GroundColor = new Color(0.24f, 0.22f, 0.17f);
        // The sunny dream: a little brighter and greener than the same woods at night.
        static readonly Color DreamGroundColor = new Color(0.33f, 0.36f, 0.2f);
        static readonly Color DreamGrassColor = new Color(0.3f, 0.55f, 0.22f);
        static readonly Color DreamLeafColor = new Color(0.22f, 0.44f, 0.22f);
        static readonly Color StoneColor = new Color(0.42f, 0.42f, 0.46f);
        static readonly Color GrassColor = new Color(0.18f, 0.32f, 0.17f);
        static readonly Color BlossomColor = new Color(1f, 0.72f, 0.85f);

        const int TreeVariants = 10, BushVariants = 6, TuftVariants = 6, FlowerVariants = 4, RockVariants = 6;

        static float Smooth(float a, float b, float x) => Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(a, b, x));

        static void Systems(GameObject go)
        {
            go.AddComponent<PlayerRig>();
            var avatar = go.AddComponent<WitchAvatar>();
            // The real Quest controllers, from the Meta XR SDK (left empty if the SDK isn't installed).
            avatar.touchPlusLeft = MetaControllerModel("MetaQuestTouchPlus/MetaQuestTouchPlus_Left.fbx");
            avatar.touchPlusRight = MetaControllerModel("MetaQuestTouchPlus/MetaQuestTouchPlus_Right.fbx");
            avatar.quest2Left = MetaControllerModel("OculusTouchForQuest2/OculusTouchForQuest2_Left.fbx");
            avatar.quest2Right = MetaControllerModel("OculusTouchForQuest2/OculusTouchForQuest2_Right.fbx");
            go.AddComponent<PromptUI>();
            go.AddComponent<ScreenFader>();
        }

        static GameObject MetaControllerModel(string path) =>
            UnityEditor.AssetDatabase.LoadAssetAtPath<GameObject>("Packages/com.meta.xr.sdk.core/Meshes/" + path);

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
            // Pip glows softly in the dark (nightmare, tower at night); in the sunny dream that glow made it
            // look white and washed out, so there it is a warm tan owl with hardly any glow of its own.
            var cream = new Color(0.95f, 0.85f, 0.65f);
            var tan = new Color(0.6f, 0.47f, 0.33f);
            Theme(Shape("Body", root.transform, Vector3.zero, M("Pip Body", () => AnimalMeshes.OwlBody(5)), glow, null, Vector3.one * 0.8f), cream, tan, Themeable.Role.Static, 0.35f, 0.04f);
            var wing = M("Owl Wing", AnimalMeshes.OwlWing);
            var lw = Node("Left Wing", root.transform, new Vector3(-0.07f, 0.17f, -0.01f) * 0.8f);
            Theme(Shape("Wing", lw.transform, Vector3.zero, wing, glow, new Vector3(0, 0, 0), new Vector3(-0.8f, 0.8f, 0.8f)), cream * 0.9f, tan * 0.85f, Themeable.Role.Static, 0.3f, 0.03f);
            var rw = Node("Right Wing", root.transform, new Vector3(0.07f, 0.17f, -0.01f) * 0.8f);
            Theme(Shape("Wing", rw.transform, Vector3.zero, wing, glow, null, Vector3.one * 0.8f), cream * 0.9f, tan * 0.85f, Themeable.Role.Static, 0.3f, 0.03f);
            var eyes = new Renderer[2];
            for (int i = 0; i < 2; i++)
            {
                float s = i == 0 ? -1f : 1f;
                eyes[i] = Raw(PrimitiveType.Sphere, "Eye", root.transform, new Vector3(s * 0.036f, 0.27f, 0.072f) * 0.8f, Vector3.one * 0.03f, glow).GetComponent<Renderer>();
                var pupil = Raw(PrimitiveType.Sphere, "Pupil", root.transform, new Vector3(s * 0.036f, 0.27f, 0.087f) * 0.8f, Vector3.one * 0.016f, lit);
                Theme(pupil, new Color(0.02f, 0.02f, 0.02f), new Color(0.02f, 0.02f, 0.02f));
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
                // The glass is solid: you can look out but not lean through.
                Collider("Window Glass", seg, new Vector3(0, 1.65f, 0), new Vector3(0.9f, 1.3f, 0.3f));
                var pane = Raw(PrimitiveType.Quad, "Window", seg, new Vector3(0, 1.65f, 0.05f), new Vector3(0.84f, 1.3f, 1f), glow);
                windowPane = pane.GetComponent<Renderer>();
                WindowFrame(seg, new Vector3(0, 1.65f, -0.13f), Vector3.zero, 0.84f, 1.3f, woodM, wood, wood);
                windowSill = Node("Windowsill", seg, new Vector3(0, 0.96f, -0.22f), new Vector3(0, 180, 0)).transform;
                pipEntry = Node("Pip Outside", seg, new Vector3(0, 2.2f, 3.5f)).transform;
            }

            // Solid containment, so you can't leave the room however you move (stick, teleport, jump or
            // walking in your real room): a ring of thick walls floor to ceiling right behind the stone wall,
            // and thick slabs under the floor and over the ceiling.
            var bounds = Node("Room Collision", room, Vector3.zero).transform;
            const int ringSegs = 24;
            float ringWidth = 2f * Mathf.PI * (radius + 1f) / ringSegs + 0.3f;
            for (int i = 0; i < ringSegs; i++)
            {
                float a = i * 360f / ringSegs;
                var dir = Quaternion.Euler(0, a, 0) * Vector3.forward;
                Collider("Wall Collision", bounds, dir * (radius + 0.5f) + Vector3.up * (height / 2f), new Vector3(ringWidth, height + 2f, 1f), new Vector3(0, a, 0));
            }
            Collider("Floor Slab", bounds, new Vector3(0, -0.55f, 0), new Vector3(9f, 1f, 9f));
            Collider("Ceiling Slab", bounds, new Vector3(0, height + 0.6f, 0), new Vector3(9f, 1f, 9f));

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
            // The wand lies along the front edge (handle left, tip right) and the jar stands in the back
            // corner, well clear of it (the wand's tip used to end inside the jar).
            var wand = BuildWand(room, standPos + new Vector3(-0.18f, 0.565f, -0.13f), new Vector3(0, 85, 0), false);
            var jar = Node("Glass Jar", room, standPos + new Vector3(0.13f, 0.63f, 0.1f)).transform;
            Theme(Shape("Jar Lid", jar, new Vector3(0, 0.1f, 0), JarLid, metal), new Color(0.6f, 0.5f, 0.3f), new Color(0.6f, 0.5f, 0.3f));
            Shape("Jar Glass", jar, Vector3.zero, JarGlass, glass);
            var jarFly = Raw(PrimitiveType.Sphere, "Glowfly", jar, Vector3.zero, Vector3.one * 0.04f, glow);
            var jarFirefly = jarFly.AddComponent<Firefly>();
            jarFirefly.catchable = false;
            jarFirefly.wanderRadius = 0.025f;   // stays well inside the glass, below the lid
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
            GameObject topBook = null;
            for (int i = 0; i < 4; i++)
                topBook = Box("Spellbook", desk.transform, new Vector3(-0.35f, 0.39f + i * 0.04f, 0.05f), new Vector3(0.26f - i * 0.02f, 0.038f, 0.19f), fabric, bookColors[i], false, new Vector3(0, R(-12, 12), 0));
            // The top spellbook lifts when you point the wand at it and shake (spell practice).
            topBook.name = "Practice Spellbook";
            var bookLift = topBook.AddComponent<Levitatable>();
            bookLift.height = 0.35f;
            bookLift.hoverSeconds = 2.5f;
            var glassC = new Color(0.8f, 0.9f, 1f);
            Theme(Shape("Hourglass", desk.transform, new Vector3(0.3f, 0.48f, 0f), M("Hourglass", () => MeshFactory.Lathe(new[]
            {
                new Vector2(0, -0.1f), new Vector2(0.06f, -0.1f), new Vector2(0.055f, -0.05f), new Vector2(0.012f, 0f), new Vector2(0.055f, 0.05f), new Vector2(0.06f, 0.1f), new Vector2(0, 0.1f),
            }, 18)), glass), glassC, glassC);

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

            // Two flower pots on the windowsill, either side of Pip's spot: they bloom when you dance (spell
            // practice), and the flower in the left one can be picked (the next practice step).
            var pots = new List<FlowerOpen>();
            var potMesh = M("Flower Pot", () => MeshFactory.Lathe(new[]
            {
                new Vector2(0, 0), new Vector2(0.045f, 0), new Vector2(0.058f, 0.09f), new Vector2(0.064f, 0.095f), new Vector2(0.064f, 0.105f), new Vector2(0.052f, 0.105f), new Vector2(0.05f, 0.09f), new Vector2(0, 0.088f),
            }, 18));
            foreach (float x in new[] { -0.3f, 0.3f })
            {
                Vector3 at = windowSill.TransformPoint(new Vector3(x, -0.02f, 0f));
                var pot = Node("Flower Pot", room, at, new Vector3(0, R(0, 360), 0)).transform;
                Theme(Shape("Pot", pot, Vector3.zero, potMesh, S(Mat.Stone)), new Color(0.62f, 0.33f, 0.22f), new Color(0.62f, 0.33f, 0.22f));
                int v = rng.Next(FlowerVariants);
                // The flower stands in the pot on its own, so it can be picked out of it.
                var plant = Node("Potted Flower", pot, new Vector3(0, 0.085f, 0)).transform;
                Theme(Shape("Stem", plant, Vector3.zero, M($"Flower Stem {v}", () => MeshFactory.FlowerStem(400 + v)), woodM, null, Vector3.one * 0.8f), GrassColor, GrassColor);
                Color petal = Color.HSVToRGB(R(0.75f, 1f) % 1f, 0.45f, 0.95f);
                var blossom = Shape("Blossom", plant, new Vector3(0, 0.245f, 0), M($"Blossom {v}", () => MeshFactory.Blossom(500 + v, 5 + v % 3)), glow);
                Theme(blossom, petal, petal, Themeable.Role.Static, 0.35f, 0.35f);
                if (x < 0f)
                {
                    // Practice: in the tower this one can be picked before any dream (anyWorld).
                    var pick = MakePickable(plant.gameObject, blossom.transform, false);
                    pick.anyWorld = true;
                    var col = plant.GetComponent<CapsuleCollider>();
                    col.height = 0.28f;
                    col.center = new Vector3(0, 0.14f, 0);
                }
                var open = pot.gameObject.AddComponent<FlowerOpen>();
                open.blossom = blossom.transform;
                open.closedScale = 0.2f;
                pots.Add(open);
            }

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
            flow.book = bookLift;
            flow.flowerPots = pots.ToArray();
            flow.jarGlowfly = jarFly;
            flow.window = windowPane;

            SaveScene(TowerPath);
        }

        // ------------------------------------------------------------------ The Whispering Woods

        const float WoodsSize = 180f, WoodsOffsetZ = 33f;
        // The play area is wide enough to roam; the river runs from wall to wall (see River.cs).
        const float TreeLineZ = 24f, ClearingZ = 63f;
        const float WallX = 22f, SouthZ = -9f, NorthZ = 75f;
        static readonly Vector3 ShrinePos = new Vector3(3.6f, 0f, 21.2f);
        static readonly Vector3[] WoodsBushes =
        {
            new Vector3(-5f, 0, 6f), new Vector3(6f, 0, 10f), new Vector3(-6.5f, 0, 16.5f), new Vector3(7f, 0, 18.5f), new Vector3(-4f, 0, -4.5f),
            new Vector3(9f, 0, 3f), new Vector3(-9f, 0, 11f),
        };
        static readonly Vector3[] HidingTrees = { new Vector3(-3.4f, 0, 9.5f), new Vector3(3.6f, 0, 14f), new Vector3(-3.3f, 0, 20.5f) };
        // The signs with the grand objectives: (id, where it stands, the point it faces).
        static readonly (string id, Vector3 pos, Vector3 faces)[] ObjectiveSigns =
        {
            ("Start", new Vector3(2.3f, 0, 4.2f), new Vector3(0, 0, 0)),
            // Beside the shrine (on its south side, level with its front), not in front of it; turned to the trail.
            ("Shrine", new Vector3(3.4f, 0, 18.9f), new Vector3(0, 0, 17.5f)),
            ("Lake", new Vector3(-2.3f, 0, 37f), new Vector3(0, 0, 31f)),
            ("Clearing", new Vector3(2.3f, 0, 51.2f), new Vector3(0, 0, 46f)),
        };

        /// <summary>Distance from the middle of the river in half-widths (1 = the water's edge).</summary>
        static float RiverE(float x, float z) => River.E(x, z);
        static float WoodsOutside(float x, float z) => Mathf.Max(Mathf.Abs(x) - (WallX - 0.3f), Mathf.Max(SouthZ + 0.5f - z, z - (NorthZ - 0.5f)));

        static float WoodsHeight(float x, float z)
        {
            float h = Noise.Fbm3(new Vector3(x * 0.07f, 0.5f, z * 0.07f), 3, 7) * 0.08f;
            float hill = Smooth(0f, 40f, WoodsOutside(x, z));
            h += hill * hill * (9f + 5f * Noise.Fbm3(new Vector3(x * 0.03f, 1.5f, z * 0.03f), 3, 8));
            // The river bed, with banks that slope down to it. Out in the hills it cuts a wider valley.
            float outside = Mathf.Max(0f, WoodsOutside(x, z));
            float e = RiverE(x, z);
            float valley = Smooth(1.6f + outside * 0.12f, 1f, e);
            float bed = Smooth(1.12f, 0.6f, e);
            h = Mathf.Lerp(h, Mathf.Min(h, 0.05f), valley);
            return Mathf.Lerp(h, -0.9f, bed);
        }

        static float WoodsOcclusion(float x, float z)
        {
            float ao = 1f;
            if (z > -4f && z < 74f && RiverE(x, z) > 1.05f)
                ao -= 0.22f * Smooth(1.5f, 0.3f, Mathf.Abs(x + Mathf.Sin(z * 0.17f) * 0.5f));
            ao -= 0.25f * Smooth(1.25f, 1f, RiverE(x, z));
            return ao;
        }

        static Vector3 OnWoods(Vector3 p) => new Vector3(p.x, WoodsHeight(p.x, p.z), p.z);

        // Every bush and tree placed so far (flat), so rocks and logs never end up inside a bush and
        // bushes never grow out of a trunk.
        static readonly List<Vector3> bushSpots = new List<Vector3>(), treeSpots = new List<Vector3>();
        const float BushClearance = 1.7f, TreeClearance = 1.4f;

        static bool NearBush(Vector3 p, float extra = 0f)
        {
            foreach (var b in bushSpots) if (new Vector2(p.x - b.x, p.z - b.z).sqrMagnitude < (BushClearance + extra) * (BushClearance + extra)) return true;
            return false;
        }

        static bool NearTree(Vector3 p)
        {
            foreach (var t in treeSpots) if (new Vector2(p.x - t.x, p.z - t.z).sqrMagnitude < TreeClearance * TreeClearance) return true;
            return false;
        }

        static bool WoodsBlocked(Vector3 p)
        {
            if (NearBush(p)) return true;                                                      // inside a bush
            if (Mathf.Abs(p.x) < 2.6f) return true;                                            // the trail
            if (p.magnitude < 4.5f) return true;
            if (Vector3.Distance(p, ShrinePos) < 2.6f) return true;
            if (Mathf.Abs(p.x) < 6.5f && Mathf.Abs(p.z - TreeLineZ) < 3f) return true;          // the fallen tree
            if (RiverE(p.x, p.z) < 1.4f) return true;
            if (Vector3.Distance(p, new Vector3(0, 0, ClearingZ)) < 10.5f) return true;
            foreach (var b in WoodsBushes) if (Vector3.Distance(p, b) < 2.6f) return true;
            foreach (var t in HidingTrees) if (Vector3.Distance(p, t) < 2.2f) return true;
            foreach (var sign in ObjectiveSigns) if (Vector3.Distance(p, sign.pos) < 1.6f) return true;
            return false;
        }

        // ------------------------------------------------------------------ the trail

        /// <summary>The trail's middle line: it wanders gently, then runs straight to the river crossing.</summary>
        static float TrailX(float z) => -0.5f * Mathf.Sin(z * 0.17f) * (1f - Smooth(33f, 37.5f, z));

        // The side path from the trail to the front of the shrine.
        static readonly Vector3[] ShrineBranch = { new Vector3(TrailX(18.2f), 0, 18.2f), new Vector3(1.3f, 0, 20.3f), new Vector3(2.5f, 0, 21.2f) };

        static float DistanceToPolyline(Vector3 p, Vector3[] line)
        {
            float best = float.MaxValue;
            for (int i = 0; i < line.Length - 1; i++)
            {
                Vector3 a = line[i], ab = line[i + 1] - a, ap = p - a;
                ab.y = 0; ap.y = 0;
                float k = Mathf.Clamp01(Vector3.Dot(ap, ab) / Mathf.Max(1e-4f, ab.sqrMagnitude));
                best = Mathf.Min(best, (ap - ab * k).magnitude);
            }
            return best;
        }

        /// <summary>Resamples a line every step metres (flat, y ignored).</summary>
        static List<Vector3> Resample(IList<Vector3> line, float step)
        {
            var o = new List<Vector3> { line[0] };
            float carry = 0f;
            for (int i = 0; i < line.Count - 1; i++)
            {
                Vector3 a = line[i], b = line[i + 1];
                float len = Vector3.Distance(a, b);
                for (float d = step - carry; d <= len; d += step) o.Add(Vector3.Lerp(a, b, d / len));
                carry = (carry + len) % step;
            }
            if (Vector3.Distance(o[o.Count - 1], line[line.Count - 1]) > 0.05f) o.Add(line[line.Count - 1]);
            return o;
        }

        /// <summary>A strip of packed earth along the points, following the ground, with soft darker edges.</summary>
        static MeshBuilder PathStrip(List<Vector3> pts, float half)
        {
            var mb = new MeshBuilder();
            for (int i = 0; i < pts.Count; i++)
            {
                Vector3 dir = pts[Mathf.Min(i + 1, pts.Count - 1)] - pts[Mathf.Max(i - 1, 0)]; dir.y = 0;
                Vector3 side = Vector3.Cross(Vector3.up, dir.normalized);
                float[] offs = { -half - 0.18f, -half, 0f, half, half + 0.18f };
                float[] ao = { 0.55f, 0.75f, 1f, 0.75f, 0.55f };
                float[] lift = { 0.015f, 0.045f, 0.05f, 0.045f, 0.015f };
                for (int k = 0; k < offs.Length; k++)
                {
                    Vector3 p = pts[i] + side * offs[k];
                    mb.Add(new Vector3(p.x, WoodsHeight(p.x, p.z) + lift[k], p.z), Vector3.up, ao[k]);
                }
            }
            for (int i = 0; i < pts.Count - 1; i++)
                for (int k = 0; k < 4; k++)
                {
                    int a = i * 5 + k;
                    mb.Quad(a, a + 5, a + 6, a + 1);
                }
            return mb;
        }

        static readonly Color PathNight = new Color(0.2f, 0.17f, 0.13f), PathDream = new Color(0.52f, 0.42f, 0.28f);

        /// <summary>
        /// The trail you follow: packed earth from the start to the shrine, the fallen tree, the river
        /// crossing and the Moon Clearing, edged with small glowing stones (PathGlow).
        /// </summary>
        static void BuildTrail(Transform world)
        {
            var root = Node("Trail", world, Vector3.zero).transform;
            float nearBank = River.Z - River.HalfWidth - 1.2f, farBank = River.Z + River.HalfWidth + 1.2f, end = ClearingZ - 6.5f;

            // The main line (with the river crossing in it, so distances along the trail are continuous).
            var main = new List<Vector3>();
            for (float z = -3f; z < nearBank; z += 0.5f) main.Add(new Vector3(TrailX(z), 0, z));
            main.Add(new Vector3(TrailX(nearBank), 0, nearBank));
            main.Add(River.Center(0f) - River.Across(0f) * River.HalfWidth);
            main.Add(River.Center(0f) + River.Across(0f) * River.HalfWidth);
            for (float z = farBank; z <= end; z += 0.5f) main.Add(new Vector3(0, 0, z));
            var mainPts = Resample(main, 0.5f);

            // Earth only on land (the stepping stones carry you over the water).
            var piece = new List<Vector3>();
            int pieces = 0;
            void Flush()
            {
                if (piece.Count > 1)
                {
                    var pts = new List<Vector3>(piece);
                    var strip = Shape("Path", root, Vector3.zero, M($"Trail {pieces++}", () => PathStrip(pts, 0.62f)), S(Mat.Ground));
                    Theme(strip, PathNight, PathDream);
                }
                piece.Clear();
            }
            foreach (var p in mainPts) { if (RiverE(p.x, p.z) < 1.15f) Flush(); else piece.Add(p); }
            Flush();
            var branchPts = Resample(ShrineBranch, 0.5f);
            Theme(Shape("Shrine Path", root, Vector3.zero, M("Trail Shrine", () => PathStrip(branchPts, 0.5f)), S(Mat.Ground)), PathNight, PathDream);

            // Distances along the trail.
            var along = new float[mainPts.Count];
            for (int i = 1; i < mainPts.Count; i++) along[i] = along[i - 1] + Vector3.Distance(mainPts[i - 1], mainPts[i]);
            float AlongAt(float z)
            {
                for (int i = 0; i < mainPts.Count; i++) if (mainPts[i].z >= z) return along[i];
                return along[along.Length - 1];
            }
            float branchAlong = AlongAt(18.2f), branchLen = 0f;
            for (int i = 1; i < ShrineBranch.Length; i++) branchLen += Vector3.Distance(ShrineBranch[i - 1], ShrineBranch[i]);

            // Edge stones every 2.4 m, alternating sides.
            var markers = new List<Renderer>();
            var mAlong = new List<float>();
            var mRoute = new List<int>();
            var stoneMesh = RockMesh(1);
            void Stones(List<Vector3> pts, float[] dist, float startAlong, int route, float half)
            {
                float next = 1f;
                bool left = true;
                for (int i = 1; i < pts.Count; i++)
                {
                    float d = dist != null ? dist[i] : startAlong + i * 0.5f;
                    if (d < next) continue;
                    next = d + 2.4f;
                    Vector3 dir = pts[i] - pts[i - 1]; dir.y = 0;
                    Vector3 side = Vector3.Cross(Vector3.up, dir.normalized) * (left ? -1f : 1f);
                    left = !left;
                    Vector3 p = pts[i] + side * (half + 0.14f);
                    if (RiverE(p.x, p.z) < 1.15f) continue;
                    var st = Shape("Trail Stone", root, OnWoods(p) + Vector3.up * 0.03f, stoneMesh, glow,
                        new Vector3(0, R(0, 360), 0), new Vector3(0.15f, 0.07f, 0.12f) * R(0.85f, 1.2f));
                    var r = st.GetComponent<Renderer>();
                    Mat.Tint(r, new Color(0.4f, 0.55f, 0.75f), new Color(0.4f, 0.55f, 0.75f) * 0.35f);
                    markers.Add(r); mAlong.Add(d); mRoute.Add(route);
                }
            }
            Stones(mainPts, along, 0f, 0, 0.62f);
            Stones(branchPts, null, branchAlong, 1, 0.5f);

            var glowPath = root.gameObject.AddComponent<PathGlow>();
            glowPath.markers = markers.ToArray();
            glowPath.markerAlong = mAlong.ToArray();
            glowPath.markerRoute = mRoute.ToArray();
            glowPath.trailPoints = mainPts.ToArray();
            glowPath.trailAlong = along;
            glowPath.branchAlong = branchAlong;
            glowPath.shrineAlong = branchAlong + branchLen;
            glowPath.treeAlong = AlongAt(TreeLineZ - 1.6f);
            glowPath.riverAlong = AlongAt(nearBank);
            glowPath.clearingAlong = along[along.Length - 1];
        }

        /// <summary>Where small plants (ferns, mushrooms, flowers) may not grow: the paths and the places you stand.</summary>
        static bool SmallBlocked(Vector3 p)
        {
            if (Mathf.Abs(p.x - TrailX(p.z)) < 1.1f) return true;                              // the trail itself
            if (DistanceToPolyline(p, ShrineBranch) < 1f) return true;                         // the side path to the shrine
            if (NearBush(p, -0.5f)) return true;                                               // the inside of a bush stays clear for hiding
            if (p.magnitude < 2.5f) return true;
            if (Vector3.Distance(p, ShrinePos) < 1.9f) return true;
            if (Mathf.Abs(p.x) < 6.5f && Mathf.Abs(p.z - TreeLineZ) < 1.2f) return true;
            if (RiverE(p.x, p.z) < 1.08f) return true;
            if (Vector3.Distance(p, new Vector3(0, 0, ClearingZ)) < 5.5f) return true;          // room to dance
            foreach (var sign in ObjectiveSigns) if (Vector3.Distance(p, sign.pos) < 1f) return true;
            return false;
        }

        static void BuildWoods(GameObject rigPrefab)
        {
            NewScene();
            BeginMeshes(MeshDir + "/Woods Meshes.asset");
            treeParts.Clear();
            bushSpots.Clear();
            treeSpots.Clear();
            extraParts.Clear();
            RenderSettings.skybox = null;
            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat;
            RenderSettings.ambientLight = new Color(0.06f, 0.07f, 0.12f);
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.Exponential;
            RenderSettings.fogDensity = 0.07f;
            RenderSettings.fogColor = new Color(0.02f, 0.025f, 0.05f);

            var world = Node("Whispering Woods", null, Vector3.zero).transform;

            var groundMesh = M("Ground", () => MeshFactory.Terrain(WoodsSize, 240, (x, z) => WoodsHeight(x, z + WoodsOffsetZ), (x, z) => WoodsOcclusion(x, z + WoodsOffsetZ)));
            var ground = Shape("Ground", world, new Vector3(0, 0, WoodsOffsetZ), groundMesh, S(Mat.Ground));
            Theme(ground, GroundColor, DreamGroundColor, Themeable.Role.Ground);
            ground.AddComponent<MeshCollider>().sharedMesh = groundMesh;
            MakeTeleportable(ground);

            // Invisible walls: the play area, and the tree line at the fallen tree. They are a metre thick
            // and reach 22 m up, so you can't push through them or teleport over them in an arc.
            float midZ = (SouthZ + NorthZ) / 2f, lenZ = NorthZ - SouthZ + 2f;
            const float wallY = 10f, wallH = 24f, wallT = 1f;
            Collider("Boundary", world, new Vector3(-WallX - wallT / 2f + 0.3f, wallY, midZ), new Vector3(wallT, wallH, lenZ));
            Collider("Boundary", world, new Vector3(WallX + wallT / 2f - 0.3f, wallY, midZ), new Vector3(wallT, wallH, lenZ));
            Collider("Boundary", world, new Vector3(0, wallY, SouthZ - wallT / 2f + 0.3f), new Vector3(2 * WallX + 2f, wallH, wallT));
            Collider("Boundary", world, new Vector3(0, wallY, NorthZ + wallT / 2f - 0.3f), new Vector3(2 * WallX + 2f, wallH, wallT));
            // The tree line: a thicket either side of the fallen tree, so the tree is the way through.
            float lineW = WallX - 4.6f;
            Collider("Tree Line", world, new Vector3(-(4.6f + lineW / 2f), wallY, TreeLineZ), new Vector3(lineW, wallH, 0.8f));
            Collider("Tree Line", world, new Vector3(4.6f + lineW / 2f, wallY, TreeLineZ), new Vector3(lineW, wallH, 0.8f));

            var moonGo = Node("Moon", null, new Vector3(0, 10, 0), new Vector3(42, -25, 0));
            var moon = moonGo.AddComponent<Light>();
            moon.type = LightType.Directional;
            moon.intensity = 0.12f;
            moon.color = new Color(0.55f, 0.6f, 0.95f);
            moon.shadows = LightShadows.None;

            var fallenTree = BuildFallenTree(world);
            foreach (var sign in ObjectiveSigns) BuildObjectiveSign(world, sign.id, sign.pos, sign.faces);
            // A few moon flowers by the trail near the shrine, where the dream begins, so picking is found early.
            var flowersByTrail = Node("Moon Flowers", world, Vector3.zero).transform;
            MakePickFlower(flowersByTrail, new Vector3(-1.7f, 0, 17.2f), new Color(1f, 0.7f, 0.85f));
            MakePickFlower(flowersByTrail, new Vector3(-1.3f, 0, 18.7f), new Color(0.95f, 0.92f, 1f));
            MakePickFlower(flowersByTrail, new Vector3(1.4f, 0, 15.8f), new Color(0.8f, 0.7f, 1f));
            var shrine = BuildShrine(world);
            BuildTrail(world);
            var lake = BuildLake(world, out var lakeShore);
            BuildClearing(world, out var clearingCentre, out var unicornSpot);
            BuildUnicorn(world, unicornSpot);

            // Thicket along the tree line, either side of the fallen tree.
            foreach (float side in new[] { -1f, 1f })
                for (int i = 0; i < Mathf.CeilToInt((WallX - 6.8f) / 1.6f); i++)
                {
                    var p = new Vector3(side * (6.8f + i * 1.6f + R(-0.3f, 0.3f)), 0, TreeLineZ + R(-0.6f, 0.6f));
                    var t = MakeWoodsTree(world, p, R(4.5f, 6f), true);
                    // Every bush hides you: they all look the same, so they must all work.
                    if (i % 2 == 0) MakeWoodsBush(world, p + new Vector3(0, 0, -1.4f), true);
                }

            foreach (var p in WoodsBushes) MakeWoodsBush(world, p, true);
            foreach (var p in HidingTrees)
            {
                var t = MakeWoodsTree(world, p, R(5f, 6f), true);
                t.name = "Hiding Tree";
                t.AddComponent<HidingSpot>().radius = 1.9f;
            }

            // A thick, mixed forest: broadleaf trees, spruces, young saplings and a few dead trees.
            Vector3 Spot() => new Vector3(R(-WallX + 0.8f, WallX - 0.8f), 0, R(SouthZ + 0.8f, NorthZ - 0.8f));
            for (int placed = 0, tries = 0; tries < 12000 && placed < 300; tries++)
            {
                var p = Spot();
                if (WoodsBlocked(p)) continue;
                float kind = R(0f, 1f);
                if (kind < 0.62f) MakeWoodsTree(world, p, R(3.5f, 6.5f), true);
                else if (kind < 0.86f) MakeConifer(world, p, R(5f, 8.5f), true);
                else if (kind < 0.94f) MakeWoodsTree(world, p, R(1.8f, 2.8f), true).name = "Sapling";
                else MakeDeadTree(world, p, R(3.5f, 5.5f));
                placed++;
            }
            // The forest goes on beyond the walls, just as thick.
            for (int i = 0, tries = 0; i < 280 && tries < 9000; tries++)
            {
                var p = new Vector3(R(-70, 70), 0, R(-40, 105));
                if (WoodsOutside(p.x, p.z) < 1.5f) continue;
                if (RiverE(p.x, p.z) < 1.4f) continue;
                if (R(0f, 1f) < 0.65f) MakeWoodsTree(world, p, R(4f, 7f), false);
                else MakeConifer(world, p, R(6f, 10f), false);
                i++;
            }
            // More bushes to hide in (all bushes hide you, so every one is a hiding place).
            for (int i = 0, tries = 0; i < 26 && tries < 4000; tries++)
            {
                var p = Spot();
                if (WoodsBlocked(p) || NearTree(p)) continue;
                MakeWoodsBush(world, p, true);
                i++;
            }
            var grass = Node("Grass", world, Vector3.zero).transform;
            for (int i = 0, tries = 0; i < 2200 && tries < 20000; tries++)
            {
                var p = new Vector3(R(-WallX, WallX), 0, R(SouthZ, NorthZ));
                if (RiverE(p.x, p.z) < 1.08f || p.magnitude < 2f || Mathf.Abs(p.x - TrailX(p.z)) < 0.85f || DistanceToPolyline(p, ShrineBranch) < 0.75f) continue;
                MakeWoodsTuft(grass, p);
                i++;
            }
            BuildUndergrowth(world);
            BuildWoodsDebris(world);
            BuildLiftables(world);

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
            // No owls among them: Pip is the only owl in the woods.

            // The player, the wand (already in the right hand), the glowflies and Pip.
            // On the ground, not at y = 0: the woods' ground is uneven, and a body that starts inside it falls through.
            PlaceRig(rigPrefab, OnWoods(Vector3.zero) + Vector3.up * 0.03f, 0f);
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
            float nearBank = River.Z - River.HalfWidth - 1.5f, farBank = River.Z + River.HalfWidth + 1.5f;
            flow.routeToLake = new[] { P("Before Tree", 22.3f), P("After Tree", 29f), P("River Bank", nearBank) };
            flow.routeToClearing = new[] { P("River Bank", nearBank), P("River Middle", River.Z), P("Far Bank", farBank), P("Clearing", ClearingZ - 3f) };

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
            treeSpots.Add(pos);
            int v = rng.Next(TreeVariants);
            var parts = TreeParts(v);
            float s = height / parts.height;
            var root = Node("Tree", parent, OnWoods(pos), new Vector3(R(-4, 4), R(0, 360), R(-4, 4)));
            root.transform.localScale = Vector3.one * s;

            var trunk = Shape("Trunk", root.transform, Vector3.zero, M($"Tree Trunk {v}", () => parts.trunk), S(Mat.Bark));
            Theme(trunk, TrunkColor, TrunkColor, Themeable.Role.Trunk);
            // Trees inside the play area are solid (the ones beyond the walls can't be reached).
            if (touchable)
            {
                // The trunk, a little wider than the bark so the view never clips into it...
                var cap = trunk.AddComponent<CapsuleCollider>();
                cap.radius = parts.trunkRadius * 1.15f;
                cap.height = parts.height + 0.6f;
                cap.center = new Vector3(0, parts.height / 2f - 0.3f, 0);
                // ...and the flared roots at its foot.
                var roots = trunk.AddComponent<CapsuleCollider>();
                roots.radius = parts.trunkRadius * 1.8f;
                roots.height = Mathf.Max(1.1f, roots.radius * 2f + 0.3f);
                roots.center = new Vector3(0, 0.1f, 0);
            }

            var canopy = Shape("Canopy", root.transform, Vector3.zero, M($"Tree Canopy {v}", () => parts.canopy), S(Mat.Foliage));
            Theme(canopy, LeafColor, leaves ?? DreamLeafColor, Themeable.Role.Foliage);
            var sway = root.AddComponent<Swayer>();
            sway.trunk = trunk.transform;
            if (touchable) trunk.AddComponent<TouchReactive>().kind = TouchReactive.Surface.Wood;
            return root;
        }

        static void MakeWoodsBush(Transform parent, Vector3 pos, bool hidingSpot)
        {
            bushSpots.Add(pos);
            var root = Node(hidingSpot ? "Hiding Bush" : "Bush", parent, OnWoods(pos), new Vector3(0, R(0, 360), 0));
            int v = rng.Next(BushVariants);
            var leaves = Shape("Leaves", root.transform, Vector3.zero, M($"Bush {v}", () => MeshFactory.Bush(200 + v)), S(Mat.Foliage));
            var c = new Color(0.15f, 0.28f, 0.17f);
            Theme(leaves, c, new Color(0.2f, 0.42f, 0.2f), Themeable.Role.Foliage);
            for (int i = 0; i < 3; i++)
            {
                float a = R(0, Mathf.PI * 2);
                var p = new Vector3(Mathf.Cos(a) * 1.05f, 0, Mathf.Sin(a) * 0.85f);
                int tv = rng.Next(TuftVariants);
                var tuft = Shape("Grass", root.transform, p, M($"Grass Tuft {tv}", () => MeshFactory.GrassTuft(300 + tv)), S(Mat.Grass), new Vector3(0, R(0, 360), 0), Vector3.one * R(0.8f, 1.3f));
                Theme(tuft, GrassColor, DreamGrassColor, Themeable.Role.Foliage);
            }
            // Bushes are the one thing you can walk into (to hide), so they have no collider. From inside
            // you see leaves all around you: an inside-out copy of the foliage, a little darker.
            var inside = Shape("Leaves Inside", root.transform, Vector3.zero, M($"Bush Inside {v}", () => InsideOut(MeshFactory.Bush(200 + v), 0.55f)), S(Mat.Foliage));
            Theme(inside, c, new Color(0.2f, 0.42f, 0.2f), Themeable.Role.Foliage);
            // You hide by crouching inside it (or right at its edge).
            if (hidingSpot) root.AddComponent<HidingSpot>().radius = 1.3f;
            OnLayer(root, propsLayer);
            foreach (Transform child in root.transform) if (child.name == "Grass") OnLayer(child.gameObject, detailLayer);
        }

        /// <summary>The same surface facing inwards (normals flipped, winding reversed), darkened by ao.</summary>
        static MeshBuilder InsideOut(MeshBuilder src, float ao)
        {
            var mb = new MeshBuilder();
            for (int i = 0; i < src.Count; i++) mb.Add(src.V[i], -src.N[i], src.AO[i] * ao);
            for (int i = 0; i + 2 < src.T.Count; i += 3) mb.Tri(src.T[i], src.T[i + 2], src.T[i + 1]);
            return mb;
        }

        static readonly Color SpruceColor = new Color(0.1f, 0.22f, 0.16f), DreamSpruceColor = new Color(0.16f, 0.36f, 0.22f);

        /// <summary>A spruce: a straight trunk and drooping tiers of needles, about 6.5 m tall before scaling.</summary>
        static MeshFactory.TreeParts ConiferParts(int v) => M2($"Spruce {v}", () =>
        {
            var r = new System.Random(700 + v);
            float Rn(float a, float b) => a + (float)r.NextDouble() * (b - a);
            const float H = 6.5f;
            var path = new List<Vector3>();
            for (int i = 0; i <= 8; i++) path.Add(new Vector3(0, Mathf.Lerp(-0.2f, H * 0.92f, i / 8f), 0));
            var trunk = MeshFactory.Tube(path, (t, a) => Mathf.Lerp(0.2f, 0.035f, t) * (1f + 0.25f * Smooth(0.08f, 0f, t)), 10,
                p => Mathf.Lerp(0.4f, 1f, Smooth(-0.2f, 2f, p.y)), false, true);
            var canopy = new MeshBuilder();
            int tiers = r.Next(6, 9);
            for (int i = 0; i < tiers; i++)
            {
                float k = i / (float)(tiers - 1);
                float y0 = Mathf.Lerp(1.1f, H - 1.3f, k), rad = Mathf.Lerp(1.75f, 0.42f, k) * Rn(0.9f, 1.1f), h = Mathf.Lerp(1.5f, 1.2f, k);
                var tier = MeshFactory.Lathe(new[]
                {
                    new Vector2(0f, y0 + 0.25f), new Vector2(rad * 0.3f, y0 + 0.12f), new Vector2(rad * 0.92f, y0 - 0.08f),
                    new Vector2(rad, y0 + 0.02f), new Vector2(rad * 0.45f, y0 + h * 0.55f), new Vector2(0f, y0 + h),
                }, 14);
                int start = canopy.Count;
                canopy.Append(tier, Vector3.zero, Quaternion.Euler(0, Rn(0, 360), 0), Vector3.one);
                // Ragged edges: push each vertex in or out a little, and shade the undersides.
                for (int j = start; j < canopy.Count; j++)
                {
                    var p = canopy.V[j];
                    float wob = 1f + 0.16f * Noise.Perlin3(new Vector3(p.x * 2.3f, p.y * 1.7f, p.z * 2.3f), 70 + v);
                    canopy.V[j] = new Vector3(p.x * wob, p.y + (wob - 1f) * 0.25f, p.z * wob);
                    canopy.AO[j] *= Mathf.Lerp(0.35f, 1f, Smooth(0f, H, p.y)) * (p.y < y0 + 0.05f ? 0.65f : 1f);
                }
            }
            canopy.RecalcNormals(false);
            return new MeshFactory.TreeParts { trunk = trunk, canopy = canopy, trunkRadius = 0.2f, height = H };
        });

        static readonly Dictionary<string, MeshFactory.TreeParts> extraParts = new Dictionary<string, MeshFactory.TreeParts>();
        static MeshFactory.TreeParts M2(string key, System.Func<MeshFactory.TreeParts> make)
        {
            if (!extraParts.TryGetValue(key, out var parts)) { parts = make(); extraParts[key] = parts; }
            return parts;
        }

        static GameObject MakeConifer(Transform parent, Vector3 pos, float height, bool solid)
        {
            treeSpots.Add(pos);
            int v = rng.Next(4);
            var parts = ConiferParts(v);
            float s = height / parts.height;
            var root = Node("Spruce", parent, OnWoods(pos), new Vector3(R(-2, 2), R(0, 360), R(-2, 2)));
            root.transform.localScale = Vector3.one * s;
            var trunk = Shape("Trunk", root.transform, Vector3.zero, M($"Spruce Trunk {v}", () => parts.trunk), S(Mat.Bark));
            Theme(trunk, TrunkColor * 0.85f, TrunkColor, Themeable.Role.Trunk);
            var canopy = Shape("Canopy", root.transform, Vector3.zero, M($"Spruce Canopy {v}", () => parts.canopy), S(Mat.Foliage));
            Theme(canopy, SpruceColor, DreamSpruceColor, Themeable.Role.Foliage);
            root.AddComponent<Swayer>().trunk = trunk.transform;
            if (solid)
            {
                // The lowest branches start above head height, so only the trunk (and its foot) is solid.
                var cap = trunk.AddComponent<CapsuleCollider>();
                cap.radius = 0.28f;
                cap.height = parts.height;
                cap.center = new Vector3(0, parts.height / 2f - 0.3f, 0);
                trunk.AddComponent<TouchReactive>().kind = TouchReactive.Surface.Wood;
            }
            return root;
        }

        /// <summary>A bare, dead tree: grey and twisted, with no leaves (the nightmare's favourite).</summary>
        static GameObject MakeDeadTree(Transform parent, Vector3 pos, float height)
        {
            treeSpots.Add(pos);
            int v = rng.Next(4);
            var parts = M2($"Dead Tree {v}", () => MeshFactory.Tree(900 + v, true));
            float s = height / parts.height;
            var root = Node("Dead Tree", parent, OnWoods(pos), new Vector3(R(-5, 5), R(0, 360), R(-5, 5)));
            root.transform.localScale = Vector3.one * s;
            var trunk = Shape("Trunk", root.transform, Vector3.zero, M($"Dead Tree Trunk {v}", () => parts.trunk), S(Mat.Bark));
            Theme(trunk, new Color(0.3f, 0.28f, 0.27f), new Color(0.42f, 0.36f, 0.3f), Themeable.Role.Trunk);
            root.AddComponent<Swayer>().trunk = trunk.transform;
            var cap = trunk.AddComponent<CapsuleCollider>();
            cap.radius = parts.trunkRadius * 1.15f;
            cap.height = parts.height + 0.6f;
            cap.center = new Vector3(0, parts.height / 2f - 0.3f, 0);
            trunk.AddComponent<TouchReactive>().kind = TouchReactive.Surface.Wood;
            return root;
        }

        /// <summary>A fern: a crown of arching, finely cut fronds, about 0.6 m tall.</summary>
        static MeshBuilder Fern(int seed)
        {
            var r = new System.Random(seed);
            float Rn(float a, float b) => a + (float)r.NextDouble() * (b - a);
            var mb = new MeshBuilder();
            int fronds = r.Next(7, 11);
            for (int i = 0; i < fronds; i++)
            {
                float len = Rn(0.5f, 0.85f);
                var frond = MeshFactory.Blade(len, t => 0.2f * Mathf.Pow(Mathf.Max(0f, Mathf.Sin(t * Mathf.PI)), 0.7f) * (0.55f + 0.45f * Mathf.Abs(Mathf.Sin(t * 26f))) * (1f - 0.35f * t),
                    10, Rn(1.1f, 1.7f), 0.25f, 0.35f);
                float a = i * 360f / fronds + Rn(-15f, 15f);
                mb.Append(frond, Vector3.zero, Quaternion.Euler(0, a, 0) * Quaternion.Euler(Rn(15f, 40f), 0, 0), Vector3.one);
            }
            return mb;
        }

        /// <summary>Ferns, toadstools (they glow faintly in the nightmare), wild flowers, stumps and fallen branches.</summary>
        static void BuildUndergrowth(Transform world)
        {
            var under = Node("Undergrowth", world, Vector3.zero).transform;
            Vector3 Spot() => new Vector3(R(-WallX + 0.5f, WallX - 0.5f), 0, R(SouthZ + 0.5f, NorthZ - 0.5f));

            for (int i = 0, tries = 0; i < 320 && tries < 8000; tries++)
            {
                var p = Spot();
                if (SmallBlocked(p)) continue;
                int v = rng.Next(5);
                var fern = Shape("Fern", under, OnWoods(p), M($"Fern {v}", () => Fern(800 + v)), S(Mat.Foliage), new Vector3(0, R(0, 360), 0), Vector3.one * R(0.75f, 1.4f));
                Theme(fern, new Color(0.14f, 0.26f, 0.15f), new Color(0.26f, 0.5f, 0.22f), Themeable.Role.Foliage);
                fern.AddComponent<Swayer>().degrees = 6f;
                OnLayer(fern, detailLayer);
                i++;
            }

            var stemMesh = M("Toadstool Stem", () => MeshFactory.Lathe(new[] { new Vector2(0, 0), new Vector2(0.014f, 0), new Vector2(0.011f, 0.05f), new Vector2(0.009f, 0.075f), new Vector2(0, 0.075f) }, 10));
            var capMesh = M("Toadstool Cap", () => MeshFactory.Lathe(new[] { new Vector2(0, 0.068f), new Vector2(0.038f, 0.066f), new Vector2(0.044f, 0.074f), new Vector2(0.034f, 0.094f), new Vector2(0, 0.104f) }, 16));
            Color[] capNight = { new Color(0.35f, 0.6f, 0.75f), new Color(0.55f, 0.45f, 0.8f), new Color(0.45f, 0.7f, 0.55f) };
            Color[] capDream = { new Color(0.85f, 0.2f, 0.15f), new Color(0.7f, 0.5f, 0.3f), new Color(0.9f, 0.75f, 0.45f) };
            for (int i = 0, tries = 0; i < 70 && tries < 4000; tries++)
            {
                var p = Spot();
                if (SmallBlocked(p)) continue;
                var cluster = Node("Toadstools", under, OnWoods(p), new Vector3(0, R(0, 360), 0)).transform;
                int kind = rng.Next(capNight.Length), count = rng.Next(2, 6);
                for (int k = 0; k < count; k++)
                {
                    var off = new Vector3(R(-0.18f, 0.18f), 0, R(-0.18f, 0.18f));
                    float sc = R(0.6f, 1.5f);
                    Theme(Shape("Stem", cluster, off, stemMesh, S(Mat.Plaster), new Vector3(R(-8, 8), 0, R(-8, 8)), Vector3.one * sc), new Color(0.75f, 0.72f, 0.65f), new Color(0.92f, 0.9f, 0.82f));
                    // Glowing caps in the nightmare (a little light in the dark), ordinary toadstools in the dream.
                    Theme(Shape("Cap", cluster, off, capMesh, glow, new Vector3(R(-8, 8), 0, R(-8, 8)), Vector3.one * sc), capNight[kind], capDream[kind], Themeable.Role.Static, 0.45f, 0f);
                }
                // A small collider so the wand can find it; low enough to step over.
                var cc = cluster.gameObject.AddComponent<SphereCollider>();
                cc.center = new Vector3(0, 0.06f, 0);
                cc.radius = 0.2f;
                Liftable(cluster.gameObject, 0.3f);
                OnLayer(cluster.gameObject, detailLayer);
                i++;
            }

            for (int i = 0, tries = 0; i < 140 && tries < 6000; tries++)
            {
                var p = Spot();
                if (SmallBlocked(p)) continue;
                MakeWoodsFlower(under, p);
                i++;
            }
            // Patches of flowers, one colour each, like little meadows among the trees.
            for (int k = 0, tries = 0; k < 18 && tries < 3000; tries++)
            {
                var centre = Spot();
                if (SmallBlocked(centre)) continue;
                Color patch = Color.HSVToRGB(R(0.5f, 1f) % 1f, 0.4f, 0.9f);
                int count = rng.Next(5, 9);
                for (int j = 0; j < count; j++)
                {
                    var p = centre + new Vector3(R(-1.1f, 1.1f), 0, R(-1.1f, 1.1f));
                    if (!SmallBlocked(p)) MakeWoodsFlower(under, p, patch);
                }
                k++;
            }
            // Flowers along both edges of the trail, so the way is lined with them.
            for (float z = SouthZ + 2f; z < NorthZ - 2f; z += R(1.6f, 3f))
                foreach (float side in new[] { -1f, 1f })
                {
                    if (R(0f, 1f) > 0.55f) continue;
                    var p = new Vector3(TrailX(z) + side * R(1.2f, 1.9f), 0, z);
                    if (!SmallBlocked(p)) MakeWoodsFlower(under, p);
                }

            var stump = M("Forest Stump", () =>
            {
                var path = new List<Vector3> { new Vector3(0, -0.15f, 0), new Vector3(0, 0.15f, 0), new Vector3(0.01f, 0.4f, 0) };
                return MeshFactory.Tube(path, (t, a) => 0.3f * (1f + Smooth(0.5f, 0f, t) * 0.45f * Mathf.Pow(Mathf.Abs(Mathf.Sin(a * 2.5f)), 3f)), 14,
                    q => Mathf.Lerp(0.4f, 1f, Smooth(-0.15f, 0.4f, q.y)), false, true);
            });
            var branch = M("Fallen Branch", () =>
            {
                var path = new List<Vector3>();
                for (int k = 0; k <= 6; k++) path.Add(new Vector3(-1.1f + k * 0.37f, Noise.Perlin3(new Vector3(k * 0.4f, 3, 0), 12) * 0.05f, Noise.Perlin3(new Vector3(k * 0.4f, 5, 0), 12) * 0.12f));
                return MeshFactory.Tube(path, (t, a) => Mathf.Lerp(0.13f, 0.07f, t), 9, q => 0.7f, true, true);
            });
            for (int i = 0, tries = 0; i < 26 && tries < 3000; tries++)
            {
                var p = Spot();
                if (WoodsBlocked(p)) continue;
                bool isStump = R(0f, 1f) < 0.5f;
                var go = Shape(isStump ? "Stump" : "Fallen Branch", under, OnWoods(p) + Vector3.up * (isStump ? 0f : 0.08f), isStump ? stump : branch, S(Mat.Bark),
                    new Vector3(0, R(0, 360), 0), Vector3.one * R(0.8f, 1.3f));
                Theme(go, TrunkColor * 0.95f, TrunkColor, Themeable.Role.Trunk);
                BoxCol(go);   // low: you can step over them
                go.AddComponent<TouchReactive>().kind = TouchReactive.Surface.Wood;
                Liftable(go, isStump ? 0.8f : 0.6f);
                OnLayer(go, propsLayer);
                i++;
            }
        }

        /// <summary>Makes something liftable with Levitara; size 0 (tiny) to 1.5 (a boulder) sets how high and how fast it spins.</summary>
        static Levitatable Liftable(GameObject go, float size)
        {
            var lev = go.GetComponent<Levitatable>();
            if (lev == null) lev = go.AddComponent<Levitatable>();
            float k = Mathf.InverseLerp(0.2f, 1.5f, size);
            lev.height = Mathf.Lerp(1.9f, 0.9f, k);
            lev.spin = Mathf.Lerp(90f, 12f, k);
            lev.hoverSeconds = Mathf.Lerp(5f, 7f, k);
            return lev;
        }

        /// <summary>More things to lift in the dream: mossy logs in the undergrowth and big boulders beside the trail.</summary>
        static void BuildLiftables(Transform world)
        {
            var root = Node("Liftables", world, Vector3.zero).transform;
            var logMesh = M("Mossy Log", () =>
            {
                var path = new List<Vector3>();
                for (int k = 0; k <= 6; k++) path.Add(new Vector3(-1.1f + k * 0.37f, Noise.Perlin3(new Vector3(k * 0.4f, 7, 0), 21) * 0.05f, Noise.Perlin3(new Vector3(k * 0.4f, 9, 0), 21) * 0.08f));
                return MeshFactory.Tube(path, (t, a) => Mathf.Lerp(0.23f, 0.18f, t) * (1f + 0.06f * Mathf.Sin(a * 5f + t * 9f)), 12, q => Mathf.Lerp(0.5f, 1f, Smooth(-0.2f, 0.2f, q.y)), true, true);
            });
            var mossMesh = M("Log Moss", () => MeshFactory.Blob(77, 0.3f, 2, 0.6f, 0.2f, 2.4f));
            for (int i = 0, tries = 0; i < 14 && tries < 3000; tries++)
            {
                var p = new Vector3(R(-WallX + 2, WallX - 2), 0, R(SouthZ + 2, NorthZ - 2));
                if (WoodsBlocked(p)) continue;
                var log = Node("Mossy Log", root, OnWoods(p) + Vector3.up * 0.16f, new Vector3(0, R(0, 360), 0));
                Theme(Shape("Bark", log.transform, Vector3.zero, logMesh, S(Mat.Bark)), TrunkColor * 0.9f, TrunkColor);
                Theme(Shape("Moss", log.transform, new Vector3(R(-0.4f, 0.4f), 0.17f, 0), mossMesh, S(Mat.Foliage), null, new Vector3(0.6f, 0.12f, 0.3f)),
                    new Color(0.2f, 0.32f, 0.17f), new Color(0.32f, 0.5f, 0.22f), Themeable.Role.Foliage);
                var cap = log.AddComponent<CapsuleCollider>();
                cap.direction = 0; cap.radius = 0.22f; cap.height = 2.4f;
                log.AddComponent<TouchReactive>().kind = TouchReactive.Surface.Wood;
                Liftable(log, 0.9f);
                OnLayer(log, propsLayer);
                i++;
            }
            // Boulders a few steps off the trail, where you'll see them from the path.
            for (int i = 0, tries = 0; i < 9 && tries < 3000; tries++)
            {
                float z = R(2f, ClearingZ - 8f);
                float side = R(0f, 1f) < 0.5f ? -1f : 1f;
                var p = new Vector3(TrailX(z) + side * R(3f, 5f), 0, z);
                if (RiverE(p.x, p.z) < 1.5f || Vector3.Distance(p, ShrinePos) < 3f || Mathf.Abs(p.z - TreeLineZ) < 2f) continue;
                bool clear = true;
                foreach (var t in HidingTrees) if (Vector3.Distance(p, t) < 2.2f) clear = false;
                if (NearBush(p, 0.6f)) clear = false;   // a boulder is big: keep it well clear of bushes
                foreach (var sign in ObjectiveSigns) if (Vector3.Distance(p, sign.pos) < 2f) clear = false;
                if (!clear) continue;
                float sz = R(1.1f, 1.5f);
                var rock = Shape("Boulder", root, OnWoods(p) + Vector3.up * sz * 0.15f, RockMesh(rng.Next(RockVariants)), S(Mat.Stone),
                    new Vector3(R(-8, 8), R(0, 360), R(-8, 8)), new Vector3(sz * R(1f, 1.3f), sz * R(0.7f, 0.9f), sz));
                Theme(rock, StoneColor * 0.95f, StoneColor);
                var hull = rock.AddComponent<MeshCollider>();
                hull.sharedMesh = rock.GetComponent<MeshFilter>().sharedMesh;
                hull.convex = true;
                rock.AddComponent<TouchReactive>().kind = TouchReactive.Surface.Stone;
                Liftable(rock, sz);
                i++;
            }
        }

        static void MakeWoodsTuft(Transform parent, Vector3 pos)
        {
            int v = rng.Next(TuftVariants);
            var tuft = Shape("Grass", parent, OnWoods(pos), M($"Grass Tuft {v}", () => MeshFactory.GrassTuft(300 + v)), S(Mat.Grass), new Vector3(0, R(0, 360), 0), Vector3.one * R(0.8f, 1.35f));
            Theme(tuft, GrassColor, DreamGrassColor, Themeable.Role.Foliage);
            OnLayer(tuft, detailLayer);
        }

        static void MakeWoodsFlower(Transform parent, Vector3 pos, Color? petalColor = null)
        {
            var root = Node("Flower", parent, OnWoods(pos), new Vector3(0, R(0, 360), 0));
            int v = rng.Next(FlowerVariants);
            Theme(Shape("Stem", root.transform, Vector3.zero, M($"Flower Stem {v}", () => MeshFactory.FlowerStem(400 + v)), S(Mat.Grass)), GrassColor, GrassColor);
            Color petal = petalColor ?? Color.HSVToRGB(R(0.5f, 1f) % 1f, 0.4f, 0.9f);
            var blossom = Shape("Blossom", root.transform, new Vector3(0, 0.3f, 0), M($"Blossom {v}", () => MeshFactory.Blossom(500 + v, 5 + v % 3)), glow);
            Theme(blossom, petal, petal, Themeable.Role.Flower, 0.25f, 0.25f);
            root.AddComponent<Swayer>().degrees = 15f;
            root.AddComponent<FlowerOpen>().blossom = blossom.transform;
            OnLayer(root, detailLayer);
            // Every flower can be picked in the dream. The stem and blossom stay on the detail layer (drawn
            // only nearby), but the grab collider sits on Default: the hands only grab on that layer.
            root.layer = 0;
            MakePickable(root, blossom.transform, false);
        }

        /// <summary>
        /// A moon flower that only the dream self can pick (PickFlower): a closed bud in the nightmare, open
        /// in the dream, taken with the grip button and dropped when let go. A little taller than the wild
        /// flowers, so it's easy to reach.
        /// </summary>
        static PickFlower MakePickFlower(Transform parent, Vector3 pos, Color petal)
        {
            var root = Node("Moon Flower", parent, OnWoods(pos), new Vector3(0, R(0, 360), 0));
            root.transform.localScale = Vector3.one * 1.4f;
            int v = rng.Next(FlowerVariants);
            Theme(Shape("Stem", root.transform, Vector3.zero, M($"Flower Stem {v}", () => MeshFactory.FlowerStem(400 + v)), S(Mat.Grass)), GrassColor, GrassColor);
            var blossom = Shape("Blossom", root.transform, new Vector3(0, 0.3f, 0), M($"Blossom {v}", () => MeshFactory.Blossom(500 + v, 5 + v % 3)), glow);
            Theme(blossom, petal * 0.6f, petal, Themeable.Role.Flower, 0.2f, 0.55f);
            return MakePickable(root, blossom.transform, true);
        }

        /// <summary>
        /// Makes a flower pickable in the dream (PickFlower, picked by FlowerPicker with either hand): a
        /// stem collider to land on, and a planted, kinematic body that falls once it is let go.
        /// </summary>
        static PickFlower MakePickable(GameObject root, Transform blossom, bool controlsBlossom)
        {
            var col = root.AddComponent<CapsuleCollider>();
            col.direction = 1;
            col.radius = 0.04f;
            col.height = 0.36f;
            col.center = new Vector3(0, 0.18f, 0);
            var rb = root.AddComponent<Rigidbody>();
            rb.isKinematic = true;   // planted, until it is picked and let go
            rb.useGravity = true;
            rb.mass = 0.05f;
            rb.interpolation = RigidbodyInterpolation.Interpolate;
            rb.collisionDetectionMode = CollisionDetectionMode.ContinuousSpeculative;
            var pick = root.AddComponent<PickFlower>();
            pick.blossom = blossom;
            pick.controlsBlossom = controlsBlossom;
            return pick;
        }

        /// <summary>Rocks and stumps; the bigger rocks can be levitated in the dream and touched in both.</summary>
        static void BuildWoodsDebris(Transform world)
        {
            var debris = Node("Rocks", world, Vector3.zero).transform;
            for (int i = 0, tries = 0; i < 40 && tries < 3000; tries++)
            {
                var p = new Vector3(R(-WallX + 1, WallX - 1), 0, R(SouthZ + 1, NorthZ - 1));
                if (WoodsBlocked(p)) continue;
                float s = R(0.35f, 1.1f);
                var rock = Shape("Rock", debris, OnWoods(p) + Vector3.up * s * 0.12f, RockMesh(rng.Next(RockVariants)), S(Mat.Stone),
                    new Vector3(R(-10, 10), R(0, 360), R(-10, 10)), new Vector3(s * R(0.9f, 1.4f), s * R(0.5f, 0.8f), s));
                Theme(rock, StoneColor, StoneColor);
                // A collider that follows the rock's real shape (small ones can be stepped over).
                var hull = rock.AddComponent<MeshCollider>();
                hull.sharedMesh = rock.GetComponent<MeshFilter>().sharedMesh;
                hull.convex = true;
                if (s > 0.5f) rock.AddComponent<TouchReactive>().kind = TouchReactive.Surface.Stone;
                // Every rock can be lifted in the dream: pebbles fly high and spin, big ones rise slowly.
                Liftable(rock, s);
                OnLayer(rock, s > 0.5f ? propsLayer : detailLayer);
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
            // Low enough to jump over (A button): the top of the collider is about 0.85 m above the ground.
            var cap = root.AddComponent<CapsuleCollider>();
            cap.direction = 0;
            cap.radius = 0.5f;
            cap.height = 12.5f;
            cap.center = new Vector3(-0.3f, -0.1f, 0);
            root.AddComponent<TouchReactive>().kind = TouchReactive.Surface.Wood;
            var lev = root.AddComponent<Levitatable>();
            lev.moveAside = true;
            lev.asideOffset = new Vector3(6.8f, 0f, 6f);
            lev.asideYaw = -75f;
            return root.transform;
        }

        /// <summary>
        /// A wooden sign standing in the ground that shows a grand objective. Its text is written at
        /// runtime by WoodsFlow (ObjectiveSign); the text faces local -Z, turned toward <paramref name="faces"/>.
        /// </summary>
        static GameObject BuildObjectiveSign(Transform world, string id, Vector3 pos, Vector3 faces)
        {
            Vector3 dir = faces - pos; dir.y = 0;
            float yaw = Mathf.Atan2(-dir.x, -dir.z) * Mathf.Rad2Deg;
            var root = Node(id + " Sign", world, OnWoods(pos), new Vector3(0, yaw, 0));
            var t = root.transform;
            var wood = new Color(0.42f, 0.3f, 0.2f);
            foreach (float x in new[] { -0.58f, 0.58f })
                Theme(Shape("Post", t, new Vector3(x, 0.85f, 0.03f), RoundBox(new Vector3(0.08f, 1.7f, 0.08f), 0.015f), S(Mat.Wood)), wood * 0.8f, wood * 0.8f);
            // Dark wood in the nightmare (pale letters); pale, weathered wood in the dream (dark letters), so it reads in both.
            Theme(Shape("Board", t, new Vector3(0, 1.2f, 0), RoundBox(new Vector3(1.32f, 0.96f, 0.04f), 0.02f), S(Mat.Planks)), wood, new Color(0.8f, 0.7f, 0.55f));
            Theme(Shape("Cap", t, new Vector3(0, 1.71f, 0.0f), RoundBox(new Vector3(1.42f, 0.06f, 0.12f), 0.02f), S(Mat.Wood)), wood * 0.7f, wood * 0.7f);
            // Carved-style lettering in the game's text style (TextStyle), written by WoodsFlow.
            var text = TextStyle.Create("Sign Text", t, new Vector3(0, 1.2f, -0.025f), 0.052f, 1.18f, TMPro.TextAlignmentOptions.Center, TextStyle.SignInk);
            text.rectTransform.sizeDelta = new Vector2(1.18f, 0.88f);
            text.enableAutoSizing = true;
            text.fontSizeMin = 0.3f;
            text.fontSizeMax = 0.52f;
            var light = PointLight("Sign Light", t, new Vector3(0, 1.75f, -0.6f), new Color(1f, 0.8f, 0.55f), 0.6f, 2.8f);
            var col = root.AddComponent<BoxCollider>();
            col.center = new Vector3(0, 0.87f, 0.02f);
            col.size = new Vector3(1.36f, 1.74f, 0.14f);
            var sign = root.AddComponent<ObjectiveSign>();
            sign.id = id;
            sign.text = text;
            sign.signLight = light;
            return root;
        }

        /// <summary>
        /// The Shrine of Courage: a stepped stone base, a weathered stele with a moonstone disc framed in
        /// gold, three rune sockets on the disc, carved rune lines between them, and two lantern pillars.
        /// Front = local -Z (it faces the trail).
        /// </summary>
        static Transform BuildShrine(Transform world)
        {
            var root = Node("Shrine of Courage", world, OnWoods(ShrinePos), new Vector3(0, 90, 0));
            var t = root.transform;
            Material stoneM = S(Mat.CarvedStone), masonry = S(Mat.Masonry), metal = S(Mat.Metal), moss = S(Mat.Foliage);
            var pale = new Color(0.66f, 0.67f, 0.72f);
            var steps = new Color(0.52f, 0.5f, 0.48f);
            var moonstone = new Color(0.8f, 0.85f, 0.95f);
            var gold = new Color(0.95f, 0.76f, 0.38f);
            var mossC = new Color(0.32f, 0.46f, 0.24f);

            // Stepped base
            Theme(Shape("Base Step", t, new Vector3(0, 0.08f, 0), RoundBox(new Vector3(2.1f, 0.16f, 1.75f), 0.04f, 0.7f), masonry), steps, steps);
            Theme(Shape("Upper Step", t, new Vector3(0, 0.23f, 0.08f), RoundBox(new Vector3(1.6f, 0.14f, 1.25f), 0.035f, 0.8f), masonry), steps * 1.1f, steps * 1.1f);

            // The stele with a rounded cap
            Theme(Shape("Stele", t, new Vector3(0, 1.05f, 0.2f), M("Shrine Stele", () => MeshFactory.StandingStone(new Vector3(1.15f, 1.5f, 0.42f), 43, 0.9f)), stoneM), pale, pale);
            Theme(Shape("Stele Cap", t, new Vector3(0, 1.84f, 0.2f), M("Shrine Cap", () => MeshFactory.Lathe(new[]
            {
                new Vector2(0, -0.06f), new Vector2(0.5f, -0.06f), new Vector2(0.5f, -0.06f), new Vector2(0.5f, 0.0f), new Vector2(0.42f, 0.08f), new Vector2(0.22f, 0.13f), new Vector2(0, 0.15f),
            }, 32, 0.8f, 1f)), stoneM, null, new Vector3(1.18f, 1f, 0.5f)), pale * 0.95f, pale * 0.95f);

            // Moonstone disc on the front, framed in gold
            var disc = M("Shrine Disc", () =>
            {
                var mb = new MeshBuilder();
                mb.Append(MeshFactory.Lathe(new[]
                {
                    new Vector2(0, -0.035f), new Vector2(0.42f, -0.035f), new Vector2(0.42f, -0.035f), new Vector2(0.43f, 0.015f), new Vector2(0.4f, 0.035f), new Vector2(0, 0.03f),
                }, 48), Vector3.zero, Quaternion.Euler(-90, 0, 0), Vector3.one);
                return mb;
            });
            Vector3 dc = new Vector3(0, 1.18f, -0.03f);
            Theme(Shape("Moon Disc", t, dc, disc, stoneM), moonstone, moonstone);
            Theme(Shape("Disc Frame", t, dc + new Vector3(0, 0, -0.03f), M("Shrine Frame", () => MeshFactory.Torus(0.43f, 0.024f, 48, 8)), metal, new Vector3(90, 0, 0)), gold, gold);

            // Three rune sockets in a triangle, with carved lines between them that glow when the shrine wakes.
            var hollows = new Renderer[3];
            Vector3[] hp = { dc + new Vector3(0f, 0.2f, -0.05f), dc + new Vector3(-0.19f, -0.12f, -0.05f), dc + new Vector3(0.19f, -0.12f, -0.05f) };
            var lines = new List<Renderer>();
            for (int i = 0; i < 3; i++)
            {
                Theme(Shape("Socket Rim", t, hp[i] + new Vector3(0, 0, 0.005f), M("Socket Rim", () => MeshFactory.Torus(0.07f, 0.016f, 24, 6)), metal, new Vector3(90, 0, 0)), gold, gold);
                hollows[i] = Raw(PrimitiveType.Sphere, "Hollow " + (i + 1), t, hp[i], new Vector3(0.11f, 0.11f, 0.06f), glow).GetComponent<Renderer>();
                Vector3 a = hp[i], b = hp[(i + 1) % 3];
                Vector3 mid = Vector3.Lerp(a, b, 0.5f) + new Vector3(0, 0, 0.012f);
                float len = Vector3.Distance(a, b) - 0.16f;
                float ang = Mathf.Atan2(b.y - a.y, b.x - a.x) * Mathf.Rad2Deg;
                lines.Add(Raw(PrimitiveType.Cube, "Rune Line", t, mid, new Vector3(len, 0.012f, 0.006f), glow, false, new Vector3(0, 0, ang)).GetComponent<Renderer>());
            }
            lines.Add(Raw(PrimitiveType.Sphere, "Rune Centre", t, dc + new Vector3(0, 0.02f, -0.045f), new Vector3(0.05f, 0.05f, 0.02f), glow).GetComponent<Renderer>());

            // Lantern pillars
            var lanterns = new List<Renderer>();
            foreach (float x in new[] { -1f, 1f })
            {
                Theme(Shape("Pillar", t, new Vector3(x * 0.98f, 1.2f, 0.1f), M($"Shrine Pillar {x}", () => MeshFactory.StandingStone(new Vector3(0.24f, 1.8f, 0.24f), x > 0 ? 44 : 45, 0.85f)), stoneM), pale * 0.92f, pale * 0.92f);
                Theme(Shape("Pillar Cap", t, new Vector3(x * 0.98f, 2.13f, 0.1f), RoundBox(new Vector3(0.32f, 0.07f, 0.32f), 0.02f), stoneM), pale, pale);
                Vector3 lp = new Vector3(x * 0.98f, 2.28f, 0.1f);
                lanterns.Add(Raw(PrimitiveType.Sphere, "Lantern Flame", t, lp, Vector3.one * 0.1f, glow).GetComponent<Renderer>());
                var ring = M("Lantern Ring", () => MeshFactory.Torus(0.075f, 0.008f, 20, 5));
                Theme(Shape("Lantern Cage", t, lp, ring, metal, new Vector3(90, 0, 0)), gold * 0.8f, gold * 0.8f);
                Theme(Shape("Lantern Cage", t, lp, ring, metal, new Vector3(90, 90, 0)), gold * 0.8f, gold * 0.8f);
                Theme(Shape("Lantern Top", t, lp + Vector3.up * 0.09f, M("Lantern Top", () => MeshFactory.Lathe(new[] { new Vector2(0, -0.01f), new Vector2(0.06f, -0.01f), new Vector2(0, 0.06f) }, 12)), metal), gold * 0.8f, gold * 0.8f);
            }

            // Moss on the steps and the cap, and flowers around the base
            var mossMesh = M("Moss Patch", () => MeshFactory.Blob(61, 0.25f, 2, 0.6f, 0.2f, 2.4f));
            Vector3[] mossAt = { new Vector3(-0.85f, 0.17f, -0.6f), new Vector3(0.9f, 0.17f, 0.55f), new Vector3(-0.6f, 0.31f, 0.55f), new Vector3(0.25f, 1.95f, 0.2f), new Vector3(0.7f, 0.3f, -0.45f) };
            foreach (var mp in mossAt)
                Theme(Shape("Moss", t, mp, mossMesh, moss, new Vector3(0, R(0, 360), 0), new Vector3(R(0.3f, 0.5f), 0.07f, R(0.25f, 0.4f))), mossC, mossC, Themeable.Role.Foliage);
            for (int i = 0; i < 7; i++)
            {
                float a = R(0, Mathf.PI * 2f), r = R(1.25f, 1.6f);
                MakeWoodsFlower(world, ShrinePos + new Vector3(Mathf.Cos(a) * r, 0, Mathf.Sin(a) * r));
            }

            var box = root.AddComponent<BoxCollider>();
            box.center = new Vector3(0, 1.1f, 0.12f);
            box.size = new Vector3(2.1f, 2.2f, 0.9f);
            var shrine = root.AddComponent<Shrine>();
            shrine.hollows = hollows;
            shrine.runeLines = lines.ToArray();
            shrine.lanterns = lanterns.ToArray();
            shrine.touchPoint = Node("Touch Point", t, dc + new Vector3(0, 0, -0.18f)).transform;
            shrine.shrineLight = PointLight("Shrine Light", t, new Vector3(0, 1.4f, -0.9f), new Color(0.7f, 0.85f, 1f), 0.4f, 7f);
            return t;
        }

        /// <summary>
        /// The frozen river (FrozenLake): it winds across the woods from wall to wall and on down a valley
        /// in the hills. Dark stepping stones sit under the ice where it crosses the trail.
        /// </summary>
        static FrozenLake BuildLake(Transform world, out Transform shore)
        {
            var root = Node("Frozen River", world, new Vector3(0, 0, River.Z));
            var t = root.transform;
            Vector3 L(Vector3 w) => w - new Vector3(0, 0, River.Z);   // world -> river space

            // A ribbon following the river's middle line, widthScale x the half width on each side.
            MeshBuilder Ribbon(float widthScale, float y)
            {
                var mb = new MeshBuilder();
                const float x0 = -75f, x1 = 75f, step = 1.25f;
                int n = Mathf.CeilToInt((x1 - x0) / step);
                for (int i = 0; i <= n; i++)
                {
                    float x = x0 + i * step;
                    Vector3 c = L(River.Center(x)), across = River.Across(x);
                    float w = River.HalfWidth * widthScale;
                    mb.Add(c - across * w + Vector3.up * y, Vector3.up);
                    mb.Add(c + across * w + Vector3.up * y, Vector3.up);
                }
                for (int i = 0; i < n; i++) { int k = i * 2; mb.Quad(k, k + 2, k + 3, k + 1); }
                return mb;
            }
            var waterC = new Color(0.08f, 0.12f, 0.2f);
            Theme(Shape("Water", t, Vector3.zero, M("River Water", () => Ribbon(1.12f, -0.14f)), S(Mat.Water)), waterC, waterC, Themeable.Role.Water, 0.05f, 0.05f);
            var ice = Shape("Ice", t, Vector3.zero, M("River Ice", () => Ribbon(1.08f, -0.02f)), transparent);

            // Stepping stones across, where the trail meets the river.
            Vector3 cross = L(River.Center(0f)), acrossTrail = River.Across(0f);
            float crossYaw = Mathf.Atan2(acrossTrail.x, acrossTrail.z) * Mathf.Rad2Deg;
            Vector3 lateral = Vector3.Cross(Vector3.up, acrossTrail);   // sideways across the stone path
            const float corridor = 0.8f;                                // half width of the walkable stone path
            const float edge = 1.04f;
            var stones = new List<Transform>();
            // Close together and right up to both banks, so there is no open water to step into: you walk
            // only on the stones. Each stone has a collider of its own shape and can be teleported onto.
            const int stoneCount = 12;
            float span = River.HalfWidth * edge - 0.35f;
            for (int i = 0; i < stoneCount; i++)
            {
                float d = -span + i * (2f * span / (stoneCount - 1));
                var sp = cross + acrossTrail * d + lateral * R(-0.2f, 0.2f) + Vector3.up * -0.2f;
                var st = Shape("Stepping Stone", t, sp, RockMesh(rng.Next(RockVariants)), S(Mat.Stone),
                    new Vector3(0, R(0, 360), 0), new Vector3(0.8f, 0.3f, 0.7f));
                Theme(st, StoneColor * 0.75f, StoneColor * 0.75f);
                var hull = st.AddComponent<MeshCollider>();
                hull.sharedMesh = st.GetComponent<MeshFilter>().sharedMesh;
                hull.convex = true;
                MakeTeleportable(st);
                stones.Add(st.transform);
            }

            // Barriers along both banks (so all the land beside the river can be walked on), open where the
            // stones cross; gates close both ends of the crossing until spring. Tall enough that a jump or
            // a teleport arc can't land you on the ice.
            const float segStep = 0.5f;
            foreach (float side in new[] { -1f, 1f })
                for (float x = -WallX - 1.2f; x < WallX + 1.2f; x += segStep)
                {
                    Vector3 p0 = L(River.Center(x)) + River.Across(x) * side * River.HalfWidth * edge;
                    Vector3 p1 = L(River.Center(x + segStep)) + River.Across(x + segStep) * side * River.HalfWidth * edge;
                    var mid = (p0 + p1) / 2f;
                    if (Mathf.Abs(Vector3.Dot(mid - cross, lateral)) < corridor) continue;   // the opening onto the stones
                    var d = p1 - p0;
                    Collider("River Bank", t, mid + Vector3.up * 5f, new Vector3(0.5f, 14f, d.magnitude + 0.25f), new Vector3(0, Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg, 0));
                }
            // Walls along both sides of the stones, from bank to bank (and a little onto the land), so
            // you can't step off the stones into the water.
            float length = 2f * River.HalfWidth * edge + 1.4f;
            foreach (float side in new[] { -1f, 1f })
                Collider("Stone Path Side", t, cross + lateral * side * corridor + Vector3.up * 5f, new Vector3(0.2f, 14f, length), new Vector3(0, crossYaw, 0));
            var gate = Node("Ice Gates", t, Vector3.zero);
            Collider("Ice Gate South", gate.transform, cross - acrossTrail * River.HalfWidth * edge + Vector3.up * 5f, new Vector3(2.8f, 14f, 0.5f), new Vector3(0, crossYaw, 0));
            Collider("Ice Gate North", gate.transform, cross + acrossTrail * River.HalfWidth * edge + Vector3.up * 5f, new Vector3(2.8f, 14f, 0.5f), new Vector3(0, crossYaw, 0));
            // In the dream, before spring, the ice where the trail crosses carries you (FrozenLake turns it on),
            // between the same side walls as the stones, so the clearing is open in any order.
            var iceCrossing = Node("Ice Crossing", t, Vector3.zero);
            MakeTeleportable(Collider("Ice Floor", iceCrossing.transform, cross + Vector3.up * -0.07f, new Vector3(2f * corridor, 0.1f, 2f * River.HalfWidth * edge + 0.8f), new Vector3(0, crossYaw, 0)));
            var path = Node("Stone Path", t, Vector3.zero);
            // No floor over the water any more: only the stones carry you. This hidden surface sits at the
            // water, well below the stone tops (too low to walk on: the gaps are narrower than your body),
            // so a teleport aimed between the stones finds nothing to land on instead of the river bed.
            Collider("Water Blocker", path.transform, cross + Vector3.up * -0.12f, new Vector3(2f * corridor, 0.04f, 2f * River.HalfWidth * edge), new Vector3(0, crossYaw, 0));

            // Cherry trees along both banks blossom when spring comes; reeds grow at the water's edge.
            var blossom = new List<Themeable>();
            foreach (var (x, side) in new[] { (-4.5f, -1f), (4.8f, -1f), (-9.5f, -1f), (10f, -1f), (-15f, -1f), (-4.6f, 1f), (5f, 1f), (12f, 1f), (-12f, 1f) })
            {
                var p = River.Center(x) + River.Across(x) * side * River.HalfWidth * 1.75f;
                var tree = MakeWoodsTree(world, p, R(4f, 5f), true, BlossomColor);
                tree.name = "Cherry Tree";
                blossom.Add(tree.transform.Find("Canopy").GetComponent<Themeable>());
            }
            var reeds = Node("Reeds", world, Vector3.zero).transform;
            for (int i = 0, tries = 0; i < 140 && tries < 3000; tries++)
            {
                float x = R(-WallX, WallX);
                if (Mathf.Abs(x) < 1.8f) continue;   // keep the crossing clear
                float side = R(0f, 1f) < 0.5f ? -1f : 1f;
                var p = River.Center(x) + River.Across(x) * side * River.HalfWidth * R(1.12f, 1.35f);
                int v = rng.Next(TuftVariants);
                var reed = Shape("Reeds", reeds, OnWoods(p), M($"Grass Tuft {v}", () => MeshFactory.GrassTuft(300 + v)), S(Mat.Grass),
                    new Vector3(0, R(0, 360), 0), new Vector3(R(1.1f, 1.5f), R(2.4f, 3.4f), R(1.1f, 1.5f)));
                Theme(reed, new Color(0.24f, 0.3f, 0.18f), new Color(0.42f, 0.55f, 0.25f), Themeable.Role.Foliage);
                OnLayer(reed, detailLayer);
                i++;
            }

            shore = Node("River Bank", world, OnWoods(River.Center(0f) - acrossTrail * (River.HalfWidth + 1.5f))).transform;
            var lake = root.AddComponent<FrozenLake>();
            lake.ice = ice.GetComponent<Renderer>();
            lake.stones = stones.ToArray();
            lake.gate = gate;
            lake.springPath = path;
            lake.iceCrossing = iceCrossing;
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

            // The music box on the stump: walnut with gold trim and brass feet, the lid open to show a
            // velvet lining and a mirror, a ballerina on a spinning platform, the brass cylinder and comb,
            // and a big butterfly wind-up key on the side. It faces the path the player arrives on.
            const float W = 0.42f, H = 0.2f, D = 0.3f, feetH = 0.02f;
            var boxRoot = Node("Music Box", root.transform, new Vector3(0, 0.55f, 0), Vector3.zero);
            var bt = boxRoot.transform;
            var walnut = new Color(0.42f, 0.23f, 0.12f);
            var brass = new Color(0.95f, 0.75f, 0.36f);
            var velvet = new Color(0.62f, 0.08f, 0.16f);
            var silver = new Color(0.85f, 0.88f, 0.95f);
            var pink = new Color(1f, 0.75f, 0.85f);
            Material wood = S(Mat.Wood), metal = S(Mat.Metal), fabric = S(Mat.Fabric);
            float top = feetH + H;
            Theme(Shape("Box", bt, new Vector3(0, feetH + H / 2f, 0), RoundBox(new Vector3(W, H, D), 0.014f, 0.7f), wood), walnut, walnut);
            foreach (float x in new[] { -1f, 1f })
            foreach (float z in new[] { -1f, 1f })
                Theme(Shape("Foot", bt, new Vector3(x * (W / 2f - 0.035f), feetH * 0.6f, z * (D / 2f - 0.035f)), SphereMesh, metal, null, Vector3.one * 0.032f), brass, brass);
            foreach (float y in new[] { feetH + 0.014f, top - 0.014f })
            {
                Theme(Shape("Trim", bt, new Vector3(0, y, -D / 2f - 0.002f), RoundBox(new Vector3(W + 0.006f, 0.014f, 0.006f), 0.002f), metal), brass, brass);
                Theme(Shape("Trim", bt, new Vector3(0, y, D / 2f + 0.002f), RoundBox(new Vector3(W + 0.006f, 0.014f, 0.006f), 0.002f), metal), brass, brass);
                Theme(Shape("Trim", bt, new Vector3(-W / 2f - 0.002f, y, 0), RoundBox(new Vector3(0.006f, 0.014f, D + 0.006f), 0.002f), metal), brass, brass);
                Theme(Shape("Trim", bt, new Vector3(W / 2f + 0.002f, y, 0), RoundBox(new Vector3(0.006f, 0.014f, D + 0.006f), 0.002f), metal), brass, brass);
            }
            Theme(Shape("Keyhole Plate", bt, new Vector3(0, feetH + H / 2f, -D / 2f - 0.004f), RoundBox(new Vector3(0.07f, 0.07f, 0.006f), 0.012f), metal), brass, brass);
            Theme(Shape("Keyhole", bt, new Vector3(0, feetH + H / 2f, -D / 2f - 0.0075f), RoundBox(new Vector3(0.008f, 0.024f, 0.002f), 0.001f), lit), new Color(0.05f, 0.03f, 0.02f), new Color(0.05f, 0.03f, 0.02f));
            Theme(Shape("Velvet", bt, new Vector3(0, top + 0.002f, 0), RoundBox(new Vector3(W - 0.04f, 0.006f, D - 0.04f), 0.003f), fabric), velvet, velvet);

            // The mechanism: a pinned brass cylinder and a steel comb, at the front of the box.
            var cyl = M("Music Cylinder", () =>
            {
                var mb = new MeshBuilder();
                mb.Append(MeshFactory.Lathe(new[] { new Vector2(0, -0.065f), new Vector2(0.022f, -0.065f), new Vector2(0.022f, -0.065f), new Vector2(0.022f, 0.065f), new Vector2(0.022f, 0.065f), new Vector2(0, 0.065f) }, 18),
                    Vector3.zero, Quaternion.Euler(0, 0, 90), Vector3.one);
                for (int i = 0; i < 40; i++)
                {
                    float x = -0.06f + (i % 10) * 0.0133f, a = (i * 47f) * Mathf.Deg2Rad;
                    mb.Append(MeshFactory.Sphere(1), new Vector3(x, Mathf.Sin(a) * 0.023f, Mathf.Cos(a) * 0.023f), Quaternion.identity, Vector3.one * 0.004f);
                }
                return mb;
            });
            Theme(Shape("Cylinder", bt, new Vector3(-0.07f, top + 0.026f, -0.075f), cyl, metal), brass, brass);
            for (int i = 0; i < 10; i++)
            {
                float len = 0.05f - i * 0.0018f;
                Theme(Shape("Comb Tooth", bt, new Vector3(-0.13f + i * 0.0133f, top + 0.012f, -0.075f + 0.03f + len / 2f), RoundBox(new Vector3(0.008f, 0.003f, len), 0.001f), metal), silver, silver);
            }

            // Where the ballerina used to stand: her turning platform, now with a little brass flower
            // holder and a soft glowing ring. In the dream a picked flower goes here, spins like a
            // ballerina, and the waltz plays (MusicBox).
            var dancer = Node("Dancer", bt, new Vector3(0.08f, top + 0.006f, 0.03f)).transform;
            Theme(Shape("Platform", dancer, Vector3.zero, M("Dancer Platform", () => MeshFactory.Lathe(new[] { new Vector2(0, 0), new Vector2(0.04f, 0), new Vector2(0.04f, 0.008f), new Vector2(0, 0.008f) }, 24)), metal), brass, brass);
            Theme(Shape("Flower Cup", dancer, new Vector3(0, 0.008f, 0), M("Flower Cup", () => MeshFactory.Lathe(new[] { new Vector2(0, 0), new Vector2(0.012f, 0), new Vector2(0.014f, 0.016f), new Vector2(0.01f, 0.018f), new Vector2(0.008f, 0.004f), new Vector2(0, 0.004f) }, 16)), metal), brass, brass);
            var flowerHolder = Node("Flower Holder", dancer, new Vector3(0, 0.008f, 0)).transform;
            var slotGlow = Shape("Holder Glow", dancer, new Vector3(0, 0.01f, 0), M("Holder Glow Ring", () => MeshFactory.Torus(0.03f, 0.004f, 32, 6)), glow);
            slotGlow.GetComponent<Renderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;

            // The lid, hinged at the back: wood outside with a gold inlay, velvet and a mirror inside.
            var lid = Node("Lid Hinge", bt, new Vector3(0, top, D / 2f)).transform;
            Theme(Shape("Lid", lid, new Vector3(0, 0.012f, -D / 2f), RoundBox(new Vector3(W, 0.024f, D), 0.01f), wood), walnut, walnut);
            Theme(Shape("Lid Inlay", lid, new Vector3(0, 0.0255f, -D / 2f), RoundBox(new Vector3(W - 0.08f, 0.004f, D - 0.08f), 0.004f), metal), brass, brass);
            Theme(Shape("Lid Velvet", lid, new Vector3(0, -0.002f, -D / 2f), RoundBox(new Vector3(W - 0.03f, 0.004f, D - 0.03f), 0.002f), fabric), velvet, velvet);
            Theme(Shape("Mirror", lid, new Vector3(0, -0.005f, -D / 2f), RoundBox(new Vector3(W - 0.12f, 0.003f, D - 0.1f), 0.01f), glow), silver, silver, Themeable.Role.Static, 0.45f, 0.45f);

            // The butterfly key on the right side (it turns while the box plays).
            var crank = Node("Crank", bt, new Vector3(W / 2f + 0.005f, feetH + H / 2f, 0), new Vector3(0, 90, 0)).transform;
            Theme(Shape("Key Shaft", crank, new Vector3(0, 0, 0.02f), CylinderMesh, metal, new Vector3(90, 0, 0), new Vector3(0.012f, 0.02f, 0.012f)), brass, brass);
            foreach (float x in new[] { -1f, 1f })
                Theme(Shape("Key Wing", crank, new Vector3(x * 0.022f, 0, 0.045f), M("Key Wing", () => MeshFactory.Torus(0.018f, 0.005f, 18, 6)), metal, new Vector3(90, 0, 0)), brass, brass);

            PointLight("Music Box Glow", bt, new Vector3(0, 0.4f, -0.25f), new Color(1f, 0.8f, 0.55f), 0.6f, 1.8f);
            var music = boxRoot.AddComponent<MusicBox>();
            music.lid = lid;
            music.crank = crank;
            music.dancer = dancer;
            music.flowerHolder = flowerHolder;
            music.slotGlow = slotGlow.GetComponent<Renderer>();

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
            // Moon flowers, out at the edge of the clearing among the trees, spread all around it: not next to
            // the music box, so they have to be looked for (any flower wakes the box, these are just the tallest).
            var pickColors = new[] { new Color(1f, 0.7f, 0.85f), new Color(0.95f, 0.92f, 1f), new Color(0.8f, 0.7f, 1f) };
            for (int i = 0, tries = 0; i < 7 && tries < 400; tries++)
            {
                float a = (i * 360f / 7f + R(-20f, 20f)) * Mathf.Deg2Rad, r = R(10f, 13.5f);
                var p = c + new Vector3(Mathf.Cos(a) * r, 0, Mathf.Sin(a) * r);
                if (SmallBlocked(p)) continue;
                MakePickFlower(root.transform, p, pickColors[i % pickColors.Length]);
                i++;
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
                        // Big golden eyes with black pupils, standing out from the face.
                        Theme(Shape("Eye", root.transform, new Vector3(s * 0.036f, 0.27f, 0.072f), SphereMesh, glow, null, Vector3.one * 0.036f), new Color(1f, 0.75f, 0.2f), new Color(1f, 0.75f, 0.2f), Themeable.Role.Static, 0.9f, 0.9f);
                        Theme(Shape("Pupil", root.transform, new Vector3(s * 0.036f, 0.27f, 0.087f), SphereMesh, lit, null, Vector3.one * 0.019f), new Color(0.02f, 0.02f, 0.02f), new Color(0.02f, 0.02f, 0.02f));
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
            var horn = Shape("Horn", hornNode.transform, Vector3.zero, M("Unicorn Horn", AnimalMeshes.Horn), rainbow, null, new Vector3(0.9f, 0.48f, 0.9f));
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
