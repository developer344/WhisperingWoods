using System.Collections.Generic;
using System.Text;
using UnityEngine;

namespace NightmareToDream
{
    /// <summary>Floating text panel that follows the player's view. Call PromptUI.Show("...").</summary>
    public class PromptUI : MonoBehaviour
    {
        public static PromptUI Instance { get; private set; }

        public float distance = 1.4f;
        public float heightOffset = -0.12f;
        public int charsPerLine = 32;

        struct Msg { public string text; public float seconds; }
        readonly Queue<Msg> queue = new Queue<Msg>();
        Transform panel;
        TextMesh label;
        Transform background;
        float remaining;
        bool showing, snap;

        void Awake()
        {
            Instance = this;
            panel = new GameObject("Prompt Panel").transform;
            panel.SetParent(transform, false);

            var bg = GameObject.CreatePrimitive(PrimitiveType.Quad);
            Destroy(bg.GetComponent<Collider>());
            bg.name = "Background";
            background = bg.transform;
            background.SetParent(panel, false);
            var bgMat = Mat.New(Mat.Transparent, new Color(0.02f, 0.02f, 0.05f, 0.72f));
            bgMat.renderQueue = 3990;
            bg.GetComponent<Renderer>().sharedMaterial = bgMat;

            var textGo = new GameObject("Text");
            textGo.transform.SetParent(panel, false);
            textGo.transform.localPosition = new Vector3(0, 0, -0.002f);
            label = textGo.AddComponent<TextMesh>();
            var font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            label.font = font;
            label.fontSize = 64;
            label.characterSize = 0.0095f;
            label.anchor = TextAnchor.MiddleCenter;
            label.alignment = TextAlignment.Center;
            label.color = Color.white;
            var textMat = new Material(font.material) { renderQueue = 3991 };
            textGo.GetComponent<MeshRenderer>().sharedMaterial = textMat;

            panel.gameObject.SetActive(false);
        }

        public static void Show(string text, float seconds = 5f, bool interrupt = false)
        {
            if (Instance == null) { Debug.Log("[Prompt] " + text); return; }
            Instance.Enqueue(text, seconds, interrupt);
        }

        void Enqueue(string text, float seconds, bool interrupt)
        {
            if (interrupt) { queue.Clear(); remaining = 0f; showing = false; }
            queue.Enqueue(new Msg { text = text, seconds = seconds });
        }

        void Update()
        {
            if (showing)
            {
                remaining -= Time.deltaTime;
                if (remaining <= 0f) showing = false;
            }
            if (!showing && queue.Count > 0)
            {
                if (!panel.gameObject.activeSelf) snap = true;
                var m = queue.Dequeue();
                label.text = Wrap(m.text);
                int lines = label.text.Split('\n').Length;
                background.localScale = new Vector3(1.1f, 0.08f + 0.072f * lines, 1f);
                remaining = m.seconds;
                showing = true;
                Debug.Log("[Prompt] " + m.text);
            }
            panel.gameObject.SetActive(showing);
        }

        void LateUpdate()
        {
            var rig = PlayerRig.Instance;
            if (rig == null || !showing) return;
            Vector3 fwd = rig.Head.forward; fwd.y = 0;
            if (fwd.sqrMagnitude < 0.01f) fwd = rig.Head.up;
            fwd.Normalize();
            Vector3 target = rig.Head.position + fwd * distance + Vector3.up * heightOffset;
            float k = 1f - Mathf.Exp(-Time.deltaTime * 4f);
            panel.position = Vector3.Lerp(panel.position, target, snap ? 1f : k);
            snap = false;
            panel.rotation = Quaternion.LookRotation(panel.position - rig.Head.position, Vector3.up);
        }

        string Wrap(string text)
        {
            var sb = new StringBuilder();
            foreach (var paragraph in text.Split('\n'))
            {
                int len = 0;
                foreach (var word in paragraph.Split(' '))
                {
                    if (len > 0 && len + word.Length + 1 > charsPerLine) { sb.Append('\n'); len = 0; }
                    else if (len > 0) { sb.Append(' '); len++; }
                    sb.Append(word);
                    len += word.Length;
                }
                sb.Append('\n');
            }
            return sb.ToString().TrimEnd('\n');
        }
    }
}
