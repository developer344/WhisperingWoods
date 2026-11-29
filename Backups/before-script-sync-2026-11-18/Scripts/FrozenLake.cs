using System.Collections;
using UnityEngine;

namespace NightmareToDream
{
    /// <summary>
    /// The frozen lake between the fallen tree and the Moon Clearing. Dark stones sit under the ice.
    /// VS2 only: sit or crouch on the shore and stay still (meditate). Winter turns to spring:
    /// the ice melts, cherry blossoms rain down, and the stones rise into a path across the water.
    /// </summary>
    public class FrozenLake : MonoBehaviour
    {
        public static FrozenLake Instance { get; private set; }

        public Renderer ice;
        public Transform[] stones;
        public float stoneRise = 0.22f;
        public GameObject gate;
        public GameObject springPath;
        public Transform meditateSpot;
        public float meditateRadius = 6f;
        public float meditateSeconds = 3f;
        public float stillSpeed = 0.25f;
        public Themeable[] blossomTrees;

        public bool IsSpring { get; private set; }
        public bool PlayerAtShore { get; private set; }

        float stillTime;
        bool promptedBreathe;

        void Awake() => Instance = this;

        void Start()
        {
            if (springPath != null) springPath.SetActive(false);
            Mat.Tint(ice, new Color(0.75f, 0.88f, 1f, 0.55f), Color.black);
        }

        void Update()
        {
            var rig = PlayerRig.Instance;
            if (rig == null || IsSpring) return;
            Vector3 spot = meditateSpot != null ? meditateSpot.position : transform.position;
            Vector3 d = rig.Head.position - spot; d.y = 0;
            PlayerAtShore = d.magnitude < meditateRadius;
#if UNITY_EDITOR
            if (PlayerRig.DebugKey(UnityEngine.InputSystem.Key.F4)) { StartCoroutine(Spring()); return; }
#endif
            if (WorldState.Current != World.Dream || !PlayerAtShore) { stillTime = 0f; return; }
            if (!rig.IsCrouching) { stillTime = 0f; return; }
            if (!promptedBreathe) { promptedBreathe = true; PromptUI.Show("Be still. Breathe in... and out...", 4f); }
            stillTime = rig.HeadSpeed < stillSpeed ? stillTime + Time.deltaTime : Mathf.Max(0f, stillTime - Time.deltaTime);
            if (stillTime >= meditateSeconds) StartCoroutine(Spring());
        }

        IEnumerator Spring()
        {
            IsSpring = true;
            Fx.PlayAt(ProceduralAudio.Splash, transform.position, 1f, 0.3f, 0.6f);
            Fx.Play2D(ProceduralAudio.Chime, 0.7f, 0.8f);
            var petals = Fx.Rain(transform, new Color(1f, 0.75f, 0.85f), new Vector3(30f, 1f, 22f), 220f, 0.06f, 0.06f);
            petals.transform.localPosition = new Vector3(0, 7f, 0);
            var birds = Fx.Loop(gameObject, ProceduralAudio.Chirp, 0f, 0.4f);

            var low = new float[stones.Length];
            for (int i = 0; i < stones.Length; i++) low[i] = stones[i].localPosition.y;
            Vector3 iceScale = ice.transform.localScale;
            const float seconds = 6f;
            for (float t = 0; t < seconds; t += Time.deltaTime)
            {
                float k = t / seconds;
                Mat.Tint(ice, new Color(0.75f, 0.88f, 1f, 0.55f * (1f - k)), Color.black);
                ice.transform.localScale = new Vector3(iceScale.x * (1f - 0.15f * k), iceScale.y, iceScale.z * (1f - 0.15f * k));
                for (int i = 0; i < stones.Length; i++)
                {
                    float sk = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(k * 1.6f - i * 0.04f));
                    var p = stones[i].localPosition;
                    p.y = low[i] + stoneRise * sk;
                    stones[i].localPosition = p;
                }
                foreach (var tr in blossomTrees) if (tr != null) tr.Restore(k);
                birds.volume = 0.25f * k;
                if (Random.value < Time.deltaTime * 3f) Fx.PlayAt(ProceduralAudio.Pop, transform.position + Random.insideUnitSphere * 8f, 0.4f, 1f, Random.Range(0.4f, 0.7f));
                yield return null;
            }
            ice.enabled = false;
            if (gate != null) gate.SetActive(false);
            if (springPath != null) springPath.SetActive(true);
            if (WoodsFlow.Instance != null) WoodsFlow.Instance.OnSpring();
        }
    }
}
