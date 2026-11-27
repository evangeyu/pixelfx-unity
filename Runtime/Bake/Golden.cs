// Golden data: what every effect draws, frozen, so a change that moves a pixel is caught. For each effect: every frame of
// every variant as the SHA-1 of the color and light buffers and the count and xor of every Rng.next(), the meta and the act timing. Next to it, a PNG
// of a few frames of the default variant (color above, light below, raw buffer bits as RGBA) for pixel comparisons and
// diff images. Freeze an effect once it looks right; refreeze only on purpose.
// new in C#, not in pixelfx (the variants and the layout follow pixelfx-godot's godot/port/ref.mjs)
using System;
using System.Collections.Generic;
using System.IO;
using System.Security.Cryptography;
using System.Text;
using static PixelFx.Px;

namespace PixelFx
{
    public static class Golden
    {
        /// <summary>A variant every effect is drawn in: options laid over the defaults, and whether it applies.</summary>
        public sealed class Variant
        {
            public string name;
            public Func<Opts> opts;
            public Func<Meta, bool> when;
            public bool stop;
        }

        public static readonly Variant[] VARIANTS =
        {
            new Variant { name = "default", opts = () => new Opts() },
            new Variant { name = "flip", opts = () => new Opts { ["flip"] = true } },
            new Variant { name = "angle", opts = () => new Opts { ["angle"] = 0.5 }, when = m => !isScreen(m) },
            new Variant { name = "pal4", opts = () => new Opts { ["palette"] = new[] { "#141024", "#5a3c8c", "#c8a0f0", "#ffffff" } } },
            new Variant { name = "recolor", opts = () => new Opts { ["palette"] = (string[])PAL.poison.Clone() } },
            new Variant { name = "seed7", opts = () => new Opts { ["seed"] = 7.0 } },
            new Variant { name = "light", opts = () => new Opts { ["light"] = 0.5 } },
            new Variant { name = "stop", opts = () => new Opts(), when = m => m.loop, stop = true },
        };

        /// <summary>How many frames of the default variant go into the PNG, evenly spread from the first to the last.</summary>
        public const int SAMPLES = 16;

        public sealed class FrameSig
        {
            public string c, l;
            public long rn;
            public uint rx;
        }

        public sealed class Run
        {
            public string variant;
            public int w, h, stopAt;
            public Opts opts;
            public readonly List<FrameSig> frames = new List<FrameSig>();
            /// <summary>The raw buffers of the frames asked for (keep), by frame index.</summary>
            public readonly Dictionary<int, (int[] color, int[] light)> kept = new Dictionary<int, (int[], int[])>();
        }

        public static Variant variant(string name) => Array.Find(VARIANTS, v => v.name == name);

        public static bool applies(Variant v, Meta m) => v.when == null || v.when(m);

        public static int frameCount(Meta m, Variant v)
        {
            var n = (int)Math.Max(1, round(m.duration * m.fps) + (m.loop ? 0 : 1));
            return v.stop ? (int)round((m.duration * 0.5 + 0.3) * m.fps) + 1 : n;
        }

        public static int stopAt(Meta m, Variant v) => v.stop ? (int)round(m.duration * 0.5 * m.fps) : -1;

        /// <summary>The frames of the default variant in the PNG.</summary>
        public static int[] sampleFrames(int n)
        {
            var k = Math.Min(n, SAMPLES);
            var o = new int[k];
            for (var i = 0; i < k; i++) o[i] = k == 1 ? 0 : (int)Math.Round((double)i * (n - 1) / (k - 1), MidpointRounding.AwayFromZero);
            return o;
        }

        public static string sha1(int[] buf)
        {
            var bytes = new byte[buf.Length * 4];
            Buffer.BlockCopy(buf, 0, bytes, 0, bytes.Length);
            using (var sha = SHA1.Create())
            {
                var h = sha.ComputeHash(bytes);
                var sb = new StringBuilder(40);
                foreach (var b in h) sb.Append(b.ToString("x2"));
                return sb.ToString();
            }
        }

