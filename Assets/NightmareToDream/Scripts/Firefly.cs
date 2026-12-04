using System.Collections.Generic;
using UnityEngine;

namespace NightmareToDream
{
    /// <summary>
    /// A glowfly drifting between the trees.
    /// VS1 (arm's length): touch it with the wand tip, or close a hand on it (grip) and bring it to the tip.
    ///      One out of reach stays out of reach.
    /// In the Moon Clearing, glowflies swirl around a dancing player.
    /// </summary>
    public class Firefly : MonoBehaviour
    {
        public static readonly List<Firefly> All = new List<Firefly>();
        /// <summary>When set, glowflies nearby swirl around this point (the dance).</summary>
        public static Transform SwirlCenter;

        public float wanderRadius = 1.2f;
        public float speed = 0.35f;
        public float catchDistance = 0.14f;
        public float tipDistance = 0.11f;
        public float pullRange = 10f;
        public bool catchable = true;

        enum State { Wander, Held, ToTip, ToPalm, InPalm }
        State state = State.Wander;
        Vector3 home, target, bob;   // bob: the little up-and-down offset applied on top of the wander path
        Transform hand;
        Renderer rend;
        Light lightSource;
        float seed, palmTime;

        void OnEnable() => All.Add(this);
        void OnDisable() => All.Remove(this);

        void Start()
        {
            home = transform.position;
            rend = GetComponentInChildren<Renderer>();
            lightSource = GetComponentInChildren<Light>();
            seed = Random.value * 100f;
            PickTarget();
        }

        void PickTarget() => target = home + Random.insideUnitSphere * wanderRadius;

        void Update()
        {
            float pulse = 0.5f + 0.5f * Mathf.Sin(Time.time * 4f + seed);
            Mat.Tint(rend, new Color(1f, 1f, 0.5f), new Color(1f, 0.95f, 0.3f) * (1f + 3f * pulse));
            if (lightSource != null) lightSource.intensity = 0.2f + 0.5f * pulse;

            var rig = PlayerRig.Instance;
            var wand = Wand.Instance;
            switch (state)
            {
                case State.Wander: Wander(rig, wand); break;
                case State.Held:
                    if (hand == null || rig == null || !rig.GripHeld(hand)) { state = State.Wander; home = transform.position; PickTarget(); break; }
                    transform.position = Vector3.Lerp(transform.position, hand.TransformPoint(new Vector3(0, 0, 0.06f)), Time.deltaTime * 20f);
                    if (wand != null && Vector3.Distance(transform.position, wand.tip.position) < tipDistance + 0.04f) Deliver(wand);
                    break;
                case State.ToPalm:
                    if (hand == null) { state = State.Wander; break; }
                    Vector3 palm = hand.TransformPoint(new Vector3(0, 0.02f, 0.07f));
                    transform.position = Vector3.MoveTowards(transform.position, palm, Time.deltaTime * 5f) + Vector3.up * Mathf.Sin(Time.time * 9f) * 0.002f;
                    if (Vector3.Distance(transform.position, palm) < 0.03f) { state = State.InPalm; palmTime = 4f; { var c_p_Glowfly_Palm = ProceduralAudio.Slot("Glowfly_Palm", ProceduralAudio.Chime, 2f, out var p_Glowfly_Palm); Fx.Play2D(c_p_Glowfly_Palm, 0.25f, p_Glowfly_Palm); } }
                    break;
                case State.InPalm:
                    if (hand == null) { state = State.Wander; break; }
                    palmTime -= Time.deltaTime;
                    float a = Time.time * 3f + seed;
                    transform.position = hand.TransformPoint(new Vector3(Mathf.Cos(a) * 0.04f, 0.04f + Mathf.Sin(a * 0.7f) * 0.02f, 0.07f + Mathf.Sin(a) * 0.04f));
                    if (palmTime <= 0f) { state = State.Wander; home = transform.position + Vector3.up * 0.3f; PickTarget(); }
                    break;
            }
#if UNITY_EDITOR
            if (catchable && wand != null && state == State.Wander && !wand.IsLit && PlayerRig.DebugKey(UnityEngine.InputSystem.Key.F1)) Deliver(wand);
#endif
        }

        void Wander(PlayerRig rig, Wand wand)
        {
            if (SwirlCenter != null && Vector3.Distance(transform.position, SwirlCenter.position) < 14f)
            {
                float a = Time.time * (0.8f + (seed % 1f) * 0.6f) + seed;
                float r = 0.8f + (seed % 3f) * 0.5f;
                Vector3 p = SwirlCenter.position + new Vector3(Mathf.Cos(a) * r, 0.6f + Mathf.Sin(a * 1.3f) * 0.5f + (seed % 2f) * 0.4f, Mathf.Sin(a) * r);
                transform.position = Vector3.Lerp(transform.position, p, Time.deltaTime * 2f);
                return;
            }
            // A physical cue: held near a dark wand tip, a glowfly flutters toward it, curious.
            Vector3 goal = target;
            if (catchable && wand != null && wand.IsHeld && !wand.IsLit && Vector3.Distance(transform.position, wand.tip.position) < 1.6f)
                goal = wand.tip.position + new Vector3(Mathf.Sin(Time.time * 5f + seed), Mathf.Cos(Time.time * 4f + seed), Mathf.Sin(Time.time * 3f)) * 0.05f;
            // The bob is an offset, not a step: added every frame it used to pile up into a drift of
            // several centimetres (enough to carry the jar's glowfly up into the lid).
            Vector3 path = transform.position - bob;
            path = Vector3.MoveTowards(path, goal, speed * Time.deltaTime);
            bob = Vector3.up * Mathf.Sin(Time.time * 3f + seed) * Mathf.Min(0.02f, wanderRadius * 0.4f);
            transform.position = path + bob;
            if ((path - target).sqrMagnitude < Mathf.Min(0.01f, wanderRadius * wanderRadius * 0.25f)) PickTarget();
            if (!catchable || rig == null) return;

            // The wand tip touches it directly.
            if (wand != null && wand.IsHeld && !wand.IsLit && Vector3.Distance(transform.position, wand.tip.position) < tipDistance) { Deliver(wand); return; }

            foreach (var h in new[] { rig.LeftHand, rig.RightHand })
            {
                float d = Vector3.Distance(h.position, transform.position);
                // Arm's length: a hand closes on it.
                if (d < catchDistance && rig.GripHeld(h))
                {
                    hand = h;
                    state = wand != null && !wand.IsLit ? State.Held : State.InPalm;
                    palmTime = 4f;
                    return;
                }
            }
        }

        void Deliver(Wand wand)
        {
            catchable = false;
            wand.AddGlowfly();
            Destroy(gameObject);
        }
    }
}
