using UnityEngine;

namespace NightmareToDream
{
    /// <summary>A crow flying away from the CrowTree.</summary>
    public class Bird : MonoBehaviour
    {
        Vector3 velocity;
        float seed;

        void Start()
        {
            var away = Random.insideUnitSphere; away.y = Mathf.Abs(away.y) + 0.6f;
            velocity = away.normalized * Random.Range(4f, 7f);
            seed = Random.value * 10f;
            transform.rotation = Quaternion.LookRotation(velocity);
            Destroy(gameObject, 5f);
        }

        void Update()
        {
            transform.position += velocity * Time.deltaTime;
            var s = transform.localScale;
            s.x = 0.35f * Mathf.Abs(Mathf.Sin(Time.time * 18f + seed)) + 0.05f;
            transform.localScale = s;
        }
    }
}
