using UnityEngine;

namespace NightmareToDream
{
    /// <summary>Scales an object up from nothing.</summary>
    public class GrowIn : MonoBehaviour
    {
        public float seconds = 0.8f;
        Vector3 target;
        float t;

        void Awake()
        {
            target = transform.localScale;
            transform.localScale = Vector3.zero;
        }

        void Update()
        {
            t += Time.deltaTime / seconds;
            transform.localScale = target * Mathf.SmoothStep(0f, 1f, Mathf.Min(1f, t) * 1.1f);
            if (t >= 1f) Destroy(this);
        }
    }
}
