using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.PackageManager.UI;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.Locomotion.Teleportation;

namespace NightmareToDream.EditorTools
{
    /// <summary>
    /// Menu: Nightmare to Dream
    ///   1. Import XR rig (Starter Assets)  – imports the XR Interaction Toolkit samples
    ///   2. Build game scenes                – builds Bedroom + Forest with placeholder shapes
    /// Run step 2 again any time to rebuild the scenes (it overwrites them).
    /// </summary>
    public static class NightmareBuilder
    {
        const string Root = "Assets/NightmareToDream";
        const string ScenesDir = Root + "/Scenes";
        const string MatDir = Root + "/Resources/NTDMaterials";
        public const string BedroomPath = ScenesDir + "/Bedroom.unity";
        public const string ForestPath = ScenesDir + "/Forest.unity";

        static Material lit, glow, transparent;
        static Font font;
        static System.Random rng;

        // ------------------------------------------------------------------ menu

        [MenuItem("Nightmare to Dream/1. Import XR rig (Starter Assets)", priority = 1)]
        public static void ImportSamples()
        {
            var samples = Sample.FindByPackage("com.unity.xr.interaction.toolkit", string.Empty).ToList();
            if (samples.Count == 0)
            {
                EditorUtility.DisplayDialog("Nightmare to Dream",
                    "The XR Interaction Toolkit package isn't installed yet. Wait for Unity to finish importing packages, then try again.", "OK");
                return;
            }
            bool starter = false, simulator = false;
            foreach (var s in samples)
            {
                bool isStarter = s.displayName == "Starter Assets";
                bool isSim = !simulator && s.displayName.Contains("Interaction Simulator");
                if (!isStarter && !isSim) continue;
                if (!s.isImported) s.Import(Sample.ImportOptions.OverridePreviousImports | Sample.ImportOptions.HideImportWindow);
                starter |= isStarter;
                simulator |= isSim;
            }
            EditorUtility.DisplayDialog("Nightmare to Dream",
                starter
                    ? "XR rig imported" + (simulator ? " (with the XR Interaction Simulator)." : ".") +
                      "\n\nWait for Unity to finish compiling, then run:\nNightmare to Dream > 2. Build game scenes."
                    : "Couldn't find the 'Starter Assets' sample. Import it from Window > Package Manager > XR Interaction Toolkit > Samples.",
                "OK");
        }

        [MenuItem("Nightmare to Dream/2. Build game scenes", priority = 2)]
        public static void BuildAll()
        {
            var rigPrefab = FindRigPrefab();
            if (rigPrefab == null)
            {
                EditorUtility.DisplayDialog("Nightmare to Dream",
                    "Couldn't find the 'XR Origin (XR Rig)' prefab. Run 'Nightmare to Dream > 1. Import XR rig' first.", "OK");
                return;
            }
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;

            EnsureFolder(ScenesDir);
            EnsureFolder(MatDir);
            CreateMaterials();
            font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");

            BuildBedroom(rigPrefab);
            BuildForest(rigPrefab);

            EditorBuildSettings.scenes = new[]
            {
                new EditorBuildSettingsScene(BedroomPath, true),
                new EditorBuildSettingsScene(ForestPath, true),
            };
            AssetDatabase.SaveAssets();
            EditorSceneManager.OpenScene(BedroomPath);
            EditorUtility.DisplayDialog("Nightmare to Dream",
                "Built the Bedroom and Forest scenes and added them to the build.\n\nPress Play in the Bedroom scene to start.", "OK");
        }

        [MenuItem("Nightmare to Dream/Open Bedroom scene", priority = 20)]
        public static void OpenBedroom() { if (EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) EditorSceneManager.OpenScene(BedroomPath); }

        [MenuItem("Nightmare to Dream/Open Forest scene", priority = 21)]
        public static void OpenForest() { if (EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) EditorSceneManager.OpenScene(ForestPath); }

        // ------------------------------------------------------------------ setup helpers

        static GameObject FindRigPrefab()
        {
            var path = AssetDatabase.FindAssets("XR Origin (XR Rig) t:Prefab")
                .Select(AssetDatabase.GUIDToAssetPath)
                .Where(p => p.Contains("Starter Assets") && Path.GetFileNameWithoutExtension(p) == "XR Origin (XR Rig)")
                .OrderByDescending(p => p)
                .FirstOrDefault();
            return path != null ? AssetDatabase.LoadAssetAtPath<GameObject>(path) : null;
        }

        static void EnsureFolder(string path)
        {
            if (AssetDatabase.IsValidFolder(path)) return;
            var parent = Path.GetDirectoryName(path).Replace('\\', '/');
            EnsureFolder(parent);
            AssetDatabase.CreateFolder(parent, Path.GetFileName(path));
        }

        static Material EnsureMaterial(string name, string shader, System.Action<Material> setup)
        {
            string path = $"{MatDir}/{name}.mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m != null) return m;
            m = new Material(Shader.Find(shader)) { name = name };
            setup?.Invoke(m);
            AssetDatabase.CreateAsset(m, path);
            return m;
        }

        static void CreateMaterials()
        {
            lit = EnsureMaterial(Mat.Lit, "Standard", m =>
            {
                m.enableInstancing = true;
                m.SetFloat("_Glossiness", 0.15f);
            });
            glow = EnsureMaterial(Mat.Glow, "Standard", m =>
            {
                m.EnableKeyword("_EMISSION");
                m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
                m.SetColor("_EmissionColor", Color.white);
                m.SetFloat("_Glossiness", 0.6f);
            });
            transparent = EnsureMaterial(Mat.Transparent, "Sprites/Default", null);
        }

        static void NewScene()
        {
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            rng = new System.Random(2026);
        }

        static float R(float min, float max) => min + (float)rng.NextDouble() * (max - min);

        static GameObject Node(string name, Transform parent, Vector3 localPos, Vector3? euler = null)
        {
            var go = new GameObject(name);
            if (parent != null) go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            if (euler.HasValue) go.transform.localEulerAngles = euler.Value;
            return go;
        }

        /// <summary>Primitive without a Themeable (its script colours it at runtime).</summary>
        static GameObject Raw(PrimitiveType type, string name, Transform parent, Vector3 pos, Vector3 scale, Material mat, bool collider = false, Vector3? euler = null)
        {
            var go = GameObject.CreatePrimitive(type);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pos;
            go.transform.localScale = scale;
            if (euler.HasValue) go.transform.localEulerAngles = euler.Value;
            if (!collider) Object.DestroyImmediate(go.GetComponent<Collider>());
            go.GetComponent<Renderer>().sharedMaterial = mat;
            return go;
        }

