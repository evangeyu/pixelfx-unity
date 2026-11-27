// Shared by the screen transitions: a 320 x 180 screen with its origin at the top-left. Each one covers the
// screen in o.color by about 45% of its duration, holds, then uncovers so the last frame is empty.
// glint() is adapted from Sprite Fusion's open-source sparkle (https://www.spritefusion.com/pixel-art-vfx/sparkle),
// MIT License, Copyright (c) 2026 Hugo Duprez.
// port-of: src/fx/transitions/_lib.js@fe5cf27701e8bb771fab30bd5e2c06435d4e299c
using System;
using System.Collections;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using static PixelFx.Px;

namespace PixelFx.Effects
{
    public sealed class ClippedScreenPainter : Painter
    {
        public ClippedScreenPainter(Frame frame) : base(frame) { }

        private bool inside(int sx, int sy)
        {
            double lx = fromX(sx + 0.5, sy + 0.5), ly = fromY(sx + 0.5, sy + 0.5);
            return lx >= 0 && ly >= 0 && lx < TransitionsLib.W && ly < TransitionsLib.H;
        }

        public override void put(int sx, int sy, int c, double a = 1)
        {
            if (inside(sx, sy)) base.put(sx, sy, c, a);
        }

        public override void add(int sx, int sy, int c, double k = 1)
        {
            if (inside(sx, sy)) base.add(sx, sy, c, k);
        }

        public override void blendPx(int sx, int sy, int c, double a)
        {
            if (inside(sx, sy)) base.blendPx(sx, sy, c, a);
        }
    }

    public sealed class FieldData
    {
        public float[] f, g, ny;
        public double lo, hi;
        public uint[] order;
        public float[] sorted;

        public int below(double v)
        {
            int a = 0, b = sorted.Length;
            while (a < b)
            {
                int m = (a + b) >> 1;
                if (sorted[m] < v) a = m + 1;
                else b = m;
            }
            return a;
        }
    }

    public sealed class PixelWriter
    {
        private readonly Painter p;
        private readonly bool fast;
        private readonly double tx, ty, fx;
        private int sx, sy, i0;

        public PixelWriter(Painter p)
        {
            this.p = p;
            fast = p.sn == 0 && p.cs == 1;
            tx = p.tx;
            ty = p.ty;
            fx = p.fx;
        }

        public void at(int i)
        {
            if (fast)
            {
                sx = (int)Math.Floor(tx + ((i % TransitionsLib.W) + 0.5) * fx);
                sy = (int)Math.Floor(ty + (i / TransitionsLib.W) + 0.5);
            }
            else
            {
                i0 = i;
            }
        }

        public void put(int c, double a = 1)
        {
            if (fast) p.put(sx, sy, c, a);
            else p.dot((i0 % TransitionsLib.W) + 0.5, (i0 / TransitionsLib.W) + 0.5, c, a);
        }

        public void add(int c, double k)
        {
            if (fast) p.add(sx, sy, c, k);
            else p.light((i0 % TransitionsLib.W) + 0.5, (i0 / TransitionsLib.W) + 0.5, c, k);
        }

        public void blend(int c, double a)
        {
            if (fast) p.blendPx(sx, sy, c, a);
            else p.blend((i0 % TransitionsLib.W) + 0.5, (i0 / TransitionsLib.W) + 0.5, c, a);
        }
    }

    public static class TransitionsLib
    {
        public const int W = 320, H = 180;

        private static readonly ConditionalWeakTable<Painter, ClippedScreenPainter> clips =
            new ConditionalWeakTable<Painter, ClippedScreenPainter>();

        public static Meta screenMeta(string name, string desc, string[] tags, double duration, params (string key, object val)[] options)
        {
            var tagList = new List<string>(tags.Length + 3) { "transition", "screen" };
            tagList.AddRange(tags);
            tagList.Add("one-shot");
            var opts = new Opts { ["color"] = "#0b0a10", ["seed"] = 1.0 };
            if (options != null)
                foreach (var (k, v) in options) opts[k] = v;
            return new Meta
            {
                name = name,
                desc = desc,
                tags = tagList.ToArray(),
                size = new double[] { W, H },
                origin = new double[] { 0, 0 },
                duration = duration,
                loop = false,
                fps = 30,
                bg = "sky",
                options = opts,
            };
        }

