using System.Collections;
using UnityEngine;

namespace NightmareToDream
{
    /// <summary>
    /// The unicorn. The same creature, met by two different selves:
    /// VS1 (scene 7): a tall shadow with two pale eyes. Called, it rushes in, stops, lowers its head
    ///      and steps back into the trees.
    /// VS2 (scenes 11-12): white, with a glowing horn. It waits in the trees at the edge of the Moon
    ///      Clearing; when you dance it steps out and dances along, its hooves (the same hoofbeats as
    ///      before) now in time with the waltz. Then it touches your wand with its horn: the Wand Ceremony.
    /// </summary>
    public class Unicorn : MonoBehaviour
    {
        public static Unicorn Instance { get; private set; }

        public Transform headPivot;
        public Transform hornTip;
        public Transform[] legs;
        public Renderer[] coat, mane, eyes;
        public Renderer horn;
        public Light hornLight;
        public Transform clearingSpot;
        [Tooltip("How far back among the trees it waits before stepping out.")]
        public float treeDistance = 12f;
        [Tooltip("How far away the shadow starts when called: you hear it, then see its eyes in the fog, then the rest.")]
        public float shadowStartDistance = 18f;

        [Header("Speeds (metres per second)")]
        [Tooltip("The shadow's run toward you when you call it.")]
        public float rushSpeed = 2.6f;
        [Tooltip("Walking back into the trees.")]
        public float leaveSpeed = 1.2f;
        [Tooltip("Stepping out into the Moon Clearing.")]
        public float clearingSpeed = 1.1f;
        [Tooltip("Walking up to you for the wand ceremony.")]
        public float approachSpeed = 1.3f;
        [Tooltip("Prancing in a circle around you while you dance.")]
        public float danceSpeed = 0.9f;
        [Tooltip("How quickly it speeds up and slows down (m/s per second).")]
        public float acceleration = 1.6f;

        public bool InClearing { get; private set; }
        public bool Dancing { get; private set; }
        public bool Emerged { get; private set; }

        Renderer[] all;
        Quaternion[] legRest;
        Quaternion headRest;
        float gait, phase, lastStepSign;
        bool busy;

        void Awake() => Instance = this;

        void OnEnable() => MusicBox.Beat += OnBeat;
        void OnDisable() => MusicBox.Beat -= OnBeat;

        /// <summary>Dancing: one hoof on every beat of the waltz, heaviest on the first.</summary>
        void OnBeat(int beatInBar)
        {
            if (!Dancing || busy) return;
            Hoof(beatInBar == 0 ? 0.9f : 0.55f);
        }

        void Hoof(float volume)
        {
            {
                // As the shadow in the nightmare it walks with the heavy, dark hooves (Stalker_Hoof_1..); in the dream, its own soft ones.
                if (WorldState.Current != World.Dream && ProceduralAudio.HasAny("Stalker_Hoof"))
                { Fx.PlayAt(ProceduralAudio.Pick("Stalker_Hoof", ProceduralAudio.Hoof), transform.position, volume, 1f, Random.Range(0.95f, 1.05f)); return; }
                var c_p_Unicorn_Hoof = ProceduralAudio.Slot("Unicorn_Hoof", ProceduralAudio.Hoof, Random.Range(0.85f, 0.95f), out var p_Unicorn_Hoof); Fx.PlayAt(c_p_Unicorn_Hoof, transform.position, volume, 1f, p_Unicorn_Hoof);
            }
        }

        void Start()
        {
            all = GetComponentsInChildren<Renderer>();
            legRest = new Quaternion[legs.Length];
            for (int i = 0; i < legs.Length; i++) legRest[i] = legs[i].localRotation;
            headRest = headPivot != null ? headPivot.localRotation : Quaternion.identity;
            Show(false);
        }

        bool visible;

        void Show(bool on)
        {
            visible = on;
            foreach (var r in all) if (r != null) r.enabled = on;
            if (hornLight != null) hornLight.enabled = on && WorldState.Current == World.Dream;
        }

