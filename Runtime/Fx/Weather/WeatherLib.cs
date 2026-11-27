// Helpers shared by the weather loops. Weather fills its whole canvas edge to edge, so: clip() keeps every pixel
// and every bit of light inside the canvas; pass() is a fast per-pixel shader over the canvas; field() bakes a
// tiling noise that scrolls a whole tile a loop; trips() rains particles that fall a whole number of times a
// loop, somewhere new each time; tree() is a branching lightning path. All of it is a pure function of t.
// The noise bake and the branching bolt are adapted from Sprite Fusion's open-source fog and lightning
// (https://www.spritefusion.com/pixel-art-vfx/fog), MIT License, Copyright (c) 2026 Hugo Duprez.
// All of it is ported.
// port-of: src/fx/weather/_lib.js@717277559cd687a9af0631e83bc9045ff1d5121d
using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using static PixelFx.Px;

namespace PixelFx.Effects
{
    /// <summary>The canvas in local coordinates: x0 &lt;= x &lt; x1, y0 &lt;= y &lt; y1.</summary>
    public struct WBox
    {
        public double x0, y0, x1, y1, w, h;
    }

    /// <summary>
    /// A painter that draws only inside the effect's canvas: the same API, with color, blends and light outside it
    /// dropped. Exact under the painter's flip and rotation. JS makes it with Object.create(p), so it reads p's
    /// state; here it copies p's placement and shares its buffers, and hands every write that passes to p.
    /// </summary>
    public sealed class ClipPainter : Painter
    {
        private readonly Painter inner;
        private readonly WBox B;
        private readonly bool fast;
        private readonly int sx0, sx1, sy0, sy1;

        public ClipPainter(Painter p, Meta meta) : base(p.frame)
        {
            inner = p;
            w = p.w; h = p.h; ox = p.ox; oy = p.oy; C = p.C; L = p.L;
            tx = p.tx; ty = p.ty; fx = p.fx; cs = p.cs; sn = p.sn;
            fade = p.fade; lightK = p.lightK; layer = p.layer;
            B = WeatherLib.box(meta);
            fast = p.sn == 0;
            if (fast)
            {
                double a = p.toX(B.x0, 0), b = p.toX(B.x1, 0);
                sx0 = (int)round(Math.Min(a, b));
                sx1 = (int)round(Math.Max(a, b));
                sy0 = (int)round(p.toY(0, B.y0));
                sy1 = (int)round(p.toY(0, B.y1));
            }
        }

        private bool ok(int sx, int sy)
        {
            if (fast) return sx >= sx0 && sx < sx1 && sy >= sy0 && sy < sy1;
            double lx = inner.fromX(sx + 0.5, sy + 0.5), ly = inner.fromY(sx + 0.5, sy + 0.5);
            return lx >= B.x0 && lx < B.x1 && ly >= B.y0 && ly < B.y1;
        }

        public override void put(int sx, int sy, int c, double a = 1)
        {
            if (ok(sx, sy)) inner.put(sx, sy, c, a);
        }

        public override void add(int sx, int sy, int c, double k = 1)
        {
            if (ok(sx, sy)) inner.add(sx, sy, c, k);
        }

        public override void blendPx(int sx, int sy, int c, double a)
        {
            if (ok(sx, sy)) inner.blendPx(sx, sy, c, a);
        }

        // the painter's glow, with its box cut to the canvas first (big soft lights stay cheap)
        public override void glow(double x, double y, double r, int c, double k = 0.5)
        {
            if (r < 1 || k <= 0.004) return;
            double x0 = Math.Max(B.x0, Math.Floor(x - r)), x1 = Math.Min(B.x1 - 1, Math.Ceiling(x + r));
            double y0 = Math.Max(B.y0, Math.Floor(y - r)), y1 = Math.Min(B.y1 - 1, Math.Ceiling(y + r));
            for (var py = y0; py <= y1; py++)
            {
                var dy = (py + 0.5 - y) / r;
                for (var px = x0; px <= x1; px++)
                {
                    double dx = (px + 0.5 - x) / r, d = dx * dx + dy * dy;
                    if (d >= 1) continue;
                    var f = 1 - Math.Sqrt(d);
                    light(px, py, c, f * f * k);
                }
            }
        }
    }

