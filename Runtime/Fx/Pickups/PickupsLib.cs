// Helpers for the pickups: a scratch layer to build outlined sprites in, floor shadows, twinkles and bobs.
// port-of: src/fx/pickups/_lib.js@15cb3479fd36d1700b4f987ee11cbe4123e9895d
using System;
using System.Collections.Generic;
using static PixelFx.Px;

namespace PixelFx.Effects
{
    public sealed class Layer
    {
        public readonly Frame f;
        public readonly Painter q;
        public readonly int[] tmp;
        private int _ox;
        private int _oy;
        public int ox => _ox;
        public int oy => _oy;

        public Layer(int w = 64, int h = 64)
        {
            f = new Frame(w, h);
            q = new Painter(f);
            tmp = new int[w * h];
        }

        public Painter begin(double x0, double y0)
        {
            _ox = (int)Math.Floor(x0);
            _oy = (int)Math.Floor(y0);
            Array.Clear(f.color, 0, f.color.Length);
            Array.Clear(f.light, 0, f.light.Length);
            return q.reset().place(-_ox, -_oy);
        }

        public int idx(double x, double y)
        {
            int i = (int)Math.Floor(x) - _ox, j = (int)Math.Floor(y) - _oy;
            return i < 0 || j < 0 || i >= f.w || j >= f.h ? -1 : j * f.w + i;
        }

        public int get(double x, double y)
        {
            int i = idx(x, y);
            return i < 0 ? 0 : f.color[i];
        }

        public void set(double x, double y, int c)
        {
            int i = idx(x, y);
            if (i >= 0) f.color[i] = c;
        }

        public void fill(double x0, double y0, double x1, double y1, Func<double, double, int> fn)
        {
            int xs = (int)Math.Floor(x0), ys = (int)Math.Floor(y0);
            for (var y = ys; y <= y1; y++)
                for (var x = xs; x <= x1; x++)
                {
                    int c = fn(x + 0.5, y + 0.5);
                    if (c != 0) set(x, y, c);
                }
        }

        public Layer outline(int c, bool corners = false)
        {
            int[] C = f.color, T = tmp;
            int w = f.w, h = f.h;
            Array.Clear(T, 0, T.Length);
            for (var j = 0; j < h; j++)
                for (var i = 0; i < w; i++)
                {
                    int k = j * w + i;
                    if (C[k] != 0) continue;
                    bool n = (i > 0 && C[k - 1] != 0) || (i < w - 1 && C[k + 1] != 0) || (j > 0 && C[k - w] != 0) || (j < h - 1 && C[k + w] != 0);
                    if (!n && corners)
                        n = (i > 0 && j > 0 && C[k - w - 1] != 0) || (i < w - 1 && j > 0 && C[k - w + 1] != 0) || (i > 0 && j < h - 1 && C[k + w - 1] != 0) || (i < w - 1 && j < h - 1 && C[k + w + 1] != 0);
                    if (n) T[k] = c;
                }
            for (var k = 0; k < w * h; k++) if (T[k] != 0) C[k] = T[k];
            return this;
        }

        public Layer outline(Func<int, int, int, int> c, bool corners = false)
        {
            int[] C = f.color, T = tmp;
            int w = f.w, h = f.h;
            Array.Clear(T, 0, T.Length);
            for (var j = 0; j < h; j++)
                for (var i = 0; i < w; i++)
                {
                    int k = j * w + i;
                    if (C[k] != 0) continue;
                    int n = (i > 0 && C[k - 1] != 0 ? C[k - 1] : i < w - 1 && C[k + 1] != 0 ? C[k + 1] : j > 0 && C[k - w] != 0 ? C[k - w] : j < h - 1 && C[k + w] != 0 ? C[k + w] : 0);
                    if (n == 0 && corners)
                        n = (i > 0 && j > 0 && C[k - w - 1] != 0 ? C[k - w - 1] : i < w - 1 && j > 0 && C[k - w + 1] != 0 ? C[k - w + 1] : i > 0 && j < h - 1 && C[k + w - 1] != 0 ? C[k + w - 1] : i < w - 1 && j < h - 1 && C[k + w + 1] != 0 ? C[k + w + 1] : 0);
                    if (n != 0) T[k] = c(i + _ox, j + _oy, n);
                }
            for (var k = 0; k < w * h; k++) if (T[k] != 0) C[k] = T[k];
            return this;
        }

