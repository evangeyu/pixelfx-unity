// The fire (nested flame tongues with leaps and flicker, licks, flame puffs cooling to smoke, wandering embers,
// layered warm light) is adapted from Sprite Fusion's open-source fire
// (https://www.spritefusion.com/pixel-art-vfx/fire), MIT License, Copyright (c) 2026 Hugo Duprez.
// port-of: src/fx/critters/flying-skull.js@0e2ff5f742c831ec1c45ae9e414f14b500771223
using System;
using System.Collections.Generic;
using System.Linq;
using static PixelFx.Px;
using static PixelFx.Effects.CrittersLib;

namespace PixelFx.Effects
{
    public sealed class FlyingSkull : Effect
    {
        public const string ID = "critters/flying-skull";
        private static readonly Meta META = new Meta
        {
            name = "Flying skull",
            desc = "A cracked bone skull bobs in the air, jaw chattering, eyes burning, a fire roaring off its crown that sheds flame puffs, embers and smoke and throws warm light.",
            tags = new[] { "critter", "skull", "undead", "fire", "flying", "monster", "loop" },
            size = new double[] { 96, 132 },
            origin = new double[] { 48, 120 },
            duration = 2.4,
            loop = true,
            fps = 30,
            bg = "ground",
            options = new Opts
            {
                ["palette"] = new[] { "#4a1712", "#8a1f17", "#c9281f", "#f2561d", "#ff8a2a", "#ffc23d", "#ffe26b", "#fff3a6", "#ffffff" },
                ["bone"] = new[] { "#1a1114", "#3e2b2a", "#6b5144", "#9e8467", "#cdb892", "#efe2bf", "#fffaea" },
                ["hover"] = 40.0,
                ["floor"] = true,
                ["seed"] = 1.0,
            },
        };
        public override Meta meta => META;

        private const double D = 2.4;
        [ThreadStatic] private static CritterGrid grid;
        private static readonly int SOCKET = hex("#120a0c");
        [ThreadStatic] private static CritterSwarm swarm;
        private static readonly (int x, int y)[] NOSE = { (-1, 1), (0, 1), (-2, 2), (-1, 2), (0, 2), (1, 2), (-2, 3), (1, 3) };
        private static readonly (int x, int y)[] CRACK = { (4, -16), (4, -15), (5, -14), (5, -13), (4, -12), (5, -11), (6, -10), (6, -9) };

        private struct TongueSpec { public double x, h, w, n; public double? y; public bool front; }

        private static (double x, double y, double vx, double vy) at(double t, double hover)
        {
            double a = (t / D) * TAU;
            return (3 * sin(a), -hover + 3 * sin(2 * a + 0.5), (3 * TAU * cos(a)) / D, (6 * TAU * cos(2 * a + 0.5)) / D);
        }

        private static double burst(double t, double a, double b) => t <= a || t >= b ? 0 : pow(sin(PI * ((t - a) / (b - a))), 0.5);
        private static double flick(double t) => 0.74 + 0.16 * lnoise(t, D, 18, 0, 1) + 0.1 * lnoise(t, D, 46, 0, 2);

        private static int jaw(double t)
        {
            double ch = Math.Max(0, sin((t / D) * TAU * 22)), b1 = burst(t, 0.15, 0.75), b2 = burst(t, 1.3, 1.95);
            double gape = burst(t, 1.95, 2.3);
            return (int)round(Math.Max(ch * 2.4 * Math.Max(b1, b2), gape * 3.4));
        }

        private static bool inCranium(double x, double y) => pow(x / 11.0, 2) + pow((y + 6) / 10.5, 2) <= 1;
        private static bool inFace(double x, double y) => y >= -3 && y <= 6.5 && Math.Abs(x) <= lerp(10.2, 7.2, (y + 3) / 9.5);
        private static bool inSkull(double x, double y) => inCranium(x, y) || inFace(x, y);
        private static double browY(double x) => -6.6 + (8.5 - Math.Abs(x)) * 0.3;
        private static bool inSocket(double x, double y) => pow((Math.Abs(x) - 5.1) / 3.3, 2) + pow((y + 2.9) / 3.3, 2) <= 1 && y > browY(x);
        private static double topY(double x) => -6 - 10.5 * Math.Sqrt(Math.Max(0, 1 - pow(x / 11.0, 2)));

        private static bool inJaw(double x, double y, int jy)
        {
            double v = y - jy, hw = 7.4 - v * 0.45 - (v > 4 ? (v - 4) * 1.2 : 0);
            return v >= 0 && v <= 5.5 && Math.Abs(x) <= hw;
        }

