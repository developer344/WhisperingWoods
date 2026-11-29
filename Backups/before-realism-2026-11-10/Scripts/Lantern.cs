using UnityEngine;

namespace NightmareToDream
{
    /// <summary>
    /// The lantern the player holds in the left hand. It is empty at the start; each
    /// caught firefly makes it brighter. In the nightmare the fireflies get sleepy and
    /// the player shakes the controller to wake them up (matching behaviour: in the
    /// dream, shaking levitates objects instead).
    /// </summary>
    public class Lantern : MonoBehaviour
    {
        public static Lantern Instance { get; private set; }

        public int firefliesNeeded = 5;
        public Light glow;
        public Light beam;
        public Renderer core;
        public Vector3 handOffset = new Vector3(0f, -0.1f, 0.06f);

        [Header("Sleepy fireflies")]
        public float secondsUntilSleepy = 60f;
        [Range(0.1f, 1f)] public float minimumEnergy = 0.35f;
        public float maxRange = 14f;
        public float maxIntensity = 2.4f;

        public int Fireflies { get; private set; }
        public bool IsLit { get; private set; }
        public float Energy { get; private set; } = 1f;
        public float Fill => Mathf.Clamp01(Fireflies / (float)Mathf.Max(1, firefliesNeeded));
        public Vector3 CorePosition => core != null ? core.transform.position : transform.position;

        bool warnedSleepy;
        float shakeCooldown;

        void Awake() => Instance = this;

        void Start()
        {
            var rig = PlayerRig.Instance;
            if (rig != null)
            {
                transform.SetParent(rig.LeftHand, false);
                transform.localPosition = handOffset;
                transform.localRotation = Quaternion.identity;
            }
            Refresh();
        }

        public void AddFirefly()
        {
            Fireflies++;
            Energy = 1f;
            warnedSleepy = false;
            Fx.Play2D(ProceduralAudio.Chime, 0.35f, 1.4f + Fireflies * 0.08f);
            if (!IsLit && Fireflies >= firefliesNeeded)
            {
                IsLit = true;
                if (GameFlow.Instance != null) GameFlow.Instance.OnLanternLit();
            }
            else if (!IsLit)
            {
                PromptUI.Show($"{Fireflies} / {firefliesNeeded} fireflies", 2f);
            }
        }

        void Update()
        {
            var rig = PlayerRig.Instance;
            shakeCooldown -= Time.deltaTime;

            if (WorldState.Current == World.Nightmare && IsLit)
            {
                Energy = Mathf.Max(minimumEnergy, Energy - Time.deltaTime * (1f - minimumEnergy) / secondsUntilSleepy);
                if (Energy < 0.6f && !warnedSleepy)
                {
                    warnedSleepy = true;
                    PromptUI.Show("The fireflies are getting sleepy... Shake your lantern to wake them up!", 5f);
                }
                if (rig != null && rig.LeftShaking && shakeCooldown <= 0f)
                {
                    shakeCooldown = 1f;
                    if (Energy < 0.95f)
                    {
                        Energy = 1f;
                        warnedSleepy = false;
                        Fx.Burst(CorePosition, new Color(1f, 0.95f, 0.5f), 25, 1f, 0.03f);
                        Fx.Play2D(ProceduralAudio.Chime, 0.3f, 1.8f);
                    }
                }
            }
            else
            {
                Energy = 1f;
            }
            Refresh();
        }

        void Refresh()
        {
            float fill = Fill;
            float flicker = 0.9f + 0.1f * Mathf.PerlinNoise(Time.time * 6f, 0.3f);
            float brightness = Mathf.Lerp(0.05f, 1f, fill) * Energy * flicker;
            if (glow != null)
            {
                glow.intensity = maxIntensity * brightness;
                glow.range = Mathf.Lerp(1.2f, maxRange, fill) * Mathf.Lerp(0.5f, 1f, Energy);
            }
            if (beam != null)
            {
                beam.intensity = maxIntensity * 1.5f * brightness;
                beam.range = Mathf.Lerp(2f, maxRange + 4f, fill) * Mathf.Lerp(0.6f, 1f, Energy);
            }
            Mat.Tint(core, new Color(1f, 0.9f, 0.5f), new Color(1f, 0.85f, 0.4f) * (0.2f + 2.5f * brightness));
        }
    }
}
