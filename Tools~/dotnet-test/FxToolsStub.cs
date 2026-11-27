// Harness only: the Unity-side PixelFx.Editor.FxTools.sourceOf, without AssetDatabase.
using System;
using System.IO;
namespace PixelFx.Editor
{
    public static class FxTools
    {
        private static string runtimeDir()
        {
            var d = new DirectoryInfo(AppContext.BaseDirectory);
            while (d != null)
            {
                var r = Path.Combine(d.FullName, "Runtime");
                if (File.Exists(Path.Combine(r, "PixelFx.Runtime.asmdef"))) return r;
                d = d.Parent;
            }
            return Path.GetFullPath("Packages/com.pixelfx.unity/Runtime");
        }

        public static string sourceOf(Type t)
        {
            foreach (var f in Directory.GetFiles(runtimeDir(), t.Name + ".cs", SearchOption.AllDirectories))
                return File.ReadAllText(f);
            return null;
        }
    }
}