        /// <summary>Primitive with a nightmare colour and a dream colour.</summary>
        static GameObject Prim(PrimitiveType type, string name, Transform parent, Vector3 pos, Vector3 scale,
            Color night, Color dream, Themeable.Role role = Themeable.Role.Static, bool collider = true,
            Vector3? euler = null, bool glowing = false, float nightEmission = 0f, float dreamEmission = 0f)
        {
            var go = Raw(type, name, parent, pos, scale, glowing ? glow : lit, collider, euler);
            var t = go.AddComponent<Themeable>();
            t.role = role;
            t.nightmareColor = night;
            t.dreamColor = dream;
            t.nightmareEmission = nightEmission;
            t.dreamEmission = dreamEmission;
            return go;
        }

        static GameObject Solid(PrimitiveType type, string name, Transform parent, Vector3 pos, Vector3 scale, Color color, bool collider = true, Vector3? euler = null)
            => Prim(type, name, parent, pos, scale, color, color, Themeable.Role.Static, collider, euler);

        static TextMesh Text(string name, Transform parent, Vector3 pos, Vector3 euler, string text, float lineHeight, Color color)
        {
            var go = Node(name, parent, pos, euler);
            var tm = go.AddComponent<TextMesh>();
            tm.font = font;
            tm.text = text;
            tm.fontSize = 64;
            tm.characterSize = lineHeight * 10f / 64f;
            tm.anchor = TextAnchor.MiddleCenter;
            tm.alignment = TextAlignment.Center;
            tm.color = color;
            go.GetComponent<MeshRenderer>().sharedMaterial = font.material;
            return tm;
        }

        static Light PointLight(string name, Transform parent, Vector3 pos, Color color, float intensity, float range)
        {
            var l = Node(name, parent, pos).AddComponent<Light>();
            l.type = LightType.Point;
            l.color = color;
            l.intensity = intensity;
            l.range = range;
            l.shadows = LightShadows.None;
            return l;
        }

        static GameObject PlaceRig(GameObject prefab, Vector3 pos, float yaw)
        {
            var rig = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
            rig.transform.SetPositionAndRotation(pos, Quaternion.Euler(0, yaw, 0));
            return rig;
        }

        static void MakeTeleportable(GameObject go)
        {
            var area = go.AddComponent<TeleportationArea>();
            int mask = InteractionLayerMask.GetMask("Teleport");
            if (mask != 0) area.interactionLayers = mask;
        }

        static T Grabbable<T>(GameObject go) where T : Component
        {
            var c = go.GetComponent<T>();
            if (c == null) c = go.AddComponent<T>();
            var grab = go.GetComponent<XRGrabInteractable>();
            if (grab == null) grab = go.AddComponent<XRGrabInteractable>();
            var rb = go.GetComponent<Rigidbody>();
            rb.isKinematic = true;
            rb.useGravity = false;
            grab.throwOnDetach = false;
            return c;
        }

        static void SaveScene(string path)
        {
            EditorSceneManager.MarkSceneDirty(SceneManager.GetActiveScene());
            EditorSceneManager.SaveScene(SceneManager.GetActiveScene(), path);
        }

        // ------------------------------------------------------------------ Bedroom (Act 1 + ending)

