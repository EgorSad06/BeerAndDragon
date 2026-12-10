using UnityEditor;
using UnityEngine;

// Музыка уровней (Resources/Music, LevelMusic): потоком с диска (не держать минуты звука в памяти), Vorbis,
// без предзагрузки -- грузится, когда уровень начинает её играть.
public class MusicImportSettings : AssetPostprocessor
{
    const string Folder = "Assets/Game/Resources/Music/";

    void OnPreprocessAudio()
    {
        if (!assetPath.StartsWith(Folder)) return;
        var imp = (AudioImporter)assetImporter;
        AudioImporterSampleSettings s = imp.defaultSampleSettings;
        s.loadType = AudioClipLoadType.Streaming;
        s.compressionFormat = AudioCompressionFormat.Vorbis;
        s.quality = 0.6f;
        s.preloadAudioData = false;
        imp.defaultSampleSettings = s;
        imp.loadInBackground = true;
    }
}
