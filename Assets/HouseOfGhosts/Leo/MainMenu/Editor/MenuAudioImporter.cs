using UnityEditor;
using UnityEngine;

namespace HouseOfGhosts.Menu.EditorTools
{
    /// <summary>
    /// Quest-friendly import settings for audio placed in Leo/MainMenu/Audio (and ONLY there):
    /// - Audio/UI: short clips, mono, decompressed on load (no decode latency on click).
    /// - Audio/SFX: mono (they are spatial), Vorbis, compressed in memory.
    /// - Audio/Ambience and Audio/Music: stereo kept, Vorbis, streamed from disk (low memory for long loops).
    /// Applied on first import; re-import a clip (right click > Reimport) after moving it between folders.
    /// </summary>
    sealed class MenuAudioImporter : AssetPostprocessor
    {
        const string k_Root = MenuOwnership.MenuRoot + "Audio/";

        void OnPreprocessAudio()
        {
            var path = assetPath.Replace('\\', '/');
            if (!path.StartsWith(k_Root, System.StringComparison.Ordinal))
                return;

            var importer = (AudioImporter)assetImporter;
            var settings = importer.defaultSampleSettings;
            settings.preloadAudioData = true;
            settings.sampleRateSetting = AudioSampleRateSetting.OptimizeSampleRate;

            if (path.StartsWith(k_Root + "UI/", System.StringComparison.Ordinal))
            {
                importer.forceToMono = true;
                settings.loadType = AudioClipLoadType.DecompressOnLoad;
                settings.compressionFormat = AudioCompressionFormat.ADPCM;
            }
            else if (path.StartsWith(k_Root + "SFX/", System.StringComparison.Ordinal))
            {
                importer.forceToMono = true;
                settings.loadType = AudioClipLoadType.CompressedInMemory;
                settings.compressionFormat = AudioCompressionFormat.Vorbis;
                settings.quality = 0.7f;
            }
            else
            {
                // Ambience / Music loops.
                importer.forceToMono = path.Contains("/Mono/");
                importer.loadInBackground = true;
                settings.loadType = AudioClipLoadType.Streaming;
                settings.compressionFormat = AudioCompressionFormat.Vorbis;
                settings.quality = 0.6f;
                settings.preloadAudioData = false;
            }
            importer.defaultSampleSettings = settings;
        }
    }
}