        static void BuildBedroom(GameObject rigPrefab)
        {
            NewScene();
            RenderSettings.skybox = null;
            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat;
            RenderSettings.ambientLight = new Color(0.12f, 0.12f, 0.18f);
            RenderSettings.fog = false;

            var room = Node("Bedroom", null, Vector3.zero).transform;
            Color wall = new Color(0.55f, 0.6f, 0.75f), wood = new Color(0.45f, 0.3f, 0.2f);

            var floor = Solid(PrimitiveType.Cube, "Floor", room, new Vector3(0, -0.05f, 0), new Vector3(5.2f, 0.1f, 5.2f), new Color(0.5f, 0.38f, 0.28f));
            MakeTeleportable(floor);
            Solid(PrimitiveType.Cube, "Wall North", room, new Vector3(0, 1.35f, 2.6f), new Vector3(5.2f, 2.7f, 0.2f), wall);
            Solid(PrimitiveType.Cube, "Wall South", room, new Vector3(0, 1.35f, -2.6f), new Vector3(5.2f, 2.7f, 0.2f), wall);
            Solid(PrimitiveType.Cube, "Wall East", room, new Vector3(2.6f, 1.35f, 0), new Vector3(0.2f, 2.7f, 5.2f), wall);
            Solid(PrimitiveType.Cube, "Wall West", room, new Vector3(-2.6f, 1.35f, 0), new Vector3(0.2f, 2.7f, 5.2f), wall);
            Solid(PrimitiveType.Cube, "Ceiling", room, new Vector3(0, 2.75f, 0), new Vector3(5.2f, 0.1f, 5.2f), new Color(0.85f, 0.85f, 0.9f));
            Solid(PrimitiveType.Cube, "Rug", room, new Vector3(0, 0.005f, 0), new Vector3(2f, 0.01f, 1.4f), new Color(0.3f, 0.45f, 0.7f), false);
            Solid(PrimitiveType.Cube, "Door", room, new Vector3(0, 1f, -2.48f), new Vector3(0.9f, 2f, 0.05f), wood);
            var window = Raw(PrimitiveType.Quad, "Window", room, new Vector3(-0.8f, 1.6f, 2.49f), new Vector3(1.2f, 0.9f, 1f), glow);
            Solid(PrimitiveType.Cube, "Window Frame", room, new Vector3(-0.8f, 1.6f, 2.5f), new Vector3(1.3f, 1f, 0.02f), Color.white, false);

            // Bed
            var bed = Solid(PrimitiveType.Cube, "Bed", room, new Vector3(1.7f, 0.2f, 1.3f), new Vector3(1.1f, 0.4f, 2.1f), wood);
            Solid(PrimitiveType.Cube, "Mattress", room, new Vector3(1.7f, 0.47f, 1.3f), new Vector3(1f, 0.15f, 2f), new Color(0.9f, 0.92f, 1f));
            Solid(PrimitiveType.Cube, "Pillow", room, new Vector3(1.7f, 0.6f, 2.05f), new Vector3(0.6f, 0.12f, 0.35f), Color.white);
            Solid(PrimitiveType.Cube, "Blanket", room, new Vector3(1.7f, 0.56f, 0.95f), new Vector3(1.04f, 0.06f, 1.25f), new Color(0.35f, 0.4f, 0.8f));

            // Bedside table, lamp, clock
            Solid(PrimitiveType.Cube, "Bedside Table", room, new Vector3(0.75f, 0.25f, 2.2f), new Vector3(0.5f, 0.5f, 0.45f), wood);
            Solid(PrimitiveType.Cylinder, "Lamp Base", room, new Vector3(0.88f, 0.6f, 2.28f), new Vector3(0.08f, 0.1f, 0.08f), new Color(0.2f, 0.2f, 0.2f), false);
            Prim(PrimitiveType.Cylinder, "Lamp Shade", room, new Vector3(0.88f, 0.78f, 2.28f), new Vector3(0.22f, 0.08f, 0.22f),
                new Color(1f, 0.9f, 0.7f), new Color(1f, 0.9f, 0.7f), Themeable.Role.Static, false, null, true, 0.6f, 0.6f);
            var lamp = PointLight("Lamp Light", room, new Vector3(0.88f, 0.9f, 2.2f), new Color(1f, 0.8f, 0.55f), 1.6f, 6f);
            Solid(PrimitiveType.Cube, "Clock", room, new Vector3(0.65f, 0.56f, 2.12f), new Vector3(0.24f, 0.12f, 0.08f), new Color(0.08f, 0.08f, 0.08f), false);
            var clock = Text("Clock Digits", room, new Vector3(0.65f, 0.56f, 2.075f), Vector3.zero, "23:56", 0.075f, new Color(1f, 0.2f, 0.15f));

            // Desk with the note and the firefly jar (morning only)
            Solid(PrimitiveType.Cube, "Desk", room, new Vector3(-1.7f, 0.375f, 2.1f), new Vector3(1.4f, 0.75f, 0.7f), wood);
            var note = Node("Note", room, new Vector3(-1.5f, 0.79f, 2f), new Vector3(0, -15, 0));
            Solid(PrimitiveType.Cube, "Paper", note.transform, Vector3.zero, new Vector3(0.21f, 0.01f, 0.3f), new Color(1f, 1f, 0.92f));
            Text("Note Text", note.transform, new Vector3(0, 0.006f, 0), new Vector3(90, 0, 0),
                "FIELD TRIP\nTOMORROW!\nMeet at 8:00\nBring water!", 0.035f, new Color(0.1f, 0.1f, 0.3f));
            var noteGrab = Grabbable<XRGrabInteractable>(note);

            var jar = Node("Firefly Jar", room, new Vector3(-2.1f, 0.85f, 2.1f));
            Solid(PrimitiveType.Cylinder, "Jar Lid", jar.transform, new Vector3(0, 0.1f, 0), new Vector3(0.13f, 0.01f, 0.13f), new Color(0.6f, 0.5f, 0.3f), false);
            Raw(PrimitiveType.Cylinder, "Jar Glass", jar.transform, Vector3.zero, new Vector3(0.12f, 0.09f, 0.12f), transparent);
            var jarFly = Raw(PrimitiveType.Sphere, "Firefly", jar.transform, new Vector3(0, 0, 0), Vector3.one * 0.035f, glow);
            var jarFirefly = jarFly.AddComponent<Firefly>();
            jarFirefly.catchable = false;
            jarFirefly.wanderRadius = 0.03f;
            jarFirefly.speed = 0.05f;
            PointLight("Firefly Light", jarFly.transform, Vector3.zero, new Color(1f, 0.9f, 0.4f), 0.5f, 1.5f);

            // Backpack and boots by the door
            Solid(PrimitiveType.Cube, "Backpack", room, new Vector3(-2.15f, 0.22f, -2.2f), new Vector3(0.35f, 0.45f, 0.22f), new Color(0.2f, 0.45f, 0.3f));
            Solid(PrimitiveType.Cube, "Boot L", room, new Vector3(-1.6f, 0.07f, -2.3f), new Vector3(0.11f, 0.14f, 0.28f), new Color(0.3f, 0.2f, 0.12f));
            Solid(PrimitiveType.Cube, "Boot R", room, new Vector3(-1.45f, 0.07f, -2.3f), new Vector3(0.11f, 0.14f, 0.28f), new Color(0.3f, 0.2f, 0.12f));

            var sunGo = Node("Morning Sun", null, new Vector3(0, 3, 0), new Vector3(35, 200, 0));
            var sun = sunGo.AddComponent<Light>();
            sun.type = LightType.Directional;
            sun.intensity = 1.1f;
            sun.color = new Color(1f, 0.95f, 0.85f);
            sun.enabled = false;

            PlaceRig(rigPrefab, new Vector3(-0.8f, 0f, -1.2f), 0f);

            var systems = Node("Game Systems", null, Vector3.zero);
            systems.AddComponent<PlayerRig>();
            systems.AddComponent<PromptUI>();
            systems.AddComponent<ScreenFader>();
            var flow = systems.AddComponent<BedroomFlow>();
            flow.lamp = lamp;
            flow.sun = sun;
            flow.clock = clock;
            flow.bed = bed.transform;
            flow.note = noteGrab;
            flow.fireflyJar = jar;
            flow.window = window.GetComponent<Renderer>();

            SaveScene(BedroomPath);
        }

        // ------------------------------------------------------------------ Forest (Acts 2 and 3)

        static readonly Vector3 CottagePos = new Vector3(0, 0, 42);
        static readonly Vector3 BridgePos = new Vector3(-30, 0, 30);
        static readonly Vector3 HollowTreePos = new Vector3(35, 0, 50);
        static readonly Vector3 StoneCirclePos = new Vector3(5, 0, 85);
        static readonly Vector3 CrowTreePos = new Vector3(4, 0, 9);
        static readonly Vector3[] BushPositions =
        {
            new Vector3(-3, 0, 12), new Vector3(5, 0, 21), new Vector3(-5, 0, 31), new Vector3(-23, 0, 25),
            new Vector3(26, 0, 44), new Vector3(9, 0, 72), new Vector3(-10, 0, 56), new Vector3(18, 0, 30),
            new Vector3(-18, 0, 12), new Vector3(30, 0, 70),
        };

        static readonly Color TrunkNight = new Color(0.05f, 0.045f, 0.045f), TrunkDream = new Color(0.72f, 0.52f, 0.38f);
        static readonly Color LeafNight = new Color(0.03f, 0.05f, 0.045f), LeafDream = new Color(0.3f, 0.9f, 0.6f);
        static readonly Color GroundNight = new Color(0.06f, 0.055f, 0.05f), GroundDream = new Color(0.5f, 0.92f, 0.55f);
        static readonly Color StoneNight = new Color(0.08f, 0.08f, 0.09f), StoneDream = new Color(0.8f, 0.82f, 0.95f);