    /// <summary>What a pass() callback writes: c (color), a (alpha: dithered, or blended when b is 1), l / k (light).</summary>
    public sealed class PassOut
    {
        public int c, b, l;
        public double a = 1, k;
    }

    /// <summary>One canvas row for rows(): per column i = x - box.x0.</summary>
    public sealed class WRow
    {
        public int w;
        public int[] c, l;
        public double[] a, k;
        public byte[] b;
    }

    /// <summary>A baked tiling noise: w x h cells.</summary>
    public sealed class WField
    {
        public int w, h;
        public double[] d;
    }

    /// <summary>A branch of a lightning tree: its points, its width (1 the trunk), how deep a fork it is.</summary>
    public sealed class WBranch
    {
        public List<double[]> pts;
        public double w;
        public int depth;
    }

    /// <summary>The colors splash() and crown() use.</summary>
    public struct SplashInk
    {
        public int hot, cool, white;
    }

    public static class WeatherLib
    {
        private static readonly double[] BAYER = MakeBayer();
        [ThreadStatic] private static PassOut passOut;
        [ThreadStatic] private static WRow rowBuffer;
        private static readonly ConcurrentDictionary<string, WField> FIELDS = new ConcurrentDictionary<string, WField>();

        private static double[] MakeBayer()
        {
            var v = new[] { 0, 8, 2, 10, 12, 4, 14, 6, 3, 11, 1, 9, 15, 7, 13, 5 };
            var o = new double[16];
            for (var i = 0; i < 16; i++) o[i] = (v[i] + 0.5) / 16;
            return o;
        }

        public static WBox box(Meta meta)
        {
            double W = meta.size[0], H = meta.size[1], OX = meta.origin[0], OY = meta.origin[1];
            return new WBox { x0 = -OX, y0 = -OY, x1 = W - OX, y1 = H - OY, w = W, h = H };
        }

        public static ClipPainter clip(Painter p, Meta meta) => new ClipPainter(p, meta);

        // JS's per-channel blend and light add, straight into the frame's buffers
        private static int blendInto(int d, int c, double a)
        {
            double da = (double)((uint)d >> 24) / 255, oa = a + da * (1 - a), k = a / oa, j = 1 - k;
            var r = i32((c & 255) * k + (d & 255) * j) & 255;
            var g = i32(((int)((uint)c >> 8) & 255) * k + ((int)((uint)d >> 8) & 255) * j) & 255;
            var b = i32(((int)((uint)c >> 16) & 255) * k + ((int)((uint)d >> 16) & 255) * j) & 255;
            return ((i32(oa * 255) & 255) << 24) | (b << 16) | (g << 8) | r;
        }

        private static int addInto(int d, int c, double k)
        {
            var r = i32(Math.Min(255, (d & 255) + (c & 255) * k));
            var g = i32(Math.Min(255, ((int)((uint)d >> 8) & 255) + ((int)((uint)c >> 8) & 255) * k));
            var b = i32(Math.Min(255, ((int)((uint)d >> 16) & 255) + ((int)((uint)c >> 16) & 255) * k));
            return unchecked((255 << 24) | (b << 16) | (g << 8) | r);
        }

