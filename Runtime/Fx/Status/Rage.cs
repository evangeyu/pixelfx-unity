// The shaded, outlined anger mark and the embers are
// adapted from Sprite Fusion's open-source heal and fire (https://www.spritefusion.com/pixel-art-vfx/heal),
// MIT License, Copyright (c) 2026 Hugo Duprez.
// port-of: src/fx/status/rage.js@171b95ca44b8303b29e172f9ad24058948b2b731
using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using static PixelFx.Px;

namespace PixelFx.Effects
{
    public sealed class Rage : Effect
    {
        public const string ID = "status/rage";

        private static readonly Meta META = new Meta
        {
            name = "Rage",
            desc = "Seething: the body judders on every heartbeat, an anger mark throbs at the temple, eyes burn, steam jets off the head, stress lines flash out and the floor cracks hot underfoot.",
            tags = new[] { "status", "rage", "berserk", "anger", "buff", "loop" },
            size = new double[] { 80, 80 },
            origin = new double[] { 40, 70 },
            duration = 1.2,
            loop = true,
            fps = 30,
            bg = "ground",
            actor = 2,
            options = new Opts
            {
                ["palette"] = new[] { "#1a0208", "#4a0612", "#8a0c1c", "#c81828", "#ff3040", "#ff7a7a", "#ffc8c8", "#ffffff" },
                ["heat"] = new[] { "#5a0a0a", "#c8281a", "#ff7a2a", "#ffd27a" },
                ["steam"] = "#f2e8ee",
                ["seed"] = 6.0,
            },
        };

        public override Meta meta => META;

        private static readonly Pose SEETHE = Pose.of("turn", 1, "crouch", 4, "fx", -13, "fy", -19, "bx", 13, "by", -19, "ffx", -8, "fbx", 9);
        private static readonly Pose THUD = SEETHE.with(Pose.of("crouch", 6, "fy", -23, "by", -23));
        private static readonly Act ACT = new Act
        {
            onBody = true,
            poses = new List<Key>
            {
                new Key(0, SEETHE),
                new Key(0.05, THUD, "snap"),
                new Key(0.17, SEETHE, "snap"),
                new Key(0.29, THUD.with(Pose.of("crouch", 5)), "snap"),
                new Key(0.4, SEETHE, "snap"),
                new Key(1.2, SEETHE),
            },
        };

        public override Act act => ACT;

        private const double D = 1.2, LUB = 0.05, DUB = 0.29, G = 760;
        private static double pulse(double t, double at, double w = 0.06) => exp(-pow((((((t - at) % D) + D + D / 2) % D) - D / 2) / w, 2));
        private static double beat(double t) => pulse(t, LUB) + 0.65 * pulse(t, DUB);
        private static double since(double t, double at) => (((t - at) % D) + D) % D;
        private static bool shaking(double t) => since(t, LUB - 0.02) < 0.13 || since(t, DUB - 0.02) < 0.09;

        public override double actorAlpha(double t, Opts o) => shaking(t) ? 0 : 1;

        private static readonly Func<int, int, char>[] MARK =
        {
            StatusLib.bitmap(new[] { "..#.#..", "..#.#..", "##...##", ".......", "##...##", "..#.#..", "..#.#.." }),
            StatusLib.bitmap(new[] { "...#.#...", "...#.#...", "..##.##..", "###...###", ".........", "###...###", "..##.##..", "...#.#...", "...#.#..." }),
        };

        [ThreadStatic] private static ConditionalWeakTable<Mask, Dictionary<(double seed, bool trace), List<List<(double x, double y)>>>> _CRACKS;
        private static ConditionalWeakTable<Mask, Dictionary<(double seed, bool trace), List<List<(double x, double y)>>>> CRACKS => _CRACKS ??= new ConditionalWeakTable<Mask, Dictionary<(double seed, bool trace), List<List<(double x, double y)>>>>();

