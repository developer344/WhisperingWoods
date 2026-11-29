using System.Collections.Generic;
using TMPro;
using UnityEngine;

namespace NightmareToDream
{
    /// <summary>
    /// One look for every piece of text in the game (prompts, signs, badges, labels):
    ///   body    Andika, warm cream, sentence case
    ///   titles  Cinzel, carved storybook capitals, gold
    ///   accents one colour per kind of message: Pip gold, hint blue, practice green, goal violet
    /// Text is TextMesh Pro (signed distance field), which stays sharp at any distance in a headset.
    /// </summary>
    public static class TextStyle
    {
        public static readonly Color Ink = new Color(1f, 0.95f, 0.86f);
        public static readonly Color Muted = new Color(0.8f, 0.8f, 0.88f);
        public static readonly Color Gold = new Color(1f, 0.8f, 0.42f);
        public static readonly Color HintBlue = new Color(0.55f, 0.82f, 1f);
        public static readonly Color PracticeGreen = new Color(0.55f, 0.95f, 0.6f);
        public static readonly Color GoalViolet = new Color(0.82f, 0.66f, 1f);
        public static readonly Color Panel = new Color(0.05f, 0.04f, 0.09f, 0.9f);
        public static readonly Color SignInk = new Color(1f, 0.93f, 0.78f);

        public const string BodyFont = "Andika SDF", BoldFont = "Andika Bold SDF", TitleFont = "Cinzel SDF";

        static readonly Dictionary<string, TMP_FontAsset> fonts = new Dictionary<string, TMP_FontAsset>();

        static readonly Dictionary<string, bool> found = new Dictionary<string, bool>();

        public static TMP_FontAsset Font(string name)
        {
            if (fonts.TryGetValue(name, out var f) && f != null) return f;
            f = Resources.Load<TMP_FontAsset>("Fonts & Materials/" + name);
            found[name] = f != null;
            if (f == null) f = TMP_Settings.defaultFontAsset;
            fonts[name] = f;
            return f;
        }

        /// <summary>True when the game's own font asset exists (made by Whispering Woods > Rebuild fonts).</summary>
        public static bool Has(string name)
        {
            Font(name);
            return found.TryGetValue(name, out bool ok) && ok;
        }

        /// <summary>
        /// Text in another of the game's fonts. A &lt;font&gt; tag for a font that doesn't exist would be
        /// printed as it is, so without the font this is just the text.
        /// </summary>
        public static string InFont(string text, string font) => Has(font) ? $"<font=\"{font}\">{text}</font>" : text;

        /// <summary>Rich text for a title in the carved storybook font (bold, if the font is missing).</summary>
        public static string Title(string text, float sizePercent = 125f) =>
            Has(TitleFont) ? $"<font=\"{TitleFont}\"><size={sizePercent:0}%>{text}</size></font>" : $"<size={sizePercent:0}%><b>{text}</b></size>";

        /// <summary>A coloured word or phrase.</summary>
        public static string Tint(string text, Color c) => $"<color=#{ColorUtility.ToHtmlStringRGB(c)}>{text}</color>";

        /// <summary>
        /// A world-space text. lineHeight is the height of a line in metres, width the wrapping width in
        /// metres (0 = no wrapping). The text faces local -Z (like the signs), readable from the front.
        /// </summary>
        public static TextMeshPro Create(string name, Transform parent, Vector3 localPos, float lineHeight, float width,
            TextAlignmentOptions align, Color color, string font = BodyFont, int renderQueue = -1, bool onTop = false)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            var tmp = go.AddComponent<TextMeshPro>();
            tmp.font = Font(font);
            tmp.fontSize = lineHeight * 10f;   // TextMeshPro: 1 point = 0.1 m of line height
            tmp.color = color;
            tmp.alignment = align;
            tmp.richText = true;
            tmp.textWrappingMode = width > 0f ? TextWrappingModes.Normal : TextWrappingModes.NoWrap;
            tmp.rectTransform.sizeDelta = new Vector2(width > 0f ? width : 4f, 2f);
            tmp.lineSpacing = 6f;
            if (renderQueue > 0 || onTop)
            {
                var m = new Material(tmp.fontSharedMaterial);
                // On top: the overlay version of the text shader ignores depth, so nothing in the world hides it.
                if (onTop)
                {
                    var overlay = Mat.Get(Mat.TextOnTop);
                    if (overlay != null && overlay.shader != null && overlay.shader.name.Contains("Overlay")) m.shader = overlay.shader;
                }
                if (renderQueue > 0) m.renderQueue = renderQueue;
                tmp.fontSharedMaterial = m;
            }
            return tmp;
        }

