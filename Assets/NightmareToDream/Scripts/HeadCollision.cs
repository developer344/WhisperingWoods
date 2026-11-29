using UnityEngine;

namespace NightmareToDream
{
    /// <summary>
    /// Keeps the player's head (and so the whole body) out of walls, trees, bushes and rocks.
    ///
    /// The XR rig's CharacterController only collides when the joystick moves it. When the player
    /// walks or leans in the real room, XRI simply re-centres the capsule under the headset, so the
    /// head could pass straight through anything. This component sweeps the head from where it was
    /// last frame to where it is now and, if it would enter something solid, slides the whole rig
    /// back so the head stops at the surface (the usual "push back" for room-scale VR).
    ///
    /// Things below the head (beds, tables, the fallen tree, rocks you lean over) never push, so you
    /// can still lie on the bed, look over a stone or jump the log. Held and floating objects never push.
    /// It also widens the rig's body capsule a little, so the joystick stops you before your eyes
    /// reach a trunk.
    /// </summary>
    [DefaultExecutionOrder(10000)]
    public class HeadCollision : MonoBehaviour
    {
        [Tooltip("Radius of the head (metres). The view stops this far from a surface.")]
        public float headRadius = 0.15f;
        [Tooltip("Radius of the body capsule used by joystick movement. Keep it at least as big as the head radius.")]
        public float bodyRadius = 0.2f;
        [Tooltip("Highest step the body climbs without jumping (metres).")]
        public float stepOffset = 0.35f;
        [Tooltip("Head moves bigger than this in one frame are teleports and are not swept.")]
        public float maxSweep = 0.5f;
        [Tooltip("Things lower than this above the floor (beds, tables, the fallen log) never push the head, so you can lie down or lean over them.")]
        public float lowObjectHeight = 0.9f;
        public LayerMask solidLayers = ~0;

        Vector3 lastHead;
        bool hasLast;
        readonly RaycastHit[] castHits = new RaycastHit[16];
        readonly Collider[] overlaps = new Collider[16];
        SphereCollider probe;

        void Start()
        {
            var rig = PlayerRig.Instance;
            if (rig != null && rig.Origin != null)
            {
                var cc = rig.Origin.GetComponentInChildren<CharacterController>();
                if (cc != null)
                {
                    cc.radius = Mathf.Max(bodyRadius, headRadius);
                    cc.skinWidth = Mathf.Clamp(cc.radius * 0.12f, 0.01f, 0.04f);
                    cc.stepOffset = stepOffset;
                }
            }

            // A trigger sphere used only for its shape (ComputePenetration needs a collider).
            // It is parked far below the world, so it never touches anything.
            var go = new GameObject("Head Probe") { hideFlags = HideFlags.HideInHierarchy };
            go.layer = 2;   // Ignore Raycast
            go.transform.position = new Vector3(0f, -1000f, 0f);
            probe = go.AddComponent<SphereCollider>();
            probe.isTrigger = true;
            probe.radius = headRadius;
        }

        void OnDestroy()
        {
            if (probe != null) Destroy(probe.gameObject);
        }

        void LateUpdate()
        {
            var rig = PlayerRig.Instance;
            if (rig == null || rig.Head == null || rig.Origin == null || rig.Head == rig.Origin) return;

            Vector3 head = rig.Head.position;
            Vector3 push = Vector3.zero;

            // 1. Sweep: stop the head at the first solid surface between last frame and now.
            if (hasLast)
            {
                Vector3 from = new Vector3(lastHead.x, head.y, lastHead.z);
                Vector3 d = head - from;
                float dist = d.magnitude;
                if (dist > 1e-4f && dist < maxSweep)
                {
                    Vector3 dir = d / dist;
                    int n = Physics.SphereCastNonAlloc(from, headRadius * 0.95f, dir, castHits, dist, solidLayers, QueryTriggerInteraction.Ignore);
                    float best = float.MaxValue;
                    for (int i = 0; i < n; i++)
                    {
                        var h = castHits[i];
                        if (h.distance <= 0f || h.normal.y > 0.7f) continue;   // already inside, or a floor
                        if (Ignore(h.collider, rig, head.y, rig.Origin.position.y + lowObjectHeight)) continue;
                        best = Mathf.Min(best, h.distance);
                    }
                    if (best < float.MaxValue)
                    {
                        Vector3 allowed = from + dir * Mathf.Max(0f, best - 0.005f);
                        push = allowed - head;
                        push.y = 0f;
                    }
                }
            }

            // 2. Depenetrate: whatever the sweep missed (a teleport, a turn, the first frame).
            Vector3 p = head + push;
            for (int iter = 0; iter < 3; iter++)
            {
                int n = Physics.OverlapSphereNonAlloc(p, headRadius, overlaps, solidLayers, QueryTriggerInteraction.Ignore);
                bool moved = false;
                for (int i = 0; i < n; i++)
                {
                    var c = overlaps[i];
                    if (c == probe || Ignore(c, rig, p.y, rig.Origin.position.y + lowObjectHeight)) continue;
                    if (!Physics.ComputePenetration(probe, p, Quaternion.identity, c, c.transform.position, c.transform.rotation, out Vector3 dir, out float depth))
                        continue;
                    if (dir.y > 0.7f) continue;                       // standing or lying on it
                    Vector3 flat = new Vector3(dir.x, 0f, dir.z);
                    if (flat.sqrMagnitude < 1e-6f) continue;
                    p += flat.normalized * (depth + 0.002f);
                    moved = true;
                }
                if (!moved) break;
            }
            push = p - head;
            push.y = 0f;

            if (push.sqrMagnitude > 1e-8f)
            {
                rig.Origin.position += push;
                Physics.SyncTransforms();
            }
            lastHead = head + push;
            hasLast = true;
        }

        /// <summary>Colliders that never push the head away.</summary>
        static bool Ignore(Collider c, PlayerRig rig, float headY, float lowTop)
        {
            if (c == null || c.isTrigger) return true;
            if (c.transform.IsChildOf(rig.Origin)) return true;           // the player's own body, hands, wand
            if (c.attachedRigidbody != null && !c.attachedRigidbody.isKinematic) return true;
            if (c.GetComponentInParent<UnityEngine.XR.Interaction.Toolkit.Interactables.XRGrabInteractable>() != null) return true;
            float top = c.bounds.max.y;
            if (top < headY || top < lowTop) return true;                 // below the head, or low furniture
            var lev = c.GetComponentInParent<Levitatable>();
            if (lev != null && lev.IsFloating) return true;
            return false;
        }
    }
}