        private static void skull(CritterGrid g, int[] B, int[] F, int open)
        {
            int warm = mix(B[6], F[6], 0.45), rim = mix(B[5], F[5], 0.3);
            const double lx = -4, ly = -15;
            bool lit(double x, double y, double k) => inSkull(lx + (x - lx) / k, ly + (y - ly) / k);
            g.clear();
            g.shade(-12, -17, 12, 8, (x, y) =>
            {
                if (!inSkull(x, y)) return 0;
                int c = lit(x, y, 0.45) ? B[5] : lit(x, y, 0.74) ? B[4] : B[3];
                if (Math.Abs(x) > 8.2 && y > -7 && y < -1) c = x < 0 ? B[3] : B[2];
                if (!inSkull(x + 2, y + 2.2) || (x > 0 && !inSkull(x + 2.6, y))) c = B[2];
                if (!inSkull(x + 1, y + 1.2) && y > 2) c = B[1];
                if (!inSkull(x, y - 1.5)) c = Math.Abs(x) < 7 ? warm : rim;
                else if (!inSkull(x, y - 2.5) && Math.Abs(x) < 6) c = rim;
                if (y > browY(x) - 1.2 && y < browY(x) + 0.4 && Math.Abs(x) > 1.6 && Math.Abs(x) < 8.6) c = x < 0 ? B[4] : B[3];
                if (Math.Abs(x) > 6.2 && Math.Abs(x) < 9.2 && y > 0 && y < 2) c = x < 0 ? B[5] : B[3];
                if (y > 6)
                {
                    if (Math.Abs(x) > 6.4) return 0;
                    int cx = (int)Math.Floor(x);
                    bool gap = cx == -6 || cx == -3 || cx == 2 || cx == 5;
                    c = gap ? B[1] : y < 7 ? (x < 0 ? B[5] : B[4]) : cx == -1 || cx == 0 ? B[3] : B[4];
                }
                return c;
            });
            g.shade(-9, -7, 9, 1, (x, y) =>
            {
                if (!inSocket(x, y)) return 0;
                if (!inSocket(x, y + 1.3)) return mix(B[2], F[4], 0.55);
                return SOCKET;
            });
            foreach (var (nx, ny) in NOSE) g.set(nx, ny, ny == 3 ? B[1] : SOCKET);
            g.set(-1, 3, B[2]); g.set(0, 3, B[2]);
            foreach (var (cx, cy) in CRACK) { g.set(cx, cy, B[1]); g.set(cx - 1, cy, B[5]); }
            g.set(7, -7, B[1]); g.set(8, -6, B[1]);
            int jy = 8 + open;
            g.shade(-8, 4, 8, jy + 6, (x, y) =>
            {
                double ax = Math.Abs(x);
                if (ax > 6.6 && ax < 8.1 && y > 4 && y < jy + 2) return x < 0 ? B[3] : B[2];
                if (y < jy || y > jy + 5.5) return 0;
                double v = y - jy, hw = 7.4 - v * 0.45 - (v > 4 ? (v - 4) * 1.2 : 0);
                if (ax > hw) return 0;
                if (v < 1.5)
                {
                    if (ax > 6) return x < 0 ? B[4] : B[3];
                    int cx = (int)Math.Floor(x);
                    bool gap = cx == -5 || cx == -2 || cx == 1 || cx == 4;
                    return gap ? B[1] : v < 1 ? B[5] : B[4];
                }
                return !inJaw(x + 1.6, y + 1.6, jy) ? B[1] : v < 2.5 ? (x < 0 ? B[4] : B[3]) : B[3];
            });
            if (open > 0) for (int y = 8; y < jy; y++) for (int x = -6; x <= 5; x++) g.set(x, y, y == jy - 1 ? mix(SOCKET, F[3], 0.5) : SOCKET);
            g.outline((x, y, nx, ny) => ny < 0 ? mix(B[0], F[1], 0.75) : B[0]);
        }

        private static List<TongueSpec> crown(double seed)
        {
            var outList = new List<TongueSpec>();
            for (int x = -10; x <= 10; x += 2)
                outList.Add(new TongueSpec { x = x, h = 13 + 13 * (1 - pow(x / 11.0, 2)), w = 2.3 + rand(x + 20, seed, 3) * 0.8, n = 37 + x * 3 + seed * 11, front = false });
            foreach (int s in new[] { -1, 1 })
                outList.Add(new TongueSpec { x = s * 11, y = -5, h = 10, w = 1.8, n = 61 + s * 13 + seed * 5, front = false });
            for (double x = -5; x <= 5; x += 2.5)
                outList.Add(new TongueSpec { x = x, h = 5 + 3 * rand(x * 4 + 20, seed, 5), w = 1.6, n = 91 + x * 5 + seed * 7, front = true });
            return outList;
        }

