using UnityEditor;
using UnityEngine;

namespace NightmareToDream.EditorTools
{
    /// <summary>
    /// Import rules for the sound files in Resources/Audio (from the sound design handoff):
    /// long loops (ambiences, music, beds) stream from disk; short sounds decompress on load.
    /// Applies automatically on import; to re-apply, right-click the Audio folder > Reimport.
    /// </summary>
    public class AudioImportSettings : AssetPostprocessor
    {
        static readonly string[] LongLoops =
        {
            "AMB_", "Waltz", "DreamWaltz", "Dance_Nightmare", "Stream", "Crackle", "Wind",
            "Calm", "Birdsong", "Breath_Layer", "Meditate_Ice", "Pip_Mumble"
        };

        void OnPreprocessAudio()
        {
            if (!assetPath.Replace('\\', '/').Contains("/NightmareToDream/Resources/Audio/")) return;
            var importer = (AudioImporter)assetImporter;
            string name = System.IO.Path.GetFileNameWithoutExtension(assetPath);

            bool isLong = false;
            foreach (var prefix in LongLoops)
                if (name.StartsWith(prefix)) { isLong = true; break; }

            var s = importer.defaultSampleSettings;
            if (isLong)
            {
                s.loadType = AudioClipLoadType.Streaming;
                s.compressionFormat = AudioCompressionFormat.Vorbis;
                s.quality = 0.7f;
            }
            else
            {
                s.loadType = AudioClipLoadType.DecompressOnLoad;
                s.compressionFormat = AudioCompressionFormat.ADPCM;
            }
            importer.defaultSampleSettings = s;
            importer.loadInBackground = isLong;
        }
    }
}