        void ShadowLook()
        {
            foreach (var r in coat) Mat.Tint(r, new Color(0.012f, 0.012f, 0.018f), Color.black);
            foreach (var r in mane) Mat.Tint(r, new Color(0.01f, 0.01f, 0.012f), Color.black);
            foreach (var r in eyes) Mat.Tint(r, new Color(0.8f, 0.85f, 1f), new Color(0.75f, 0.8f, 1f) * 2.5f);
            if (horn != null) horn.enabled = false;
        }

        void DreamLook()
        {
            foreach (var r in coat) Mat.Tint(r, new Color(0.95f, 0.95f, 1f), new Color(0.6f, 0.7f, 0.9f) * 0.12f);
            for (int i = 0; i < mane.Length; i++)
            {
                var c = Color.HSVToRGB(0.5f + 0.4f * i / Mathf.Max(1, mane.Length - 1), 0.35f, 1f);
                Mat.Tint(mane[i], c, c * 0.35f);
            }
            foreach (var r in eyes) Mat.Tint(r, new Color(0.08f, 0.1f, 0.25f), new Color(0.2f, 0.3f, 0.8f) * 0.3f);
            // The rainbow horn colours itself (NTD/Rainbow); without that shader, a golden glow.
            bool rainbowHorn = horn != null && horn.sharedMaterial != null && horn.sharedMaterial.shader != null && horn.sharedMaterial.shader.name == "NTD/Rainbow";
            if (horn != null) Mat.Tint(horn, rainbowHorn ? Color.white : new Color(1f, 0.9f, 0.6f), rainbowHorn ? Color.black : new Color(1f, 0.85f, 0.5f) * 1.6f);
        }

        // ------------------------------------------------------------------ VS1: the shadow

        public void AppearAsShadow()
        {
            if (!busy) StartCoroutine(ShadowRoutine());
        }

        IEnumerator ShadowRoutine()
        {
            busy = true;
            var rig = PlayerRig.Instance;
            Vector3 fwd = rig.Head.forward; fwd.y = 0; fwd.Normalize();
            Vector3 player = rig.Head.position; player.y = 0;
            Vector3 stop = player + fwd * 1.9f;
            Vector3 start = player + fwd * shadowStartDistance;
            transform.position = Ground(start);
            transform.rotation = Quaternion.LookRotation(-fwd);
            // Far off in the fog: first a snort, then hoofbeats coming closer, then two pale eyes,
            // then the dark shape itself as it comes out of the fog.
            ShadowLook();
            Show(true);
            { var c_p_Unicorn_Shadow_Snort = ProceduralAudio.Slot("Unicorn_Shadow_Snort", ProceduralAudio.Snort, 0.7f, out var p_Unicorn_Shadow_Snort); Fx.PlayAt(c_p_Unicorn_Shadow_Snort, headPivot.position, 1f, 1f, p_Unicorn_Shadow_Snort); }
            yield return new WaitForSeconds(1.2f);
            yield return Walk(player + fwd * 8f, leaveSpeed * 1.4f);
            yield return Walk(stop, rushSpeed * 0.75f);
            { var c_p_Unicorn_Shadow_Snort2 = ProceduralAudio.Slot("Unicorn_Shadow_Snort2", ProceduralAudio.Snort, 0.75f, out var p_Unicorn_Shadow_Snort2); Fx.PlayAt(c_p_Unicorn_Shadow_Snort2, headPivot.position, 0.9f, 1f, p_Unicorn_Shadow_Snort2); }
            { var c_p_Unicorn_Shadow_Breath = ProceduralAudio.Slot("Unicorn_Shadow_Breath", ProceduralAudio.Breathing, 0.6f, out var p_Unicorn_Shadow_Breath); Fx.PlayAt(c_p_Unicorn_Shadow_Breath, headPivot.position, 0.8f, 1f, p_Unicorn_Shadow_Breath); }
            yield return Bow(32f, 1.4f);
            yield return new WaitForSeconds(1.2f);
            yield return Bow(0f, 1f);
            transform.rotation = Quaternion.LookRotation(fwd);
            yield return Walk(player + fwd * 9f + Vector3.Cross(Vector3.up, fwd) * 3f, leaveSpeed);
            Show(false);
            busy = false;
            if (WoodsFlow.Instance != null) WoodsFlow.Instance.OnShadowGone();
        }

        // ------------------------------------------------------------------ VS2: the dance and the ceremony

