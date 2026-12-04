using System.Collections;
using UnityEngine;

namespace NightmareToDream
{
    /// <summary>
    /// Pip, the small glowing owl who gives every hint.
    /// Tower room: lands on the windowsill.
    /// VS1: far away between the trees, flickering, out of reach. Pointing at Pip does nothing.
    /// VS2: bright and close at your shoulder. Point the wand at Pip and press the trigger to see your spells.
    /// </summary>
    public class Pip : MonoBehaviour
    {
        public static Pip Instance { get; private set; }

        public enum Mode { Perched, Far, Close }

        public Mode mode = Mode.Perched;
        public Transform perch;
        public Light glow;
        public Renderer[] eyes;
        public Transform leftWing, rightWing;
        public float farDistance = 7f;

        [Header("Close (dream) companion")]
        [Tooltip("How far from your head Pip likes to hover, in metres.")]
        public Vector2 closeDistance = new Vector2(0.9f, 1.8f);
        [Tooltip("How far to either side of where you look Pip roams, in degrees (it keeps out of the very centre).")]
        public Vector2 closeAngle = new Vector2(12f, 55f);
        [Tooltip("Pip relocates when it ends up further than this from where you look, in degrees.")]
        public float outOfViewAngle = 75f;
        [Tooltip("Seconds between flights to a new spot.")]
        public Vector2 driftInterval = new Vector2(4f, 8f);

        [Header("Guide (nightmare)")]
        [Tooltip("When set, far-away Pip hovers over this point instead of in front of you (WoodsFlow sets it to lead the way).")]
        public bool hasGuide;
        public Vector3 guidePoint;

        Vector3 velocity, homeOffset, waypointOffset;
        float flap, flicker = 1f, nextFlicker, askCooldown, nextDrift, lastSaid = -99f;
        bool flying, hasHome, viaWaypoint;

        const string Spells =
            "<b>Your dream spells</b>\n" +
            "• Point, then <b>shake</b> the wand: lift it\n" +
            "• <b>Crouch</b> and keep still: wake spring\n" +
            "• Hand to mouth, <b>whistle</b>: call friends\n" +
            "• <b>Dance</b>: the woods dance with you";

        void Awake() => Instance = this;

        /// <summary>A Pip line, shown as a pop-up with a soft chirp.</summary>
        public static void Say(string line, float seconds = 5f, bool interrupt = false)
        {
            // The chirp (and Pip turning to face you) happens when the line actually appears, not when it is queued.
            PromptUI.Show(PromptUI.Kind.Pip, "Pip the owl", line, seconds, interrupt, () =>
            {
                if (Instance == null) return;
                Instance.lastSaid = Time.time;
                { var c_p_Pip_Speak = ProceduralAudio.Slot("Pip_Speak", ProceduralAudio.Chirp, Random.Range(1.3f, 1.6f), out var p_Pip_Speak); Fx.PlayAt(c_p_Pip_Speak, Instance.transform.position, 0.6f, 0.2f, p_Pip_Speak); }
                Instance.Mumble(seconds);
            });
        }

        AudioSource mumble;
        Coroutine mumbleRun;

        /// <summary>Optional: a soft, far murmur (Resources/Audio/Pip_Mumble, a loop) under the whole line while it is shown.</summary>
        void Mumble(float seconds)
        {
            var clip = ProceduralAudio.File("Pip_Mumble");
            if (clip == null) return;
            if (mumbleRun != null) StopCoroutine(mumbleRun);
            mumbleRun = StartCoroutine(MumbleRoutine(clip, seconds));
        }

