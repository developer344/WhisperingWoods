using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

namespace NightmareToDream
{
    /// <summary>
    /// Gives the player a visible witch body: hands with long nails on the controllers (fingers
    /// curl with the grip and trigger), bell sleeves, arms that bend at the elbow, a bodice, belt,
    /// pleated robe and pointed boots. Everything is generated at start, has no colliders (so it
    /// never blocks grabbing, rays or the game's checks), and is coloured from the fields below.
    /// </summary>
    [DefaultExecutionOrder(200)]
    public class WitchAvatar : MonoBehaviour
    {
        public static WitchAvatar Instance { get; private set; }

        [Header("Colours")]
        public Color skin = new Color(0.93f, 0.76f, 0.65f);
        public Color nails = new Color(0.96f, 0.8f, 0.76f);
        public Color robe = new Color(0.26f, 0.12f, 0.34f);
        public Color trim = new Color(0.08f, 0.05f, 0.1f);
        public Color belt = new Color(0.17f, 0.1f, 0.06f);
        public Color gold = new Color(0.95f, 0.72f, 0.3f);
        public Color boots = new Color(0.07f, 0.06f, 0.08f);

        [Header("What to show")]
        public bool showHands = true;
        public bool showBody = true;
        [Tooltip("Show the Quest controllers held in the hands.")]
        public bool showControllers = true;

        [Header("Controller models (set by the scene builder, from the Meta XR SDK)")]
        [Tooltip("Quest 3 / 3S (Touch Plus) controllers.")]
        public GameObject touchPlusLeft, touchPlusRight;
        [Tooltip("Quest 2 controllers.")]
        public GameObject quest2Left, quest2Right;
        // The Meta controller models are made for Meta's legacy controller pose; the rig tracks the OpenXR
        // grip pose. Meta's own SDK converts between the two with a fixed offset (OVRRuntimeController: the
        // grip pose sits at (0, -0.03, -0.04) from the legacy pose, turned -60 degrees about X). These are
        // its inverse: where the legacy pose, and so the model, sits relative to the grip pose.
        [Tooltip("Moves the Meta controller models (made for Meta's legacy controller pose) onto the OpenXR grip pose (right hand; mirrored for the left). Meta's own conversion: (0, -0.0196, 0.046).")]
        public Vector3 controllerOffset = new Vector3(0f, -0.0196f, 0.046f);
        [Tooltip("Rotation of the Meta controller models relative to the grip pose, in degrees (right hand; mirrored for the left). Meta's own conversion: 60 about X.")]
        public Vector3 controllerTilt = new Vector3(60f, 0f, 0f);

        [Header("Fit")]
        [Tooltip("Wrist position relative to the controller (right hand; mirrored for the left). Tune on the headset if the hand sits off.")]
        public Vector3 wristOffset = new Vector3(0.04f, -0.006f, -0.12f);
        [Tooltip("Extra hand rotation relative to the controller, in degrees (right hand; mirrored for the left).")]
        public Vector3 handTilt = Vector3.zero;
        [Tooltip("The palm and fingers bend at the wrist to wrap around the controller's handle (right hand; mirrored for the left).")]
        public Vector3 holdTilt = new Vector3(40f, 0f, 0f);
        [Tooltip("Fit the hands to the real controller model: the palm is moved out of it and the fingers stop curling when they touch it, so the controller never pokes through the hand.")]
        public bool fitHandsToController = true;
        [Tooltip("Gap kept between the palm and the controller (metres).")]
        public float palmClearance = 0.003f;
        [Tooltip("The palm is never moved further than this from Wrist Offset by the fit (metres).")]
        public float maxPalmFit = 0.05f;
        [Tooltip("How far below the eyes the base of the neck is.")]
        public float neckDrop = 0.14f;
        public float upperArmLength = 0.29f, forearmLength = 0.27f;

        class Hand
        {
            public Transform root;
            public Transform[][] fingers;   // index, middle, ring, pinky: 3 joints each
            public Transform[] thumb;
            public float side;              // +1 right, -1 left
            public float index, grip;       // current curl 0..1
            public InputAction gripAction, triggerAction;
            public Transform palmPivot;
            public Vector3 basePosition;    // root position from Wrist Offset, before the fit
            public Transform holder;        // the controller model the hand is fitted to
            public Transform cuff;          // the bell cuff: it belongs to the sleeve, so it follows the arm (PoseArm)
            public ControllerShape shape;
        }

        class Arm { public Transform upper, fore, shoulderJoint, elbowJoint; }

        Hand left, right;
        Arm leftArm, rightArm;
        Transform body, skirt, feet;
        float bodyYaw;
        bool yawSet;
        PlayerRig rig;
        readonly List<Renderer> handRenderers = new List<Renderer>(), bodyRenderers = new List<Renderer>();
        readonly Dictionary<Renderer, Color> baseColors = new Dictionary<Renderer, Color>();
        readonly List<Renderer> skinRenderers = new List<Renderer>();
        readonly List<TrailRenderer> trails = new List<TrailRenderer>();
        float self = -1f;
        Transform cloak;
        static readonly Dictionary<string, Mesh> meshes = new Dictionary<string, Mesh>();

        // Ordinary human proportions.
        static readonly float[][] FingerLengths =
        {
            new[] { 0.040f, 0.024f, 0.019f },
            new[] { 0.044f, 0.027f, 0.020f },
            new[] { 0.041f, 0.025f, 0.019f },
            new[] { 0.032f, 0.020f, 0.017f },
        };
        static readonly float[] FingerHeights = { 0.027f, 0.008f, -0.011f, -0.028f };
        static readonly float[] FingerSpread = { -6f, -1f, 3f, 8f };
        static readonly float[] FingerRadius = { 0.0098f, 0.0102f, 0.0097f, 0.0088f };

        void Awake() => Instance = this;

        void Start()
        {
            rig = PlayerRig.Instance;
            if (rig == null) { enabled = false; return; }

            leftGrip = MakeGrip(rig.LeftHand, "L");
            rightGrip = MakeGrip(rig.RightHand, "R");
            SetUpControllers();
            left = BuildHand(leftGrip, -1f);
            right = BuildHand(rightGrip, 1f);
            FitHands();
            BuildBody();
            AddSelfEffects(left);
            AddSelfEffects(right);
            SetSelf(WorldState.Instance != null ? WorldState.Instance.blend : 0f);
            Application.onBeforeRender += Follow;
        }

