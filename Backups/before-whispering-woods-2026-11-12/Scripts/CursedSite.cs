using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace NightmareToDream
{
    /// <summary>
    /// One of the three cursed places (river bridge, hollow tree, stone circle).
    /// Cast the circle spell here to break the curse; colour returns around it.
    /// </summary>
    public class CursedSite : MonoBehaviour
    {
        public static readonly List<CursedSite> All = new List<CursedSite>();

        public string displayName = "Cursed place";
        [TextArea] public string hint = "Look around the forest.";
        public Transform cursedObject;
        public Light curseLight;
        public float restoreRadius = 14f;
        public float promptDistance = 7f;

        public bool Lifted { get; private set; }

        ParticleSystem mist;
        Vector3 baseScale;
        bool prompted;

        void OnEnable() => All.Add(this);
        void OnDisable() => All.Remove(this);

        void Start()
        {
            mist = Fx.Mist(transform, new Color(0.35f, 0.05f, 0.4f, 0.5f), 2.5f);
            if (cursedObject != null) baseScale = cursedObject.localScale;
        }

        public static CursedSite NearestUnlifted(Vector3 p, float maxDistance)
        {
            CursedSite best = null;
            float bestD = maxDistance;
            foreach (var s in All)
            {
                if (s.Lifted) continue;
                float d = Vector3.Distance(p, s.transform.position);
                if (d < bestD) { bestD = d; best = s; }
            }
            return best;
        }

        public static CursedSite NextUnlifted()
        {
            foreach (var s in All) if (!s.Lifted) return s;
            return null;
        }

        void Update()
        {
            if (Lifted) return;
            float pulse = 0.5f + 0.5f * Mathf.Sin(Time.time * 2f);
            if (curseLight != null) curseLight.intensity = 0.8f + 1.2f * pulse;
            if (cursedObject != null) cursedObject.localScale = baseScale * (1f + 0.05f * pulse);

            var rig = PlayerRig.Instance;
            if (!prompted && rig != null && Vector3.Distance(rig.Head.position, transform.position) < promptDistance)
            {
                prompted = true;
                bool hasWand = Wand.Instance != null && Wand.Instance.IsHeld;
                PromptUI.Show(hasWand
                    ? "This place is cursed. Draw a big circle in the air with your wand."
                    : "This place is cursed. You need something magic to break it...", 5f);
            }
        }

        public void Lift()
        {
            if (Lifted) return;
            Lifted = true;
            if (mist != null) mist.Stop();
            Fx.Burst(transform.position + Vector3.up, new Color(1f, 0.9f, 0.5f), 120, 4f, 0.08f, 2f);
            Fx.PlayAt(ProceduralAudio.Chime, transform.position, 1f, 0.6f, 0.8f);
            StartCoroutine(Restore());
            if (GameFlow.Instance != null) GameFlow.Instance.OnCurseLifted(this);
        }

        IEnumerator Restore()
        {
            if (curseLight != null) curseLight.color = new Color(1f, 0.85f, 0.5f);
            var nearby = new List<Themeable>();
            var weights = new List<float>();
            foreach (var t in Themeable.All)
            {
                float d = Vector3.Distance(t.transform.position, transform.position);
                if (d < restoreRadius) { nearby.Add(t); weights.Add(1f - d / restoreRadius); }
            }
            for (float k = 0; k < 3f; k += Time.deltaTime)
            {
                float a = k / 3f;
                for (int i = 0; i < nearby.Count; i++)
                    if (nearby[i] != null) nearby[i].Restore(a * Mathf.Lerp(0.35f, 0.8f, weights[i]));
                if (cursedObject != null) cursedObject.localScale = Vector3.Lerp(cursedObject.localScale, baseScale, a);
                if (curseLight != null) curseLight.intensity = Mathf.Lerp(2f, 0.6f, a);
                yield return null;
            }
        }
    }
}