        /// <summary>
        /// A per-pixel shader over the canvas rows y0..y1 (local, clipped to the canvas), much faster than p.shade for
        /// whole-sky passes. fn(x, y, out) sets out.c (color) with out.a (alpha: dithered, or truly blended when out.b
        /// is 1), and out.l / out.k (light color and amount). x, y are pixel centers. Falls back to a clipped painter when rotated.
        /// </summary>
        public static void pass(Painter p, Meta meta, double y0, double y1, Action<double, double, PassOut> fn)
        {
            var B = box(meta);
            var o = passOut ??= new PassOut();
            y0 = Math.Max(B.y0, Math.Floor(y0));
            y1 = Math.Min(B.y1 - 1, Math.Ceiling(y1));
            if (y0 > y1) return;
            if (p.sn != 0)
            {
                var q = clip(p, meta);
                for (var y = y0; y <= y1; y++)
                    for (var x = B.x0; x < B.x1; x++)
                    {
                        o.c = 0; o.a = 1; o.b = 0; o.l = 0; o.k = 0;
                        fn(x + 0.5, y + 0.5, o);
                        if (o.c != 0)
                        {
                            if (o.b != 0) q.blend(x, y, o.c, o.a);
                            else q.dot(x, y, o.c, o.a);
                        }
                        if (o.k > 0) q.light(x, y, o.l != 0 ? o.l : o.c, o.k);
                    }
                return;
            }
            int[] C = p.C, L = p.L;
            int W = p.w;
            double fade = p.fade, lk = p.lightK * fade, fx = p.fx, tx = p.tx;
            for (var y = y0; y <= y1; y++)
            {
                int sy = (int)Math.Floor(p.ty + y + 0.5), ry = sy - p.oy;
                if (ry < 0 || ry >= p.h) continue;
                int row = ry * W, by = (sy & 3) << 2;
                var sxf = tx + (B.x0 + 0.5) * fx;
                for (var x = B.x0; x < B.x1; x++, sxf += fx)
                {
                    int sx = (int)Math.Floor(sxf), rx = sx - p.ox;
                    if (rx < 0 || rx >= W) continue;
                    o.c = 0; o.a = 1; o.b = 0; o.l = 0; o.k = 0;
                    fn(x + 0.5, y + 0.5, o);
                    var i = row + rx;
                    if (o.c != 0)
                    {
                        var a = o.a * fade;
                        if (o.b != 0)
                        {
                            if (a > 0.004) C[i] = blendInto(C[i], o.c, a);
                        }
                        else if (a >= 1 || a > BAYER[by | (sx & 3)]) C[i] = o.c;
                    }
                    if (o.k > 0)
                    {
                        var k = o.k * lk;
                        if (k > 0.004) L[i] = addInto(L[i], o.l != 0 ? o.l : o.c, k);
                    }
                }
            }
        }

        /// <summary>
        /// The fastest whole-sky shader: fn(y, R) fills one canvas row at a time (y the row's pixel center), writing
        /// R.c[i] (color, 0 for none), R.a[i] (alpha, default 1), R.b[i] (1: blend, 0: dither), R.l[i] / R.k[i] (light
        /// color and amount) for column i = x - box.x0. R.l is not cleared between rows, as in JS.
        /// </summary>
        public static void rows(Painter p, Meta meta, double y0, double y1, Action<double, WRow> fn)
        {
            var B = box(meta);
            var w = (int)B.w;
            var R = rowBuffer ??= new WRow();
            if (R.w != w)
            {
                R.w = w;
                R.c = new int[w];
                R.a = new double[w];
                R.b = new byte[w];
                R.l = new int[w];
                R.k = new double[w];
            }
            y0 = Math.Max(B.y0, Math.Floor(y0));
            y1 = Math.Min(B.y1 - 1, Math.Ceiling(y1));
            var rot = p.sn != 0;
            var q = rot ? clip(p, meta) : null;
            int[] C = p.C, L = p.L;
            int W = p.w;
            double fade = p.fade, lk = p.lightK * fade, fx = p.fx;
            for (var y = y0; y <= y1; y++)
            {
                Array.Clear(R.c, 0, w);
                Array.Clear(R.k, 0, w);
                for (var i = 0; i < w; i++) R.a[i] = 1;
                Array.Clear(R.b, 0, w);
                fn(y + 0.5, R);
                if (rot)
                {
                    for (var i = 0; i < w; i++)
                    {
                        if (R.c[i] != 0)
                        {
                            if (R.b[i] != 0) q.blend(B.x0 + i, y, R.c[i], R.a[i]);
                            else q.dot(B.x0 + i, y, R.c[i], R.a[i]);
                        }
                        if (R.k[i] > 0) q.light(B.x0 + i, y, R.l[i] != 0 ? R.l[i] : R.c[i], R.k[i]);
                    }
                    continue;
                }
                int sy = (int)Math.Floor(p.ty + y + 0.5), ry = sy - p.oy;
                if (ry < 0 || ry >= p.h) continue;
                int row = ry * W, by = (sy & 3) << 2;
                var sxf = p.tx + (B.x0 + 0.5) * fx;
                for (var i = 0; i < w; i++, sxf += fx)
                {
                    int c = R.c[i];
                    double kk = R.k[i];
                    if (c == 0 && !(kk > 0)) continue;
                    int sx = (int)Math.Floor(sxf), rx = sx - p.ox;
                    if (rx < 0 || rx >= W) continue;
                    var j = row + rx;
                    if (c != 0)
                    {
                        var a = R.a[i] * fade;
                        if (R.b[i] != 0)
                        {
                            if (a > 0.004) C[j] = blendInto(C[j], c, a);
                        }
                        else if (a >= 1 || a > BAYER[by | (sx & 3)]) C[j] = c;
                    }
                    if (kk > 0)
                    {
                        var k = kk * lk;
                        if (k > 0.004) L[j] = addInto(L[j], R.l[i] != 0 ? R.l[i] : c, k);
                    }
                }
            }
        }

