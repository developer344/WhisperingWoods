using System;
using System.Collections.Generic;
using UnityEngine;

namespace NightmareToDream
{
    /// <summary>
    /// The paired behaviours: the same body action does something different in each Virtual
    /// Subjectiveness. Each is between the logical interface (wand, body, voice) and the woods.
    ///
    /// | Body action               | VS1 nightmare self                       | VS2 dream self                          |
    /// |---------------------------|------------------------------------------|-----------------------------------------|
    /// | Shake the wand            | Wakes the glowflies (Wand); what the     | Levitara: what the wand points at floats|
    /// |                           | wand points at shudders: too heavy       |                                         |
    /// | Crouch                    | Hide: all sound disappears (Hide...)     | Meditate: the season spell (FrozenLake) |
    /// | Whistle, hand at mouth    | Calls the hoofbeats closer               | Calls the animals, who lead the way     |
    /// | Dance                     | Music box stutters, branches reach in    | The woods dance with you                |
    /// | Touch a tree or stone     | Cold jolt in the controller, wand dims   | Branches bloom, stones chime            |
    /// | Point at Pip + trigger    | Nothing (Pip is too far)                 | Pip shows your spells (Pip)             |
    /// </summary>
    public class BodyBehaviours : MonoBehaviour
    {
        /// <summary>The player made the call (whistle with a hand at the mouth).</summary>
        public static event Action<World> Called;
        /// <summary>The nightmare self pushed the stick to hop (teleport), which it can't do.</summary>
        public static event Action HopRefused;

        public float callCooldown = 4f;
        public float levitateRange = 18f;
        public int maxBranches = 3;
        public float branchReach = 5f;

        float callTimer, shakeTimer, sparkleTimer, aimTimer, aimHum, hopHeld;
        Levitatable aimed;
        bool wasDancing, toldDance;
        AudioSource drone;

        class Branch { public Transform tr; public Vector3 root; public float length; public Swayer tree; public float side; public Vector3 dir; }
        readonly List<Branch> branches = new List<Branch>();

        void Start()
        {
            drone = Fx.Loop(gameObject, ProceduralAudio.Slot("Dance_Nightmare", ProceduralAudio.Drone), 0f);
        }

        void Update()
        {
            var rig = PlayerRig.Instance;
            if (rig == null) return;
            bool dream = WorldState.Current == World.Dream;
            callTimer -= Time.deltaTime;
            shakeTimer -= Time.deltaTime;

            // ---- Call ----
            if (rig.IsCalling && callTimer <= 0f)
            {
                callTimer = callCooldown;
                // The player's own whistle: only if a sound file exists (none before).
                var whistle = ProceduralAudio.File(dream ? "Whistle_Dream" : "Whistle_Nightmare");
                if (whistle != null) Fx.Play2D(whistle, 0.6f);
                if (dream)
                {
                    foreach (var c in Creature.All) c.OnCalled();
                    { var c_p_Call_Dream = ProceduralAudio.Slot("Call_Dream", ProceduralAudio.Chirp, 1f, out var p_Call_Dream); Fx.Play2D(c_p_Call_Dream, 0.5f, p_Call_Dream); }
                }
                else if (Stalker.Instance != null && Stalker.Instance.active)
                {
                    Stalker.Instance.Agitate(0.3f);
                }
                Called?.Invoke(WorldState.Current);
            }

            // ---- Aim (VS2): what the wand points at shimmers if it can be lifted, and the wand hums. ----
            Aim(rig, dream);

            // ---- Shake (VS2: Levitara). In VS1 the Wand handles it (it wakes the glowflies), and whatever
            // the wand points at only shudders: too heavy for the nightmare self. ----
            if (rig.RightShaking && shakeTimer <= 0f)
            {
                shakeTimer = 1f;
                if (dream) Levitate(rig); else Strain(rig);
            }

            // ---- Hop (teleport) refused in VS1: said once, so the missing ability is noticed, not a bug. ----
            hopHeld = !dream && rig.RightStick.y > 0.75f ? hopHeld + Time.deltaTime : 0f;
            if (hopHeld > 0.4f) { hopHeld = -99f; HopRefused?.Invoke(); }

            // ---- Dance ----
            bool dancing = rig.IsDancing;
            if (dancing != wasDancing)
            {
                wasDancing = dancing;
                if (dancing && !toldDance && !dream)
                {
                    toldDance = true;
                    PromptUI.Show("The trees stir at your dancing… their branches reach for you.", 4f);
                }
            }
            Swayer.Dancing = dancing && dream;
            drone.volume = Mathf.MoveTowards(drone.volume, dancing && !dream ? 0.5f : 0f, Time.deltaTime * 0.5f);
            if (dancing && !dream)
            {
                if (Stalker.Instance != null && Stalker.Instance.active) Stalker.Instance.Agitate(Time.deltaTime * 0.08f);
                if (branches.Count < maxBranches) GrowNewBranch(rig);
            }
            if (dancing && dream && (sparkleTimer -= Time.deltaTime) <= 0f)
            {
                sparkleTimer = 0.6f;
                Fx.Burst(rig.Head.position + UnityEngine.Random.onUnitSphere * 1.5f, Color.HSVToRGB(UnityEngine.Random.value, 0.4f, 1f), 15, 0.8f, 0.04f);
            }
            UpdateBranches(rig, dancing && !dream);

            // ---- Touch ----
            TouchReactive.CheckHands(rig);
        }

