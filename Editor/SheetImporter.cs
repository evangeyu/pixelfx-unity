// Imports the baked sheets (<name>_color.png, <name>_light.png under PixelFxSettings.bakeRoot) as pixel-exact sprite
// sheets: Point filtering, no mipmaps, no compression, full-rect meshes, pixels per unit from the json.
// new in C#, not in pixelfx
using System.IO;
using UnityEditor;
using UnityEngine;

namespace PixelFx.Editor
{
    public class SheetImporter : AssetPostprocessor
    {
        private void OnPreprocessTexture()
        {
            if (!isBakedSheet(assetPath)) return;
            var importer = (TextureImporter)assetImporter;
            importer.textureType = TextureImporterType.Sprite;
            importer.spriteImportMode = SpriteImportMode.Multiple;
            importer.filterMode = FilterMode.Point;
            importer.mipmapEnabled = false;
            importer.wrapMode = TextureWrapMode.Clamp;
            importer.npotScale = TextureImporterNPOTScale.None;
            importer.alphaSource = TextureImporterAlphaSource.FromInput;
            importer.alphaIsTransparency = false;
            importer.sRGBTexture = true;
            importer.isReadable = false;
            importer.maxTextureSize = 2048;
            importer.textureCompression = TextureImporterCompression.Uncompressed;
            var settings = new TextureImporterSettings();
            importer.ReadTextureSettings(settings);
            settings.spriteMeshType = SpriteMeshType.FullRect;
            settings.spriteGenerateFallbackPhysicsShape = false;
            importer.SetTextureSettings(settings);
            var data = readJson(jsonPathOf(assetPath));
            if (data != null && data.pixelsPerUnit > 0f) importer.spritePixelsPerUnit = data.pixelsPerUnit;
        }

        public static string root => PixelFxSettings.bakeRoot.TrimEnd('/') + "/";

        public static bool isBakedSheet(string path)
        {
            if (!path.StartsWith(root) || !path.EndsWith(".png")) return false;
            return path.EndsWith("_color.png") || path.EndsWith("_light.png");
        }

        /// <summary>A sheet's json: &lt;dir&gt;/&lt;dir name&gt;.json.</summary>
        public static string jsonPathOf(string sheetPath)
        {
            var directory = Path.GetDirectoryName(sheetPath)?.Replace('\\', '/');
            return $"{directory}/{Path.GetFileName(directory)}.json";
        }

        public static BakeJson readJson(string jsonPath)
        {
            if (!File.Exists(jsonPath)) return null;
            return JsonUtility.FromJson<BakeJson>(File.ReadAllText(jsonPath));
        }
    }
}