        public static (double x, double y) vec2(Opts o, string k, double dx, double dy)
        {
            var v = o.get(k);
            if (v is double[] d && d.Length >= 2) return (d[0], d[1]);
            if (v is int[] ia && ia.Length >= 2) return (ia[0], ia[1]);
            if (v is IList list && list.Count >= 2) return (Convert.ToDouble(list[0]), Convert.ToDouble(list[1]));
            return (dx, dy);
        }

        public static Painter clipTo(Painter p)
        {
            if (!clips.TryGetValue(p, out var q) || q.frame != p.frame)
            {
                q = new ClippedScreenPainter(p.frame);
                clips.Remove(p);
                clips.Add(p, q);
            }
            q.reset();
            q.tx = p.tx; q.ty = p.ty; q.fx = p.fx; q.cs = p.cs; q.sn = p.sn;
            q.fade = p.fade; q.lightK = p.lightK; q.layer = p.layer;
            return q;
        }

        private static bool unrotated(Painter p) => p.sn == 0 && p.cs == 1;
        private static int col0(Painter p) => p.fx > 0 ? (int)Math.Floor(p.tx + 0.5) : (int)Math.Floor(p.tx - 0.5);

        public static void rect(Painter p, double x, double y, double w, double h, int c)
        {
            if (!unrotated(p))
            {
                p.rect(x, y, w, h, c);
                return;
            }
            int X0 = (int)round(x), X1 = (int)round(x + w), Y0 = (int)round(y), Y1 = (int)round(y + h);
            int fx = (int)p.fx, b = col0(p);
            for (int yy = Y0; yy < Y1; yy++)
            {
                int sy = (int)Math.Floor(p.ty + yy + 0.5);
                for (int xx = X0; xx < X1; xx++) p.put(b + fx * xx, sy, c, 1);
            }
        }

        public static void fillConvex(Painter p, IReadOnlyList<double[]> pts, int c, double a = 1) =>
            fillConvex(p, pts, (_, _) => c, a);

        public static void fillConvex(Painter p, IReadOnlyList<double[]> pts, Func<double, double, int> c, double a = 1)
        {
            double y0 = double.PositiveInfinity, y1 = double.NegativeInfinity;
            for (int i = 0; i < pts.Count; i++)
            {
                double y = pts[i][1];
                if (y < y0) y0 = y;
                if (y > y1) y1 = y;
            }
            int r0 = Math.Max(0, (int)Math.Ceiling(y0 - 0.5)), r1 = Math.Min(H - 1, (int)Math.Floor(y1 - 0.5)), n = pts.Count;
            bool unrot = unrotated(p);
            int fx = (int)p.fx, b = col0(p);
            for (int y = r0; y <= r1; y++)
            {
                double yc = y + 0.5, xl = double.PositiveInfinity, xr = double.NegativeInfinity;
                for (int i = 0, j = n - 1; i < n; j = i++)
                {
                    double xi = pts[i][0], yi = pts[i][1], xj = pts[j][0], yj = pts[j][1];
                    if ((yi > yc) == (yj > yc)) continue;
                    double x = xi + ((yc - yi) * (xj - xi)) / (yj - yi);
                    if (x < xl) xl = x;
                    if (x > xr) xr = x;
                }
                int c0 = Math.Max(0, (int)Math.Ceiling(xl - 0.5)), c1 = Math.Min(W - 1, (int)Math.Floor(xr - 0.5));
                if (unrot)
                {
                    int sy = (int)Math.Floor(p.ty + yc);
                    for (int x = c0; x <= c1; x++)
                    {
                        int col = c(x + 0.5, yc);
                        if (col != 0) p.put(b + fx * x, sy, col, a);
                    }
                }
                else
                {
                    for (int x = c0; x <= c1; x++)
                    {
                        int col = c(x + 0.5, yc);
                        if (col != 0) p.dot(x, y, col, a);
                    }
                }
            }
        }

