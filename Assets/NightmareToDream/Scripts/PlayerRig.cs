using UnityEngine;
using UnityEngine.InputSystem;
using Unity.XR.CoreUtils;
#if UNITY_ANDROID && !UNITY_EDITOR
using UnityEngine.Android;
#endif

namespace NightmareToDream
{
    /// <summary>
    /// Finds the XR rig (head + both controllers) and turns raw tracking into the
    /// body behaviours the game uses: crouching, covering the head, hand-to-mouth
    /// whistle, shaking a controller and dancing.
    ///
    /// It also owns the two body mappings that are not locomotion: eye height (SetEyeOffset)
    /// and controller vibration (Haptic).
    ///
    /// Editor debug keys (no headset needed):
    ///   F6 toggle crouch · F7 whistle/call · F8 shake · F9 toggle dance · F12 toggle cover head
    ///   Enter = trigger · Backspace = A/X button · H = B/Y button (hint)
    /// </summary>
    [DefaultExecutionOrder(-100)]
    public class PlayerRig : MonoBehaviour
    {
        public static PlayerRig Instance { get; private set; }

        [Header("Crouch / sit (tune these on the headset)")]
        [Tooltip("Crouching when the head is below this fraction of the standing height...")]
        [Range(0.5f, 0.95f)] public float crouchHeightRatio = 0.8f;
        [Tooltip("...or when it is this many metres below the standing height (whichever is easier to reach).")]
        public float crouchDrop = 0.28f;
        [Tooltip("Stand up this much higher than the crouch line to stop crouching, so the state doesn't flicker.")]
        public float crouchHysteresis = 0.05f;
        [Tooltip("A light buzz on both controllers when a crouch is detected.")]
        public bool crouchHaptics = true;

        [Header("Other body detection")]
        public float coverDistance = 0.22f;
        public float mouthDistance = 0.16f;
        public float shakeThreshold = 4f;
        [Range(0.1f, 1f)] public float danceThreshold = 0.5f;
        public float danceHandSpeed = 0.35f;

        [Header("Whistle (microphone)")]
        public bool useMicrophone = true;
        public float whistleLoudness = 0.04f;

        public Transform Head { get; private set; }
        public Transform LeftHand { get; private set; }
        public Transform RightHand { get; private set; }
        public Transform Origin { get; private set; }
        public XROrigin XR { get; private set; }

        /// <summary>Extra virtual eye height added on top of the real one (VS mapping). Never animated.</summary>
        public float EyeOffset { get; private set; }

        public float StandingHeight { get; private set; } = 1.5f;
        public float HeadHeight => Head.position.y - Origin.position.y - EyeOffset;
        public bool IsCrouching => debugCrouch || crouching;
        /// <summary>Head height below which the player counts as crouching (metres above the floor).</summary>
        public float CrouchLine => Mathf.Max(StandingHeight * crouchHeightRatio, StandingHeight - crouchDrop);
        public bool IsCoveringHead => debugCover ||
            (Near(LeftHand, Head.position, coverDistance) && Near(RightHand, Head.position, coverDistance));
        public Vector3 Mouth => Head.position - Head.up * 0.09f + Head.forward * 0.06f;
        public bool HandAtMouth => Near(LeftHand, Mouth, mouthDistance) || Near(RightHand, Mouth, mouthDistance);

        public float MicLevel { get; private set; }
        public bool MicActive => micClip != null;
        /// <summary>The "call" sign: a hand at the mouth (and a whistle, when a microphone is available).</summary>
        public bool IsCalling => debugCallPulse > 0f ||
            (handAtMouthTime > 0.3f && (!MicActive || MicLevel > whistleLoudness));

        public float HeadSpeed { get; private set; }
        public float MoveSpeed { get; private set; }
        public float LeftShake { get; private set; }
        public float RightShake { get; private set; }
        public bool LeftShaking => debugShakePulse > 0f || LeftShake > shakeThreshold;
        public bool RightShaking => debugShakePulse > 0f || RightShake > shakeThreshold;
        public float DanceLevel { get; private set; }
        public bool IsDancing => debugDance || DanceLevel > danceThreshold;

        InputAction leftGrip, rightGrip, leftTrigger, rightTrigger, primary, secondary, rightStick, next, menu;

        Vector3 prevLeft, prevRight, prevHeadLocal, prevHeadWorld, leftVel, rightVel;
        float handAtMouthTime, heightSampleTime, lastHeadHeight;
        bool crouching;
#pragma warning disable 0649 // debug flags are only set in the editor
        bool debugCrouch, debugCover, debugDance;
#pragma warning restore 0649
        float debugCallPulse, debugShakePulse;

