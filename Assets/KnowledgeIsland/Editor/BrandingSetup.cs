using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Android;
using UnityEngine;

namespace KnowledgeIsland.Editor
{
    // Import settings of the logos (Tools/PrepareLogos.ps1 writes them from the project's logo folder).
    public sealed class BrandingImporter : AssetPostprocessor
    {
        private const string Sprites = "Assets/KnowledgeIsland/Resources/Branding/";
        private const string Icons = "Assets/KnowledgeIsland/Branding/";

        private void OnPreprocessTexture()
        {
            var importer = (TextureImporter)assetImporter;
            if (assetPath.StartsWith(Sprites))
            {
                importer.textureType = TextureImporterType.Sprite;
                importer.spriteImportMode = SpriteImportMode.Single;
                importer.mipmapEnabled = false;
                importer.alphaIsTransparency = true;
                importer.wrapMode = TextureWrapMode.Clamp;
                importer.maxTextureSize = assetPath.EndsWith("splash.png") ? 2048 : 1024;
                importer.textureCompression = TextureImporterCompression.CompressedHQ;
                if (assetPath.EndsWith("splash_blur.png")) importer.textureCompression = TextureImporterCompression.Uncompressed;
            }
            else if (assetPath.StartsWith(Icons))
            {
                importer.textureType = TextureImporterType.Default;
                importer.mipmapEnabled = false;
                importer.alphaIsTransparency = true;
                importer.npotScale = TextureImporterNPOTScale.None;
                importer.maxTextureSize = 1024;
                importer.textureCompression = TextureImporterCompression.Uncompressed;
            }
        }
    }

    // Menu "Knowledge Island/Apply App Icon": logo/app_icon.png becomes the app icon (default icon, and the Android adaptive
    // icon: the picture inside the gold frame is the background layer, the launcher masks it to its shape).
    public static class BrandingSetup
    {
        private const string Folder = "Assets/KnowledgeIsland/Branding/";

        [MenuItem("Knowledge Island/Apply App Icon")]
        public static void ApplyMenu() => Debug.Log(Apply());

        public static string Apply()
        {
            var icon = AssetDatabase.LoadAssetAtPath<Texture2D>(Folder + "app_icon.png");
            var background = AssetDatabase.LoadAssetAtPath<Texture2D>(Folder + "app_icon_background.png");
            var foreground = AssetDatabase.LoadAssetAtPath<Texture2D>(Folder + "app_icon_foreground.png");
            if (icon == null) return "Missing " + Folder + "app_icon.png – run Tools/PrepareLogos.ps1 first.";

            PlayerSettings.SetIcons(NamedBuildTarget.Unknown, new[] { icon }, IconKind.Any);
            int set = 0;
            // Unity 6.6: Android icons are adaptive only
            foreach (var kind in new[] { AndroidPlatformIconKind.Adaptive })
            {
                var icons = PlayerSettings.GetPlatformIcons(NamedBuildTarget.Android, kind);
                foreach (var slot in icons)
                {
                    slot.SetTextures(background != null ? background : icon, foreground);
                    set++;
                }
                PlayerSettings.SetPlatformIcons(NamedBuildTarget.Android, kind, icons);
            }
            AssetDatabase.SaveAssets();
            return "App icon applied: default + " + set + " Android icon slots.";
        }
    }
}