        void OnDestroy()
        {
            if (Instance == this) Instance = null;
            Application.onBeforeRender -= Follow;
            foreach (var h in new[] { left, right })
            {
                if (h == null) continue;
                h.gripAction?.Dispose();
                h.triggerAction?.Dispose();
                if (h.root != null) Destroy(h.root.gameObject);
                if (h.cuff != null) Destroy(h.cuff.gameObject);
            }
            if (leftController != null) Destroy(leftController.gameObject);
            if (rightController != null) Destroy(rightController.gameObject);
            if (leftGrip != null) Destroy(leftGrip.gameObject);
            if (rightGrip != null) Destroy(rightGrip.gameObject);
            if (body != null) Destroy(body.gameObject);
            if (feet != null) Destroy(feet.gameObject);
            foreach (var a in new[] { leftArm, rightArm })
                if (a != null) { Destroy(a.upper.gameObject); Destroy(a.fore.gameObject); Destroy(a.shoulderJoint.gameObject); Destroy(a.elbowJoint.gameObject); }
        }

        void LateUpdate()
        {
            UpdateControllerType();
            // Every frame: the tracked pose the rig follows can differ from the grip pose (see AlignToGrip).
            // Controller Offset / Tilt changed in the Inspector during Play apply at once too.
            AlignToGrip(leftGrip, leftController, rig != null ? rig.LeftHand : null, UnityEngine.InputSystem.XR.XRController.leftHand, -1f, ref leftAligned);
            AlignToGrip(rightGrip, rightController, rig != null ? rig.RightHand : null, UnityEngine.InputSystem.XR.XRController.rightHand, 1f, ref rightAligned);
            foreach (var r in handRenderers) r.enabled = showHands;
            foreach (var r in bodyRenderers) r.enabled = showBody;
            PoseFingers(left);
            PoseFingers(right);
            Follow();
        }

        // ------------------------------------------------------------------ building

        // ------------------------------------------------------------------ the real controllers

        Transform leftController, rightController;
        ControllerShape leftShape, rightShape;
        bool controllerTypeKnown;
        float controllerCheck;

        /// <summary>
        /// Shows the Quest controllers in the hands: the Meta model that matches the headset (Touch Plus
        /// for Quest 3/3S, Quest 2 controllers otherwise), or XRI's generic model if those aren't set.
        /// </summary>
        void SetUpControllers()
        {
            bool haveMeta = touchPlusRight != null || quest2Right != null;
            if (!showControllers || haveMeta)
            {
                HideControllerModel(rig.LeftHand);
                HideControllerModel(rig.RightHand);
            }
            if (showControllers && haveMeta) SwapControllerModels(ControllerIsQuest2());
        }

        void UpdateControllerType()
        {
            if (controllerTypeKnown || !showControllers || rig == null) return;
            controllerCheck -= Time.deltaTime;
            if (controllerCheck > 0f) return;
            controllerCheck = 1f;
            var names = ControllerNames();
            if (names.Count == 0) return;   // not connected yet
            controllerTypeKnown = true;
            SwapControllerModels(ControllerIsQuest2());
        }

        static List<string> ControllerNames()
        {
            var devices = new List<UnityEngine.XR.InputDevice>();
            UnityEngine.XR.InputDevices.GetDevicesWithCharacteristics(
                UnityEngine.XR.InputDeviceCharacteristics.Controller | UnityEngine.XR.InputDeviceCharacteristics.HeldInHand, devices);
            var names = new List<string>();
            foreach (var d in devices) if (!string.IsNullOrEmpty(d.name)) names.Add(d.name);
            return names;
        }

        /// <summary>Quest 2 reports "Oculus Touch Controller"; Quest 3/3S report "Meta Quest Touch Plus".</summary>
        static bool ControllerIsQuest2()
        {
            bool touch = false;
            foreach (var n in ControllerNames())
            {
                if (n.Contains("Plus") || n.Contains("Pro")) return false;
                if (n.Contains("Oculus Touch") || n.Contains("Quest 2") || n.Contains("Quest2")) touch = true;
            }
            return touch;
        }

        void SwapControllerModels(bool quest2)
        {
            if (leftController != null) Destroy(leftController.gameObject);
            if (rightController != null) Destroy(rightController.gameObject);
            var l = quest2 && quest2Left != null ? quest2Left : touchPlusLeft != null ? touchPlusLeft : quest2Left;
            var r = quest2 && quest2Right != null ? quest2Right : touchPlusRight != null ? touchPlusRight : quest2Right;
            leftAligned = rightAligned = false;
            leftController = PlaceControllerModel(l, leftGrip != null ? leftGrip : rig.LeftHand, -1f, out leftShape);
            rightController = PlaceControllerModel(r, rightGrip != null ? rightGrip : rig.RightHand, 1f, out rightShape);
            FitHands();
        }

        void ApplyControllerPose(Transform holder, float s)
        {
            if (holder == null) return;
            holder.localPosition = Vector3.Scale(controllerOffset, new Vector3(s, 1, 1));
            holder.localRotation = Quaternion.Euler(controllerTilt.x, controllerTilt.y * s, controllerTilt.z * s);
        }

        bool leftAligned, rightAligned;

        // The real controller's grip pose, as a child of the transform the rig's hand follows. Both the
        // controller model and the witch hand hang from it, so they always move together, whichever
        // pose (aim or grip) the XR rig's hand transform tracks.
        Transform leftGrip, rightGrip;

        static Transform MakeGrip(Transform controller, string tag)
        {
            if (controller == null) return null;
            var t = new GameObject("Grip Pose " + tag).transform;
            t.SetParent(controller, false);
            return t;
        }

