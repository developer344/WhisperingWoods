using UnityEngine;

namespace NightmareToDream
{
    /// <summary>The tower ceiling full of slowly moving stars.</summary>
    public class StarCeiling : MonoBehaviour
    {
        public float degreesPerSecond = 1.5f;
        Renderer[] stars;
        float visible = 1f;

        void Start()
        {
            stars = GetComponentsInChildren<Renderer>();
            SetVisible(visible);
        }

        public void SetVisible(float v)
        {
            visible = Mathf.Clamp01(v);
            if (stars == null) return;
            for (int i = 0; i < stars.Length; i++)
            {
                float tw = 0.7f + 0.3f * Mathf.Sin(Time.time * 2f + i * 1.7f);
                Mat.Tint(stars[i], new Color(0.9f, 0.92f, 1f) * visible, new Color(0.8f, 0.85f, 1f) * (2f * visible * tw));
            }
        }

        void Update()
        {
            transform.Rotate(0, degreesPerSecond * Time.deltaTime, 0, Space.Self);
            if (Time.frameCount % 6 == 0) SetVisible(visible);
        }
    }
}
