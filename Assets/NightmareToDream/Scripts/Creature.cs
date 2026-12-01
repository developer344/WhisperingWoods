using System.Collections.Generic;
using UnityEngine;

namespace NightmareToDream
{
    /// <summary>
    /// Height an animal should stand at: the highest walkable surface under a point. Walkable means
    /// the terrain (the GameObject named "Ground"), anything the player can teleport onto (the stone
    /// path across the lake, bridges, floors), and the frozen lake's ice (or its water surface after
    /// the thaw), so animals never sink to the lake bed.
    /// </summary>
    public static class GroundProbe
    {
        static Collider ground;
        static bool searched;
        static readonly RaycastHit[] hits = new RaycastHit[32];
        static readonly Dictionary<Collider, bool> walkable = new Dictionary<Collider, bool>();

        static FrozenLake lake;
        static float iceY;

        public static float Height(Vector3 p, float fallback = 0f)
        {
            if (!searched || ground == null)
            {
                searched = true;
                walkable.Clear();
                lake = null;
                var go = GameObject.Find("Ground");
                if (go != null) ground = go.GetComponent<Collider>();
            }

            float best = float.NegativeInfinity;
            int n = Physics.RaycastNonAlloc(new Ray(new Vector3(p.x, 60f, p.z), Vector3.down), hits, 200f, ~0, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < n; i++)
            {
                var c = hits[i].collider;
                if (c == ground || IsWalkable(c)) best = Mathf.Max(best, hits[i].point.y);
            }
            if (float.IsNegativeInfinity(best))
            {
                if (ground == null) return fallback;
                best = ground.Raycast(new Ray(new Vector3(p.x, 60f, p.z), Vector3.down), out var hit, 200f) ? hit.point.y : fallback;
            }
            return Mathf.Max(best, LakeSurface(p));
        }

        static bool IsWalkable(Collider c)
        {
            if (c == null) return false;
            if (!walkable.TryGetValue(c, out bool w))
            {
                w = c.GetComponentInParent<UnityEngine.XR.Interaction.Toolkit.Locomotion.Teleportation.BaseTeleportationInteractable>() != null;
                walkable[c] = w;
            }
            return w;
        }

        /// <summary>The ice (or, after the thaw, the water) over the frozen river; -infinity elsewhere.</summary>
        static float LakeSurface(Vector3 p)
        {
            if (FrozenLake.Instance == null || FrozenLake.Instance.ice == null) return float.NegativeInfinity;
            if (lake != FrozenLake.Instance)
            {
                // Measure the ice once, before the thaw shrinks it.
                var b = FrozenLake.Instance.ice.bounds;
                if (b.extents.x < 0.5f) return float.NegativeInfinity;   // already melted away: nothing to measure
                lake = FrozenLake.Instance;
                iceY = b.max.y;
            }
            if (River.E(p.x, p.z) > 1f) return float.NegativeInfinity;
            return lake.IsSpring ? iceY - 0.1f : iceY;
        }
    }

    /// <summary>
    /// A forest animal: rabbit, fox, deer or owl.
    /// VS1: hidden in the bushes; the player only hears it, and what they hear sounds threatening.
    /// VS2: when the player calls (whistle with a hand at the mouth), it comes out and leads the way
    /// along the route the story sets (Creature.Route).
    /// </summary>
    public class Creature : MonoBehaviour
    {
        public enum Kind { Rabbit, Fox, Deer, Owl }

        public static readonly List<Creature> All = new List<Creature>();
        /// <summary>The path the animals lead the player along, in order. Set by the story.</summary>
        public static readonly List<Vector3> Route = new List<Vector3>();

        public Kind kind = Kind.Rabbit;
        public Transform[] legs;
        public float speed = 1.6f;
        [Tooltip("Sideways place in the group while leading, in metres.")]
        public float laneOffset;
        public float aheadDistance = 3f;
        [Tooltip("How close the animal may come to the player's body (metres from the head, on the ground).")]
        public float personalSpace = 0.9f;

        public bool Revealed { get; private set; }
        public Vector3 CallPosition => home + Vector3.up * 0.5f;

        Vector3 home, wanderTarget;
        Renderer[] renderers;
        float wait, phase, comeOutTimer;
        // Smoothing, so nothing pops: walking starts and stops with a margin (no flicker at the goal),
        // the height eases over bumps, and the rabbit's hop fades in and out.
        bool walking;
        float moveBlend, groundY;
        bool groundKnown;
        Quaternion[] legRest;