        IEnumerator MumbleRoutine(AudioClip clip, float seconds)
        {
            if (mumble == null)
            {
                mumble = gameObject.AddComponent<AudioSource>();
                mumble.loop = true; mumble.playOnAwake = false; mumble.spatialBlend = 0.3f;
            }
            mumble.clip = clip;
            mumble.time = Random.Range(0f, clip.length * 0.8f);   // a different bit each time
            mumble.volume = 0f;
            mumble.Play();
            ProceduralAudio.KeepPlaying(mumble);
            const float level = 0.16f;                            // far and soft, under the hoot
            for (float t = 0; t < seconds; t += Time.deltaTime)
            {
                mumble.volume = level * Mathf.Clamp01((t - 0.6f) / 0.8f) * Mathf.Clamp01((seconds - t) / 0.8f);
                yield return null;
            }
            ProceduralAudio.LetStop(mumble);
            mumble.Stop();
        }

        /// <summary>A hint, in Pip's voice but in the hint style (blue HINT label with its number).</summary>
        public static void Hint(string line, string label)
        {
            PromptUI.Show(PromptUI.Kind.Hint, label, line, 7f, true, () =>
            {
                if (Instance == null) return;
                Instance.lastSaid = Time.time;
                { var c_p_Pip_Hint = ProceduralAudio.Slot("Pip_Hint", ProceduralAudio.Chirp, 1.8f, out var p_Pip_Hint); Fx.PlayAt(c_p_Pip_Hint, Instance.transform.position, 0.5f, 0.2f, p_Pip_Hint); }
            });
        }

        float whistleShow;

        /// <summary>
        /// Shows the call with its body: Pip raises a wing to its beak and whistles twice. Used as a
        /// physical cue when the next task is "call".
        /// </summary>
        public void DemonstrateWhistle()
        {
            whistleShow = 1.6f;
            { var c_p_Pip_Whistle_1 = ProceduralAudio.Slot("Pip_Whistle_1", ProceduralAudio.Chirp, 2.2f, out var p_Pip_Whistle_1); Fx.PlayAt(c_p_Pip_Whistle_1, transform.position, 0.55f, 0.8f, p_Pip_Whistle_1); }
            StartCoroutine(SecondWhistle());
        }

        IEnumerator SecondWhistle()
        {
            yield return new WaitForSeconds(0.45f);
            // Xime's recorded calls (Pip_Whistle_1_1..) are a whole call each: no second whistle on top.
            if (ProceduralAudio.Variant("Pip_Whistle_1", 0) != null) yield break;
            { var c_p_Pip_Whistle_2 = ProceduralAudio.Slot("Pip_Whistle_2", ProceduralAudio.Chirp, 2.6f, out var p_Pip_Whistle_2); Fx.PlayAt(c_p_Pip_Whistle_2, transform.position, 0.55f, 0.8f, p_Pip_Whistle_2); }
        }

        public void FlyTo(Transform target, float seconds = 2.5f)
        {
            StopAllCoroutines();
            StartCoroutine(Fly(target, seconds));
        }

        IEnumerator Fly(Transform target, float seconds)
        {
            mode = Mode.Perched;
            flying = true;
            Vector3 start = transform.position;
            for (float t = 0; t < seconds; t += Time.deltaTime)
            {
                float k = Mathf.SmoothStep(0f, 1f, t / seconds);
                Vector3 p = Vector3.Lerp(start, target.position, k) + Vector3.up * Mathf.Sin(k * Mathf.PI) * 0.6f;
                Vector3 d = p - transform.position; d.y = 0;
                if (d.sqrMagnitude > 1e-5f) transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(d), Time.deltaTime * 6f);
                transform.position = p;
                yield return null;
            }
            perch = target;
            flying = false;
        }

