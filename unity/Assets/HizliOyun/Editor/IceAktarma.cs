using System.Linq;
using UnityEditor;
using UnityEngine;

namespace HizliOyun.EditorTools
{
    /// <summary>İndirilen varlıkların içe aktarma ayarı. Yalnız HizliOyun/Varlik altına dokunur.</summary>
    sealed class IceAktarma : AssetPostprocessor
    {
        static readonly string[] Dongulu = { "Idle", "Walk", "Flying", "Dance" };
        bool Bizim => assetPath.StartsWith(SahneKurucu.Varlik, System.StringComparison.Ordinal);

        public override uint GetVersion() => 1;

        void OnPreprocessModel()
        {
            if (!Bizim) return;
            var m = (ModelImporter)assetImporter;
            m.animationType = ModelImporterAnimationType.Generic;
            m.materialImportMode = ModelImporterMaterialImportMode.None;   // malzeme çalışırken Toon olur
            m.importCameras = m.importLights = false;
        }

        void OnPreprocessAnimation()
        {
            if (!Bizim) return;
            var m = (ModelImporter)assetImporter;
            var k = m.defaultClipAnimations;
            foreach (var c in k) c.loopTime = Dongulu.Any(d => c.name.EndsWith("|" + d, System.StringComparison.Ordinal));
            m.clipAnimations = k;
        }

        void OnPreprocessTexture()
        {
            if (!Bizim) return;
            var t = (TextureImporter)assetImporter;
            t.maxTextureSize = 1024;
        }

        void OnPreprocessAudio()
        {
            if (!Bizim) return;
            var a = (AudioImporter)assetImporter;
            var s = a.defaultSampleSettings;
            bool muzik = assetPath.Contains("/Muzik/");
            s.loadType = muzik ? AudioClipLoadType.Streaming : AudioClipLoadType.DecompressOnLoad;
            s.compressionFormat = AudioCompressionFormat.Vorbis;
            s.quality = muzik ? 0.6f : 0.8f;
            a.defaultSampleSettings = s;
        }
    }
}