        private static List<List<(double x, double y)>> cracks(Actor a, double seed)
        {
            if (!CRACKS.TryGetValue(a.mask, out var map))
            {
                map = new Dictionary<(double, bool), List<List<(double, double)>>>();
                CRACKS.Add(a.mask, map);
            }
            var key = (seed, Rng.traceOn);
            if (map.TryGetValue(key, out var cached)) return cached;
            var S = StatusLib.shape(a);
            var (fl, fr) = S.rows[S.h - 1];
            var R = new Rng(seed * 31 + 7);
            var @out = new List<List<(double, double)>>();
            foreach (var (x0, dir) in new[] { (a.x + fl + 2, -1), (a.x + fr - 1, 1), (a.x + (fl + fr) / 2.0, -1), (a.x + (fl + fr) / 2.0 + 1, 1) })
            {
                double x = x0, y = 0.5;
                var pts = new List<(double, double)> { (x, y) };
                int n = R.Int(5, 9);
                for (var i = 0; i < n; i++)
                {
                    x += dir * R.range(1.2, 2.4);
                    y = clamp(y + R.range(-0.9, 0.9), 0, 2.5);
                    pts.Add((x, y));
                    if (i > 1 && R.chance(0.3))
                        @out.Add(new List<(double, double)> { (x, y), (x + dir * R.range(1, 2), clamp(y + R.sign() * R.range(0.6, 1.4), 0, 3)) });
                }
                @out.Add(pts);
            }
            map[key] = @out;
            return @out;
        }

        public override void drawBack(Painter p, double t, Opts o)
        {
            var C = fit(o.colors("palette"), 8);
            var Hh = fit(o.colors("heat"), 4);
            var a = o.as_<Actor>("actor");
            double b = beat(t), stamp = exp(-since(t, LUB) / 0.18);
            cycle(t, D, 9, o.num("seed") + 2, r => r.range(0.7, 1.1), (age, life, r, _) =>
            {
                double u = age / life, x0 = r.range(-16, 16), y = a.y + r.range(10, 40) - age * r.range(14, 22), len = r.range(6, 11), ph = r.range(0, TAU);
                double k = sin(PI * u) * 0.55;
                for (var d = 0; d < len; d++)
                    p.dot(x0 - len / 2 + d, y + round(sin(d * 0.9 + ph + age * 12) * 0.8), d % 3 != 0 ? C[2] : C[1], k * (1 - Math.Abs(d / len - 0.5) * 1.4));
            });
            p.shade(-30, -4, 30, 8, (x, y, @out) =>
            {
                double d = hypot(x / 28, (y - 0.5) / 4.5);
                if (d < 1)
                {
                    @out.l = C[3];
                    @out.k = (0.2 + 0.3 * b) * (1 - d) * (1 - d);
                }
                return 0;
            });
            double heat = 0.25 + 0.75 * stamp;
            foreach (var pts in cracks(a, o.num("seed")))
                for (var i = 1; i < pts.Count; i++)
                {
                    var (x0, y0) = pts[i - 1];
                    var (x1, y1) = pts[i];
                    double far = (double)i / pts.Count;
                    p.line(x0, y0, x1, y1, heat * (1 - far * 0.6) > 0.6 ? Hh[3] : heat * (1 - far * 0.5) > 0.35 ? Hh[2] : Hh[1]);
                    if (i % 2 != 0) p.glow(x1, y1, 4, Hh[2], 0.25 * heat * (1 - far * 0.5));
                }
        }

