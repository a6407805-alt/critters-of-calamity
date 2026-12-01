using UnityEditor;
using UnityEngine;

namespace CrittersOfCalamity.EditorTools
{
    /// <summary>
    /// Import settings for the relic card art in Resources/RelicCards: keep the cards' true size (no stretching to a
    /// power of two), keep mipmaps for the cards lying on the 3D table, and cap them at 1024 so the build stays small.
    /// </summary>
    public class RelicCardImport : AssetPostprocessor
    {
        void OnPreprocessTexture()
        {
            if (!assetPath.Replace('\\', '/').Contains("Resources/RelicCards/")) return;
            var ti = (TextureImporter)assetImporter;
            ti.textureType = TextureImporterType.Default;
            ti.npotScale = TextureImporterNPOTScale.None;
            ti.mipmapEnabled = true;
            ti.alphaIsTransparency = true;
            ti.wrapMode = TextureWrapMode.Clamp;
            ti.maxTextureSize = 1024;
            ti.textureCompression = TextureImporterCompression.CompressedHQ;
            ti.anisoLevel = 4;
        }
    }
}