        void Update()
        {
            var rig = PlayerRig.Instance;
            askCooldown -= Time.deltaTime;
            bool hover = mode != Mode.Perched || flying;
            flap += Time.deltaTime * (hover ? 22f : 0f);
            float wing = hover ? Mathf.Sin(flap) * 55f : 0f;
            // Speaking: a perched Pip flutters its wings and glows a little brighter, so it's clear who talks.
            float talk = Mathf.Clamp01(1.4f - (Time.time - lastSaid));
            if (!hover && talk > 0f) wing = Mathf.Abs(Mathf.Sin(Time.time * 14f)) * 40f * talk;
            if (leftWing != null) leftWing.localRotation = Quaternion.Euler(0, 0, -wing);
            if (rightWing != null) rightWing.localRotation = Quaternion.Euler(0, 0, wing);
            // Whistling: the right wing comes up to the beak.
            if (whistleShow > 0f)
            {
                whistleShow -= Time.deltaTime;
                if (rightWing != null) rightWing.localRotation = Quaternion.Euler(-70f, 0, 60f);
            }

            if (rig != null && !flying)
            {
                Vector3 fwd = rig.Head.forward; fwd.y = 0;
                if (fwd.sqrMagnitude < 0.01f) fwd = Vector3.forward;
                fwd.Normalize();
                Vector3 right = Vector3.Cross(Vector3.up, fwd);
                Vector3 target = transform.position;
                switch (mode)
                {
                    case Mode.Perched:
                        if (perch != null) target = perch.position;
                        break;
                    case Mode.Far:
                        target = hasGuide
                            ? guidePoint + Vector3.up * (1.8f + Mathf.Sin(Time.time * 0.9f) * 0.25f) + right * Mathf.Sin(Time.time * 0.4f) * 0.8f
                            : rig.Head.position + fwd * farDistance + right * Mathf.Sin(Time.time * 0.21f) * 3f + Vector3.up * (0.6f + Mathf.Sin(Time.time * 0.7f) * 0.3f);
                        break;
                    case Mode.Close:
                        target = CloseTarget(rig, fwd);
                        break;
                }
                if (mode == Mode.Close)
                {
                    transform.position = Vector3.SmoothDamp(transform.position, target, ref velocity, 0.55f, 3f);
                    KeepClearOfHead(rig.Head.position);
                    FaceFlight(rig.Head.position);
                }
                else
                {
                    hasHome = false;
                    transform.position = Vector3.SmoothDamp(transform.position, target, ref velocity, mode == Mode.Far ? 1.4f : 0.35f);
                    Vector3 look = rig.Head.position - transform.position; look.y = 0;
                    if (look.sqrMagnitude > 0.01f) transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(look), Time.deltaTime * 4f);
                }
            }

            // Far away Pip flickers like a dying light; close Pip shines steadily.
            if (mode == Mode.Far)
            {
                if (Time.time > nextFlicker) { flicker = Random.Range(0.15f, 1f); nextFlicker = Time.time + Random.Range(0.05f, 0.3f); }
            }
            else flicker = Mathf.MoveTowards(flicker, 1f, Time.deltaTime * 3f);
            float bright = mode == Mode.Far ? 0.35f * flicker : 1f;
            // In the sunny dream Pip's own light is dimmed (it washed Pip out to white).
            float worldGlow = WorldState.Current == World.Dream ? 0.3f : 1f;
            if (glow != null) glow.intensity = (mode == Mode.Close ? 0.9f : 0.6f) * bright * (1f + 0.8f * talk) * worldGlow;
            // The eyes always stay visible, even while far-away Pip flickers.
            foreach (var e in eyes) if (e != null) Mat.Tint(e, new Color(1f, 0.85f, 0.4f), new Color(1f, 0.8f, 0.35f) * (1.2f + 1.6f * bright) * Mathf.Lerp(1f, 0.5f, 1f - worldGlow));

