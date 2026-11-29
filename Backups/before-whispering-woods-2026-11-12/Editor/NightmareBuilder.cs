using System;
using System.Collections.Generic;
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
using Object = UnityEngine.Object;

namespace NightmareToDream.EditorTools
{
    /// <summary>
    /// Menu: Nightmare to Dream
    ///   1. Import XR rig (Starter Assets)  – imports the XR Interaction Toolkit samples
    ///   2. Build game scenes                – builds Bedroom + Forest with generated meshes and textures
    /// Run step 2 again any time to rebuild the scenes (it overwrites them).
    /// </summary>
    public static class NightmareBuilder
    {
        const string Root = "Assets/NightmareToDream";
        const string ScenesDir = Root + "/Scenes";
        const string MatDir = Root + "/Resources/NTDMaterials";
        const string MeshDir = Root + "/Generated";
        public const string BedroomPath = ScenesDir + "/Bedroom.unity";
        public const string ForestPath = ScenesDir + "/Forest.unity";

        static Material lit, glow, transparent;
        static readonly Dictionary<string, Material> surfaces = new Dictionary<string, Material>();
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

            try
            {
                EnsureFolder(ScenesDir);
                EnsureFolder(MatDir);
                EnsureFolder(MeshDir);
                TextureGen.GenerateAll(false);
                CreateMaterials();
                font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");

                EditorUtility.DisplayProgressBar("Nightmare to Dream", "Building the bedroom", 0.2f);
                BuildBedroom(rigPrefab);
                EditorUtility.DisplayProgressBar("Nightmare to Dream", "Building the forest", 0.5f);
                BuildForest(rigPrefab);
            }
            finally
            {
                EditorUtility.ClearProgressBar();
            }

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

        static Material EnsureMaterial(string name, string shader, Action<Material> setup)
        {
            string path = $"{MatDir}/{name}.mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m != null) return m;
            m = new Material(Shader.Find(shader)) { name = name };
            setup?.Invoke(m);
            AssetDatabase.CreateAsset(m, path);
            return m;
        }

        /// <summary>Creates or updates a textured NTD/Surface material.</summary>
        static Material Surface(string name, string texture, float metresPerTile, float smoothness, float metallic = 0f, float bump = 1f, Vector2 scroll = default)
        {
            string path = $"{MatDir}/{name}.mat";
            var shader = Shader.Find("NTD/Surface");
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m == null)
            {
                m = new Material(shader) { name = name };
                AssetDatabase.CreateAsset(m, path);
            }
            m.shader = shader;
            m.enableInstancing = true;
            m.SetTexture("_MainTex", AssetDatabase.LoadAssetAtPath<Texture2D>(TextureGen.AlbedoPath(texture)));
            m.SetTexture("_BumpMap", AssetDatabase.LoadAssetAtPath<Texture2D>(TextureGen.NormalPath(texture)));
            m.SetFloat("_Tiling", metresPerTile);
            m.SetFloat("_Glossiness", smoothness);
            m.SetFloat("_Metallic", metallic);
            m.SetFloat("_BumpScale", bump);
            m.SetVector("_Scroll", new Vector4(scroll.x, scroll.y, 0, 0));
            EditorUtility.SetDirty(m);
            surfaces[name] = m;
            return m;
        }

        static Material S(string name) => surfaces[name];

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
            glow.enableInstancing = true;
            transparent = EnsureMaterial(Mat.Transparent, "Sprites/Default", null);