        public Layer map(Func<int, int, int, int> fn)
        {
            int[] C = f.color;
            for (var k = 0; k < C.Length; k++)
                if (C[k] != 0)
                {
                    int nc = fn((k % f.w) + _ox, (k / f.w) + _oy, C[k]);
                    if (nc != 0) C[k] = nc;
                }
            return this;
        }

        public Layer draw(Painter p, double dx = 0, double dy = 0, double a = 1, (double x0, double x1)? clip = null)
        {
            int[] C = f.color;
            for (var k = 0; k < C.Length; k++)
            {
                if (C[k] == 0) continue;
                double x = (k % f.w) + _ox + dx;
                if (clip.HasValue && (x < clip.Value.x0 || x >= clip.Value.x1)) continue;
                p.dot(x, (k / f.w) + _oy + dy, C[k], a);
            }
            return this;
        }
    }

    public sealed class GemPlane
    {
        public double[] n;
        public double d;
        public int kind;
    }

    public sealed class GemSolid
    {
        public List<GemPlane> planes;
        public double r, top, bottom;
    }

    public static class PickupsLib
    {
        private static readonly int SHADOW = hex("#100e17");
        private static readonly int INK = hex("#0b0814");
        private static readonly double[][] GEMLET_NORMALS =
        {
            new[] { 0.0, -1.0 }, new[] { -0.7, -0.7 }, new[] { 0.7, -0.7 },
            new[] { -0.6, 0.8 }, new[] { 0.0, 1.0 }, new[] { 0.6, 0.8 },
        };

        public static int[] fit(IReadOnlyList<int> palette, int n = 8)
        {
            var r = palette;
            if (r == null || r.Count == 0)
            {
                var empty = new int[n];
                Array.Fill(empty, WHITE);
                return empty;
            }
            if (r.Count >= n - 1)
            {
                var arr = new int[Math.Max(r.Count, n)];
                for (var i = 0; i < r.Count; i++) arr[i] = r[i];
                for (var i = r.Count; i < n; i++) arr[i] = r[r.Count - 1];
                return arr;
            }
            var @out = new int[n];
            for (var i = 0; i < n; i++) @out[i] = r[roundi((double)(i * (r.Count - 1)) / (n - 1))];
            return @out;
        }

        public static void shadow(Painter p, double x, double rx, double k = 1)
        {
            if (rx < 1) return;
            for (var row = 0; row < 2; row++)
            {
                double w = rx - row * 2;
                int x1 = (int)Math.Ceiling(x + w);
                for (var i = (int)Math.Floor(x - w); i < x1; i++)
                {
                    double e = Math.Abs(i + 0.5 - x) / w;
                    if (e <= 1) p.dot(i, row, SHADOW, row != 0 ? k : k * (e < 0.8 ? 1 : 0.5));
                }
            }
        }

        public static void twinkle(Painter p, double x, double y, double s, int c, int mid = 0, int? core = null)
        {
            int cc = core ?? WHITE;
            if (mid == 0) mid = c;
            int si = roundi(s);
            if (si <= 0) return;
            for (var d = 1; d <= si - 1; d++)
            {
                int k = d < si / 2.0 ? mid : c;
                p.px(x + d, y, k); p.px(x - d, y, k); p.px(x, y + d, k); p.px(x, y - d, k);
            }
            if (si >= 4)
            {
                p.px(x + 1, y + 1, c); p.px(x - 1, y - 1, c); p.px(x + 1, y - 1, c); p.px(x - 1, y + 1, c);
            }
            p.px(x, y, cc);
        }

        public static double bob(double ph, double amp, double n = 1, double off = 0) =>
            -amp * sin((ph * n + off) * TAU);

        public static void pillow(Layer L, double x0, double y0, double x1, double y1, Func<double, double, double> sdf, Func<double, double, double, double, int> color, double bevel = 3, double[] light = null, Func<double, double, bool> clip = null)
        {
            light ??= new[] { -0.5, -0.6, 0.62 };
            L.fill(x0, y0, x1, y1, (x, y) =>
            {
                double d = sdf(x, y);
                if (d > 0 || (clip != null && clip(x, y))) return 0;
                double e = -d;
                double gx = sdf(x + 0.5, y) - sdf(x - 0.5, y), gy = sdf(x, y + 0.5) - sdf(x, y - 0.5);
                double gl = hypot(gx, gy);
                if (gl == 0) gl = 1;
                gx /= gl; gy /= gl;
                double k = Math.Max(0, 1 - e / bevel) * 1.25, sn = sin(k), cs = cos(k);
                return color(gx * sn * light[0] + gy * sn * light[1] + cs * light[2], e, x, y);
            });
        }

