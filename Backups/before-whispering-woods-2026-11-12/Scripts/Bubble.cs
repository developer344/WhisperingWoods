using UnityEngine;

namespace NightmareToDream
{
    /// <summary>Dream: drawing the circle spell makes a bubble. Touch it to pop it into sparkles.</summary>
    public class Bubble : MonoBehaviour
    {
        public float radius = 0.2f;
        float life = 14f, seed;

        public static Bubble Spawn(Vector3 position, float radius)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            Destroy(go.GetComponent<Collider>());
            go.name = "Bubble";
            go.transform.position = position;
            go.transform.localScale = Vector3.one * radius * 2f;
            var tint = Color.HSVToRGB(Random.value, 0.35f, 1f);
            tint.a = 0.35f;
            go.GetComponent<Renderer>().sharedMaterial = Mat.New(Mat.Transparent, tint);
            var b = go.AddComponent<Bubble>();
            b.radius = radius;
            return b;
        }

        void Start() => seed = Random.value * 10f;

        void Update()
        {
            life -= Time.deltaTime;
            transform.position += new Vector3(Mathf.Sin(Time.time + seed) * 0.1f, 0.25f, Mathf.Cos(Time.time * 0.7f + seed) * 0.1f) * Time.deltaTime;
            var rig = PlayerRig.Instance;
            bool touched = rig != null &&
                (Vector3.Distance(rig.LeftHand.position, transform.position) < radius + 0.05f ||
                 Vector3.Distance(rig.RightHand.position, transform.position) < radius + 0.05f);
            if (touched || life <= 0f) Pop();
        }

        void Pop()
        {
            Fx.Burst(transform.position, Color.HSVToRGB(Random.value, 0.3f, 1f), 30, 1.5f, 0.04f, 0.8f);
            Fx.PlayAt(ProceduralAudio.Pop, transform.position, 0.8f, 1f, Random.Range(0.8f, 1.3f));
            Destroy(gameObject);
        }
    }
}
