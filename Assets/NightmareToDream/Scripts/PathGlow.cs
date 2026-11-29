using UnityEngine;

namespace NightmareToDream
{
    /// <summary>
    /// The trail's edge stones. They always glow faintly, so the path can be followed even in the
    /// nightmare dark; while there is a place to go, the stones between you and it pulse in a wave that
    /// runs toward it, a physical "this way". Built by the scene builder; WoodsFlow sets the goal.
    /// </summary>
    public class PathGlow : MonoBehaviour
    {
        public static PathGlow Instance { get; private set; }

        public enum Goal { None, Shrine, Tree, River, Clearing }

        [Header("Set by the scene builder")]
        public Renderer[] markers;
        [Tooltip("How far along the trail each stone is (metres from the start).")]
        public float[] markerAlong;
        [Tooltip("0 = the main trail, 1 = the side path to the shrine.")]
        public int[] markerRoute;
        public Vector3[] trailPoints;
        public float[] trailAlong;
        public float branchAlong, shrineAlong, treeAlong, riverAlong, clearingAlong;

        public Color nightColor = new Color(0.55f, 0.75f, 1f);
        public Color dreamColor = new Color(1f, 0.85f, 0.5f);

        Goal goal = Goal.None;
        float playerAlong, findTimer;
        MaterialPropertyBlock mpb;

        void Awake() => Instance = this;

        public void SetGoal(Goal g) => goal = g;

        void Update()
        {
            var rig = PlayerRig.Instance;
            if (rig == null || markers == null) return;
            if (mpb == null) mpb = new MaterialPropertyBlock();
            Vector3 head = rig.Head.position;

            findTimer -= Time.deltaTime;
            if (findTimer <= 0f) { findTimer = 0.2f; playerAlong = Nearest(head); }

            float blend = WorldState.Instance != null ? WorldState.Instance.blend : 0f;
            Color c = Color.Lerp(nightColor, dreamColor, blend);
            float baseGlow = Mathf.Lerp(0.35f, 0.15f, blend);   // brighter in the dark
            bool toShrine = goal == Goal.Shrine;
            float end = goal == Goal.Tree ? treeAlong : goal == Goal.River ? riverAlong : goal == Goal.Clearing ? clearingAlong : toShrine ? branchAlong : -1f;
            float t = Time.time;

            for (int i = 0; i < markers.Length; i++)
            {
                var r = markers[i];
                if (r == null) continue;
                float along = markerAlong[i];
                // Only the stones near you need updating.
                if ((r.transform.position - head).sqrMagnitude > 45f * 45f) continue;
                bool onWay;
                if (markerRoute[i] == 0) onWay = goal != Goal.None && along > playerAlong - 2f && along <= end + 0.5f;
                else onWay = toShrine && along <= shrineAlong + 0.5f && (playerAlong < branchAlong + 0.5f || along > playerAlong - 2f);
                float glow = baseGlow;
                if (onWay)
                {
                    // A wave travelling toward the goal, every couple of seconds.
                    float wave = Mathf.Pow(Mathf.Max(0f, Mathf.Sin((along - t * 4f) * 0.35f)), 8f);
                    glow = 0.6f + 2.4f * wave;
                }
                mpb.SetColor("_Color", c * 0.7f);
                mpb.SetColor("_EmissionColor", c * glow);
                r.SetPropertyBlock(mpb);
            }
        }

        float Nearest(Vector3 p)
        {
            if (trailPoints == null || trailPoints.Length < 2) return 0f;
            float best = float.MaxValue, along = 0f;
            for (int i = 0; i < trailPoints.Length - 1; i++)
            {
                Vector3 a = trailPoints[i], b = trailPoints[i + 1];
                Vector3 ab = b - a; ab.y = 0;
                Vector3 ap = p - a; ap.y = 0;
                float k = Mathf.Clamp01(Vector3.Dot(ap, ab) / Mathf.Max(1e-4f, ab.sqrMagnitude));
                float d = (ap - ab * k).sqrMagnitude;
                if (d < best) { best = d; along = Mathf.Lerp(trailAlong[i], trailAlong[i + 1], k); }
            }
            return along;
        }
    }
}