        public static double heartSdf(double x, double y, double cx, double cy, double w, double h = double.NaN)
        {
            if (double.IsNaN(h)) h = w;
            double S = w / 1.14, X = (x - cx) / S, Y = -(y - cy) / (h / 1.14) + 0.12;
            double q = X * X + Y * Y - 1, f = q * q * q - X * X * Y * Y * Y;
            double gx = 6 * X * q * q - 2 * X * Y * Y * Y, gy = 6 * Y * q * q - 3 * X * X * Y * Y;
            return (f / Math.Max(hypot(gx, gy), 0.6)) * S;
        }

        public static void blobShadow(Painter p, double x, double rx, double k = 1, double y = 0)
        {
            if (rx < 0.8 || k <= 0) return;
            for (var i = (int)Math.Floor(x - rx); i <= Math.Ceiling(x + rx); i++)
            {
                double u = Math.Abs(i + 0.5 - x) / rx;
                if (u > 1) continue;
                double a = k * (1 - u * u);
                p.dot(i, y, INK, a * 1.1);
                if (u < 0.6) p.dot(i, y + 1, INK, a * 0.6);
            }
        }

        public static void glint(Painter p, double x, double y, double arm, int c, double k = 0.4, int? tip = null)
        {
            int n = roundi(arm), X = (int)Math.Floor(x), Y = (int)Math.Floor(y);
            if (n < 0) return;
            int tipC = tip ?? scale(c, 0.8);
            for (var d = 1; d <= n; d++)
            {
                int cc = d == n && n > 1 ? tipC : c;
                p.px(X + d, Y, cc); p.px(X - d, Y, cc); p.px(X, Y + d, cc); p.px(X, Y - d, cc);
            }
            p.px(X, Y, n > 0 ? WHITE : c);
            p.glow(X + 0.5, Y + 0.5, 3 + n * 2.5, c, k);
        }

        public static void pool(Painter p, double x, double y, double rx, double ry, int c, double k)
        {
            if (k <= 0.004 || rx < 1) return;
            p.shade(x - rx, y - ry, x + rx, y + ry, (px, py, @out) =>
            {
                double dx = (px - x) / rx, dy = (py - y) / ry, d = dx * dx + dy * dy;
                if (d >= 1) return 0;
                double f = 1 - Math.Sqrt(d);
                @out.l = c;
                @out.k = f * f * k;
                return 0;
            });
        }

        public static void coin(Layer L, Painter p, double x, double y, double r, double ax, double spin, int[] C, bool white = false, double a = 1, bool snap = true)
        {
            double X = snap ? round(x) : x, Y = snap ? round(y) : y, cs = cos(spin), sn = sin(spin);
            double b = Math.Max(0.5, r * Math.Abs(cs)), sgn = sign(cs);
            double th = 1.2 * sn * (sgn != 0 ? sgn : 1), ca = cos(ax), sa = sin(ax);
            double face = Math.Abs(cs), R = Math.Ceiling(r) + 2;
            L.begin(Math.Floor(X) - R, Math.Floor(Y) - R);
            L.fill(Math.Floor(X) - R, Math.Floor(Y) - R, Math.Floor(X) + R, Math.Floor(Y) + R, (px, py) =>
            {
                double dx = px - X, dy = py - Y, u = dx * ca + dy * sa, w = -dx * sa + dy * ca;
                double ef = hypot(u / r, w / b), er = hypot(u / r, (w - th) / b);
                if (white && (ef <= 1 || er <= 1)) return WHITE;
                if (ef <= 1)
                {
                    double lit = -(dx * 0.62 + dy * 0.78) / Math.Max(1, hypot(dx, dy));
                    int dim = face < 0.45 ? 1 : 0;
                    if (b < 1.1) return lit > 0 ? C[6] : C[4];
                    if (ef > 0.72) return C[(lit > 0.3 ? 6 : lit > -0.35 ? 5 : 3) - dim];
                    if (b > 2.2 && ef > 0.42) return C[(lit > 0.2 ? 4 : 5) - dim];
                    if (face > 0.6 && lit > 0.5) return C[7];
                    return C[5 - dim];
                }
                if (er <= 1) return Math.Abs(w - th) < Math.Abs(w) ? C[2] : C[3];
                return 0;
            });
            L.outline(C[1]).draw(p, 0, 0, a);
        }

