using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactables;

namespace NightmareToDream
{
    /// <summary>
    /// The apprentice's wand. In the tower room it lies on the nightstand to be picked up; in the woods
    /// it is already in the right hand (attachToRightHand).
    ///
    /// VS1: dark until five glowflies touch its tip. The light then fades as the glowflies get sleepy,
    ///      and shaking the wand wakes them (the shake behaviour). Touching the woods dims it.
    /// VS2: wide, warm and steady. Shaking it casts Levitara instead (see BodyBehaviours).
    /// Three rune marks on the shaft light up as the runes are earned.
    /// </summary>
    public class Wand : MonoBehaviour
    {
        public static Wand Instance { get; private set; }

        public Transform tip;
        public Renderer tipRenderer;
        public Light tipLight;
        public Renderer[] runeMarks;
        public bool attachToRightHand = true;
        public Vector3 handOffset = new Vector3(0f, -0.012f, -0.05f);

        [Header("Glowflies (VS1)")]
        public int glowfliesNeeded = 5;
        public float secondsUntilSleepy = 40f;
        [Range(0.05f, 1f)] public float minimumEnergy = 0.2f;
        public float maxRange = 12f, maxIntensity = 2.2f;

        public int Glowflies { get; private set; }
        public bool IsLit { get; private set; }
        public float Energy { get; private set; } = 1f;
        public int Runes { get; private set; }
        public bool Permanent { get; private set; }
        public bool IsHeld => attachToRightHand || (grab != null && grab.isSelected);
        public float Fill => Permanent ? 1f : Mathf.Clamp01(Glowflies / (float)Mathf.Max(1, glowfliesNeeded));

        XRGrabInteractable grab;
        TrailRenderer trail;
        bool fadingAnnounced, wokenOnce;
        float shakeCooldown, sleepyClock;

        void Awake()
        {
            Instance = this;
            grab = GetComponent<XRGrabInteractable>();
            if (tip == null) tip = transform;
            trail = tip.gameObject.AddComponent<TrailRenderer>();
            trail.time = 0.5f;
            trail.startWidth = 0.015f;
            trail.endWidth = 0f;
            trail.minVertexDistance = 0.01f;
            trail.sharedMaterial = Mat.Particle;
            trail.startColor = new Color(1f, 0.92f, 0.6f, 0.8f);
            trail.endColor = new Color(1f, 0.7f, 0.4f, 0f);
            trail.emitting = false;
        }

        /// <summary>Puts the wand in the right hand for good (the tower does this if it was never picked up).</summary>
        public void AttachToRightHand() => AttachToRightHand(false);

        /// <summary>
        /// The wand stays in the right hand without holding grip (as in the woods). force: even if a hand
        /// is holding it with a grab right now (it is let go and moves to the right hand), which frees
        /// the grip for picking flowers.
        /// </summary>
        public void AttachToRightHand(bool force)
        {
            if (grab != null && grab.isSelected)
            {
                if (!force) return;
                grab.enabled = false;   // lets go of the grab
            }
            attachToRightHand = true;
            Start();
        }

        void Start()
        {
            var rig = PlayerRig.Instance;
            if (attachToRightHand && rig != null)
            {
                if (grab != null) grab.enabled = false;
                var rb = GetComponent<Rigidbody>();
                if (rb != null) rb.isKinematic = true;
                transform.SetParent(rig.RightHand, false);
                transform.localPosition = handOffset;
                transform.localRotation = Quaternion.identity;
            }
            Refresh();
        }

        static readonly float[] CatchScale = { 1f, 1.1225f, 1.2599f, 1.3348f, 1.4983f, 1.6818f, 1.8877f, 2f };

        /// <summary>A glowfly touched the tip.</summary>
        public void AddGlowfly()
        {
            Glowflies++;
            Energy = 1f;
            sleepyClock = 0f;
            {
                // Or one Glowfly_Catch file: each glowfly climbs a major scale from the file's own pitch (do re mi fa sol, then up).
                // Without it: the old generated chime, rising 0.08 per glowfly.
                // Designed notes win: Glowfly_Catch_1 .. _5 are played in order (one per glowfly), at their own pitch.
                var c_p_Glowfly_Catch = ProceduralAudio.Variant("Glowfly_Catch", Mathf.Clamp(Glowflies - 1, 0, 4));
                float p_Glowfly_Catch = 1f;
                if (c_p_Glowfly_Catch == null)
                {
                    c_p_Glowfly_Catch = ProceduralAudio.Slot("Glowfly_Catch", ProceduralAudio.Chime, 1.4f + Glowflies * 0.08f, out p_Glowfly_Catch, keepPitch: true);
                    if (ProceduralAudio.HasFile("Glowfly_Catch")) p_Glowfly_Catch = CatchScale[Mathf.Clamp(Glowflies - 1, 0, CatchScale.Length - 1)];
                }
                Fx.Play2D(c_p_Glowfly_Catch, 0.35f, p_Glowfly_Catch);
            }
            Fx.Burst(tip.position, new Color(1f, 0.95f, 0.5f), 18, 0.6f, 0.025f);
            if (!IsLit && Glowflies >= glowfliesNeeded)
            {
                IsLit = true;
                if (WoodsFlow.Instance != null) WoodsFlow.Instance.OnWandLit();
            }
            // No counter pop-up: each glowfly's chime is a step higher, and the wand glows brighter.
        }

