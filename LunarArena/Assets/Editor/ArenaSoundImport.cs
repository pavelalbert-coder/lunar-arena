using UnityEditor;
using UnityEngine;

internal sealed class ArenaSoundImport : AssetPostprocessor
{
    private void OnPreprocessAudio()
    {
        if (!assetPath.StartsWith("Assets/Resources/Sound/"))
            return;
        var importer = (AudioImporter)assetImporter;
        var settings = importer.defaultSampleSettings;
        string name = System.IO.Path.GetFileNameWithoutExtension(assetPath);
        bool music = name == "Tycho" || name == "Orbita" || name == "Prulom" || name == "Finale";
        settings.loadType = music ? AudioClipLoadType.CompressedInMemory : AudioClipLoadType.DecompressOnLoad;
        settings.compressionFormat = music ? AudioCompressionFormat.Vorbis : AudioCompressionFormat.PCM;
        settings.quality = .62f;
        settings.sampleRateSetting = AudioSampleRateSetting.PreserveSampleRate;
        importer.defaultSampleSettings = settings;
        importer.forceToMono = !music && name != "Portal" && name != "Bounce" && name != "Victory" && name != "Defeat" && name != "Draw";
    }
}