        AudioClip micClip;
        readonly float[] micBuf = new float[256];
        float micRetry;
#if UNITY_ANDROID && !UNITY_EDITOR
        bool askedPermission;
#endif

        void Awake()
        {
            Instance = this;
            var xr = FindAnyObjectByType<XROrigin>();
            XR = xr;
            if (xr != null)
            {
                Origin = xr.transform;
                Head = xr.Camera != null ? xr.Camera.transform : null;
                LeftHand = FindDeep(xr.transform, "Left Controller");
                RightHand = FindDeep(xr.transform, "Right Controller");
            }
            if (Head == null && Camera.main != null) Head = Camera.main.transform;
            if (Head == null)
            {
                var cam = new GameObject("Fallback Camera").AddComponent<Camera>();
                cam.tag = "MainCamera";
                cam.transform.position = new Vector3(0, 1.6f, 0);
                Head = cam.transform;
            }
            if (Origin == null) Origin = Head.parent != null ? Head.parent : Head;
            if (LeftHand == null) LeftHand = MakeFallbackHand("Fallback Left Hand", -0.2f);
            if (RightHand == null) RightHand = MakeFallbackHand("Fallback Right Hand", 0.2f);

            leftGrip = Button("ntd-left-grip", "<XRController>{LeftHand}/{GripButton}");
            rightGrip = Button("ntd-right-grip", "<XRController>{RightHand}/{GripButton}");
            leftTrigger = Button("ntd-left-trigger", "<XRController>{LeftHand}/{TriggerButton}");
            rightTrigger = Button("ntd-right-trigger", "<XRController>{RightHand}/{TriggerButton}");
            primary = Button("ntd-primary", "<XRController>{LeftHand}/{PrimaryButton}", "<XRController>{RightHand}/{PrimaryButton}");
            secondary = Button("ntd-secondary", "<XRController>{LeftHand}/{SecondaryButton}", "<XRController>{RightHand}/{SecondaryButton}");
            // X (left thumb): "next" on a message. Only A jumps (XRI's jump is bound to the right hand).
            next = Button("ntd-next", "<XRController>{LeftHand}/{PrimaryButton}");
            // The left Menu button (the right one belongs to the system): held, it skips the tutorial.
            menu = Button("ntd-menu", "<XRController>{LeftHand}/{MenuButton}", "<XRController>{LeftHand}/menu");
            rightStick = new InputAction("ntd-right-stick", InputActionType.Value, "<XRController>{RightHand}/{Primary2DAxis}");
            rightStick.Enable();

            // Keeps the head out of walls and trees when the player walks in the real room.
            if (XR != null && GetComponent<HeadCollision>() == null) gameObject.AddComponent<HeadCollision>();
            // Starts the rig on the floor, and lifts it back if it ever falls through.
            if (XR != null && GetComponent<GroundGuard>() == null) gameObject.AddComponent<GroundGuard>();
            // No distance grab anywhere (the rig's default has it on): you grab only what your hand reaches.
            foreach (var g in FindObjectsByType<UnityEngine.XR.Interaction.Toolkit.Interactors.NearFarInteractor>(FindObjectsInactive.Include))
                g.enableFarCasting = false;
            // Picking flowers with either hand (grip near a flower).
            if (GetComponent<FlowerPicker>() == null) gameObject.AddComponent<FlowerPicker>();
            // The hidden audio check (both thumbsticks clicked together).
            if (GetComponent<AudioCheck>() == null) gameObject.AddComponent<AudioCheck>();
            // Draws small things and lights only nearby, and nothing beyond the fog.
            if (GetComponent<RenderDistance>() == null) gameObject.AddComponent<RenderDistance>();

            prevLeft = Local(LeftHand.position);
            prevRight = Local(RightHand.position);
            prevHeadLocal = Local(Head.position);
            prevHeadWorld = Head.position;
        }

        void OnDestroy()
        {
            foreach (var a in new[] { leftGrip, rightGrip, leftTrigger, rightTrigger, primary, secondary, rightStick, next, menu })
                a?.Dispose();
            if (micClip != null) Microphone.End(null);
            if (Instance == this) Instance = null;
        }

        Transform MakeFallbackHand(string name, float x)
        {
            var t = new GameObject(name).transform;
            t.SetParent(Head, false);
            t.localPosition = new Vector3(x, -0.3f, 0.4f);
            return t;
        }

