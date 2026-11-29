using System.Collections.Generic;
using UnityEngine;

namespace NightmareToDream
{
    /// <summary>
    /// The matching behaviours from the planning doc: the same body movement does
    /// something different in each world.
    ///
    /// | Body movement            | Nightmare                              | Dream                          |
    /// |--------------------------|----------------------------------------|--------------------------------|
    /// | Whistle + hand at mouth  | Calls the monster: footsteps come      | Calls the animals to you       |
    /// |                          | closer, haunted animals stare          |                                |
    /// | Shake the controller     | Wakes the sleepy fireflies (Lantern)   | Levitates the object you point |
    /// |                          |                                        | at with the wand / right hand  |
    /// | Dance (both hands moving)| Branches grow toward you, scary drone  | The forest dances with you     |
    /// | Crouch                   | Hide behind a bush (HideController)    | Meditate: change the season    |
    /// </summary>
    public class BodyBehaviours : MonoBehaviour
    {
        public float callCooldown = 4f;
        public float levitateRange = 15f;
        public int maxBranches = 3;
        public float branchReach = 5f;

        float callTimer, shakeTimer, sparkleTimer;
        bool wasDancing, toldDance, toldCall, toldLevitate;
        AudioSource drone;

        class Branch { public Transform tr; public Vector3 root; public float length; public Swayer tree; }
        readonly List<Branch> branches = new List<Branch>();

        void Start()
        {
            drone = Fx.Loop(gameObject, ProceduralAudio.Drone, 0f);
        }

        void Update()
        {
            var rig = PlayerRig.Instance;
            if (rig == null) return;
            bool dream = WorldState.Current == World.Dream;
            callTimer -= Time.deltaTime;
            shakeTimer -= Time.deltaTime;

            // ---- Call (whistle + sign) ----
            if (rig.IsCalling && callTimer <= 0f)
            {
                callTimer = callCooldown;
                Call(rig, dream);
            }

            // ---- Shake (dream: levitate). Nightmare shake is handled by the Lantern. ----
            if (dream && rig.RightShaking && shakeTimer <= 0f)
            {
                shakeTimer = 1f;
                Levitate(rig);
            }

            // ---- Dance ----
            bool dancing = rig.IsDancing;
            if (dancing != wasDancing)
            {
                wasDancing = dancing;
                if (dancing && !toldDance)
                {
                    toldDance = true;
                    PromptUI.Show(dream ? "The forest is dancing with you!" : "The forest doesn't like that... the branches are moving.", 4f);
                }
                if (!dancing) toldDance = false;
            }
            Swayer.Dancing = dancing && dream;
            if (WorldState.Instance != null) WorldState.Instance.MusicBoost = dancing && dream ? 0.25f : 0f;
            drone.volume = Mathf.MoveTowards(drone.volume, dancing && !dream ? 0.55f : 0f, Time.deltaTime * 0.5f);

            if (dancing && !dream)
            {
                if (Stalker.Instance != null) Stalker.Instance.Agitate(Time.deltaTime * 0.08f);
                if (branches.Count < maxBranches) GrowNewBranch(rig);
            }
            if (dancing && dream && (sparkleTimer -= Time.deltaTime) <= 0f)
            {
                sparkleTimer = 0.6f;
                Fx.Burst(rig.Head.position + Random.onUnitSphere * 1.5f, Color.HSVToRGB(Random.value, 0.4f, 1f), 15, 0.8f, 0.04f);
            }
            UpdateBranches(rig, dancing && !dream);
        }

        void Call(PlayerRig rig, bool dream)
        {
            foreach (var c in Creature.All) c.OnCalled();
            if (dream)
            {
                Fx.Play2D(ProceduralAudio.Chirp, 0.6f);
                if (!toldCall) PromptUI.Show("The animals heard you!", 3f);
            }
            else
            {
                if (Stalker.Instance != null) { Stalker.Instance.Activate(); Stalker.Instance.Agitate(0.35f); }
                Vector3 fwd = rig.Head.forward; fwd.y = 0;
                Fx.PlayAt(ProceduralAudio.Crow, rig.Head.position - fwd.normalized * 10f + Vector3.up * 4f, 0.7f);
                if (!toldCall) PromptUI.Show("Something heard you...", 3f);
            }
            toldCall = true;
        }

        void Levitate(PlayerRig rig)
        {
            var wand = Wand.Instance;
            Transform from = wand != null && wand.IsHeld ? wand.tip : rig.RightHand;
            if (Physics.SphereCast(from.position, 0.35f, from.forward, out var hit, levitateRange, ~0, QueryTriggerInteraction.Ignore))
            {
                var lev = hit.collider.GetComponentInParent<Levitatable>();
                if (lev != null)
                {
                    lev.Levitate();
                    if (!toldLevitate) { toldLevitate = true; PromptUI.Show("Wingardium leviosa!", 2.5f); }
                    return;
                }
            }
            Fx.Burst(from.position, new Color(0.7f, 0.9f, 1f), 12, 0.6f, 0.03f);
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

            var go = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            Destroy(go.GetComponent<Collider>());
            go.name = "Reaching Branch";
            go.GetComponent<Renderer>().sharedMaterial = Mat.Get(Mat.Lit);
            Mat.Tint(go.GetComponent<Renderer>(), new Color(0.07f, 0.05f, 0.05f), Color.black);
            branches.Add(new Branch { tr = go.transform, root = best.trunk.position + Vector3.up * 1.7f, tree = best });
        }

        void UpdateBranches(PlayerRig rig, bool grow)
        {
            for (int i = branches.Count - 1; i >= 0; i--)
            {
                var b = branches[i];
                Vector3 toHead = rig.Head.position - b.root;
                float target = grow ? Mathf.Min(branchReach, toHead.magnitude - 0.9f) : 0f;
                b.length = Mathf.MoveTowards(b.length, Mathf.Max(0f, target), Time.deltaTime * 1.2f);
                if (b.length <= 0.001f && !grow) { Destroy(b.tr.gameObject); branches.RemoveAt(i); continue; }
                Vector3 dir = toHead.normalized;
                b.tr.position = b.root + dir * b.length * 0.5f;
                b.tr.rotation = Quaternion.FromToRotation(Vector3.up, dir);
                b.tr.localScale = new Vector3(0.07f, Mathf.Max(0.001f, b.length * 0.5f), 0.07f);
            }
        }
    }
}
