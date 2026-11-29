using System.Collections;
using UnityEngine;

namespace NightmareToDream
{
    /// <summary>
    /// Dream: point the wand (or your right hand) at this object and shake the
    /// controller, and it floats up ("wingardium leviosa").
    /// </summary>
    public class Levitatable : MonoBehaviour
    {
        public float height = 1.6f;
        public float hoverSeconds = 6f;
        public bool IsFloating { get; private set; }

        public void Levitate()
        {
            if (!IsFloating) StartCoroutine(Float());
        }

        IEnumerator Float()
        {
            IsFloating = true;
            Vector3 start = transform.position;
            Quaternion rot = transform.rotation;
            Fx.Burst(start, new Color(0.7f, 0.9f, 1f), 30, 1.2f);
            Fx.PlayAt(ProceduralAudio.Chime, start, 0.6f, 1f, 1.2f);
            for (float t = 0; t < 1.5f; t += Time.deltaTime)
            {
                transform.position = start + Vector3.up * height * Mathf.SmoothStep(0, 1, t / 1.5f);
                yield return null;
            }
            for (float t = 0; t < hoverSeconds; t += Time.deltaTime)
            {
                transform.position = start + Vector3.up * (height + Mathf.Sin(t * 2f) * 0.1f);
                transform.rotation = rot * Quaternion.Euler(0, t * 30f, Mathf.Sin(t) * 10f);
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
    }
}