        /// <summary>
        /// A physical cue for Levitara: in the dream, anything liftable the wand points at shimmers and
        /// the wand hums in a shaking rhythm (the fallen tree has its own cue, TaskCues).
        /// </summary>
        void Aim(PlayerRig rig, bool dream)
        {
            aimTimer -= Time.deltaTime;
            if (aimTimer <= 0f)
            {
                aimTimer = 0.12f;
                Levitatable now = null;
                if (dream)
                {
                    var wand = Wand.Instance;
                    Transform from = wand != null && wand.IsHeld ? wand.tip : rig.RightHand;
                    if (Physics.SphereCast(from.position, 0.25f, from.forward, out var hit, levitateRange, ~0, QueryTriggerInteraction.Ignore))
                    {
                        var lev = hit.collider.GetComponentInParent<Levitatable>();
                        if (lev != null && lev.CanLift && !lev.moveAside) now = lev;
                    }
                }
                if (now != aimed) { Restore(aimed); aimed = now; aimHum = 0f; }
            }
            if (aimed == null) return;
            if (!aimed.CanLift) { Restore(aimed); aimed = null; return; }
            float pulse = 0.5f + 0.5f * Mathf.Sin(Time.time * 6f);
            foreach (var r in aimed.GetComponentsInChildren<Renderer>())
            {
                var th = r.GetComponent<Themeable>();
                Color c = th != null ? Color.Lerp(th.nightmareColor, th.dreamColor, th.Blend) : Color.gray;
                Mat.Tint(r, c, new Color(0.6f, 0.85f, 1f) * (0.25f + 0.35f * pulse));
            }
            aimHum -= Time.deltaTime;
            if (aimHum <= 0f) { aimHum = 1.1f; PlayerRig.Haptic(1, 0.25f, 0.04f); }
        }

        static void Restore(Levitatable lev)
        {
            if (lev == null) return;
            foreach (var r in lev.GetComponentsInChildren<Renderer>())
            {
                var th = r.GetComponent<Themeable>();
                if (th != null) th.Apply();
                else Mat.Tint(r, Color.white, Color.black);
            }
        }

        void Levitate(PlayerRig rig)
        {
            var wand = Wand.Instance;
            Transform from = wand != null && wand.IsHeld ? wand.tip : rig.RightHand;
            Fx.Burst(from.position, new Color(0.7f, 0.9f, 1f), 14, 0.7f, 0.03f);
            if (Physics.SphereCast(from.position, 0.4f, from.forward, out var hit, levitateRange, ~0, QueryTriggerInteraction.Ignore))
            {
                var lev = hit.collider.GetComponentInParent<Levitatable>();
                if (lev != null) lev.Levitate();
            }
        }