        /// <summary>
        /// Puts the controller model on the real controller. The models are made for Meta's legacy pose,
        /// which Controller Offset / Tilt convert from the OpenXR grip pose. But the XR rig's hands don't
        /// always follow the grip pose: the starter input actions bind the aim (pointer) pose first, which
        /// sits tilted forward of the grip. So the model is placed from the grip pose read directly from
        /// the controller, relative to whatever pose the hand transform follows: right either way.
        /// </summary>
        void AlignToGrip(Transform grip, Transform holder, Transform hand, UnityEngine.InputSystem.XR.XRController dev, float s, ref bool aligned)
        {
            if (grip == null && holder == null) return;
            Vector3 legacyPos = Vector3.Scale(controllerOffset, new Vector3(s, 1, 1));
            Quaternion legacyRot = Quaternion.Euler(controllerTilt.x, controllerTilt.y * s, controllerTilt.z * s);
            Vector3 relPos = Vector3.zero;
            Quaternion relRot = Quaternion.identity;
            bool known = false;
            var gp = dev?.TryGetChildControl<UnityEngine.InputSystem.Controls.Vector3Control>("devicePosition");
            var gr = dev?.TryGetChildControl<UnityEngine.InputSystem.Controls.QuaternionControl>("deviceRotation");
            var ap = dev?.TryGetChildControl<UnityEngine.InputSystem.Controls.Vector3Control>("pointerPosition");
            var ar = dev?.TryGetChildControl<UnityEngine.InputSystem.Controls.QuaternionControl>("pointerRotation");
            if (hand != null && gp != null && gr != null)
            {
                Vector3 gPos = gp.ReadValue();
                Quaternion gRot = gr.ReadValue();
                if (Valid(gRot))
                {
                    known = true;
                    // Does the hand follow the aim pose rather than the grip? (Its local pose is the pose it follows.)
                    if (ap != null && ar != null)
                    {
                        Vector3 aPos = ap.ReadValue();
                        Quaternion aRot = ar.ReadValue();
                        if (Valid(aRot) && Quaternion.Angle(aRot, gRot) > 1f
                            && Quaternion.Angle(hand.localRotation, aRot) < Quaternion.Angle(hand.localRotation, gRot))
                        {
                            Quaternion inv = Quaternion.Inverse(aRot);
                            relPos = inv * (gPos - aPos);
                            relRot = inv * gRot;
                        }
                    }
                }
            }
            if (grip != null)
            {
                // The grip pose carries the hand and the model together; the model keeps its legacy offset inside it.
                grip.localPosition = relPos;
                grip.localRotation = relRot;
                if (holder != null) { holder.localPosition = legacyPos; holder.localRotation = legacyRot; }
            }
            else if (holder != null)
            {
                holder.localPosition = relPos + relRot * legacyPos;
                holder.localRotation = relRot * legacyRot;
            }
            // The hands are fitted around the model once it first sits where it really is.
            if (known && !aligned) { aligned = true; FitHands(); }
        }

        static bool Valid(Quaternion q) => q.x * q.x + q.y * q.y + q.z * q.z + q.w * q.w > 0.5f;

        Transform PlaceControllerModel(GameObject prefab, Transform controller, float s, out ControllerShape shape)
        {
            shape = null;
            if (prefab == null || controller == null) return null;
            var holder = new GameObject("Quest Controller").transform;
            holder.SetParent(controller, false);
            ApplyControllerPose(holder, s);
            var model = Instantiate(prefab, holder, false);
            model.name = prefab.name;
            foreach (var c in model.GetComponentsInChildren<Collider>()) Destroy(c);
            foreach (var a in model.GetComponentsInChildren<Animator>()) a.enabled = false;
            foreach (var r in model.GetComponentsInChildren<Renderer>())
            {
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                handRenderers.Add(r);   // hidden together with the hands
                MaskByHands(r);
            }
            try { shape = ControllerShape.For(prefab, model, holder); }
            catch (System.Exception e) { Debug.LogWarning("[NTD] Couldn't measure the controller model, hands won't be fitted: " + e.Message); }
            return holder;
        }

        static readonly Dictionary<Material, Material> maskedCopies = new Dictionary<Material, Material>();

        /// <summary>
        /// Draws the controller with NTD/ControllerMasked: the same textures, but nothing where a hand is
        /// (the hands write a stencil mask first, see AddHandMask). However the hand and the model sit, the
        /// controller can't show through the fingers or the palm.
        /// </summary>
        static void MaskByHands(Renderer r)
        {
            var masked = Mat.Get(Mat.ControllerMasked);
            if (masked == null || masked.shader == null || masked.shader.name != "NTD/ControllerMasked") return;
            var src = r.sharedMaterials;
            var dst = new Material[src.Length];
            for (int i = 0; i < src.Length; i++)
            {
                var s = src[i];
                if (s == null) { dst[i] = masked; continue; }
                if (!maskedCopies.TryGetValue(s, out var m) || m == null)
                {
                    m = new Material(masked) { name = s.name + " (masked)" };
                    Texture tex = s.HasProperty("_MainTex") ? s.GetTexture("_MainTex") : null;
                    if (tex == null && s.HasProperty("_BaseMap")) tex = s.GetTexture("_BaseMap");
                    m.mainTexture = tex;
                    if (s.HasProperty("_MainTex")) { m.mainTextureScale = s.mainTextureScale; m.mainTextureOffset = s.mainTextureOffset; }
                    if (s.HasProperty("_BumpMap") && s.GetTexture("_BumpMap") != null) m.SetTexture("_BumpMap", s.GetTexture("_BumpMap"));
                    m.color = s.HasProperty("_BaseColor") ? s.GetColor("_BaseColor") : s.HasProperty("_Color") ? s.color : Color.white;
                    if (s.HasProperty("_Smoothness")) m.SetFloat("_Glossiness", s.GetFloat("_Smoothness"));
                    else if (s.HasProperty("_Glossiness")) m.SetFloat("_Glossiness", s.GetFloat("_Glossiness"));
                    if (s.HasProperty("_Metallic")) m.SetFloat("_Metallic", s.GetFloat("_Metallic"));
                    maskedCopies[s] = m;
                }
                dst[i] = m;
            }
            r.sharedMaterials = dst;
        }

        /// <summary>
        /// Where a fingertip is (finger 0-3 index to pinky, 4 the thumb), so a lesson can point at the button
        /// under it: index = trigger, middle = grip, thumb = stick and face buttons.
        /// </summary>
        /// <summary>
        /// World position of a button on the Quest controller model in that hand ("thumbstick", "trigger",
        /// "grip", "primary" = A/X, "secondary" = B/Y), from the model's own button nodes. False if the
        /// model isn't shown or has no such node.
        /// </summary>
        public bool ControllerButton(bool rightHand, string button, out Vector3 pos)
        {
            pos = default;
            var holder = rightHand ? rightController : leftController;
            if (holder == null || !holder.gameObject.activeInHierarchy) return false;
            string[] names;
            switch (button)
            {
                case "thumbstick": names = new[] { "thumbstick" }; break;
                case "trigger":    names = new[] { "trigger_front" }; break;
                case "grip":       names = new[] { "trigger_grip" }; break;
                case "primary":    names = rightHand ? new[] { "button_a" } : new[] { "button_x" }; break;
                case "secondary":  names = rightHand ? new[] { "button_b" } : new[] { "button_y" }; break;
                default: return false;
            }
            foreach (var t in holder.GetComponentsInChildren<Transform>(true))
            {
                string n = t.name.ToLowerInvariant();
                foreach (var key in names)
                    if (n.EndsWith(key)) { pos = t.position; return true; }
            }
            return false;
        }