        public static List<double[]> halfPlane(IReadOnlyList<double[]> pts, double cx, double cy, double nx, double ny)
        {
            var outPts = new List<double[]>();
            double side(double[] q) => (q[0] - cx) * nx + (q[1] - cy) * ny;
            for (int i = 0; i < pts.Count; i++)
            {
                var a = pts[i];
                var b = pts[(i + 1) % pts.Count];
                double sa = side(a), sb = side(b);
                if (sa >= 0) outPts.Add(a);
                if ((sa >= 0) != (sb >= 0))
                {
                    double k = sa / (sa - sb);
                    outPts.Add(new[] { a[0] + (b[0] - a[0]) * k, a[1] + (b[1] - a[1]) * k });
                }
            }
            return outPts;
        }

        public static FieldData field(Func<double, double, double> fn, double gmin = 0.45, double gmax = 3)
        {
            var f = new float[W * H];
            var g = new float[W * H];
            var ny = new float[W * H];
            double lo = double.PositiveInfinity, hi = double.NegativeInfinity;
            for (int y = 0; y < H; y++)
                for (int x = 0; x < W; x++)
                {
                    double v = fn(x + 0.5, y + 0.5);
                    f[y * W + x] = (float)v;
                    if (v < lo) lo = v;
                    if (v > hi) hi = v;
                }
            for (int y = 0; y < H; y++)
                for (int x = 0; x < W; x++)
                {
                    int xa = Math.Max(0, x - 1), xb = Math.Min(W - 1, x + 1), ya = Math.Max(0, y - 1), yb = Math.Min(H - 1, y + 1);
                    double gx = ((double)f[y * W + xb] - f[y * W + xa]) / (xb - xa);
                    double gy = ((double)f[yb * W + x] - f[ya * W + x]) / (yb - ya);
                    double L = hypot(gx, gy);
                    g[y * W + x] = (float)(1 / clamp(L, gmin, gmax));
                    ny[y * W + x] = L > 1e-6 ? (float)(gy / L) : 0f;
                }
            var order = new uint[W * H];
            for (uint i = 0; i < order.Length; i++) order[i] = i;
            Array.Sort(order, (a, b) =>
            {
                int cmp = f[a].CompareTo(f[b]);
                return cmp != 0 ? cmp : a.CompareTo(b);
            });
            var sorted = new float[order.Length];
            for (int i = 0; i < order.Length; i++) sorted[i] = f[order[i]];
            return new FieldData { f = f, g = g, ny = ny, lo = lo, hi = hi, order = order, sorted = sorted };
        }

        public static PixelWriter pixels(Painter p) => new PixelWriter(p);

        public static void glint(Painter p, double x, double y, double L, double ang, int c1, int c2, double a = 1)
        {
            if (L < 0.8 || a <= 0) return;
            for (int i = 0; i < 8; i++)
            {
                bool diag = (i & 1) == 1;
                double an = ang + (i * TAU) / 8, len = diag ? L * 0.42 : L, ca = cos(an), sa = sin(an);
                for (double d = 0; d <= len; d += 0.5)
                {
                    double u = d / len;
                    int c = diag ? (u < 0.5 ? c1 : c2) : u < 0.3 ? WHITE : u < 0.65 ? c1 : c2;
                    p.dot(x + ca * d, y + sa * d, c, a * (u < 0.7 ? 1 : 1 - (u - 0.7) / 0.35));
                    if (!diag && u < 0.22 && L > 4)
                    {
                        p.dot(x + ca * d - sa, y + sa * d + ca, c1, a);
                        p.dot(x + ca * d + sa, y + sa * d - ca, c1, a);
                    }
                }
            }
            p.dot(x, y, WHITE, a);
            p.glow(x, y, 4 + L * 1.4, c1, 0.5 * a);
            p.glow(x, y, 2 + L * 0.5, WHITE, 0.4 * a);
        }

        public static double lifeLeft(double life, double t, double end) => Math.Min(life, end - t);
    }
}
