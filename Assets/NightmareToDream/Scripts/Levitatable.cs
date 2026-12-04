using System.Collections;
using UnityEngine;

namespace NightmareToDream
{
    /// <summary>
    /// VS1: the same gesture only makes it shudder and drop back (Strain): too heavy for the nightmare self.
    /// VS2: point the wand at this and shake it (Levitara!) and it floats, turns slowly, and settles
    /// back. Rocks, stumps, branches, logs, boulders and toadstools in the woods all can; in the dream
    /// they shimmer when the wand points at them (BodyBehaviours).
    /// With moveAside set (the fallen tree), it rises, drifts to the side and lands there for good.
    /// </summary>
    public class Levitatable : MonoBehaviour
    {
        public static readonly System.Collections.Generic.List<Levitatable> All = new System.Collections.Generic.List<Levitatable>();

        public float height = 1.6f;
        public float hoverSeconds = 6f;
        [Tooltip("How fast it turns while floating (degrees per second): small things spin, heavy ones barely turn.")]
        public float spin = 30f;
        [Header("Fallen tree")]
        public bool moveAside;
        public Vector3 asideOffset = new Vector3(5f, 0f, 1.5f);
        public float asideYaw = 35f;

        /// <summary>The nightmare self tried to lift this: it only shuddered.</summary>
        public static event System.Action<Levitatable> Strained;

        public bool IsFloating { get; private set; }
        public bool Moved { get; private set; }
        public bool CanLift => !IsFloating && !Moved;

        void OnEnable() => All.Add(this);
        void OnDisable() => All.Remove(this);

        public void Levitate()
        {
            if (IsFloating || Moved) return;
            StartCoroutine(moveAside ? MoveAside() : Float());
        }

        bool straining;

        /// <summary>
        /// The nightmare self tries Levitara: it shudders and groans, rises a finger's width, and drops back
        /// with a thud. Too heavy, felt in the hands (a strained buzz, then a jolt).
        /// </summary>
        public void Strain()
        {
            if (IsFloating || Moved || straining) return;
            StartCoroutine(StrainRoutine());
            Strained?.Invoke(this);
        }

        IEnumerator StrainRoutine()
        {
            straining = true;
            Vector3 start = transform.position;
            Quaternion rot = transform.rotation;
            float size = moveAside ? 1f : 0.4f;
            { var c_p_Levitate_Fail = ProceduralAudio.Slot("Levitate_Fail", ProceduralAudio.Drone, 0.5f, out var p_Levitate_Fail); Fx.PlayAt(c_p_Levitate_Fail, start, 0.7f, 0.6f, p_Levitate_Fail); }
            const float seconds = 1.1f;
            for (float t = 0; t < seconds; t += Time.deltaTime)
            {
                float k = t / seconds;
                float lift = Mathf.Sin(k * Mathf.PI) * 0.03f * size;
                float shudder = Mathf.Sin(t * 70f) * 0.6f * size * (1f - k);
                transform.position = start + Vector3.up * lift;
                transform.rotation = rot * Quaternion.Euler(shudder, 0f, shudder * 0.5f);
                if (Random.value < Time.deltaTime * 10f) PlayerRig.Haptic(1, 0.3f, 0.05f);
                yield return null;
            }
            transform.position = start;
            transform.rotation = rot;
            { var c_p_Levitate_Fail_Drop = ProceduralAudio.Slot("Levitate_Fail_Drop", ProceduralAudio.Footstep, 0.45f, out var p_Levitate_Fail_Drop); Fx.PlayAt(c_p_Levitate_Fail_Drop, start, 0.9f, 0.5f, p_Levitate_Fail_Drop); }
            Fx.Burst(start, new Color(0.35f, 0.32f, 0.3f), 18, 0.5f, 0.05f);
            PlayerRig.Haptic(1, 0.8f, 0.12f);
            straining = false;
        }