        static InputAction Button(string name, params string[] paths)
        {
            var a = new InputAction(name, InputActionType.Button);
            foreach (var p in paths) a.AddBinding(p);
            a.Enable();
            return a;
        }

        public static Transform FindDeep(Transform root, string name)
        {
            if (root.name == name) return root;
            foreach (Transform c in root)
            {
                var r = FindDeep(c, name);
                if (r != null) return r;
            }
            return null;
        }

        /// <summary>
        /// Moves the virtual eyes up or down relative to the real head (positive = taller).
        /// Call it only while the view is hidden (a fade or a flash): the head must never visibly drift.
        /// </summary>
        public void SetEyeOffset(float metres)
        {
            EyeOffset = metres;
            ApplyEyeOffset();
        }

        /// <summary>
        /// XROrigin resets its camera offset when tracking starts or the origin mode changes,
        /// so the offset is re-applied every frame on top of whatever height it wants.
        /// </summary>
        void ApplyEyeOffset()
        {
            if (XR == null || XR.CameraFloorOffsetObject == null) return;
            float baseY = XR.CurrentTrackingOriginMode == UnityEngine.XR.TrackingOriginModeFlags.Floor ? 0f : XR.CameraYOffset;
            var t = XR.CameraFloorOffsetObject.transform;
            var p = t.localPosition;
            float target = baseY + EyeOffset;
            if (Mathf.Abs(p.y - target) > 0.001f) { p.y = target; t.localPosition = p; }
        }

        void LateUpdate() => ApplyEyeOffset();

        /// <summary>Vibrates the left (-1), right (+1) or both (0) controllers.</summary>
        public static void Haptic(int hand, float amplitude, float seconds)
        {
            amplitude = Mathf.Clamp01(amplitude);
            if (amplitude <= 0f) return;
            if (hand <= 0) SendHaptic(UnityEngine.XR.XRNode.LeftHand, amplitude, seconds);
            if (hand >= 0) SendHaptic(UnityEngine.XR.XRNode.RightHand, amplitude, seconds);
        }

        static void SendHaptic(UnityEngine.XR.XRNode node, float amplitude, float seconds)
        {
            var device = UnityEngine.XR.InputDevices.GetDeviceAtXRNode(node);
            if (device.isValid) device.SendHapticImpulse(0u, amplitude, seconds);
        }

        static bool Near(Transform t, Vector3 p, float d) => t != null && (t.position - p).sqrMagnitude < d * d;
        Vector3 Local(Vector3 world) => Origin.InverseTransformPoint(world);

        public bool GripHeld(Transform hand) => hand == LeftHand ? leftGrip.IsPressed() : rightGrip.IsPressed();
        public bool AnyGripHeld => leftGrip.IsPressed() || rightGrip.IsPressed();
        public bool TriggerPressedThisFrame => leftTrigger.WasPressedThisFrame() || rightTrigger.WasPressedThisFrame() || DebugKey(Key.Enter);
        public bool PrimaryPressedThisFrame => primary.WasPressedThisFrame() || DebugKey(Key.Backspace);
        /// <summary>The right thumbstick (x: turn, y forward: teleport aim).</summary>
        public Vector2 RightStick => rightStick != null ? rightStick.ReadValue<Vector2>() : Vector2.zero;
        /// <summary>B or Y: ask Pip for a hint.</summary>
        /// <summary>X: skip to the next message.</summary>
        public bool NextPressedThisFrame => next.WasPressedThisFrame() || DebugKey(Key.N);
        /// <summary>The left Menu button is held (Tab in the editor).</summary>
        public bool MenuHeld => menu.IsPressed() || DebugHeld(Key.Tab);
        public bool HintPressedThisFrame => secondary.WasPressedThisFrame() || DebugKey(Key.H);

        public static bool DebugKey(Key key)
        {
#if UNITY_EDITOR
            var kb = Keyboard.current;
            return kb != null && kb[key].wasPressedThisFrame;
#else
            return false;
#endif
        }

        /// <summary>A keyboard key held down, in the editor only.</summary>
        public static bool DebugHeld(Key key)
        {
#if UNITY_EDITOR
            var kb = Keyboard.current;
            return kb != null && kb[key].isPressed;
#else
            return false;
#endif
        }

