using System.Collections.Generic;
using TMPro;
using UnityEngine;

namespace NightmareToDream
{
    /// <summary>
    /// The floating message card that follows the player's view. One card, one message at a time,
    /// each kind with its own look, so you can tell at a glance who is talking and why:
    ///   Story     a line of narration, in italics, no label
    ///   Pip       Pip speaking: gold PIP label
    ///   Hint      a hint you asked for: blue HINT label with its number
    ///   Practice  a practice step in the tower: green label with the step
    ///   Goal      a new goal on the board: violet label
    /// Status lines (counters, "Well done!") are a small pill that briefly sits on top.
    /// The card is drawn over everything (it ignores depth), so trees, bushes or walls never hide it,
    /// and after the nightmare's tunnel vision, so that never darkens it.
    ///
    /// The look is a little piece of magic: a midnight-violet card with a soft glow around its edge in
    /// the colour of the kind of message, a thin double border, four twinkling stars at the corners and
    /// the label in carved storybook capitals. It fades in and grows a touch when a message appears, and
    /// floats gently while it is read.
    ///
    /// X goes on to the next thing on every pop-up: the next message, past a status pill, past a practice
    /// step (TowerFlow skips that step), and past a rune medallion (Badges sends it to the wrist). A small
    /// footer on the tower's cards says so, along with SkipHint when the tutorial can be skipped.
    /// </summary>
    public class PromptUI : MonoBehaviour
    {
        public enum Kind { Story, Pip, Hint, Practice, Goal }

        public static PromptUI Instance { get; private set; }

        public float distance = 1.4f;
        public float heightOffset = -0.14f;
        [Tooltip("Card width in metres.")]
        public float width = 0.78f;

        struct Msg { public Kind kind; public string label, text; public float seconds; public System.Action onShow; }
        readonly Queue<Msg> queue = new Queue<Msg>();
        Transform panel;
        TextMeshPro body, label, footer;
        MeshFilter card;
        Material cardMat, starMat;
        Transform[] stars;
        float remaining, gap, statusRemaining, appear = 1f, cardW, cardH;
        bool showing, snap, hiddenForBadge;
        Msg current;

        const float Pad = 0.035f, LabelGap = 0.012f;

        /// <summary>True while a message is up or waiting to be shown (status lines don't count).</summary>
        /// <summary>An extra line for the footer (the tower sets "hold Menu to skip the tutorial"); null for none.</summary>
        public static string SkipHint;
        /// <summary>Shows "X next" on the cards. On only in the tower: in the dream, cards are story only (X still works).</summary>
        public static bool ShowControls;

        static bool skipPractice;
        /// <summary>True once after X was pressed on a practice step (TowerFlow then moves on to the next step).</summary>
        public static bool ConsumeSkip() { bool s = skipPractice; skipPractice = false; return s; }


        public static bool Busy => Instance != null && (Instance.showing || Instance.queue.Count > 0 || Instance.gap > 0f);

        void Awake()
        {
            Instance = this;
            panel = new GameObject("Message Card").transform;
            panel.SetParent(transform, false);

            var cardGo = new GameObject("Card");
            cardGo.transform.SetParent(panel, false);
            card = cardGo.AddComponent<MeshFilter>();
            cardMat = new Material(Mat.Get(Mat.UICard)) { renderQueue = 4995 };   // drawn over everything, after the tunnel vision (4990)
            var cr = cardGo.AddComponent<MeshRenderer>();
            cr.sharedMaterial = cardMat;
            cr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;

            // Four little stars at the corners.
            starMat = new Material(Mat.Get(Mat.UICard)) { renderQueue = 4996 };
            stars = new Transform[4];
            for (int i = 0; i < 4; i++)
            {
                var st = new GameObject("Star");
                st.transform.SetParent(panel, false);
                st.AddComponent<MeshFilter>().sharedMesh = TextStyle.Star;
                var sr = st.AddComponent<MeshRenderer>();
                sr.sharedMaterial = starMat;
                sr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                stars[i] = st.transform;
            }

            label = TextStyle.Create("Label", panel, Vector3.zero, 0.03f, width - 2f * Pad, TextAlignmentOptions.Top, TextStyle.Gold, TextStyle.TitleFont, 4997, true);
            label.characterSpacing = 6f;
            body = TextStyle.Create("Text", panel, Vector3.zero, 0.042f, width - 2f * Pad, TextAlignmentOptions.Top, TextStyle.Ink, TextStyle.BodyFont, 4997, true);
            footer = TextStyle.Create("Footer", panel, Vector3.zero, 0.024f, width - 2f * Pad, TextAlignmentOptions.Right, TextStyle.Muted, TextStyle.BodyFont, 4997, true);

            panel.gameObject.SetActive(false);
        }

