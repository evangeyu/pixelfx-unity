using System;
using System.Collections.Concurrent;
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
    /// Every effect against its frozen golden data (Tests/Golden/fx/&lt;id&gt;.json and .png, written by Golden.freeze).
    /// The 16 sampled frames of the default variant are compared with the PNG pixel by pixel: a frame fails when more than
    /// MAX_FRACTION of the pixels drawn differ (color), or visibly differ (light), and more than ALWAYS_OK pixels; any
    /// difference writes a diff image to Temp/pixelfx-golden/ and a line to Temp/pixelfx-golden/report.tsv. The hashes of every
    /// frame of every variant and the random draws (count and xor of every Rng.next()) are compared too: reported, and
    /// failing only with PFX_GOLDEN_STRICT=1 (exact on the platform the data was frozen on: Linux).
    /// </summary>
#if PIXELFX_DOTNET_TESTS
    [Parallelizable(ParallelScope.All)]
#endif
    public class GoldenTests
    {
        /// <summary>The share of drawn pixels a sampled frame may change.</summary>
        public const double MAX_FRACTION = 0.005;
        /// <summary>Changes this small pass whatever the share (a tiny effect has few pixels).</summary>
        public const int ALWAYS_OK = 2;

        public static string Root => Path.GetFullPath($"{PackageRoot}/Tests/Golden");
        public static string DiffDir => Path.GetFullPath("Temp/pixelfx-golden");
        public static bool Strict => Environment.GetEnvironmentVariable("PFX_GOLDEN_STRICT") == "1";
        private static string ReportPath => Path.Combine(DiffDir, "report.tsv");
        private const string ReportHeader = "id\tcolorFrac\tcolorPx\tcolorDrawn\tlightVisibleFrac\tlightPx\tlightVisible\tmaxDelta\thashFrames\tframes\trngFrames\tfailed\n";
        private readonly ConcurrentDictionary<string, string> reportRows = new();

        public static IEnumerable<string> Ids()
        {
            var root = Path.Combine(Root, "fx");
            if (!Directory.Exists(root)) yield break;
            foreach (var f in Directory.GetFiles(root, "*.json", SearchOption.AllDirectories).OrderBy(x => x, StringComparer.Ordinal))
                yield return f.Substring(root.Length + 1).Replace('\\', '/').Replace(".json", "");
        }

        [OneTimeSetUp]
        public void StartReport()
        {
            Directory.CreateDirectory(DiffDir);
            File.WriteAllText(ReportPath, ReportHeader);
            reportRows.Clear();
        }

        [OneTimeTearDown]
        public void FinishReport()
        {
            File.AppendAllText(ReportPath, string.Concat(reportRows.OrderBy(row => row.Key, StringComparer.Ordinal).Select(row => row.Value + "\n")));
        }

        public static bool tooFar(Golden.Diff c, Golden.Diff l) =>
            (c.px > ALWAYS_OK && c.frac > MAX_FRACTION) || (l.visible > ALWAYS_OK && l.visibleFrac > MAX_FRACTION);

        [TestCaseSource(nameof(Ids))]
        public void FramesMatchGolden(string id)
        {
            Assert.That(FxRegistry.has(id), $"{id} has golden data but isn't in FxRegistry");
            var gold = JObject.Parse(File.ReadAllText(Golden.jsonPath(Root, id)));
            var make = FxRegistry.all[id];
            var mod = make();
            var meta = mod.meta;
            var ck = new Checks();
            ck.That(meta.size[0] == D(gold["meta"]["size"][0]) && meta.size[1] == D(gold["meta"]["size"][1]), "meta.size");
            ck.That(meta.origin[0] == D(gold["meta"]["origin"][0]) && meta.origin[1] == D(gold["meta"]["origin"][1]), "meta.origin");
            ck.That(meta.fps == D(gold["meta"]["fps"]) && meta.duration == D(gold["meta"]["duration"]) && meta.loop == (bool)gold["meta"]["loop"], "meta fps, duration, loop");
            ck.That(JToken.DeepEquals(JToken.Parse(Json.stringify(Golden.actJson(actTiming(mod)))), gold["act"]), "act timing (windup, recovery, hits, poses)");
            var want = (JObject)gold["variants"];
            var names = Golden.VARIANTS.Where(v => Golden.applies(v, meta)).Select(v => v.name).ToList();
            ck.That(names.SequenceEqual(want.Properties().Select(p => p.Name)), $"variants {string.Join(",", names)}, golden has {string.Join(",", want.Properties().Select(p => p.Name))}");
            int hashFrames = 0, rngFrames = 0, frames = 0;
            var line = "";
            var failed = false;
            foreach (var name in names)
            {
                if (want[name] == null) continue;
                var v = Golden.variant(name);
                var wv = (JObject)want[name];
                var wf = (JArray)wv["frames"];
                var samples = name == "default" ? Golden.sampleFrames(wf.Count) : null;
                var r = Golden.render(make, v, samples);
                ck.That(JToken.DeepEquals(JToken.Parse(Json.stringify(Golden.exact(r.opts))), wv["opts"]) && r.stopAt == I(wv["stopAt"]), $"{name}: options or stop frame");
                ck.That(r.frames.Count == wf.Count, $"{name}: {r.frames.Count} frames, golden has {wf.Count}");
                var first = -1;
                string what = null;
                for (var i = 0; i < Math.Min(r.frames.Count, wf.Count); i++)
                {
                    var s = r.frames[i];
                    var w = wf[i];
                    bool okC = s.c == (string)w["c"], okL = s.l == (string)w["l"], okN = s.rn == (long)w["rn"], okX = s.rx == (uint)(long)w["rx"];
                    frames++;
                    if (!okC || !okL) hashFrames++;
                    if (!okN || !okX) rngFrames++;
                    if (okC && okL && okN && okX || first >= 0) continue;
                    first = i;
                    what = $"{(okC ? "" : " color")}{(okL ? "" : " light")}{(okN ? "" : $" rng count {s.rn} (want {w["rn"]})")}{(okX ? "" : " rng xor")}";
                }
                if (first >= 0) TestContext.WriteLine($"{id} {name}: first frame that isn't bit for bit the same: {first} of {wf.Count}:{what}");
                if (Strict) ck.That(first < 0, $"{id} {name}: first difference at frame {first} of {wf.Count}:{what}");
                if (samples != null) line = comparePng(id, r, samples, wf, ck, ref failed);
            }
            reportRows[id] = $"{id}\t{line}\t{hashFrames}\t{frames}\t{rngFrames}\t{(failed ? 1 : 0)}";
            ck.Done();
        }

        /// <summary>Compares the sampled frames with the golden PNG; returns the worst frame's numbers for the report.</summary>
        private static string comparePng(string id, Golden.Run r, int[] samples, JArray wf, Checks ck, ref bool failed)
        {
            var path = Golden.pngPath(Root, id);
            if (!File.Exists(path))
            {
                ck.That(false, $"{id}: golden image missing ({path})");
                failed = true;
                return "\t\t\t\t\t\t";
            }
            var (pw, ph, px) = Png.decode(File.ReadAllBytes(path));
            if (pw != r.w * samples.Length || ph != r.h * 2)
            {
                ck.That(false, $"{id}: golden image is {pw}x{ph}, want {r.w * samples.Length}x{r.h * 2} ({samples.Length} frames)");
                failed = true;
                return "\t\t\t\t\t\t";
            }
            var bad = new List<string>();
            var diff = new List<(int[] gc, int[] gl, int[] nc, int[] nl)>();
            Golden.Diff wc = default, wl = default;
            var any = false;
            for (var k = 0; k < samples.Length; k++)
            {
                var (gc, gl) = Golden.unstrip(px, r.w, r.h, samples.Length, k);
                var i = samples[k];
                ck.That(Golden.sha1(gc) == (string)wf[i]["c"] && Golden.sha1(gl) == (string)wf[i]["l"], $"{id}: golden image frame {i} doesn't match the golden hashes");
                var (nc, nl) = r.kept[i];
                Golden.Diff c = Golden.diff(gc, nc, false), l = Golden.diff(gl, nl, true);
                if (c.frac > wc.frac || (wc.px == 0 && c.px > 0)) wc = c;
                if (l.visibleFrac > wl.visibleFrac || (wl.px == 0 && l.px > 0)) wl = l;
                if (c.px + l.px > 0) any = true;
                if (tooFar(c, l)) bad.Add($"frame {i}: {c.px} of {c.drawn} color px, {l.visible} of {l.drawn} light px visibly");
                diff.Add((gc, gl, nc, nl));
            }
            var row = $"{wc.frac:0.#####}\t{wc.px}\t{wc.drawn}\t{wl.visibleFrac:0.#####}\t{wl.px}\t{wl.visible}\t{Math.Max(wc.maxDelta, wl.maxDelta)}";
            if (!any) return row;
            var file = writeDiff(id, r.w, r.h, diff);
            if (bad.Count == 0) return row;
            failed = true;
            ck.That(false, $"{id}: differs from the golden image past the tolerance ({string.Join("; ", bad)}); see {file}");
            return row;
        }

        /// <summary>
        /// Golden above, now in the middle, the difference below (red where a pixel differs, ringed so a lone pixel shows),
        /// for color (over a dark backdrop) and then light (its colors, opaque), a column per sampled frame, at 2x.
        /// Returns the path written.
        /// </summary>
        public static string writeDiff(string id, int w, int h, List<(int[] gc, int[] gl, int[] nc, int[] nl)> frames)
        {
            const int Z = 2, GAP = 2;
            const byte BR = 21, BG = 19, BB = 29;
            int cw = w + GAP, W = cw * frames.Count, H = (h + GAP) * 6;
            var img = new byte[W * H * 4];
            for (var i = 0; i < W * H; i++)
            {
                img[i * 4] = 8;
                img[i * 4 + 1] = 8;
                img[i * 4 + 2] = 12;
                img[i * 4 + 3] = 255;
            }
            void set(int x, int y, int r, int g, int b)
            {
                var i = (y * W + x) * 4;
                img[i] = (byte)r;
                img[i + 1] = (byte)g;
                img[i + 2] = (byte)b;
            }
            void color(int[] buf, int col, int band)
            {
                for (var j = 0; j < buf.Length; j++)
                {
                    int c = buf[j], a = (c >> 24) & 255;
                    set(col * cw + j % w, band * (h + GAP) + j / w, (c & 255) * a / 255 + BR * (255 - a) / 255, ((c >> 8) & 255) * a / 255 + BG * (255 - a) / 255, ((c >> 16) & 255) * a / 255 + BB * (255 - a) / 255);
                }
            }
            void light(int[] buf, int col, int band)
            {
                for (var j = 0; j < buf.Length; j++) set(col * cw + j % w, band * (h + GAP) + j / w, buf[j] & 255, (buf[j] >> 8) & 255, (buf[j] >> 16) & 255);
            }
            void diff(int[] a, int[] b, int col, int band)
            {
                for (var j = 0; j < a.Length; j++) set(col * cw + j % w, band * (h + GAP) + j / w, BR, BG, BB);
                for (var j = 0; j < a.Length; j++)
                {
                    if (a[j] == b[j]) continue;
                    int x = j % w, y = j / w;
                    for (var dy = -2; dy <= 2; dy++)
                        for (var dx = -2; dx <= 2; dx++)
                        {
                            int xx = x + dx, yy = y + dy;
                            if (xx < 0 || yy < 0 || xx >= w || yy >= h) continue;
                            if (Math.Max(Math.Abs(dx), Math.Abs(dy)) == 2) set(col * cw + xx, band * (h + GAP) + yy, 120, 20, 20);
                        }
                }
                for (var j = 0; j < a.Length; j++)
                    if (a[j] != b[j]) set(col * cw + j % w, band * (h + GAP) + j / w, 255, 48, 48);
            }
            for (var k = 0; k < frames.Count; k++)
            {
                var (gc, gl, nc, nl) = frames[k];
                color(gc, k, 0);
                color(nc, k, 1);
                diff(gc, nc, k, 2);
                light(gl, k, 3);
                light(nl, k, 4);
                diff(gl, nl, k, 5);
            }
            var big = new byte[W * Z * H * Z * 4];
            for (var y = 0; y < H * Z; y++)
                for (var x = 0; x < W * Z; x++) Buffer.BlockCopy(img, ((y / Z) * W + x / Z) * 4, big, (y * W * Z + x) * 4, 4);
            var file = Path.Combine(DiffDir, id + ".diff.png");
            Directory.CreateDirectory(Path.GetDirectoryName(file));
            File.WriteAllBytes(file, Png.encode(W * Z, H * Z, big));
            return file;
        }

        /// <summary>A new effect is frozen once it looks right, and every golden file belongs to an effect.</summary>
        [Test]
        public void EveryEffectIsFrozen()
        {
            var frozen = new HashSet<string>(Ids());
            var missing = FxRegistry.all.Keys.Where(id => !frozen.Contains(id) || !File.Exists(Golden.pngPath(Root, id))).OrderBy(x => x, StringComparer.Ordinal).ToList();
            var stray = frozen.Where(id => !FxRegistry.has(id)).ToList();
            Assert.That(missing, Is.Empty, "not frozen yet (menu Tools/PixelFx/Freeze New Golden Data, or PFX_FREEZE=missing with the Freeze test)");
            Assert.That(stray, Is.Empty, "golden data without an effect");
        }

        /// <summary>
        /// Writes golden data. PFX_FREEZE: "missing" (the default: effects without golden data), "all" (refreeze everything,
        /// on purpose only), or ids and categories separated by commas. PFX_GOLDEN_OUT: another directory to write to.
        /// </summary>
#if PIXELFX_DOTNET_TESTS
        [NonParallelizable]
#endif
        [Test, Explicit]
        public void Freeze()
        {
            var spec = Environment.GetEnvironmentVariable("PFX_FREEZE");
            var outDir = Environment.GetEnvironmentVariable("PFX_GOLDEN_OUT");
            var root = string.IsNullOrEmpty(outDir) ? Root : Path.GetFullPath(outDir);
            var ids = select(spec, root);
            var lines = new ConcurrentDictionary<string, string>();
#if PIXELFX_DOTNET_TESTS
            // effects keep no shared scratch state, so they freeze in parallel (PFX_TEST_WORKERS, like the test run)
            var w = Environment.GetEnvironmentVariable("PFX_TEST_WORKERS");
            var opts = new System.Threading.Tasks.ParallelOptions { MaxDegreeOfParallelism = int.TryParse(w, out var n) && n > 0 ? n : Environment.ProcessorCount };
            System.Threading.Tasks.Parallel.ForEach(ids, opts, id => lines[id] = freezeOne(id, root));
#else
            foreach (var id in ids) lines[id] = freezeOne(id, root);
#endif
            foreach (var id in ids) TestContext.WriteLine(lines[id]);
            TestContext.WriteLine($"froze {ids.Count} effects into {root}");
        }

        private static string freezeOne(string id, string root)
        {
            var f = Golden.freeze(id, FxRegistry.all[id]);
            Golden.write(f, root);
            return $"{id}: {f.variants} variants, {f.frames} frames";
        }

        internal static List<string> select(string spec, string root)
        {
            var all = FxRegistry.all.Keys.OrderBy(x => x, StringComparer.Ordinal).ToList();
            if (string.IsNullOrEmpty(spec) || spec == "missing") return all.Where(id => !File.Exists(Golden.jsonPath(root, id))).ToList();
            if (spec == "all") return all;
            var parts = spec.Split(',').Select(s => s.Trim()).Where(s => s.Length > 0).ToList();
            return all.Where(id => parts.Any(p => id == p || id.StartsWith(p + "/", StringComparison.Ordinal))).ToList();
        }
    }
}
