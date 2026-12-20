using UnityEditor;
using UnityEngine;

namespace Nobet.EditorTools
{
    // Keep full-resolution menu paintings crisp; they are displayed as RawImages.
    public sealed class MenuArtImport : AssetPostprocessor
    {
        private void OnPreprocessTexture()
        {
            if (!assetPath.StartsWith("Assets/Nobet/Resources/Menu/")) return;
            var texture = (TextureImporter)assetImporter;
            texture.textureType = TextureImporterType.Default;
            texture.sRGBTexture = true;
            texture.mipmapEnabled = false;
            texture.isReadable = false;
            texture.npotScale = TextureImporterNPOTScale.None;
            texture.maxTextureSize = 4096;
            texture.textureCompression = TextureImporterCompression.Uncompressed;
            texture.filterMode = FilterMode.Bilinear;
            texture.wrapMode = TextureWrapMode.Clamp;
            texture.alphaSource = TextureImporterAlphaSource.None;
        }
    }
}