        /// <summary>After the spring: it waits, unseen, among the trees behind its spot in the clearing.</summary>
        public void EnterClearing()
        {
            if (InClearing || clearingSpot == null) return;
            InClearing = true;
            Vector3 centre = WoodsFlow.Instance != null && WoodsFlow.Instance.clearingCentre != null ? WoodsFlow.Instance.clearingCentre.position : clearingSpot.position - clearingSpot.forward;
            Vector3 outward = clearingSpot.position - centre; outward.y = 0;
            outward = outward.sqrMagnitude > 0.01f ? outward.normalized : Vector3.forward;
            transform.position = Ground(clearingSpot.position + outward * treeDistance);
            transform.rotation = Quaternion.LookRotation(-outward);
            DreamLook();
            Show(false);
        }

        /// <summary>Scene 11: the player dances, and the unicorn steps out of the trees.</summary>
        IEnumerator Emerge()
        {
            busy = true;
            Emerged = true;
            DreamLook();
            Show(true);
            // It starts far back among the trees, so its hoofbeats are heard before it steps out.
            { var c_p_Unicorn_Snort = ProceduralAudio.Slot("Unicorn_Snort", ProceduralAudio.Snort, 1.1f, out var p_Unicorn_Snort); Fx.PlayAt(c_p_Unicorn_Snort, headPivot.position, 0.7f, 1f, p_Unicorn_Snort); }
            yield return Walk(clearingSpot.position, clearingSpeed * 1.3f);
            busy = false;
        }