        public override void draw(Painter p, double t, Opts o)
        {
            var C = fit(o.colors("palette"), 8);
            var Hh = fit(o.colors("heat"), 4);
            var a = o.as_<Actor>("actor");
            var S = StatusLib.shape(a);
            double b = beat(t);
            int steam = o.color("steam");
            bool shake = shaking(t);
            double dx = shake ? ((int)Math.Floor(t * 60) % 2 != 0 ? 1 : -1) : 0;
            double dy = shake && since(t, LUB - 0.02) < 0.06 ? -1 : 0;
            foreach (var (mx, my) in S.body)
            {
                int c = StatusLib.colorAt(a, mx, my);
                double l = luma(c);
                bool skin = l > 0.55 && ((uint)c & 255) > (((uint)c >> 16) & 255) + 30;
                if (skin) p.px(a.x + mx + dx, a.y + my + dy, mix(c, C[4], 0.22 + 0.3 * b));
                else if (shake) p.px(a.x + mx + dx, a.y + my + dy, c);
            }
            foreach (var e in StatusLib.eyes(a))
            {
                double ex = a.x + dx, ey = a.y + dy;
                int inner = (e.x0 + e.x1) / 2.0 < a.w / 2.0 ? 1 : -1;
                foreach (var (x, y) in e.px) p.px(ex + x, ey + y, y == e.y0 ? C[7] : y == e.y0 + 1 ? C[6] : C[4]);
                int xi = inner > 0 ? e.x1 : e.x0, xo = inner > 0 ? e.x0 : e.x1;
                p.px(ex + xo - inner, ey + e.y0 - 2, unchecked((int)0xff1f1726));
                p.px(ex + xo, ey + e.y0 - 2, unchecked((int)0xff1f1726));
                p.px(ex + xi, ey + e.y0 - 1, unchecked((int)0xff1f1726));
                p.glow(ex + (e.x0 + e.x1 + 1) / 2.0, ey + e.y0 + 1, 5, C[5], 0.35 + 0.35 * b);
            }
            bool big = pulse(t, LUB + 0.02, 0.05) > 0.35 || pulse(t, DUB + 0.02, 0.04) > 0.6;
            double mxMark = a.x + a.w * 0.86 + dx, myMark = a.y + 3 + dy;
            StatusLib.icon(p, mxMark, myMark, 5, MARK[big ? 1 : 0], new[] { C[0], C[3], C[4], C[5] });
            p.px(mxMark - (big ? 3 : 2), myMark - (big ? 3 : 2), C[6]);
            p.glow(mxMark, myMark, 8, C[4], 0.25 + 0.4 * b);
            foreach (var (at, n, power) in new[] { (LUB + 0.04, 7, 1.0), (DUB + 0.04, 4, 0.75) })
                foreach (var side in new[] { -1, 1 })
                    for (var i = 0; i < n; i++)
                    {
                        double age = since(t, at + i * 0.016), life = 0.22 + 0.12 * rand(i, side, 3);
                        if (age >= life) continue;
                        double u = age / life, ang = -PI / 2 + side * (0.5 + 0.2 * rand(i, side, 5)), sp = (90 + 40 * rand(i, side, 7)) * power;
                        double x = side * a.w * 0.36 + cos(ang) * StatusLib.travel(sp, 0, 7, age), y = a.y + 3 + sin(ang) * StatusLib.travel(sp, 0, 7, age) - 8 * age;
                        double rad = (1 + 3.2 * Math.Sqrt(u)) * (0.8 + 0.4 * rand(i, side, 9)), k = Math.Min(1, u * 12) * pow(1 - u, 2);
                        p.disc(x, y, rad, steam, 0.7 * k);
                        p.disc(x - rad * 0.2, y - rad * 0.25, rad * 0.6, unchecked((int)0xffffffff), 0.6 * k);
                        if (u < 0.3) p.dot(x, y, unchecked((int)0xffffffff), 1 - u / 0.3);
                    }
            foreach (var (at, n, len) in new[] { (LUB, 8, 7.0), (DUB, 6, 5.0) })
            {
                double age = since(t, at);
                if (age > 0.2) continue;
                double k = age / 0.2;
                for (var i = 0; i < n; i++)
                {
                    double ang = -PI / 2 + ((i + 0.5) / n - 0.5) * 4.4, r0 = 15 + 6 * k, ca = cos(ang), sa = sin(ang), cy = a.y + 12;
                    var pts = new List<double[]>(4);
                    for (var j = 0; j <= 3; j++)
                    {
                        double r = r0 + (j / 3.0) * len, off = j % 2 != 0 ? 1.3 : -0.4;
                        pts.Add(new[] { ca * r - sa * off, cy + sa * r + ca * off });
                    }
                    p.polyline(pts, colorFn(u => u > 0.66 ? C[7] : u > 0.33 ? C[5] : C[4]), 1.2 - k);
                    p.glowLine(pts[0][0], pts[0][1], pts[3][0], pts[3][1], 3, C[4], 0.3 * (1 - k));
                }
            }
            double st = since(t, LUB);
            for (var i = 0; i < 10; i++)
            {
                double life = 0.5 + 0.5 * rand(i, 11), age = st - 0.02 * rand(i, 12);
                if (age < 0 || age > life) continue;
                double x = (rand(i, 13) - 0.5) * 30 + sin(age * 9 + i) * 1.5 * age, y = -1 + StatusLib.travel(-(40 + 50 * rand(i, 14)), -20, 1.6, age);
                StatusLib.ember(p, x, y, age / life, new[] { Hh[3], Hh[2], Hh[1] }, age + i);
            }
            for (var i = 0; i < 12; i++)
            {
                double vx = (rand(i, 21) - 0.5) * 90, vy = -(40 + 70 * rand(i, 22)), tt = st;
                double x = (rand(i, 23) - 0.5) * 18 + vx * tt, y = -1 + vy * tt + 0.5 * G * tt * tt;
                if (tt > 0.6 || y > 0) continue;
                p.px(x, y, i % 3 != 0 ? C[2] : unchecked((int)0xff6a5e72));
            }
            p.glow(0, a.y + 10, 26, C[4], 0.12 + 0.4 * b);
            p.glow(0, a.y + 22, 34, C[3], 0.08 + 0.18 * b);
        }
    }
}
