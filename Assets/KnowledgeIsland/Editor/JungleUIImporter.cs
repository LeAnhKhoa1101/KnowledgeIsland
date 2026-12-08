using UnityEditor;
using UnityEngine;

namespace KnowledgeIsland.Editor
{
    // Import settings for the Jungle GUI images (Resources/JungleUI): UI sprites, no mipmaps,
    // size limits for Android, and 9-slice borders so panels and buttons stretch without distortion.
    public sealed class JungleUIImporter : AssetPostprocessor
    {
        private const string Folder = "Assets/KnowledgeIsland/Resources/JungleUI/";

        private void OnPreprocessTexture()
        {
            if (!assetPath.StartsWith(Folder)) return;
            var importer = (TextureImporter)assetImporter;
            importer.textureType = TextureImporterType.Sprite;
            importer.spriteImportMode = SpriteImportMode.Single;
            importer.mipmapEnabled = false;
            importer.alphaIsTransparency = true;
            importer.filterMode = FilterMode.Bilinear;
            importer.wrapMode = TextureWrapMode.Clamp;
            importer.spritePixelsPerUnit = 100;
            string name = System.IO.Path.GetFileNameWithoutExtension(assetPath);
            importer.maxTextureSize = name.StartsWith("bg_") ? 2048 : name.StartsWith("panel") || name.StartsWith("paper") ? 1024 : 512;
            importer.textureCompression = TextureImporterCompression.Compressed;
            var settings = new TextureImporterSettings();
            importer.ReadTextureSettings(settings);
            settings.spriteMeshType = SpriteMeshType.FullRect;
            settings.spriteBorder = Border(name);
            importer.SetTextureSettings(settings);
        }

        // left, bottom, right, top in source pixels
        private static Vector4 Border(string name)
        {
            if (name.StartsWith("btn_")) return new Vector4(54, 42, 54, 42);
            if (name.StartsWith("bar_")) return new Vector4(26, 0, 26, 0);
            switch (name)
            {
                case "panel_wood": return new Vector4(110, 110, 110, 110);
                case "panel_wood_tall": return new Vector4(130, 130, 130, 130);
                case "paper": return new Vector4(90, 90, 90, 90);
                case "paper_square": return new Vector4(120, 120, 120, 120);
                case "tile": return new Vector4(64, 64, 64, 64);
                case "plate_brown": return new Vector4(36, 30, 36, 30);
                default: return Vector4.zero;
            }
        }
    }
}
