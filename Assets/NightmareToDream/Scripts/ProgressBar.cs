using TMPro;
using UnityEngine;

namespace NightmareToDream
{
    /// <summary>
    /// A small glowing progress bar that floats low in your view, with a label above it ("Dancing").
    /// Call ProgressBar.Set every frame while a task is filling; it fades away on its own a moment after
    /// the calls stop. The fill shines and pulses while it is growing and dims while it waits, so you can
    /// see at a glance whether what you're doing counts. Drawn in front of the world (NTD/GlowOnTop, the
    /// label as text on top), so trees, the unicorn or your own hands never hide it.
    /// </summary>
    public class ProgressBar : MonoBehaviour
    {
        static ProgressBar instance;

        const float Width = 0.34f, Height = 0.024f, Distance = 1.1f, Below = 0.36f;
        static readonly Color Track = new Color(0.12f, 0.08f, 0.24f), Gold = new Color(1f, 0.82f, 0.35f);

        Transform panel, fill;
        Renderer trackR, fillR;
        TextMeshPro label;
        float shown, value, target, lastSet = -99f, glow;
        bool active, snap = true;

        /// <summary>Shows the bar this frame. fraction 0..1; growing = the task is counting right now.</summary>
        public static void Set(string text, float fraction, bool growing)
        {
            if (instance == null) instance = new GameObject("Progress Bar").AddComponent<ProgressBar>();
            if (instance.label.text != text) instance.label.text = text;
            instance.target = Mathf.Clamp01(fraction);
            instance.active = growing;
            instance.lastSet = Time.time;
        }

        /// <summary>Hides it at once (the task is done or abandoned).</summary>
        public static void Hide() { if (instance != null) instance.lastSet = -99f; }

        void Awake()
        {
            panel = new GameObject("Panel").transform;
            panel.SetParent(transform, false);
            var mat = Mat.Get(Mat.GlowOnTop);
            if (mat == null || mat.shader == null || mat.shader.name != "NTD/GlowOnTop") mat = Mat.Get(Mat.Glow);

            trackR = Bar("Track", new Vector3(Width + 0.012f, Height + 0.012f, 0.004f), mat);
            trackR.transform.localPosition = new Vector3(0f, 0f, 0.004f);
            Mat.Tint(trackR, Track, Track * 0.6f);
            fillR = Bar("Fill", new Vector3(1f, Height, 0.008f), mat);
            fill = fillR.transform;
            Mat.Tint(fillR, Gold, Gold);

            label = TextStyle.Create("Label", panel, new Vector3(0f, Height * 0.5f + 0.03f, 0f), 0.026f, Width + 0.1f,
                TextAlignmentOptions.Bottom, TextStyle.Gold, TextStyle.TitleFont, 4997, true);
            label.characterSpacing = 4f;
            panel.gameObject.SetActive(false);
        }

        Renderer Bar(string name, Vector3 size, Material mat)
        {
            var go = new GameObject(name);
            go.transform.SetParent(panel, false);
            go.transform.localScale = size;
            go.AddComponent<MeshFilter>().sharedMesh = MeshFactory.RoundedBox(Vector3.one, 0.3f, 2).ToMesh("Progress " + name);
            var r = go.AddComponent<MeshRenderer>();
            r.sharedMaterial = mat;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            return r;
        }

        void LateUpdate()
        {
            var rig = PlayerRig.Instance;
            bool want = Time.time - lastSet < 0.4f && rig != null;
            shown = Mathf.MoveTowards(shown, want ? 1f : 0f, Time.deltaTime * (want ? 4f : 2f));
            if (shown <= 0f)
            {
                if (panel.gameObject.activeSelf) panel.gameObject.SetActive(false);
                snap = true;
                return;
            }
            if (!panel.gameObject.activeSelf) panel.gameObject.SetActive(true);

            // Low in view, following the head gently (dancing moves the head a lot).
            var head = rig.Head;
            Vector3 fwd = head.forward;
            Vector3 goal = head.position + fwd * Distance - head.up * Below;
            panel.position = snap ? goal : Vector3.Lerp(panel.position, goal, Time.deltaTime * 4f);
            Vector3 look = panel.position - head.position;
            if (look.sqrMagnitude > 0.0001f) panel.rotation = Quaternion.LookRotation(look, head.up);
            snap = false;
            panel.localScale = Vector3.one * Mathf.SmoothStep(0.85f, 1f, shown);

            // The fill grows smoothly towards the value, left to right.
            value = Mathf.MoveTowards(value, target, Time.deltaTime * 0.8f);
            if (target < value - 0.2f) value = target;   // a new task: start from its own value
            float w = Mathf.Max(0.0001f, Width * value);
            fill.localScale = new Vector3(w, Height, 0.008f);
            fill.localPosition = new Vector3(-Width * 0.5f + w * 0.5f, 0f, 0f);
            fillR.enabled = value > 0.005f;

            glow = Mathf.MoveTowards(glow, active ? 1f : 0f, Time.deltaTime * 3f);
            float pulse = 0.5f + 0.5f * Mathf.Sin(Time.time * 6f);
            Color c = Color.Lerp(Gold * 0.55f, Gold, glow);
            Mat.Tint(fillR, c, c * (0.6f + glow * (0.6f + 0.5f * pulse)) * shown);
            Mat.Tint(trackR, Track, Track * 0.6f * shown);
            label.alpha = shown * Mathf.Lerp(0.6f, 1f, glow);
        }
    }
}
