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
            string path = assetPath.Replace('\\', '/');
            if (path.Contains("Resources/UI/"))
            {
                // Interface textures (stone, parchment, bronze frame, moss): exact size, crisp, sliced at runtime
                var ui = (TextureImporter)assetImporter;
                ui.textureType = TextureImporterType.Default;
                ui.npotScale = TextureImporterNPOTScale.None;
                ui.alphaIsTransparency = true;
                bool stone = path.EndsWith("ui_stone.png");
                ui.mipmapEnabled = stone;   // the stone also covers the slabs on the 3D table
                ui.wrapMode = stone ? TextureWrapMode.Repeat : TextureWrapMode.Clamp;
                ui.textureCompression = TextureImporterCompression.Uncompressed;
                ui.filterMode = stone ? FilterMode.Bilinear : FilterMode.Point;   // the carved frames and moss are pixel art: keep them crisp
                return;
            }
            if (!path.Contains("Resources/RelicCards/")) return;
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
