// Where a project keeps its pixelfx files, for the Tools/PixelFx menus, the sheet importer and the prefab builder. The host
// project sets these once, from an [InitializeOnLoad] class in one of its Editor folders:
//
//   [InitializeOnLoad]
//   static class MyPixelFxSettings
//   {
//       static MyPixelFxSettings()
//       {
//           PixelFxSettings.bakeList = Path.GetFullPath("../tools/pixelfx/bake_list.json");
//           PixelFxSettings.bakeRoot = "Assets/Effects/PixelFx/Baked";
//           ...
//       }
//   }
//
// Asset paths (bakeRoot, prefabRoot, materialRoot, catalogPath) are project-relative ("Assets/..."); bakeList and
// recordsDir are file system paths. bakeRoot must be where bake_list.json's "out" points.
// new in C#, not in pixelfx
using System.IO;

namespace PixelFx.Editor
{
    public static class PixelFxSettings
    {
        /// <summary>The bake list (bake_list.json). Null: the bake and preview menus say it isn't set.</summary>
        public static string bakeList;

        /// <summary>Where the preview menu writes contact sheets. Null: records/ next to the bake list.</summary>
        public static string recordsDir;

        /// <summary>Where the baked sheets and json are (bake_list.json's "out"): their PNGs import as sprite sheets.</summary>
        public static string bakeRoot = "Assets/PixelFx/Baked";

        /// <summary>Where the prefabs go.</summary>
        public static string prefabRoot = "Assets/PixelFx/Prefabs";

        /// <summary>Where the two shared materials (color, light) go.</summary>
        public static string materialRoot = "Assets/PixelFx/Materials";

        /// <summary>The color layer's shader: straight alpha, normal blending.</summary>
        public static string colorShader = "Universal Render Pipeline/2D/Sprite-Unlit-Default";

        /// <summary>The light layer's shader: additive (Shaders/PixelFxLightAdditive.shader, URP).</summary>
        public static string lightShader = "PixelFx/LightAdditive";

        /// <summary>The generated constants file (one class per prefab: path, duration, hit time, loop). Null: none.</summary>
        public static string catalogPath;

        public static string catalogNamespace = "PixelFx.Generated";
        public static string catalogClass = "PixelFxCatalog";

        /// <summary>What the catalog's Path constants start with (how the project loads a prefab), before the name.</summary>
        public static string prefabLoadPrefix = "";

        public static string records => recordsDir ?? (bakeList == null ? null : Path.Combine(Path.GetDirectoryName(bakeList), "records"));
    }
}
