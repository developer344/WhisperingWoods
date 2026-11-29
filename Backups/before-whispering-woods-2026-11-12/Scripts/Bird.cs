using UnityEngine;

namespace NightmareToDream
{
    /// <summary>A crow flying away from the CrowTree.</summary>
    public class Bird : MonoBehaviour
    {
        Vector3 velocity, baseScale;
        float seed;

        void Start()
        {
            var away = Random.insideUnitSphere; away.y = Mathf.Abs(away.y) + 0.6f;
            velocity = away.normalized * Random.Range(4f, 7f);
            seed = Random.value * 10f;
            baseScale = transform.localScale;
            transform.rotation = Quaternion.LookRotation(velocity);
            Destroy(gameObject, 5f);
        }

        void Update()
        {
            transform.position += velocity * Time.deltaTime;
            // Flap: fold the wings in and out.
            var s = baseScale;
            s.x *= 0.2f + 0.8f * Mathf.Abs(Mathf.Sin(Time.time * 18f + seed));
            transform.localScale = s;
        }
    }
}
