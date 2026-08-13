using UnityEngine;
using UnityEditor;
using UnityEditor.U2D.Sprites; // Required for modern Unity Sprite API
using System.IO;

public class SpriteExtractor : Editor
{
    [MenuItem("Assets/Extract Sliced Sprites")]
    public static void ExtractSprites()
    {
        // Get the texture the user currently has selected
        Texture2D selectedTexture = Selection.activeObject as Texture2D;
        
        if (selectedTexture == null)
        {
            Debug.LogWarning("Please select a Texture2D spritesheet in the Project window first.");
            return;
        }

        string assetPath = AssetDatabase.GetAssetPath(selectedTexture);
        TextureImporter importer = AssetImporter.GetAtPath(assetPath) as TextureImporter;

        if (importer == null || importer.spriteImportMode != SpriteImportMode.Multiple)
        {
            Debug.LogWarning("Selected texture is not set to 'Multiple' Sprite Mode.");
            return;
        }

        if (!importer.isReadable)
        {
            Debug.LogError("The texture must have 'Read/Write' checked in its Import Settings.");
            return;
        }

        // Initialize the modern Sprite Data Provider API
        var factory = new SpriteDataProviderFactories();
        factory.Init();
        var dataProvider = factory.GetSpriteEditorDataProviderFromObject(selectedTexture);
        dataProvider.InitSpriteEditorDataProvider();

        // Fetch the sliced sprite data (Replaces the obsolete 'importer.spritesheet')
        var spriteRects = dataProvider.GetSpriteRects();

        if (spriteRects.Length == 0)
        {
            Debug.LogWarning("No sliced sprites found. Did you slice the spritesheet in the Sprite Editor?");
            return;
        }

        // Create a new folder next to the spritesheet to hold the extracted images
        string folderPath = Path.GetDirectoryName(assetPath) + "/" + selectedTexture.name + "_Extracted";
        if (!Directory.Exists(folderPath))
        {
            Directory.CreateDirectory(folderPath);
        }

        // Loop through the slice metadata and create new PNGs
        foreach (var spriteRect in spriteRects)
        {
            Rect rect = spriteRect.rect;
            
            // Create a new empty texture for the individual sprite
            Texture2D newTex = new Texture2D((int)rect.width, (int)rect.height, TextureFormat.RGBA32, false);
            
            // Get the pixels from the main spritesheet and set them on the new texture
            Color[] pixels = selectedTexture.GetPixels((int)rect.x, (int)rect.y, (int)rect.width, (int)rect.height);
            newTex.SetPixels(pixels);
            newTex.Apply();

            // Encode to PNG and save to disk
            byte[] pngData = newTex.EncodeToPNG();
            string filePath = folderPath + "/" + spriteRect.name + ".png";
            File.WriteAllBytes(filePath, pngData);
            
            // Clean up memory
            DestroyImmediate(newTex);
        }

        // Tell Unity to refresh the project window so the new files show up
        AssetDatabase.Refresh();
        Debug.Log($"Successfully extracted {spriteRects.Length} sprites to: {folderPath}");
    }
}