// The flame puff (after sim.js's FIRE) and the swirling pull (attract) are adapted from Sprite Fusion's
// open-source black-hole (https://www.spritefusion.com/pixel-art-vfx/black-hole),
// MIT License, Copyright (c) 2026 Hugo Duprez.
//
// Shared bits for the shadow effects: the void palette, light that black shapes cut, smoke lit from one side,
// violet flame, obsidian slivers, ink drops.
// port-of: src/fx/shadow/_lib.js@656b0e570c2ac558f9ad04a7f410c81f9687f4
using System;
using System.Collections.Generic;
using static PixelFx.Px;

namespace PixelFx.Effects
{
    public static class PK
    {
        public const int FLAME = 0, SOOT = 1;
    }

    public sealed class Puff
    {
        public int k;
        public double x, y, vx, vy, life, max, size, delay, seed;
        public bool smokes;
    }

    public sealed class PuffsOpts
    {
        public Rng rng;
        public int[] flame;
        public int[] soot;
        public int cap;
        public int[] rim;
        public Func<double, double> floor;
    }

    public sealed class PuffLight
    {
        public double x, y, k, reach;
    }

    public sealed class Puffs
    {
        public readonly Rng R;
        public readonly List<Puff> list = new List<Puff>();
        public double t;
        public readonly int[] F;
        public readonly int[] soot;
        public readonly int cap;
        public readonly int[] rim;
        public readonly Func<double, double> floor;

        public Puffs(PuffsOpts o)
        {
            R = o.rng;
            F = o.flame;
            soot = o.soot;
            cap = o.cap;
            rim = o.rim;
            floor = o.floor;
        }

        public void spawn(int k, double x, double y, double vx, double vy, double life, double size, double delay = 0, bool smokes = false)
        {
            list.Add(new Puff { k = k, x = x, y = y, vx = vx, vy = vy, life = life, max = life, size = size, delay = delay, smokes = smokes, seed = R.next() * 100 });
        }

        public int count => list.Count;

        public void update(double dt)
        {
            t += dt;
            double tt = t;
            for (var i = list.Count - 1; i >= 0; i--)
            {
                var q = list[i];
                if (q.delay > 0)
                {
                    q.delay -= dt;
                    continue;
                }
                if ((q.life -= dt) <= 0)
                {
                    if (q.k == PK.FLAME && q.smokes)
                        spawn(PK.SOOT, q.x, q.y - 1, q.vx * 0.5, q.vy * 0.5 - 6, R.range(0.9, 1.6), q.size * 1.25);
                    list.RemoveAt(i);
                    continue;
                }
                if (q.k == PK.FLAME)
                {
                    q.vy -= 95 * dt;
                    q.vx += sin(tt * 17 + q.seed) * 30 * dt;
                    q.vx -= q.vx * 5 * dt;
                    q.vy -= q.vy * 3.2 * dt;
                }
                else
                {
                    q.vy -= 18 * dt;
                    q.vx += sin(tt * 1.3 + q.seed) * 8 * dt;
                    q.vx -= q.vx * 1.6 * dt;
                    q.vy -= q.vy * 1.3 * dt;
                }
                q.x += q.vx * dt;
                q.y += q.vy * dt;
                if (floor != null && q.k == PK.SOOT)
                {
                    double f = floor(q.x) - q.size * 0.6;
                    if (q.y > f)
                    {
                        q.y = f;
                        q.vy = Math.Min(0, q.vy);
                        q.vx *= 1 - 2 * dt;
                    }
                }
            }
        }