        /// <summary>
        /// Draw one variant frame by frame, as the game steps an effect: placed at its origin, stepped by 1 / fps from t = 0.
        /// keep: frame indices whose raw buffers to keep.
        /// </summary>
        public static Run render(Func<Effect> make, Variant v, ICollection<int> keep = null)
        {
            var meta = make().meta;
            int W = (int)meta.size[0], H = (int)meta.size[1];
            var r = new Run { variant = v.name, w = W, h = H, opts = v.opts(), stopAt = stopAt(meta, v) };
            var total = frameCount(meta, v);
            var f = createFrame(W, H);
            var wasOn = Rng.traceOn;
            var previousN = Rng.traceN;
            var previousX = Rng.traceX;
            Rng.traceOn = true;
            Rng.traceN = 0;
            Rng.traceX = 0;
            try
            {
                var o = new Opts { ["x"] = meta.origin[0], ["y"] = meta.origin[1] };
                foreach (var kv in v.opts()) o[kv.Key] = kv.Value;
                var inst = createFx(make(), o);
                for (var i = 0; i < total; i++)
                {
                    if (i > 0) inst.update(1 / meta.fps);
                    if (r.stopAt >= 0 && i == r.stopAt) inst.stop();
                    clearFrame(f);
                    inst.draw(f);
                    r.frames.Add(new FrameSig { c = sha1(f.color), l = sha1(f.light), rn = Rng.traceN, rx = Rng.traceX });
                    if (keep != null && keep.Contains(i)) r.kept[i] = ((int[])f.color.Clone(), (int[])f.light.Clone());
                    Rng.traceN = 0;
                    Rng.traceX = 0;
                }
            }
            finally
            {
                Rng.traceOn = wasOn;
                Rng.traceN = previousN;
                Rng.traceX = previousX;
            }
            return r;
        }

        /// <summary>Frames laid out side by side, color above light, each buffer's bits as RGBA bytes.</summary>
        public static byte[] strip(int w, int h, IList<(int[] color, int[] light)> frames)
        {
            int W = w * frames.Count, row = W * 4;
            var px = new byte[row * h * 2];
            for (var k = 0; k < frames.Count; k++)
                for (var y = 0; y < h; y++)
                {
                    Buffer.BlockCopy(frames[k].color, y * w * 4, px, y * row + k * w * 4, w * 4);
                    Buffer.BlockCopy(frames[k].light, y * w * 4, px, (y + h) * row + k * w * 4, w * 4);
                }
            return px;
        }

        /// <summary>Frame k of a strip: its color and light buffers.</summary>
        public static (int[] color, int[] light) unstrip(byte[] px, int w, int h, int count, int k)
        {
            int row = w * count * 4;
            int[] c = new int[w * h], l = new int[w * h];
            for (var y = 0; y < h; y++)
            {
                Buffer.BlockCopy(px, y * row + k * w * 4, c, y * w * 4, w * 4);
                Buffer.BlockCopy(px, (y + h) * row + k * w * 4, l, y * w * 4, w * 4);
            }
            return (c, l);
        }

        /// <summary>How two buffers of one frame differ: pixels that differ, pixels drawn in either, and the largest channel step.</summary>
        public struct Diff
        {
            public int px, drawn, visible, maxDelta;
            /// <summary>The differing pixels as a share of the pixels drawn (0 when nothing differs).</summary>
            public double frac => px == 0 ? 0 : (double)px / Math.Max(1, drawn);
            /// <summary>The visibly differing pixels (a channel off by more than VISIBLE) as a share of the pixels drawn.</summary>
            public double visibleFrac => visible == 0 ? 0 : (double)visible / Math.Max(1, drawn);
        }

        /// <summary>A channel step past this is visible (light buffers are additive glow, where a step of 1 or 2 is not).</summary>
        public const int VISIBLE = 8;

        /// <summary>Compare one frame's buffers (color: drawn means alpha > 0; light: any RGB).</summary>
        public static Diff diff(int[] gold, int[] now, bool light)
        {
            var d = new Diff();
            for (var i = 0; i < gold.Length; i++)
            {
                int a = gold[i], b = now[i];
                var on = light ? ((a | b) & 0xffffff) != 0 : (((uint)a >> 24) | ((uint)b >> 24)) != 0;
                if (on) d.drawn++;
                if (a == b) continue;
                d.px++;
                var m = 0;
                for (var s = 0; s < 32; s += 8) m = Math.Max(m, Math.Abs(((a >> s) & 255) - ((b >> s) & 255)));
                if (m > VISIBLE) d.visible++;
                d.maxDelta = Math.Max(d.maxDelta, m);
            }
            return d;
        }

        public sealed class Frozen
        {
            public string id, json;
            public byte[] png;
            public int variants, frames;
        }