        static void BuildForest(GameObject rigPrefab)
        {
            NewScene();
            RenderSettings.skybox = null;
            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat;
            RenderSettings.ambientLight = new Color(0.05f, 0.05f, 0.09f);
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.Exponential;
            RenderSettings.fogDensity = 0.08f;
            RenderSettings.fogColor = new Color(0.02f, 0.02f, 0.05f);

            var world = Node("Forest", null, Vector3.zero).transform;

            var ground = Prim(PrimitiveType.Plane, "Ground", world, Vector3.zero, new Vector3(16, 1, 16), GroundNight, GroundDream, Themeable.Role.Ground);
            MakeTeleportable(ground);
            for (int i = 0; i < 4; i++)
            {
                var wall = Raw(PrimitiveType.Cube, "Boundary", world,
                    i < 2 ? new Vector3(i == 0 ? -78 : 78, 2, 0) : new Vector3(0, 2, i == 2 ? -78 : 78),
                    i < 2 ? new Vector3(1, 4, 160) : new Vector3(160, 4, 1), lit, true);
                wall.GetComponent<Renderer>().enabled = false;
            }

            var sunGo = Node("Moon / Sun", null, new Vector3(0, 10, 0), new Vector3(45, -30, 0));
            var sun = sunGo.AddComponent<Light>();
            sun.type = LightType.Directional;
            sun.intensity = 0.06f;
            sun.color = new Color(0.4f, 0.45f, 0.8f);
            sun.shadows = LightShadows.None;

            BuildRiver(world);
            var cottage = BuildCottage(world);
            BuildSites(world);
            BuildIngredients(world);

            var crow = MakeTree(world, CrowTreePos, 5f, 0.35f, true);
            crow.name = "Crow Tree";
            var crowTree = crow.AddComponent<CrowTree>();
            crowTree.canopy = crow.transform.Find("Canopy");

            foreach (var p in BushPositions) MakeBush(world, p);

            int placed = 0;
            for (int tries = 0; tries < 3000 && placed < 230; tries++)
            {
                var p = new Vector3(R(-75, 75), 0, R(-75, 75));
                if (Blocked(p)) continue;
                MakeTree(world, p, R(3f, 5.5f), R(0.18f, 0.35f), false);
                placed++;
            }
            for (int i = 0, tries = 0; i < 90 && tries < 2000; tries++)
            {
                var p = new Vector3(R(-60, 60), 0, R(-50, 90));
                if (Mathf.Abs(p.x - BridgePos.x) < 4f) continue;
                MakeFlower(world, p);
                i++;
            }

            Vector3[] animals = { new Vector3(-8, 0, 15), new Vector3(10, 0, 26), new Vector3(-15, 0, 40), new Vector3(20, 0, 60), new Vector3(-5, 0, 70), new Vector3(14, 0, 9) };
            foreach (var a in animals) MakeCreature(world, a);

            Vector3[] rocks = { new Vector3(2.5f, 0, 5), new Vector3(-3, 0, 19), new Vector3(6, 0, 35), new Vector3(-6, 0, 46), new Vector3(-21, 0, 33), new Vector3(29, 0, 53), new Vector3(9, 0, 80), new Vector3(-1.5f, 0, 62) };
            foreach (var r in rocks)
            {
                var rock = Prim(PrimitiveType.Sphere, "Levitating Rock", world, r + Vector3.up * 0.2f, new Vector3(0.8f, 0.5f, 0.7f), StoneNight, new Color(0.75f, 0.7f, 1f));
                rock.AddComponent<Levitatable>();
            }

            // Spawn: the player, the empty lantern and the fireflies
            PlaceRig(rigPrefab, Vector3.zero, 0f);
            var lantern = BuildLantern();
            for (int i = 0; i < 9; i++)
            {
                var fly = Raw(PrimitiveType.Sphere, "Firefly", world, new Vector3(R(-3f, 3f), R(0.9f, 1.7f), R(1.2f, 5f)), Vector3.one * 0.04f, glow);
                fly.AddComponent<Firefly>();
                PointLight("Firefly Light", fly.transform, Vector3.zero, new Color(1f, 0.95f, 0.5f), 0.4f, 1.5f);
            }

            // Systems
            var systems = Node("Game Systems", null, Vector3.zero);
            systems.AddComponent<PlayerRig>();
            systems.AddComponent<PromptUI>();
            systems.AddComponent<ScreenFader>();
            var ws = systems.AddComponent<WorldState>();
            ws.sun = sun;
            systems.AddComponent<Stalker>();
            systems.AddComponent<HideController>();
            systems.AddComponent<BodyBehaviours>();
            var flow = systems.AddComponent<GameFlow>();
            flow.lantern = lantern;
            flow.cottage = cottage;
            Node("Seasons", null, Vector3.zero).AddComponent<SeasonManager>();

            SaveScene(ForestPath);
        }

        static bool Blocked(Vector3 p)
        {
            if (p.magnitude < 7f) return true;
            if (Mathf.Abs(p.x) < 4f && p.z > -2f && p.z < 52f) return true;               // path to the cottage
            if (Mathf.Abs(p.x - CottagePos.x) < 8f && Mathf.Abs(p.z - CottagePos.z) < 8f) return true;
            if (Mathf.Abs(p.x - BridgePos.x) < 5f) return true;                            // river
            if (Vector3.Distance(p, BridgePos) < 9f) return true;
            if (Vector3.Distance(p, HollowTreePos) < 8f) return true;
            if (Vector3.Distance(p, StoneCirclePos) < 9f) return true;
            if (Vector3.Distance(p, CrowTreePos) < 3f) return true;
            foreach (var b in BushPositions) if (Vector3.Distance(p, b) < 3f) return true;
            return false;
        }

        static GameObject MakeTree(Transform parent, Vector3 pos, float height, float radius, bool canopyCollider)
        {
            var root = Node("Tree", parent, pos, new Vector3(R(-5, 5), R(0, 360), R(-5, 5)));
            var trunk = Prim(PrimitiveType.Cylinder, "Trunk", root.transform, new Vector3(0, height / 2f, 0),
                new Vector3(radius * 2f, height / 2f, radius * 2f), TrunkNight, TrunkDream, Themeable.Role.Trunk);
            float c = R(2.4f, 3.4f);
            Prim(PrimitiveType.Sphere, "Canopy", root.transform, new Vector3(0, height + c * 0.25f, 0),
                new Vector3(c, c * 0.8f, c), LeafNight, LeafDream, Themeable.Role.Foliage, canopyCollider);
            Prim(PrimitiveType.Sphere, "Canopy Top", root.transform, new Vector3(R(-0.4f, 0.4f), height + c * 0.7f, R(-0.4f, 0.4f)),
                new Vector3(c * 0.65f, c * 0.55f, c * 0.65f), LeafNight, LeafDream, Themeable.Role.Foliage, false);
            var sway = root.AddComponent<Swayer>();
            sway.trunk = trunk.transform;
            return root;
        }