            // VS2 only: point the wand at Pip and press the trigger to ask for your spells.
            if (rig != null && rig.TriggerPressedThisFrame && askCooldown <= 0f && IsPointedAt(rig))
            {
                askCooldown = 1f;
                if (WorldState.Current == World.Dream) Hint(Spells, "Hint");
            }
        }

        /// <summary>
        /// Dream companion: Pip roams freely around you. It keeps its own spot in the world (an offset
        /// from your head that does not turn with it), so looking around doesn't drag Pip along, and
        /// walking carries it with you. Every few seconds it flies somewhere new, on either side of you,
        /// nearer or further, higher or lower, but never right in the middle of your view. Switching
        /// sides, it arcs across in front of you, never through your head. It relocates at once when it
        /// ends up out of view, too far or too close, and comes a little further into view to speak.
        /// </summary>
        Vector3 CloseTarget(PlayerRig rig, Vector3 fwd)
        {
            Vector3 head = rig.Head.position;
            Vector3 flat = transform.position - head; flat.y = 0;
            float dist = flat.magnitude;
            float angle = dist > 0.01f ? Vector3.SignedAngle(fwd, flat, Vector3.up) : 0f;
            bool talking = Time.time - lastSaid < 3f;
            bool outOfView = Mathf.Abs(angle) > outOfViewAngle;

            bool relocate = !hasHome || outOfView
                || dist > closeDistance.y + 0.9f || dist < 0.5f
                || (talking && Mathf.Abs(angle) > 30f)
                || Time.time > nextDrift;
            if (relocate)
            {
                float currentSide = Mathf.Abs(angle) > 3f ? Mathf.Sign(angle) : 1f;
                // Out of view: come back on the same side (the short way). Otherwise either side.
                float side = outOfView || talking ? currentSide : (Random.value < 0.5f ? -1f : 1f);
                float a = side * (talking ? Random.Range(closeAngle.x, 25f) : Random.Range(closeAngle.x, closeAngle.y));
                float d = Random.Range(closeDistance.x, closeDistance.y);
                homeOffset = Quaternion.Euler(0, a, 0) * fwd * d + Vector3.up * Random.Range(-0.25f, 0.35f);
                hasHome = true;
                nextDrift = Time.time + Random.Range(driftInterval.x, driftInterval.y);
                // Crossing to the other side: fly via a point in front of you, a little above eye height.
                viaWaypoint = !outOfView && Mathf.Sign(a) != currentSide && dist > 0.3f;
                if (viaWaypoint) waypointOffset = fwd * Mathf.Max(1.2f, Mathf.Min(dist, d)) + Vector3.up * 0.3f;
            }
            if (viaWaypoint && Vector3.Distance(transform.position, head + waypointOffset) < 0.35f) viaWaypoint = false;

            // A gentle, lazy hover around the spot.
            float t = Time.time;
            Vector3 hover = new Vector3(Mathf.Sin(t * 0.9f) * 0.06f, Mathf.Sin(t * 1.7f) * 0.05f, Mathf.Sin(t * 0.6f + 1f) * 0.05f);
            return head + (viaWaypoint ? waypointOffset : homeOffset) + hover;
        }

        void KeepClearOfHead(Vector3 head)
        {
            Vector3 away = transform.position - head;
            if (away.magnitude < 0.5f && away.sqrMagnitude > 1e-6f) transform.position = head + away.normalized * 0.5f;
        }

        /// <summary>Faces where it flies (banking into turns), and turns to look at you when hovering.</summary>
        void FaceFlight(Vector3 head)
        {
            Vector3 v = velocity; v.y = 0;
            Vector3 look = head - transform.position; look.y = 0;
            float speed = v.magnitude;
            // Only a quick flight turns Pip away from you; otherwise it keeps its face (and eyes) to you.
            Vector3 dir = speed > 0.9f ? v : look;
            if (dir.sqrMagnitude < 1e-4f) return;
            Vector3 localV = transform.InverseTransformDirection(velocity);
            float bank = Mathf.Clamp(-localV.x * 25f, -30f, 30f);
            float pitch = Mathf.Clamp(localV.z * 8f, -10f, 15f);
            var goal = Quaternion.LookRotation(dir) * Quaternion.Euler(pitch, 0, bank);
            transform.rotation = Quaternion.Slerp(transform.rotation, goal, Time.deltaTime * (speed > 0.9f ? 5f : 3f));
        }

        bool IsPointedAt(PlayerRig rig)
        {
            Transform from = Wand.Instance != null && Wand.Instance.IsHeld ? Wand.Instance.tip : rig.RightHand;
            Vector3 to = transform.position - from.position;
            return to.magnitude < 6f && Vector3.Angle(from.forward, to) < 14f;
        }
    }
}
