// The critters' kit. A creature is built in a small offscreen grid from shaded parts, given a 1 px outline
// (picked per side, so it can be darker in shadow and break into a highlight), then put on the painter, opaque
// or translucent. Pure loops also get loop-safe noise, springs, closed-form flight with a floor, and the
// toolkit's own particle looks for particles whose state is a function of time.
// The flame tongue and fire puff recipes are adapted from Sprite Fusion's open-source fire
// (https://www.spritefusion.com/pixel-art-vfx/fire), and the bubble from its open-source bubbles
// (https://www.spritefusion.com/pixel-art-vfx/bubbles), MIT License, Copyright (c) 2026 Hugo Duprez.
// port-of: src/fx/critters/_lib.js@4505e39fe72adae06dcb3f36e195ddb6f7f6ab7c
using System;
using System.Collections.Generic;
using static PixelFx.Px;

namespace PixelFx.Effects
{
    public struct TossResult
    {
        public double x, y, vx, vy, at, lx;
        public bool landed;
    }

    public struct BounceResult
    {
        public double x, y, vx, vy;
        public int hops;
        public bool rest;
    }

    public sealed class CritterGrid
    {
        public readonly int x0, y0, w, h;
        public readonly int[] c;
        public readonly float[] a;
        public readonly byte[] tag;
        public byte[] d;

        public CritterGrid(double x0, double y0, int w, int h)
        {
            this.x0 = (int)Math.Floor(x0);
            this.y0 = (int)Math.Floor(y0);
            this.w = w;
            this.h = h;
            c = new int[w * h];
            a = new float[w * h];
            tag = new byte[w * h];
        }

        public int idx(double x, double y)
        {
            int ix = (int)Math.Floor(x) - x0, iy = (int)Math.Floor(y) - y0;
            return ix < 0 || iy < 0 || ix >= w || iy >= h ? -1 : iy * w + ix;
        }

        public void set(double x, double y, int col, double alpha = 1, int tg = 0)
        {
            int i = idx(x, y);
            if (i >= 0 && col != 0)
            {
                c[i] = col;
                a[i] = (float)alpha;
                tag[i] = (byte)tg;
            }
        }

        public int get(double x, double y)
        {
            int i = idx(x, y);
            return i < 0 ? 0 : c[i];
        }

        public int tagAt(double x, double y)
        {
            int i = idx(x, y);
            return i < 0 ? 0 : tag[i];
        }

        public void erase(double x, double y)
        {
            int i = idx(x, y);
            if (i >= 0) c[i] = 0;
        }

        public sealed class CellOut { public float a = 1; public int t; }
        private readonly CellOut co = new CellOut();

        public void shade(double x0, double y0, double x1, double y1, Func<double, double, CellOut, int> fn)
        {
            int iy0 = (int)Math.Floor(y0), iy1 = (int)Math.Floor(y1), ix0 = (int)Math.Floor(x0), ix1 = (int)Math.Floor(x1);
            for (int y = iy0; y <= iy1; y++)
                for (int x = ix0; x <= ix1; x++)
                {
                    co.a = 1; co.t = 0;
                    int col = fn(x + 0.5, y + 0.5, co);
                    if (col != 0) set(x, y, col, co.a, co.t);
                }
        }

        public void shade(double x0, double y0, double x1, double y1, Func<double, double, int> fn) =>
            shade(x0, y0, x1, y1, (x, y, _) => fn(x, y));

        public void ellipse(double cx, double cy, double rx, double ry, Func<double, double, int> cFn, double alpha = 1)
        {
            if (rx <= 0 || ry <= 0) return;
            shade(cx - rx, cy - ry, cx + rx, cy + ry, (x, y, o) =>
            {
                double nx = (x - cx) / rx, ny = (y - cy) / ry;
                if (nx * nx + ny * ny > 1) return 0;
                o.a = (float)alpha;
                return cFn(nx, ny);
            });
        }

        public void ellipse(double cx, double cy, double rx, double ry, int col, double alpha = 1) =>
            ellipse(cx, cy, rx, ry, (_, _) => col, alpha);

        public void line(double x0, double y0, double x1, double y1, Func<double, int> cFn, double alpha = 1)
        {
            int n = Math.Max(1, (int)Math.Ceiling(Math.Max(Math.Abs(x1 - x0), Math.Abs(y1 - y0))));
            for (int i = 0; i <= n; i++) set(x0 + ((x1 - x0) * i) / n, y0 + ((y1 - y0) * i) / n, cFn((double)i / n), alpha);
        }

        public void line(double x0, double y0, double x1, double y1, int col, double alpha = 1) =>
            line(x0, y0, x1, y1, _ => col, alpha);

