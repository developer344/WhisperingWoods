using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit.Interactors;
using UnityEngine.XR.Interaction.Toolkit.Interactors.Visuals;
using UnityEngine.XR.Interaction.Toolkit.Locomotion.Movement;
using UnityEngine.XR.Interaction.Toolkit.Locomotion.Teleportation;

namespace NightmareToDream
{
    /// <summary>The two Virtual Subjectivenesses. The woods are the same in both; the player's body is not.</summary>
    public enum World { Nightmare, Dream }

    /// <summary>
    /// The Virtual Subjectiveness controller. The environment never changes: this switches who the
    /// player is, from the nightmare self (VS1) to the dream self (VS2), at the Shrine of Courage.
    ///
    /// Mappings (physical interface to logical interface):
    ///   joystick tilt  -> movement speed          VS1 slow and heavy    VS2 fast and light
    ///   joystick push  -> teleport                VS1 off               VS2 on
    ///   real head      -> virtual eye height      VS1 15 cm lower       VS2 15 cm higher
    ///   hand reach     -> what can be grabbed     VS1 arm's length      VS2 distance grab
    /// Felt body (perception): smoky vs glowing hands, breathing and a heartbeat rumble in the
    /// controllers, muffled vs open hearing, tunnel vision vs a full view.
    ///
    /// Comfort rule: the head always maps 1:1 to the view. Eye height changes only inside the white flash.
    /// </summary>
    public class WorldState : MonoBehaviour
    {
        public static WorldState Instance { get; private set; }
        public static World Current => Instance != null ? Instance.current : World.Nightmare;
        public static event Action<World> Changed;

        public World current = World.Nightmare;
        [Range(0, 1)] public float blend;

        [Header("VS1: the nightmare self")]
        public float nightmareMoveSpeed = 1.0f;
        public bool nightmareTeleport = false;
        public float nightmareEyeOffset = -0.15f;
        public bool nightmareDistanceGrab = false;
        public float nightmareLowPass = 900f;
        [Range(0, 1)] public float nightmareVignette = 0.9f;
        public float nightmareFogDensity = 0.07f;
        [Tooltip("Through fear everything looks dark and cold.")]
        public Color nightmareAmbient = new Color(0.06f, 0.07f, 0.12f);
        public Color nightmareFog = new Color(0.02f, 0.025f, 0.05f);
        public float nightmareMoon = 0.12f;

        [Header("VS2: the dream self")]
        public float dreamMoveSpeed = 3.0f;
        public bool dreamTeleport = true;
        public float dreamEyeOffset = 0.15f;
        public bool dreamDistanceGrab = true;
        public float dreamFogDensity = 0.03f;
        public Color dreamAmbient = new Color(0.2f, 0.22f, 0.32f);
        public Color dreamFog = new Color(0.1f, 0.12f, 0.22f);
        public float dreamMoon = 0.5f;
        public Light moon;

        [Header("Inner body (VS1)")]
        public float restingBpm = 68f;
        public float scaredBpm = 125f;

        /// <summary>0 = calm, 1 = terrified. Raised by the hoofbeats; only felt in VS1.</summary>
        public static float Fear => Stalker.Instance != null ? Stalker.Instance.intensity : 0.3f;

        readonly List<ContinuousMoveProvider> movers = new List<ContinuousMoveProvider>();
        readonly List<TeleportationProvider> teleporters = new List<TeleportationProvider>();
        readonly List<XRRayInteractor> teleportRays = new List<XRRayInteractor>();
        readonly List<NearFarInteractor> grabbers = new List<NearFarInteractor>();

        AudioSource breathing, heart;
        AudioLowPassFilter lowPass;
        Renderer vignette;
        Material vignetteMat;
        float beatTimer;
        bool transforming;

        void Awake() => Instance = this;