        static void MakeBush(Transform parent, Vector3 pos)
        {
            var root = Node("Hiding Bush", parent, pos);
            Color night = new Color(0.035f, 0.07f, 0.05f), dream = new Color(0.35f, 0.85f, 0.55f);
            Prim(PrimitiveType.Sphere, "Leaves", root.transform, new Vector3(0, 0.55f, 0), new Vector3(2f, 1.2f, 1.6f), night, dream, Themeable.Role.Foliage, false);
            Prim(PrimitiveType.Sphere, "Leaves", root.transform, new Vector3(0.7f, 0.45f, 0.3f), new Vector3(1.3f, 1f, 1.2f), night, dream, Themeable.Role.Foliage, false);
            Prim(PrimitiveType.Sphere, "Leaves", root.transform, new Vector3(-0.6f, 0.4f, -0.2f), new Vector3(1.2f, 0.9f, 1.1f), night, dream, Themeable.Role.Foliage, false);
            root.AddComponent<HidingSpot>();
        }

        static void MakeFlower(Transform parent, Vector3 pos)
        {
            var root = Node("Flower", parent, pos, new Vector3(0, R(0, 360), 0));
            Prim(PrimitiveType.Cylinder, "Stem", root.transform, new Vector3(0, 0.15f, 0), new Vector3(0.02f, 0.15f, 0.02f),
                new Color(0.03f, 0.04f, 0.03f), new Color(0.3f, 0.8f, 0.4f), Themeable.Role.Static, false);
            Color petal = Color.HSVToRGB(R(0.5f, 1f) % 1f, 0.45f, 1f);
            Prim(PrimitiveType.Sphere, "Blossom", root.transform, new Vector3(0, 0.32f, 0), new Vector3(0.12f, 0.08f, 0.12f),
                new Color(0.04f, 0.04f, 0.05f), petal, Themeable.Role.Flower, false, null, true, 0f, 0.7f);
            root.AddComponent<Swayer>().degrees = 15f;
        }

        static void MakeCreature(Transform parent, Vector3 pos)
        {
            var root = Node("Forest Animal", parent, pos, new Vector3(0, R(0, 360), 0));
            Color night = new Color(0.035f, 0.035f, 0.045f);
            Color dream = Color.HSVToRGB(R(0f, 1f), 0.25f, 1f);
            Prim(PrimitiveType.Sphere, "Body", root.transform, new Vector3(0, 0.2f, 0), new Vector3(0.35f, 0.3f, 0.48f), night, dream, Themeable.Role.Static, false);
            Prim(PrimitiveType.Sphere, "Head", root.transform, new Vector3(0, 0.37f, 0.22f), new Vector3(0.24f, 0.22f, 0.24f), night, dream, Themeable.Role.Static, false);
            Prim(PrimitiveType.Cube, "Ear L", root.transform, new Vector3(-0.07f, 0.52f, 0.2f), new Vector3(0.05f, 0.18f, 0.03f), night, dream, Themeable.Role.Static, false);
            Prim(PrimitiveType.Cube, "Ear R", root.transform, new Vector3(0.07f, 0.52f, 0.2f), new Vector3(0.05f, 0.18f, 0.03f), night, dream, Themeable.Role.Static, false);
            Color eyeNight = new Color(1f, 0.08f, 0.05f), eyeDream = new Color(0.1f, 0.15f, 0.3f);
            Prim(PrimitiveType.Sphere, "Eye L", root.transform, new Vector3(-0.06f, 0.4f, 0.33f), Vector3.one * 0.045f, eyeNight, eyeDream, Themeable.Role.Static, false, null, true, 3f, 0.3f);
            Prim(PrimitiveType.Sphere, "Eye R", root.transform, new Vector3(0.06f, 0.4f, 0.33f), Vector3.one * 0.045f, eyeNight, eyeDream, Themeable.Role.Static, false, null, true, 3f, 0.3f);
            root.AddComponent<Creature>();
        }

        static void BuildRiver(Transform world)
        {
            var river = Node("River", world, new Vector3(BridgePos.x, 0, 10)).transform;
            Prim(PrimitiveType.Cube, "Water", river, new Vector3(0, 0.02f, 0), new Vector3(6, 0.04f, 160),
                new Color(0.02f, 0.03f, 0.07f), new Color(0.35f, 0.8f, 1f), Themeable.Role.Water, false, null, true, 0.05f, 0.35f);

            // Invisible banks, open at the bridge, so the player crosses on the bridge.
            float gapStart = BridgePos.z - 10f - 4f, gapEnd = BridgePos.z - 10f + 4f;
            foreach (float side in new[] { -3.2f, 3.2f })
            {
                float southLen = gapStart + 80f, northLen = 80f - gapEnd;
                var a = Raw(PrimitiveType.Cube, "Bank", river, new Vector3(side, 1.5f, -80f + southLen / 2f), new Vector3(0.3f, 3f, southLen), lit, true);
                var b = Raw(PrimitiveType.Cube, "Bank", river, new Vector3(side, 1.5f, gapEnd + northLen / 2f), new Vector3(0.3f, 3f, northLen), lit, true);
                a.GetComponent<Renderer>().enabled = false;
                b.GetComponent<Renderer>().enabled = false;
            }

            var bridge = Node("Bridge", world, BridgePos).transform;
            Color woodN = new Color(0.12f, 0.08f, 0.06f), woodD = new Color(0.85f, 0.65f, 0.45f);
            var deck = Prim(PrimitiveType.Cube, "Deck", bridge, new Vector3(0, 0.12f, 0), new Vector3(8.5f, 0.2f, 2.4f), woodN, woodD);
            MakeTeleportable(deck);
            Prim(PrimitiveType.Cube, "Rail", bridge, new Vector3(0, 0.75f, 1.15f), new Vector3(8.5f, 0.08f, 0.08f), woodN, woodD, Themeable.Role.Static, true);
            Prim(PrimitiveType.Cube, "Rail", bridge, new Vector3(0, 0.75f, -1.15f), new Vector3(8.5f, 0.08f, 0.08f), woodN, woodD, Themeable.Role.Static, true);
            for (int i = -2; i <= 2; i++)
            {
                Prim(PrimitiveType.Cube, "Post", bridge, new Vector3(i * 2f, 0.45f, 1.15f), new Vector3(0.1f, 0.7f, 0.1f), woodN, woodD);
                Prim(PrimitiveType.Cube, "Post", bridge, new Vector3(i * 2f, 0.45f, -1.15f), new Vector3(0.1f, 0.7f, 0.1f), woodN, woodD);
            }
        }

