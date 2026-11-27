// The puddle (a domed wet surface with glints sliding along it, bubbles that swell and pop) is adapted from
// Sprite Fusion's open-source poison puddle (https://www.spritefusion.com/pixel-art-vfx/poison),
// MIT License, Copyright (c) 2026 Hugo Duprez.
// port-of: src/fx/critters/slime.js@a1a6d37a2f7da3b6d7a29b4f08aedc67198458b8
using System;
using static PixelFx.Px;
using static PixelFx.Effects.CrittersLib;

namespace PixelFx.Effects
{
    public sealed class Slime : Effect
    {
        public const string ID = "critters/slime";
        private static readonly Meta META = new Meta
        {
            name = "Slime",
            desc = "A glossy slime hops in place: it squashes to wind up, stretches into the jump, rounds out in the air, splats down flinging droplets that creep back, then wobbles and blinks.",
            tags = new[] { "critter", "slime", "monster", "hop", "goo", "loop" },
            size = new double[] { 112, 88 },
            origin = new double[] { 56, 72 },
            duration = 1.8,
            loop = true,
            fps = 30,
            bg = "ground",
            options = new Opts
            {
                ["palette"] = new[] { "#061412", "#0b2f2b", "#12594a", "#1f8f4f", "#47c752", "#a6f06a", "#f0ffd2" },
                ["hop"] = 24.0,
                ["seed"] = 1.0,
            },
        };
        public override Meta meta => META;

        [ThreadStatic] private static CritterGrid grid;
        private const double D = 1.8, T_SQ = 0.5, T_UP = 0.84, T_LIFT = 0.9, T_LAND = 1.44, SNAP = 0.965;
        private const double W0 = 30, H0 = 22, VC = 0.4, G = 640, POP = 0.4;
        private const int NDROP = 12;
        private static readonly (double x, double v)[] AIR_CURVE = { (0, 0.36), (0.4, 0.02), (0.55, -0.05), (0.85, 0.08), (1, 0.16) };
        private static readonly (double t0, double dx)[] DRIPS = { (1.02, -4), (1.18, 3) };

        private struct Pose { public double s, by, lean, round, q, age, W, H; }
        private struct Droplet { public double x, y, vx, vy, at, lx, k, splat; public int size; public bool landed, gone; }

        private static Pose pose(double t, double hop)
        {
            double age = wrap(t - T_LAND, D);
            double s, by = 0, lean = 0, rnd = 0.1, q = -1;
            if (t >= T_LIFT && t < T_LAND)
            {
                q = (t - T_LIFT) / (T_LAND - T_LIFT);
                by = -hop * 4 * q * (1 - q);
                s = curve(q, AIR_CURVE);
                rnd = 0.1 + 0.8 * smooth(0, 0.16, q) * (1 - smooth(0.86, 1, q));
            }
            else if (t >= T_UP && t < T_LIFT) s = lerp(-0.3, 0.36, ease.outCubic(seg(t, T_UP, T_LIFT)));
            else if (t >= T_SQ && t < T_UP)
            {
                double u = seg(t, T_SQ, T_UP);
                s = -0.3 * ease.inOutSine(u) + 0.018 * sin(t * TAU * 16) * smooth(0.55, 1, u);
            }
            else
            {
                s = age < 0.06 ? -0.46 : -0.46 * spring(age - 0.06, 2.1, 4.6);
                lean = 0.07 * Math.Exp(-age * 4) * sin(age * TAU * 1.9);
                if (t < T_SQ) s += 0.02 * sin((t / T_SQ) * TAU);
            }
            return new Pose { s = s, by = by, lean = lean, round = rnd, q = q, age = age, W = W0 / Math.Sqrt(1 + s), H = H0 * (1 + s) };
        }

        private static double halfW(double v, Pose P)
        {
            if (v < 0 || v > 1) return -1;
            if (v >= VC)
            {
                double q = (v - VC) / (1 - VC);
                return (P.W / 2) * Math.Sqrt(1 - q * q);
            }
            double q2 = (VC - v) / VC, hb = v * P.H;
            const double rc = 3;
            double hw = (P.W / 2) * Math.Sqrt(Math.Max(0, 1 - P.round * q2 * q2));
            if (hb < rc) hw -= rc - Math.Sqrt(rc * rc - pow(rc - hb, 2));
            return hw;
        }