        public bool FingerTip(bool rightHand, int finger, out Vector3 tip)
        {
            tip = default;
            var h = rightHand ? right : left;
            if (h == null) return false;
            Transform[] joints = finger == 4 ? h.thumb : h.fingers != null && finger >= 0 && finger < h.fingers.Length ? h.fingers[finger] : null;
            if (joints == null || joints.Length == 0) return false;
            var j = joints[joints.Length - 1];
            if (j == null || !j.gameObject.activeInHierarchy) return false;
            tip = j.position + j.forward * 0.018f;
            return true;
        }

        /// <summary>Adds the invisible NTD/HandMask material to every hand part (palm, fingers, thumb, wrist, cuff).</summary>
        void AddHandMask(Transform part)
        {
            var mask = Mat.Get(Mat.HandMask);
            if (mask == null || mask.shader == null || mask.shader.name != "NTD/HandMask" || part == null) return;
            foreach (var r in part.GetComponentsInChildren<MeshRenderer>(true))
            {
                var mats = r.sharedMaterials;
                if (System.Array.IndexOf(mats, mask) >= 0) continue;
                var more = new Material[mats.Length + 1];
                mats.CopyTo(more, 0);
                more[mats.Length] = mask;   // one submesh, two materials: drawn once as the hand, once as the mask
                r.sharedMaterials = more;
            }
        }

        static void HideControllerModel(Transform controller)
        {
            if (controller == null) return;
            var model = PlayerRig.FindDeep(controller, "UniversalController");
            if (model == null) return;
            while (model.parent != null && model.parent != controller) model = model.parent;
            model.gameObject.SetActive(false);
        }

        static Mesh Cached(string key, System.Func<MeshBuilder> make)
        {
            if (meshes.TryGetValue(key, out var m) && m != null) return m;
            m = make().ToMesh(key);
            meshes[key] = m;
            return m;
        }

        Transform Part(string name, Transform parent, Mesh mesh, string material, Color color, Vector3 pos, Quaternion rot, List<Renderer> group)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pos;
            go.transform.localRotation = rot;
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var r = go.AddComponent<MeshRenderer>();
            r.sharedMaterial = Mat.Get(material);
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            Mat.Tint(r, color, Color.black);
            group.Add(r);
            baseColors[r] = color;
            if (material == Mat.Glow) skinRenderers.Add(r);
            return go.transform;
        }

        static Transform Joint(string name, Transform parent, Vector3 pos, Quaternion rot)
        {
            var t = new GameObject(name).transform;
            t.SetParent(parent, false);
            t.localPosition = pos;
            t.localRotation = rot;
            return t;
        }

        /// <summary>A rounded finger bone pointing along +Z from the joint.</summary>
        static MeshBuilder Bone(float length, float r0, float r1)
        {
            var profile = new List<Vector2>();
            for (int i = 0; i <= 4; i++)
            {
                float a = (-90f + 22.5f * i) * Mathf.Deg2Rad;
                profile.Add(new Vector2(r0 * Mathf.Cos(a), r0 * Mathf.Sin(a)));
            }
            for (int i = 0; i <= 4; i++)
            {
                float a = 22.5f * i * Mathf.Deg2Rad;
                profile.Add(new Vector2(r1 * Mathf.Cos(a), length + r1 * Mathf.Sin(a)));
            }
            var mb = new MeshBuilder();
            mb.Append(MeshFactory.Lathe(profile, 10), Vector3.zero, Quaternion.Euler(90, 0, 0), Vector3.one);
            return mb;
        }

