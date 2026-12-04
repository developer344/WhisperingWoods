using UnityEngine;

namespace NightmareToDream
{
    /// <summary>A floating candle that bobs gently and flickers. Extinguish() blows it out.</summary>
    public class Candle : MonoBehaviour
    {
        public Renderer flame;
        public Light flameLight;
        float seed, baseY, baseIntensity;
        bool lit = true;

        void Start()
        {
            seed = Random.value * 10f;
            baseY = transform.localPosition.y;
            baseIntensity = flameLight != null ? flameLight.intensity : 0f;
        }

        public void Extinguish(bool withSmoke)
        {
            if (!lit) return;
            lit = false;
            if (flame != null) flame.enabled = false;
            if (flameLight != null) flameLight.enabled = false;
            if (withSmoke && flame != null)
            {
                Fx.Burst(flame.transform.position, new Color(0.5f, 0.5f, 0.55f), 10, 0.15f, 0.02f, 1.2f);
                var candleFile = ProceduralAudio.File("Candle");   // Xime's candle sound, if present
                Fx.PlayAt(candleFile != null ? candleFile : ProceduralAudio.Pop, flame.transform.position, candleFile != null ? 0.45f : 0.25f, 1f, candleFile != null ? 1f : 0.5f);
            }
        }

        void Update()
        {
            var p = transform.localPosition;
            p.y = baseY + Mathf.Sin(Time.time * 0.8f + seed) * 0.04f;
            transform.localPosition = p;
            if (!lit) return;
            float f = 0.85f + 0.15f * Mathf.PerlinNoise(Time.time * 8f, seed);
            if (flameLight != null) flameLight.intensity = baseIntensity * f;
            if (flame != null)
            {
                flame.transform.localScale = new Vector3(0.018f, 0.04f * f, 0.018f);
                Mat.Tint(flame, new Color(1f, 0.8f, 0.4f), new Color(1f, 0.65f, 0.25f) * (2f * f));
            }
        }
    }
}