        private static bool inside(Pose P, double x, double y)
        {
            double v = (P.by - 1 - y) / P.H, hw = halfW(v, P);
            return hw >= 0 && Math.Abs(x - P.lean * v * P.H) <= hw;
        }

        private static void body(CritterGrid g, int[] C, Pose P)
        {
            double yb = P.by - 1, half = P.W / 2 + 3;
            double cx = P.lean * 0.45 * P.H, cy = yb - P.H * 0.5, lx = cx - P.W * 0.24, ly = cy - P.H * 0.36;
            bool lit(double x, double y, double k) => inside(P, lx + (x - lx) / k, ly + (y - ly) / k);
            g.clear();
            g.shade(-half, yb - P.H - 1, half, yb, (x, y, o) =>
            {
                if (!inside(P, x, y)) return 0;
                o.t = 1;
                o.a = 0.92;
                int i = lit(x, y, 0.42) ? 5 : lit(x, y, 0.7) ? 4 : 3;
                double v = (yb - y) / P.H;
                if (v < 0.3 && inside(P, x, y + 1.4)) i = !inside(P, x, y + 2.4) ? 5 : v < 0.2 ? 4 : i;
                if (!inside(P, x + 2, y + 2.4)) { i = 2; o.a = 1; }
                double ang = Math.Atan2(y - cy, (x - cx) * (P.H / P.W));
                if (!inside(P, x - 1.6, y - 1.6) && inside(P, x - 0.7, y - 0.7) && ang > -2.75 && ang < -1.55) { i = ang > -2.45 && ang < -1.8 ? 6 : 5; o.a = 1; }
                if (i == 2 && inside(P, x + 1, y + 1.2) && !inside(P, x + 2, y + 2.4) && ang > 0.3 && ang < 1.5) i = 4;
                return C[i];
            });
            double hx = round(cx - P.W * 0.27), hy = round(cy - P.H * 0.14);
            if (inside(P, hx - 1, hy) && inside(P, hx + 1, hy + 1)) { g.set(hx, hy, C[6]); g.set(hx, hy + 1, C[5]); }
        }

        private static void face(CritterGrid g, int[] C, Pose P, double t)
        {
            double yb = P.by - 1;
            const double ev = 0.47;
            double ey = round(yb - P.H * ev), ex = Math.Max(3, round(P.W * 0.16)), xc = round(P.lean * ev * P.H);
            bool air = P.q >= 0, shut = P.age < 0.16 && !air, blink = t > 0.22 && t < 0.29;
            double wind = t >= T_SQ && t < T_LIFT ? seg(t, T_SQ, T_UP) : 0;
            int look = air ? (P.q < 0.45 ? -1 : P.q > 0.7 ? 1 : 0) : 0;
            int eh = (int)clamp(round(4 * (1 + P.s * 0.8) - wind * 2 + (air && P.q < 0.6 ? 1 : 0)), 1, 5);
            foreach (int side in new[] { -1, 1 })
            {
                double x = xc + side * ex - (side > 0 ? 1 : 0);
                if (shut)
                {
                    int a = side < 0 ? 0 : 1, b = 1 - a;
                    g.set(x + a, ey - 1, C[0]); g.set(x + b, ey, C[0]); g.set(x + a, ey + 1, C[0]);
                    continue;
                }
                if (blink) { g.set(x, ey + 1, C[0]); g.set(x + 1, ey + 1, C[0]); continue; }
                double top = ey + 2 - eh + look;
                for (int k = 0; k < eh; k++) { g.set(x, top + k, C[0]); g.set(x + 1, top + k, C[0]); }
                g.set(x + (look > 0 ? 1 : 0), top + (look > 0 ? 1 : 0), C[6]);
                if (eh >= 4) g.set(x + 1, top + eh - 1, C[2]);
            }
            double my = round(yb - P.H * 0.31);
            if (air && P.q < 0.75) { g.set(xc, my, C[0]); g.set(xc - 1, my, C[0]); g.set(xc, my + 1, C[1]); g.set(xc - 1, my + 1, C[1]); }
            else if (!shut) { g.set(xc, my, C[1]); g.set(xc - 1, my, C[1]); }
        }