            Surface(Mat.Bark, "Bark", 1.4f, 0.35f, 0f, 1.1f);
            Surface(Mat.Wood, "Wood", 0.9f, 0.45f, 0f, 0.8f);
            Surface(Mat.Planks, "Planks", 1.1f, 0.5f, 0f, 0.9f);
            Surface(Mat.Stone, "Stone", 1.8f, 0.45f, 0f, 0.9f);
            Surface(Mat.Masonry, "Masonry", 1.7f, 0.35f, 0f, 1f);
            Surface(Mat.Ground, "Ground", 3.5f, 0.3f, 0f, 1f);
            Surface(Mat.Foliage, "Leaves", 1.1f, 0.45f, 0f, 1f);
            Surface(Mat.Grass, "Fur", 0.35f, 0.3f, 0f, 0.6f);
            Surface(Mat.Plaster, "Plaster", 2.5f, 0.25f, 0f, 0.45f);
            Surface(Mat.Fabric, "Fabric", 0.14f, 0.15f, 0f, 0.8f);
            Surface(Mat.Metal, "Metal", 0.5f, 0.7f, 0.45f, 0.8f);
            Surface(Mat.Roof, "Roof", 1.9f, 0.35f, 0f, 1f);
            Surface(Mat.Water, "Water", 3.5f, 0.95f, 0f, 0.7f, new Vector2(0f, 0.35f));
            Surface(Mat.Fur, "Fur", 0.22f, 0.2f, 0f, 1f);
            Surface(Mat.Feathers, "Fur", 0.3f, 0.55f, 0f, 0.6f);
            AssetDatabase.SaveAssets();
        }

        // ------------------------------------------------------------------ generated meshes

        static Dictionary<string, Mesh> meshes;
        static string meshAsset;

        /// <summary>Generated meshes for one scene are stored as sub-assets of a single file.</summary>
        static void BeginMeshes(string path)
        {
            AssetDatabase.DeleteAsset(path);
            meshes = new Dictionary<string, Mesh>();
            meshAsset = path;
        }

        static Mesh M(string key, Func<MeshBuilder> make)
        {
            if (meshes.TryGetValue(key, out var m)) return m;
            m = make().ToMesh(key);
            if (AssetDatabase.LoadMainAssetAtPath(meshAsset) == null) AssetDatabase.CreateAsset(m, meshAsset);
            else AssetDatabase.AddObjectToAsset(m, meshAsset);
            meshes[key] = m;
            return m;
        }

        static string K(Vector3 v) => $"{v.x:F3}x{v.y:F3}x{v.z:F3}";

        static Mesh BoxMesh(Vector3 size, float bevel = -1f)
        {
            float min = Mathf.Min(size.x, Mathf.Min(size.y, size.z));
            if (bevel < 0f) bevel = Mathf.Min(0.025f, min * 0.2f);
            return M($"Box {K(size)} r{bevel:F3}", () => MeshFactory.RoundedBox(size, bevel));
        }

        static Mesh RoundBox(Vector3 size, float radius, float bottomAO = 1f)
            => M($"Box {K(size)} r{radius:F3} ao{bottomAO:F2}", () => MeshFactory.RoundedBox(size, radius, 3, 1, bottomAO));

        static Mesh SphereMesh => M("Sphere", () => MeshFactory.Sphere(2));
        static Mesh CylinderMesh => M("Cylinder", () => MeshFactory.Cylinder(20));
        static Mesh QuadMesh => M("Quad", MeshFactory.Quad);

        // ------------------------------------------------------------------ scene object helpers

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

        /// <summary>A renderer with a mesh. scale defaults to 1.</summary>
        static GameObject Shape(string name, Transform parent, Vector3 pos, Mesh mesh, Material mat, Vector3? euler = null, Vector3? scale = null)
        {
            var go = Node(name, parent, pos, euler);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            go.AddComponent<MeshRenderer>().sharedMaterial = mat;
            if (scale.HasValue) go.transform.localScale = scale.Value;
            return go;
        }

        static Themeable Theme(GameObject go, Color night, Color dream, Themeable.Role role = Themeable.Role.Static, float nightEmission = 0f, float dreamEmission = 0f)
        {
            var t = go.AddComponent<Themeable>();
            t.role = role;
            t.nightmareColor = night;
            t.dreamColor = dream;
            t.nightmareEmission = nightEmission;
            t.dreamEmission = dreamEmission;
            return t;
        }

        static BoxCollider BoxCol(GameObject go)
        {
            var b = go.GetComponent<MeshFilter>().sharedMesh.bounds;
            var c = go.AddComponent<BoxCollider>();
            c.center = b.center;
            c.size = b.size;
            return c;
        }

        /// <summary>
        /// Replacement for Unity primitives: cubes become a bevelled box of the exact size (scale 1),
        /// spheres/cylinders/quads keep Unity's unit size and the given scale. Colliders match the primitive.
        /// </summary>
        static GameObject Raw(PrimitiveType type, string name, Transform parent, Vector3 pos, Vector3 scale, Material mat, bool collider = false, Vector3? euler = null)
        {
            GameObject go;
            switch (type)
            {
                case PrimitiveType.Cube:
                    go = Shape(name, parent, pos, BoxMesh(scale), mat, euler);
                    if (collider) go.AddComponent<BoxCollider>().size = scale;
                    break;
                case PrimitiveType.Sphere:
                    go = Shape(name, parent, pos, SphereMesh, mat, euler, scale);
                    if (collider) go.AddComponent<SphereCollider>().radius = 0.5f;
                    break;
                case PrimitiveType.Cylinder:
                    go = Shape(name, parent, pos, CylinderMesh, mat, euler, scale);
                    if (collider) { var c = go.AddComponent<CapsuleCollider>(); c.radius = 0.5f; c.height = 2f; }
                    break;
                default:
                    go = Shape(name, parent, pos, QuadMesh, mat, euler, scale);
                    if (collider) go.AddComponent<BoxCollider>().size = new Vector3(1, 1, 0.01f);
                    break;
            }
            return go;
        }

        /// <summary>Primitive with a nightmare colour and a dream colour. surface = textured material (default Lit/Glow).</summary>
        static GameObject Prim(PrimitiveType type, string name, Transform parent, Vector3 pos, Vector3 scale,
            Color night, Color dream, Themeable.Role role = Themeable.Role.Static, bool collider = true,
            Vector3? euler = null, bool glowing = false, float nightEmission = 0f, float dreamEmission = 0f, Material surface = null)
        {
            var go = Raw(type, name, parent, pos, scale, surface != null ? surface : glowing ? glow : lit, collider, euler);
            Theme(go, night, dream, role, nightEmission, dreamEmission);
            return go;
        }

        static GameObject Solid(PrimitiveType type, string name, Transform parent, Vector3 pos, Vector3 scale, Color color, bool collider = true, Vector3? euler = null, Material surface = null)
            => Prim(type, name, parent, pos, scale, color, color, Themeable.Role.Static, collider, euler, false, 0f, 0f, surface);

        /// <summary>Textured box with one colour.</summary>
        static GameObject Box(string name, Transform parent, Vector3 pos, Vector3 size, Material surface, Color color, bool collider = false, Vector3? euler = null)
            => Solid(PrimitiveType.Cube, name, parent, pos, size, color, collider, euler, surface);

        /// <summary>Textured box with nightmare and dream colours.</summary>
        static GameObject Box(string name, Transform parent, Vector3 pos, Vector3 size, Material surface, Color night, Color dream, bool collider = false, Vector3? euler = null)
            => Prim(PrimitiveType.Cube, name, parent, pos, size, night, dream, Themeable.Role.Static, collider, euler, false, 0f, 0f, surface);

        static GameObject Collider(string name, Transform parent, Vector3 pos, Vector3 size, Vector3? euler = null)
        {
            var go = Node(name, parent, pos, euler);
            go.AddComponent<BoxCollider>().size = size;
            return go;
        }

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
            AssetDatabase.SaveAssets();
            EditorSceneManager.MarkSceneDirty(SceneManager.GetActiveScene());
            EditorSceneManager.SaveScene(SceneManager.GetActiveScene(), path);
        }

        /// <summary>Window surround: frame, cross bars and a sill. Faces local -Z like the window quad.</summary>
        static void WindowFrame(Transform parent, Vector3 pos, Vector3 euler, float w, float h, Material mat, Color night, Color dream)
        {
            var f = Node("Window Frame", parent, pos, euler).transform;
            const float b = 0.07f, d = 0.08f;
            Box("Frame Top", f, new Vector3(0, h / 2 + b / 2, -0.03f), new Vector3(w + 2 * b, b, d), mat, night, dream);
            Box("Frame Bottom", f, new Vector3(0, -h / 2 - b / 2, -0.03f), new Vector3(w + 2 * b, b, d), mat, night, dream);
            Box("Frame Left", f, new Vector3(-w / 2 - b / 2, 0, -0.03f), new Vector3(b, h, d), mat, night, dream);
            Box("Frame Right", f, new Vector3(w / 2 + b / 2, 0, -0.03f), new Vector3(b, h, d), mat, night, dream);
            Box("Mullion", f, new Vector3(0, 0, -0.015f), new Vector3(0.035f, h, 0.03f), mat, night, dream);
            Box("Transom", f, new Vector3(0, 0, -0.015f), new Vector3(w, 0.035f, 0.03f), mat, night, dream);
            Box("Sill", f, new Vector3(0, -h / 2 - b - 0.025f, -0.07f), new Vector3(w + 0.3f, 0.05f, 0.16f), mat, night, dream);
        }

        /// <summary>Triangular gable wall: base width w on y = 0, apex at height h, thickness d (centred on z = 0).</summary>
        static MeshBuilder Gable(float w, float h, float d)
        {
            var mb = new MeshBuilder();
            Vector3 a = new Vector3(-w / 2, 0, 0), b = new Vector3(w / 2, 0, 0), c = new Vector3(0, h, 0);
            Vector3 f = Vector3.back * d / 2, k = Vector3.forward * d / 2;
            void Face(Vector3 n, params Vector3[] p)
            {
                var i = p.Select(v => mb.Add(v, n)).ToArray();
                if (i.Length == 3) mb.Tri(i[0], i[1], i[2]); else mb.Quad(i[0], i[1], i[2], i[3]);
            }
            Face(Vector3.back, a + f, b + f, c + f);
            Face(Vector3.forward, a + k, b + k, c + k);
            Face(Vector3.down, a + f, b + f, b + k, a + k);
            Face(new Vector3(-h, w / 2, 0).normalized, a + f, c + f, c + k, a + k);
            Face(new Vector3(h, w / 2, 0).normalized, b + f, c + f, c + k, b + k);
            return mb;
        }

        // ------------------------------------------------------------------ Bedroom (Act 1 + ending)

        static void BuildBedroom(GameObject rigPrefab)
        {
            NewScene();
            BeginMeshes(MeshDir + "/Bedroom Meshes.asset");
            RenderSettings.skybox = null;
            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat;
            RenderSettings.ambientLight = new Color(0.12f, 0.12f, 0.18f);
            RenderSettings.fog = false;

            var room = Node("Bedroom", null, Vector3.zero).transform;
            Color wall = new Color(0.55f, 0.6f, 0.75f), wood = new Color(0.45f, 0.3f, 0.2f), trim = new Color(0.9f, 0.88f, 0.84f);
            Material planks = S(Mat.Planks), plaster = S(Mat.Plaster), woodM = S(Mat.Wood), fabric = S(Mat.Fabric), metal = S(Mat.Metal);

            var floor = Box("Floor", room, new Vector3(0, -0.05f, 0), new Vector3(5.2f, 0.1f, 5.2f), planks, new Color(0.55f, 0.4f, 0.28f), true);
            MakeTeleportable(floor);
            Box("Wall North", room, new Vector3(0, 1.35f, 2.6f), new Vector3(5.2f, 2.7f, 0.2f), plaster, wall, true);
            Box("Wall South", room, new Vector3(0, 1.35f, -2.6f), new Vector3(5.2f, 2.7f, 0.2f), plaster, wall, true);
            Box("Wall East", room, new Vector3(2.6f, 1.35f, 0), new Vector3(0.2f, 2.7f, 5.2f), plaster, wall, true);
            Box("Wall West", room, new Vector3(-2.6f, 1.35f, 0), new Vector3(0.2f, 2.7f, 5.2f), plaster, wall, true);
            Box("Ceiling", room, new Vector3(0, 2.75f, 0), new Vector3(5.2f, 0.1f, 5.2f), plaster, new Color(0.85f, 0.85f, 0.9f), true);

            // Skirting boards and a ceiling cornice
            for (int i = 0; i < 4; i++)
            {
                bool ns = i < 2;
                float s = i % 2 == 0 ? 1f : -1f;
                var pos = ns ? new Vector3(0, 0.06f, s * 2.485f) : new Vector3(s * 2.485f, 0.06f, 0);
                var size = ns ? new Vector3(5f, 0.12f, 0.025f) : new Vector3(0.025f, 0.12f, 5f);
                Box("Skirting", room, pos, size, woodM, trim);
                Box("Cornice", room, pos + Vector3.up * 2.58f, ns ? new Vector3(5f, 0.06f, 0.04f) : new Vector3(0.04f, 0.06f, 5f), plaster, trim);
            }

            var rugColor = new Color(0.3f, 0.45f, 0.7f);
            Theme(Shape("Rug", room, new Vector3(0, 0.006f, 0), RoundBox(new Vector3(2f, 0.012f, 1.4f), 0.005f), fabric), rugColor, rugColor);

            // Door with frame, panels and knob
            Box("Door", room, new Vector3(0, 1f, -2.48f), new Vector3(0.9f, 2f, 0.05f), woodM, wood, true);
            for (int i = 0; i < 2; i++)
                Box("Door Panel", room, new Vector3(0, 0.55f + i * 0.85f, -2.452f), new Vector3(0.62f, 0.7f, 0.012f), woodM, wood * 1.1f);
            Box("Door Casing L", room, new Vector3(-0.5f, 1.02f, -2.48f), new Vector3(0.1f, 2.04f, 0.06f), woodM, trim);
            Box("Door Casing R", room, new Vector3(0.5f, 1.02f, -2.48f), new Vector3(0.1f, 2.04f, 0.06f), woodM, trim);
            Box("Door Casing Top", room, new Vector3(0, 2.07f, -2.48f), new Vector3(1.1f, 0.1f, 0.06f), woodM, trim);
            var brass = new Color(0.75f, 0.6f, 0.35f);
            Theme(Shape("Door Knob", room, new Vector3(0.33f, 1f, -2.43f), SphereMesh, metal, null, Vector3.one * 0.055f), brass, brass);

            var window = Raw(PrimitiveType.Quad, "Window", room, new Vector3(-0.8f, 1.6f, 2.49f), new Vector3(1.2f, 0.9f, 1f), glow);
            WindowFrame(room, new Vector3(-0.8f, 1.6f, 2.49f), Vector3.zero, 1.2f, 0.9f, woodM, trim, trim);

            // Bed: frame, mattress, pillow, blanket
            var bed = Node("Bed", room, new Vector3(1.7f, 0.2f, 1.3f));
            bed.AddComponent<BoxCollider>().size = new Vector3(1.1f, 0.4f, 2.1f);
            var b = bed.transform;
            Box("Side Rail", b, new Vector3(-0.53f, 0.05f, 0), new Vector3(0.05f, 0.18f, 2.1f), woodM, wood);
            Box("Side Rail", b, new Vector3(0.53f, 0.05f, 0), new Vector3(0.05f, 0.18f, 2.1f), woodM, wood);
            Box("Slats", b, new Vector3(0, 0.1f, 0), new Vector3(1.02f, 0.04f, 2.04f), woodM, wood * 0.8f);
            foreach (var x in new[] { -0.52f, 0.52f })
            foreach (var z in new[] { -1.03f, 1.03f })
                Box("Leg", b, new Vector3(x, -0.1f, z), new Vector3(0.07f, 0.2f, 0.07f), woodM, wood);
            Box("Headboard", b, new Vector3(0, 0.42f, 1.07f), new Vector3(1.14f, 0.85f, 0.06f), woodM, wood);
            Box("Headboard Cap", b, new Vector3(0, 0.86f, 1.07f), new Vector3(1.2f, 0.05f, 0.1f), woodM, wood * 0.85f);
            Box("Footboard", b, new Vector3(0, 0.22f, -1.07f), new Vector3(1.14f, 0.45f, 0.05f), woodM, wood);
            var sheet = new Color(0.9f, 0.92f, 1f);
            var mattress = Shape("Mattress", room, new Vector3(1.7f, 0.47f, 1.3f), RoundBox(new Vector3(1f, 0.15f, 2f), 0.05f, 0.7f), fabric);
            Theme(mattress, sheet, sheet);
            BoxCol(mattress);
            var pillow = Shape("Pillow", room, new Vector3(1.7f, 0.6f, 2.05f), M("Pillow", () => MeshFactory.Blob(4, 0.05f, 3, 0f, 0.3f)), fabric, new Vector3(-6, 0, 0), new Vector3(0.62f, 0.14f, 0.38f));
            Theme(pillow, Color.white, Color.white);
            pillow.AddComponent<SphereCollider>().radius = 0.5f;
            var blanketColor = new Color(0.35f, 0.4f, 0.8f);
            Theme(Shape("Blanket", room, new Vector3(1.7f, 0.56f, 0.95f), RoundBox(new Vector3(1.08f, 0.05f, 1.3f), 0.022f), fabric), blanketColor, blanketColor);
            Theme(Shape("Blanket Fold", room, new Vector3(1.7f, 0.585f, 1.56f), RoundBox(new Vector3(1.08f, 0.05f, 0.16f), 0.024f), fabric), blanketColor * 1.08f, blanketColor);
            Theme(Shape("Blanket Drape", room, new Vector3(1.18f, 0.43f, 0.95f), RoundBox(new Vector3(0.025f, 0.28f, 1.3f), 0.012f), fabric), blanketColor, blanketColor);
            Theme(Shape("Blanket Drape", room, new Vector3(2.22f, 0.43f, 0.95f), RoundBox(new Vector3(0.025f, 0.28f, 1.3f), 0.012f), fabric), blanketColor, blanketColor);

            // Bedside table, lamp, clock
            Box("Bedside Table", room, new Vector3(0.75f, 0.25f, 2.2f), new Vector3(0.5f, 0.5f, 0.45f), woodM, wood, true);
            Box("Drawer", room, new Vector3(0.75f, 0.36f, 1.97f), new Vector3(0.42f, 0.17f, 0.015f), woodM, wood * 1.1f);
            Theme(Shape("Drawer Knob", room, new Vector3(0.75f, 0.36f, 1.955f), SphereMesh, metal, null, Vector3.one * 0.03f), new Color(0.7f, 0.6f, 0.4f), new Color(0.7f, 0.6f, 0.4f));
            var lampBase = M("Lamp Base", () => MeshFactory.Lathe(new[]
            {
                new Vector2(0, -0.1f), new Vector2(0.07f, -0.1f), new Vector2(0.07f, -0.1f), new Vector2(0.068f, -0.085f), new Vector2(0.03f, -0.075f),
                new Vector2(0.012f, -0.06f), new Vector2(0.01f, 0.06f), new Vector2(0.02f, 0.07f), new Vector2(0.02f, 0.1f), new Vector2(0.02f, 0.1f), new Vector2(0, 0.1f),
            }, 20));
            Theme(Shape("Lamp Base", room, new Vector3(0.88f, 0.6f, 2.28f), lampBase, metal), new Color(0.2f, 0.2f, 0.2f), new Color(0.2f, 0.2f, 0.2f));
            var shade = M("Lamp Shade", () => MeshFactory.Lathe(new[]
            {
                new Vector2(0, -0.08f), new Vector2(0.115f, -0.08f), new Vector2(0.115f, -0.08f), new Vector2(0.07f, 0.08f), new Vector2(0.07f, 0.08f), new Vector2(0, 0.08f),
            }, 28));
            Theme(Shape("Lamp Shade", room, new Vector3(0.88f, 0.78f, 2.28f), shade, glow), new Color(1f, 0.9f, 0.7f), new Color(1f, 0.9f, 0.7f), Themeable.Role.Static, 0.6f, 0.6f);
            var lamp = PointLight("Lamp Light", room, new Vector3(0.88f, 0.9f, 2.2f), new Color(1f, 0.8f, 0.55f), 1.6f, 6f);
            Theme(Shape("Clock", room, new Vector3(0.65f, 0.56f, 2.12f), RoundBox(new Vector3(0.24f, 0.12f, 0.08f), 0.02f), lit), new Color(0.08f, 0.08f, 0.08f), new Color(0.08f, 0.08f, 0.08f));
            var clock = Text("Clock Digits", room, new Vector3(0.65f, 0.56f, 2.075f), Vector3.zero, "23:56", 0.075f, new Color(1f, 0.2f, 0.15f));

            // Desk with legs, chair and books; the note and the firefly jar (morning only) sit on it
            var desk = Node("Desk", room, new Vector3(-1.7f, 0.375f, 2.1f));
            desk.AddComponent<BoxCollider>().size = new Vector3(1.4f, 0.75f, 0.7f);
            Box("Desk Top", desk.transform, new Vector3(0, 0.355f, 0), new Vector3(1.4f, 0.04f, 0.7f), woodM, wood);
            Box("Desk Apron", desk.transform, new Vector3(0, 0.29f, 0.3f), new Vector3(1.3f, 0.1f, 0.02f), woodM, wood * 0.9f);
            foreach (var x in new[] { -0.65f, 0.65f })
            foreach (var z in new[] { -0.3f, 0.3f })
                Box("Desk Leg", desk.transform, new Vector3(x, -0.02f, z), new Vector3(0.05f, 0.71f, 0.05f), woodM, wood);
            var chair = Node("Chair", room, new Vector3(-1.55f, 0, 1.45f), new Vector3(0, 8, 0)).transform;
            chair.gameObject.AddComponent<BoxCollider>().size = new Vector3(0.45f, 0.9f, 0.45f);
            chair.GetComponent<BoxCollider>().center = new Vector3(0, 0.45f, 0);
            Box("Seat", chair, new Vector3(0, 0.45f, 0), new Vector3(0.44f, 0.04f, 0.42f), woodM, wood);
            foreach (var x in new[] { -0.19f, 0.19f })
            foreach (var z in new[] { -0.18f, 0.18f })
                Box("Chair Leg", chair, new Vector3(x, 0.215f, z), new Vector3(0.035f, 0.43f, 0.035f), woodM, wood);
            Box("Chair Back", chair, new Vector3(0, 0.72f, -0.19f), new Vector3(0.42f, 0.32f, 0.03f), woodM, wood);
            Box("Chair Post", chair, new Vector3(-0.19f, 0.66f, -0.19f), new Vector3(0.035f, 0.45f, 0.035f), woodM, wood);
            Box("Chair Post", chair, new Vector3(0.19f, 0.66f, -0.19f), new Vector3(0.035f, 0.45f, 0.035f), woodM, wood);
            Color[] bookColors = { new Color(0.6f, 0.15f, 0.15f), new Color(0.15f, 0.3f, 0.55f), new Color(0.2f, 0.45f, 0.25f), new Color(0.75f, 0.6f, 0.3f) };
            for (int i = 0; i < 4; i++)
                Box("Book", room, new Vector3(-2.2f, 0.77f + i * 0.035f + 0.0175f, 2.25f), new Vector3(0.24f - i * 0.02f, 0.033f, 0.17f), fabric, bookColors[i], false, new Vector3(0, R(-12, 12), 0));

            var note = Node("Note", room, new Vector3(-1.5f, 0.79f, 2f), new Vector3(0, -15, 0));
            Solid(PrimitiveType.Cube, "Paper", note.transform, Vector3.zero, new Vector3(0.21f, 0.01f, 0.3f), new Color(1f, 1f, 0.92f));
            Text("Note Text", note.transform, new Vector3(0, 0.006f, 0), new Vector3(90, 0, 0),
                "FIELD TRIP\nTOMORROW!\nMeet at 8:00\nBring water!", 0.035f, new Color(0.1f, 0.1f, 0.3f));
            var noteGrab = Grabbable<XRGrabInteractable>(note);

            var jar = Node("Firefly Jar", room, new Vector3(-2.1f, 0.85f, 2.1f));
            var lid = M("Jar Lid", () => MeshFactory.Lathe(new[]
            {
                new Vector2(0, -0.012f), new Vector2(0.062f, -0.012f), new Vector2(0.062f, -0.012f), new Vector2(0.064f, 0.01f), new Vector2(0.055f, 0.014f), new Vector2(0, 0.014f),
            }, 24));
            Theme(Shape("Jar Lid", jar.transform, new Vector3(0, 0.1f, 0), lid, metal), new Color(0.6f, 0.5f, 0.3f), new Color(0.6f, 0.5f, 0.3f));
            var glass = M("Jar Glass", () => MeshFactory.Lathe(new[]
            {
                new Vector2(0, -0.09f), new Vector2(0.052f, -0.09f), new Vector2(0.06f, -0.08f), new Vector2(0.06f, 0.05f), new Vector2(0.05f, 0.075f), new Vector2(0.05f, 0.09f),
            }, 24));
            Shape("Jar Glass", jar.transform, Vector3.zero, glass, transparent);
            var jarFly = Raw(PrimitiveType.Sphere, "Firefly", jar.transform, new Vector3(0, 0, 0), Vector3.one * 0.035f, glow);
            var jarFirefly = jarFly.AddComponent<Firefly>();
            jarFirefly.catchable = false;
            jarFirefly.wanderRadius = 0.03f;
            jarFirefly.speed = 0.05f;
            PointLight("Firefly Light", jarFly.transform, Vector3.zero, new Color(1f, 0.9f, 0.4f), 0.5f, 1.5f);

            // Backpack and boots by the door
            var packColor = new Color(0.2f, 0.45f, 0.3f);
            var pack = Shape("Backpack", room, new Vector3(-2.15f, 0.23f, -2.2f), RoundBox(new Vector3(0.35f, 0.45f, 0.22f), 0.07f, 0.6f), fabric, new Vector3(-6, 15, 0));
            Theme(pack, packColor, packColor);
            BoxCol(pack);
            Theme(Shape("Pocket", pack.transform, new Vector3(0, -0.07f, 0.12f), RoundBox(new Vector3(0.26f, 0.2f, 0.07f), 0.03f), fabric), packColor * 0.85f, packColor);
            Theme(Shape("Flap", pack.transform, new Vector3(0, 0.2f, 0.01f), RoundBox(new Vector3(0.34f, 0.07f, 0.24f), 0.03f), fabric), packColor * 0.9f, packColor);
            foreach (var x in new[] { -0.09f, 0.09f })
                Theme(Shape("Strap", pack.transform, new Vector3(x, 0.02f, -0.12f), RoundBox(new Vector3(0.05f, 0.38f, 0.025f), 0.01f), fabric), new Color(0.12f, 0.12f, 0.12f), new Color(0.12f, 0.12f, 0.12f));
            var leather = new Color(0.3f, 0.2f, 0.12f);
            foreach (var x in new[] { -1.6f, -1.45f })
            {
                var boot = Node("Boot", room, new Vector3(x, 0, -2.3f), new Vector3(0, R(-10, 10), 0)).transform;
                boot.gameObject.AddComponent<BoxCollider>().size = new Vector3(0.11f, 0.2f, 0.28f);
                boot.GetComponent<BoxCollider>().center = new Vector3(0, 0.1f, 0);
                Theme(Shape("Sole", boot, new Vector3(0, 0.012f, 0), RoundBox(new Vector3(0.105f, 0.024f, 0.28f), 0.01f), fabric), new Color(0.08f, 0.07f, 0.06f), new Color(0.08f, 0.07f, 0.06f));
                Theme(Shape("Foot", boot, new Vector3(0, 0.055f, 0.01f), RoundBox(new Vector3(0.1f, 0.07f, 0.27f), 0.034f), fabric), leather, leather);
                Theme(Shape("Shaft", boot, new Vector3(0, 0.12f, -0.07f), RoundBox(new Vector3(0.1f, 0.18f, 0.12f), 0.03f), fabric), leather * 0.9f, leather);
            }

            var sunGo = Node("Morning Sun", null, new Vector3(0, 3, 0), new Vector3(35, 200, 0));
            var sun = sunGo.AddComponent<Light>();
            sun.type = LightType.Directional;
            sun.intensity = 1.1f;
            sun.color = new Color(1f, 0.95f, 0.85f);
            sun.enabled = false;

            PlaceRig(rigPrefab, new Vector3(-0.8f, 0f, -1.2f), 0f);

            var systems = Node("Game Systems", null, Vector3.zero);
            systems.AddComponent<PlayerRig>();
            systems.AddComponent<WitchAvatar>();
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

        const float GroundSize = 260f, NorthEdge = 98f, WaterLevel = -0.12f, RiverBed = -0.6f;
        const int TreeVariants = 10, BushVariants = 6, TuftVariants = 6, FlowerVariants = 4, RockVariants = 6, AnimalVariants = 3;

        static float Smooth(float a, float b, float x) => Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(a, b, x));

        /// <summary>
        /// Ground height. The play area is nearly flat (animals walk at y = 0); the river cuts a
        /// channel, and hills rise beyond the boundary walls so the edge of the world is hidden.
        /// </summary>
        static float GroundHeight(float x, float z)
        {
            float h = Noise.Fbm3(new Vector3(x * 0.07f, 0.5f, z * 0.07f), 3, 7) * 0.08f;
            float hill = Smooth(0f, 60f, OutsidePlay(x, z));
            h += hill * hill * (8f + 5f * Noise.Fbm3(new Vector3(x * 0.03f, 1.5f, z * 0.03f), 3, 8));
            float river = Smooth(4.2f, 2.4f, RiverDist(x, z));
            return Mathf.Lerp(h, RiverBed, river);
        }

        /// <summary>Metres beyond the flat play area (which ends a little inside the boundary walls).</summary>
        static float OutsidePlay(float x, float z) => Mathf.Max(Mathf.Abs(x) - 60f, z > 0f ? z - (NorthEdge - 4f) : -z - 60f);

        static float GroundOcclusion(float x, float z)
        {
            float ao = 1f;
            // A trodden path from the start to the cottage, and wet, darker river banks.
            if (z > -3f && z < 40f) ao -= 0.22f * Smooth(1.6f, 0.3f, Mathf.Abs(x + Mathf.Sin(z * 0.15f) * 0.6f)) * Smooth(-3f, 1f, z);
            ao -= 0.25f * Smooth(5f, 3.2f, RiverDist(x, z));
            return ao;
        }

        /// <summary>
        /// Centre line of the river. It runs straight under the bridge (zero offset and zero slope there)
        /// and meanders in S-bends north and south of it.
        /// </summary>
        static float RiverX(float z)
        {
            float d = z - BridgePos.z;
            float s = Mathf.Sin(0.042f * d);
            return BridgePos.x + 10f * s * s * s - 3f * (1f - Mathf.Cos(0.1f * d));
        }

        static float RiverSlope(float z) => (RiverX(z + 0.5f) - RiverX(z - 0.5f));

        /// <summary>Horizontal distance from a point to the river's centre line.</summary>
        static float RiverDist(float x, float z)
        {
            float slope = RiverSlope(z);
            return Mathf.Abs(x - RiverX(z)) / Mathf.Sqrt(1f + slope * slope);
        }

        static Vector3 OnGround(Vector3 p) => new Vector3(p.x, GroundHeight(p.x, p.z), p.z);

        static void BuildForest(GameObject rigPrefab)
        {
            NewScene();
            BeginMeshes(MeshDir + "/Forest Meshes.asset");
            RenderSettings.skybox = null;
            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat;
            RenderSettings.ambientLight = new Color(0.12f, 0.12f, 0.19f);
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.Exponential;
            RenderSettings.fogDensity = 0.05f;
            RenderSettings.fogColor = new Color(0.04f, 0.045f, 0.08f);

            var world = Node("Forest", null, Vector3.zero).transform;

            var groundMesh = M("Ground", () => MeshFactory.Terrain(GroundSize, 208, GroundHeight, GroundOcclusion));
            var ground = Shape("Ground", world, Vector3.zero, groundMesh, S(Mat.Ground));
            Theme(ground, GroundNight, GroundDream, Themeable.Role.Ground);
            ground.AddComponent<MeshCollider>().sharedMesh = groundMesh;
            MakeTeleportable(ground);
            // Boundary walls. The north wall sits past the stone circle (z = 85) so it can be reached.
            float midZ = (NorthEdge - 78f) / 2f, lenZ = NorthEdge + 78f + 2f;
            Collider("Boundary", world, new Vector3(-78, 2, midZ), new Vector3(1, 8, lenZ));
            Collider("Boundary", world, new Vector3(78, 2, midZ), new Vector3(1, 8, lenZ));
            Collider("Boundary", world, new Vector3(0, 2, -78), new Vector3(160, 8, 1));
            Collider("Boundary", world, new Vector3(0, 2, NorthEdge), new Vector3(160, 8, 1));

            var sunGo = Node("Moon / Sun", null, new Vector3(0, 10, 0), new Vector3(45, -30, 0));
            var sun = sunGo.AddComponent<Light>();
            sun.type = LightType.Directional;
            sun.intensity = 0.25f;
            sun.color = new Color(0.4f, 0.45f, 0.8f);
            sun.shadows = LightShadows.None;

            BuildRiver(world);
            var cottage = BuildCottage(world);
            BuildSites(world);
            BuildIngredients(world);

            var crow = MakeTree(world, CrowTreePos, 5f, true);
            crow.name = "Crow Tree";
            var crowTree = crow.AddComponent<CrowTree>();
            crowTree.canopy = crow.transform.Find("Canopy");

            foreach (var p in BushPositions) MakeBush(world, p);

            int placed = 0;
            for (int tries = 0; tries < 3000 && placed < 230; tries++)
            {
                var p = new Vector3(R(-75, 75), 0, R(-75, 75));
                if (Blocked(p)) continue;
                MakeTree(world, p, R(3f, 5.5f), false);
                placed++;
            }
            // Trees on the hills outside the boundary, so the forest seems to go on.
            for (int i = 0, tries = 0; i < 130 && tries < 4000; tries++)
            {
                var p = new Vector3(R(-120, 120), 0, R(-120, 125));
                if (OutsidePlay(p.x, p.z) < 21f || RiverDist(p.x, p.z) < 6f) continue;
                MakeTree(world, p, R(3.5f, 6f), false);
                i++;
            }
            for (int i = 0, tries = 0; i < 90 && tries < 2000; tries++)
            {
                var p = new Vector3(R(-60, 60), 0, R(-50, 90));
                if (RiverDist(p.x, p.z) < 5f) continue;
                MakeFlower(world, p);
                i++;
            }
            var grass = Node("Grass", world, Vector3.zero).transform;
            for (int i = 0, tries = 0; i < 1200 && tries < 10000; tries++)
            {
                var p = new Vector3(R(-70, 70), 0, R(-60, 92));
                if (RiverDist(p.x, p.z) < 4.5f || p.magnitude < 2.5f) continue;
                if (Mathf.Abs(p.x - CottagePos.x) < 4.6f && Mathf.Abs(p.z - CottagePos.z) < 3.6f) continue;
                MakeTuft(grass, p);
                i++;
            }
            BuildDebris(world);

            Vector3[] animals = { new Vector3(-8, 0, 15), new Vector3(10, 0, 26), new Vector3(-15, 0, 40), new Vector3(20, 0, 60), new Vector3(-5, 0, 70), new Vector3(14, 0, 9) };
            foreach (var a in animals) MakeCreature(world, a);

            Vector3[] rocks = { new Vector3(2.5f, 0, 5), new Vector3(-3, 0, 19), new Vector3(6, 0, 35), new Vector3(-6, 0, 46), new Vector3(-21, 0, 33), new Vector3(29, 0, 53), new Vector3(9, 0, 80), new Vector3(-1.5f, 0, 62) };
            for (int i = 0; i < rocks.Length; i++)
            {
                var rock = Prim(PrimitiveType.Sphere, "Levitating Rock", world, OnGround(rocks[i]) + Vector3.up * 0.2f, new Vector3(0.8f, 0.5f, 0.7f), StoneNight, new Color(0.75f, 0.7f, 1f), surface: S(Mat.Stone));
                rock.GetComponent<MeshFilter>().sharedMesh = RockMesh(i);
                rock.transform.localEulerAngles = new Vector3(0, R(0, 360), 0);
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
            systems.AddComponent<WitchAvatar>();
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
            if (RiverDist(p.x, p.z) < 5f) return true;                                     // river
            if (Vector3.Distance(p, BridgePos) < 9f) return true;
            if (Vector3.Distance(p, HollowTreePos) < 8f) return true;
            if (Vector3.Distance(p, StoneCirclePos) < 9f) return true;
            if (Vector3.Distance(p, CrowTreePos) < 3f) return true;
            foreach (var b in BushPositions) if (Vector3.Distance(p, b) < 3f) return true;
            return false;
        }

        static Mesh RockMesh(int i) => M($"Rock {i % RockVariants}", () => MeshFactory.Rock(i % RockVariants + 1));

        static MeshFactory.TreeParts TreeParts(int v)
        {
            // Cache the measurements alongside the meshes.
            if (!treeParts.TryGetValue(v, out var parts))
            {
                parts = MeshFactory.Tree(100 + v);
                treeParts[v] = parts;
            }
            return parts;
        }
        static readonly Dictionary<int, MeshFactory.TreeParts> treeParts = new Dictionary<int, MeshFactory.TreeParts>();

        static GameObject MakeTree(Transform parent, Vector3 pos, float height, bool canopyCollider)
        {
            int v = rng.Next(TreeVariants);
            var parts = TreeParts(v);
            float s = height / parts.height;
            var root = Node("Tree", parent, OnGround(pos), new Vector3(R(-4, 4), R(0, 360), R(-4, 4)));
            root.transform.localScale = Vector3.one * s;

            var trunk = Shape("Trunk", root.transform, Vector3.zero, M($"Tree Trunk {v}", () => parts.trunk), S(Mat.Bark));
            Theme(trunk, TrunkNight, TrunkDream, Themeable.Role.Trunk);
            var cap = trunk.AddComponent<CapsuleCollider>();
            cap.radius = parts.trunkRadius * 1.1f;
            cap.height = parts.height;
            cap.center = new Vector3(0, parts.height / 2f, 0);

            var canopy = Shape("Canopy", root.transform, Vector3.zero, M($"Tree Canopy {v}", () => parts.canopy), S(Mat.Foliage));
            Theme(canopy, LeafNight, LeafDream, Themeable.Role.Foliage);
            if (canopyCollider)
            {
                var sc = canopy.AddComponent<SphereCollider>();
                sc.center = parts.canopyCenter;
                sc.radius = parts.canopyRadius;
            }
            var sway = root.AddComponent<Swayer>();
            sway.trunk = trunk.transform;
            return root;
        }

        static void MakeBush(Transform parent, Vector3 pos)
        {
            var root = Node("Hiding Bush", parent, OnGround(pos), new Vector3(0, R(0, 360), 0));
            int v = rng.Next(BushVariants);
            var leaves = Shape("Leaves", root.transform, Vector3.zero, M($"Bush {v}", () => MeshFactory.Bush(200 + v)), S(Mat.Foliage));
            Theme(leaves, new Color(0.035f, 0.07f, 0.05f), new Color(0.35f, 0.85f, 0.55f), Themeable.Role.Foliage);
            for (int i = 0; i < 3; i++)
            {
                float a = R(0, Mathf.PI * 2);
                MakeTuft(root.transform, new Vector3(Mathf.Cos(a) * 1.05f, 0, Mathf.Sin(a) * 0.85f), true);
            }
            root.AddComponent<HidingSpot>();
        }

        static void MakeTuft(Transform parent, Vector3 pos, bool local = false)
        {
            int v = rng.Next(TuftVariants);
            var p = local ? pos : OnGround(pos);
            var tuft = Shape("Grass", parent, p, M($"Grass Tuft {v}", () => MeshFactory.GrassTuft(300 + v)), S(Mat.Grass), new Vector3(0, R(0, 360), 0), Vector3.one * R(0.8f, 1.35f));
            Theme(tuft, new Color(0.03f, 0.045f, 0.03f), new Color(0.35f, 0.82f, 0.42f), Themeable.Role.Foliage);
        }

        static void MakeFlower(Transform parent, Vector3 pos)
        {
            var root = Node("Flower", parent, OnGround(pos), new Vector3(0, R(0, 360), 0));
            int v = rng.Next(FlowerVariants);
            var stem = Shape("Stem", root.transform, Vector3.zero, M($"Flower Stem {v}", () => MeshFactory.FlowerStem(400 + v)), S(Mat.Grass));
            Theme(stem, new Color(0.03f, 0.04f, 0.03f), new Color(0.3f, 0.8f, 0.4f));
            Color petal = Color.HSVToRGB(R(0.5f, 1f) % 1f, 0.45f, 1f);
            var blossom = Shape("Blossom", root.transform, new Vector3(0, 0.3f, 0), M($"Blossom {v}", () => MeshFactory.Blossom(500 + v, 5 + v % 3)), glow);
            Theme(blossom, new Color(0.04f, 0.04f, 0.05f), petal, Themeable.Role.Flower, 0f, 0.7f);
            root.AddComponent<Swayer>().degrees = 15f;
        }

        static void MakeCreature(Transform parent, Vector3 pos)
        {
            var root = Node("Forest Animal", parent, pos, new Vector3(0, R(0, 360), 0));
            Color night = new Color(0.035f, 0.035f, 0.045f);
            Color dream = Color.HSVToRGB(R(0f, 1f), 0.25f, 1f);
            int v = rng.Next(AnimalVariants);
            Theme(Shape("Body", root.transform, Vector3.zero, M($"Hare {v}", () => MeshFactory.Hare(600 + v)), S(Mat.Fur)), night, dream);
            Color eyeNight = new Color(1f, 0.08f, 0.05f), eyeDream = new Color(0.1f, 0.15f, 0.3f);
            Prim(PrimitiveType.Sphere, "Eye L", root.transform, new Vector3(-0.07f, 0.405f, 0.305f), Vector3.one * 0.04f, eyeNight, eyeDream, Themeable.Role.Static, false, null, true, 3f, 0.3f);
            Prim(PrimitiveType.Sphere, "Eye R", root.transform, new Vector3(0.07f, 0.405f, 0.305f), Vector3.one * 0.04f, eyeNight, eyeDream, Themeable.Role.Static, false, null, true, 3f, 0.3f);
            root.AddComponent<Creature>();
        }

        /// <summary>Scattered rocks, fallen logs and stumps.</summary>
        static void BuildDebris(Transform world)
        {
            var debris = Node("Rocks and Logs", world, Vector3.zero).transform;
            for (int i = 0, tries = 0; i < 45 && tries < 2000; tries++)
            {
                var p = new Vector3(R(-72, 72), 0, R(-70, 95));
                if (Blocked(p)) continue;
                float s = R(0.3f, 1.4f);
                var rock = Shape("Rock", debris, OnGround(p) + Vector3.up * s * 0.12f, RockMesh(rng.Next(RockVariants)), S(Mat.Stone),
                    new Vector3(R(-10, 10), R(0, 360), R(-10, 10)), new Vector3(s * R(0.9f, 1.4f), s * R(0.5f, 0.8f), s));
                Theme(rock, StoneNight, StoneDream * 0.85f);
                if (s > 0.6f) rock.AddComponent<SphereCollider>().radius = 0.45f;
                i++;
            }
            var logMesh = M("Fallen Log", () =>
            {
                var path = new List<Vector3>();
                for (int k = 0; k <= 8; k++) path.Add(new Vector3(0, Noise.Perlin3(new Vector3(k * 0.4f, 0, 0), 9) * 0.08f, -1.6f + k * 0.4f));
                return MeshFactory.Tube(path, (t, a) => 0.24f * (1f + 0.07f * Noise.Perlin3(new Vector3(Mathf.Cos(a) * 3, t * 10, Mathf.Sin(a) * 3), 4)), 12,
                    p => Mathf.Lerp(0.45f, 1f, Smooth(-0.24f, 0.2f, p.y)));
            });
            var stumpMesh = M("Stump", () =>
            {
                var path = new List<Vector3> { new Vector3(0, -0.15f, 0), new Vector3(0, 0.1f, 0), new Vector3(0, 0.3f, 0), new Vector3(0.02f, 0.5f, 0) };
                return MeshFactory.Tube(path, (t, a) => 0.3f * (1f + Smooth(0.4f, 0f, t) * 0.5f * Mathf.Pow(Mathf.Abs(Mathf.Sin(a * 2.5f)), 3f)), 14,
                    p => Mathf.Lerp(0.4f, 1f, Smooth(-0.15f, 0.4f, p.y)), false, true);
            });
            for (int i = 0, tries = 0; i < 14 && tries < 1000; tries++)
            {
                var p = new Vector3(R(-70, 70), 0, R(-65, 92));
                if (Blocked(p)) continue;
                bool stump = i % 3 == 0;
                var go = Shape(stump ? "Stump" : "Fallen Log", debris, OnGround(p) + (stump ? Vector3.zero : Vector3.up * 0.16f), stump ? stumpMesh : logMesh, S(Mat.Bark),
                    new Vector3(stump ? 0 : R(-4, 4), R(0, 360), 0), Vector3.one * R(0.8f, 1.2f));
                Theme(go, TrunkNight, TrunkDream, Themeable.Role.Trunk);
                BoxCol(go);
                i++;
            }
        }

        static void BuildRiver(Transform world)
        {
            var river = Node("River", world, Vector3.zero).transform;

            // Water surface: a ribbon that follows the winding centre line.
            var waterMesh = M("River Water", () =>
            {
                var mb = new MeshBuilder();
                const float halfWidth = 3.8f, step = 1.5f;
                int rows = Mathf.CeilToInt(GroundSize / step);
                for (int i = 0; i <= rows; i++)
                {
                    float z = -GroundSize / 2f + i * step;
                    var tangent = new Vector3(RiverSlope(z), 0f, 1f).normalized;
                    var across = new Vector3(tangent.z, 0f, -tangent.x);
                    var c = new Vector3(RiverX(z), WaterLevel, z);
                    mb.Add(c - across * halfWidth, Vector3.up);
                    mb.Add(c + across * halfWidth, Vector3.up);
                    if (i > 0) mb.Quad(i * 2 - 2, i * 2 - 1, i * 2 + 1, i * 2);
                }
                return mb;
            });
            Theme(Shape("Water", river, Vector3.zero, waterMesh, S(Mat.Water)),
                new Color(0.02f, 0.03f, 0.07f), new Color(0.35f, 0.8f, 1f), Themeable.Role.Water, 0.05f, 0.35f);

            // Invisible banks along both sides of the curve, open at the bridge, so the player crosses on the bridge.
            foreach (var (from, to) in new[] { (-80f, BridgePos.z - 4f), (BridgePos.z + 4f, NorthEdge + 2f) })
            {
                int segments = Mathf.CeilToInt((to - from) / 3f);
                float len = (to - from) / segments;
                for (int i = 0; i < segments; i++)
                {
                    float z = from + (i + 0.5f) * len;
                    var tangent = new Vector3(RiverSlope(z), 0f, 1f).normalized;
                    var across = new Vector3(tangent.z, 0f, -tangent.x);
                    float yaw = Mathf.Atan2(tangent.x, tangent.z) * Mathf.Rad2Deg;
                    float segLen = len / tangent.z + 0.4f;
                    foreach (float side in new[] { -3.2f, 3.2f })
                        Collider("Bank", river, new Vector3(RiverX(z), 1.5f, z) + across * side, new Vector3(0.3f, 3f, segLen), new Vector3(0, yaw, 0));
                }
            }
            // Stones along the banks
            for (int i = 0; i < 30; i++)
            {
                float z = R(-60, 92);
                if (Mathf.Abs(z - BridgePos.z) < 3f) continue;
                float side = rng.NextDouble() < 0.5 ? -1 : 1;
                float x = RiverX(z) + side * R(2.6f, 4f);
                float s = R(0.25f, 0.7f);
                var stone = Shape("River Stone", river, new Vector3(x, GroundHeight(x, z) + s * 0.1f, z), RockMesh(rng.Next(RockVariants)), S(Mat.Stone),
                    new Vector3(0, R(0, 360), 0), new Vector3(s * 1.3f, s * 0.6f, s));
                Theme(stone, StoneNight, StoneDream * 0.8f);
            }

            var bridge = Node("Bridge", world, BridgePos).transform;
            Color woodN = new Color(0.12f, 0.08f, 0.06f), woodD = new Color(0.85f, 0.65f, 0.45f);
            var woodM = S(Mat.Wood);
            var deck = Collider("Deck", bridge, new Vector3(0, 0.12f, 0), new Vector3(8.5f, 0.2f, 2.4f));
            MakeTeleportable(deck);
            for (int i = 0; i < 17; i++)
            {
                float x = -4f + i * 0.5f;
                float shade = R(0.85f, 1.15f);
                Box("Plank", bridge, new Vector3(x, 0.19f + R(-0.008f, 0.008f), R(-0.04f, 0.04f)), new Vector3(0.46f, 0.06f, 2.4f), woodM, woodN * shade, woodD * shade,
                    false, new Vector3(0, R(-1.5f, 1.5f), R(-1f, 1f)));
            }
            Box("Stringer", bridge, new Vector3(0, 0.06f, 0.95f), new Vector3(8.7f, 0.18f, 0.16f), woodM, woodN, woodD);
            Box("Stringer", bridge, new Vector3(0, 0.06f, -0.95f), new Vector3(8.7f, 0.18f, 0.16f), woodM, woodN, woodD);
            Box("Rail", bridge, new Vector3(0, 0.75f, 1.15f), new Vector3(8.5f, 0.08f, 0.08f), woodM, woodN, woodD, true);
            Box("Rail", bridge, new Vector3(0, 0.75f, -1.15f), new Vector3(8.5f, 0.08f, 0.08f), woodM, woodN, woodD, true);
            for (int i = -2; i <= 2; i++)
            {
                Box("Post", bridge, new Vector3(i * 2f, 0.45f, 1.15f), new Vector3(0.1f, 0.7f, 0.1f), woodM, woodN, woodD, true);
                Box("Post", bridge, new Vector3(i * 2f, 0.45f, -1.15f), new Vector3(0.1f, 0.7f, 0.1f), woodM, woodN, woodD, true);
            }
            foreach (var x in new[] { -3.1f, 3.1f })
            foreach (var z in new[] { -0.95f, 0.95f })
                Box("Pile", bridge, new Vector3(x, -0.25f, z), new Vector3(0.16f, 0.7f, 0.16f), woodM, woodN * 0.8f, woodD * 0.8f);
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
            // 1. The cursed toad under the river bridge, on the bank by the water
            var frogPos = BridgePos + new Vector3(3.9f, 0, 1.6f);
            var frogSite = MakeSite(world, "Cursed Site - River Bridge", frogPos,
                "river bridge", "Look beneath where you cross the water. Follow the river to the bridge.");
            var frog = Node("Cursed Frog", frogSite.transform, new Vector3(0, GroundHeight(frogPos.x, frogPos.z), 0), new Vector3(0, 30, 0)).transform;
            Color frogN = new Color(0.12f, 0.03f, 0.12f), frogD = new Color(0.4f, 0.95f, 0.35f);
            var body = Shape("Body", frog, Vector3.zero, M("Toad", () => MeshFactory.Toad(7)), glow);
            Theme(body, frogN, frogD, Themeable.Role.Static, 0.6f, 0.2f);
            var fc = body.AddComponent<SphereCollider>();
            fc.center = new Vector3(0, 0.17f, 0);
            fc.radius = 0.28f;
            Prim(PrimitiveType.Sphere, "Eye L", frog, new Vector3(-0.12f, 0.34f, -0.16f), Vector3.one * 0.1f, new Color(1f, 0.1f, 0.1f), Color.white, Themeable.Role.Static, false, null, true, 2f, 0.3f);
            Prim(PrimitiveType.Sphere, "Eye R", frog, new Vector3(0.12f, 0.34f, -0.16f), Vector3.one * 0.1f, new Color(1f, 0.1f, 0.1f), Color.white, Themeable.Role.Static, false, null, true, 2f, 0.3f);
            frogSite.cursedObject = frog;

            // 2. The hollow tree
            var treeSite = MakeSite(world, "Cursed Site - Hollow Tree", HollowTreePos, "hollow tree",
                "The oldest tree remembers. Find the giant tree with a glowing heart.");
            var giant = Shape("Giant Trunk", treeSite.transform, Vector3.zero, M("Giant Trunk", () => MeshFactory.GiantTrunk(77)), S(Mat.Bark));
            Theme(giant, TrunkNight, TrunkDream, Themeable.Role.Trunk);
            var gc = giant.AddComponent<CapsuleCollider>();
            gc.radius = 1.3f; gc.height = 7f; gc.center = new Vector3(0, 3.5f, 0);
            var giantCanopy = Shape("Canopy", treeSite.transform, new Vector3(0, 7.9f, 0), M("Giant Canopy", () => MeshFactory.Clusters(78, 7, 2.6f, 1.7f, 0.35f)), S(Mat.Foliage));
            Theme(giantCanopy, LeafNight, LeafDream, Themeable.Role.Foliage);
            var hollow = Shape("Hollow Heart", treeSite.transform, new Vector3(0, 1.6f, -0.85f), M("Heart", () => MeshFactory.Blob(12, 0.12f, 2, 0f, 0.2f)), glow, null, new Vector3(0.85f, 1.25f, 0.4f));
            Theme(hollow, new Color(0.5f, 0.05f, 0.6f), new Color(1f, 0.85f, 0.4f), Themeable.Role.Static, 2.5f, 1.2f);
            treeSite.cursedObject = hollow.transform;

            // 3. The stone circle
            var stoneSite = MakeSite(world, "Cursed Site - Stone Circle", StoneCirclePos, "stone circle",
                "Where the stones stand in a circle, the fog is thickest. Go far past the cottage.");
            var stoneM = S(Mat.Stone);
            for (int i = 0; i < 8; i++)
            {
                float a = i * 45f * Mathf.Deg2Rad;
                var size = new Vector3(R(0.8f, 1f), R(1.9f, 2.5f), R(0.45f, 0.6f));
                int seed = i;
                var stone = Shape("Standing Stone", stoneSite.transform, new Vector3(Mathf.Sin(a) * 4.5f, size.y / 2f - 0.08f, Mathf.Cos(a) * 4.5f),
                    M($"Standing Stone {i}", () => MeshFactory.StandingStone(size, 900 + seed)), stoneM, new Vector3(R(-4, 4), i * 45f, R(-5, 5)));
                Theme(stone, StoneNight, StoneDream);
                BoxCol(stone);
            }
            var altar = Shape("Altar", stoneSite.transform, new Vector3(0, 0.43f, 0), M("Altar", () => MeshFactory.StandingStone(new Vector3(1.2f, 0.9f, 0.8f), 950, 0.95f)), stoneM);
            Theme(altar, StoneNight, StoneDream);
            BoxCol(altar);
            var crystal = Shape("Cursed Crystal", stoneSite.transform, new Vector3(0, 1.7f, 0), M("Crystal", () => MeshFactory.Crystal(5)), glow);
            Theme(crystal, new Color(0.45f, 0.05f, 0.6f), new Color(0.6f, 0.95f, 1f), Themeable.Role.Static, 2.5f, 1.2f);
            stoneSite.cursedObject = crystal.transform;
        }

        static void BuildIngredients(Transform world)
        {
            // Frost flower (winter), on a rock by the river
            var flowerRock = Prim(PrimitiveType.Sphere, "Flower Rock", world, new Vector3(-25.5f, 0.2f, 22f), new Vector3(0.9f, 0.6f, 0.8f), new Color(0.3f, 0.3f, 0.35f), new Color(0.3f, 0.3f, 0.35f), surface: S(Mat.Stone));
            flowerRock.GetComponent<MeshFilter>().sharedMesh = RockMesh(2);
            var frost = Node("Ingredient - Frost Flower", world, new Vector3(-25.5f, 0.55f, 22f));
            Color ice = new Color(0.75f, 0.9f, 1f);
            Theme(Shape("Stem", frost.transform, new Vector3(0, -0.12f, 0), M("Frost Stem", () => MeshFactory.FlowerStem(41)), S(Mat.Grass), null, new Vector3(1f, 0.95f, 1f)), ice, ice);
            Theme(Shape("Petals", frost.transform, new Vector3(0, 0.17f, 0), M("Frost Petals", () => MeshFactory.Blossom(42, 8, 0.07f)), glow), ice, ice, Themeable.Role.Static, 1.2f, 1.2f);
            var fc = frost.AddComponent<SphereCollider>();
            fc.center = new Vector3(0, 0.15f, 0);
            fc.radius = 0.12f;
            var frostIng = Grabbable<Ingredient>(frost);
            frostIng.displayName = "frost flower"; frostIng.season = Season.Winter; frostIng.color = ice;

            // Golden leaf (autumn), at the hollow tree
            Color gold = new Color(1f, 0.75f, 0.2f);
            var leaf = Node("Ingredient - Golden Leaf", world, HollowTreePos + new Vector3(-1.6f, 1.1f, -1.6f));
            var leafMesh = M("Golden Leaf", () =>
            {
                var mb = MeshFactory.Blade(0.22f, t => 0.15f * Mathf.Pow(Mathf.Max(0f, Mathf.Sin(Mathf.PI * Mathf.Min(1f, t * 0.9f + 0.1f))), 0.7f), 8, 0.5f, 0.15f, 0.8f);
                var stalk = MeshFactory.Tube(new List<Vector3> { new Vector3(0, -0.05f, 0), new Vector3(0, 0.01f, 0) }, (t, a) => 0.004f, 5);
                mb.Append(stalk, Matrix4x4.identity);
                var flat = new MeshBuilder();
                flat.Append(mb, new Vector3(0, 0, -0.1f), Quaternion.Euler(90, 0, 0), Vector3.one);
                return flat;
            });
            Theme(Shape("Leaf", leaf.transform, Vector3.zero, leafMesh, glow, new Vector3(0, 0, 20)), gold, gold, Themeable.Role.Static, 1.2f, 1.2f);
            var lc = leaf.AddComponent<SphereCollider>();
            lc.radius = 0.12f;
            var leafIng = Grabbable<Ingredient>(leaf);
            leafIng.displayName = "golden leaf"; leafIng.season = Season.Autumn; leafIng.color = gold;

            // Morning dew (spring), on the altar of the stone circle
            Color dew = new Color(0.5f, 1f, 0.95f);
            var drop = Node("Ingredient - Morning Dew", world, StoneCirclePos + new Vector3(0.35f, 1.05f, -0.2f));
            var dropMesh = M("Dew Drop", () =>
            {
                var profile = new List<Vector2>();
                for (int i = 0; i <= 12; i++)
                {
                    float t = i / 12f;
                    float y = Mathf.Lerp(-0.05f, 0.075f, t);
                    float r = 0.05f * Mathf.Sin(Mathf.PI * Mathf.Pow(t, 0.75f)) * (1f - 0.3f * t);
                    profile.Add(new Vector2(r, y));
                }
                profile[0] = new Vector2(0, -0.05f);
                profile[12] = new Vector2(0, 0.075f);
                return MeshFactory.Lathe(profile, 20);
            });
            Theme(Shape("Dew Drop", drop.transform, Vector3.zero, dropMesh, glow), dew, dew, Themeable.Role.Static, 1.5f, 1.5f);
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
            Color beamN = new Color(0.05f, 0.04f, 0.035f), beamD = new Color(0.5f, 0.33f, 0.2f);
            Material plaster = S(Mat.Plaster), woodM = S(Mat.Wood), planks = S(Mat.Planks), masonry = S(Mat.Masonry), roofM = S(Mat.Roof), metal = S(Mat.Metal);

            var floor = Box("Floor", t, new Vector3(0, 0.05f, 0), new Vector3(8, 0.1f, 6), planks, woodN, woodD, true);
            MakeTeleportable(floor);
            Box("Back Wall", t, new Vector3(0, 1.5f, 3f), new Vector3(8, 3, 0.25f), plaster, wallN, wallD, true);
            Box("Left Wall", t, new Vector3(-4f, 1.5f, 0), new Vector3(0.25f, 3, 6), plaster, wallN, wallD, true);
            Box("Right Wall", t, new Vector3(4f, 1.5f, 0), new Vector3(0.25f, 3, 6), plaster, wallN, wallD, true);
            Box("Front Wall L", t, new Vector3(-2.35f, 1.5f, -3f), new Vector3(3.3f, 3, 0.25f), plaster, wallN, wallD, true);
            Box("Front Wall R", t, new Vector3(2.35f, 1.5f, -3f), new Vector3(3.3f, 3, 0.25f), plaster, wallN, wallD, true);
            Box("Lintel", t, new Vector3(0, 2.6f, -3f), new Vector3(1.4f, 0.8f, 0.25f), plaster, wallN, wallD, true);
            Box("Ceiling", t, new Vector3(0, 3.02f, 0), new Vector3(8, 0.05f, 6), planks, woodN, woodD);

            // Stone plinth, step and timber frame
            Box("Plinth Back", t, new Vector3(0, 0.12f, 3.04f), new Vector3(8.4f, 0.45f, 0.36f), masonry, StoneNight, StoneDream);
            Box("Plinth Left", t, new Vector3(-4.04f, 0.12f, 0), new Vector3(0.36f, 0.45f, 6.4f), masonry, StoneNight, StoneDream);
            Box("Plinth Right", t, new Vector3(4.04f, 0.12f, 0), new Vector3(0.36f, 0.45f, 6.4f), masonry, StoneNight, StoneDream);
            Box("Plinth Front", t, new Vector3(-2.4f, 0.12f, -3.04f), new Vector3(3.6f, 0.45f, 0.36f), masonry, StoneNight, StoneDream);
            Box("Plinth Front", t, new Vector3(2.4f, 0.12f, -3.04f), new Vector3(3.6f, 0.45f, 0.36f), masonry, StoneNight, StoneDream);
            Box("Door Step", t, new Vector3(0, 0.06f, -3.35f), new Vector3(1.5f, 0.14f, 0.5f), masonry, StoneNight, StoneDream);
            foreach (var x in new[] { -4.02f, 4.02f })
            foreach (var z in new[] { -3.02f, 3.02f })
                Box("Corner Post", t, new Vector3(x, 1.55f, z), new Vector3(0.3f, 3.1f, 0.3f), woodM, beamN, beamD);
            Box("Wall Plate", t, new Vector3(0, 2.92f, -3.06f), new Vector3(8.3f, 0.2f, 0.18f), woodM, beamN, beamD);
            Box("Wall Plate", t, new Vector3(0, 2.92f, 3.06f), new Vector3(8.3f, 0.2f, 0.18f), woodM, beamN, beamD);
            Box("Wall Plate", t, new Vector3(-4.06f, 2.92f, 0), new Vector3(0.18f, 0.2f, 6.3f), woodM, beamN, beamD);
            Box("Wall Plate", t, new Vector3(4.06f, 2.92f, 0), new Vector3(0.18f, 0.2f, 6.3f), woodM, beamN, beamD);
            foreach (var x in new[] { -4.14f, 4.14f })
            foreach (var z in new[] { -1.9f, 1.9f })
                Box("Brace", t, new Vector3(x, 1.5f, z), new Vector3(0.05f, 2.2f, 0.16f), woodM, beamN, beamD, false, new Vector3(Mathf.Sign(z) * Mathf.Sign(x) * 28f, 0, 0));
            Box("Door Post", t, new Vector3(-0.76f, 1.15f, -3.1f), new Vector3(0.14f, 2.3f, 0.14f), woodM, beamN, beamD);
            Box("Door Post", t, new Vector3(0.76f, 1.15f, -3.1f), new Vector3(0.14f, 2.3f, 0.14f), woodM, beamN, beamD);
            Box("Door Head", t, new Vector3(0, 2.3f, -3.1f), new Vector3(1.7f, 0.16f, 0.16f), woodM, beamN, beamD);

            // Roof, gables, ridge and chimney
            Box("Roof L", t, new Vector3(-2.05f, 4.18f, 0), new Vector3(5f, 0.15f, 6.8f), roofM, roofN, roofD, true, new Vector3(0, 0, 30));
            Box("Roof R", t, new Vector3(2.05f, 4.18f, 0), new Vector3(5f, 0.15f, 6.8f), roofM, roofN, roofD, true, new Vector3(0, 180, 30));
            var gable = M("Gable", () => Gable(8f, 2.3f, 0.25f));
            Theme(Shape("Gable Front", t, new Vector3(0, 2.98f, -3f), gable, plaster), wallN, wallD);
            Theme(Shape("Gable Back", t, new Vector3(0, 2.98f, 3f), gable, plaster), wallN, wallD);
            Box("Ridge", t, new Vector3(0, 5.42f, 0), new Vector3(0.22f, 0.22f, 7f), woodM, beamN, beamD, false, new Vector3(0, 0, 45));
            Box("Barge Board", t, new Vector3(-2.05f, 4.1f, -3.42f), new Vector3(5f, 0.22f, 0.06f), woodM, beamN, beamD, false, new Vector3(0, 0, 30));
            Box("Barge Board", t, new Vector3(2.05f, 4.1f, -3.42f), new Vector3(5f, 0.22f, 0.06f), woodM, beamN, beamD, false, new Vector3(0, 0, -30));
            Box("Chimney", t, new Vector3(2.4f, 4.65f, 1.6f), new Vector3(0.7f, 3.3f, 0.7f), masonry, StoneNight, StoneDream);
            Box("Chimney Cap", t, new Vector3(2.4f, 6.33f, 1.6f), new Vector3(0.85f, 0.1f, 0.85f), masonry, StoneNight * 0.8f, StoneDream * 0.85f);

            // Door on a hinge, with the sign
            var hinge = Node("Door Hinge", t, new Vector3(-0.7f, 0, -3f));
            // Sized lying down and turned upright, so the planks run vertically.
            Box("Door", hinge.transform, new Vector3(0.7f, 1.1f, 0), new Vector3(2.2f, 1.4f, 0.12f), planks, woodN, woodD, true, new Vector3(0, 0, 90));
            Box("Batten", hinge.transform, new Vector3(0.7f, 0.45f, -0.075f), new Vector3(1.3f, 0.12f, 0.03f), woodM, woodN * 0.9f, woodD * 0.9f);
            Box("Batten", hinge.transform, new Vector3(0.7f, 1.95f, -0.075f), new Vector3(1.3f, 0.12f, 0.03f), woodM, woodN * 0.9f, woodD * 0.9f);
            foreach (var y in new[] { 0.45f, 1.95f })
                Box("Strap Hinge", hinge.transform, new Vector3(0.3f, y, -0.095f), new Vector3(0.55f, 0.05f, 0.012f), metal, new Color(0.06f, 0.06f, 0.06f), new Color(0.25f, 0.25f, 0.28f));
            var ring = Shape("Door Ring", hinge.transform, new Vector3(1.22f, 1.05f, -0.1f), M("Door Ring", () => MeshFactory.Torus(0.06f, 0.009f, 20, 6)), metal, new Vector3(90, 0, 0));
            Theme(ring, new Color(0.08f, 0.08f, 0.08f), new Color(0.3f, 0.3f, 0.32f));
            Box("Sign Board", hinge.transform, new Vector3(0.7f, 1.45f, -0.08f), new Vector3(1.25f, 0.62f, 0.03f), woodM,
                new Color(0.25f, 0.2f, 0.15f), new Color(0.95f, 0.9f, 0.75f));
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
            foreach (var w in windows)
            {
                var s = w.transform.localScale;
                WindowFrame(t, w.transform.localPosition, w.transform.localEulerAngles, s.x, s.y, woodM, beamN, beamD);
            }
            cottage.windows = windows.Select(w => w.GetComponent<Renderer>()).ToArray();
            cottage.windowLight = PointLight("Window Light", t, new Vector3(0, 2.2f, 0), new Color(1f, 0.75f, 0.45f), 2.2f, 13f);

            // Wand on its stand, left of the door, with the spell drawn on it
            var stand = Node("Wand Stand", t, new Vector3(-1.9f, 0, -3.9f)).transform;
            var pillar = Shape("Pillar", stand, new Vector3(0, 0.5f, 0), M("Pillar", () => MeshFactory.StandingStone(new Vector3(0.3f, 1f, 0.3f), 31, 0.9f)), S(Mat.Stone));
            Theme(pillar, StoneNight, StoneDream);
            BoxCol(pillar);
            Box("Spell Board", stand, new Vector3(0, 1.55f, 0.1f), new Vector3(0.7f, 0.75f, 0.04f), woodM, new Color(0.2f, 0.17f, 0.14f), new Color(0.95f, 0.9f, 0.75f), true);
            Text("Spell Text", stand, new Vector3(0, 1.38f, 0.07f), Vector3.zero, "UN-CURSING SPELL\nDraw a big circle\nin the air with the wand", 0.045f, new Color(0.7f, 0.9f, 1f));
            for (int i = 0; i < 16; i++)
            {
                float a = i * 22.5f * Mathf.Deg2Rad;
                Prim(PrimitiveType.Sphere, "Spell Dot", stand, new Vector3(Mathf.Sin(a) * 0.13f, 1.73f + Mathf.Cos(a) * 0.13f, 0.07f), Vector3.one * 0.025f,
                    new Color(0.5f, 0.8f, 1f), new Color(0.5f, 0.8f, 1f), Themeable.Role.Static, false, null, true, 2f, 2f);
            }
            var wand = Node("Wand", stand, new Vector3(-0.17f, 1.05f, 0), new Vector3(0, 90, 0));
            var wandMesh = M("Wand", () =>
            {
                var path = new List<Vector3>();
                for (int i = 0; i <= 10; i++)
                {
                    float s = i / 10f;
                    path.Add(new Vector3(Noise.Perlin3(new Vector3(s * 3, 0, 0), 3) * 0.008f, Noise.Perlin3(new Vector3(0, s * 3, 0), 4) * 0.008f, s * 0.37f));
                }
                return MeshFactory.Tube(path, (s, a) =>
                {
                    float r = Mathf.Lerp(0.015f, 0.006f, s);
                    r += 0.004f * Smooth(0.3f, 0.26f, s) * Smooth(0f, 0.04f, s);       // handle
                    r += 0.003f * Mathf.Max(0f, Mathf.Sin(s * 60f)) * Smooth(0.32f, 0.28f, s); // grip rings
                    return r;
                }, 8);
            });
            var wandBody = Shape("Wand Body", wand.transform, Vector3.zero, wandMesh, woodM);
            Theme(wandBody, new Color(0.25f, 0.15f, 0.1f), new Color(0.6f, 0.4f, 0.25f));
            var wc = wandBody.AddComponent<CapsuleCollider>();
            wc.direction = 2; wc.radius = 0.02f; wc.height = 0.37f; wc.center = new Vector3(0, 0, 0.18f);
            var tip = Raw(PrimitiveType.Sphere, "Wand Tip", wand.transform, new Vector3(0, 0, 0.38f), Vector3.one * 0.04f, glow);
            var wandComp = Grabbable<Wand>(wand);
            wandComp.tip = tip.transform;

            // Inside: recipe, table, shelf, cauldron, potion, and the portal home
            var table = Node("Table", t, new Vector3(2.4f, 0.4f, 2.2f));
            table.AddComponent<BoxCollider>().size = new Vector3(1.6f, 0.8f, 0.8f);
            Box("Table Top", table.transform, new Vector3(0, 0.37f, 0), new Vector3(1.6f, 0.06f, 0.8f), planks, woodN, woodD);
            foreach (var x in new[] { -0.72f, 0.72f })
            foreach (var z in new[] { -0.32f, 0.32f })
                Box("Table Leg", table.transform, new Vector3(x, -0.03f, z), new Vector3(0.08f, 0.74f, 0.08f), woodM, woodN, woodD);
            Box("Recipe Board", t, new Vector3(2.4f, 1.7f, 2.865f), new Vector3(2.1f, 1.25f, 0.012f), lit, new Color(0.15f, 0.13f, 0.1f), new Color(0.95f, 0.9f, 0.78f));
            Text("Recipe", t, new Vector3(2.4f, 1.7f, 2.85f), Vector3.zero,
                "WAKING POTION\n\nFrost flower - winter, by the river\nGolden leaf - autumn, at the hollow tree\nMorning dew - spring, at the stones\n\nPut them in the cauldron.\nMeditate to change the season.",
                0.06f, new Color(0.25f, 0.2f, 0.5f));
            Box("Shelf", t, new Vector3(-3.7f, 1.6f, 1.6f), new Vector3(0.35f, 0.04f, 1.6f), woodM, woodN, woodD);
            var bottle = M("Shelf Bottle", () => MeshFactory.Lathe(new[]
            {
                new Vector2(0, 0), new Vector2(0.045f, 0), new Vector2(0.05f, 0.02f), new Vector2(0.05f, 0.12f), new Vector2(0.02f, 0.16f), new Vector2(0.015f, 0.2f), new Vector2(0, 0.2f),
            }, 16));
            for (int i = 0; i < 4; i++)
            {
                Color c = Color.HSVToRGB(0.1f + i * 0.22f, 0.5f, 0.6f);
                Theme(Shape("Bottle", t, new Vector3(-3.7f, 1.62f, 1.05f + i * 0.33f), bottle, lit, null, Vector3.one * R(0.8f, 1.2f)), c * 0.2f, c);
            }

            var cauldronRoot = Node("Cauldron", t, new Vector3(-1.6f, 0, 1.1f));
            var potMesh = M("Cauldron", () =>
            {
                var mb = MeshFactory.Lathe(new[]
                {
                    new Vector2(0, 0.1f), new Vector2(0.25f, 0.12f), new Vector2(0.42f, 0.25f), new Vector2(0.5f, 0.45f), new Vector2(0.49f, 0.65f),
                    new Vector2(0.44f, 0.84f), new Vector2(0.45f, 0.9f), new Vector2(0.5f, 0.93f), new Vector2(0.5f, 0.96f), new Vector2(0.47f, 0.98f),
                    new Vector2(0.43f, 0.96f), new Vector2(0.42f, 0.85f), new Vector2(0, 0.85f),
                }, 32, 0.4f, 1f);
                for (int i = 0; i < 3; i++)
                {
                    float a = i * 120f * Mathf.Deg2Rad;
                    var top = new Vector3(Mathf.Cos(a) * 0.3f, 0.2f, Mathf.Sin(a) * 0.3f);
                    var leg = MeshFactory.Tube(new List<Vector3> { top, top * 1.15f + Vector3.down * 0.2f }, (s, ang) => Mathf.Lerp(0.05f, 0.035f, s), 8);
                    mb.Append(leg, Matrix4x4.identity);
                }
                foreach (var side in new[] { -1f, 1f })
                    mb.Append(MeshFactory.Torus(0.07f, 0.012f, 16, 6), new Vector3(side * 0.52f, 0.86f, 0), Quaternion.Euler(90, 0, 0), Vector3.one);
                return mb;
            });
            var pot = Shape("Pot", cauldronRoot.transform, Vector3.zero, potMesh, metal);
            Theme(pot, new Color(0.06f, 0.06f, 0.07f), new Color(0.25f, 0.25f, 0.35f));
            BoxCol(pot);
            var liquid = Raw(PrimitiveType.Cylinder, "Liquid", cauldronRoot.transform, new Vector3(0, 0.91f, 0), new Vector3(0.85f, 0.02f, 0.85f), glow);
            var cauldron = cauldronRoot.AddComponent<Cauldron>();
            cauldron.liquid = liquid.GetComponent<Renderer>();
            for (int i = 0; i < 4; i++)
            {
                float a = (i * 90f + 45f) * Mathf.Deg2Rad;
                var log = Shape("Firewood", cauldronRoot.transform, new Vector3(Mathf.Cos(a) * 0.12f, 0.05f, Mathf.Sin(a) * 0.12f),
                    M("Firewood", () => MeshFactory.Tube(new List<Vector3> { new Vector3(0, 0, -0.25f), new Vector3(0, 0.01f, 0), new Vector3(0, 0, 0.25f) }, (s, ang) => 0.045f, 8)),
                    S(Mat.Bark), new Vector3(0, -i * 90f - 45f, 0));
                Theme(log, TrunkNight, TrunkDream);
            }

            var potion = Node("Waking Potion", cauldronRoot.transform, new Vector3(0, 1.3f, 0));
            Color pink = new Color(1f, 0.55f, 0.85f);
            var flask = M("Potion Flask", () =>
            {
                var profile = new List<Vector2> { new Vector2(0, -0.08f) };
                for (int i = 1; i <= 10; i++)
                {
                    float a = -Mathf.PI / 2 + i * (Mathf.PI * 0.8f) / 10f;
                    profile.Add(new Vector2(Mathf.Cos(a) * 0.08f, Mathf.Sin(a) * 0.08f));
                }
                profile.Add(new Vector2(0.024f, 0.09f));
                profile.Add(new Vector2(0.024f, 0.14f));
                profile.Add(new Vector2(0.03f, 0.15f));
                profile.Add(new Vector2(0.03f, 0.16f));
                profile.Add(new Vector2(0, 0.16f));
                return MeshFactory.Lathe(profile, 24);
            });
            var flaskGo = Shape("Bottle", potion.transform, Vector3.zero, flask, glow);
            Theme(flaskGo, pink, pink, Themeable.Role.Static, 1.2f, 1.2f);
            flaskGo.AddComponent<SphereCollider>().radius = 0.09f;
            Theme(Shape("Cork", potion.transform, new Vector3(0, 0.175f, 0), M("Cork", () => MeshFactory.Lathe(new[]
            {
                new Vector2(0, -0.02f), new Vector2(0.02f, -0.02f), new Vector2(0.026f, 0.02f), new Vector2(0, 0.022f),
            }, 12)), woodM), new Color(0.5f, 0.35f, 0.2f), new Color(0.75f, 0.55f, 0.35f));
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
            Color metalC = new Color(0.15f, 0.13f, 0.1f);
            var metal = S(Mat.Metal);
            var top = M("Lantern Top", () => MeshFactory.Lathe(new[]
            {
                new Vector2(0, 0.08f), new Vector2(0.074f, 0.08f), new Vector2(0.074f, 0.08f), new Vector2(0.074f, 0.095f), new Vector2(0.074f, 0.095f),
                new Vector2(0.03f, 0.125f), new Vector2(0.018f, 0.135f), new Vector2(0.018f, 0.145f), new Vector2(0, 0.145f),
            }, 24));
            Theme(Shape("Lantern Top", root.transform, Vector3.zero, top, metal), metalC, metalC);
            var bottom = M("Lantern Bottom", () => MeshFactory.Lathe(new[]
            {
                new Vector2(0, -0.108f), new Vector2(0.06f, -0.108f), new Vector2(0.074f, -0.1f), new Vector2(0.074f, -0.08f), new Vector2(0.074f, -0.08f), new Vector2(0, -0.08f),
            }, 24));
            Theme(Shape("Lantern Bottom", root.transform, Vector3.zero, bottom, metal), metalC, metalC);
            for (int i = 0; i < 4; i++)
            {
                float a = (i * 90f + 45f) * Mathf.Deg2Rad;
                Box("Bar", root.transform, new Vector3(Mathf.Sin(a) * 0.062f, 0, Mathf.Cos(a) * 0.062f), new Vector3(0.012f, 0.165f, 0.012f), metal, metalC, false, new Vector3(0, i * 90f + 45f, 0));
            }
            Theme(Shape("Handle", root.transform, new Vector3(0, 0.19f, 0), M("Lantern Handle", () => MeshFactory.Torus(0.045f, 0.005f, 20, 6)), metal, new Vector3(90, 0, 0)), metalC, metalC);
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
