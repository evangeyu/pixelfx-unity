using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Newtonsoft.Json.Linq;
using NUnit.Framework;
using static PixelFx.Px;
using static PixelFx.Tests.Fixture;

namespace PixelFx.Tests
{
    /// <summary>
    /// Ported effects against the JS: every frame of every variant that Tools~/ref.mjs rendered (Tests/Fixtures/fx/&lt;id&gt;.json)
    /// must hash the same, color and light, and draw the same random numbers (count and xor of every Rng.next()).
    /// </summary>
    public class FxParityTests
    {
        public static IEnumerable<string> Ids()
        {
            var root = Path.GetFullPath($"{PackageRoot}/Tests/Fixtures/fx");
            if (!Directory.Exists(root)) yield break;
            foreach (var f in Directory.GetFiles(root, "*.json", SearchOption.AllDirectories).OrderBy(x => x, StringComparer.Ordinal))
                yield return f.Substring(root.Length + 1).Replace('\\', '/').Replace(".json", "");
        }

        /// <summary>A JS options object from the fixtures.</summary>
        internal static Opts OptsOf(JObject j)
        {
            var o = new Opts();
            foreach (var kv in j) o[kv.Key] = ValueOf(kv.Value);
            return o;
        }

        private static object ValueOf(JToken v)
        {
            switch (v.Type)
            {
                case JTokenType.Boolean: return (bool)v;
                case JTokenType.String: return (string)v;
                case JTokenType.Null: return null;
                case JTokenType.Array:
                {
                    var a = (JArray)v;
                    if (a.All(x => x.Type == JTokenType.String)) return a.Select(x => (string)x).ToArray();
                    return a.Select(ValueOf).ToArray();
                }
                case JTokenType.Object when v["$d"] == null: return OptsOf((JObject)v);
                default: return D(v);
            }
        }

        [TestCaseSource(nameof(Ids))]
        public void FramesMatchJs(string id)
        {
            Assert.That(FxRegistry.has(id), $"{id} has a fixture but isn't in FxRegistry");
            var refj = Load($"fx/{id}.json");
            var ck = new Checks();
            var meta = FxRegistry.make(id).meta;
            ck.That(meta.size[0] == D(refj["meta"]["size"][0]) && meta.size[1] == D(refj["meta"]["size"][1]), "meta.size");
            ck.That(meta.origin[0] == D(refj["meta"]["origin"][0]) && meta.origin[1] == D(refj["meta"]["origin"][1]), "meta.origin");
            ck.That(meta.fps == D(refj["meta"]["fps"]) && meta.duration == D(refj["meta"]["duration"]) && meta.loop == (bool)refj["meta"]["loop"], "meta fps, duration, loop");
            foreach (var vp in (JObject)refj["variants"])
            {
                var v = (JObject)vp.Value;
                var frames = (JArray)v["frames"];
                var opts = OptsOf((JObject)v["opts"]);
                var stopAt = I(v["stopAt"]);
                double W = meta.size[0], H = meta.size[1], OX = meta.origin[0], OY = meta.origin[1];
                var fps = meta.fps;
                var f = createFrame((int)W, (int)H);
                Rng.traceOn = true;
                Rng.traceN = 0;
                Rng.traceX = 0;
                try
                {
                    var o = new Opts { ["x"] = OX, ["y"] = OY };
                    foreach (var kv in opts) o[kv.Key] = kv.Value;
                    var inst = createFx(FxRegistry.make(id), o);
                    var first = -1;
                    string what = null;
                    for (var i = 0; i < frames.Count; i++)
                    {
                        if (i > 0) inst.update(1 / fps);
                        if (stopAt >= 0 && i == stopAt) inst.stop();
                        clearFrame(f);
                        inst.draw(f);
                        var want = frames[i];
                        string c = PainterTests.Sha1(f.color), l = PainterTests.Sha1(f.light);
                        bool okC = c == (string)want["c"], okL = l == (string)want["l"], okN = Rng.traceN == (long)want["rn"], okX = Rng.traceX == (uint)(long)want["rx"];
                        if (first < 0 && !(okC && okL && okN && okX))
                        {
                            first = i;
                            what = $"{(okC ? "" : " color")}{(okL ? "" : " light")}{(okN ? "" : $" rng count {Rng.traceN} (want {want["rn"]})")}{(okX ? "" : " rng xor")}";
                        }
                        Rng.traceN = 0;
                        Rng.traceX = 0;
                    }
                    ck.That(first < 0, $"{id} {vp.Key}: first difference at frame {first} of {frames.Count}:{what}");
                }
                finally
                {
                    Rng.traceOn = false;
                }
            }
            ck.Done();
        }
    }
}