        private static void bubbleIn(CritterGrid g, int[] C, Pose P, double t)
        {
            if (t > POP) return;
            double v = lerp(0.18, 0.86, ease.inQuad(t / POP)), hw = halfW(v, P);
            double x = P.lean * v * P.H - hw * lerp(0.35, 0.05, t / POP), y = P.by - 1 - v * P.H;
            g.set(x, y, C[6]); g.set(x + 1, y, C[5]); g.set(x, y + 1, C[5]); g.set(x + 1, y + 1, C[4]);
        }

        private static Droplet droplet(int i, double seed, double age)
        {
            var r = rng(seed, i, 7);
            double a = -PI / 2 + r.range(-1.2, 1.2), sp = r.range(60, 118);
            int size = r.chance(0.35) ? 1 : r.chance(0.7) ? 2 : 3;
            double fa = a + PI / 2, x0 = sin(fa) * 21, y0 = -1 - cos(fa) * 12.5;
            var f = toss(x0, y0, cos(a) * sp * 0.75, sin(a) * sp, age, G, -1);
            var d = new Droplet { x = f.x, y = f.y, vx = f.vx, vy = f.vy, at = f.at, lx = f.lx, size = size, landed = f.landed };
            if (f.landed)
            {
                double home = (f.lx != 0 ? Math.Sign(f.lx) : 1) * (W0 / 2 - 2);
                double dur = Math.Min(0.55, 0.22 + Math.Abs(f.lx - home) / 60), u = seg(age - f.at - 0.14, 0, dur);
                d.x = lerp(f.lx, home, ease.inOutSine(u));
                d.k = 1 - u;
                d.gone = u >= 1;
                d.splat = clamp(1 - (age - f.at) / 0.14);
            }
            return d;
        }

        private static double puddleR(double t, Pose P)
        {
            if (P.q >= 0) return (W0 / Math.Sqrt(1.36) / 2 + 3) * (1 - 0.22 * P.q);
            return P.W / 2 + 3 + 9 * Math.Exp(-P.age * 5) * (1 - Math.Exp(-P.age * 40)) * (t >= T_LAND || t < T_SQ ? 1 : 0);
        }