        public static void gemlet(Layer L, Painter p, double x, double y, double r, double ang, int[] G, bool white = false, double a = 1)
        {
            double X = round(x), Y = round(y), ca = cos(ang), sa = sin(ang), R = Math.Ceiling(r * 1.4) + 2;
            int n = G.Length;
            double ct = r * 0.75, tw = r * 0.5, pv = r * 1.3;
            L.begin(X - R, Y - R);
            L.fill(X - R, Y - R, X + R - 1, Y + R - 1, (px, py) =>
            {
                double dx = px - X, dy = py - Y, u = dx * ca + dy * sa, w = -dx * sa + dy * ca;
                int facet;
                if (w < 0)
                {
                    if (w < -ct || Math.Abs(u) > r - ((-w) / ct) * (r - tw)) return 0;
                    facet = w < -ct * 0.45 && Math.Abs(u) < tw * 0.95 ? 0 : u < 0 ? 1 : 2;
                }
                else
                {
                    if (w > pv || Math.Abs(u) > r * (1 - w / pv)) return 0;
                    facet = Math.Abs(u) < 0.5 ? 4 : u < 0 ? 3 : 5;
                }
                if (white) return WHITE;
                var N = GEMLET_NORMALS[facet];
                double nx = N[0] * ca - N[1] * sa, ny = N[0] * sa + N[1] * ca, l = -(nx * 0.62 + ny * 0.78);
                if (facet == 0 && l > 0.3 && u < 0) return WHITE;
                return l > 0.6 ? G[n - 1] : l > 0.2 ? G[n - 2] : l > -0.2 ? G[n - 3] : l > -0.6 ? G[n - 4] : G[n - 5];
            });
            L.outline(G[0]).draw(p, 0, 0, a);
        }

        public static GemSolid brilliant(double r = 7.5, double crown = 3.6, double table = 0.52, double pavilion = 8, double girdle = 0.8, int n = 8)
        {
            var planes = new List<GemPlane> { new GemPlane { n = new[] { 0.0, 1.0, 0.0 }, d = crown + girdle / 2, kind = 0 } };
            double cs = Math.Atan2(crown, r * (1 - table)), ps = Math.Atan2(pavilion, r);
            for (var i = 0; i < n * 2; i++)
            {
                double a = (i * PI) / n;
                bool half = i % 2 != 0;
                double c = half ? Math.Min(1.45, cs + 0.22) : cs, pv = half ? ps - 0.1 : ps;
                planes.Add(new GemPlane { n = new[] { sin(c) * cos(a), cos(c), sin(c) * sin(a) }, d = r * sin(c) * (half ? 1.012 : 1) + (girdle / 2) * cos(c), kind = half ? 2 : 1 });
                planes.Add(new GemPlane { n = new[] { cos(a), 0, sin(a) }, d = r, kind = 3 });
                planes.Add(new GemPlane { n = new[] { sin(pv) * cos(a), -cos(pv), sin(pv) * sin(a) }, d = r * sin(pv) * (half ? 1.03 : 1) + (girdle / 2) * cos(pv), kind = half ? 5 : 4 });
            }
            return new GemSolid { planes = planes, r = r, top = crown + girdle / 2, bottom = pavilion + girdle / 2 };
        }

        public static GemSolid prism(double r = 4.6, double half = 5.5, double top = 7.5, double bottom = 6, int n = 6)
        {
            var planes = new List<GemPlane>();
            double ct = Math.Atan2(top, r), cb = Math.Atan2(bottom, r);
            for (var i = 0; i < n; i++)
            {
                double a = (i * TAU) / n;
                planes.Add(new GemPlane { n = new[] { cos(a), 0, sin(a) }, d = r, kind = 6 });
                planes.Add(new GemPlane { n = new[] { sin(ct) * cos(a), cos(ct), sin(ct) * sin(a) }, d = sin(ct) * r + cos(ct) * half, kind = 7 });
                planes.Add(new GemPlane { n = new[] { sin(cb) * cos(a), -cos(cb), sin(cb) * sin(a) }, d = sin(cb) * r + cos(cb) * half, kind = 8 });
            }
            return new GemSolid { planes = planes, r = r / cos(PI / n), top = half + top, bottom = half + bottom };
        }

