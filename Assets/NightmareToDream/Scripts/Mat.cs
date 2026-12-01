using System.Collections.Generic;
using UnityEngine;

namespace NightmareToDream
{
    /// <summary>
    /// Shared materials. The scene builder saves them in Resources/NTDMaterials so they are
    /// included in Quest builds. Lit, Glow and Transparent are plain; the surface materials
    /// (Bark, Wood, Stone...) use the NTD/Surface shader with generated textures.
    /// </summary>
    public static class Mat
    {
        public const string Lit = "Lit", Glow = "Glow", Transparent = "Transparent", Overlay = "Overlay";
        /// <summary>Hands mark where they are; controllers are not drawn there (so they never show through the hands).</summary>
        public const string HandMask = "HandMask", ControllerMasked = "ControllerMasked";
        /// <summary>Text drawn over everything (the message card), so the world can never hide it.</summary>
        public const string TextOnTop = "TextOnTop";
        /// <summary>The magical message card (vertex colours, drawn over everything).</summary>
        public const string UICard = "UICard";
        /// <summary>Self-lit, and always in front of the world (the little spirit guide), so walls never cut into it.</summary>
        public const string GlowOnTop = "GlowOnTop";
        /// <summary>Clear glass (the jar, the hourglass): see-through in the middle, bright at the edges.</summary>
        public const string Glass = "Glass";
        /// <summary>The unicorn's horn: pastel rainbow bands spiralling up it and flowing to the tip.</summary>
        public const string Rainbow = "Rainbow";
        public const string Bark = "Bark", Wood = "Wood", Planks = "Planks", Stone = "Stone", Masonry = "Masonry",
            Ground = "Ground", Foliage = "Foliage", Grass = "Grass", Plaster = "Plaster", Fabric = "Fabric",
            Metal = "Metal", Roof = "Roof", Water = "Water", Fur = "Fur", Feathers = "Feathers", CarvedStone = "CarvedStone";

        static readonly Dictionary<string, Material> cache = new Dictionary<string, Material>();
        static Texture2D softDot;
        static Material particle;

        public static Material Get(string name)
        {
            if (cache.TryGetValue(name, out var m) && m != null) return m;
            m = Resources.Load<Material>("NTDMaterials/" + name);
            if (m == null)
            {
                var shader = Shader.Find(name == Transparent ? "Sprites/Default" : name == Overlay ? "NTD/Overlay" : name == HandMask ? "NTD/HandMask"
                    : name == ControllerMasked ? "NTD/ControllerMasked" : name == TextOnTop ? "TextMeshPro/Mobile/Distance Field Overlay" : name == UICard ? "NTD/UICard" : name == GlowOnTop ? "NTD/GlowOnTop" : name == Glass ? "NTD/Glass" : name == Rainbow ? "NTD/Rainbow"
                    : name == Lit || name == Glow ? "Standard" : "NTD/Surface");
                if (shader == null) shader = Shader.Find("Standard");
                m = new Material(shader) { name = name };
                if (name == Glow) m.EnableKeyword("_EMISSION");
            }
            cache[name] = m;
            return m;
        }

        public static Material New(string name, Color color, float emission = 0f)
        {
            var m = new Material(Get(name)) { color = color };
            if (m.HasProperty("_EmissionColor")) m.SetColor("_EmissionColor", color * emission);
            return m;
        }

        public static Texture2D SoftDot
        {
            get
            {
                if (softDot != null) return softDot;
                const int s = 64;
                softDot = new Texture2D(s, s, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
                for (int y = 0; y < s; y++)
                for (int x = 0; x < s; x++)
                {
                    float d = Vector2.Distance(new Vector2(x, y), new Vector2(s / 2f - 0.5f, s / 2f - 0.5f)) / (s / 2f);
                    float a = Mathf.Clamp01(1f - d);
                    softDot.SetPixel(x, y, new Color(1, 1, 1, a * a));
                }
                softDot.Apply();
                return softDot;
            }
        }

        /// <summary>Soft round particle material (white; particles tint it with their colour).</summary>
        public static Material Particle
        {
            get
            {
                if (particle != null) return particle;
                particle = new Material(Get(Transparent)) { color = Color.white, mainTexture = SoftDot, name = "NTD Particle" };
                return particle;
            }
        }

        /// <summary>Set colour and emission on a renderer without creating a new material.</summary>
        public static void Tint(Renderer r, Color color, Color emission)
        {
            if (r == null) return;
            var mpb = new MaterialPropertyBlock();
            r.GetPropertyBlock(mpb);
            mpb.SetColor("_Color", color);
            mpb.SetColor("_EmissionColor", emission);
            r.SetPropertyBlock(mpb);
        }
    }
}