        Hand BuildHand(Transform controller, float s)
        {
            var hand = new Hand { side = s, fingers = new Transform[4][] };
            string tag = s > 0 ? "R" : "L";
            hand.root = Joint("Witch Hand " + tag, controller, Vector3.Scale(wristOffset, new Vector3(s, 1, 1)),
                Quaternion.Euler(handTilt.x, handTilt.y * s, handTilt.z * s));
            var root = hand.root;
            // The palm and fingers bend at the wrist to wrap around the controller's handle; the sleeve doesn't.
            var palmPivot = Joint("Palm Pivot", root, Vector3.zero, Quaternion.Euler(holdTilt.x, holdTilt.y * s, holdTilt.z * s));
            hand.palmPivot = palmPivot;
            hand.basePosition = root.localPosition;

            // Palm
            var palm = Cached("Witch Palm", () => MeshFactory.RoundedBox(new Vector3(0.028f, 0.08f, 0.094f), 0.012f, 3));
            Part("Palm", palmPivot, palm, Mat.Glow, skin, new Vector3(0, -0.001f, 0.045f), Quaternion.identity, handRenderers);

            // Fingers: three bones each, with short natural nails on the backs of the tips
            var nail = Cached("Hand Nail", () => MeshFactory.RoundedBox(new Vector3(0.0022f, 0.0115f, 0.011f), 0.001f, 2));
            for (int f = 0; f < 4; f++)
            {
                var joints = new Transform[3];
                Transform parent = palmPivot;
                Vector3 pos = new Vector3(0, FingerHeights[f], 0.088f);
                Quaternion baseRot = Quaternion.Euler(FingerSpread[f], 0, 0);
                for (int j = 0; j < 3; j++)
                {
                    float len = FingerLengths[f][j];
                    float r0 = FingerRadius[f] * (1f - 0.12f * j), r1 = r0 * 0.88f;
                    joints[j] = Joint($"Finger {f} Joint {j}", parent, pos, j == 0 ? baseRot : Quaternion.identity);
                    var bone = Cached($"Witch Bone {len:F3} {r0:F4}", () => Bone(len, r0, r1));
                    Part("Bone", joints[j], bone, Mat.Glow, skin, Vector3.zero, Quaternion.identity, handRenderers);
                    if (j == 2)
                        Part("Nail", joints[j], nail, Mat.Lit, nails, new Vector3(s * r1 * 0.85f, 0, len * 0.55f), Quaternion.identity, handRenderers);
                    parent = joints[j];
                    pos = new Vector3(0, 0, len);
                }
                hand.fingers[f] = joints;
            }

            // Thumb
            hand.thumb = new Transform[3];
            float[] thumbLen = { 0.04f, 0.031f, 0.026f };
            Transform tp = palmPivot;
            Vector3 tpos = new Vector3(-s * 0.012f, 0.03f, 0.022f);
            for (int j = 0; j < 3; j++)
            {
                Quaternion rot = j == 0 ? Quaternion.LookRotation(new Vector3(-s * 0.35f, 0.5f, 0.8f), Vector3.up) : Quaternion.identity;
                hand.thumb[j] = Joint($"Thumb Joint {j}", tp, tpos, rot);
                float len = thumbLen[j], r0 = 0.0108f * (1f - 0.12f * j);
                Part("Bone", hand.thumb[j], Cached($"Witch Bone {len:F3} {r0:F4}", () => Bone(len, r0, r0 * 0.88f)), Mat.Glow, skin, Vector3.zero, Quaternion.identity, handRenderers);
                if (j == 2) Part("Nail", hand.thumb[j], nail, Mat.Lit, nails, new Vector3(0, r0 * 0.75f, len * 0.55f), Quaternion.Euler(0, 0, 90), handRenderers);
                tp = hand.thumb[j];
                tpos = new Vector3(0, 0, len);
            }

            // Bell sleeve around the wrist, with a dark trim
            var cuff = Cached("Witch Cuff", () =>
            {
                var mb = new MeshBuilder();
                mb.Append(MeshFactory.Lathe(new[]
                {
                    new Vector2(0.042f, -0.1f), new Vector2(0.049f, -0.05f), new Vector2(0.06f, -0.015f), new Vector2(0.068f, 0.005f),
                    new Vector2(0.063f, 0.005f), new Vector2(0.055f, -0.015f), new Vector2(0.045f, -0.05f), new Vector2(0.038f, -0.1f),
                }, 20), Vector3.zero, Quaternion.Euler(90, 0, 0), Vector3.one);
                return mb;
            });
            // The cuff hangs from the sleeve, not the hand: it sits at the wrist and points halfway between
            // the forearm and the hand (PoseArm), so the sleeve always runs into it with no gap. The rim
            // sits just behind the wrist, so the whole hand stays visible.
            hand.cuff = new GameObject("Witch Cuff " + tag).transform;
            hand.cuff.SetPositionAndRotation(root.TransformPoint(WristPoint), root.rotation);
            Part("Sleeve Cuff", hand.cuff, cuff, Mat.Fabric, robe, new Vector3(0, 0, 0.095f), Quaternion.identity, handRenderers);
            Part("Cuff Trim", hand.cuff, Cached("Witch Cuff Trim", () => MeshFactory.Torus(0.066f, 0.0045f, 24, 6)), Mat.Fabric, trim,
                new Vector3(0, 0, 0.1f), Quaternion.Euler(90, 0, 0), handRenderers);

            // The wrist itself: skin from inside the sleeve to the base of the palm, so there is never a
            // see-through gap between them, with a rounded joint where the palm bends.
            var wristTube = Part("Wrist", root, Cached("Witch Wrist", () => MeshFactory.Tube(
                new List<Vector3> { new Vector3(0, 0, -0.1f), new Vector3(0, 0, -0.05f), new Vector3(0, 0, 0f) },
                (t, a) => Mathf.Lerp(0.021f, 0.019f, t), 12, null, true, true)), Mat.Glow, skin, new Vector3(0, -0.003f, 0), Quaternion.identity, handRenderers);
            wristTube.localScale = new Vector3(0.72f, 1.25f, 1f);
            var wristJoint = Part("Wrist Joint", root, Cached("Witch Wrist Joint", () => MeshFactory.Sphere(2)), Mat.Glow, skin, new Vector3(0, -0.003f, 0.002f), Quaternion.identity, handRenderers);
            wristJoint.localScale = new Vector3(0.0148f, 0.0255f, 0.021f) * 2f;   // radii matching the wrist and the palm

            AddHandMask(root);
            AddHandMask(hand.cuff);

            hand.gripAction = Axis($"ntd-avatar-grip-{tag}", s > 0 ? "<XRController>{RightHand}/{Grip}" : "<XRController>{LeftHand}/{Grip}");
            hand.triggerAction = Axis($"ntd-avatar-trigger-{tag}", s > 0 ? "<XRController>{RightHand}/{Trigger}" : "<XRController>{LeftHand}/{Trigger}");
            return hand;
        }

        static InputAction Axis(string name, string path)
        {
            var a = new InputAction(name, InputActionType.Value, path, expectedControlType: "Axis");
            a.Enable();
            return a;
        }