        /// <summary>The golden data of one effect: its json and its PNG.</summary>
        public static Frozen freeze(string id, Func<Effect> make)
        {
            var mod = make();
            var meta = mod.meta;
            var variants = new JsonObj();
            byte[] png = null;
            int nv = 0, nf = 0;
            foreach (var v in VARIANTS)
            {
                if (!applies(v, meta)) continue;
                var samples = v.name == "default" ? sampleFrames(frameCount(meta, v)) : null;
                var r = render(make, v, samples);
                var frames = new List<object>(r.frames.Count);
                foreach (var s in r.frames) frames.Add(new JsonObj { { "c", s.c }, { "l", s.l }, { "rn", s.rn }, { "rx", (long)s.rx } });
                variants[v.name] = new JsonObj { { "w", r.w }, { "h", r.h }, { "opts", exact(r.opts) }, { "stopAt", r.stopAt }, { "frames", frames } };
                if (samples != null)
                {
                    var shots = new List<(int[], int[])>();
                    foreach (var i in samples) shots.Add(r.kept[i]);
                    png = Png.encode(r.w * samples.Length, r.h * 2, strip(r.w, r.h, shots));
                }
                nv++;
                nf += r.frames.Count;
            }
            var json = new JsonObj
            {
                { "id", id },
                { "meta", exact(new JsonObj { { "size", meta.size }, { "origin", meta.origin }, { "fps", meta.fps }, { "duration", meta.duration }, { "loop", meta.loop } }) },
                { "act", actJson(actTiming(mod)) },
                { "variants", variants },
            };
            return new Frozen { id = id, json = Json.stringify(json), png = png, variants = nv, frames = nf };
        }

        public static string jsonPath(string root, string id) => Path.Combine(root, "fx", id + ".json");
        public static string pngPath(string root, string id) => Path.Combine(root, "fx", id + ".png");

        /// <summary>Write an effect's golden json and PNG under root (a package's Tests/Golden).</summary>
        public static void write(Frozen f, string root)
        {
            var j = jsonPath(root, f.id);
            Directory.CreateDirectory(Path.GetDirectoryName(j));
            File.WriteAllText(j, f.json);
            File.WriteAllBytes(pngPath(root, f.id), f.png);
        }

        /// <summary>The act timing as the golden json keeps it (exact numbers), or null.</summary>
        public static object actJson(ActTiming a)
        {
            if (a == null) return null;
            var hits = new List<object>();
            foreach (var h in a.hits)
            {
                var o = new JsonObj { { "t", h.t }, { "freeze", h.freeze }, { "shake", h.shake }, { "amp", h.amp }, { "push", h.push } };
                if (h.skin != null) o["skin"] = h.skin;
                else if (h.clearSkin) o["skin"] = null;
                if (h.at.HasValue) o["at"] = h.at.Value;
                hits.Add(o);
            }
            var poses = new List<object>();
            foreach (var k in a.poses)
            {
                var q = new JsonObj();
                foreach (var kv in k.pose)
                    if (kv.Value != null) q[kv.Key] = kv.Value;
                poses.Add(new JsonObj { { "t", k.t }, { "how", k.how }, { "pose", q } });
            }
            return exact(new JsonObj { { "windup", a.windup }, { "recovery", a.recovery }, { "onBody", a.onBody }, { "targets", a.targets }, { "hits", hits }, { "poses", poses } });
        }

        /// <summary>A number that isn't a safe integer as its exact bytes, { "$d": "&lt;little-endian hex&gt;" }; the rest as is.</summary>
        public static object exact(object v)
        {
            switch (v)
            {
                case double d:
                    if (Math.Floor(d) == d && Math.Abs(d) <= 9007199254740991) return d;
                    var b = BitConverter.GetBytes(d);
                    if (!BitConverter.IsLittleEndian) Array.Reverse(b);
                    var sb = new StringBuilder(16);
                    foreach (var x in b) sb.Append(x.ToString("x2"));
                    return new JsonObj { { "$d", sb.ToString() } };
                case string _:
                case bool _:
                case null:
                    return v;
                case JsonObj jo:
                {
                    var o = new JsonObj();
                    foreach (var kv in jo) o[kv.Key] = exact(kv.Value);
                    return o;
                }
                case IDictionary<string, object> dict:
                {
                    var o = new JsonObj();
                    foreach (var kv in dict) o[kv.Key] = exact(kv.Value);
                    return o;
                }
                case System.Collections.IEnumerable list:
                {
                    var o = new List<object>();
                    foreach (var x in list) o.Add(exact(x));
                    return o;
                }
                default: return v;
            }
        }
    }
}
