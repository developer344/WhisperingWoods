using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit.Interactors;
using UnityEngine.XR.Interaction.Toolkit.Interactors.Visuals;
using UnityEngine.XR.Interaction.Toolkit.Locomotion.Jump;
using UnityEngine.XR.Interaction.Toolkit.Locomotion.Movement;
using UnityEngine.XR.Interaction.Toolkit.Locomotion.Teleportation;
using UnityEngine.XR.Interaction.Toolkit.Locomotion.Turning;

namespace NightmareToDream
{
    /// <summary>The two Virtual Subjectivenesses. The woods are the same in both; the player's body is not.</summary>
    public enum World { Nightmare, Dream }

    /// <summary>
    /// The Virtual Subjectiveness controller. The environment never changes: this switches who the
    /// player is, from the nightmare self (VS1) to the dream self (VS2), at the Shrine of Courage.
    ///
    /// Movement mappings (physical interface to logical interface), and what the player should feel:
    ///   left stick tilt  -> walking speed     VS1 1 m/s: heavy, dragging     VS2 3 m/s: light, quick
    ///   right stick push -> teleport          VS1 off: every step is earned  VS2 on: you hop where you look
    ///   right stick side -> turning           VS1 30° steps, slow to repeat  VS2 45° steps, quick
    ///   A button         -> jump height       VS1 0.45 m: barely lifts       VS2 1.6 m: floaty
    ///   your steps       -> footfalls         VS1 heavy thuds in both hands  VS2 soft, silent hands
    ///   real head        -> eye height        VS1 15 cm lower: woods loom    VS2 15 cm higher: you see far
    /// Felt body (perception): smoky vs glowing hands, breathing and a heartbeat rumble in the
    /// controllers, muffled vs open hearing, tunnel vision vs a full view. A card on the left wrist
    /// says, in the player's words, which self they are and what it can do.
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
        [Tooltip("Seconds the nightmare low-pass takes to open fully after the change to dream (slower than the visual blend).")]
        public float filterOpenSeconds = 9f;
        float filterBlend;

        [Header("VS1: the nightmare self")]
        public float nightmareMoveSpeed = 1.0f;
        public bool nightmareTeleport = false;
        public float nightmareEyeOffset = -0.15f;
        public float nightmareJumpHeight = 0.45f;
        [Tooltip("Snap turn angle and the pause before the next turn.")]
        public float nightmareTurnAmount = 30f, nightmareTurnDelay = 0.7f;
        [Tooltip("Metres per footstep (heavy, short strides).")]
        public float nightmareStride = 1f;
        public float nightmareLowPass = 2500f;
        [Range(0, 1)] public float nightmareVignette = 1f;
        [Tooltip("Tunnel vision: you see clearly only within this angle of the centre of your view (degrees).")]
        public float nightmareClearAngle = 15f;
        [Tooltip("Beyond this angle from the centre, the view is fully dark (degrees).")]
        public float nightmareDarkAngle = 34f;
        [Tooltip("A dark filter over the whole nightmare view (0 = none).")]
        [Range(0, 1)] public float nightmareDarkFilter = 0.32f;
        public Color nightmareFilterColor = new Color(0.01f, 0.0f, 0.04f);
        [Tooltip("Cold glitter drifting in the air around you in the nightmare (sparkles per second).")]
        public float nightmareGlitter = 140f;
        public float nightmareFogDensity = 0.07f;
        [Tooltip("Through fear everything looks dark and cold.")]
        public Color nightmareAmbient = new Color(0.06f, 0.07f, 0.12f);
        public Color nightmareFog = new Color(0.02f, 0.025f, 0.05f);
        public float nightmareMoon = 0.12f;
        public Color nightmareMoonColor = new Color(0.55f, 0.6f, 0.95f);