        public void draw(Painter p, int kind, PuffLight light = null)
        {
            int n = F.Length;
            for (var i = 0; i < list.Count; i++)
            {
                var q = list[i];
                if (q.delay > 0 || q.k != kind) continue;
                double k = q.life / q.max, age = 1 - k, x = q.x, y = q.y;
                if (q.k == PK.FLAME)
                {
                    double heat = Math.Min(0.999, pow(age, 0.62) + (q.seed % 1) * 0.1);
                    int idx = Math.Min(n - 2, (int)Math.Floor(heat * (n - 1)));
                    double r = q.size * (0.55 + 0.45 * Math.Min(1, age * 7)) * (1 - age * 0.55);
                    int c = F[idx];
                    if (idx >= n - 3) p.disc(x, y, r, c, Math.Min(1, k * 3) * 0.8);
                    else
                    {
                        p.circle(x, y, r, F[Math.Min(n - 1, idx + 2)]);
                        p.circle(x - r * 0.16, y - r * 0.22, r * 0.78, c);
                        if (r > 1.6) p.circle(x, y - r * 0.9, r * 0.42, c);
                        if (idx <= 3 && r > 1.8) p.circle(x - r * 0.28, y - r * 0.34, r * 0.36, F[Math.Max(0, idx - 1)]);
                        if (idx < 6) p.glow(x, y, r * 2.4 + 2, c, 0.2 * k);
                    }
                    continue;
                }
                double rs = q.size * (0.65 + Math.Min(1, age * 2.5) * 0.45 + age * 0.45);
                double a = Math.Min(1, age * 10) * Math.Min(1, k * 2.2) * 0.72;
                int body = mix(soot[0], soot[1], age);
                double edge = a * 0.5, core = 1 - (1 - a * 0.5) * (1 - a * 0.62);
                p.disc(x, y + rs * 0.06, rs, body, alphaFn((d, _) => d < 0.72 ? core : edge));
                double lk = light != null ? light.k : 0;
                if (lk < 0.5) p.disc(x - rs * 0.2, y - rs * 0.32, rs * 0.48, cap, a * 0.32 * (1 - age * 0.7) * (1 - lk * 2));
                if (lk <= 0.02) continue;
                double lx = light.x - x, ly = light.y - y, dl = Math.Sqrt(lx * lx + ly * ly);
                if (dl == 0) dl = 1;
                double ux = lx / dl, uy = ly / dl;
                double lit = Math.Min(1, light.k * clamp(1.3 - dl / light.reach)) * a;
                if (lit <= 0.02) continue;
                int hot = rim[0], warm = rim[1], dim = rim[2];
                p.disc(x + ux * rs * 0.26, y + uy * rs * 0.26, rs * 0.72, dim, lit * 0.55);
                p.disc(x + ux * rs * 0.5, y + uy * rs * 0.5, rs * 0.46, warm, lit * 0.5);
                if (rs > 3) p.disc(x + ux * rs * 0.68, y + uy * rs * 0.68, rs * 0.24, hot, lit * 0.4);
            }
        }
    }

    public sealed class InkDrop
    {
        public double x, y, vx, vy, size;
    }

    public sealed class InkDropsOpts
    {
        public Func<double, double> floor;
        public Action<double, double, double, double> onLand;
        public double g = 0.8;
    }

    public sealed class InkDrops
    {
        private static readonly Func<double, double> ZeroFloor = _ => 0;

        public readonly List<InkDrop> list = new List<InkDrop>();
        public readonly Func<double, double> floor;
        public readonly Action<double, double, double, double> onLand;
        public readonly double g;

        public InkDrops(InkDropsOpts o = null)
        {
            o ??= new InkDropsOpts();
            floor = o.floor ?? ZeroFloor;
            onLand = o.onLand;
            g = o.g;
        }

        public void add(double x, double y, double vx, double vy, double size = 1)
        {
            list.Add(new InkDrop { x = x, y = y, vx = vx, vy = vy, size = size });
        }

        public void update(double dt)
        {
            for (var i = list.Count - 1; i >= 0; i--)
            {
                var d = list[i];
                d.vy += Sim.GRAVITY * g * dt;
                d.vx -= d.vx * 0.4 * dt;
                d.x += d.vx * dt;
                d.y += d.vy * dt;
                double f = floor(d.x);
                if (d.vy > 0 && d.y >= f)
                {
                    onLand?.Invoke(d.x, f, d.vy, d.size);
                    list.RemoveAt(i);
                }
            }
        }

        public void draw(Painter p, int body, int shine)
        {
            for (var i = 0; i < list.Count; i++)
            {
                var d = list[i];
                bool up = d.vy < 0;
                p.px(d.x, d.y, body);
                if (d.size > 1.4) p.px(d.x, d.y + (up ? 1 : -1), body);
                p.px(d.x, d.y - (d.size > 1.4 && !up ? 1 : 0), shine);
            }
        }
    }

    public sealed class PoolRipple
    {
        public double x, t0, life, w;
    }

    public sealed class BlackStar
    {
        public readonly int R0;
        private readonly double cy;
        private readonly int n;
        private readonly byte[] data;

