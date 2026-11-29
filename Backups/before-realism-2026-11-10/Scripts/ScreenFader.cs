using System.Collections;
using UnityEngine;

namespace NightmareToDream
{
    /// <summary>Fades the player's view to and from a colour (black for sleep, white for waking up).</summary>
    public class ScreenFader : MonoBehaviour
    {
        public static ScreenFader Instance { get; private set; }

        public Color startColor = Color.black;
        public float startAlpha = 1f;

        Renderer quad;
        Material mat;
        Color color;
        float alpha;

        void Awake()
        {
            Instance = this;
            color = startColor;
            alpha = startAlpha;
        }

        void Start()
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Quad);
            go.name = "Screen Fader";
            Destroy(go.GetComponent<Collider>());
            quad = go.GetComponent<Renderer>();
            mat = Mat.New(Mat.Transparent, color);
            mat.renderQueue = 5000;
            quad.sharedMaterial = mat;
            var head = PlayerRig.Instance != null ? PlayerRig.Instance.Head : Camera.main.transform;
            go.transform.SetParent(head, false);
            go.transform.localPosition = new Vector3(0, 0, 0.11f);
            go.transform.localScale = new Vector3(1f, 1f, 1f);
            Apply();
        }

        void Apply()
        {
            if (mat == null) return;
            mat.color = new Color(color.r, color.g, color.b, alpha);
            quad.enabled = alpha > 0.001f;
        }

        public Coroutine FadeTo(float targetAlpha, float seconds, Color? newColor = null)
        {
            if (newColor.HasValue) color = newColor.Value;
            return StartCoroutine(Fade(targetAlpha, seconds));
        }

        IEnumerator Fade(float target, float seconds)
        {
            float from = alpha;
            for (float t = 0; t < seconds; t += Time.deltaTime)
            {
                alpha = Mathf.Lerp(from, target, t / seconds);
                Apply();
                yield return null;
            }
            alpha = target;
            Apply();
        }
    }
}
