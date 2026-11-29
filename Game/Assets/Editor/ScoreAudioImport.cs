using UnityEditor;

namespace WreckRewind.Editor
{
    internal sealed class ScoreAudioImport : AssetPostprocessor
    {
        private void OnPreprocessAudio()
        {
            if(!assetPath.StartsWith("Assets/Resources/Audio/Score/",System.StringComparison.Ordinal))return;
            var importer=(AudioImporter)assetImporter;
            var settings=importer.defaultSampleSettings;
            settings.loadType=UnityEngine.AudioClipLoadType.CompressedInMemory;
            settings.sampleRateSetting=AudioSampleRateSetting.PreserveSampleRate;
            settings.compressionFormat=UnityEngine.AudioCompressionFormat.Vorbis;
            settings.quality=.82f;
            settings.preloadAudioData=true;
            importer.defaultSampleSettings=settings;
            importer.forceToMono=false;
            importer.loadInBackground=false;
        }
    }
}