        // ------------------------------------------------------------------ the magical card

        /// <summary>Card colours: a midnight-violet gradient, deeper at the bottom.</summary>
        public static readonly Color CardTop = new Color(0.16f, 0.11f, 0.28f, 0.94f), CardBottom = new Color(0.05f, 0.04f, 0.13f, 0.94f);

        static readonly Dictionary<string, Mesh> cards = new Dictionary<string, Mesh>();

        /// <summary>
        /// The message card as one mesh, faces -Z: a soft glow around the edge in the accent colour, the
        /// gradient fill, a thin bright border and a faint second line just inside it (like an illuminated
        /// page). Everything is in the vertex colours, so the card is a single cheap draw.
        /// </summary>
        public static Mesh MagicCard(float w, float h, Color accent)
        {
            w = Mathf.Round(w * 100f) / 100f; h = Mathf.Round(h * 100f) / 100f;
            string key = $"{w:F2}x{h:F2}#{ColorUtility.ToHtmlStringRGB(accent)}";
            if (cards.TryGetValue(key, out var mesh) && mesh != null) return mesh;
            const float r = 0.032f, glow = 0.03f, line = 0.0035f, inset = 0.011f;
            var v = new List<Vector3>();
            var c = new List<Color>();
            var t = new List<int>();
            Color clear = new Color(accent.r, accent.g, accent.b, 0f);

            List<Vector3> Outline(float ww, float hh, float rr)
            {
                var o = new List<Vector3>();
                rr = Mathf.Clamp(rr, 0.002f, Mathf.Min(ww, hh) * 0.5f);
                Vector2[] cs = { new Vector2(ww / 2 - rr, hh / 2 - rr), new Vector2(-ww / 2 + rr, hh / 2 - rr), new Vector2(-ww / 2 + rr, -hh / 2 + rr), new Vector2(ww / 2 - rr, -hh / 2 + rr) };
                for (int k = 0; k < 4; k++)
                    for (int i = 0; i <= 6; i++)
                    {
                        float a = (k * 90f + i * 15f) * Mathf.Deg2Rad;
                        o.Add(new Vector3(cs[k].x + Mathf.Cos(a) * rr, cs[k].y + Mathf.Sin(a) * rr, 0f));
                    }
                return o;
            }
            void Ring(List<Vector3> inner, Color ci, List<Vector3> outer, Color co, float z)
            {
                int b = v.Count, n = inner.Count;
                foreach (var p in inner) { v.Add(p + Vector3.forward * z); c.Add(ci); }
                foreach (var p in outer) { v.Add(p + Vector3.forward * z); c.Add(co); }
                for (int i = 0; i < n; i++)
                {
                    int j = (i + 1) % n;
                    t.Add(b + i); t.Add(b + n + j); t.Add(b + n + i);
                    t.Add(b + i); t.Add(b + j); t.Add(b + n + j);
                }
            }
            Color Grad(float y) => Color.Lerp(CardBottom, CardTop, Mathf.InverseLerp(-h / 2, h / 2, y));

            var edge = Outline(w, h, r);
            // 1. The glow, fading out from the edge.
            Ring(edge, new Color(accent.r, accent.g, accent.b, 0.32f), Outline(w + 2 * glow, h + 2 * glow, r + glow), clear, 0f);
            // 2. The fill (a fan from the centre), with the gradient.
            int centre = v.Count;
            v.Add(Vector3.zero); c.Add(Grad(0f));
            foreach (var p in edge) { v.Add(p); c.Add(Grad(p.y)); }
            for (int i = 0; i < edge.Count; i++) { t.Add(centre); t.Add(centre + 1 + (i + 1) % edge.Count); t.Add(centre + 1 + i); }
            // 3. The border, and a faint second line inside it.
            Color bright = Color.Lerp(accent, Color.white, 0.25f); bright.a = 0.95f;
            Ring(Outline(w - 2 * line, h - 2 * line, r - line), bright, edge, bright, 0f);
            Color faint = new Color(accent.r, accent.g, accent.b, 0.28f);
            Ring(Outline(w - 2 * (inset + line * 0.6f), h - 2 * (inset + line * 0.6f), r - inset - line * 0.6f), faint, Outline(w - 2 * inset, h - 2 * inset, r - inset), faint, 0f);

            mesh = new Mesh { name = "Magic Card" };
            mesh.SetVertices(v);
            mesh.SetColors(c);
            mesh.SetTriangles(t, 0);
            mesh.RecalculateBounds();
            cards[key] = mesh;
            return mesh;
        }

