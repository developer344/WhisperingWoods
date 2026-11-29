using System.Collections.Generic;
using UnityEngine;

namespace NightmareToDream
{
    /// <summary>
    /// Gives a renderer a nightmare colour and a dream colour. The world blends between
    /// them when a curse is lifted (locally) and when the whole forest turns into the dream.
    /// Foliage, ground and flowers also follow the current season in the dream.
    /// </summary>
    [ExecuteAlways]
    [RequireComponent(typeof(Renderer))]
    public class Themeable : MonoBehaviour
    {
        public enum Role { Static, Ground, Foliage, Trunk, Flower, Water }

        public Role role = Role.Static;
        public Color nightmareColor = new Color(0.1f, 0.1f, 0.1f);
        public Color dreamColor = Color.white;
        [Tooltip("Glow strength in the nightmare (needs the Glow material).")]
        public float nightmareEmission;
        [Tooltip("Glow strength in the dream (needs the Glow material).")]
        public float dreamEmission;

        public static readonly List<Themeable> All = new List<Themeable>();
        static float globalBlend;

        float localBlend;
        Renderer rend;
        MaterialPropertyBlock mpb;

        public float Blend => Application.isPlaying ? Mathf.Max(globalBlend, localBlend) : 0f;

        void OnEnable()
        {
            All.Add(this);
            rend = GetComponent<Renderer>();
            Apply();
        }

        void OnDisable() => All.Remove(this);

#if UNITY_EDITOR
        void OnValidate() { rend = GetComponent<Renderer>(); Apply(); }
#endif

        public static void SetGlobal(float t)
        {
            globalBlend = t;
            RefreshAll();
        }

        public static void RefreshAll()
        {
            for (int i = 0; i < All.Count; i++) All[i].Apply();
        }

        /// <summary>Partly restore colour around a lifted curse (0 = nightmare, 1 = dream).</summary>
        public void Restore(float amount)
        {
            if (amount <= localBlend) return;
            localBlend = Mathf.Clamp01(amount);
            Apply();
        }

        public Color DreamColorNow => SeasonManager.Tint(role, dreamColor);

        public void Apply()
        {
            if (rend == null) return;
            if (mpb == null) mpb = new MaterialPropertyBlock();
            float t = Blend;
            Color dream = DreamColorNow;
            Color c = Color.Lerp(nightmareColor, dream, t);
            Color e = Color.Lerp(nightmareColor * nightmareEmission, dream * dreamEmission, t);
            rend.GetPropertyBlock(mpb);
            mpb.SetColor("_Color", c);
            mpb.SetColor("_EmissionColor", e);
            rend.SetPropertyBlock(mpb);
        }
    }
}