        /// <summary>A line of narration (the story speaking). Kept for older calls.</summary>
        public static void Show(string text, float seconds = 5f, bool interrupt = false, System.Action onShow = null)
            => Show(Kind.Story, null, text, seconds, interrupt, onShow);

        /// <summary>
        /// Queue a message of a kind, with an optional label (PIP, HINT 1 OF 3...). It stays up at least as
        /// long as it takes to read (Pacing.ReadingSeconds); interrupt = clear the queue and show it now.
        /// onShow runs when it actually appears.
        /// </summary>
        public static void Show(Kind kind, string label, string text, float seconds = 5f, bool interrupt = false, System.Action onShow = null)
        {
            if (Instance == null) { Debug.Log($"[Prompt] {label} {text}"); onShow?.Invoke(); return; }
            var m = new Msg { kind = kind, label = label, text = text, seconds = Mathf.Max(seconds, Pacing.ReadingSeconds(text)), onShow = onShow };
            if (interrupt) { Instance.queue.Clear(); Instance.remaining = 0f; Instance.showing = false; Instance.gap = 0f; }
            Instance.queue.Enqueue(m);
        }

        /// <summary>
        /// A short status line (a counter, a progress bar, "Well done!"). It shows at once on top of the
        /// current message, which pauses underneath and carries on afterwards, so nothing gets lost.
        /// </summary>
        public static void Status(string text, float seconds = 1.5f)
        {
            if (Instance == null) { Debug.Log("[Status] " + text); return; }
            Instance.statusRemaining = seconds;
            Instance.Display(new Msg { kind = Kind.Story, label = null, text = text }, true);
        }

        /// <summary>Removes every message, including the one showing.</summary>
        public static void Clear()
        {
            if (Instance == null) return;
            Instance.queue.Clear();
            Instance.showing = false;
            Instance.remaining = 0f;
            Instance.gap = 0f;
        }

        static Color AccentOf(Kind k)
        {
            switch (k)
            {
                case Kind.Pip: return TextStyle.Gold;
                case Kind.Hint: return TextStyle.HintBlue;
                case Kind.Practice: return TextStyle.PracticeGreen;
                case Kind.Goal: return TextStyle.GoalViolet;
                default: return TextStyle.Muted;
            }
        }

        void Display(Msg m, bool status = false)
        {
            if (!panel.gameObject.activeSelf) snap = true;
            if (!status) appear = 0f;   // a new message: fade in and grow a touch
            bool hasLabel = !status && !string.IsNullOrEmpty(m.label);
            Color tint = AccentOf(m.kind);
            float inner = width - 2f * Pad;

            label.gameObject.SetActive(hasLabel);
            if (hasLabel) { label.text = m.label; label.color = tint; }
            body.text = m.kind == Kind.Story && !status ? "<i>" + m.text + "</i>" : m.text;
            body.color = m.kind == Kind.Story && !status ? new Color(0.88f, 0.86f, 0.96f) : TextStyle.Ink;
            body.fontSize = (status ? 0.036f : 0.042f) * 10f;
            body.alignment = TextAlignmentOptions.Top;

            // The footer: X for next (not on practice steps), and the skip hint while there is one.
            string foot = null;
            if (!status)
            {
                string next = !ShowControls ? null : m.kind == Kind.Practice ? "<b>X</b> skip this step" : "<b>X</b> next";
                foot = next != null && SkipHint != null ? next + "   ·   " + SkipHint : next ?? SkipHint;
            }
            footer.gameObject.SetActive(foot != null);
            float footH = 0f;
            if (foot != null)
            {
                footer.text = foot;
                footer.ForceMeshUpdate();
                footH = footer.GetPreferredValues(foot, width - 2f * Pad, 1f).y;
            }

            // Measure, then lay out from the top: label, gap, text.
            float labelH = 0f;
            if (hasLabel) { label.ForceMeshUpdate(); labelH = label.GetPreferredValues(label.text, inner, 1f).y; }
            body.ForceMeshUpdate();
            Vector2 bodySize = body.GetPreferredValues(body.text, inner, 1f);
            float bodyH = bodySize.y;
            float contentH = labelH + (hasLabel ? LabelGap : 0f) + bodyH + (foot != null ? LabelGap + footH : 0f);
            cardW = status ? Mathf.Min(width, bodySize.x + 2f * Pad + 0.02f) : width;
            cardH = contentH + 2f * Pad;

            float top = cardH / 2f - Pad;
            label.rectTransform.sizeDelta = new Vector2(inner, Mathf.Max(0.01f, labelH));
            label.transform.localPosition = new Vector3(0f, top - labelH / 2f, -0.002f);
            body.rectTransform.sizeDelta = new Vector2(status ? cardW - 2f * Pad : inner, Mathf.Max(0.01f, bodyH));
            body.transform.localPosition = new Vector3(0f, top - labelH - (hasLabel ? LabelGap : 0f) - bodyH / 2f, -0.002f);
            if (foot != null)
            {
                footer.rectTransform.sizeDelta = new Vector2(inner, Mathf.Max(0.01f, footH));
                footer.transform.localPosition = new Vector3(0f, -cardH / 2f + Pad + footH / 2f, -0.002f);
            }

            // Story lines and status pills are quieter: a silver-lilac glow, no corner stars.
            card.sharedMesh = TextStyle.MagicCard(cardW, cardH, status ? new Color(0.75f, 0.72f, 0.95f) : tint);
            bool showStars = !status && m.kind != Kind.Story;
            starMat.color = Color.Lerp(tint, Color.white, 0.3f);
            float sx = cardW / 2f - 0.011f, sy = cardH / 2f - 0.011f;
            Vector3[] corners = { new Vector3(-sx, sy, -0.003f), new Vector3(sx, sy, -0.003f), new Vector3(-sx, -sy, -0.003f), new Vector3(sx, -sy, -0.003f) };
            for (int i = 0; i < 4; i++) { stars[i].gameObject.SetActive(showStars); stars[i].localPosition = corners[i]; }
        }