        public BlackStar(double cy, double L, double rot, double shortArm = 0.46, double q = 0.32)
        {
            this.cy = cy;
            R0 = (int)Math.Ceiling(L) + 2;
            n = R0 * 2 + 1;
            data = new byte[n * n];
            for (var j = 0; j < n; j++)
                for (var i = 0; i < n; i++)
                {
                    double x = i - R0 + 0.5, y = cy + j - R0 + 0.5;
                    if (ShadowLib.inStar(x, y, 0, cy, L, rot, q) || ShadowLib.inStar(x, y, 0, cy, L * shortArm, rot + PI / 4, q))
                        data[j * n + i] = 1;
                }
            for (var a = 0; a < 4; a++)
            {
                double ca = cos(rot + a * PI / 2), sa = sin(rot + a * PI / 2);
                for (double d = 0; d < L - 1; d += 0.5)
                {
                    int i = (int)Math.Floor(ca * d) + R0, j = (int)Math.Floor(sa * d) + R0;
                    data[j * n + i] = 1;
                }
            }
        }

        public bool at(double x, double y)
        {
            int i = (int)Math.Floor(x) + R0, j = (int)Math.Floor(y - cy) + R0;
            return i >= 0 && j >= 0 && i < n && j < n && data[j * n + i] == 1;
        }

        public void unlight(Painter p)
        {
            int[] Lb = p.L;
            int w = p.w, h = p.h, ox = p.ox, oy = p.oy;
            for (var j = 0; j < n; j++)
                for (var i = 0; i < n; i++)
                {
                    if (data[j * n + i] == 0) continue;
                    double x = i - R0 + 0.5, y = cy + j - R0 + 0.5;
                    int sx = p.cellX(x, y) - ox, sy = p.cellY(x, y) - oy;
                    if (sx >= 0 && sy >= 0 && sx < w && sy < h) Lb[sy * w + sx] = 0;
                }
        }

        public void draw(Painter p, int c, int rim, Func<double, double, bool> skip)
        {
            for (var j = 0; j < n; j++)
                for (var i = 0; i < n; i++)
                {
                    double x = i - R0 + 0.5, y = cy + j - R0 + 0.5;
                    if (data[j * n + i] != 0) p.px(x, y, c);
                    else if (rim != 0 && !skip(x, y) && (at(x - 1, y) || at(x + 1, y) || at(x, y - 1) || at(x, y + 1))) p.px(x, y, rim);
                }
        }
    }

    public static class ShadowLib
    {
        /// <summary>Dark magic, dark to bright: void black, deep violet, a white-lilac edge.</summary>
        public static readonly string[] VOID = { "#06040b", "#150c26", "#2a1150", "#461a84", "#6f2cc0", "#9d5cec", "#cfa6ff", "#f6eaff" };

        public static void unlight(Painter p, double x0, double y0, double x1, double y1, Func<double, double, bool> dark, double keep = 0)
        {
            int[] L = p.L;
            int w = p.w, ox = p.ox, oy = p.oy;
            p.each(x0, y0, x1, y1, (x, y, sx, sy) =>
            {
                if (!dark(x, y)) return;
                int i = (sy - oy) * w + (sx - ox), d = L[i];
                if (d == 0) return;
                if (keep <= 0) L[i] = 0;
                else
                {
                    uint ud = (uint)d;
                    L[i] = (255 << 24) | ((int)(((ud >> 16) & 255) * keep) << 16) | ((int)(((ud >> 8) & 255) * keep) << 8) | (int)((ud & 255) * keep);
                }
            });
        }

        private static void annulus(double x, double y, double r0, double r1, Action<double, double, double> fn)
        {
            double r02 = r0 > 0 ? r0 * r0 : -1, r12 = r1 * r1;
            int yStart = (int)Math.Floor(y - r1), yEnd = (int)Math.Ceiling(y + r1);
            for (var py = yStart; py <= yEnd; py++)
            {
                double cy = py + 0.5, dy = cy - y, dy2 = dy * dy;
                if (dy2 >= r12) continue;
                double xo = Math.Sqrt(r12 - dy2), xi = dy2 < r02 ? Math.Sqrt(r02 - dy2) : 0;
                int pxStart = (int)Math.Floor(x - xo), x1 = (int)Math.Ceiling(x + xo);
                for (var px = pxStart; px <= x1; px++)
                {
                    double cx = px + 0.5, dx = cx - x;
                    if (xi > 0 && dx > -xi && dx < xi)
                    {
                        px = Math.Max(px, (int)Math.Floor(x + xi) - 1);
                        continue;
                    }
                    double d2 = dx * dx + dy2;
                    if (d2 < r12 && d2 >= r02) fn(cx, cy, Math.Sqrt(d2));
                }
            }
        }

