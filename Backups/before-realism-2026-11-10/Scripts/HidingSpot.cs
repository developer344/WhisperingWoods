using System.Collections.Generic;
using UnityEngine;

namespace NightmareToDream
{
    /// <summary>A bush the player can crouch behind to hide in the nightmare.</summary>
    public class HidingSpot : MonoBehaviour
    {
        public float radius = 2.2f;
        public static readonly List<HidingSpot> All = new List<HidingSpot>();

        float rustle;
        bool playerNear;

        void OnEnable() => All.Add(this);
        void OnDisable() => All.Remove(this);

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
            // A small rustle when the player first comes close, to draw attention to the bush.
            var rig = PlayerRig.Instance;
            if (rig == null || WorldState.Current != World.Nightmare) return;
            Vector3 d = transform.position - rig.Head.position; d.y = 0;
            bool near = d.magnitude < radius + 2f;
            if (near && !playerNear)
            {
                rustle = 1f;
                Fx.PlayAt(ProceduralAudio.Footstep, transform.position + Vector3.up * 0.5f, 0.4f, 1f, 1.6f);
            }
            playerNear = near;
            if (rustle > 0f)
            {
                rustle -= Time.deltaTime;
                transform.localScale = Vector3.one * (1f + Mathf.Sin(rustle * 40f) * 0.03f * Mathf.Max(0f, rustle));
                if (rustle <= 0f) transform.localScale = Vector3.one;
            }
        }
    }
}
