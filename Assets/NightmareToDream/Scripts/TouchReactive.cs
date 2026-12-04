using System.Collections.Generic;
using UnityEngine;

namespace NightmareToDream
{
    /// <summary>
    /// Something in the woods you can touch with a hand: a tree, branch, stone or the fallen trunk.
    /// VS1: the woods push back. A cold jolt runs through the controller and the wand light dims.
    /// VS2: the woods answer back. Wood blooms where you touch it; stone chimes.
    /// </summary>
    public class TouchReactive : MonoBehaviour
    {
        public enum Surface { Wood, Stone }

        public static readonly List<TouchReactive> All = new List<TouchReactive>();
        public Surface kind = Surface.Wood;
        public float reach = 0.07f;

        Collider[] colliders;
        float cooldown;

        static Mesh blossom;

        void OnEnable() => All.Add(this);
        void OnDisable() => All.Remove(this);
        void Awake() => colliders = GetComponentsInChildren<Collider>();

        /// <summary>Called every frame by BodyBehaviours.</summary>
        public static void CheckHands(PlayerRig rig)
        {
            for (int i = 0; i < All.Count; i++)
            {
                var t = All[i];
                t.cooldown -= Time.deltaTime;
                if (t.cooldown > 0f) continue;
                if (t.Touching(rig.LeftHand.position, out var p)) t.Touched(-1, p);
                else if (t.Touching(rig.RightHand.position, out p)) t.Touched(1, p);
            }
        }

        bool Touching(Vector3 hand, out Vector3 point)
        {
            point = hand;
            foreach (var c in colliders)
            {
                if (c == null || !c.enabled) continue;
                if (!c.bounds.Contains(hand) && (c.bounds.ClosestPoint(hand) - hand).sqrMagnitude > reach * reach) continue;
                var p = c.ClosestPoint(hand);
                if ((p - hand).sqrMagnitude < reach * reach) { point = p; return true; }
            }
            return false;
        }

        void Touched(int hand, Vector3 point)
        {
            cooldown = 1.2f;
            if (WorldState.Current == World.Nightmare)
            {
                PlayerRig.Haptic(hand, 0.9f, 0.18f);
                if (Wand.Instance != null) Wand.Instance.Dim(0.2f);
                Fx.Burst(point, new Color(0.08f, 0.06f, 0.1f), 12, 0.4f, 0.04f, 0.8f);
                { var c_p_Touch_Tree_Nightmare = ProceduralAudio.Slot("Touch_Tree_Nightmare", ProceduralAudio.Hoof, 0.5f, out var p_Touch_Tree_Nightmare); Fx.PlayAt(c_p_Touch_Tree_Nightmare, point, 0.35f, 1f, p_Touch_Tree_Nightmare); }
                if (WoodsFlow.Instance != null) WoodsFlow.Instance.OnTouched(this);
            }
            else
            {
                PlayerRig.Haptic(hand, 0.25f, 0.06f);
                if (kind == Surface.Stone)
                {
                    { var c_p_Touch_Stone = ProceduralAudio.Slot("Touch_Stone", ProceduralAudio.Chime, Random.Range(1.6f, 2.2f), out var p_Touch_Stone); Fx.PlayAt(c_p_Touch_Stone, point, 0.6f, 1f, p_Touch_Stone); }
                    Fx.Burst(point, new Color(0.7f, 0.9f, 1f), 25, 0.6f, 0.03f);
                }
                else
                {
                    { var c_p_Touch_Tree_Dream = ProceduralAudio.Slot("Touch_Tree_Dream", ProceduralAudio.Chime, Random.Range(1.1f, 1.4f), out var p_Touch_Tree_Dream); Fx.PlayAt(c_p_Touch_Tree_Dream, point, 0.4f, 1f, p_Touch_Tree_Dream); }
                    Fx.Burst(point, new Color(1f, 0.75f, 0.85f), 25, 0.5f, 0.035f);
                    Bloom(point);
                }
            }
        }

        /// <summary>A few small flowers open where the hand touched.</summary>
        void Bloom(Vector3 point)
        {
            if (blossom == null) blossom = MeshFactory.Blossom(77, 5, 0.035f).ToMesh("Touch Blossom");
            for (int i = 0; i < 3; i++)
            {
                var go = new GameObject("Blossom");
                go.transform.SetParent(transform, true);
                go.transform.position = point + Random.insideUnitSphere * 0.08f;
                go.transform.rotation = Random.rotation;
                go.AddComponent<MeshFilter>().sharedMesh = blossom;
                var r = go.AddComponent<MeshRenderer>();
                r.sharedMaterial = Mat.Get(Mat.Glow);
                var c = Color.HSVToRGB(Random.Range(0.85f, 1f), 0.35f, 1f);
                Mat.Tint(r, c, c * 0.4f);
                go.AddComponent<GrowIn>();
            }
        }
    }
}
