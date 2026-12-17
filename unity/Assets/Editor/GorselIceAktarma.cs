using UnityEditor;
using UnityEngine;

namespace ARaki.EditorTools
{
    /// <summary>
    /// Resources/Gorsel içindeki fotoğraflar (iş dosyası, posta ekleri, bulunan eşyalar) ekranda kendi oranında ve tam
    /// çözünürlükte gösterilir: kareye yuvarlanmaz, mipmap üretilmez. Resources/Ses'teki döngüler sıkıştırılmış kalır.
    /// </summary>
    sealed class GorselIceAktarma : AssetPostprocessor
    {
        void OnPreprocessTexture()
        {
            if (!assetPath.Replace('\\', '/').Contains("/Resources/Gorsel/")) return;
            var t = (TextureImporter)assetImporter;
            t.npotScale = TextureImporterNPOTScale.None;
            t.mipmapEnabled = false;
            t.wrapMode = TextureWrapMode.Clamp;
            t.alphaIsTransparency = assetPath.EndsWith(".png");
            t.textureCompression = TextureImporterCompression.CompressedHQ;
            t.maxTextureSize = 1024;
        }
    }
}