        public void tube(IReadOnlyList<double[]> pts, Func<double, double> rFn, Func<double, double, int> cFn, double alpha = 1)
        {
            for (int k = 1; k < pts.Count; k++)
            {
                double ax = pts[k - 1][0], ay = pts[k - 1][1], bx = pts[k][0], by = pts[k][1];
                double L = Math.Max(1, hypot(bx - ax, by - ay));
                for (double s = 0; s <= L; s += 0.5)
                {
                    double u = (k - 1 + s / L) / (pts.Count - 1), rr = rFn(u);
                    double x = ax + ((bx - ax) * s) / L, y = ay + ((by - ay) * s) / L;
                    if (rr < 0.75) { set(x, y, cFn(u, 0), alpha); continue; }
                    shade(x - rr, y - rr, x + rr, y + rr, (px, py, o) =>
                    {
                        double dist = hypot(px - x, py - y) / rr;
                        o.a = (float)alpha;
                        return dist > 1 ? 0 : cFn(u, dist);
                    });
                }
            }
        }

        public void poly(IReadOnlyList<double[]> pts, Func<double, double, int> cFn, double alpha = 1)
        {
            double x0 = double.PositiveInfinity, y0 = double.PositiveInfinity, x1 = double.NegativeInfinity, y1 = double.NegativeInfinity;
            foreach (var pt in pts)
            {
                if (pt[0] < x0) x0 = pt[0]; if (pt[0] > x1) x1 = pt[0];
                if (pt[1] < y0) y0 = pt[1]; if (pt[1] > y1) y1 = pt[1];
            }
            int n = pts.Count;
            shade(x0, y0, x1, y1, (x, y, o) =>
            {
                bool inside = false;
                for (int i = 0, j = n - 1; i < n; j = i++)
                {
                    double xi = pts[i][0], yi = pts[i][1], xj = pts[j][0], yj = pts[j][1];
                    if ((yi > y) != (yj > y) && x < ((xj - xi) * (y - yi)) / (yj - yi) + xi) inside = !inside;
                }
                o.a = (float)alpha;
                return inside ? cFn(x, y) : 0;
            });
        }

        public void poly(IReadOnlyList<double[]> pts, int col, double alpha = 1) =>
            poly(pts, (_, _) => col, alpha);

        public byte[] depths(int max = 4)
        {
            var dd = new byte[w * h];
            var q = new List<int>();
            for (int i = 0; i < w * h; i++)
            {
                if (c[i] == 0) continue;
                int x = i % w, y = i / w;
                if (x == 0 || y == 0 || x == w - 1 || y == h - 1 || c[i - 1] == 0 || c[i + 1] == 0 || c[i - w] == 0 || c[i + w] == 0)
                {
                    dd[i] = 1;
                    q.Add(i);
                }
            }
            int[] dirs = { -1, 1, -w, w };
            for (int k = 0; k < q.Count; k++)
            {
                int i = q[k], v = dd[i];
                if (v >= max) continue;
                foreach (int dOff in dirs)
                {
                    int j = i + dOff;
                    if (j >= 0 && j < w * h && c[j] != 0 && dd[j] == 0) { dd[j] = (byte)(v + 1); q.Add(j); }
                }
            }
            for (int i = 0; i < w * h; i++) if (c[i] != 0 && dd[i] == 0) dd[i] = (byte)max;
            d = dd;
            return dd;
        }

        public int depth(double x, double y)
        {
            int i = idx(x, y);
            return i < 0 || d == null ? 0 : d[i];
        }

        public void outline(Func<int, int, int, int, int> fn, double alpha = 1)
        {
            var src = (int[])c.Clone();
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                {
                    int i = y * w + x;
                    if (src[i] != 0) continue;
                    bool l = x > 0 && src[i - 1] != 0, r = x < w - 1 && src[i + 1] != 0, u = y > 0 && src[i - w] != 0, dn = y < h - 1 && src[i + w] != 0;
                    if (!(l || r || u || dn)) continue;
                    int col = fn(x0 + x, y0 + y, (l ? 1 : 0) - (r ? 1 : 0), (u ? 1 : 0) - (dn ? 1 : 0));
                    if (col != 0) { c[i] = col; a[i] = (float)alpha; tag[i] = 255; }
                }
        }

        public void outline(int col, double alpha = 1) => outline((_, _, _, _) => col, alpha);

        public void recolor(Func<int, int, int, float, byte, int> fn)
        {
            for (int i = 0; i < w * h; i++)
            {
                if (c[i] == 0) continue;
                c[i] = fn(x0 + (i % w), y0 + (i / w), c[i], a[i], tag[i]);
            }
        }