        public static (double x, double y, double k) drawGem(Layer L, Painter p, GemSolid g, double x, double y, double spin, int[] C, double tilt = 0.32, bool white = false, double a = 1, bool edges = true, double gain = 1)
        {
            double cs = cos(spin), sn = sin(spin), ct = cos(tilt), st = sin(tilt);
            var P = new List<GemPlane>(g.planes.Count);
            foreach (var q in g.planes)
                P.Add(new GemPlane { n = new[] { q.n[0] * cs - q.n[2] * sn, q.n[1], q.n[0] * sn + q.n[2] * cs }, d = q.d, kind = q.kind });
            double Lx = -0.55, Ly = 0.72, Lz = 0.42;
            double[] D = { 0, -st, -ct }, V = { 0, st, ct };
            double Hl = hypot(Lx + V[0], Ly + V[1], Lz + V[2]);
            double[] H = { (Lx + V[0]) / Hl, (Ly + V[1]) / Hl, (Lz + V[2]) / Hl };
            double X = round(x), Y = round(y), R = Math.Ceiling(g.r) + 2, top = Math.Ceiling(g.top + 2), bot = Math.Ceiling(g.bottom + 2);
            double best = -1, bx = X, by = Y;
            var ids = new Dictionary<int, int>();
            L.begin(X - R, Y - top);
            L.fill(X - R, Y - top, X + R, Y + bot, (px, py) =>
            {
                double sx = px - X, sy = -(py - Y);
                double o0 = sx, o1 = sy * ct, o2 = -sy * st;
                double t0 = -1e9, t1 = 1e9;
                int hitIdx = -1;
                GemPlane hit = null;
                for (var pi = 0; pi < P.Count; pi++)
                {
                    var q = P[pi];
                    double nd = q.n[0] * D[0] + q.n[1] * D[1] + q.n[2] * D[2], no = q.n[0] * o0 + q.n[1] * o1 + q.n[2] * o2;
                    if (Math.Abs(nd) < 1e-6)
                    {
                        if (no > q.d) return 0;
                        continue;
                    }
                    double tt = (q.d - no) / nd;
                    if (nd < 0)
                    {
                        if (tt > t0) { t0 = tt; hit = q; hitIdx = pi; }
                    }
                    else if (tt < t1) t1 = tt;
                }
                if (hit == null || t0 > t1) return 0;
                if (white) return WHITE;
                ids[((int)Math.Floor(px) + 500) * 1000 + (int)Math.Floor(py) + 500] = hitIdx;
                var n = hit.n;
                bool pav = hit.kind == 4 || hit.kind == 5 || hit.kind == 8;
                double m0 = n[0], m1 = pav ? -n[1] * 0.6 : n[1], m2 = n[2];
                double ml = hypot(m0, m1, m2);
                double lam = Math.Max(0, (m0 * Lx + m1 * Ly + m2 * Lz) / ml);
                double spec = pow(Math.Max(0, (m0 * H[0] + m1 * H[1] + m2 * H[2]) / ml), 18);
                double b = pav ? 0.02 + 0.72 * pow(lam, 2.4) : hit.kind == 3 ? 0.12 + 0.4 * lam : 0.04 + 0.66 * pow(lam, 1.8);
                if (hit.kind == 6) b = 0.16 + 0.66 * pow(Math.Max(0, (n[0] * Lx + n[2] * Lz) / hypot(Lx, Lz)), 1.3);
                else if (hit.kind == 7) b = 0.22 + 0.62 * pow(lam, 1.2);
                else if (hit.kind == 9) b = 0.62 + 0.25 * lam;
                else if (hit.kind == 10) b = 0.3 + 0.5 * lam + (rand(Math.Floor(px - X), Math.Floor(py - Y), 43) - 0.5) * 0.08;
                if (hit.kind != 9) b *= gain;
                if (hit.kind == 0) b -= 0.04;
                double s = b + spec * 0.6;
                if (s > best) { best = s; bx = px; by = py; }
                if (spec > 0.8) return pav ? C[6] : WHITE;
                return C[Math.Max(1, Math.Min(6, roundi(1 + s * 5.6)))];
            });
            if (!white && edges)
            {
                var @out = new List<(int x, int y, int c)>();
                foreach (var kv in ids)
                {
                    int key = kv.Key, id = kv.Value;
                    int kx = key / 1000, ky = key - kx * 1000, px = kx - 500, py = ky - 500;
                    bool hasR = ids.TryGetValue(key + 1000, out var rId), hasD = ids.TryGetValue(key + 1, out var dId);
                    if ((hasR && rId != id) || (hasD && dId != id))
                    {
                        uint c = (uint)L.get(px, py);
                        int idxC = -1;
                        for (var ci = 0; ci < C.Length; ci++) if ((uint)C[ci] == c) { idxC = ci; break; }
                        int kd = P[id].kind;
                        bool pav = kd == 4 || kd == 5 || kd == 8;
                        if (idxC > 0) @out.Add((px, py, pav ? C[Math.Max(1, idxC - 1)] : C[Math.Min(7, idxC + 1)]));
                    }
                }
                foreach (var (ox, oy, oc) in @out) L.set(ox, oy, oc);
            }
            L.outline(C[0]).draw(p, 0, 0, a);
            return (bx, by, best);
        }