        static CursedSite MakeSite(Transform world, string name, Vector3 pos, string display, string hint)
        {
            var root = Node(name, world, pos);
            var site = root.AddComponent<CursedSite>();
            site.displayName = display;
            site.hint = hint;
            site.curseLight = PointLight("Curse Light", root.transform, new Vector3(0, 1.6f, 0), new Color(0.85f, 0.1f, 0.35f), 2f, 8f);
            return site;
        }

        static void BuildSites(Transform world)
        {
            // 1. The cursed frog under the river bridge
            var frogSite = MakeSite(world, "Cursed Site - River Bridge", BridgePos + new Vector3(3.2f, 0, 1.6f),
                "river bridge", "Look beneath where you cross the water. Follow the river to the bridge.");
            var frog = Node("Cursed Frog", frogSite.transform, new Vector3(0, 0, 0)).transform;
            Color frogN = new Color(0.12f, 0.03f, 0.12f), frogD = new Color(0.4f, 0.95f, 0.35f);
            Prim(PrimitiveType.Sphere, "Body", frog, new Vector3(0, 0.18f, 0), new Vector3(0.5f, 0.32f, 0.45f), frogN, frogD, Themeable.Role.Static, true, null, true, 0.6f, 0.2f);
            Prim(PrimitiveType.Sphere, "Eye L", frog, new Vector3(-0.12f, 0.36f, -0.12f), Vector3.one * 0.12f, new Color(1f, 0.1f, 0.1f), Color.white, Themeable.Role.Static, false, null, true, 2f, 0.3f);
            Prim(PrimitiveType.Sphere, "Eye R", frog, new Vector3(0.12f, 0.36f, -0.12f), Vector3.one * 0.12f, new Color(1f, 0.1f, 0.1f), Color.white, Themeable.Role.Static, false, null, true, 2f, 0.3f);
            frogSite.cursedObject = frog;

            // 2. The hollow tree
            var treeSite = MakeSite(world, "Cursed Site - Hollow Tree", HollowTreePos, "hollow tree",
                "The oldest tree remembers. Find the giant tree with a glowing heart.");
            Prim(PrimitiveType.Cylinder, "Giant Trunk", treeSite.transform, new Vector3(0, 3.5f, 0), new Vector3(2.6f, 3.5f, 2.6f), TrunkNight, TrunkDream, Themeable.Role.Trunk);
            for (int i = 0; i < 5; i++)
            {
                float a = i * 72f;
                Prim(PrimitiveType.Cylinder, "Dead Branch", treeSite.transform,
                    new Vector3(Mathf.Sin(a * Mathf.Deg2Rad) * 1.8f, 6.2f + i * 0.2f, Mathf.Cos(a * Mathf.Deg2Rad) * 1.8f),
                    new Vector3(0.18f, 1.4f, 0.18f), TrunkNight, TrunkDream, Themeable.Role.Trunk, false, new Vector3(0, a, 55));
            }
            Prim(PrimitiveType.Sphere, "Canopy", treeSite.transform, new Vector3(0, 8.3f, 0), new Vector3(6f, 3.5f, 6f),
                LeafNight, LeafDream, Themeable.Role.Foliage, false);
            var hollow = Prim(PrimitiveType.Sphere, "Hollow Heart", treeSite.transform, new Vector3(0, 1.6f, -1.2f), new Vector3(0.9f, 1.3f, 0.4f),
                new Color(0.5f, 0.05f, 0.6f), new Color(1f, 0.85f, 0.4f), Themeable.Role.Static, false, null, true, 2.5f, 1.2f);
            treeSite.cursedObject = hollow.transform;

            // 3. The stone circle
            var stoneSite = MakeSite(world, "Cursed Site - Stone Circle", StoneCirclePos, "stone circle",
                "Where the stones stand in a circle, the fog is thickest. Go far past the cottage.");
            for (int i = 0; i < 8; i++)
            {
                float a = i * 45f * Mathf.Deg2Rad;
                Prim(PrimitiveType.Cube, "Standing Stone", stoneSite.transform, new Vector3(Mathf.Sin(a) * 4.5f, 1.1f, Mathf.Cos(a) * 4.5f),
                    new Vector3(0.9f, 2.2f, 0.5f), StoneNight, StoneDream, Themeable.Role.Static, true, new Vector3(0, i * 45f, R(-4, 4)));
            }
            Prim(PrimitiveType.Cube, "Altar", stoneSite.transform, new Vector3(0, 0.45f, 0), new Vector3(1.2f, 0.9f, 0.8f), StoneNight, StoneDream);
            var crystal = Prim(PrimitiveType.Cube, "Cursed Crystal", stoneSite.transform, new Vector3(0, 1.7f, 0), Vector3.one * 0.45f,
                new Color(0.45f, 0.05f, 0.6f), new Color(0.6f, 0.95f, 1f), Themeable.Role.Static, false, new Vector3(45, 0, 45), true, 2.5f, 1.2f);
            stoneSite.cursedObject = crystal.transform;
        }