        public override void draw(Painter p, double time, Opts o)
        {
            double seed = o.num("seed", 1), hop = o.num("hop", 24), t = shift(time, D, seed);
            var C = fit(o.colors("palette"), 7);
            var P = pose(t, hop);
            double yb = P.by - 1, age = P.age;
            var g = (grid ??= new CritterGrid(-30, -64, 60, 66));
            body(g, C, P);
            face(g, C, P, t);
            bubbleIn(g, C, P, t);
            g.outline((x, y, nx, ny) => ny < 0 && nx <= 0 && y < yb - P.H * 0.5 ? C[1] : C[0]);
            g.draw(p);

            if (t >= POP && t < POP + 0.16)
            {
                double k = (t - POP) / 0.16, x = P.lean * P.H - halfW(0.86, P) * 0.05, y = yb - P.H - 0.5;
                for (double a = 0; a < TAU; a += 0.6) p.dot(x + cos(a) * (1 + k * 3), y + sin(a) * (1 + k * 3) * 0.7, C[6], 1.2 - k);
                foreach (int s in new[] { -1, 1 }) p.dot(x + s * (1 + k * 4), y - 1 - k * 6 + k * k * 4, C[5], 1.3 - k);
                p.glow(x, y, 6, C[5], 0.4 * (1 - k));
            }

            for (int i = 0; i < NDROP; i++)
            {
                var f = droplet(i, seed, age);
                if (f.landed || inside(P, f.x, f.y)) continue;
                double sv = orOne(hypot(f.vx, f.vy)), ux = f.vx / sv, uy = f.vy / sv, L = Math.Min(2.5, sv / 50);
                p.line(f.x - ux * L, f.y - uy * L, f.x, f.y, C[3]);
                if (f.size >= 2) { p.px(f.x - 1, f.y, C[4]); p.px(f.x - 1, f.y + 1, C[3]); p.px(f.x, f.y + 1, C[2]); }
                if (f.size >= 3) { p.px(f.x + 1, f.y, C[3]); p.px(f.x - 1, f.y - 1, C[4]); p.px(f.x, f.y - 1, C[5]); }
                p.px(f.x, f.y, f.size >= 2 ? C[6] : C[5]);
                p.glow(f.x, f.y, 5 + f.size, C[4], 0.32);
            }

            cycle(t, D, 7, seed * 13 + 1, r => r.range(1.2, 1.8), (ag, L, r, i) =>
            {
                double k = ag / L, x = r.range(-24, 24) + sin(ag * 2.1 + i * 1.7) * 3, y = -2 - r.range(9, 17) * ag - 5 * ag * ag;
                double a = Math.Min(1, k * 4) * Math.Min(1, (1 - k) * 2.5), tw = 0.6 + 0.4 * sin(ag * 7 + i * 2.3);
                bool big = r.chance(0.35);
                p.dot(x, y, tw > 0.8 ? C[6] : C[5], a);
                if (big) { p.dot(x + 1, y, C[5], a); p.dot(x, y + 1, C[4], a); p.dot(x + 1, y + 1, C[4], a * 0.6); }
                p.glow(x, y, big ? 9 : 6, C[5], (big ? 0.45 : 0.32) * a * tw);
            });

            foreach (var (t0, dx) in DRIPS)
            {
                double a2 = wrap(t - t0, D);
                if (a2 > 0.6) continue;
                var P0 = pose(t0, hop);
                var f = toss(dx, P0.by - 0.5, 0, 12, a2, G, -1);
                if (!f.landed) { p.px(dx, f.y, C[5]); p.px(dx, f.y - 1, C[4]); p.glow(dx, f.y, 4, C[4], 0.3); }
                else if (a2 - f.at < 0.14)
                {
                    double k = (a2 - f.at) / 0.14;
                    foreach (int s2 in new[] { -1, 1 }) p.dot(dx + s2 * (1 + k * 3), -2 - k * 3 + k * k * 3, C[5], 1.2 - k);
                }
            }

            if (P.q > 0.4 && P.q < 0.64)
            {
                double k = sin(PI * seg(P.q, 0.4, 0.64));
                sparkle(p, P.lean * 0.8 * P.H - P.W * 0.21, yb - P.H * 0.8, 1 + 2.5 * k, C[6], C[5], 0.5 * k);
            }

            double cx = P.lean * P.H * 0.4, cy = yb - P.H * 0.45, near = clamp(1 + P.by / (hop * 1.1));
            double R = puddleR(t, P), br = 0.9 + 0.1 * sin((t / D) * TAU * 2);
            p.glow(cx * 0.5, -14, 64, C[3], 0.3 * br);
            p.glow(cx, cy, 30 + P.W * 0.3, C[4], 0.2);
            p.glow(cx, cy + 3, 14, C[5], 0.16);
            p.glow(0, -2, R * 1.3 + 6, C[4], 0.12 + 0.08 * near);
            if (t >= T_LAND || t < T_SQ) p.glow(0, -3, 40, C[5], 0.42 * Math.Exp(-age * 9));
        }