        private static double height(TongueSpec f, double t, double k)
        {
            double leap = Math.Max(0, lnoise(t, D, 6, f.n * 3.1, 70) - 0.55) * 1.6;
            return (f.h + 0.25 * f.h * lnoise(t, D, 8, f.n * 1.7, 5) + f.h * leap) * (0.9 + 0.1 * k);
        }

        private static void particles(Painter p, double t, Opts o, int[] heat, int[] F, bool back)
        {
            double seed = o.num("seed", 1), hover = o.num("hover", 40);
            bool floor = o.flag("floor");
            var sw = (swarm ??= new CritterSwarm()).begin(t);
            sw.ps.sparks = new[] { F[7], F[6], F[4], F[2] };
            if (back)
            {
                cycle(t, D, 15, seed * 7 + 1, r => r.range(1.7, 2.5), (age, L, r, _) =>
                {
                    var S0 = at(wrap(t - age, D), hover);
                    double x0 = S0.x + r.range(-6, 6), y0 = S0.y - 22 - r.range(0, 8);
                    var xy = Px.fly(x0, y0, r.range(-5, 5), -r.range(16, 26), age, -12, 1.2);
                    sw.add(P.SMOKE, xy.x + sin(age * 1.3 + r.next() * 6) * 3 * age, xy.y, 0, 0, age, L, mix(hex("#5b5566"), F[2], 0.3), r.range(2.8, 4.4), PF.BIG);
                });
                sw.draw(p);
                return;
            }
            cycle(t, D, 40, seed * 7 + 2, r => r.range(0.18, 0.36), (age, L, r, _) =>
            {
                var S0 = at(wrap(t - age, D), hover);
                bool side = r.chance(0.3);
                double a = side ? r.sign() * r.range(0.9, 1.45) : r.range(-0.8, 0.8);
                double x0 = S0.x + sin(a) * 10.5, y0 = S0.y - 6 - cos(a) * 10 - (side ? 0 : r.range(2, 10));
                var xy = Px.fly(x0, y0, r.range(-6, 6) + sin(a) * 6, -r.range(18, 34), age, -95, 3.2);
                firePuff(p, xy.x + sin(age * 17 + r.next() * 6) * 0.8, xy.y, 1 - age / L, r.range(1, 2.2), r.next() * 100, heat);
            });
            cycle(t, D, 18, seed * 7 + 3, 0.26, (age, L, r, _) =>
            {
                var S0 = at(wrap(t - age, D), hover);
                double fx = r.range(-10, 10), x0 = S0.x + fx, y0 = S0.y + topY(fx) - r.range(4, 16) * (1 - Math.Abs(fx) / 14);
                double kk = 1 - age / L, x = x0 + r.range(-3, 3) * age, y = y0 - r.range(12, 20) * age, rr = r.range(0.9, 1.7) * (0.4 + 0.6 * kk);
                p.circle(x, y, rr + 0.6, kk > 0.5 ? heat[5] : heat[6]);
                if (kk > 0.35) p.circle(x, y - 0.3, rr * 0.6, kk > 0.7 ? heat[2] : heat[4]);
            });
            cycle(t, D, 24, seed * 7 + 4, r => r.range(1, 2.4), (age, L, r, _) =>
            {
                var S0 = at(wrap(t - age, D), hover);
                double x0 = S0.x + r.range(-11, 11), y0 = S0.y - r.range(6, 24), s = r.next() * 100;
                var xy = Px.fly(x0, y0, r.range(-22, 22), -r.range(25, 70), age, -20, 1.6);
                sw.add(P.EMBER, xy.x + sin(age * 2.3 + s) * 4 * Math.Min(1, age), xy.y, 0, 0, age, L, F[4], r.chance(0.3) ? 2 : 1, 0, s);
            });
            if (floor)
                cycle(t, D, 5, seed * 7 + 5, r => r.range(0.9, 1.4), (age, L, r, _) =>
                {
                    var S0 = at(wrap(t - age, D), hover);
                    var b = CrittersLib.bounce(S0.x + r.range(-6, 6), S0.y - r.range(10, 18), r.range(-28, 28), -r.range(50, 110), age, 430, -0.5, 0.42);
                    sw.add(P.SPARK, b.x, b.y, b.rest ? 0.1 : b.vx, b.rest ? 0 : b.vy, age, L, 0, 1, 0, r.next() * 100);
                });
            sw.draw(p);
        }