        /// <summary>Ordered-dither threshold of a local pixel (0..1): `a > bayer(x, y)` draws it.</summary>
        public static double bayer(double x, double y) => BAYER[((i32(Math.Floor(y)) & 3) << 2) | (i32(Math.Floor(x)) & 3)];

        /// <summary>
        /// A baked fractal noise that tiles: w x h cells (powers of two), octaves of `cells` lattice squares across.
        /// Values 0..1, mostly near 0.5. Scroll it a whole number of tiles a loop and the loop has no seam.
        /// </summary>
        public static WField field(double seed, int w = 256, int h = 128, int[] cells = null)
        {
            cells ??= new[] { 4, 8, 16, 32 };
            var key = jsNum(seed) + "|" + w + "|" + h + "|" + string.Join(",", cells);
            if (FIELDS.TryGetValue(key, out var F)) return F;
            var d = new double[w * h];
            double amp = 0.5, total = 0;
            foreach (var n in cells)
            {
                double cs = (double)w / n, nrows = Math.Max(1, round(h / cs));
                double at(double a, double b) => rand(wrap(a, n), wrap(b, nrows), seed, n);
                for (var y = 0; y < h; y++)
                    for (var x = 0; x < w; x++)
                    {
                        double gx = x / cs, gy = ((double)y / h) * nrows, ix = Math.Floor(gx), iy = Math.Floor(gy), u = gx - ix, v = gy - iy;
                        double su = u * u * (3 - 2 * u), sv = v * v * (3 - 2 * v);
                        double top = at(ix, iy) + (at(ix + 1, iy) - at(ix, iy)) * su, bot = at(ix, iy + 1) + (at(ix + 1, iy + 1) - at(ix, iy + 1)) * su;
                        d[y * w + x] = (d[y * w + x] + (top + (bot - top) * sv) * amp);
                    }
                total += amp;
                amp *= 0.5;
            }
            for (var i = 0; i < d.Length; i++) d[i] = (d[i] / total);
            return FIELDS.GetOrAdd(key, new WField { w = w, h = h, d = d });
        }

        // the seed as JS prints it in the cache key: only its identity matters
        private static string jsNum(double v) => v.ToString("R", System.Globalization.CultureInfo.InvariantCulture);

        /// <summary>A field at (u, v) in its own cells, wrapping, smooth between cells.</summary>
        public static double sample(WField F, double u, double v)
        {
            double x = Math.Floor(u), y = Math.Floor(v), fx = u - x, fy = v - y;
            int m = F.w - 1, n = F.h - 1;
            var D = F.d;
            int x0 = i32(x) & m, x1 = i32(x + 1) & m, y0 = (i32(y) & n) * F.w, y1 = (i32(y + 1) & n) * F.w;
            double a = D[y0 + x0], b = D[y0 + x1], c = D[y1 + x0], e = D[y1 + x1];
            return a + (b - a) * fx + (c - a + (a - b - c + e) * fx) * fy;
        }

