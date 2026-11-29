using System.IO;
using UnityEditor;
using UnityEditor.Build;
using UnityEngine;

namespace NightmareToDream.EditorTools
{
    /// <summary>
    /// The app's name, company and icon (Player Settings). The icon is drawn here: Pip the owl sitting on a
    /// crescent moon, over a sky that turns from nightmare night (top left) to dream dawn (bottom right).
    /// Runs from the menu and as part of "2. Build game scenes".
    /// </summary>
    public static class AppIdentity
    {
        /// <summary>Shown as the company in Player Settings.</summary>
        public const string CompanyName = "DefaultCompany";
        public const string ProductName = "Whispering Woods";
        const string IconPath = "Assets/NightmareToDream/Icon/AppIcon.png";

        [MenuItem("Whispering Woods/Apply app name and icon")]
        public static void Apply()
        {
            if (!string.IsNullOrEmpty(CompanyName)) PlayerSettings.companyName = CompanyName;
            PlayerSettings.productName = ProductName;

            var icon = EnsureIcon();
            if (icon != null)
            {
                // The default icon, used by every platform that has no icon of its own (Android / Quest too).
                PlayerSettings.SetIcons(NamedBuildTarget.Unknown, new[] { icon }, IconKind.Any);
                var android = NamedBuildTarget.Android;
                foreach (var kind in new[] { IconKind.Application, IconKind.Any })
                {
                    var sizes = PlayerSettings.GetIconSizes(android, kind);
                    if (sizes == null || sizes.Length == 0) continue;
                    var icons = new Texture2D[sizes.Length];
                    for (int i = 0; i < icons.Length; i++) icons[i] = icon;
                    PlayerSettings.SetIcons(android, icons, kind);
                }
            }
            AssetDatabase.SaveAssets();
            Debug.Log($"[NTD] App identity: \"{PlayerSettings.productName}\" by \"{PlayerSettings.companyName}\", icon {IconPath}.");
        }

        static Texture2D EnsureIcon()
        {
            const int size = 1024;
            Directory.CreateDirectory(Path.GetDirectoryName(IconPath));
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            var px = new Color[size * size];
            for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
                px[y * size + x] = Pixel((x + 0.5f) / size, (y + 0.5f) / size, 1f / size);
            tex.SetPixels(px);
            tex.Apply();
            File.WriteAllBytes(IconPath, tex.EncodeToPNG());
            Object.DestroyImmediate(tex);
            AssetDatabase.ImportAsset(IconPath, ImportAssetOptions.ForceUpdate);
            if (AssetImporter.GetAtPath(IconPath) is TextureImporter imp)
            {
                imp.textureType = TextureImporterType.Default;
                imp.mipmapEnabled = false;
                imp.alphaIsTransparency = false;
                imp.textureCompression = TextureImporterCompression.Uncompressed;
                imp.SaveAndReimport();
            }
            return AssetDatabase.LoadAssetAtPath<Texture2D>(IconPath);
        }

        // ------------------------------------------------------------------ drawing (signed distances, anti-aliased)

        static readonly Color Night = new Color(0.05f, 0.04f, 0.16f), Dusk = new Color(0.36f, 0.2f, 0.5f), Dawn = new Color(1f, 0.68f, 0.52f);
        static readonly Color Moon = new Color(1f, 0.93f, 0.72f), Owl = new Color(0.88f, 0.84f, 1f), OwlShade = new Color(0.66f, 0.6f, 0.9f);
        static readonly Color EyeGold = new Color(1f, 0.78f, 0.28f), Pupil = new Color(0.08f, 0.05f, 0.12f), Beak = new Color(1f, 0.6f, 0.25f);

