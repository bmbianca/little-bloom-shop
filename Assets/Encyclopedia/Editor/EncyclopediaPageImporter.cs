using UnityEditor;

// Import settings for the encyclopedia page pictures (Canva exports, 1024x1448).
// Keeps the exact size (no power-of-two scaling) and keeps the text sharp when the book is seen at an angle.
public class EncyclopediaPageImporter : AssetPostprocessor
{
    const string PagesFolder = "Assets/Encyclopedia/Pages/";

    void OnPreprocessTexture()
    {
        if (!assetPath.StartsWith(PagesFolder)) return;

        TextureImporter importer = (TextureImporter)assetImporter;
        importer.textureType = TextureImporterType.Default;
        importer.npotScale = TextureImporterNPOTScale.None;
        importer.mipmapEnabled = true;
        importer.anisoLevel = 8;
        importer.filterMode = UnityEngine.FilterMode.Trilinear;
        importer.wrapMode = UnityEngine.TextureWrapMode.Clamp;
        importer.maxTextureSize = 2048;
        importer.textureCompression = TextureImporterCompression.CompressedHQ;
    }
}
