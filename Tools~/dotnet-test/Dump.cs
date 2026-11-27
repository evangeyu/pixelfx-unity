// Harness only: PFX_DUMP=<id>:<variant> dumps the C# frames in the layout ref.mjs --dump uses (u32 w, h, n, then color+light per frame), gzipped.
using System;
using System.IO;
using System.IO.Compression;
using Newtonsoft.Json.Linq;
using NUnit.Framework;
using static PixelFx.Px;
using static PixelFx.Tests.Fixture;

namespace PixelFx.Tests
{
    public class DumpFrames
    {
        [Test, Explicit]
        public void Dump()
        {
            var spec = Environment.GetEnvironmentVariable("PFX_DUMP");
            if (string.IsNullOrEmpty(spec)) Assert.Ignore("set PFX_DUMP=<id>:<variant>");
            var parts = spec.Split(':');
            string id = parts[0], variant = parts[1];
            var refj = Load($"fx/{id}.json");
            var meta = FxRegistry.make(id).meta;
            var v = (JObject)refj["variants"][variant];
            var frames = (JArray)v["frames"];
            var opts = FxParityTests.OptsOf((JObject)v["opts"]);
            var stopAt = I(v["stopAt"]);
            double W = meta.size[0], H = meta.size[1];
            var f = createFrame((int)W, (int)H);
            var o = new Opts { ["x"] = meta.origin[0], ["y"] = meta.origin[1] };
            foreach (var kv in opts) o[kv.Key] = kv.Value;
            var inst = createFx(FxRegistry.make(id), o);
            var dir = Path.GetFullPath("Packages/com.pixelfx.unity/.parity/cs/" + Path.GetDirectoryName(id));
            Directory.CreateDirectory(dir);
            var path = Path.Combine(dir, Path.GetFileName(id) + "." + variant + ".bin.gz");
            using (var fs = File.Create(path))
            using (var gz = new GZipStream(fs, CompressionLevel.Fastest))
            using (var bw = new BinaryWriter(gz))
            {
                bw.Write((uint)W); bw.Write((uint)H); bw.Write((uint)frames.Count);
                for (var i = 0; i < frames.Count; i++)
                {
                    if (i > 0) inst.update(1 / meta.fps);
                    if (stopAt >= 0 && i == stopAt) inst.stop();
                    clearFrame(f);
                    inst.draw(f);
                    foreach (var c in f.color) bw.Write(c);
                    foreach (var c in f.light) bw.Write(c);
                }
            }
            TestContext.WriteLine("wrote " + path);
        }
    }
}
