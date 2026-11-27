// Harness only: contact sheets without Unity, for looking at an effect while writing it (FxTools.writeContactSheet in Unity).
//   PFX_SHEET=ice/frost-bolt[,other/id] [PFX_SHEET_ALL=1] [PFX_SHEET_ZOOM=3] [PFX_SHEET_OUT=dir] \
//     bash Tools~/dotnet-test/run.sh --filter Name=Sheet
// writes <dir>/<cat>/<name>.png (dir defaults to records/ in the package, which git ignores).
using System;
using System.IO;
using NUnit.Framework;

namespace PixelFx.Tests
{
    public class ContactSheets
    {
        [Test, Explicit]
        public void Sheet()
        {
            var spec = Environment.GetEnvironmentVariable("PFX_SHEET");
            if (string.IsNullOrEmpty(spec)) Assert.Ignore("set PFX_SHEET=<id>[,<id>...]");
            var all = Environment.GetEnvironmentVariable("PFX_SHEET_ALL") == "1";
            var z = Environment.GetEnvironmentVariable("PFX_SHEET_ZOOM");
            int? zoom = string.IsNullOrEmpty(z) ? (int?)null : int.Parse(z);
            var outDir = Environment.GetEnvironmentVariable("PFX_SHEET_OUT");
            outDir = string.IsNullOrEmpty(outDir) ? Path.GetFullPath($"{Fixture.PackageRoot}/records") : Path.GetFullPath(outDir);
            foreach (var id in spec.Split(','))
            {
                var make = FxRegistry.all[id.Trim()];
                var img = Preview.contactSheet(id.Trim(), make, null, all, 16, zoom);
                var path = Path.Combine(outDir, id.Trim() + ".png");
                Directory.CreateDirectory(Path.GetDirectoryName(path));
                File.WriteAllBytes(path, Png.encode(img.w, img.h, img.data));
                TestContext.WriteLine("wrote " + path);
            }
        }
    }
}