        void Strain(PlayerRig rig)
        {
            var wand = Wand.Instance;
            Transform from = wand != null && wand.IsHeld ? wand.tip : rig.RightHand;
            if (Physics.SphereCast(from.position, 0.4f, from.forward, out var hit, levitateRange, ~0, QueryTriggerInteraction.Ignore))
            {
                var lev = hit.collider.GetComponentInParent<Levitatable>();
                if (lev != null) lev.Strain();
            }
        }

        void GrowNewBranch(PlayerRig rig)
        {
            Swayer best = null;
            float bestD = 12f;
            foreach (var s in Swayer.All)
            {
                if (s.trunk == null || branches.Exists(b => b.tree == s)) continue;
                float d = Vector3.Distance(s.transform.position, rig.Head.position);
                if (d < bestD && d > 1.5f) { bestD = d; best = s; }
            }
            if (best == null) return;

            var go = new GameObject("Reaching Branch");
            go.AddComponent<MeshFilter>().sharedMesh = MeshFactory.ReachingBranch();
            var r = go.AddComponent<MeshRenderer>();
            r.sharedMaterial = Mat.Get(Mat.Bark);
            Mat.Tint(r, new Color(0.16f, 0.12f, 0.1f), Color.black);
            // It grows out of the side of the trunk that faces you, a little above your head.
            Vector3 trunk = best.trunk.position + Vector3.up * 2.2f;
            Vector3 toYou = rig.Head.position - trunk; toYou.y = 0f;
            Vector3 root = trunk + (toYou.sqrMagnitude > 1e-4f ? toYou.normalized * 0.25f : Vector3.zero);
            // Branches come in past alternate shoulders, never straight at your eyes.
            float side = branches.Count % 2 == 0 ? 1f : -1f;
            var b = new Branch { tr = go.transform, root = root, tree = best, side = side };
            b.dir = (ReachPoint(rig, b) - root).normalized;
            branches.Add(b);
        }

        /// <summary>
        /// Where a branch reaches for: beside you at chest height, past one shoulder, never at your eyes.
        /// From your body (the rig), not your head, so it doesn't follow where you look.
        /// </summary>
        static Vector3 ReachPoint(PlayerRig rig, Branch b)
        {
            Vector3 body = rig.transform.position;
            body.y = Mathf.Max(body.y, rig.Head.position.y - 1.6f) + 1.1f;   // chest height
            Vector3 flat = body - b.root; flat.y = 0f;
            Vector3 across = flat.sqrMagnitude > 1e-4f ? Vector3.Cross(Vector3.up, flat.normalized) : Vector3.right;
            return body + across * (0.75f * b.side);
        }

        void UpdateBranches(PlayerRig rig, bool grow)
        {
            for (int i = branches.Count - 1; i >= 0; i--)
            {
                var b = branches[i];
                Vector3 toward = ReachPoint(rig, b) - b.root;
                // It turns after you slowly, like a branch, not in step with your head.
                b.dir = Vector3.Slerp(b.dir, toward.normalized, Time.deltaTime * 0.6f).normalized;
                float target = grow ? Mathf.Min(branchReach, toward.magnitude - 0.35f) : 0f;
                b.length = Mathf.MoveTowards(b.length, Mathf.Max(0f, target), Time.deltaTime * 1.2f);
                if (b.length <= 0.001f && !grow) { Destroy(b.tr.gameObject); branches.RemoveAt(i); continue; }
                b.tr.position = b.root + b.dir * b.length * 0.5f;
                b.tr.rotation = Quaternion.FromToRotation(Vector3.up, b.dir);
                b.tr.localScale = new Vector3(0.22f, Mathf.Max(0.001f, b.length * 0.5f), 0.22f);
            }
        }
    }
}