        static Mesh star;

        /// <summary>A little four-pointed star (unit size, faces -Z, white: tint it with the material).</summary>
        public static Mesh Star
        {
            get
            {
                if (star != null) return star;
                var v = new List<Vector3> { Vector3.zero };
                for (int i = 0; i < 8; i++)
                {
                    float a = i * Mathf.PI / 4f, rr = i % 2 == 0 ? 0.5f : 0.13f;
                    v.Add(new Vector3(Mathf.Cos(a) * rr, Mathf.Sin(a) * rr, 0f));
                }
                var t = new List<int>();
                for (int i = 0; i < 8; i++) { t.Add(0); t.Add(1 + (i + 1) % 8); t.Add(1 + i); }
                var cols = new Color[v.Count];
                for (int i = 0; i < cols.Length; i++) cols[i] = i == 0 ? Color.white : new Color(1f, 1f, 1f, 0.85f);
                star = new Mesh { name = "Card Star" };
                star.SetVertices(v);
                star.colors = cols;
                star.SetTriangles(t, 0);
                star.RecalculateBounds();
                return star;
            }
        }

        // ------------------------------------------------------------------ panels

        static readonly Dictionary<long, Mesh> panels = new Dictionary<long, Mesh>();

        /// <summary>A flat rounded rectangle, w x h metres, centred, facing -Z. Cached by size (to the cm).</summary>
        public static Mesh RoundedRect(float w, float h, float radius)
        {
            int wc = Mathf.RoundToInt(w * 100f), hc = Mathf.RoundToInt(h * 100f), rc = Mathf.RoundToInt(radius * 1000f);
            long key = ((long)wc << 32) | ((long)hc << 16) | (long)rc;
            if (panels.TryGetValue(key, out var mesh) && mesh != null) return mesh;
            w = wc / 100f; h = hc / 100f;
            float r = Mathf.Min(radius, Mathf.Min(w, h) * 0.5f);
            var verts = new List<Vector3> { Vector3.zero };
            const int seg = 6;
            Vector2[] centres = { new Vector2(w / 2 - r, h / 2 - r), new Vector2(-w / 2 + r, h / 2 - r), new Vector2(-w / 2 + r, -h / 2 + r), new Vector2(w / 2 - r, -h / 2 + r) };
            for (int c = 0; c < 4; c++)
                for (int i = 0; i <= seg; i++)
                {
                    float a = (c * 90f + i * 90f / seg) * Mathf.Deg2Rad;
                    verts.Add(new Vector3(centres[c].x + Mathf.Cos(a) * r, centres[c].y + Mathf.Sin(a) * r, 0f));
                }
            var tris = new List<int>();
            int n = verts.Count - 1;
            for (int i = 0; i < n; i++) { tris.Add(0); tris.Add(1 + (i + 1) % n); tris.Add(1 + i); }
            mesh = new Mesh { name = "Rounded Panel" };
            mesh.SetVertices(verts);
            mesh.SetTriangles(tris, 0);
            var normals = new Vector3[verts.Count];
            for (int i = 0; i < normals.Length; i++) normals[i] = Vector3.back;
            mesh.normals = normals;
            mesh.RecalculateBounds();
            panels[key] = mesh;
            return mesh;
        }
    }
}
