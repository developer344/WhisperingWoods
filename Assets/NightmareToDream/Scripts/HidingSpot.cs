using System.Collections.Generic;
using UnityEngine;

namespace NightmareToDream
{
    /// <summary>
    /// A bush the player can walk into and crouch in to hide in the nightmare. It no longer rustles when
    /// you walk by (play-testers expected a creature to jump out); when it's time to hide, the nearest
    /// bush glows and bounces softly, like a cushion inviting you in (Beckon). Only the dream's bushes, where the animal friends hide, rustle.
    /// </summary>
    public class HidingSpot : MonoBehaviour
    {
        public float radius = 2.2f;
        public static readonly List<HidingSpot> All = new List<HidingSpot>();

        float rustle, beckon;
        static Light beckonLight;
        static HidingSpot beckoning;
        float moteTimer;

        /// <summary>A bush (the trees you can crouch beside sway; bushes don't).</summary>
        public bool IsBush => GetComponent<Swayer>() == null;

        /// <summary>
        /// The bush shakes and rustles, with a squeak nearby: something small is in here (the dream's
        /// hidden friends, who do come out).
        /// </summary>
        public void Rustle()
        {
            rustle = 1f;
            { var c_p_Bush_Rustle = ProceduralAudio.Slot("Bush_Rustle", ProceduralAudio.Footstep, 1.6f, out var p_Bush_Rustle); Fx.PlayAt(c_p_Bush_Rustle, transform.position + Vector3.up * 0.5f, 0.45f, 1f, p_Bush_Rustle); }
        }

        /// <summary>
        /// The nightmare's "hide in here": the bush glows with soft moonlight and pale motes drift up from
        /// it, and it gives a slow, soft double bounce every second and a half (squash and stretch from the
    /// ground, no sound, no shaking), so it reads as "come in here", not as a creature inside.
        /// </summary>
        public void Beckon(float seconds = 4f)
        {
            beckon = Mathf.Max(beckon, seconds);
            beckoning = this;
        }

        void OnEnable() => All.Add(this);
        void OnDisable() { All.Remove(this); if (beckoning == this) beckoning = null; }

        public static HidingSpot Nearest(Vector3 p, out float distance)
        {
            HidingSpot best = null;
            distance = float.MaxValue;
            foreach (var s in All)
            {
                Vector3 d = s.transform.position - p; d.y = 0;
                float m = d.magnitude;
                if (m < distance) { distance = m; best = s; }
            }
            return best;
        }

        void Update()
        {
            if (rustle > 0f)
            {
                rustle -= Time.deltaTime;
                transform.localScale = Vector3.one * (1f + Mathf.Sin(rustle * 40f) * 0.03f * Mathf.Max(0f, rustle));
                if (rustle <= 0f) transform.localScale = Vector3.one;
            }

            if (beckon > 0f)
            {
                // Hidden inside, or another bush took over: the glow fades out.
                if (HideController.IsHidden || beckoning != this) beckon = Mathf.Min(beckon, 0.6f);
                beckon -= Time.deltaTime;
                if (beckonLight == null)
                {
                    beckonLight = new GameObject("Hiding Place Glow").AddComponent<Light>();
                    beckonLight.type = LightType.Point;
                    beckonLight.range = 3.2f;
                    beckonLight.color = new Color(0.65f, 0.8f, 1f);
                    beckonLight.shadows = LightShadows.None;
                }
                if (beckoning == this)
                {
                    float fade = Mathf.Clamp01(beckon / 0.6f);
                    float breathe = 0.6f + 0.4f * Mathf.Sin(Time.time * 2.2f);
                    beckonLight.transform.position = transform.position + Vector3.up * 0.9f;
                    beckonLight.intensity = 1.8f * breathe * fade;
                    beckonLight.enabled = beckon > 0f;
                    if (rustle <= 0f)
                    {
                        // Two soft bounces, then a rest: up to 7% taller and a little narrower.
                        float k = (Time.time % 1.5f) / 0.6f;
                        float b = k < 1f ? Mathf.Abs(Mathf.Sin(k * Mathf.PI * 2f)) * (1f - 0.5f * k) * fade : 0f;
                        transform.localScale = new Vector3(1f - 0.025f * b, 1f + 0.07f * b, 1f - 0.025f * b);
                    }
                    moteTimer -= Time.deltaTime;
                    if (moteTimer <= 0f && beckon > 0.6f)
                    {
                        moteTimer = 0.5f;
                        Fx.Burst(transform.position + Vector3.up * 0.5f + Random.insideUnitSphere * 0.5f, new Color(0.75f, 0.88f, 1f), 5, 0.2f, 0.03f, 1.5f);
                    }
                }
                if (beckon <= 0f && beckoning == this) { beckoning = null; beckonLight.enabled = false; }
                if (beckon <= 0f && rustle <= 0f) transform.localScale = Vector3.one;
            }
        }
    }
}
