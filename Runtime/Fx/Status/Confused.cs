// The shaded, outlined question marks are
// adapted from Sprite Fusion's open-source heal (https://www.spritefusion.com/pixel-art-vfx/heal),
// MIT License, Copyright (c) 2026 Hugo Duprez.
// port-of: src/fx/status/confused.js@127974548645b8685f14f2b8c980cf2f88316fe6
using System;
using System.Collections.Generic;
using static PixelFx.Px;

namespace PixelFx.Effects
{
    public sealed class Confused : Effect
    {
        public const string ID = "status/confused";

        private static readonly Meta META = new Meta
        {
            name = "Confused",
            desc = "Head in a spin: a glowing spiral whirls over the head, question marks pop up round it and bob, the eyes dart left and right.",
            tags = new[] { "status", "confused", "confusion", "dizzy", "debuff", "loop" },
            size = new double[] { 60, 78 },
            origin = new double[] { 30, 70 },
            duration = 2.4,
            loop = true,
            fps = 30,
            bg = "ground",
            actor = 2,
            options = new Opts
            {
                ["palette"] = new[] { "#1e0f2e", "#4b2070", "#8a3ab0", "#c66ae0", "#f0a8ff", "#ffffff" },
                ["marks"] = new[] { "#2a1608", "#b0701a", "#ffd84a", "#fff4b8" },
                ["seed"] = 6.0,
            },
        };

        public override Meta meta => META;

        private static readonly Pose SHRUG = Pose.of("turn", 1, "fx", -13, "fy", -26, "bx", 14, "by", -26, "ffx", -3, "fbx", 4);
        private static readonly Act ACT = new Act
        {
            onBody = true,
            poses = new List<Key>
            {
                new Key(0, SHRUG.with(Pose.of("x", 0, "lean", -2))),
                new Key(0.6, SHRUG.with(Pose.of("x", 1, "lean", 1, "crouch", 1, "fy", -23, "by", -29, "fbx", 5, "fby", -6))),
                new Key(1.2, SHRUG.with(Pose.of("x", 2, "lean", 2))),
                new Key(1.8, SHRUG.with(Pose.of("x", 1, "lean", -1, "crouch", 1, "fy", -29, "by", -23, "ffx", -4, "ffy", -6))),
                new Key(2.4, SHRUG.with(Pose.of("x", 0, "lean", -2))),
            },
        };

        public override Act act => ACT;

        private const double D = 2.4;
        private static readonly Func<int, int, char>[] QS =
        {
            StatusLib.bitmap(new[] { ".###.", "#...#", "....#", "...#.", "..#..", ".....", "..#.." }),
            StatusLib.bitmap(new[] { ".####.", "##..##", "....##", "...##.", "..##..", "..##..", "......", "..##..", "..##.." }),
            StatusLib.bitmap(new[] { ".#####.", "##...##", "##...##", ".....##", "....##.", "...##..", "...##..", ".......", "...##..", "...##.." }),
        };
        private static readonly (double x, double y, double t0, int big)[] MARKS =
        {
            (-12, -5, 0, 2),
            (12, -8, 0.8, 1),
            (1, -17, 1.6, 2),
        };

        private static void spiral(Painter p, int[] C, double cx, double cy, double t)
        {
            double rot = (t / D) * TAU * 2, turns = 1.8, breathe = 1 + 0.08 * sin((t / D) * TAU * 4);
            const int n = 72;
            (double x, double y) at(double u)
            {
                double th = u * turns * TAU - rot, r = (0.8 + 6.6 * u) * breathe;
                return (cx + cos(th) * r, cy + sin(th) * r * 0.9);
            }
            for (var i = 1; i <= n; i++)
            {
                double u = (double)i / n;
                var (x0, y0) = at((double)(i - 1) / n);
                var (x1, y1) = at(u);
                if (u > 0.45) p.line(x0 + 0.5, y0 + 0.7, x1 + 0.5, y1 + 0.7, C[1]);
            }
            for (var i = 1; i <= n; i++)
            {
                double u = (double)i / n;
                var (x0, y0) = at((double)(i - 1) / n);
                var (x1, y1) = at(u);
                p.line(x0, y0, x1, y1, u > 0.88 ? C[5] : u > 0.62 ? C[4] : u > 0.3 ? C[3] : C[2]);
                if (i % 6 == 0) p.light(x1, y1, C[3], 0.4 * u);
            }
            var (hx, hy) = at(1);
            sparkle(p, hx, hy, 2, C[4], C[3], 0.5);
            p.glow(cx, cy, 13, C[3], 0.28);
        }

        public override void drawBack(Painter p, double t, Opts o)
        {
            var C = fit(o.colors("palette"), 6);
            var a = o.as_<Actor>("actor");
            p.glow(0, a.y - 7, 16, C[3], 0.22);
        }

        public override void draw(Painter p, double t, Opts o)
        {
            var C = fit(o.colors("palette"), 6);
            var M = fit(o.colors("marks"), 4);
            var a = o.as_<Actor>("actor");
            int look = ((int)Math.Floor((t / D) * 6) % 2) != 0 ? 1 : -1;
            foreach (var e in StatusLib.eyes(a))
            {
                foreach (var (x, y) in e.px) p.px(a.x + x, a.y + y, unchecked((int)0xff17121f));
                p.px(a.x + (look < 0 ? e.x0 : e.x1), a.y + e.y0, unchecked((int)0xffffffff));
            }
            spiral(p, C, 0, a.y - 7, t);
            foreach (var m in MARKS)
            {
                double age = (((t - m.t0) % D) + D) % D, life = 1.9;
                if (age > life) continue;
                double u = age / life, pop = ease.outBack(clamp(age / 0.16), 3), @out = clamp((u - 0.82) / 0.18);
                int size = Math.Max(0, roundi(m.big * pop * (1 - @out) + (pop > 1.1 ? 1 : 0)));
                double bob = sin(age * 5 + m.t0 * 3) * 1.6, tilt = sin(age * 3.3 + m.t0) * 0.8;
                if (pop < 0.3 || (@out > 0 && size == 0 && @out > 0.6)) continue;
                double x = m.x + tilt, y = a.y + m.y + bob - age * 2;
                if (age < 0.2)
                {
                    double k = age / 0.2;
                    for (var j = 0; j < 8; j++)
                    {
                        double an = (j / 8.0) * TAU + 0.2, d0 = 4 + 7 * k, d1 = d0 + 3 * (1 - k);
                        p.line(x + cos(an) * d0, y + sin(an) * d0, x + cos(an) * d1, y + sin(an) * d1, j % 2 != 0 ? M[2] : M[3], 1 - k);
                    }
                    p.glow(x, y, 16, M[2], 0.45 * (1 - k));
                }
                StatusLib.icon(p, x, y, 7, QS[Math.Min(2, size)], new[] { M[0], M[1], M[2], M[3] });
                p.glow(x, y, 10 + size * 2, M[2], 0.28 * (1 - @out));
            }
            cycle(t, D, 10, o.num("seed") + 2, r => r.range(0.35, 0.6), (age, life, r, _) =>
            {
                double th = r.range(0, TAU), u = age / life, d = 6 + age * r.range(12, 22);
                double x = cos(th) * d, y = a.y - 7 + sin(th) * d * 0.8;
                if (sin(PI * u) > 0.6 && r.next() < 0.5) sparkle(p, x, y, 1, C[4], C[3], 0.3);
                else p.dot(x, y, u < 0.5 ? C[5] : C[4], 1.2 - u);
            });
        }
    }
}
