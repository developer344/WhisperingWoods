using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit.Locomotion.Gravity;
using UnityEngine.XR.Interaction.Toolkit.Locomotion.Teleportation;

namespace NightmareToDream
{
    /// <summary>
    /// Keeps the player on the ground. At the start it puts the rig exactly on the floor under it (the
    /// woods' ground is uneven, and a body that starts a few centimetres inside it can fall straight
    /// through), and does it again for the first second while tracking settles. Afterwards, if the rig
    /// ever ends up below the ground under it, it lifts it back on top and stops the fall.
    /// Added automatically by PlayerRig.
    /// </summary>
    [DefaultExecutionOrder(9000)]
    public class GroundGuard : MonoBehaviour
    {
        [Tooltip("The rig counts as fallen through when it is this far below the ground under it (metres).")]
        public float fallenDepth = 0.5f;
        [Tooltip("Below this height the rig is lost whatever is under it: it goes back to where it last stood.")]
        public float voidHeight = -30f;

        PlayerRig rig;
        GravityProvider gravity;
        CharacterController body;
        Vector3 lastSafe;
        float settle = 1.2f, checkTimer;
        bool hasSafe;
        readonly RaycastHit[] hits = new RaycastHit[24];

        void Start()
        {
            rig = PlayerRig.Instance;
            if (rig == null || rig.Origin == null || rig.Origin == rig.Head) { enabled = false; return; }
            gravity = FindAnyObjectByType<GravityProvider>();
            body = rig.Origin.GetComponentInChildren<CharacterController>();
            SnapToGround(3f);
        }

        void LateUpdate()
        {
            var origin = rig.Origin;
            // While tracking starts up, keep the feet exactly on the floor.
            if (settle > 0f)
            {
                settle -= Time.deltaTime;
                SnapToGround(1f);
                return;
            }

            checkTimer -= Time.deltaTime;
            if (checkTimer > 0f) return;
            checkTimer = 0.2f;

            Vector3 o = origin.position;
            if (o.y < voidHeight) { Recover(hasSafe ? lastSafe : o + Vector3.up * (voidHeight * -1f)); return; }
            if (FindGround(o, 50f, out float ground))
            {
                if (o.y < ground - fallenDepth) { Recover(new Vector3(o.x, ground + 0.03f, o.z)); return; }
                if (Mathf.Abs(o.y - ground) < 0.15f) { lastSafe = new Vector3(o.x, ground + 0.03f, o.z); hasSafe = true; }
            }
        }

        /// <summary>Puts the rig on the ground right under it, if there is ground within reach (metres up or down).</summary>
        void SnapToGround(float reach)
        {
            Vector3 o = rig.Origin.position;
            if (!FindGround(o, reach, out float ground) || Mathf.Abs(o.y - ground) > reach) return;
            if (Mathf.Abs(o.y - (ground + 0.03f)) < 0.005f) return;
            Place(new Vector3(o.x, ground + 0.03f, o.z));
            lastSafe = rig.Origin.position;
            hasSafe = true;
        }

        void Recover(Vector3 to)
        {
            Debug.Log("[NTD] Fell through the ground: put back on top.");
            Place(to);
        }

        void Place(Vector3 to)
        {
            if (body != null) body.enabled = false;   // a CharacterController ignores a plain move while enabled
            rig.Origin.position = to;
            if (body != null) body.enabled = true;
            Physics.SyncTransforms();
            if (gravity != null) gravity.ResetFallForce();
        }

        /// <summary>
        /// The highest walkable surface (ground, floors, stepping stones: whatever you can teleport onto, or
        /// the terrain) straight below a point up to <paramref name="above"/> metres over it.
        /// </summary>
        bool FindGround(Vector3 p, float above, out float y)
        {
            y = float.NegativeInfinity;
            int n = Physics.RaycastNonAlloc(new Ray(p + Vector3.up * above, Vector3.down), hits, above + 100f, ~0, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < n; i++)
            {
                var c = hits[i].collider;
                if (c == null || c.transform.IsChildOf(rig.Origin)) continue;
                bool walkable = c.GetComponentInParent<BaseTeleportationInteractable>() != null || c.gameObject.name == "Ground";
                if (walkable && hits[i].point.y > y) y = hits[i].point.y;
            }
            return !float.IsNegativeInfinity(y);
        }
    }
}