        public override void draw(Painter p, double time, Opts o)
        {
            double seed = o.num("seed", 1), hover = o.num("hover", 40), t = shift(time, D, seed);
            var F = fit(o.colors("palette"), 9);
            var heat = F.Reverse().ToArray();
            var B = fit(o.colors("bone"), 7);
            var S = at(t, hover);
            double k = flick(t), lean = clamp(-S.vx / 60, -0.8, 0.8), stretch = clamp(S.vy / 90, -0.3, 0.45);
            var tongues = crown(seed).OrderByDescending(f => Math.Abs(f.x)).ToList();
            double X = round(S.x), Y = round(S.y);
            double lick(TongueSpec f) => lnoise(t, D, 5, f.n, 40) * 2 + lean * height(f, t, k) * 0.9 - clamp(f.x * 0.25, -2, 2);

            for (int li = 0; li < 4; li++)
                foreach (var f in tongues)
                    if (!f.front) tongue(p, X + f.x, Y + (f.y ?? topY(f.x) + 3), height(f, t, k) * (1 + stretch), f.w * (1 - 0.25 * Math.Abs(lean)), lick(f), t, D, f.n, heat, li);

            particles(p, t, o, heat, F, true);
            var g = (grid ??= new CritterGrid(-14, -20, 28, 40));
            skull(g, B, F, jaw(t));
            g.draw(p, 1, X, Y);

            foreach (int s in new[] { -1, 1 })
            {
                double ex = X + s * 5.1 - 0.5, ey = Y - 2.4, fl = 0.75 + 0.25 * lnoise(t, D, 30, s * 9, 12);
                p.px(ex, ey, heat[0]); p.px(ex + 1, ey, heat[1]); p.px(ex, ey + 1, heat[2]); p.px(ex + 1, ey + 1, heat[3]);
                if (fl > 0.8) { p.px(ex, ey - 1, heat[3]); p.px(ex + 1, ey - 1, heat[5]); }
                p.glow(ex + 1, ey + 1, 6, F[5], 0.45 * fl);
                p.glow(ex + 1, ey + 0.5, 3, F[7], 0.5 * fl);
            }

            int open = jaw(t);
            if (open > 0) p.glow(X, Y + 8 + open * 0.5, 4 + open * 2, F[5], 0.25 * open);
            for (int i = 0; i < 9; i++)
            {
                var r = rng(seed, i, 21);
                double born = 1.98 + i * 0.03, age = wrap(t - born, D), L = r.range(0.25, 0.45);
                if (age >= L) continue;
                var S0 = at(born, hover);
                var xy = Px.fly(S0.x + r.range(-3, 3), S0.y + 11, r.range(-22, 22), r.range(40, 75), age, -70, 3.5);
                firePuff(p, xy.x, xy.y, 1 - age / L, r.range(1.1, 2), r.next() * 100, heat);
            }

            for (int li = 0; li < 4; li++)
                foreach (var f in tongues)
                    if (f.front) tongue(p, X + f.x, Y + topY(f.x) + 1.5, height(f, t, k) * (1 + stretch), f.w, lick(f) * 0.6, t, D, f.n, heat, li);

            particles(p, t, o, heat, F, false);
            double br = 0.92 + 0.08 * sin((t / D) * TAU * 2);
            p.glow(X + lean * 4, Y - 20, 74 * br * (0.9 + 0.1 * k), mix(F[4], F[5], 0.5), 0.48 * k);
            p.glow(X, Y - 21, 24, F[6], 0.3 * k);
            p.glow(X, Y - 15, 9, F[8], 0.16 * k);
        }

        public override void drawBack(Painter p, double time, Opts o)
        {
            if (!o.flag("floor")) return;
            double seed = o.num("seed", 1), hover = o.num("hover", 40), t = shift(time, D, seed);
            var F = fit(o.colors("palette"), 9);
            var S = at(t, hover);
            double k = flick(t);
            shadow(p, S.x, 0, 9, 1.6, hex("#0d0a12"), 0.6);
            for (int x = -30; x <= 30; x += 6) p.glow(S.x + x, -1, 20, mix(F[4], F[5], 0.5), 0.15 * k * (1 - Math.Abs(x) / 40.0));
        }
    }
}
