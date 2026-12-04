using System.Collections;
using UnityEngine;

namespace NightmareToDream
{
    /// <summary>
    /// The frozen river between the fallen tree and the Moon Clearing (the class keeps its old name so
    /// scenes keep working). It winds across the woods from wall to wall; dark stones sit under the ice
    /// where it crosses the trail. VS2 only: sit or crouch on the bank and stay still (meditate). Winter
    /// turns to spring: the ice melts, cherry blossoms rain down, and the stones rise into a path.
    /// In the dream the ice is thick enough to walk on where the trail crosses (iceCrossing), so the
    /// Moon Clearing can be reached before or after spring: the dream trials come in any order.
    /// </summary>
    public class FrozenLake : MonoBehaviour
    {
        public static FrozenLake Instance { get; private set; }

        public Renderer ice;
        public Transform[] stones;
        public float stoneRise = 0.22f;
        public GameObject gate;
        public GameObject springPath;
        [Tooltip("A walkable floor on the ice where the trail crosses: on in the dream until spring.")]
        public GameObject iceCrossing;
        public Transform meditateSpot;
        public float meditateRadius = 6f;
        public float meditateSeconds = 10f;
        public float stillSpeed = 0.25f;
        public Themeable[] blossomTrees;

        public bool IsSpring { get; private set; }
        public bool PlayerAtShore { get; private set; }
        /// <summary>How far the stillness has got, 0 to 1 (spring comes at 1).</summary>
        public float Progress => IsSpring ? 1f : Mathf.Clamp01(stillTime / Mathf.Max(0.1f, meditateSeconds));

        float stillTime;

        AudioSource calm;
        AudioSource iceBed;   // Meditate_Ice: frozen-lake atmosphere under the Calm pad

        void Awake() => Instance = this;

        void Start()
        {
            if (springPath != null) springPath.SetActive(false);
            if (iceCrossing != null) iceCrossing.SetActive(false);
            Mat.Tint(ice, new Color(0.75f, 0.88f, 1f, 0.55f), Color.black);
        }

        void Update()
        {
            if (IsSpring) return;
            // Frozen: closed in the nightmare; in the dream the gates open onto walkable ice.
            bool dream = WorldState.Current == World.Dream;
            if (gate != null && gate.activeSelf == dream) gate.SetActive(!dream);
            if (iceCrossing != null && iceCrossing.activeSelf != dream) iceCrossing.SetActive(dream);
            var rig = PlayerRig.Instance;
            if (rig == null) return;
            Vector3 spot = meditateSpot != null ? meditateSpot.position : transform.position;
            Vector3 d = rig.Head.position - spot; d.y = 0;
            // Near the shore spot, or anywhere along the near (south) bank of the river.
            Vector3 p = rig.Head.position;
            float e = River.E(p.x, p.z);
            PlayerAtShore = d.magnitude < meditateRadius || (River.SouthOf(p.x, p.z) && e > 0.9f && e < 1.6f);
#if UNITY_EDITOR
            if (PlayerRig.DebugKey(UnityEngine.InputSystem.Key.F4)) { StartCoroutine(Spring()); return; }
#endif
            // Meditating: a calm chord breathes in and out while you sit still (louder the stiller you are).
            bool meditating = WorldState.Current == World.Dream && PlayerAtShore && rig.IsCrouching;
            if (calm == null && meditating) calm = Fx.Loop(gameObject, ProceduralAudio.Calm, 0f);
            if (calm != null) calm.volume = Mathf.MoveTowards(calm.volume, meditating ? 0.12f + 0.25f * Progress : 0f, Time.deltaTime * 0.15f);
            if (iceBed == null && meditating) { var ice = ProceduralAudio.File("Meditate_Ice"); if (ice != null) { iceBed = Fx.Loop(gameObject, ice, 0f); iceBed.time = Random.Range(0f, ice.length - 1f); } }
            if (iceBed != null) iceBed.volume = Mathf.MoveTowards(iceBed.volume, meditating && !IsSpring ? 0.12f + 0.4f * Progress : 0f, Time.deltaTime * 0.2f);
            if (WorldState.Current != World.Dream || !PlayerAtShore) { stillTime = 0f; return; }
            if (!rig.IsCrouching) { stillTime = 0f; return; }
            stillTime = rig.HeadSpeed < stillSpeed ? stillTime + Time.deltaTime : Mathf.Max(0f, stillTime - Time.deltaTime);
            if (stillTime >= meditateSeconds) StartCoroutine(Spring());
        }

        IEnumerator MoreCracks()
        {
            for (int i = 0; i < 4; i++)
            {
                yield return new WaitForSeconds(Random.Range(0.5f, 1.1f));
                Fx.PlayAt(ProceduralAudio.IceCrack, transform.position + Random.insideUnitSphere * 8f, 0.8f, 0.8f, Random.Range(0.8f, 1.2f));
            }
        }

        IEnumerator Spring()
        {
            IsSpring = true;
            // Ice cracking first, then running water and birdsong.
            Fx.PlayAt(ProceduralAudio.IceCrack, transform.position, 1f, 0.4f, 1f);
            { var c_p_Lake_Thaw = ProceduralAudio.Slot("Lake_Thaw", ProceduralAudio.Chime, 0.8f, out var p_Lake_Thaw); Fx.Play2D(c_p_Lake_Thaw, 0.7f, p_Lake_Thaw); }
            StartCoroutine(MoreCracks());
            var petals = Fx.Rain(transform, new Color(1f, 0.75f, 0.85f), new Vector3(30f, 1f, 22f), 220f, 0.06f, 0.06f);
            petals.transform.localPosition = new Vector3(0, 7f, 0);
            var birds = Fx.Loop(gameObject, ProceduralAudio.Birdsong, 0f, 0.4f);
            var water = Fx.Loop(gameObject, ProceduralAudio.Stream, 0f, 0.6f);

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
                birds.volume = 0.35f * Mathf.Clamp01(k * 1.5f - 0.5f);
                water.volume = 0.45f * Mathf.Clamp01(k * 2f - 0.3f);
                // Flowers opening: a few soft bells, far apart (and the calm chord fades out under them).
                if (calm != null) calm.volume = Mathf.Lerp(calm.volume, 0f, Time.deltaTime * 0.5f);
                if (Random.value < Time.deltaTime * 0.8f) Fx.PlayAt(ProceduralAudio.Bloom, transform.position + Random.insideUnitSphere * 8f, 0.25f, 1f, Random.Range(0.9f, 1.25f));
                yield return null;
            }
            if (calm != null) Destroy(calm);
            Fx.PlayAt(ProceduralAudio.Splash, transform.position, 0.8f, 0.3f, 0.6f);
            ice.enabled = false;
            if (gate != null) gate.SetActive(false);
            if (iceCrossing != null) iceCrossing.SetActive(false);
            if (springPath != null) springPath.SetActive(true);
            if (WoodsFlow.Instance != null) WoodsFlow.Instance.OnSpring();
        }
    }
}
