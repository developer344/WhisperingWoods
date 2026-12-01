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
    /// Menu: Whispering Woods
    ///   1. Import XR rig (Starter Assets)  – imports the XR Interaction Toolkit samples
    ///   2. Build game scenes                – builds the Tower Room and the Whispering Woods
    /// Run step 2 again any time to rebuild the scenes (it overwrites them).
    /// This file holds the menu and shared helpers; the scenes are in WhisperingWoodsBuilder.cs.
    /// </summary>
    public static partial class NightmareBuilder
    {
        const string Root = "Assets/NightmareToDream";
        const string ScenesDir = Root + "/Scenes";
        const string MatDir = Root + "/Resources/NTDMaterials";
        const string MeshDir = Root + "/Generated";
        public const string TowerPath = ScenesDir + "/TowerRoom.unity";
        public const string WoodsPath = ScenesDir + "/WhisperingWoods.unity";

        static Material lit, glow, transparent, glass, rainbow;
        static readonly Dictionary<string, Material> surfaces = new Dictionary<string, Material>();
        static Font font;
        static System.Random rng;

        // ------------------------------------------------------------------ menu

        [MenuItem("Whispering Woods/1. Import XR rig (Starter Assets)", priority = 1)]
        public static void ImportSamples()
        {
            var samples = Sample.FindByPackage("com.unity.xr.interaction.toolkit", string.Empty).ToList();
            if (samples.Count == 0)
            {
                EditorUtility.DisplayDialog("Whispering Woods",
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
            EditorUtility.DisplayDialog("Whispering Woods",
                starter
                    ? "XR rig imported" + (simulator ? " (with the XR Interaction Simulator)." : ".") +
                      "\n\nWait for Unity to finish compiling, then run:\nWhispering Woods > 2. Build game scenes."
                    : "Couldn't find the 'Starter Assets' sample. Import it from Window > Package Manager > XR Interaction Toolkit > Samples.",
                "OK");
        }

        [MenuItem("Whispering Woods/2. Build game scenes", priority = 2)]
        public static void BuildAll()
        {
            var rigPrefab = FindRigPrefab();
            if (rigPrefab == null)
            {
                EditorUtility.DisplayDialog("Whispering Woods",
                    "Couldn't find the 'XR Origin (XR Rig)' prefab. Run 'Whispering Woods > 1. Import XR rig' first.", "OK");
                return;
            }
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;

            try
            {
                EnsureFolder(ScenesDir);
                EnsureFolder(MatDir);
                EnsureFolder(MeshDir);
                detailLayer = EnsureLayer(RenderDistance.DetailLayer);
                propsLayer = EnsureLayer(RenderDistance.PropsLayer);
                TextureGen.GenerateAll(false);
                FontGen.EnsureAll(false);
                AppIdentity.Apply();
                CreateMaterials();
                font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");

                EditorUtility.DisplayProgressBar("Whispering Woods", "Building the tower room", 0.2f);
                BuildTowerRoom(rigPrefab);
                EditorUtility.DisplayProgressBar("Whispering Woods", "Building the Whispering Woods", 0.5f);
                BuildWoods(rigPrefab);
            }
            finally
            {
                EditorUtility.ClearProgressBar();
            }

            EditorBuildSettings.scenes = new[]
            {
                new EditorBuildSettingsScene(TowerPath, true),
                new EditorBuildSettingsScene(WoodsPath, true),
            };
            AssetDatabase.SaveAssets();
            EditorSceneManager.OpenScene(TowerPath);
            EditorUtility.DisplayDialog("Whispering Woods",
                "Built the Tower Room and the Whispering Woods and added them to the build.\n\nPress Play in the Tower Room to start.", "OK");
        }

        [MenuItem("Whispering Woods/Open Tower Room", priority = 20)]
        public static void OpenTower() { if (EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) EditorSceneManager.OpenScene(TowerPath); }

        [MenuItem("Whispering Woods/Open Whispering Woods", priority = 21)]
        public static void OpenWoods() { if (EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) EditorSceneManager.OpenScene(WoodsPath); }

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

        // Layers for draw distances (RenderDistance): small plants, and props. -1 = not available.
        static int detailLayer = -1, propsLayer = -1;

        /// <summary>Finds or adds a user layer by name (Project Settings > Tags and Layers).</summary>
        static int EnsureLayer(string name)
        {
            int existing = LayerMask.NameToLayer(name);
            if (existing >= 0) return existing;
            var assets = AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/TagManager.asset");
            if (assets == null || assets.Length == 0) return -1;
            var so = new SerializedObject(assets[0]);
            var layers = so.FindProperty("layers");
            for (int i = 8; i < layers.arraySize; i++)
            {
                var e = layers.GetArrayElementAtIndex(i);
                if (!string.IsNullOrEmpty(e.stringValue)) continue;
                e.stringValue = name;
                so.ApplyModifiedProperties();
                return i;
            }
            Debug.LogWarning("[NTD] No free layer for " + name + ": it will be drawn at full distance.");
            return -1;
        }

        /// <summary>Puts a whole object on a layer (when the layer exists).</summary>
        static GameObject OnLayer(GameObject go, int layer)
        {
            if (layer < 0 || go == null) return go;
            foreach (var t in go.GetComponentsInChildren<Transform>(true)) t.gameObject.layer = layer;
            return go;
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
            EnsureMaterial(Mat.Overlay, "NTD/Overlay", null);   // the nightmare's tunnel vision
            EnsureMaterial(Mat.HandMask, "NTD/HandMask", null);  // hands hide the controllers they hold
            EnsureMaterial(Mat.ControllerMasked, "NTD/ControllerMasked", null);
            EnsureMaterial(Mat.TextOnTop, "TextMeshPro/Mobile/Distance Field Overlay", null);   // keeps the overlay text shader in builds
            EnsureMaterial(Mat.UICard, "NTD/UICard", null);   // the magical message card
            EnsureMaterial(Mat.GlowOnTop, "NTD/GlowOnTop", m => m.enableInstancing = true);
            // Clear glass: the jar and the hourglass (the plain sprite material drew them solid white).
            glass = EnsureMaterial(Mat.Glass, "NTD/Glass", m => m.enableInstancing = true);
            if (glass == null || glass.shader == null || glass.shader.name != "NTD/Glass") glass = transparent;
            // The unicorn's rainbow horn.
            rainbow = EnsureMaterial(Mat.Rainbow, "NTD/Rainbow", m => m.enableInstancing = true);
            if (rainbow == null || rainbow.shader == null || rainbow.shader.name != "NTD/Rainbow") rainbow = glow;   // the spirit guide, never inside walls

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
            Surface(Mat.Water, "Water", 3.5f, 0.95f, 0f, 0.7f, new Vector2(0.45f, 0.04f));   // the river flows east
            Surface(Mat.Fur, "Fur", 0.22f, 0.2f, 0f, 1f);
            Surface(Mat.Feathers, "Fur", 0.3f, 0.55f, 0f, 0.6f);
            Surface(Mat.CarvedStone, "Plaster", 1.4f, 0.4f, 0f, 1.3f);   // smooth dressed stone (the shrine)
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
    }
}