        void BuildBody()
        {
            body = new GameObject("Witch Body").transform;
            feet = new GameObject("Witch Feet").transform;

            // Bodice, from the waist (y = 0) up to the shoulders; wider than deep.
            var torso = Cached("Witch Torso", () =>
            {
                var mb = new MeshBuilder();
                mb.Append(MeshFactory.Lathe(new[]
                {
                    new Vector2(0, -0.02f), new Vector2(0.12f, -0.02f), new Vector2(0.126f, 0.01f), new Vector2(0.13f, 0.09f), new Vector2(0.146f, 0.2f),
                    new Vector2(0.15f, 0.29f), new Vector2(0.138f, 0.36f), new Vector2(0.11f, 0.41f), new Vector2(0.07f, 0.44f), new Vector2(0, 0.45f),
                }, 24, 0.7f, 1f), Vector3.zero, Quaternion.identity, new Vector3(1.25f, 1f, 0.85f));
                return mb;
            });
            Part("Bodice", body, torso, Mat.Fabric, robe, Vector3.zero, Quaternion.identity, bodyRenderers);

            // Puffed shoulders
            var puff = Cached("Witch Puff", () => MeshFactory.Blob(31, 0.12f, 2, 0f, 0.3f));
            foreach (float side in new[] { -1f, 1f })
                Part("Shoulder", body, puff, Mat.Fabric, robe, new Vector3(side * 0.165f, 0.37f, 0), Quaternion.identity, bodyRenderers)
                    .localScale = new Vector3(0.13f, 0.11f, 0.13f);

            // Tall pointed collar at the back of the neck
            var spike = Cached("Witch Collar Point", () => MeshFactory.Blade(0.13f, t => 0.06f * (1f - t), 3, 0.5f, 0.2f, 0.6f));
            for (int i = 0; i < 5; i++)
            {
                float a = Mathf.Lerp(115f, 245f, i / 4f);
                float rad = a * Mathf.Deg2Rad;
                Part("Collar", body, spike, Mat.Fabric, trim, new Vector3(Mathf.Sin(rad) * 0.1f, 0.42f, Mathf.Cos(rad) * 0.075f), Quaternion.Euler(0, a, 0), bodyRenderers);
            }

            // Belt with a gold buckle
            var beltMesh = Cached("Witch Belt", () =>
            {
                var mb = new MeshBuilder();
                mb.Append(MeshFactory.Lathe(new[] { new Vector2(0.134f, -0.03f), new Vector2(0.134f, 0.03f) }, 24), Vector3.zero, Quaternion.identity, new Vector3(1.27f, 1f, 0.87f));
                return mb;
            });
            Part("Belt", body, beltMesh, Mat.Fabric, belt, new Vector3(0, 0.01f, 0), Quaternion.identity, bodyRenderers);
            Part("Buckle", body, Cached("Witch Buckle", () => MeshFactory.RoundedBox(new Vector3(0.055f, 0.05f, 0.012f), 0.006f)), Mat.Metal, gold,
                new Vector3(0, 0.01f, 0.121f), Quaternion.identity, bodyRenderers);

            // Pleated robe from the waist to the floor (1 unit long; scaled to the hip height each frame)
            var skirtMesh = Cached("Witch Skirt", () =>
            {
                var path = new List<Vector3>();
                for (int i = 0; i <= 10; i++) path.Add(new Vector3(0, -i / 10f, 0));
                var tube = MeshFactory.Tube(path, (t, a) => Mathf.Lerp(0.128f, 0.36f, Mathf.Pow(t, 0.85f)) * (1f + 0.08f * t * Mathf.Sin(a * 9f)), 36,
                    p => Mathf.Lerp(1f, 0.75f, -p.y), false, false);
                var mb = new MeshBuilder();
                mb.Append(tube, Vector3.zero, Quaternion.identity, new Vector3(1.22f, 1f, 0.9f));
                return mb;
            });
            skirt = Part("Robe", body, skirtMesh, Mat.Fabric, robe, new Vector3(0, 0.005f, 0), Quaternion.identity, bodyRenderers);

            // Pointed boots peeking out under the robe
            var boot = Cached("Witch Boot", () =>
            {
                var path = new List<Vector3> { new Vector3(0, 0.045f, -0.07f), new Vector3(0, 0.04f, 0.03f), new Vector3(0, 0.045f, 0.1f), new Vector3(0, 0.07f, 0.15f), new Vector3(0, 0.105f, 0.165f) };
                var mb = MeshFactory.Tube(path, (t, a) => Mathf.Lerp(0.048f, 0.004f, Mathf.Pow(t, 1.2f)) * (Mathf.Sin(a) < 0 ? 0.85f : 1f), 12, null, true, true);
                mb.Append(MeshFactory.Tube(new List<Vector3> { new Vector3(0, 0.03f, -0.06f), new Vector3(0, 0.3f, -0.06f) }, (t, a) => 0.046f, 12, null, false, false), Matrix4x4.identity);
                return mb;
            });
            foreach (float side in new[] { -1f, 1f })
                Part("Boot", feet, boot, Mat.Fabric, boots, new Vector3(side * 0.085f, 0, 0.06f), Quaternion.Euler(0, side * 8f, 0), bodyRenderers);

            // Sleeves from the shoulders to the wrists (unit length along +Y, stretched each frame)
            var upper = Cached("Witch Upper Sleeve", () => MeshFactory.Tube(new List<Vector3> { Vector3.zero, Vector3.up * 0.5f, Vector3.up }, (t, a) => Mathf.Lerp(0.052f, 0.044f, t), 12, null, true, true));
            // Closed at the wrist end, so looking into the cuff never shows the world through the sleeve.
            var fore = Cached("Witch Fore Sleeve", () => MeshFactory.Tube(new List<Vector3> { Vector3.zero, Vector3.up * 0.5f, Vector3.up }, (t, a) => Mathf.Lerp(0.044f, 0.041f, t), 12, null, true, true));
            // Rounded joints at the shoulder and the elbow, the width of the sleeve, so the two straight
            // sleeve pieces never open a gap when the arm bends.
            var ball = Cached("Witch Sleeve Joint", () => MeshFactory.Sphere(2));
            Transform SleeveJoint(string n, float radius)
            {
                var j = Part(n, null, ball, Mat.Fabric, robe, Vector3.zero, Quaternion.identity, bodyRenderers);
                j.localScale = Vector3.one * radius * 2f;
                return j;
            }
            leftArm = new Arm
            {
                upper = Part("Left Upper Sleeve", null, upper, Mat.Fabric, robe, Vector3.zero, Quaternion.identity, bodyRenderers),
                fore = Part("Left Fore Sleeve", null, fore, Mat.Fabric, robe, Vector3.zero, Quaternion.identity, bodyRenderers),
                shoulderJoint = SleeveJoint("Left Shoulder", 0.054f),
                elbowJoint = SleeveJoint("Left Elbow", 0.046f),
            };
            rightArm = new Arm
            {
                upper = Part("Right Upper Sleeve", null, upper, Mat.Fabric, robe, Vector3.zero, Quaternion.identity, bodyRenderers),
                fore = Part("Right Fore Sleeve", null, fore, Mat.Fabric, robe, Vector3.zero, Quaternion.identity, bodyRenderers),
                shoulderJoint = SleeveJoint("Right Shoulder", 0.054f),
                elbowJoint = SleeveJoint("Right Elbow", 0.046f),
            };
        }

        // ------------------------------------------------------------------ nightmare self vs dream self

        /// <summary>The dream self: a faint sparkle trail from the index finger. The hands never change colour.</summary>
        void AddSelfEffects(Hand h)
        {
            if (h == null) return;
            var tip = h.fingers[0][2];
            var trail = tip.gameObject.AddComponent<TrailRenderer>();
            trail.time = 0.35f;
            trail.startWidth = 0.01f;
            trail.endWidth = 0f;
            trail.minVertexDistance = 0.008f;
            trail.sharedMaterial = Mat.Particle;
            trail.startColor = new Color(1f, 0.95f, 0.75f, 0.6f);
            trail.endColor = new Color(1f, 0.9f, 0.6f, 0f);
            trail.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            trail.emitting = false;
            trails.Add(trail);
        }

        /// <summary>
        /// 0 = nightmare self, 1 = dream self. The hands stay normal hands in both; only the dream self
        /// leaves a faint sparkle trail.
        /// </summary>
        public void SetSelf(float t)
        {
            t = Mathf.Clamp01(t);
            if (Mathf.Abs(t - self) < 0.002f) return;
            self = t;
            foreach (var tr in trails) if (tr != null) tr.emitting = t > 0.6f;
        }

