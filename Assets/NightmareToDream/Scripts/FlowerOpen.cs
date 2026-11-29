using UnityEngine;

namespace NightmareToDream
{
    /// <summary>
    /// Scene 11: the flowers in the Moon Clearing open when the dream self dances.
    /// In the nightmare they stay shut as buds. Once open, they stay open.
    /// </summary>
    public class FlowerOpen : MonoBehaviour
    {
        public Transform blossom;
        [Range(0.05f, 1f)] public float closedScale = 0.3f;
        public float openSeconds = 2.5f;

        Vector3 openScale;
        float k, delay;
        bool opened, forced;

        /// <summary>Open now, in any world (the tower's flower pots, when you dance).</summary>
        public void Open() { opened = forced = true; delay = Random.Range(0f, 0.6f); }

        void Start()
        {
            if (blossom == null) { enabled = false; return; }
            openScale = blossom.localScale;
            delay = Random.Range(0f, 1.5f);
            Apply();
        }

        void Update()
        {
            bool dream = WorldState.Current == World.Dream;
            if (dream && Swayer.Dancing) opened = true;
            if (opened && delay > 0f) { delay -= Time.deltaTime; return; }
            float target = opened && (dream || forced) ? 1f : 0f;
            if (Mathf.Approximately(k, target)) return;
            k = Mathf.MoveTowards(k, target, Time.deltaTime / openSeconds);
            Apply();
        }

        void Apply()
        {
            float e = Mathf.SmoothStep(0f, 1f, k);
            float wide = Mathf.Lerp(closedScale, 1f, e);
            blossom.localScale = new Vector3(openScale.x * wide, openScale.y * Mathf.Lerp(1.3f, 1f, e) * wide, openScale.z * wide);
        }
    }
}