        [Header("VS2: the dream self")]
        public float dreamMoveSpeed = 3.0f;
        public bool dreamTeleport = true;
        public float dreamEyeOffset = 0.15f;
        public float dreamJumpHeight = 1.6f;
        public float dreamTurnAmount = 45f, dreamTurnDelay = 0.3f;
        public float dreamStride = 1.3f;
        [Tooltip("The dream is a bright, sunny day.")]
        public float dreamFogDensity = 0.007f;
        public Color dreamAmbient = new Color(0.62f, 0.66f, 0.72f);
        [Tooltip("Also the sky colour.")]
        public Color dreamFog = new Color(0.68f, 0.84f, 0.98f);
        [Tooltip("The moon light becomes the sun.")]
        public float dreamMoon = 1.15f;
        public Color dreamSunColor = new Color(1f, 0.95f, 0.84f);
        [Tooltip("Birdsong in the dream (0 = off).")]
        public float dreamBirdsong = 0.22f;
        [Tooltip("Volume of the nightmare woods bed (Resources/Audio/AMB_Nightmare), if that file exists.")]
        public float nightmareAmbience = 0.9f;
        [Tooltip("Volume of the random breathing layer in the nightmare (Resources/Audio/Breath_Layer), if that file exists.")]
        public float nightmareBreathLayer = 0.5f;
        [Tooltip("Volume of the distant animals layer in the nightmare (Resources/Audio/AMB_Nightmare_Animals), if that file exists.")]
        public float nightmareAnimals = 0.8f;
        [Tooltip("How far the camera draws, in metres (fog hides what lies beyond).")]
        public float viewDistance = 160f;
        public Light moon;

        [Header("Inner body (VS1)")]
        public float restingBpm = 52f;
        public float scaredBpm = 125f;

        /// <summary>0 = calm, 1 = terrified. Raised by the hoofbeats; only felt in VS1.</summary>
        public static float Fear => Stalker.Instance != null ? Stalker.Instance.intensity : 0.3f;

        readonly List<ContinuousMoveProvider> movers = new List<ContinuousMoveProvider>();
        readonly List<TeleportationProvider> teleporters = new List<TeleportationProvider>();
        readonly List<XRRayInteractor> teleportRays = new List<XRRayInteractor>();
        readonly List<NearFarInteractor> grabbers = new List<NearFarInteractor>();
        readonly List<JumpProvider> jumpers = new List<JumpProvider>();
        readonly List<SnapTurnProvider> snapTurns = new List<SnapTurnProvider>();
        readonly List<ContinuousTurnProvider> smoothTurns = new List<ContinuousTurnProvider>();
        Vector3 lastStepHead;
        float strideLeft;
        bool hasStepHead;

        AudioSource breathing, heart, heartFear, birds, nightBed, breathLayer, animalsBed;
        float breathNext = 8f, breathEnd, breathStart;
        AudioLowPassFilter lowPass;
        Renderer vignette;
        Material vignetteMat;
        ParticleSystem glitter;
        Transform head;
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
            jumpers.AddRange(FindObjectsByType<JumpProvider>(FindObjectsInactive.Include));
            snapTurns.AddRange(FindObjectsByType<SnapTurnProvider>(FindObjectsInactive.Include));
            smoothTurns.AddRange(FindObjectsByType<ContinuousTurnProvider>(FindObjectsInactive.Include));

            if (rig != null)
            {
                lowPass = rig.Head.GetComponent<AudioLowPassFilter>();
                if (lowPass == null) lowPass = rig.Head.gameObject.AddComponent<AudioLowPassFilter>();
                head = rig.Head;
                BuildVignette(rig.Head);
                BuildGlitter();
            }
            breathing = Fx.Loop(gameObject, ProceduralAudio.Breathing, 0f);
            heart = Fx.Loop(gameObject, ProceduralAudio.Heartbeat, 0f);
            // Optional second heartbeat for high fear (Resources/Audio/Heartbeat_Fear): crossfades in as fear rises.
            // Same 1 s length and pitch as Heartbeat, started together, so both stay on the same beat.
            var fearBeat = ProceduralAudio.File("Heartbeat_Fear");
            if (fearBeat != null) heartFear = Fx.Loop(gameObject, fearBeat, 0f);
            birds = Fx.Loop(gameObject, ProceduralAudio.Slot("AMB_Dream", ProceduralAudio.Birdsong), 0f);
            // The nightmare woods had no bed of their own: only if a file exists.
            var nightFile = ProceduralAudio.File("AMB_Nightmare");
            if (nightFile != null) nightBed = Fx.Loop(gameObject, nightFile, 0f);
            // Random breathing layer: fades in now and then, at a random point of the file (its left/right movement is Xime's ping-pong delay, baked in).
            var breathFile = ProceduralAudio.File("Breath_Layer");
            if (breathFile != null) breathLayer = Fx.Loop(gameObject, breathFile, 0f);
            // Distant animals moving left/right, far in the woods (Xime asked for an enveloping layer).
            var animalsFile = ProceduralAudio.File("AMB_Nightmare_Animals");
            if (animalsFile != null) { animalsBed = Fx.Loop(gameObject, animalsFile, 0f); animalsBed.time = UnityEngine.Random.Range(0f, animalsFile.length - 1f); }
            if (rig != null && rig.Head.GetComponent<Camera>() != null) rig.Head.GetComponent<Camera>().farClipPlane = viewDistance;