        /// <summary>
        /// Falling particles for a loop of D seconds: n slots, each falling m times a loop (m whole, from m0 to m1), each
        /// fall somewhere new. fn(u, k, m, i): u 0..1 through the current fall, k its number (wrap(k, m) names it: use
        /// rand(seed, i, wrap(k, m), ...) for its own randoms, the same every loop), m, the slot i. A fall lasts D / m s.
        /// </summary>
        public static void trips(double t, double D, int n, double seed, double m0, double m1, Action<double, double, double, int> fn)
        {
            for (var i = 0; i < n; i++)
            {
                double m = m0 + Math.Floor(rand(seed, i, 72) * (m1 - m0 + 1)), s = (t / D) * m + rand(seed, i, 71), k = Math.Floor(s);
                fn(s - k, k, m, i);
            }
        }

        /// <summary>
        /// A branching lightning path from (x0, y0) to (x1, y1): midpoint displacement down to ~3 px segments, with
        /// forks (and forks of forks) peeling off. The trunk first with w = 1, forks thinner (w &lt; 1). R is an Rng.
        /// </summary>
        public static List<WBranch> tree(Rng R, double x0, double y0, double x1, double y1, double jag = 0.3, double forks = 0.4, double w = 1, int depth = 0)
        {
            var output = new List<WBranch>();
            var L = hypot(x1 - x0, y1 - y0);
            var pts = new List<double[]> { new[] { x0, y0 }, new[] { x1, y1 } };
            var off = L * jag;
            while (pts.Count < 2 + L / 3)
            {
                var nxt = new List<double[]> { pts[0] };
                for (var i = 0; i < pts.Count - 1; i++)
                {
                    double ax = pts[i][0], ay = pts[i][1], bx = pts[i + 1][0], by = pts[i + 1][1], l = orOne(hypot(bx - ax, by - ay)), o = R.range(-off, off);
                    nxt.Add(new[] { (ax + bx) / 2 + (-(by - ay) / l) * o, (ay + by) / 2 + ((bx - ax) / l) * o });
                    nxt.Add(new[] { bx, by });
                }
                pts = nxt;
                off *= 0.52;
            }
            output.Add(new WBranch { pts = pts, w = w, depth = depth });
            if (depth < 2)
                for (var i = 2; i < pts.Count - 3; i++)
                    if (R.chance(forks / (1 + depth) / Math.Max(4, pts.Count / 6.0)))
                    {
                        double ax = pts[i][0], ay = pts[i][1];
                        var bp = pts[Math.Min(pts.Count - 1, i + 3)];
                        double a = Math.Atan2(bp[1] - ay, bp[0] - ax) + R.sign() * R.range(0.35, 0.95), l = (L - ((double)i / pts.Count) * L) * R.range(0.25, 0.55);
                        output.AddRange(tree(R, ax, ay, ax + cos(a) * l, ay + sin(a) * l, jag * 1.1, forks, w * 0.55, depth + 1));
                    }
            return output;
        }

        /// <summary>Whole cycles per loop: a sine with c full turns in D seconds, phase ph (radians). Seamless by construction.</summary>
        public static double wave(double t, double D, double c, double ph = 0) => sin((TAU * c * t) / D + ph);

