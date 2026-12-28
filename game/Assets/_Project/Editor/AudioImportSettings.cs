using System;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace ChaosDoom.Editor
{
    /// <summary>
    /// Import settings for the curated Earshot sound bank under
    /// Resources/Audio: Vorbis compression keeps the WebGL and APK payload
    /// small, long beds stream from memory, and short one-shots decode on load
    /// so rapid gunfire never waits on a decoder.
    /// </summary>
    public sealed class AudioImportSettings : AssetPostprocessor
    {
        private const string AudioRoot = "Assets/_Project/Resources/Audio/";

        private void OnPreprocessAudio()
        {
            if (!assetPath.StartsWith(AudioRoot, StringComparison.Ordinal)) return;
            if (assetImporter is not AudioImporter importer) return;

            string name = Path.GetFileNameWithoutExtension(assetPath);
            AudioImporterSampleSettings settings = importer.defaultSampleSettings;
            settings.sampleRateSetting = AudioSampleRateSetting.PreserveSampleRate;

            if (name.StartsWith("amb_", StringComparison.Ordinal) ||
                name.StartsWith("music_", StringComparison.Ordinal) ||
                name == "sfx_jetpack_loop")
            {
                settings.loadType = AudioClipLoadType.CompressedInMemory;
                settings.compressionFormat = AudioCompressionFormat.Vorbis;
                settings.quality = name == "sfx_jetpack_loop" ? 0.6f : 0.45f;
            }
            else
            {
                settings.loadType = AudioClipLoadType.DecompressOnLoad;
                settings.compressionFormat = AudioCompressionFormat.Vorbis;
                settings.quality = 0.72f;
            }

            // Preload so the first shot/loop start never waits on a decode.
            settings.preloadAudioData = true;

            importer.defaultSampleSettings = settings;
            importer.forceToMono = false;
            importer.loadInBackground = false;
        }
    }
}