        void Update()
        {
            if (!InClearing || busy) return;
            var rig = PlayerRig.Instance;
            if (rig == null) return;
            Vector3 player = rig.Head.position; player.y = 0;
            Vector3 spot = clearingSpot.position; spot.y = 0;
            if (!Emerged)
            {
                // It comes out only for a dance to the music box's waltz.
                if (rig.IsDancing && MusicBox.Playing && Vector3.Distance(player, spot) < 14f) StartCoroutine(Emerge());
                return;
            }
            Dancing = rig.IsDancing && MusicBox.Playing && Vector3.Distance(player, new Vector3(transform.position.x, 0, transform.position.z)) < 14f;
            if (Dancing)
            {
                // Prance in a circle around the player.
                const float circle = 2.8f;
                phase += Time.deltaTime * danceSpeed / circle;
                Vector3 target = player + new Vector3(Mathf.Cos(phase), 0, Mathf.Sin(phase)) * circle;
                Vector3 to = target - transform.position; to.y = 0;
                transform.position = Ground(transform.position + Vector3.ClampMagnitude(to, Time.deltaTime * danceSpeed * 1.5f));
                Vector3 tangent = new Vector3(-Mathf.Sin(phase), 0, Mathf.Cos(phase));
                transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(tangent), Time.deltaTime * 4f);
                // Bounce on the beat of the waltz.
                float bar = MusicBox.BarPhase;
                float bounce = bar >= 0f ? Mathf.Abs(Mathf.Sin(bar * 3f * Mathf.PI)) : Mathf.Abs(Mathf.Sin(Time.time * 4f));
                transform.position += Vector3.up * bounce * 0.12f;
                AnimateLegs(danceSpeed, false);
            }
            else
            {
                Vector3 look = player - transform.position; look.y = 0;
                if (look.sqrMagnitude > 0.01f) transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(look), Time.deltaTime * 2f);
                AnimateLegs(0f);
            }
            if (hornLight != null)
            {
                hornLight.intensity = 1.2f + 0.4f * Mathf.Sin(Time.time * 2f);
                hornLight.color = Color.HSVToRGB(Time.time * 0.08f % 1f, 0.35f, 1f);   // the horn's light cycles through its rainbow
            }
        }

        /// <summary>Scene 12: walk to the player and touch the wand with the horn.</summary>
        public IEnumerator Ceremony()
        {
            busy = true;
            if (!Emerged) { Emerged = true; DreamLook(); Show(true); }
            Dancing = false;
            var rig = PlayerRig.Instance;
            var wand = Wand.Instance;
            Vector3 player = rig.Head.position; player.y = 0;
            Vector3 toUnicorn = transform.position - player; toUnicorn.y = 0;
            Vector3 dir = toUnicorn.sqrMagnitude > 0.01f ? toUnicorn.normalized : rig.Head.forward;
            yield return Walk(player + dir * 2.2f, approachSpeed);
            transform.rotation = Quaternion.LookRotation(-dir);

            // Find the bow that brings the horn tip to the wand tip's height, then step in to meet it.
            Vector3 tipPos = wand != null ? wand.tip.position : rig.Head.position - Vector3.up * 0.4f + rig.Head.forward * 0.4f;
            float bestAngle = 0f, bestErr = float.MaxValue;
            for (float a = 0f; a <= 60f; a += 1f)
            {
                headPivot.localRotation = headRest * Quaternion.Euler(a, 0, 0);
                float err = Mathf.Abs(hornTip.position.y - tipPos.y);
                if (err < bestErr) { bestErr = err; bestAngle = a; }
            }
            headPivot.localRotation = headRest;
            yield return Bow(bestAngle, 1.6f);
            Vector3 offset = tipPos - hornTip.position; offset.y = 0;
            Vector3 from = transform.position;
            for (float t = 0; t < 1.5f; t += Time.deltaTime)
            {
                // Follow the wand if the player moves it.
                if (wand != null) { tipPos = wand.tip.position; offset = tipPos - hornTip.position; offset.y = 0; }
                transform.position += offset * Mathf.Min(1f, Time.deltaTime * 3f);
                AnimateLegs(0.4f);
                yield return null;
            }
            Fx.Burst(hornTip.position, new Color(1f, 0.95f, 0.8f), 120, 2f, 0.05f, 2f);
            PlayerRig.Haptic(1, 0.7f, 0.4f);
            yield return new WaitForSeconds(0.8f);
            yield return Bow(0f, 1.2f);
            busy = false;
        }

        // ------------------------------------------------------------------ motion helpers

        /// <summary>Walks to a point, easing in from a standstill and slowing down before it stops.</summary>
        IEnumerator Walk(Vector3 target, float speed)
        {
            target = Ground(target);
            float v = 0f, accel = Mathf.Max(0.1f, acceleration);
            while (true)
            {
                Vector3 to = target - transform.position; to.y = 0;
                float left = to.magnitude;
                if (left < 0.05f) break;
                // Never faster than it can still brake from before reaching the target.
                float brake = Mathf.Sqrt(2f * accel * left);
                v = Mathf.MoveTowards(v, Mathf.Max(0.25f, Mathf.Min(speed, brake)), accel * Time.deltaTime);
                transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(to), Time.deltaTime * 4f);
                transform.position = Ground(transform.position + to / left * Mathf.Min(v * Time.deltaTime, left));
                AnimateLegs(v / 2f);
                yield return null;
            }
            AnimateLegs(0f);
        }

        IEnumerator Bow(float angle, float seconds)
        {
            Quaternion from = headPivot.localRotation, to = headRest * Quaternion.Euler(angle, 0, 0);
            for (float t = 0; t < seconds; t += Time.deltaTime)
            {
                headPivot.localRotation = Quaternion.Slerp(from, to, Mathf.SmoothStep(0, 1, t / seconds));
                yield return null;
            }
            headPivot.localRotation = to;
        }

        void AnimateLegs(float speed, bool stepSounds = true)
        {
            if (speed > 0f) gait += Time.deltaTime * 6f * Mathf.Max(0.6f, speed);
            // Walking: a hoof strikes the ground each time the legs pass the middle of a stride.
            float sign = Mathf.Sign(Mathf.Sin(gait));
            if (speed > 0f && stepSounds && sign != lastStepSign && visible) Hoof(WorldState.Current == World.Dream ? 0.5f : 0.8f);
            lastStepSign = sign;
            float swing = speed > 0f ? Mathf.Sin(gait) * 24f : 0f;
            for (int i = 0; i < legs.Length; i++)
            {
                float s = (i == 0 || i == 3) ? swing : -swing;
                legs[i].localRotation = Quaternion.Slerp(legs[i].localRotation, legRest[i] * Quaternion.Euler(s, 0, 0), Time.deltaTime * 12f);
            }
        }

        static Vector3 Ground(Vector3 p) => new Vector3(p.x, GroundProbe.Height(p), p.z);
    }
}