        static void BuildIngredients(Transform world)
        {
            // Frost flower (winter), on a rock by the river
            Solid(PrimitiveType.Sphere, "Flower Rock", world, new Vector3(-25.5f, 0.2f, 22f), new Vector3(0.9f, 0.6f, 0.8f), new Color(0.3f, 0.3f, 0.35f));
            var frost = Node("Ingredient - Frost Flower", world, new Vector3(-25.5f, 0.55f, 22f));
            Color ice = new Color(0.75f, 0.9f, 1f);
            Prim(PrimitiveType.Cylinder, "Stem", frost.transform, new Vector3(0, 0.08f, 0), new Vector3(0.015f, 0.08f, 0.015f), ice, ice, Themeable.Role.Static, false);
            for (int i = 0; i < 5; i++)
            {
                float a = i * 72f * Mathf.Deg2Rad;
                Prim(PrimitiveType.Sphere, "Petal", frost.transform, new Vector3(Mathf.Sin(a) * 0.05f, 0.17f, Mathf.Cos(a) * 0.05f), new Vector3(0.06f, 0.02f, 0.06f),
                    ice, ice, Themeable.Role.Static, false, null, true, 1.2f, 1.2f);
            }
            var fc = frost.AddComponent<SphereCollider>();
            fc.center = new Vector3(0, 0.15f, 0);
            fc.radius = 0.12f;
            var frostIng = Grabbable<Ingredient>(frost);
            frostIng.displayName = "frost flower"; frostIng.season = Season.Winter; frostIng.color = ice;

            // Golden leaf (autumn), at the hollow tree
            Color gold = new Color(1f, 0.75f, 0.2f);
            var leaf = Node("Ingredient - Golden Leaf", world, HollowTreePos + new Vector3(-1.6f, 1.1f, -1.6f));
            Prim(PrimitiveType.Sphere, "Leaf", leaf.transform, Vector3.zero, new Vector3(0.22f, 0.02f, 0.14f), gold, gold, Themeable.Role.Static, false, new Vector3(0, 0, 20), true, 1.2f, 1.2f);
            var lc = leaf.AddComponent<SphereCollider>();
            lc.radius = 0.12f;
            var leafIng = Grabbable<Ingredient>(leaf);
            leafIng.displayName = "golden leaf"; leafIng.season = Season.Autumn; leafIng.color = gold;

            // Morning dew (spring), on the altar of the stone circle
            Color dew = new Color(0.5f, 1f, 0.95f);
            var drop = Node("Ingredient - Morning Dew", world, StoneCirclePos + new Vector3(0.35f, 1.05f, -0.2f));
            Prim(PrimitiveType.Sphere, "Dew Drop", drop.transform, Vector3.zero, new Vector3(0.1f, 0.12f, 0.1f), dew, dew, Themeable.Role.Static, false, null, true, 1.5f, 1.5f);
            var dc = drop.AddComponent<SphereCollider>();
            dc.radius = 0.1f;
            var dewIng = Grabbable<Ingredient>(drop);
            dewIng.displayName = "morning dew"; dewIng.season = Season.Spring; dewIng.color = dew;
        }

        static Cottage BuildCottage(Transform world)
        {
            var root = Node("Cottage", world, CottagePos);
            var t = root.transform;
            var cottage = root.AddComponent<Cottage>();
            Color wallN = new Color(0.1f, 0.085f, 0.08f), wallD = new Color(1f, 0.95f, 0.86f);
            Color roofN = new Color(0.08f, 0.04f, 0.045f), roofD = new Color(0.45f, 0.65f, 1f);
            Color woodN = new Color(0.1f, 0.07f, 0.05f), woodD = new Color(0.75f, 0.5f, 0.32f);

            var floor = Prim(PrimitiveType.Cube, "Floor", t, new Vector3(0, 0.05f, 0), new Vector3(8, 0.1f, 6), woodN, woodD);
            MakeTeleportable(floor);
            Prim(PrimitiveType.Cube, "Back Wall", t, new Vector3(0, 1.5f, 3f), new Vector3(8, 3, 0.25f), wallN, wallD);
            Prim(PrimitiveType.Cube, "Left Wall", t, new Vector3(-4f, 1.5f, 0), new Vector3(0.25f, 3, 6), wallN, wallD);
            Prim(PrimitiveType.Cube, "Right Wall", t, new Vector3(4f, 1.5f, 0), new Vector3(0.25f, 3, 6), wallN, wallD);
            Prim(PrimitiveType.Cube, "Front Wall L", t, new Vector3(-2.35f, 1.5f, -3f), new Vector3(3.3f, 3, 0.25f), wallN, wallD);
            Prim(PrimitiveType.Cube, "Front Wall R", t, new Vector3(2.35f, 1.5f, -3f), new Vector3(3.3f, 3, 0.25f), wallN, wallD);
            Prim(PrimitiveType.Cube, "Lintel", t, new Vector3(0, 2.6f, -3f), new Vector3(1.4f, 0.8f, 0.25f), wallN, wallD);
            Prim(PrimitiveType.Cube, "Roof L", t, new Vector3(-2.05f, 4.18f, 0), new Vector3(5f, 0.15f, 6.8f), roofN, roofD, Themeable.Role.Static, true, new Vector3(0, 0, 30));
            Prim(PrimitiveType.Cube, "Roof R", t, new Vector3(2.05f, 4.18f, 0), new Vector3(5f, 0.15f, 6.8f), roofN, roofD, Themeable.Role.Static, true, new Vector3(0, 0, -30));
            Prim(PrimitiveType.Cube, "Ceiling", t, new Vector3(0, 3.02f, 0), new Vector3(8, 0.05f, 6), wallN, wallD, Themeable.Role.Static, false);

            // Door on a hinge, with the sign
            var hinge = Node("Door Hinge", t, new Vector3(-0.7f, 0, -3f));
            Prim(PrimitiveType.Cube, "Door", hinge.transform, new Vector3(0.7f, 1.1f, 0), new Vector3(1.4f, 2.2f, 0.12f), woodN, woodD);
            Prim(PrimitiveType.Cube, "Sign Board", hinge.transform, new Vector3(0.7f, 1.45f, -0.08f), new Vector3(1.25f, 0.62f, 0.03f),
                new Color(0.25f, 0.2f, 0.15f), new Color(0.95f, 0.9f, 0.75f), Themeable.Role.Static, false);
            Text("Sign Text", hinge.transform, new Vector3(0.7f, 1.45f, -0.1f), Vector3.zero,
                "THIS WORLD IS CURSED.\nLift the curse from three\nplaces in the forest and the\nnightmare will become a dream.", 0.07f, new Color(1f, 0.85f, 0.6f));
            cottage.doorHinge = hinge.transform;
            cottage.doorPoint = Node("Door Point", t, new Vector3(0, 1.5f, -3.8f)).transform;

            // Windows (lit once the lantern is lit)
            var windows = new[]
            {
                Raw(PrimitiveType.Quad, "Window", t, new Vector3(-4.14f, 1.6f, 0f), new Vector3(1.1f, 0.9f, 1f), glow, false, new Vector3(0, 90, 0)),
                Raw(PrimitiveType.Quad, "Window", t, new Vector3(4.14f, 1.6f, 0f), new Vector3(1.1f, 0.9f, 1f), glow, false, new Vector3(0, -90, 0)),
                Raw(PrimitiveType.Quad, "Window", t, new Vector3(-2.4f, 1.7f, -3.14f), new Vector3(1f, 0.8f, 1f), glow),
                Raw(PrimitiveType.Quad, "Window", t, new Vector3(2.4f, 1.7f, -3.14f), new Vector3(1f, 0.8f, 1f), glow),
            };
            cottage.windows = windows.Select(w => w.GetComponent<Renderer>()).ToArray();
            cottage.windowLight = PointLight("Window Light", t, new Vector3(0, 2.2f, 0), new Color(1f, 0.75f, 0.45f), 2.2f, 13f);

            // Wand on its stand, left of the door, with the spell drawn on it
            var stand = Node("Wand Stand", t, new Vector3(-1.9f, 0, -3.9f)).transform;
            Prim(PrimitiveType.Cube, "Pillar", stand, new Vector3(0, 0.5f, 0), new Vector3(0.3f, 1f, 0.3f), StoneNight, StoneDream);
            Prim(PrimitiveType.Cube, "Spell Board", stand, new Vector3(0, 1.55f, 0.1f), new Vector3(0.7f, 0.75f, 0.04f), new Color(0.2f, 0.17f, 0.14f), new Color(0.95f, 0.9f, 0.75f));
            Text("Spell Text", stand, new Vector3(0, 1.38f, 0.07f), Vector3.zero, "UN-CURSING SPELL\nDraw a big circle\nin the air with the wand", 0.045f, new Color(0.7f, 0.9f, 1f));
            for (int i = 0; i < 16; i++)
            {
                float a = i * 22.5f * Mathf.Deg2Rad;
                Prim(PrimitiveType.Sphere, "Spell Dot", stand, new Vector3(Mathf.Sin(a) * 0.13f, 1.73f + Mathf.Cos(a) * 0.13f, 0.07f), Vector3.one * 0.025f,
                    new Color(0.5f, 0.8f, 1f), new Color(0.5f, 0.8f, 1f), Themeable.Role.Static, false, null, true, 2f, 2f);
            }
            var wand = Node("Wand", stand, new Vector3(-0.17f, 1.05f, 0), new Vector3(0, 90, 0));
            Prim(PrimitiveType.Cylinder, "Wand Body", wand.transform, new Vector3(0, 0, 0.18f), new Vector3(0.025f, 0.18f, 0.025f),
                new Color(0.25f, 0.15f, 0.1f), new Color(0.6f, 0.4f, 0.25f), Themeable.Role.Static, true, new Vector3(90, 0, 0));
            var tip = Raw(PrimitiveType.Sphere, "Wand Tip", wand.transform, new Vector3(0, 0, 0.38f), Vector3.one * 0.045f, glow);
            var wandComp = Grabbable<Wand>(wand);
            wandComp.tip = tip.transform;

            // Inside: recipe, cauldron, potion, and the portal home
            Prim(PrimitiveType.Cube, "Table", t, new Vector3(2.4f, 0.4f, 2.2f), new Vector3(1.6f, 0.8f, 0.8f), woodN, woodD);
            Text("Recipe", t, new Vector3(2.4f, 1.7f, 2.85f), Vector3.zero,
                "WAKING POTION\n\nFrost flower - winter, by the river\nGolden leaf - autumn, at the hollow tree\nMorning dew - spring, at the stones\n\nPut them in the cauldron.\nMeditate to change the season.",
                0.06f, new Color(0.25f, 0.2f, 0.5f));

            var cauldronRoot = Node("Cauldron", t, new Vector3(-1.6f, 0, 1.1f));
            Prim(PrimitiveType.Cylinder, "Pot", cauldronRoot.transform, new Vector3(0, 0.45f, 0), new Vector3(1f, 0.45f, 1f), new Color(0.06f, 0.06f, 0.07f), new Color(0.25f, 0.25f, 0.35f));
            var liquid = Raw(PrimitiveType.Cylinder, "Liquid", cauldronRoot.transform, new Vector3(0, 0.91f, 0), new Vector3(0.85f, 0.02f, 0.85f), glow);
            var cauldron = cauldronRoot.AddComponent<Cauldron>();
            cauldron.liquid = liquid.GetComponent<Renderer>();

            var potion = Node("Waking Potion", cauldronRoot.transform, new Vector3(0, 1.3f, 0));
            Color pink = new Color(1f, 0.55f, 0.85f);
            Prim(PrimitiveType.Sphere, "Bottle", potion.transform, Vector3.zero, Vector3.one * 0.16f, pink, pink, Themeable.Role.Static, true, null, true, 1.2f, 1.2f);
            Prim(PrimitiveType.Cylinder, "Neck", potion.transform, new Vector3(0, 0.11f, 0), new Vector3(0.05f, 0.05f, 0.05f), pink, pink, Themeable.Role.Static, false);
            Grabbable<Potion>(potion);
            cauldron.potion = potion;

            var portal = Raw(PrimitiveType.Quad, "Portal Home", t, new Vector3(-0.2f, 1.15f, 2.85f), new Vector3(1.2f, 2.1f, 1f), glow);
            cottage.portal = portal.AddComponent<WakePortal>();
            return cottage;
        }

