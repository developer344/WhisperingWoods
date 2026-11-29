using System.IO;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.TextCore.LowLevel;

namespace NightmareToDream.EditorTools
{
    /// <summary>
    /// Makes the TextMesh Pro font assets the game's text uses, from the fonts in Assets/NightmareToDream/Fonts
    /// (both SIL Open Font License, see the OFL files next to them):
    ///   Andika SDF / Andika Bold SDF   body text: very legible, friendly, made for readers of every age
    ///   Cinzel SDF                     titles: carved, storybook capitals (signs, badges)
    /// They are saved in Resources/Fonts &amp; Materials, where TMP's &lt;font="..."&gt; tag finds them.
    /// </summary>
    [InitializeOnLoad]
    public static class FontGen
    {
        // Make the fonts as soon as the scripts compile (not only when the scenes are rebuilt), so the
        // text never falls back to the default font.
        static FontGen()
        {
            EditorApplication.delayCall += () =>
            {
                if (EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isCompiling) return;
                if (AssetDatabase.LoadAssetAtPath<TMP_FontAsset>($"{OutDir}/Cinzel SDF.asset") == null) EnsureAll(false);
            };
        }

        const string FontDir = "Assets/NightmareToDream/Fonts";
        const string OutDir = "Assets/NightmareToDream/Resources/Fonts & Materials";

        // Everything the game writes, pre-baked so nothing has to be added while playing.
        const string Characters =
            " !\"#$%&'()*+,-./0123456789:;<=>?@ABCDEFGHIJKLMNOPQRSTUVWXYZ[\\]^_`abcdefghijklmnopqrstuvwxyz{|}~" +
            "“”‘’…–—•·●○»«×éèêàâçñöüï♪";

        [MenuItem("Whispering Woods/Rebuild fonts", priority = 31)]
        public static void RebuildMenu() => EnsureAll(true);

        public static void EnsureAll(bool force)
        {
            Directory.CreateDirectory(OutDir);
            Make("Andika SDF", "Andika-Regular.ttf", force);
            Make("Andika Bold SDF", "Andika-Bold.ttf", force);
            Make("Cinzel SDF", "CinzelDecorative-Bold.ttf", force);
            AssetDatabase.SaveAssets();
        }

        static void Make(string name, string file, bool force)
        {
            string path = $"{OutDir}/{name}.asset";
            if (!force && AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(path) != null) return;
            var font = AssetDatabase.LoadAssetAtPath<Font>($"{FontDir}/{file}");
            if (font == null) { Debug.LogWarning($"[NTD] Font {file} not found: text falls back to the default font."); return; }
            AssetDatabase.DeleteAsset(path);

            var fa = TMP_FontAsset.CreateFontAsset(font, 90, 9, GlyphRenderMode.SDFAA, 1024, 1024, AtlasPopulationMode.Dynamic, false);
            if (fa == null) return;
            fa.name = name;
            AssetDatabase.CreateAsset(fa, path);
            fa.TryAddCharacters(Characters, out string missing);
            if (!string.IsNullOrEmpty(missing)) Debug.Log($"[NTD] {name}: no glyphs for '{missing}' (the default font fills in).");

            // The mobile SDF shader: crisp in VR and cheap on Quest.
            var mobile = Shader.Find("TextMeshPro/Mobile/Distance Field");
            if (mobile != null) fa.material.shader = mobile;
            fa.atlasTextures[0].name = name + " Atlas";
            fa.material.name = name + " Material";
            AssetDatabase.AddObjectToAsset(fa.atlasTextures[0], fa);
            AssetDatabase.AddObjectToAsset(fa.material, fa);
            // Missing symbols come from TMP's own font.
            var fallback = TMP_Settings.defaultFontAsset;
            if (fallback != null && fallback != fa) fa.fallbackFontAssetTable = new System.Collections.Generic.List<TMP_FontAsset> { fallback };
            EditorUtility.SetDirty(fa);
        }
    }
}
