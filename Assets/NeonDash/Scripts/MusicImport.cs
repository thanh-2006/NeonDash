#if UNITY_EDITOR
using UnityEditor;
using UnityEngine;

namespace NeonDash
{
    // Nhạc mp3 dài vài phút: để Unity giữ dạng nén trong RAM thay vì giải nén hết khi nạp (đỡ tốn bộ nhớ, đỡ khựng lúc vào game).
    class MusicImport : AssetPostprocessor
    {
        void OnPreprocessAudio()
        {
            if (!assetPath.Contains("/NeonDash/Resources/NeonDash/Music/")) return;
            var importer = (AudioImporter)assetImporter;
            var s = importer.defaultSampleSettings;
            s.loadType = AudioClipLoadType.CompressedInMemory;
            importer.defaultSampleSettings = s;
        }
    }
}
#endif