        static Color Pixel(float u, float v, float px)
        {
            // Sky: nightmare night at the top left, dream dawn at the bottom right.
            float t = Mathf.Clamp01((u + (1f - v)) * 0.5f);
            Color c = t < 0.55f ? Color.Lerp(Night, Dusk, Mathf.SmoothStep(0f, 1f, t / 0.55f)) : Color.Lerp(Dusk, Dawn, Mathf.SmoothStep(0f, 1f, (t - 0.55f) / 0.45f));
            c = Over(c, Color.white, Stars(u, v, px) * (1f - t));

            // Moon glow, then the crescent.
            float moon = Crescent(u, v);
            c = Over(c, Moon, Mathf.Exp(-Mathf.Max(0f, moon) * 14f) * 0.35f);
            c = Over(c, Moon, Fill(moon, px));

            // Pip, sitting in the crescent.
            float body = Ellipse(u, v, 0.52f, 0.47f, 0.09f, 0.11f);
            float head = Circle(u, v, 0.52f, 0.6f, 0.08f);
            float ears = Mathf.Min(Triangle(u, v, new Vector2(0.45f, 0.63f), new Vector2(0.48f, 0.66f), new Vector2(0.445f, 0.715f)),
                                   Triangle(u, v, new Vector2(0.59f, 0.63f), new Vector2(0.56f, 0.66f), new Vector2(0.595f, 0.715f)));
            float owl = Mathf.Min(Mathf.Min(body, head), ears);
            c = Over(c, Color.white, Mathf.Exp(-Mathf.Max(0f, owl) * 30f) * 0.3f);   // Pip glows
            c = Over(c, Owl, Fill(owl, px));
            c = Over(c, OwlShade, Fill(Ellipse(u, v, 0.52f, 0.44f, 0.055f, 0.07f), px) * 0.8f);   // belly
            for (int side = -1; side <= 1; side += 2)
            {
                float ex = 0.52f + side * 0.032f;
                c = Over(c, EyeGold, Fill(Circle(u, v, ex, 0.605f, 0.026f), px));
                c = Over(c, Pupil, Fill(Circle(u, v, ex, 0.605f, 0.012f), px));
                c = Over(c, Color.white, Fill(Circle(u, v, ex + 0.006f, 0.612f, 0.004f), px));
            }
            c = Over(c, Beak, Fill(Triangle(u, v, new Vector2(0.508f, 0.585f), new Vector2(0.532f, 0.585f), new Vector2(0.52f, 0.56f)), px));
            c.a = 1f;
            return c;
        }

        static float Crescent(float u, float v) => Mathf.Max(Circle(u, v, 0.5f, 0.55f, 0.3f), -Circle(u, v, 0.62f, 0.62f, 0.27f));
        static float Circle(float u, float v, float cx, float cy, float r) => new Vector2(u - cx, v - cy).magnitude - r;

        static float Ellipse(float u, float v, float cx, float cy, float rx, float ry)
        {
            var p = new Vector2((u - cx) / rx, (v - cy) / ry);
            return (p.magnitude - 1f) * Mathf.Min(rx, ry);
        }

        static float Triangle(float u, float v, Vector2 a, Vector2 b, Vector2 c)
        {
            var p = new Vector2(u, v);
            float d = Mathf.Min(Mathf.Min(Seg(p, a, b), Seg(p, b, c)), Seg(p, c, a));
            float s1 = Cross(b - a, p - a), s2 = Cross(c - b, p - b), s3 = Cross(a - c, p - c);
            bool inside = (s1 >= 0 && s2 >= 0 && s3 >= 0) || (s1 <= 0 && s2 <= 0 && s3 <= 0);
            return inside ? -d : d;
        }

        static float Cross(Vector2 a, Vector2 b) => a.x * b.y - a.y * b.x;

        static float Seg(Vector2 p, Vector2 a, Vector2 b)
        {
            Vector2 ab = b - a;
            float h = Mathf.Clamp01(Vector2.Dot(p - a, ab) / ab.sqrMagnitude);
            return (p - a - ab * h).magnitude;
        }

        static float Fill(float d, float px) => Mathf.Clamp01(0.5f - d / (px * 1.5f));
        static Color Over(Color under, Color over, float a) => Color.Lerp(under, over, Mathf.Clamp01(a));

        static Vector3[] stars;

        static float Stars(float u, float v, float px)
        {
            if (stars == null)
            {
                var rng = new System.Random(11);
                stars = new Vector3[40];
                for (int i = 0; i < stars.Length; i++)
                    stars[i] = new Vector3((float)rng.NextDouble(), (float)rng.NextDouble(), 0.002f + 0.004f * (float)rng.NextDouble());
            }
            float s = 0f;
            foreach (var st in stars)
            {
                if (Mathf.Abs(u - st.x) > 0.02f || Mathf.Abs(v - st.y) > 0.02f) continue;
                s = Mathf.Max(s, Fill(Circle(u, v, st.x, st.y, st.z), px) * 0.9f);
            }
            return s;
        }
    }
}