        void OnEnable() => All.Add(this);
        void OnDisable() => All.Remove(this);

        void Start()
        {
            home = transform.position;
            renderers = GetComponentsInChildren<Renderer>();
            phase = Random.value * 10f;
            if (legs != null)
            {
                legRest = new Quaternion[legs.Length];
                for (int i = 0; i < legs.Length; i++) legRest[i] = legs[i].localRotation;
            }
            SetVisible(false);
            PickWander();
        }

        void SetVisible(bool on)
        {
            foreach (var r in renderers) if (r != null) r.enabled = on;
        }

        void PickWander()
        {
            var r = Random.insideUnitCircle * 1.5f;
            wanderTarget = transform.position + new Vector3(r.x, 0, r.y);
            wait = Random.Range(1.5f, 4f);
        }

        /// <summary>The player called. In the dream, come out of the bushes and start leading.</summary>
        public void OnCalled()
        {
            if (WorldState.Current != World.Dream || Revealed) return;
            Revealed = true;
            comeOutTimer = Random.Range(0.2f, 1.2f);
        }

        void Update()
        {
            if (!Revealed) return;
            if (comeOutTimer > 0f)
            {
                comeOutTimer -= Time.deltaTime;
                if (comeOutTimer <= 0f)
                {
                    SetVisible(true);
                    Fx.Burst(transform.position + Vector3.up * 0.4f, new Color(0.8f, 0.95f, 1f), 20, 0.8f, 0.03f);
                    Fx.PlayAt(Call, transform.position, 0.7f);
                }
                return;
            }

            var rig = PlayerRig.Instance;
            Vector3 goal = rig != null ? LeadPoint(rig.Head.position) : wanderTarget;
            // If the way they know leads back behind the player (the dream's trials come in any order),
            // they don't run off: they walk along beside the player instead.
            if (rig != null)
            {
                Vector3 g = goal - rig.Head.position; g.y = 0;
                if (g.magnitude > 9f)
                {
                    Vector3 fwd = rig.Head.forward; fwd.y = 0;
                    fwd = fwd.sqrMagnitude > 0.01f ? fwd.normalized : Vector3.forward;
                    goal = rig.Head.position + fwd * 2.2f + Vector3.Cross(Vector3.up, fwd) * laneOffset;
                }
            }
            Vector3 pos = transform.position;
            Vector3 to = goal - pos; to.y = 0;
            // Start walking when the goal is clearly away, stop when clearly there: no flicker in between.
            float dist = to.magnitude;
            if (walking ? dist < 0.3f : dist > 0.9f) walking = !walking;
            bool moving = walking;
            moveBlend = Mathf.MoveTowards(moveBlend, moving ? 1f : 0f, Time.deltaTime * 4f);
            float space = PersonalSpace;
            Vector3 fromPlayer = Vector3.zero;
            if (rig != null) { fromPlayer = pos - rig.Head.position; fromPlayer.y = 0; }
            if (moving)
            {
                float spd = speed * Mathf.Clamp(to.magnitude / 2f, 0.5f, 2f) * Mathf.Lerp(0.4f, 1f, moveBlend);
                Vector3 dir = to.normalized;
                // Never through the player: near them, steer away and around (slide along their side).
                float d = fromPlayer.magnitude;
                if (rig != null && kind != Kind.Owl && d < space + 1f && d > 0.01f)
                {
                    Vector3 outward = fromPlayer / d;
                    if (Vector3.Dot(dir, outward) < 0f)
                    {
                        Vector3 around = Vector3.Cross(Vector3.up, outward);
                        if (Vector3.Dot(around, dir) < 0f) around = -around;
                        float near = 1f - Mathf.Clamp01((d - space) / 1f);
                        dir = (dir + around * near * 1.5f + outward * near).normalized;
                    }
                }
                pos += dir * Mathf.Min(spd * Time.deltaTime, to.magnitude);
                transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(dir), Time.deltaTime * 5f);
            }
            else if (rig != null)
            {
                // Waiting: look back at the player.
                Vector3 look = rig.Head.position - pos; look.y = 0;
                if (look.sqrMagnitude > 0.01f) transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(look), Time.deltaTime * 3f);
            }