            ApplyMappings(current);
            blend = current == World.Dream ? 1f : 0f;
            ApplyPerception();
            Badges.SetSelfCard(SelfCard(current));
        }

        /// <summary>The wrist card: who you are now, in the player's words.</summary>
        static string SelfCard(World w) => w == World.Dream
            ? "<b>DREAM SELF</b>\nlight, quick steps · high jumps\ntall: you see far\nyou can teleport"
            : "<b>NIGHTMARE SELF</b>\nheavy, slow steps · low jumps\nsmall: the woods loom\nno teleport";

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
            // No distance grab in either self: you only grab what your hand reaches.
            foreach (var g in grabbers) if (g != null) g.enableFarCasting = false;
            foreach (var j in jumpers) if (j != null) j.jumpHeight = dream ? dreamJumpHeight : nightmareJumpHeight;
            foreach (var st in snapTurns)
            {
                if (st == null) continue;
                st.turnAmount = dream ? dreamTurnAmount : nightmareTurnAmount;
                st.debounceTime = dream ? dreamTurnDelay : nightmareTurnDelay;
            }
            foreach (var ct in smoothTurns) if (ct != null) ct.turnSpeed = dream ? 120f : 40f;
            if (PlayerRig.Instance != null) PlayerRig.Instance.SetEyeOffset(dream ? dreamEyeOffset : nightmareEyeOffset);
        }


        public void BecomeDream()
        {
            if (current == World.Dream || transforming) return;
            StartCoroutine(Transform());
        }

        IEnumerator Transform()
        {
            transforming = true;
            { var c_p_Transition_ToDream = ProceduralAudio.Slot("Transition_ToDream", ProceduralAudio.Chime, 0.7f, out var p_Transition_ToDream); Fx.Play2D(c_p_Transition_ToDream, 0.9f, p_Transition_ToDream); }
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
            Badges.SetSelfCard(SelfCard(current));
            Changed?.Invoke(current);
        }

        void Update()
        {
            ApplyPerception();
            HeartbeatRumble();
            Footfalls();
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
            // The filter opens more slowly than the picture, so the dream's brightness arrives gradually.
            filterBlend = blend <= 0f ? 0f : Mathf.MoveTowards(filterBlend, blend, Time.deltaTime / Mathf.Max(0.1f, filterOpenSeconds));
            float fk = Mathf.SmoothStep(0f, 1f, filterBlend);
            if (lowPass != null) lowPass.cutoffFrequency = Mathf.Lerp(nightmareLowPass, 22000f, fk * fk);
            RenderSettings.fogDensity = Mathf.Lerp(nightmareFogDensity, dreamFogDensity, blend);
            RenderSettings.fogColor = Color.Lerp(nightmareFog, dreamFog, blend);
            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat;
            RenderSettings.ambientLight = Color.Lerp(nightmareAmbient, dreamAmbient, blend);
            if (moon != null)
            {
                moon.intensity = Mathf.Lerp(nightmareMoon, dreamMoon, blend);
                moon.color = Color.Lerp(nightmareMoonColor, dreamSunColor, blend);
            }
            if (birds != null) birds.volume = dreamBirdsong * Mathf.Sqrt(blend);   // birds arrive right after the flash
            if (nightBed != null) nightBed.volume = nightmareAmbience * fearSelf;
            if (animalsBed != null) animalsBed.volume = nightmareAnimals * fearSelf;
            if (breathLayer != null)
            {
                float now = Time.time;
                if (now >= breathNext)
                {
                    breathStart = now; breathEnd = now + UnityEngine.Random.Range(7f, 14f);
                    breathNext = breathEnd + UnityEngine.Random.Range(10f, 25f);
                    breathLayer.time = UnityEngine.Random.Range(0f, breathLayer.clip.length - 1f);
                }
                float k = 0f;
                if (now < breathEnd)
                {
                    float u = Mathf.InverseLerp(breathStart, breathEnd, now);
                    k = Mathf.SmoothStep(0f, 1f, Mathf.Min(u * 4f, (1f - u) * 4f, 1f));
                }
                breathLayer.volume = nightmareBreathLayer * fearSelf * k;
            }
            var cam = PlayerRig.Instance != null ? PlayerRig.Instance.Head.GetComponent<Camera>() : null;
            if (cam != null) { cam.clearFlags = CameraClearFlags.SolidColor; cam.backgroundColor = RenderSettings.fogColor; }
            if (vignetteMat != null)
            {
                float a = nightmareVignette * fearSelf * Mathf.Lerp(0.97f, 1f, Fear);
                vignetteMat.color = new Color(1f, 1f, 1f, a);
                vignette.enabled = a > 0.01f;
            }
            if (glitter != null)
            {
                var em = glitter.emission;
                em.rateOverTime = nightmareGlitter * fearSelf * fearSelf;
                if (head != null) glitter.transform.position = head.position;
            }
            if (breathing != null)
            {
                breathing.volume = 0.3f * fearSelf * Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.35f, 0.8f, Fear)) * (HideController.IsHidden ? 0.6f : 1f);
                breathing.pitch = Mathf.Lerp(0.9f, 1.25f, Fear);
            }
            if (heart != null)
            {
                float hv = Mathf.Lerp(0.12f, 0.55f, Fear) * fearSelf;
                float mixFear = heartFear != null ? Mathf.SmoothStep(0f, 1f, Fear) : 0f;
                // With a fear heartbeat file there is no heartbeat while calm: it fades in with fear (design choice, Dec 1).
                heart.volume = heartFear != null ? 0f : hv;
                heart.pitch = Bpm / 60f;
                if (heartFear != null)
                {
                    heartFear.volume = hv * mixFear;
                    heartFear.pitch = heart.pitch;
                    if (heartFear.timeSamples != heart.timeSamples && Mathf.Abs(heartFear.timeSamples - heart.timeSamples) > 2400)
                        heartFear.timeSamples = heart.timeSamples;   // keep both loops on the same beat
                }
            }
            if (WitchAvatar.Instance != null) WitchAvatar.Instance.SetSelf(blend);
        }

        float Bpm => Mathf.Lerp(restingBpm, scaredBpm, Fear);

        /// <summary>
        /// Footfalls as you move (stick or real walking): the nightmare self takes short, heavy steps you
        /// hear and feel as a thud in both hands; the dream self long, soft ones you barely hear.
        /// </summary>
        void Footfalls()
        {
            var rig = PlayerRig.Instance;
            if (rig == null) return;
            Vector3 h = rig.Head.position; h.y = 0;
            if (!hasStepHead) { lastStepHead = h; hasStepHead = true; return; }
            float moved = Vector3.Distance(h, lastStepHead);
            lastStepHead = h;
            if (moved > 0.8f || HideController.IsHidden) return;   // a teleport, or hiding
            bool dream = current == World.Dream;
            strideLeft -= moved;
            if (strideLeft > 0f) return;
            strideLeft = dream ? dreamStride : nightmareStride;
            if (dream) { var c_p_Step_Dream = ProceduralAudio.Slot("Step_Dream", ProceduralAudio.Footstep, UnityEngine.Random.Range(1.4f, 1.6f), out var p_Step_Dream); Fx.Play2D(c_p_Step_Dream, 0.1f, p_Step_Dream); }
            else
            {
                { var c_p_Step_Nightmare = ProceduralAudio.Slot("Step_Nightmare", ProceduralAudio.Footstep, UnityEngine.Random.Range(0.6f, 0.7f), out var p_Step_Nightmare); Fx.Play2D(c_p_Step_Nightmare, 0.24f, p_Step_Nightmare); }
                PlayerRig.Haptic(0, 0.18f, 0.05f);
            }
        }

        /// <summary>VS1: each heartbeat thumps in both controllers, harder as the hoofbeats close in.</summary>
        void HeartbeatRumble()
        {
            if (blend > 0.5f) return;
            // Hiding (scene 6): silence, and the heartbeat goes still too.
            if (HideController.IsHidden) { beatTimer = 0.4f; return; }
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

        const float VignetteDistance = 1f, VignetteHalfSize = 3f;   // covers about 70 degrees each way

        /// <summary>
        /// Tunnel vision and the dark filter: a head-locked panel a metre ahead, drawn over everything
        /// (NTD/Overlay), so it lines up in both eyes. Clear in the middle, dark at the edges, and the
        /// whole view a little darker.
        /// </summary>
        void BuildVignette(Transform head)
        {
            // Unity's quad, because the texture needs UVs (the generated meshes have none).
            var go = GameObject.CreatePrimitive(PrimitiveType.Quad);
            go.name = "Tunnel Vision";
            Destroy(go.GetComponent<Collider>());
            go.transform.SetParent(head, false);
            go.transform.localPosition = new Vector3(0, 0, VignetteDistance);
            go.transform.localScale = Vector3.one * VignetteHalfSize * 2f;
            vignette = go.GetComponent<MeshRenderer>();
            vignette.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            vignette.sortingOrder = 100;
            vignetteMat = new Material(Mat.Get(Mat.Overlay)) { mainTexture = VignetteTexture(), name = "Tunnel Vision" };
            vignetteMat.renderQueue = 4990;
            vignette.sharedMaterial = vignetteMat;
        }

        Texture2D VignetteTexture()
        {
            const int s = 256;
            var tex = new Texture2D(s, s, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            Color c = nightmareFilterColor;
            for (int y = 0; y < s; y++)
            for (int x = 0; x < s; x++)
            {
                // Distance from the centre on the panel, turned into an angle from the centre of the view.
                float r = Vector2.Distance(new Vector2(x, y), new Vector2(s / 2f - 0.5f, s / 2f - 0.5f)) / (s / 2f) * VignetteHalfSize;
                float angle = Mathf.Atan2(r, VignetteDistance) * Mathf.Rad2Deg;
                float edge = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(nightmareClearAngle, nightmareDarkAngle, angle));
                float a = Mathf.Lerp(nightmareDarkFilter, 1f, edge);
                tex.SetPixel(x, y, new Color(c.r, c.g, c.b, a));
            }
            tex.Apply();
            return tex;
        }

        /// <summary>Tiny cold sparkles that twinkle in the air all around the player in the nightmare.</summary>
        void BuildGlitter()
        {
            var go = new GameObject("Nightmare Glitter");
            go.transform.SetParent(transform, false);
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main;
            main.loop = true;
            main.playOnAwake = false;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.startLifetime = new ParticleSystem.MinMaxCurve(1.2f, 2.6f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.02f, 0.08f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.025f, 0.065f);
            main.startColor = new ParticleSystem.MinMaxGradient(new Color(0.92f, 0.95f, 1f), new Color(0.82f, 0.7f, 1f));
            main.gravityModifier = 0.004f;
            main.maxParticles = 800;
            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Sphere;
            shape.radius = 3.5f;
            shape.radiusThickness = 0.75f;   // not right in your face
            // Twinkle: flare up, dim, flare again, gone.
            var size = ps.sizeOverLifetime;
            size.enabled = true;
            size.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(
                new Keyframe(0f, 0f), new Keyframe(0.12f, 1f), new Keyframe(0.3f, 0.25f),
                new Keyframe(0.5f, 0.9f), new Keyframe(0.7f, 0.2f), new Keyframe(0.85f, 0.7f), new Keyframe(1f, 0f)));
            var noise = ps.noise;
            noise.enabled = true;
            noise.strength = 0.08f;
            noise.frequency = 0.4f;
            var r = go.GetComponent<ParticleSystemRenderer>();
            r.sharedMaterial = Mat.Particle;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            glitter = ps;
            var em = ps.emission;
            em.rateOverTime = nightmareGlitter * (1f - blend);
            ps.Play();
        }

        void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }
    }
}