        public static void ringFast(Painter p, double x, double y, double r, double w, Ink c, Amount a = default)
        {
            if (r <= 0) return;
            double r0 = Math.Max(0, r - w);
            bool fa = a.isFn || c.isFn;
            annulus(x, y, r0, r, (cx, cy, d) =>
            {
                double span = r - r0;
                double v = span != 0 ? (d - r0) / span : (d - r0);
                double ang = fa ? Math.Atan2(cy - y, cx - x) : 0;
                p.dot(cx, cy, c.At(v, ang), a.At(v, ang));
            });
        }

        public static void ringLight(Painter p, double x, double y, double R, double w, int c, double k, Func<double, double, bool> keep = null)
        {
            if (w < 1 || k <= 0.004) return;
            annulus(x, y, Math.Max(0, R - w), R + w, (cx, cy, d) =>
            {
                if (keep != null && !keep(cx, cy)) return;
                double f = 1 - Math.Abs(d - R) / w;
                p.light(cx, cy, c, f * f * k);
            });
        }

        public static void halo(Painter p, double x, double y, double r0, double r1, int c, double k)
        {
            if (r1 <= r0 || k <= 0.004) return;
            double w = r1 - r0;
            annulus(x, y, Math.Max(0, r0), r1, (cx, cy, d) =>
            {
                double f = 1 - (d - r0) / w;
                p.light(cx, cy, c, f * f * k);
            });
        }

        public static BlackStar blackStar(double cy, double L, double rot, double shortArm = 0.46, double q = 0.32) =>
            new BlackStar(cy, L, rot, shortArm, q);

        public static bool inStar(double x, double y, double cx, double cy, double L, double rot, double q = 0.42)
        {
            if (L <= 0) return false;
            double c = cos(rot), s = sin(rot), dx = x - cx, dy = y - cy;
            double u = Math.Abs(dx * c + dy * s) / L, v = Math.Abs(-dx * s + dy * c) / L;
            return u < 1 && v < 1 && Math.Min(u, v) <= pow(0.5, 1 / q) && pow(u, q) + pow(v, q) <= 1;
        }

        public static int attract(List<Particle> list, double x, double y, double G, double reach, double swirl, double r0, double dt, Func<Particle, double> w = null, double vmax = double.PositiveInfinity)
        {
            int eaten = 0;
            for (var i = list.Count - 1; i >= 0; i--)
            {
                var q = list[i];
                double wt = w != null ? w(q) : 1;
                if (wt == 0 || q.delay > 0) continue;
                double dx = x - q.x, dy = y - q.y, d2 = dx * dx + dy * dy;
                if (d2 > reach * reach) continue;
                double d = Math.Sqrt(d2);
                if (d == 0) d = 1;
                if (d < r0)
                {
                    list.RemoveAt(i);
                    eaten++;
                    continue;
                }
                double a = (G / (d2 + r0 * r0)) * Math.Min(1, (reach - d) / (reach * 0.25)) * wt * dt, ux = dx / d, uy = dy / d;
                q.vx += (ux - uy * swirl) * a;
                q.vy += (uy + ux * swirl) * a;
                double drag = Math.Min(0.2, (1 - d / reach) * 1.6 * dt);
                q.vx -= q.vx * drag;
                q.vy -= q.vy * drag;
                double v = hypot(q.vx, q.vy);
                if (v > vmax)
                {
                    q.vx *= vmax / v;
                    q.vy *= vmax / v;
                }
            }
            return eaten;
        }