        /// <summary>
        /// A raindrop's splash on the floor, age seconds after it lands at (x, z): a white crown for a frame or two, a
        /// flat ring spreading (its near arc brighter), and droplets thrown up that fall back. size 0..1 (far to near),
        /// h a number unique to this drop. Adapted from Sprite Fusion's rain.
        /// </summary>
        public static void splash(Painter q, double x, double z, double age, double size, SplashInk c, double h)
        {
            double L = 0.3 + 0.12 * size, u = age / L;
            if (u >= 1) return;
            if (age < 0.07)
            {
                q.px(x, z - 1, c.hot);
                if (size > 0.3)
                {
                    q.px(x - 1, z - 1 - (age > 0.035 ? 1 : 0), c.hot);
                    q.px(x + 1, z - 1 - (age > 0.035 ? 1 : 0), c.hot);
                }
                if (size > 0.65 && age > 0.03)
                {
                    q.px(x - 2, z - 2, c.cool);
                    q.px(x + 2, z - 2, c.cool);
                }
            }
            double rx = 1 + (1.2 + 3.6 * size) * Math.Sqrt(u), ry = Math.Max(0.5, rx * 0.26), n = Math.Ceiling(rx * 6.5);
            for (var j = 0; j < n; j++)
            {
                double a = (j / n) * TAU, s = sin(a);
                if (s < -0.25) continue;
                q.dot(x + cos(a) * rx, z + s * ry, u < 0.3 && s > 0 ? c.hot : c.cool, u < 0.45 ? (s > 0.2 ? 1 : 0.7) : (1 - u) * 1.6 * (s > 0.2 ? 1 : 0.6));
            }
            var nd = size > 0.55 ? 3 : 2;
            var H = Math.Floor(h * 1e6);
            for (var d = 0; d < nd; d++)
            {
                double vx = (rand(H, d, 1) - 0.5) * 2 * (25 + 35 * size), vy = -(55 + rand(H, d, 2) * 70 * (0.5 + size)), y = z - 1 + vy * age + 475 * age * age;
                if (y > z - 0.5 || age > 0.34) continue;
                var xx = x + vx * age;
                q.px(xx, y, age < 0.12 ? c.hot : c.cool);
                if (vy + 950 * age < -40) q.dot(xx - vx * 0.012, y + 1, c.cool, 0.7);
            }
        }

        /// <summary>
        /// A crisp splash on a floor line, age seconds after a drop lands at (x, z): a crown for a few frames (a white
        /// point, two arms rising), then a flat dash that spreads and breaks into two end dashes, and a droplet or two
        /// arcing up and back. Solid pixels only (no dither), so a line of them stays clean. size 0..1, h a number
        /// unique to the drop. Returns false once it's over.
        /// </summary>
        public static bool crown(Painter q, double x, double z, double age, double size, SplashInk c, double h)
        {
            double L = 0.22 + 0.14 * size, u = age / L, X = round(x), Z = round(z);
            if (u >= 1) return false;
            if (age < 0.1)
            {
                var up = age < 0.033 ? 1 : age < 0.067 ? 2 : 2 + (size > 0.5 ? 1 : 0);
                q.px(X, Z - 1, age < 0.05 ? c.white : c.hot);
                for (var d = 1; d <= Math.Min(up, size > 0.5 ? 3 : 1); d++)
                {
                    q.px(X - d, Z - 1 - (d > 1 ? d - 1 : 0), d == 1 ? c.hot : c.cool);
                    q.px(X + d, Z - 1 - (d > 1 ? d - 1 : 0), d == 1 ? c.hot : c.cool);
                }
            }
            if (u > 0.15)
            {
                var w = round(1 + (1.5 + 3.5 * size) * Math.Sqrt(u));
                var gap = u > 0.55 ? Math.Max(0, w - 2) : -1;
                for (var d = -w; d <= w; d++)
                    if (Math.Abs(d) > gap) q.px(X + d, Z, Math.Abs(d) >= w - 1 && u < 0.6 ? c.hot : c.cool);
            }
            var nd = size > 0.5 ? 2 : 1;
            var H = Math.Floor(h * 1e6);
            for (var d = 0; d < nd; d++)
            {
                double vx = (rand(H, d, 1) - 0.5) * 2 * (20 + 30 * size), vy = -(50 + rand(H, d, 2) * 60 * (0.4 + size)), y = Z - 1 + vy * age + 475 * age * age;
                if (y < Z - 0.5 && age < 0.3) q.px(x + vx * age, y, age < 0.1 ? c.white : c.hot);
            }
            return true;
        }
    }
}
