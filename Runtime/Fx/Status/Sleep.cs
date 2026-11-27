// The shaded, outlined letters are
// adapted from Sprite Fusion's open-source heal (https://www.spritefusion.com/pixel-art-vfx/heal),
// MIT License, Copyright (c) 2026 Hugo Duprez.
// port-of: src/fx/status/sleep.js@c0048fcc7b959011fccee93dce8a5ed24be3f213
using System;
using System.Collections.Generic;
using static PixelFx.Px;

namespace PixelFx.Effects
{
    public sealed class Sleep : Effect
    {
        public const string ID = "status/sleep";

        private static readonly Meta META = new Meta
        {
            name = "Sleep",
            desc = "Fast asleep: eyes shut, soft outlined Zs float up off the head one after another, swaying and growing as they rise, dream motes drift, a slow breathing glow.",
            tags = new[] { "status", "sleep", "zzz", "rest", "debuff", "loop" },
            size = new double[] { 60, 82 },
            origin = new double[] { 26, 74 },
            duration = 2.4,
            loop = true,
            fps = 30,
            bg = "ground",
            actor = 2,
            options = new Opts { ["palette"] = new[] { "#1a1636", "#3c3a7a", "#6f78c8", "#a9b8f0", "#dfe6ff", "#ffffff" }, ["seed"] = 3.0 },
        };

        public override Meta meta => META;

        private static readonly Pose NOD = Pose.of("turn", 0.9, "crouch", 1, "lean", 1, "hy", 2, "fx", -6, "fy", -14, "bx", 7, "by", -14, "ffx", -2, "fbx", 3);
        private static readonly Act ACT = new Act
        {
            onBody = true,
            poses = new List<Key>
            {
                new Key(0, NOD),
                new Key(1.2, NOD.with(Pose.of("crouch", 2, "lean", 2, "hy", 3))),
                new Key(2.4, NOD),
            },
        };

        public override Act act => ACT;

        private const double D = 2.4;
        private const int NZ = 3;

        private static readonly Func<int, int, char>[] ZS =
        {
            StatusLib.bitmap(new[] { "#####", "...#.", "..#..", ".#...", "#####" }),
            StatusLib.bitmap(new[] { "#######", ".....#.", "....#..", "...#...", "..#....", ".#.....", "#######" }),
            StatusLib.bitmap(new[] { ".#######.", "#########", "......##.", ".....##..", "....##...", "...##....", "..##.....", "#########", ".#######." }),
            StatusLib.bitmap(new[] { ".#########.", "###########", ".......###.", "......###..", ".....###...", "....###....", "...###.....", "..###......", ".###.......", "###########", ".#########." }),
        };

        private static (double x, double y, int size, double k) zAt(Actor a, int i, double u)
        {
            double side = i % 2 != 0 ? 1 : 0.6, x0 = a.x + a.w * 0.78, y0 = a.y + 7;
            double x = x0 + 13 * side * u + 2.5 * sin(TAU * 1.1 * u + i * 2.1), y = y0 - 32 * (1 - pow(1 - u, 1.35));
            int size = u < 0.18 ? 0 : u < 0.42 ? 1 : u < 0.68 ? 2 : 3;
            double k = Math.Min(1, u / 0.06);
            return (x, y, size, k);
        }

        private static void shut(Painter p, Actor a)
        {
            foreach (var e in StatusLib.eyes(a))
            {
                foreach (var (x, y) in e.px) p.px(a.x + x, a.y + y, e.skin);
                double yLine = a.y + e.y1 - 1;
                for (var x = e.x0; x <= e.x1; x++) p.px(a.x + x, yLine, unchecked((int)0xff1f1726));
                p.px(a.x + e.x0 - 1, yLine - 1, unchecked((int)0xff1f1726));
                p.px(a.x + e.x1 + 1, yLine - 1, unchecked((int)0xff1f1726));
            }
        }

        public override void draw(Painter p, double t, Opts o)
        {
            var C = fit(o.colors("palette"), 6);
            var a = o.as_<Actor>("actor");
            double breath = 0.5 + 0.5 * sin((t / D) * TAU * 2);
            shut(p, a);
            p.glow(0, a.y + 10, 24, C[3], 0.1 + 0.1 * breath);
            double seed = o.num("seed");
            cycle(t, D, 5, seed + 6, D, (age, life, r, _) =>
            {
                double u = age / life, x = a.x + a.w * r.range(0.3, 1.1) + sin(u * TAU + r.next() * TAU) * 3, y = a.y + r.range(-6, 8) - u * 10;
                double rad = r.range(3, 5) * (0.8 + 0.4 * u), k = sin(PI * u);
                p.glow(x, y, rad * 2.4, C[3], 0.1 * k);
            });
            cycle(t, D, 14, seed + 4, r => r.range(1.2, 2), (age, life, r, _) =>
            {
                double u = age / life, x = a.x + a.w * r.range(0.4, 1.1) + sin(age * 2 + r.next() * TAU) * 2, y = a.y + r.range(0, 10) - age * r.range(10, 18);
                double tw = sin(PI * u) * (0.6 + 0.4 * sin(age * 9 + r.next() * TAU));
                if (tw < 0.15) return;
                sparkle(p, x, y, tw > 0.7 && r.next() < 0.4 ? 1 : 0, C[4], C[3], 0.3 * tw);
                p.dot(x, y, tw > 0.6 ? C[5] : C[4], tw * 1.3);
            });
            var zs = new List<(int i, double u)>(NZ);
            for (var i = 0; i < NZ; i++) zs.Add((i, ((((t - (i * D) / NZ) % D) + D) % D) / D));
            sort(zs, (p1, p2) => p2.u.CompareTo(p1.u));
            foreach (var (i, u) in zs)
            {
                var z = zAt(a, i, u);
                if (u > 0.9)
                {
                    double k = (u - 0.9) / 0.1;
                    for (var j = 0; j < 7; j++)
                    {
                        double an = (j / 7.0) * TAU + i, d = 3 + 6 * Math.Sqrt(k);
                        p.dot(z.x + cos(an) * d, z.y + sin(an) * d * 0.8, j % 2 != 0 ? C[4] : C[5], 1.2 - k);
                    }
                    p.glow(z.x, z.y, 10, C[3], 0.25 * (1 - k));
                    continue;
                }
                for (var j = 1; j <= 6; j++)
                {
                    var q = zAt(a, i, Math.Max(0, u - j * 0.025));
                    if (j % 2 == 0 || u - j * 0.025 < 0.05) continue;
                    p.dot(q.x - 1, q.y + 4 + q.size, C[3], (1 - j / 7.0) * 0.9);
                }
                bool old = u > 0.78;
                int[] R = old ? new[] { C[0], C[1], C[2], C[3] } : new[] { C[1], C[2], C[3], C[4] };
                StatusLib.icon(p, z.x, z.y, 7, ZS[z.size], R, z.k);
                if (!old) p.px(z.x - 2 - z.size, z.y - 2 - z.size * 0.8, C[5]);
                p.glow(z.x, z.y, 7 + z.size * 3, C[3], (old ? 0.12 : 0.26) * z.k);
            }
        }
    }
}