        public override void drawBack(Painter p, double time, Opts o)
        {
            double seed = o.num("seed", 1), hop = o.num("hop", 24), t = shift(time, D, seed);
            var C = fit(o.colors("palette"), 7);
            var P = pose(t, hop);
            double age = P.age, R = puddleR(t, P), hp = Math.Min(2.4, 0.9 + R * 0.06);

            for (int x = (int)Math.Floor(-R); x <= Math.Ceiling(R); x++)
            {
                double d = Math.Abs(x + 0.5) / R;
                if (d > 1) continue;
                int top = -1 - (int)round(Math.Sqrt(1 - d * d) * hp);
                for (int y = top; y <= 0; y++)
                {
                    int c = y == top ? C[5] : y == 0 ? C[2] : C[4];
                    if (d > 0.88) c = y == top ? C[4] : C[3];
                    if (y == top && d < 0.88)
                    {
                        double n = lnoise(t, D, 7, x * 0.18, 3) + lnoise(t, D, 4, x * 0.07, 4) * 0.6;
                        if (n > 0.55) c = C[6];
                    }
                    else if (y == top + 1 && d < 0.8 && lnoise(t, D, 3, x * 0.12, 5) > 0.3) c = C[5];
                    p.px(x, y, c);
                }
                if (d > 0.96) p.px(x, top - 1, C[1]);
            }

            cycle(t, D, 4, seed * 17 + 3, r => r.range(0.45, 0.75), (ag, L, r, _) =>
            {
                double x = r.range(-0.85, 0.85) * R, k = ag / L, rb = r.range(1.4, 2.6) * (0.3 + 0.7 * ease.outCubic(Math.Min(1, k * 1.25)));
                if (Math.Abs(x) < P.W / 2 + 1 && P.q < 0) return;
                double sy = -1 - round(Math.Sqrt(Math.Max(0, 1 - pow(x / R, 2))) * hp);
                if (k < 0.85)
                {
                    for (int y = (int)Math.Floor(sy - rb); y <= sy; y++)
                        for (int xx = (int)Math.Floor(x - rb - 1); xx <= Math.Ceiling(x + rb + 1); xx++)
                        {
                            double dx = xx + 0.5 - x, dy = y + 0.5 - sy, dd = hypot(dx, dy);
                            if (dd > rb + 0.5) continue;
                            if (dd > rb - 0.7) p.px(xx, y, dx < 0 && dy < -rb * 0.3 ? C[6] : C[4]);
                            else p.blend(xx, y, C[5], 0.3);
                        }
                    p.glow(x, sy - rb * 0.5, rb * 2 + 3, C[5], 0.2);
                }
                else
                {
                    double q = (k - 0.85) / 0.15;
                    foreach (var (dx, dy) in new[] { (1.0, 0.0), (-1.0, 0.0), (0.6, -0.7), (-0.6, -0.7), (0.0, -1.0) })
                        p.dot(x + dx * (2 + 3 * q), sy + dy * (2 + 3 * q), C[6], 1.2 - q);
                }
            });

            for (int i = 0; i < NDROP; i++)
            {
                var f = droplet(i, seed, age);
                if (!f.landed || f.gone) continue;
                int x = (int)round(f.x), w = f.size + (f.splat > 0 ? 1 : 0);
                for (int j = 0; j < w; j++) p.px(x - (w >> 1) + j, -1, j == 0 ? C[5] : C[4]);
                if (f.size >= 2 && f.splat <= 0) { p.px(x, -2, C[5]); p.px(x - 1, -2, C[4]); }
                p.px(x, 0, C[3]);
                int dir = Math.Sign(f.lx - f.x);
                for (int j = 1; j < Math.Min(8, Math.Abs(f.lx - f.x)); j++) p.dot(x + dir * j, 0, C[2], 0.7 - j * 0.08);
                p.glow(x, -1, 5, C[4], 0.25 * f.k + 0.1);
            }

            if (t >= T_LIFT && t < SNAP)
            {
                double bot = P.by - 1, u = (t - T_LIFT) / (SNAP - T_LIFT);
                for (int y = (int)Math.Floor(bot); y < 0; y++)
                {
                    double m = sin(((y - bot) / -bot) * PI);
                    p.px(-1, y, C[4]);
                    if (m * u < 0.45) p.px(0, y, C[3]);
                }
            }
            else if (t >= SNAP && t < SNAP + 0.3)
            {
                double a2 = t - SNAP, ys = pose(SNAP, hop).by - 1;
                var f = toss(-1, ys * 0.45, 0, 0, a2, G * 1.3, -2);
                if (!f.landed) { p.px(-1, f.y, C[5]); p.px(-1, f.y - 1, C[3]); }
                double nub = 3 * (1 - a2 / 0.12);
                for (int j = 0; j < nub; j++) p.px(-1, P.by + j, j == 0 ? C[3] : C[4]);
            }
        }
    }
}
