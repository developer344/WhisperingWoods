using System.Collections;
using UnityEngine;

namespace NightmareToDream
{
    /// <summary>
    /// A firefly drifting in the dark. Reach out and close your hand on it (grip),
    /// and it flies into your lantern.
    /// </summary>
    public class Firefly : MonoBehaviour
    {
        public float wanderRadius = 1.2f;
        public float speed = 0.35f;
        public float catchDistance = 0.14f;
        public float touchDistance = 0.07f;
        public bool catchable = true;

        Vector3 home, target;
        bool caught;
        Renderer rend;
        Light lightSource;
        float seed;

        void Start()
        {
            home = transform.position;
            rend = GetComponentInChildren<Renderer>();
            lightSource = GetComponentInChildren<Light>();
            seed = Random.value * 100f;
            PickTarget();
        }

        void PickTarget() => target = home + Random.insideUnitSphere * wanderRadius;

        void Update()
        {
            if (caught) return;

            transform.position = Vector3.MoveTowards(transform.position, target, speed * Time.deltaTime)
                                 + Vector3.up * Mathf.Sin(Time.time * 3f + seed) * 0.002f;
            if ((transform.position - target).sqrMagnitude < 0.01f) PickTarget();

            float pulse = 0.5f + 0.5f * Mathf.Sin(Time.time * 4f + seed);
            Mat.Tint(rend, new Color(1f, 1f, 0.5f), new Color(1f, 0.95f, 0.3f) * (1f + 3f * pulse));
            if (lightSource != null) lightSource.intensity = 0.2f + 0.5f * pulse;

            var rig = PlayerRig.Instance;
            if (!catchable || rig == null) return;
            if (TryCatch(rig, rig.LeftHand) || TryCatch(rig, rig.RightHand)) StartCoroutine(FlyIntoLantern());
#if UNITY_EDITOR
            if (PlayerRig.DebugKey(UnityEngine.InputSystem.Key.F1)) StartCoroutine(FlyIntoLantern());
#endif
        }

        bool TryCatch(PlayerRig rig, Transform hand)
        {
            float d = Vector3.Distance(hand.position, transform.position);
            return d < touchDistance || (d < catchDistance && rig.GripHeld(hand));
        }

        IEnumerator FlyIntoLantern()
        {
            caught = true;
            var lantern = Lantern.Instance;
            Vector3 start = transform.position;
            for (float t = 0; t < 0.6f; t += Time.deltaTime)
            {
                Vector3 end = lantern != null ? lantern.CorePosition : start + Vector3.up;
                transform.position = Vector3.Lerp(start, end, t / 0.6f) + Vector3.up * Mathf.Sin(t / 0.6f * Mathf.PI) * 0.15f;
                transform.localScale = Vector3.one * (1f - t / 0.6f * 0.7f);
                yield return null;
            }
            if (lantern != null) lantern.AddFirefly();
            Destroy(gameObject);
        }
    }
}