        public void draw(Painter p, double fade = 1, double dx = 0, double dy = 0)
        {
            int X = x0 + (int)round(dx), Y = y0 + (int)round(dy);
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                {
                    int i = y * w + x, col = c[i];
                    if (col == 0) continue;
                    double alpha = a[i];
                    if (alpha >= 0.999) p.dot(X + x, Y + y, col, fade);
                    else p.blend(X + x, Y + y, col, alpha * fade);
                }
        }

        public CritterGrid clear()
        {
            Array.Clear(c, 0, c.Length);
            Array.Clear(tag, 0, tag.Length);
            d = null;
            return this;
        }
    }

    public sealed class CritterSwarm
    {
        public readonly Particles ps;

        public CritterSwarm(IReadOnlyList<int> sparks = null, int? haze = null)
        {
            ps = new Particles(new ParticlesOpts { rng = new Rng(1), sparks = sparks, haze = haze });
        }

        public CritterSwarm begin(double t)
        {
            ps.list.Clear();
            ps.t = t;
            return this;
        }

        public void add(int k, double x, double y, double vx, double vy, double age, double life, int? col = null, double size = 1, int flag = 0, double seed = 0)
        {
            if (age < 0 || age >= life) return;
            ps.list.Add(new Particle { k = k, x = x, y = y, vx = vx, vy = vy, life = life - age, max = life, col = col ?? WHITE, size = size, seed = seed, delay = 0, flag = flag });
        }

        public void draw(Painter p, string layer = null) => ps.draw(p, layer);
    }

    public static class CrittersLib
    {
        private static readonly (double lw, double lh, int ri)[] LAYERS = { (1, 1, 6), (0.76, 0.86, 4), (0.54, 0.68, 2), (0.3, 0.42, 0) };

        public static double shift(double t, double D, double seed = 1) => wrap(t + (seed - 1) * 0.618 * D, D);

        public static double curve(double x, (double x, double v)[] list)
        {
            if (x <= list[0].x) return list[0].v;
            for (int i = 1; i < list.Length; i++)
            {
                var (x0, v0) = list[i - 1];
                var (x1, v1) = list[i];
                if (x <= x1)
                {
                    double den = x1 - x0, u = (x - x0) / (den != 0 ? den : 1);
                    return v0 + (v1 - v0) * u * u * (3 - 2 * u);
                }
            }
            return list[list.Length - 1].v;
        }

        public static double lnoise(double t, double D, int F, double off = 0, double seed = 0) =>
            tileNoise((t / D) * F + off, 0.5, F, 0, seed);

        public static double spring(double age, double hz, double damp) =>
            age < 0 ? 0 : Math.Exp(-age * damp) * cos(age * hz * TAU);

        public static TossResult toss(double x, double y, double vx, double vy, double age, double g, double floor = 0)
        {
            double tl = g > 0 ? (-vy + Math.Sqrt(Math.Max(0, vy * vy + 2 * g * (floor - y)))) / g : double.PositiveInfinity;
            if (age < tl) return new TossResult { x = x + vx * age, y = y + vy * age + 0.5 * g * age * age, vx = vx, vy = vy + g * age, landed = false, at = tl, lx = x + vx * tl };
            return new TossResult { x = x + vx * tl, y = floor, vx = 0, vy = 0, landed = true, at = tl, lx = x + vx * tl };
        }

        public static void tongue(Painter p, double x, double y, double h, double w, double sx, double t, double D, double n, int[] heat, int only = -1)
        {
            if (h < 1) return;
            int F1 = Math.Max(1, (int)round(9 * D)), F2 = Math.Max(1, (int)round(4 * D));
            for (int li = 0; li < LAYERS.Length; li++)
            {
                if (only >= 0 && li != only) continue;
                var (lw, lh, ri) = LAYERS[li];
                double H = h * lh;
                int col = heat[ri];
                for (int r = 0; r <= H; r++)
                {
                    double u = r / Math.Max(1, H), half = w * lw * pow(1 - u, 0.85) * Math.Min(1, (r + 1.5) / 3.5) + lnoise(t, D, F1, r * 0.45, n) * 0.5;
                    double cx = x + sx * u * u * lh + lnoise(t, D, F2, r * 0.2, n + 7) * u * 1.1;
                    if (half < 0.3) continue;
                    int px0 = (int)round(cx - half), px1 = (int)round(cx + half), py = (int)round(y - r);
                    for (int px = px0; px <= px1; px++) p.px(px, py, col);
                }
            }
        }