        IEnumerator Float()
        {
            IsFloating = true;
            Vector3 start = transform.position;
            Quaternion rot = transform.rotation;
            Fx.Burst(start, new Color(0.7f, 0.9f, 1f), 30, 1.2f);
            { var c_p_Levitate_Up = ProceduralAudio.Slot("Levitate_Up", ProceduralAudio.Chime, 1.2f, out var p_Levitate_Up); Fx.PlayAt(c_p_Levitate_Up, start, 0.6f, 1f, p_Levitate_Up); }
            for (float t = 0; t < 1.5f; t += Time.deltaTime)
            {
                transform.position = start + Vector3.up * height * Mathf.SmoothStep(0, 1, t / 1.5f);
                yield return null;
            }
            for (float t = 0; t < hoverSeconds; t += Time.deltaTime)
            {
                transform.position = start + Vector3.up * (height + Mathf.Sin(t * 2f) * 0.1f);
                transform.rotation = rot * Quaternion.Euler(0, t * spin, Mathf.Sin(t) * 10f);
                yield return null;
            }
            Vector3 top = transform.position;
            for (float t = 0; t < 1.5f; t += Time.deltaTime)
            {
                transform.position = Vector3.Lerp(top, start, Mathf.SmoothStep(0, 1, t / 1.5f));
                transform.rotation = Quaternion.Slerp(transform.rotation, rot, t / 1.5f);
                yield return null;
            }
            transform.position = start;
            transform.rotation = rot;
            IsFloating = false;
        }

        IEnumerator MoveAside()
        {
            IsFloating = true;
            var cols = GetComponentsInChildren<Collider>();
            foreach (var c in cols) c.enabled = false;
            Vector3 start = transform.position;
            Quaternion rot = transform.rotation;
            Vector3 end = start + asideOffset;
            Quaternion endRot = Quaternion.Euler(0, asideYaw, 0) * rot;
            { var c_p_Levitate_Tree = ProceduralAudio.Slot("Levitate_Tree", ProceduralAudio.Chime, 0.9f, out var p_Levitate_Tree); Fx.PlayAt(c_p_Levitate_Tree, start, 0.9f, 0.6f, p_Levitate_Tree); }
            var sparkles = Fx.Rain(transform, new Color(0.8f, 0.95f, 1f), new Vector3(4f, 0.5f, 1f), 120f, 0.04f, -0.05f);
            const float rise = 2f, drift = 3f, land = 1.6f;
            for (float t = 0; t < rise; t += Time.deltaTime)
            {
                transform.position = start + Vector3.up * 2.2f * Mathf.SmoothStep(0, 1, t / rise);
                transform.rotation = rot * Quaternion.Euler(Mathf.Sin(t * 2f) * 3f, 0, Mathf.Sin(t * 1.3f) * 4f);
                yield return null;
            }
            Vector3 top = transform.position;
            for (float t = 0; t < drift; t += Time.deltaTime)
            {
                float k = Mathf.SmoothStep(0, 1, t / drift);
                transform.position = Vector3.Lerp(top, end + Vector3.up * 2.2f, k) + Vector3.up * Mathf.Sin(t * 2.5f) * 0.08f;
                transform.rotation = Quaternion.Slerp(rot, endRot, k);
                yield return null;
            }
            Vector3 hover = transform.position;
            for (float t = 0; t < land; t += Time.deltaTime)
            {
                transform.position = Vector3.Lerp(hover, end, Mathf.SmoothStep(0, 1, t / land));
                yield return null;
            }
            transform.position = end;
            transform.rotation = endRot;
            sparkles.Stop();
            Fx.Burst(end, new Color(0.8f, 0.95f, 1f), 60, 1.5f, 0.05f);
            { var c_p_Tree_Land = ProceduralAudio.Slot("Tree_Land", ProceduralAudio.Hoof, 0.4f, out var p_Tree_Land); Fx.PlayAt(c_p_Tree_Land, end, 0.6f, 1f, p_Tree_Land); }
            foreach (var c in cols) c.enabled = true;
            IsFloating = false;
            Moved = true;
            if (WoodsFlow.Instance != null) WoodsFlow.Instance.OnTreeMoved();
        }
    }
}