        public static int attract(List<Puff> list, double x, double y, double G, double reach, double swirl, double r0, double dt, Func<Puff, double> w = null, double vmax = double.PositiveInfinity)
        {
            int eaten = 0;
            for (var i = list.Count - 1; i >= 0; i--)
            {
                var q = list[i];
                double wt = w != null ? w(q) : 1;
                if (wt == 0 || q.delay > 0) continue;
                double dx = x - q.x, dy = y - q.y, d2 = dx * dx + dy * dy;
                if (d2 > reach * reach) continue;
                double d = Math.Sqrt(d2);
                if (d == 0) d = 1;
                if (d < r0)
                {
                    list.RemoveAt(i);
                    eaten++;
                    continue;
                }
                double a = (G / (d2 + r0 * r0)) * Math.Min(1, (reach - d) / (reach * 0.25)) * wt * dt, ux = dx / d, uy = dy / d;
                q.vx += (ux - uy * swirl) * a;
                q.vy += (uy + ux * swirl) * a;
                double drag = Math.Min(0.2, (1 - d / reach) * 1.6 * dt);
                q.vx -= q.vx * drag;
                q.vy -= q.vy * drag;
                double v = hypot(q.vx, q.vy);
                if (v > vmax)
                {
                    q.vx *= vmax / v;
                    q.vy *= vmax / v;
                }
            }
            return eaten;
        }

        public static void shard(Painter p, Bit b, int[] C, double lx, double ly, double lk)
        {
            double fa = Math.Min(1, b.life / 0.4), ca = cos(b.a), sa = sin(b.a), L = Math.Max(2, b.s), W = Math.Max(2, L * 0.55);
            double side = -sa * (lx - b.x) + ca * (ly - b.y) > 0 ? 1 : -1;
            int rim = lk > 0.6 ? C[6] : lk > 0.3 ? C[5] : lk > 0.08 ? C[4] : C[3];
            double E = L / 2 + 1.5;
            p.shade(b.x - E, b.y - E, b.x + E, b.y + E, (x, y, @out) =>
            {
                double dx = x - b.x, dy = y - b.y, u = dx * ca + dy * sa, v = (-dx * sa + dy * ca) * side;
                if (u < -L / 2 - 0.4 || u > L / 2 + 0.4) return 0;
                double half = ((W / 2) * (L / 2 - u)) / L + 0.4;
                if (Math.Abs(v) > half) return 0;
                @out.a = fa;
                if (u > L / 2 - 1.3 && lk > 0.3) return WHITE;
                if (v > half - 1) return u > -L / 4 ? rim : C[Math.Max(3, Array.IndexOf(C, rim) - 1)];
                return v < -half + 1 ? C[1] : C[2];
            });
            if (lk > 0.04) p.glow(b.x, b.y, 3 + L * 0.6, C[5], 0.2 * lk * fa);
        }

        public static void floorPool(Painter p, int[] C, double rx, double t, List<PoolRipple> ripples)
        {
            if (rx < 1) return;
            double ry = rx * 0.17 + 0.6;
            p.shade(-rx - 3, -ry - 2, rx + 3, ry + 2, (x, y, _) =>
            {
                double dx = x / rx, dy = (y - 0.5) / ry, d = Math.Sqrt(dx * dx + dy * dy);
                if (d > 1.18) return 0;
                if (d > 1)
                {
                    if (dy < 0 && d < 1.09) return Math.Abs(dx) < 0.55 ? C[6] : Math.Abs(dx) < 0.85 ? C[5] : C[4];
                    if (dy >= 0 && d < 1.09) return C[2];
                    return y > -0.5 && noise(x * 0.7, 9) > 0.15 ? C[1] : 0;
                }
                for (var i = 0; i < ripples.Count; i++)
                {
                    var r = ripples[i];
                    double age = t - r.t0, rr = age * 46 * r.w + 1, ex = x - r.x, ey = (y - 0.5) / 0.17, e = Math.Sqrt(ex * ex + ey * ey);
                    if (e == 0) e = 1;
                    double g = Math.Sqrt(ex * ex + (ey / 0.17) * (ey / 0.17)) / e;
                    if (Math.Abs(e - rr) < 0.55 * g && age < r.life) return age < r.life * 0.5 ? C[4] : C[3];
                }
                if (dy < -0.55 && dy > -0.85 && noise(x * 0.25 + t * 1.3, 4) > 0.2) return noise(x * 0.6 - t * 2, 6) > 0.55 ? C[5] : C[2];
                if (dy < -0.35 && d > 0.72) return d > 0.9 ? C[3] : C[2];
                return d > 0.86 ? C[1] : C[0];
            });
        }
    }
}