        public static void firePuff(Painter p, double x, double y, double k, double size, double seed, int[] heat)
        {
            double age = 1 - k;
            int n = heat.Length;
            double hot = Math.Min(0.999, pow(age, 0.62) + (seed % 1) * 0.1);
            int idx = Math.Min(n - 2, (int)Math.Floor(hot * (n - 1)));
            double r = size * (0.55 + 0.45 * Math.Min(1, age * 7)) * (1 - age * 0.55);
            int c = heat[idx];
            if (idx >= n - 2) { p.disc(x, y, r, c, Math.Min(1, k * 3) * 0.85); return; }
            p.circle(x, y, r, heat[Math.Min(n - 1, idx + 2)]);
            p.circle(x - r * 0.16, y - r * 0.22, r * 0.78, c);
            if (r > 1.6) p.circle(x, y - r * 0.9, r * 0.42, c);
            if (idx <= 3 && r > 1.8) p.circle(x - r * 0.28, y - r * 0.34, r * 0.36, heat[Math.Max(0, idx - 1)]);
            if (idx < 6) p.glow(x, y, r * 2.4 + 2, c, 0.18 * k);
        }

        public static void bubble(Painter p, double cx, double cy, double r, int[] cols, double a = 1, double wob = 0)
        {
            int HI = cols[0], LIT = cols[1], RIM = cols[2], SHADE = cols[3];
            if (r < 0.9) { p.dot(cx, cy, r < 0.7 ? RIM : LIT, a); return; }
            if (r < 1.5)
            {
                int px = (int)Math.Floor(cx), py = (int)Math.Floor(cy);
                p.dot(px, py, HI, a); p.dot(px + 1, py, LIT, a); p.dot(px, py + 1, RIM, a); p.dot(px + 1, py + 1, SHADE, a);
                p.glow(cx + 0.5, cy + 0.5, 3, LIT, 0.12 * a);
                return;
            }
            double rx = r * (1 + wob), ry = r * (1 - wob);
            int y0 = (int)Math.Floor(cy - ry - 1), y1 = (int)Math.Ceiling(cy + ry + 1);
            int x0 = (int)Math.Floor(cx - rx - 1), x1 = (int)Math.Ceiling(cx + rx + 1);
            for (int y = y0; y <= y1; y++)
                for (int x = x0; x <= x1; x++)
                {
                    double dx = (x + 0.5 - cx) / rx, dy = (y + 0.5 - cy) / ry, d = Math.Sqrt(dx * dx + dy * dy) * r;
                    if (d > r + 0.5) continue;
                    double l = (-dx - dy) / Math.Sqrt(2) / Math.Max(0.01, d / r);
                    if (d > r - 0.6) p.dot(x, y, l > 0.45 ? LIT : l < -0.55 ? SHADE : RIM, a);
                }
            int hx = (int)round(cx - rx * 0.45), hy = (int)round(cy - ry * 0.45);
            p.dot(hx, hy, HI, a);
            if (r >= 2.5) { p.dot(hx + 1, hy, LIT, a); p.dot(hx, hy + 1, LIT, a); }
            if (r >= 2) p.dot(round(cx + rx * 0.5), round(cy + ry * 0.5), LIT, a);
            p.glow(cx, cy, r * 2.4 + 2, RIM, 0.14 * a);
        }

        public static void shadow(Painter p, double cx, double cy, double rx, double ry, int c, double a)
        {
            if (rx <= 0 || ry <= 0 || a <= 0) return;
            for (int y = (int)Math.Floor(cy - ry); y <= Math.Ceiling(cy + ry); y++)
                for (int x = (int)Math.Floor(cx - rx); x <= Math.Ceiling(cx + rx); x++)
                {
                    double ux = (x + 0.5 - cx) / rx, uy = (y + 0.5 - cy) / ry, d = ux * ux + uy * uy;
                    if (d < 1) p.blend(x, y, c, a * pow(1 - d, 0.7));
                }
        }

        public static BounceResult bounce(double x, double y, double vx, double vy, double age, double g, double floor = 0, double e = 0.45)
        {
            int hops = 0;
            for (; hops < 6; hops++)
            {
                var f = toss(x, y, vx, vy, age, g, floor);
                if (!f.landed) return new BounceResult { x = f.x, y = f.y, vx = f.vx, vy = f.vy, hops = hops, rest = false };
                double vl = vy + g * f.at;
                age -= f.at;
                x = f.lx; y = floor - 0.01; vx *= 0.7; vy = -vl * e;
                if (Math.Abs(vy) < 25) break;
            }
            return new BounceResult { x = x, y = floor - 0.25, vx = 0, vy = 0, hops = hops, rest = true };
        }
    }
}