        void Update()
        {
            float dt = Mathf.Max(Time.deltaTime, 1e-4f);

            UpdateCrouch(dt);

            // Hand velocities in rig space, so walking with the joystick does not count as shaking or dancing.
            Vector3 l = Local(LeftHand.position), r = Local(RightHand.position), hl = Local(Head.position);
            Vector3 lv = (l - prevLeft) / dt, rv = (r - prevRight) / dt;
            LeftShake = ShakeEnergy(LeftShake, lv, leftVel, dt);
            RightShake = ShakeEnergy(RightShake, rv, rightVel, dt);
            leftVel = lv; rightVel = rv;
            HeadSpeed = ((hl - prevHeadLocal) / dt).magnitude;
            Vector3 hw = Head.position - prevHeadWorld; hw.y = 0;
            MoveSpeed = hw.magnitude / dt;
            prevLeft = l; prevRight = r; prevHeadLocal = hl; prevHeadWorld = Head.position;

            bool bothMoving = lv.magnitude > danceHandSpeed && rv.magnitude > danceHandSpeed;
            DanceLevel += ((bothMoving ? 1f : 0f) - DanceLevel) * (1f - Mathf.Exp(-dt / 1.2f));

            handAtMouthTime = HandAtMouth ? handAtMouthTime + dt : 0f;
            debugCallPulse -= dt;
            debugShakePulse -= dt;

            UpdateMic();
            UpdateDebugKeys();
        }

        /// <summary>
        /// Standing height is learned in the first second, then follows the tallest pose seen. Tracking
        /// glitches (the head can't jump 25 cm in one frame) are ignored, and while upright the value
        /// slowly settles back toward the real head height, so one spike can't make crouching impossible.
        /// </summary>
        void UpdateCrouch(float dt)
        {
            float h = HeadHeight;
            heightSampleTime += dt;
            bool glitch = heightSampleTime > 0.1f && Mathf.Abs(h - lastHeadHeight) > 0.25f;
            lastHeadHeight = h;
            if (heightSampleTime < 1f) StandingHeight = Mathf.Clamp(h, 1f, 2.2f);
            else if (!glitch)
            {
                if (h > StandingHeight) StandingHeight = Mathf.Min(h, 2.2f);
                else if (!crouching && h > StandingHeight - 0.1f) StandingHeight = Mathf.Max(h, StandingHeight - 0.005f * dt);
            }

            float line = CrouchLine;
            bool was = crouching;
            if (!glitch) crouching = crouching ? h < line + crouchHysteresis : h < line;
            if (crouching && !was && crouchHaptics) Haptic(0, 0.2f, 0.06f);
        }

        static float ShakeEnergy(float energy, Vector3 v, Vector3 prevV, float dt)
        {
            float accel = ((v - prevV) / dt).magnitude;
            if (accel > 15f && accel < 400f) energy += accel * dt; // ignore tracking glitches
            return energy * Mathf.Exp(-3f * dt);
        }

        void UpdateMic()
        {
            if (!useMicrophone) return;
            if (micClip == null)
            {
                micRetry -= Time.deltaTime;
                if (micRetry > 0f) return;
                micRetry = 2f;
#if UNITY_ANDROID && !UNITY_EDITOR
                if (!Permission.HasUserAuthorizedPermission(Permission.Microphone))
                {
                    if (!askedPermission) { Permission.RequestUserPermission(Permission.Microphone); askedPermission = true; }
                    return;
                }
#endif
                if (Microphone.devices.Length == 0) return;
                micClip = Microphone.Start(null, true, 1, 16000);
                return;
            }
            int pos = Microphone.GetPosition(null) - micBuf.Length;
            if (pos < 0) return;
            micClip.GetData(micBuf, pos);
            float sum = 0f;
            foreach (var s in micBuf) sum += s * s;
            MicLevel = Mathf.Sqrt(sum / micBuf.Length);
        }

        void UpdateDebugKeys()
        {
#if UNITY_EDITOR
            if (DebugKey(Key.F6)) { debugCrouch = !debugCrouch; Debug.Log("[NTD] Crouch: " + debugCrouch); }
            if (DebugKey(Key.F7)) { debugCallPulse = 0.2f; Debug.Log("[NTD] Call / whistle"); }
            if (DebugKey(Key.F8)) { debugShakePulse = 0.2f; Debug.Log("[NTD] Shake"); }
            if (DebugKey(Key.F9)) { debugDance = !debugDance; Debug.Log("[NTD] Dance: " + debugDance); }
            if (DebugKey(Key.F12)) { debugCover = !debugCover; Debug.Log("[NTD] Cover head: " + debugCover); }
#endif
        }
    }
}
