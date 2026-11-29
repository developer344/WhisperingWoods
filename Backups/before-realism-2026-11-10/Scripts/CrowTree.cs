using UnityEngine;

namespace NightmareToDream
{
    /// <summary>
    /// Point your lantern (or look) at this tree and crows burst out screaming.
    /// Right after, the footsteps start following you.
    /// </summary>
    public class CrowTree : MonoBehaviour
    {
        public Transform canopy;
        public float range = 14f;
        public int birds = 7;
        bool done;

        void Update()
        {
            if (done || WorldState.Current != World.Nightmare) return;
            var rig = PlayerRig.Instance;
            var lantern = Lantern.Instance;
            if (rig == null || lantern == null || !lantern.IsLit) return;

            if (Hits(rig.LeftHand.position, rig.LeftHand.forward) || Hits(rig.Head.position, rig.Head.forward))
                Burst();
        }

        bool Hits(Vector3 origin, Vector3 dir)
        {
            if (!Physics.SphereCast(origin, 0.4f, dir, out var hit, range, ~0, QueryTriggerInteraction.Ignore)) return false;
            return hit.transform.IsChildOf(transform);
        }

        void Burst()
        {
            done = true;
            Vector3 p = canopy != null ? canopy.position : transform.position + Vector3.up * 4f;
            Fx.PlayAt(ProceduralAudio.Crow, p, 1f);
            Fx.PlayAt(ProceduralAudio.Crow, p + Vector3.right, 0.7f, 1f, 1.15f);
            for (int i = 0; i < birds; i++)
            {
                var b = GameObject.CreatePrimitive(PrimitiveType.Cube);
                Destroy(b.GetComponent<Collider>());
                b.name = "Crow";
                b.transform.position = p + Random.insideUnitSphere * 0.8f;
                b.transform.localScale = new Vector3(0.35f, 0.05f, 0.18f);
                b.GetComponent<Renderer>().sharedMaterial = Mat.Get(Mat.Lit);
                Mat.Tint(b.GetComponent<Renderer>(), new Color(0.02f, 0.02f, 0.03f), Color.black);
                b.AddComponent<Bird>();
            }
            if (Stalker.Instance != null) Stalker.Instance.Activate();
        }
    }
}