        void Start()
        {
            var rig = PlayerRig.Instance;
            movers.AddRange(FindObjectsByType<ContinuousMoveProvider>(FindObjectsInactive.Include));
            teleporters.AddRange(FindObjectsByType<TeleportationProvider>(FindObjectsInactive.Include));
            foreach (var ray in FindObjectsByType<XRRayInteractor>(FindObjectsInactive.Include))
                if (ray.name.Contains("Teleport")) teleportRays.Add(ray);
            grabbers.AddRange(FindObjectsByType<NearFarInteractor>(FindObjectsInactive.Include));

            if (rig != null)
            {
                lowPass = rig.Head.GetComponent<AudioLowPassFilter>();
                if (lowPass == null) lowPass = rig.Head.gameObject.AddComponent<AudioLowPassFilter>();
                BuildVignette(rig.Head);
            }
            breathing = Fx.Loop(gameObject, ProceduralAudio.Breathing, 0f);
            heart = Fx.Loop(gameObject, ProceduralAudio.Heartbeat, 0f);

            ApplyMappings(current);
            blend = current == World.Dream ? 1f : 0f;
            ApplyPerception();
        }

        /// <summary>The four mappings. Instant: call only while the view is hidden.</summary>
        void ApplyMappings(World w)
        {
            bool dream = w == World.Dream;
            foreach (var m in movers) if (m != null) m.moveSpeed = dream ? dreamMoveSpeed : nightmareMoveSpeed;
            bool teleport = dream ? dreamTeleport : nightmareTeleport;
            foreach (var t in teleporters) if (t != null) t.enabled = teleport;
            foreach (var ray in teleportRays)
            {
                if (ray == null) continue;
                var line = ray.GetComponent<XRInteractorLineVisual>();
                if (line != null) line.enabled = teleport;
                var lr = ray.GetComponent<LineRenderer>();
                if (lr != null && !teleport) lr.enabled = false;
            }
            bool far = dream ? dreamDistanceGrab : nightmareDistanceGrab;
            foreach (var g in grabbers) if (g != null) g.enableFarCasting = far;
            if (PlayerRig.Instance != null) PlayerRig.Instance.SetEyeOffset(dream ? dreamEyeOffset : nightmareEyeOffset);
        }

        /// <summary>True when the player can pull things from a distance (VS2).</summary>
        public static bool DistanceGrab => Instance != null && Instance.current == World.Dream ? Instance.dreamDistanceGrab : Instance != null && Instance.nightmareDistanceGrab;

        public void BecomeDream()
        {
            if (current == World.Dream || transforming) return;
            StartCoroutine(Transform());
        }

        IEnumerator Transform()
        {
            transforming = true;
            Fx.Play2D(ProceduralAudio.Chime, 0.9f, 0.7f);
            if (ScreenFader.Instance != null) yield return ScreenFader.Instance.FadeTo(1f, 0.6f, Color.white);
            else yield return new WaitForSeconds(0.6f);

            // Hidden by the flash: switch the mappings, including eye height.
            current = World.Dream;
            ApplyMappings(current);
            yield return new WaitForSeconds(0.4f);
            if (ScreenFader.Instance != null) ScreenFader.Instance.FadeTo(0f, 1.6f, Color.white);

            // The felt body changes in view, so the player sees their own hands change.
            for (float t = 0; t < 3f; t += Time.deltaTime)
            {
                blend = Mathf.SmoothStep(0f, 1f, t / 3f);
                yield return null;
            }
            blend = 1f;
            transforming = false;
            Changed?.Invoke(current);
        }

        void Update()
        {
            ApplyPerception();
            HeartbeatRumble();
            // Keep the teleport line hidden in VS1 (the rig re-enables its line renderer).
            if (current == World.Nightmare && !nightmareTeleport)
                foreach (var ray in teleportRays)
                {
                    if (ray == null) continue;
                    var lr = ray.GetComponent<LineRenderer>();
                    if (lr != null && lr.enabled) lr.enabled = false;
                }
        }

