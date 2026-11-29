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
    /// Editor debug keys (no headset needed):
    ///   F6 toggle crouch · F7 whistle/call · F8 shake · F9 toggle dance · F12 toggle cover head
    /// </summary>
    [DefaultExecutionOrder(-100)]
    public class PlayerRig : MonoBehaviour
    {
        public static PlayerRig Instance { get; private set; }

        [Header("Body detection (tune these on the headset)")]
        [Range(0.4f, 0.95f)] public float crouchRatio = 0.72f;
        public float coverDistance = 0.22f;
        public float mouthDistance = 0.16f;
        public float shakeThreshold = 4f;
        [Range(0.1f, 1f)] public float danceThreshold = 0.65f;
        public float danceHandSpeed = 0.5f;

        [Header("Whistle (microphone)")]
        public bool useMicrophone = true;
        public float whistleLoudness = 0.04f;

        public Transform Head { get; private set; }
        public Transform LeftHand { get; private set; }
        public Transform RightHand { get; private set; }
        public Transform Origin { get; private set; }

        public float StandingHeight { get; private set; } = 1.5f;
        public float HeadHeight => Head.position.y - Origin.position.y;
        public bool IsCrouching => debugCrouch || HeadHeight < StandingHeight * crouchRatio;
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

        InputAction leftGrip, rightGrip, leftTrigger, rightTrigger, primary;

        Vector3 prevLeft, prevRight, prevHeadLocal, prevHeadWorld, leftVel, rightVel;
        float handAtMouthTime, heightSampleTime;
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

            prevLeft = Local(LeftHand.position);
            prevRight = Local(RightHand.position);
            prevHeadLocal = Local(Head.position);
            prevHeadWorld = Head.position;
        }

        void OnDestroy()
        {
            foreach (var a in new[] { leftGrip, rightGrip, leftTrigger, rightTrigger, primary })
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

        static bool Near(Transform t, Vector3 p, float d) => t != null && (t.position - p).sqrMagnitude < d * d;
        Vector3 Local(Vector3 world) => Origin.InverseTransformPoint(world);

        public bool GripHeld(Transform hand) => hand == LeftHand ? leftGrip.IsPressed() : rightGrip.IsPressed();
        public bool AnyGripHeld => leftGrip.IsPressed() || rightGrip.IsPressed();
        public bool TriggerPressedThisFrame => leftTrigger.WasPressedThisFrame() || rightTrigger.WasPressedThisFrame() || DebugKey(Key.Enter);
        public bool PrimaryPressedThisFrame => primary.WasPressedThisFrame() || DebugKey(Key.Backspace);

        public static bool DebugKey(Key key)
        {
#if UNITY_EDITOR
            var kb = Keyboard.current;
            return kb != null && kb[key].wasPressedThisFrame;
#else
            return false;
#endif
        }

        void Update()
        {
            float dt = Mathf.Max(Time.deltaTime, 1e-4f);

            // Standing height: learn it in the first seconds, then keep the tallest pose seen.
            heightSampleTime += dt;
            float h = HeadHeight;
            if (heightSampleTime < 1f) StandingHeight = Mathf.Max(1f, h);
            else if (h > StandingHeight) StandingHeight = h;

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