        public void AddRune()
        {
            if (Runes >= 3) return;
            Runes++;
            Fx.Burst(tip.position, new Color(0.7f, 0.9f, 1f), 50, 1.4f, 0.04f, 1.5f);
            { var c_p_Rune_Collect = ProceduralAudio.Slot("Rune_Collect", ProceduralAudio.Chime, 1f + Runes * 0.15f, out var p_Rune_Collect, keepPitch: true); Fx.Play2D(c_p_Rune_Collect, 0.7f, p_Rune_Collect); }
        }

        float flare;

        /// <summary>A short burst of light (the tower's practice: a shake makes the wand flare).</summary>
        public void Flare(float seconds = 1.2f) => flare = Mathf.Max(flare, seconds);

        /// <summary>The woods push back (VS1 touch): the light dims.</summary>
        public void Dim(float amount)
        {
            if (Permanent || WorldState.Current == World.Dream) return;
            Energy = Mathf.Max(minimumEnergy, Energy - amount);
        }

        /// <summary>The Wand Ceremony: the unicorn's horn makes the light permanent.</summary>
        public void MakePermanent()
        {
            Permanent = true;
            IsLit = true;
            Energy = 1f;
            Fx.Burst(tip.position, new Color(1f, 0.95f, 0.8f), 150, 2.5f, 0.05f, 2f);
        }

        void Update()
        {
            shakeCooldown -= Time.deltaTime;
            var rig = PlayerRig.Instance;
            trail.emitting = IsHeld && (IsLit || WorldState.Current == World.Dream);

            if (WorldState.Instance != null && WorldState.Current == World.Nightmare && IsLit && !Permanent)
            {
                sleepyClock += Time.deltaTime;
                if (sleepyClock > secondsUntilSleepy * 0.3f)
                    Energy = Mathf.Max(minimumEnergy, Energy - Time.deltaTime * (1f - minimumEnergy) / (secondsUntilSleepy * 0.7f));
                if (Energy < 0.6f && !fadingAnnounced)
                {
                    fadingAnnounced = true;
                    if (WoodsFlow.Instance != null) WoodsFlow.Instance.OnWandFading();
                }
                if (rig != null && rig.RightShaking && shakeCooldown <= 0f)
                {
                    shakeCooldown = 0.8f;
                    if (Energy < 0.95f || !wokenOnce)
                    {
                        Energy = 1f;
                        sleepyClock = 0f;
                        Fx.Burst(tip.position, new Color(1f, 0.95f, 0.5f), 25, 1f, 0.03f);
                        { var c_p_Wand_Wake = ProceduralAudio.Slot("Wand_Wake", ProceduralAudio.Chime, 1.8f, out var p_Wand_Wake); Fx.Play2D(c_p_Wand_Wake, 0.3f, p_Wand_Wake); }
                        if (fadingAnnounced && !wokenOnce)
                        {
                            wokenOnce = true;
                            if (WoodsFlow.Instance != null) WoodsFlow.Instance.OnWandWoken();
                        }
                    }
                }
            }
            else if (WorldState.Current == World.Dream)
            {
                Energy = 1f;
            }
            Refresh();
        }

        void Refresh()
        {
            bool dream = WorldState.Instance != null && WorldState.Current == World.Dream;
            float fill = dream ? 1f : Fill;
            float flicker = dream || Permanent ? 1f : 0.88f + 0.12f * Mathf.PerlinNoise(Time.time * 7f, 0.4f);
            float brightness = Mathf.Lerp(0.03f, 1f, fill) * Energy * flicker;
            if (WorldState.Instance == null && !Permanent) brightness = 0.15f; // tower room: a faint glimmer
            if (flare > 0f) { flare -= Time.deltaTime; brightness = Mathf.Max(brightness, Mathf.Clamp01(flare * 1.5f)); }
            if (tipLight != null)
            {
                tipLight.intensity = maxIntensity * brightness * (dream ? 1.2f : 1f);
                tipLight.range = Mathf.Lerp(1f, maxRange, fill) * Mathf.Lerp(0.45f, 1f, Energy) * (dream ? 1.5f : 1f);
                tipLight.color = dream ? new Color(1f, 0.9f, 0.7f) : new Color(1f, 0.92f, 0.6f);
            }
            Mat.Tint(tipRenderer, new Color(1f, 0.93f, 0.6f), new Color(1f, 0.85f, 0.45f) * (0.15f + 3f * brightness));
            // The board, on the wand too: a rune you carry pulses bright blue (take it to the shrine);
            // a rune already in the shrine glows a steady gold; an empty mark is dark.
            if (runeMarks != null)
            {
                int placed = Shrine.Instance != null ? Shrine.Instance.Placed : 0;
                for (int i = 0; i < runeMarks.Length; i++)
                {
                    if (i < placed) Mat.Tint(runeMarks[i], new Color(1f, 0.85f, 0.45f), new Color(1f, 0.8f, 0.4f) * 0.9f);
                    else if (i < Runes) Mat.Tint(runeMarks[i], new Color(0.7f, 0.9f, 1f), new Color(0.5f, 0.8f, 1f) * (1.6f + 1.2f * Mathf.Sin(Time.time * 4f + i)));
                    else Mat.Tint(runeMarks[i], new Color(0.1f, 0.1f, 0.12f), Color.black);
                }
            }
        }
    }
}