        void ApplyPerception()
        {
            float fearSelf = 1f - blend;
            if (lowPass != null) lowPass.cutoffFrequency = Mathf.Lerp(nightmareLowPass, 22000f, blend * blend);
            RenderSettings.fogDensity = Mathf.Lerp(nightmareFogDensity, dreamFogDensity, blend);
            RenderSettings.fogColor = Color.Lerp(nightmareFog, dreamFog, blend);
            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat;
            RenderSettings.ambientLight = Color.Lerp(nightmareAmbient, dreamAmbient, blend);
            if (moon != null) moon.intensity = Mathf.Lerp(nightmareMoon, dreamMoon, blend);
            var cam = PlayerRig.Instance != null ? PlayerRig.Instance.Head.GetComponent<Camera>() : null;
            if (cam != null) { cam.clearFlags = CameraClearFlags.SolidColor; cam.backgroundColor = RenderSettings.fogColor; }
            if (vignetteMat != null)
            {
                float a = nightmareVignette * fearSelf * Mathf.Lerp(0.85f, 1f, Fear);
                vignetteMat.color = new Color(0f, 0f, 0f, a);
                vignette.enabled = a > 0.01f;
            }
            if (breathing != null)
            {
                breathing.volume = 0.3f * fearSelf * Mathf.Lerp(0.6f, 1f, Fear) * (HideController.IsHidden ? 0.6f : 1f);
                breathing.pitch = Mathf.Lerp(0.9f, 1.25f, Fear);
            }
            if (heart != null)
            {
                heart.volume = Mathf.Lerp(0.12f, 0.55f, Fear) * fearSelf;
                heart.pitch = Bpm / 60f;
            }
            if (WitchAvatar.Instance != null) WitchAvatar.Instance.SetSelf(blend);
        }

        float Bpm => Mathf.Lerp(restingBpm, scaredBpm, Fear);

        /// <summary>VS1: each heartbeat thumps in both controllers, harder as the hoofbeats close in.</summary>
        void HeartbeatRumble()
        {
            if (blend > 0.5f) return;
            beatTimer -= Time.deltaTime;
            if (beatTimer > 0f) return;
            beatTimer = 60f / Bpm;
            float amp = Mathf.Lerp(0.08f, 0.55f, Fear) * (1f - blend * 2f);
            PlayerRig.Haptic(0, amp, 0.07f);
            StartCoroutine(SecondBeat(amp * 0.6f));
        }

        IEnumerator SecondBeat(float amp)
        {
            yield return new WaitForSeconds(0.28f * 60f / Bpm);
            PlayerRig.Haptic(0, amp, 0.05f);
        }

        /// <summary>Tunnel vision: a head-locked ring that darkens the edges of the view.</summary>
        void BuildVignette(Transform head)
        {
            var go = new GameObject("Tunnel Vision");
            go.transform.SetParent(head, false);
            go.transform.localPosition = new Vector3(0, 0, 0.12f);
            go.transform.localScale = Vector3.one * 0.6f;
            go.AddComponent<MeshFilter>().sharedMesh = MeshFactory.Quad().ToMesh("Vignette Quad");
            vignette = go.AddComponent<MeshRenderer>();
            vignette.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            vignetteMat = new Material(Mat.Get(Mat.Transparent)) { mainTexture = VignetteTexture(), renderQueue = 4990, name = "Tunnel Vision" };
            vignette.sharedMaterial = vignetteMat;
        }

        static Texture2D VignetteTexture()
        {
            const int s = 128;
            var tex = new Texture2D(s, s, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            for (int y = 0; y < s; y++)
            for (int x = 0; x < s; x++)
            {
                float r = Vector2.Distance(new Vector2(x, y), new Vector2(s / 2f - 0.5f, s / 2f - 0.5f)) / (s / 2f);
                float a = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.32f, 0.78f, r));
                tex.SetPixel(x, y, new Color(1, 1, 1, a));
            }
            tex.Apply();
            return tex;
        }

        void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }
    }
}
