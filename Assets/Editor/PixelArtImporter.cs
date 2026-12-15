using UnityEditor;
using UnityEngine;

/// <summary>
/// Gives newly added textures under the art folders crisp pixel-art import settings.
/// Only runs the first time a texture is imported, so settings changed by hand are kept.
/// </summary>
public class PixelArtImporter : AssetPostprocessor
{
    private static readonly string[] Folders = { "Assets/Sprites/", "Assets/kenney/", "Assets/UI/" };

    private void OnPreprocessTexture()
    {
        if (!assetImporter.importSettingsMissing) return;
        if (!System.Array.Exists(Folders, f => assetPath.StartsWith(f))) return;

        var importer = (TextureImporter)assetImporter;
        importer.textureType = TextureImporterType.Sprite;
        importer.filterMode = FilterMode.Point;
        importer.mipmapEnabled = false;
        importer.npotScale = TextureImporterNPOTScale.None;
        importer.textureCompression = TextureImporterCompression.Uncompressed;
    }
}