        public static double coin3d(Layer L, Painter p, double x, double y, double r, double th, double theta, int[] C, double a = 1, bool white = false)
        {
            double ct = cos(theta), st = sin(theta), sg = ct < 0 ? -1 : 1, act = Math.Abs(ct), ast = Math.Abs(st);
            double xc = (th / 2) * st * sg, nfx = st * sg, Lx = -0.55, Ly = 0.45, Lz = 0.7, Ln = hypot(Lx, Ly, Lz);
            double lam = (nfx * Lx + act * Lz) / Ln, Hx = Lx / Ln, Hz = Lz / Ln + 1, Hn = hypot(Hx, Hz);
            int @base = Math.Max(2, Math.Min(5, roundi(2 + lam * 3.2)));
            double X = round(x), Y = round(y), B = Math.Ceiling(r + th) + 2;
            double flash = 0;
            L.begin(X - B, Y - B);
            L.fill(X - B, Y - B, X + B, Y + B, (px, py) =>
            {
                double sx = px - X, sy = -(py - Y);
                if (Math.Abs(sy) > r) return 0;
                double s = Math.Sqrt(1 - pow(sy / r, 2)), hw = r * s * act, xr = -(st < 0 ? -1 : 1) * s * r * ct, rw = (th / 2) * ast;
                if (white && (Math.Abs(sx - xc) <= hw || Math.Abs(sx - xr) <= rw + 0.05)) return WHITE;
                if (Math.Abs(sx - xc) <= hw && act > 0.08)
                {
                    double fx = (sx - xc) / act, fy = sy, d = hypot(fx, fy) / r;
                    double tx = nfx + (fx / r) * 0.3 * act, sp = pow(Math.Max(0, (tx * Hx + act * Hz) / Hn / hypot(tx, act)), 130);
                    flash = Math.Max(flash, sp);
                    double lit = (-fx * 0.6 + fy * 0.8) / Math.Max(0.5, hypot(fx, fy));
                    int k;
                    if (d > 0.76) k = @base + (lit > 0.75 ? 2 : lit > 0.3 ? 1 : lit < -0.35 ? -1 : 0);
                    else
                    {
                        double q = (Math.Abs(fx) + Math.Abs(fy)) / (r * 0.52);
                        k = q >= 1 ? @base - 1 : q < 0.45 ? @base + 1 : fx <= 0 && fy >= 0 ? @base + 1 : fx > 0 && fy < 0 ? @base - 2 : @base;
                    }
                    if (sp > 0.5) return sp > 0.8 ? WHITE : C[Math.Min(7, k + 2)];
                    return C[Math.Max(2, Math.Min(6, k))];
                }
                if (Math.Abs(sx - xr) <= rw + 0.05)
                {
                    double cphi = xr < 0 ? -s : s, n0 = cphi * ct, n1 = sy / r, n2 = -cphi * st, l = (n0 * Lx + n1 * Ly + n2 * Lz) / Ln;
                    int groove = (int)Math.Floor((asin(sy / r) + PI) * 9) % 2;
                    bool edge = Math.Abs(sx - xr) > rw - 0.6 && sign(sx - xr) == sign(xc - xr);
                    return C[Math.Max(1, Math.Min(6, roundi(2.6 + l * 2.6) - groove + (edge ? 1 : 0)))];
                }
                return 0;
            });
            L.outline(C[1]).draw(p, 0, 0, a);
            return flash;
        }
    }
}