        /// <summary>The card's little life: it fades in and grows, floats, and its stars twinkle.</summary>
        void Animate()
        {
            appear = Mathf.MoveTowards(appear, 1f, Time.deltaTime / 0.28f);
            float e = Mathf.SmoothStep(0f, 1f, appear);
            panel.localScale = Vector3.one * Mathf.Lerp(0.94f, 1f, e);
            cardMat.color = new Color(1f, 1f, 1f, e);
            body.alpha = e;
            label.alpha = e;
            footer.alpha = e * 0.85f;
            float t = Time.time;
            for (int i = 0; i < 4; i++)
            {
                float tw = 0.5f + 0.5f * Mathf.Sin(t * 2.3f + i * 1.7f);
                stars[i].localScale = Vector3.one * (0.018f + 0.01f * tw) * e;
                stars[i].localRotation = Quaternion.Euler(0, 0, t * 25f + i * 45f);
            }
        }

        void Update()
        {
            var rig = PlayerRig.Instance;
            bool next = rig != null && rig.NextPressedThisFrame;
            if (next) Pacing.LastNext = Time.time;   // every story wait listens for it (Pacing)

            // A badge medallion is in front of the player: step aside and wait (the message keeps its time).
            if (Badges.OnScreen)
            {
                hiddenForBadge = true;
                panel.gameObject.SetActive(false);
                return;
            }
            if (hiddenForBadge)
            {
                hiddenForBadge = false;
                snap = true;
                if (showing && statusRemaining <= 0f) Display(current);
            }

            // A status line sits on top; the message underneath waits for it. X dismisses it.
            if (statusRemaining > 0f)
            {
                if (next) statusRemaining = 0f;
                statusRemaining -= Time.deltaTime;
                if (statusRemaining <= 0f && showing) Display(current);
                panel.gameObject.SetActive(true);
                Animate();
                return;
            }

            if (showing)
            {
                // X: on to the next, at any moment. On a practice step it skips the step.
                if (next)
                {
                    if (current.kind == Kind.Practice) skipPractice = true;
                    remaining = 0f;
                }
                remaining -= Time.deltaTime;
                if (remaining <= 0f) { showing = false; gap = Pacing.GapBetweenMessages; }
            }
            else if (gap > 0f) gap = Pacing.NextRecently ? 0f : gap - Time.deltaTime;   // after X, no gap

            if (!showing && gap <= 0f && queue.Count > 0)
            {
                current = queue.Dequeue();
                Display(current);
                remaining = current.seconds;
                showing = true;
                Debug.Log($"[Prompt] {current.label} {current.text}");
                current.onShow?.Invoke();
            }
            panel.gameObject.SetActive(showing);
            if (showing) Animate();
        }

        void LateUpdate()
        {
            var rig = PlayerRig.Instance;
            if (rig == null || !panel.gameObject.activeSelf) return;
            Vector3 fwd = rig.Head.forward; fwd.y = 0;
            if (fwd.sqrMagnitude < 0.01f) fwd = rig.Head.up;
            fwd.Normalize();
            // A gentle float, a few millimetres up and down.
            Vector3 target = rig.Head.position + fwd * distance + Vector3.up * (heightOffset + Mathf.Sin(Time.time * 1.3f) * 0.004f);
            float k = 1f - Mathf.Exp(-Time.deltaTime * 4f);
            panel.position = Vector3.Lerp(panel.position, target, snap ? 1f : k);
            snap = false;
            panel.rotation = Quaternion.LookRotation(panel.position - rig.Head.position, Vector3.up);
        }
    }
}