        /// <summary>The Wand Ceremony: a cloak of starlight settles on the shoulders.</summary>
        public void AddStarCloak()
        {
            if (cloak != null || body == null) return;
            var mesh = Cached("Star Cloak", () =>
            {
                var mb = new MeshBuilder();
                const int cols = 14, rows = 8;
                for (int side = 0; side < 2; side++)
                {
                    int start = mb.Count;
                    for (int i = 0; i <= rows; i++)
                    for (int j = 0; j <= cols; j++)
                    {
                        float v = i / (float)rows, u = j / (float)cols;
                        float a = Mathf.Lerp(100f, 260f, u) * Mathf.Deg2Rad;
                        float r = Mathf.Lerp(0.17f, 0.42f, v) + 0.02f * Mathf.Sin(u * 30f) * v;
                        var p = new Vector3(Mathf.Sin(a) * r * 1.15f, 0.42f - v * 1.25f, Mathf.Cos(a) * r);
                        var n = new Vector3(Mathf.Sin(a), 0.2f, Mathf.Cos(a)).normalized * (side == 0 ? 1f : -1f);
                        mb.Add(p, n, Mathf.Lerp(1f, 0.7f, v));
                    }
                    for (int i = 0; i < rows; i++)
                    for (int j = 0; j < cols; j++)
                    {
                        int a = start + i * (cols + 1) + j;
                        mb.Quad(a, a + 1, a + cols + 2, a + cols + 1);
                    }
                }
                return mb;
            });
            cloak = Part("Star Cloak", body, mesh, Mat.Glow, new Color(0.08f, 0.1f, 0.3f), Vector3.zero, Quaternion.identity, bodyRenderers);
            Mat.Tint(cloak.GetComponent<Renderer>(), new Color(0.1f, 0.12f, 0.35f), new Color(0.25f, 0.35f, 0.9f) * 0.6f);
            var stars = Fx.Stars(cloak);
            stars.transform.localPosition = new Vector3(0, -0.15f, -0.2f);
            Fx.Burst(cloak.position + Vector3.up * 0.3f, new Color(0.8f, 0.9f, 1f), 120, 2f, 0.05f, 2f);
        }

        // ------------------------------------------------------------------ animation

        void PoseFingers(Hand h)
        {
            if (h == null) return;
            float grip = Mathf.Clamp01(h.gripAction.ReadValue<float>());
            float trigger = Mathf.Clamp01(h.triggerAction.ReadValue<float>());
            if (rig.GripHeld(h.side > 0 ? rig.RightHand : rig.LeftHand)) grip = Mathf.Max(grip, 1f);
            float k = 1f - Mathf.Exp(-Time.deltaTime * 20f);
            // Holding a controller, the fingers rest wrapped around its handle. When the hand is fitted
            // to the controller, they close until they touch it (and never go into it).
            bool fit = Fitted(h);
            float restGrip = showControllers ? (fit ? 0.8f : 0.62f) : 0.3f;
            float restIndex = showControllers ? (fit ? 0.45f : 0.35f) : 0.2f;
            h.grip = Mathf.Lerp(h.grip, Mathf.Lerp(restGrip, fit ? 1f : 0.95f, grip), k);
            h.index = Mathf.Lerp(h.index, Mathf.Lerp(restIndex, fit ? 0.95f : 0.85f, trigger), k);

            for (int f = 0; f < 4; f++)
            {
                float curl = f == 0 ? h.index : h.grip * (1f + 0.05f * f);
                if (fit) curl = LimitCurl(h, f, curl);
                SetDigit(h, f, curl);
            }
            float thumb = fit ? Mathf.Lerp(0.35f, 0.9f, h.grip) : 0.15f + 0.45f * h.grip;
            if (fit) thumb = LimitCurl(h, 4, thumb);
            SetDigit(h, 4, thumb);
        }

        bool Fitted(Hand h) => fitHandsToController && showControllers && showHands && h.shape != null && h.holder != null;

        /// <summary>Poses finger 0-3 (index to pinky) or 4 (the thumb) at a curl of 0..1.</summary>
        void SetDigit(Hand h, int f, float curl)
        {
            if (f == 4)
            {
                h.thumb[1].localRotation = Quaternion.Euler(35f * curl, 0, 0);
                h.thumb[2].localRotation = Quaternion.Euler(45f * curl, 0, 0);
                return;
            }
            var j = h.fingers[f];
            j[0].localRotation = Quaternion.Euler(FingerSpread[f] * (1f - curl * 0.6f), 0, 0) * Quaternion.Euler(0, -h.side * 72f * curl, 0);
            j[1].localRotation = Quaternion.Euler(0, -h.side * 95f * curl, 0);
            j[2].localRotation = Quaternion.Euler(0, -h.side * 55f * curl, 0);
        }

        static readonly float[] ThumbLengths = { 0.04f, 0.031f, 0.026f };

        /// <summary>True when finger f at this curl would go into the controller.</summary>
        bool DigitHits(Hand h, int f, float curl)
        {
            SetDigit(h, f, curl);
            var joints = f == 4 ? h.thumb : h.fingers[f];
            for (int j = 0; j < 3; j++)
            {
                float len = f == 4 ? ThumbLengths[j] : FingerLengths[f][j];
                float r = (f == 4 ? 0.0108f : FingerRadius[f]) * (1f - 0.12f * j);
                // Skip the knuckle where the finger leaves the palm (the palm is fitted separately).
                for (int s = j == 0 ? 1 : 0; s < 3; s++)
                {
                    Vector3 p = joints[j].TransformPoint(new Vector3(0, 0, len * (0.4f + 0.3f * s)));
                    if (h.shape.Distance(h.holder.InverseTransformPoint(p)) < r * 0.85f) return true;
                }
            }
            return false;
        }

        /// <summary>The largest curl up to target at which the finger stays out of the controller.</summary>
        float LimitCurl(Hand h, int f, float target)
        {
            if (!DigitHits(h, f, target)) return target;
            if (DigitHits(h, f, 0f)) return target;   // already inside when straight: nothing sensible to do
            float lo = 0f, hi = target;
            for (int i = 0; i < 6; i++)
            {
                float mid = (lo + hi) * 0.5f;
                if (DigitHits(h, f, mid)) hi = mid; else lo = mid;
            }
            return lo;
        }

        // Points on the palm's surface (palm-pivot space), to check it against the controller.
        static Vector3[] palmSamples;

        static Vector3[] PalmSamples()
        {
            if (palmSamples != null) return palmSamples;
            var list = new List<Vector3>();
            Vector3 c = new Vector3(0, -0.001f, 0.045f), e = new Vector3(0.014f, 0.04f, 0.047f) - Vector3.one * 0.003f;
            for (int x = -1; x <= 1; x++)
            for (int y = -2; y <= 2; y++)
            for (int z = -2; z <= 2; z++)
            {
                if (Mathf.Abs(x) != 1 && Mathf.Abs(y) != 2 && Mathf.Abs(z) != 2) continue;   // surface only
                list.Add(c + new Vector3(e.x * x, e.y * y / 2f, e.z * z / 2f));
            }
            return palmSamples = list.ToArray();
        }