        static Lantern BuildLantern()
        {
            var root = Node("Lantern", null, new Vector3(-0.25f, 1f, 0.35f));
            var lantern = root.AddComponent<Lantern>();
            Color metal = new Color(0.15f, 0.13f, 0.1f);
            Solid(PrimitiveType.Cylinder, "Lantern Top", root.transform, new Vector3(0, 0.09f, 0), new Vector3(0.13f, 0.015f, 0.13f), metal, false);
            Solid(PrimitiveType.Cylinder, "Lantern Bottom", root.transform, new Vector3(0, -0.09f, 0), new Vector3(0.13f, 0.015f, 0.13f), metal, false);
            for (int i = 0; i < 4; i++)
            {
                float a = (i * 90f + 45f) * Mathf.Deg2Rad;
                Solid(PrimitiveType.Cube, "Bar", root.transform, new Vector3(Mathf.Sin(a) * 0.055f, 0, Mathf.Cos(a) * 0.055f), new Vector3(0.01f, 0.17f, 0.01f), metal, false);
            }
            Solid(PrimitiveType.Cylinder, "Handle", root.transform, new Vector3(0, 0.13f, 0), new Vector3(0.015f, 0.04f, 0.015f), metal, false);
            var core = Raw(PrimitiveType.Sphere, "Firefly Glow", root.transform, Vector3.zero, Vector3.one * 0.08f, glow);
            lantern.core = core.GetComponent<Renderer>();

            var glowLight = PointLight("Lantern Light", root.transform, Vector3.zero, new Color(1f, 0.85f, 0.5f), 0.1f, 1.2f);
            glowLight.renderMode = LightRenderMode.ForcePixel;
            lantern.glow = glowLight;
            var beam = Node("Lantern Beam", root.transform, Vector3.zero).AddComponent<Light>();
            beam.type = LightType.Spot;
            beam.spotAngle = 60f;
            beam.color = new Color(1f, 0.88f, 0.6f);
            beam.intensity = 0.1f;
            beam.range = 2f;
            beam.shadows = LightShadows.None;
            beam.renderMode = LightRenderMode.ForcePixel;
            lantern.beam = beam;
            return lantern;
        }
    }
}