            // And if the player walks into it, it steps aside: it never stands inside their body.
            if (rig != null && kind != Kind.Owl)
            {
                Vector3 rel = pos - rig.Head.position; rel.y = 0;
                float d = rel.magnitude;
                if (d < space)
                {
                    // Steps aside quickly but smoothly (it used to jump there in one frame).
                    Vector3 outward = d > 0.01f ? rel / d : -transform.forward;
                    Vector3 p = rig.Head.position + outward * space;
                    p.y = pos.y;
                    pos = Vector3.MoveTowards(pos, p, Time.deltaTime * 4f);
                }
            }

            // The animals keep a little room from each other, so they never stand inside one another.
            if (kind != Kind.Owl)
            {
                foreach (var o in All)
                {
                    if (o == this || !o.Revealed || o.kind == Kind.Owl) continue;
                    Vector3 r = pos - o.transform.position; r.y = 0;
                    float m = r.magnitude, min = (PersonalSpace + o.PersonalSpace) * 0.5f;
                    if (m < min && m > 0.001f) pos += r / m * (min - m) * Mathf.Min(1f, Time.deltaTime * 4f);
                }
            }

            // Height eases over bumps and stepping stones instead of snapping.
            float ground = GroundProbe.Height(pos);
            groundY = groundKnown ? Mathf.Lerp(groundY, ground, Mathf.Min(1f, Time.deltaTime * 12f)) : ground;
            groundKnown = true;
            if (kind == Kind.Owl) pos.y = groundY + 2.4f + Mathf.Sin(Time.time * 2f + phase) * 0.25f;
            else if (kind == Kind.Rabbit) pos.y = groundY + Mathf.Abs(Mathf.Sin(Time.time * 9f + phase)) * 0.14f * moveBlend;
            else pos.y = groundY;
            transform.position = pos;
            AnimateLegs(moving);
        }

        /// <summary>Bigger animals keep a little more room.</summary>
        float PersonalSpace => kind == Kind.Deer ? personalSpace + 0.4f : personalSpace;

        /// <summary>A point a few metres ahead of the player along the route, never past its end.</summary>
        Vector3 LeadPoint(Vector3 player)
        {
            if (Route.Count == 0) return player + (transform.position - player).normalized * 2f;
            // Find the route segment nearest the player, then walk aheadDistance along the route from there.
            int best = 0;
            float bestD = float.MaxValue, bestT = 0f;
            for (int i = 0; i < Route.Count - 1; i++)
            {
                Vector3 a = Route[i], b = Route[i + 1];
                Vector3 ab = b - a; ab.y = 0;
                float t = Mathf.Clamp01(Vector3.Dot(new Vector3(player.x - a.x, 0, player.z - a.z), ab) / Mathf.Max(0.01f, ab.sqrMagnitude));
                Vector3 p = a + ab * t;
                float d = new Vector2(player.x - p.x, player.z - p.z).magnitude;
                if (d < bestD) { bestD = d; best = i; bestT = t; }
            }
            if (Route.Count == 1) return Route[0];
            float left = aheadDistance;
            Vector3 cur = Vector3.Lerp(Route[best], Route[best + 1], bestT);
            for (int i = best; i < Route.Count - 1 && left > 0f; i++)
            {
                Vector3 next = Route[i + 1];
                float seg = Vector3.Distance(cur, next);
                if (seg >= left) { cur += (next - cur).normalized * left; left = 0f; }
                else { left -= seg; cur = next; }
            }
            Vector3 dir = best < Route.Count - 1 ? (Route[best + 1] - Route[best]).normalized : Vector3.forward;
            Vector3 side = Vector3.Cross(Vector3.up, dir).normalized;
            return cur + side * laneOffset;
        }

        void AnimateLegs(bool moving)
        {
            if (legs == null || legRest == null) return;
            float swing = moving ? Mathf.Sin(Time.time * 8f + phase) * 28f : 0f;
            for (int i = 0; i < legs.Length; i++)
            {
                float s = (i == 0 || i == 3) ? swing : -swing;
                legs[i].localRotation = Quaternion.Slerp(legs[i].localRotation, legRest[i] * Quaternion.Euler(s, 0, 0), Time.deltaTime * 12f);
            }
        }

        public AudioClip Call
        {
            get
            {
                switch (kind)
                {
                    case Kind.Owl: return ProceduralAudio.Hoot;
                    case Kind.Fox: return ProceduralAudio.Yip;
                    case Kind.Deer: return ProceduralAudio.Snort;
                    default: return ProceduralAudio.Chirp;
                }
            }
        }
    }
}