        void FitHands()
        {
            FitHand(left, leftController, leftShape);
            FitHand(right, rightController, rightShape);
        }

        /// <summary>Moves the hand out of the controller model, if the palm sits inside it.</summary>
        void FitHand(Hand h, Transform holder, ControllerShape shape)
        {
            if (h == null) return;
            h.holder = holder;
            h.shape = holder != null ? shape : null;
            h.root.localPosition = h.basePosition;
            if (!fitHandsToController || h.shape == null) return;

            var samples = PalmSamples();
            for (int iter = 0; iter < 16; iter++)
            {
                float worst = float.MaxValue;
                Vector3 worstP = Vector3.zero;
                foreach (var lp in samples)
                {
                    Vector3 p = holder.InverseTransformPoint(h.palmPivot.TransformPoint(lp));
                    float d = h.shape.Distance(p);
                    if (d < worst) { worst = d; worstP = p; }
                }
                float need = palmClearance - worst;
                if (need <= 0f) break;
                Vector3 g = h.shape.Gradient(worstP);
                if (g.sqrMagnitude < 1e-12f) break;
                Vector3 move = h.root.parent.InverseTransformVector(holder.TransformVector(g.normalized * (need + 0.0005f)));
                Vector3 pos = h.root.localPosition + move;
                Vector3 off = pos - h.basePosition;
                if (off.magnitude > maxPalmFit) { h.root.localPosition = h.basePosition + off.normalized * maxPalmFit; break; }
                h.root.localPosition = pos;
            }
        }

        void Follow()
        {
            if (rig == null || rig.Head == null || body == null) return;
            var head = rig.Head;
            float floorY = rig.Origin != null ? rig.Origin.position.y : head.position.y - 1.6f;
            float scale = Mathf.Clamp(rig.StandingHeight / 1.55f, 0.8f, 1.2f);

            // Body yaw follows the head, with a dead zone so glancing around doesn't spin the body.
            Vector3 flat = Vector3.ProjectOnPlane(head.forward, Vector3.up);
            if (flat.sqrMagnitude < 0.04f) flat = Vector3.ProjectOnPlane(head.up, Vector3.up) * (head.forward.y < 0f ? 1f : -1f);
            float headYaw = Mathf.Atan2(flat.x, flat.z) * Mathf.Rad2Deg;
            if (!yawSet) { bodyYaw = headYaw; yawSet = true; }
            float diff = Mathf.DeltaAngle(bodyYaw, headYaw);
            if (Mathf.Abs(diff) > 45f) bodyYaw += diff - Mathf.Sign(diff) * 45f;
            if (Application.isPlaying) bodyYaw = Mathf.MoveTowardsAngle(bodyYaw, headYaw, Time.deltaTime * 40f);
            var yaw = Quaternion.Euler(0, bodyYaw, 0);

            Vector3 neck = head.position - Vector3.up * neckDrop * scale - yaw * Vector3.forward * 0.09f * scale;
            Vector3 hip = neck - Vector3.up * 0.45f * scale;
            hip.y = Mathf.Max(hip.y, floorY + 0.3f);
            body.SetPositionAndRotation(hip, yaw);
            body.localScale = Vector3.one * scale;
            skirt.localScale = new Vector3(1f, Mathf.Max(0.2f, (hip.y - floorY) / scale), 1f);
            feet.SetPositionAndRotation(new Vector3(hip.x, floorY, hip.z), yaw);
            feet.localScale = Vector3.one * scale;

            float shoulderY = 0.38f * scale, shoulderX = 0.17f * scale;
            PoseArm(leftArm, left, hip + yaw * new Vector3(-shoulderX, shoulderY, 0), yaw, -1f, scale);
            PoseArm(rightArm, right, hip + yaw * new Vector3(shoulderX, shoulderY, 0), yaw, 1f, scale);
        }

        void PoseArm(Arm arm, Hand hand, Vector3 shoulder, Quaternion yaw, float side, float scale)
        {
            if (arm == null || hand == null || hand.root == null) return;
            Vector3 wrist = hand.root.TransformPoint(WristPoint);
            float l1 = upperArmLength * scale, l2 = forearmLength * scale;
            Vector3 d = wrist - shoulder;
            float len = Mathf.Max(0.001f, d.magnitude);
            Vector3 dir = d / len;
            Vector3 elbow;
            if (len >= l1 + l2 - 0.001f) elbow = shoulder + dir * l1;
            else
            {
                // Two-bone IK: the elbow bends down, out and back.
                float along = (l1 * l1 + len * len - l2 * l2) / (2f * len);
                float h = Mathf.Sqrt(Mathf.Max(0f, l1 * l1 - along * along));
                Vector3 pole = yaw * new Vector3(side * 0.6f, -1f, -0.4f);
                Vector3 bend = Vector3.ProjectOnPlane(pole, dir).normalized;
                elbow = shoulder + dir * along + bend * h;
            }
            Stretch(arm.upper, shoulder, elbow);
            arm.shoulderJoint.position = shoulder;
            arm.elbowJoint.position = elbow;

            // The cuff points halfway between the forearm and the hand, and the sleeve runs 4 cm into it.
            Vector3 fore = wrist - elbow;
            Vector3 foreDir = fore.sqrMagnitude > 1e-6f ? fore.normalized : hand.root.forward;
            Vector3 cuffDir = Vector3.Slerp(foreDir, hand.root.forward, 0.5f).normalized;
            Vector3 up = Vector3.ProjectOnPlane(hand.root.up, cuffDir);
            if (up.sqrMagnitude < 1e-6f) up = Vector3.up;
            if (hand.cuff != null) hand.cuff.SetPositionAndRotation(wrist, Quaternion.LookRotation(cuffDir, up));
            Stretch(arm.fore, elbow, wrist + cuffDir * 0.04f);
        }

        /// <summary>Where the sleeve meets the hand, in hand-root space (just behind the cuff's back edge).</summary>
        static readonly Vector3 WristPoint = new Vector3(0, -0.003f, -0.115f);

        static void Stretch(Transform t, Vector3 a, Vector3 b)
        {
            Vector3 d = b - a;
            float len = d.magnitude;
            t.SetPositionAndRotation(a, len > 1e-4f ? Quaternion.FromToRotation(Vector3.up, d / len) : Quaternion.identity);
            t.localScale = new Vector3(1f, Mathf.Max(0.001f, len), 1f);
        }
    }
}
