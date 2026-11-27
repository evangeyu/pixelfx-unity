// The banded after-images, the dotted speed lines with bright heads and the kicked-up dust are
// adapted from Sprite Fusion's open-source movement dash (https://www.spritefusion.com/pixel-art-vfx/movement),
// MIT License, Copyright (c) 2026 Hugo Duprez.
// port-of: src/fx/status/haste.js@d2aed910ebdf4925e2bbd568af5aa6d049e88d6
using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using static PixelFx.Px;

namespace PixelFx.Effects
{
    public sealed class Haste : Effect
    {
        public const string ID = "status/haste";

        private static readonly Meta META = new Meta
        {
            name = "Haste",
            desc = "Sped up: striped after-images stream out behind, speed lines whip past, dust kicks off the heels and the leading edge catches the wind. Faces right.",
            tags = new[] { "status", "haste", "speed", "fast", "buff", "directional", "loop" },
            size = new double[] { 100, 56 },
            origin = new double[] { 64, 48 },
            duration = 1.2,
            loop = true,
            fps = 30,
            bg = "ground",
            actor = 2,
            options = new Opts { ["palette"] = new[] { "#4c25ab", "#773ae4", "#5b6cff", "#5eb0ff", "#a3dcff", "#ccf6ff", "#ffffff" }, ["dust"] = "#8a8090", ["seed"] = 4.0 },
        };

        public override Meta meta => META;

        private static readonly Pose RUN = Pose.of("turn", 0.25, "lean", 4);
        private static readonly Pose R1 = RUN.with(Pose.of("crouch", 3, "ffx", 12, "ffy", -5, "fbx", -10, "fby", -8, "toeB", true, "fx", -7, "fy", -19, "bx", 12, "by", -27));
        private static readonly Pose R2 = RUN.with(Pose.of("crouch", 1, "ffx", 4, "ffy", -8, "fbx", -1, "fby", -5, "fx", 3, "fy", -18, "bx", 5, "by", -19));
        private static readonly Pose R3 = RUN.with(Pose.of("crouch", 3, "ffx", -10, "ffy", -8, "toeF", true, "fbx", 12, "fby", -5, "fx", 14, "fy", -27, "bx", -5, "by", -19));
        private static readonly Pose R4 = RUN.with(Pose.of("crouch", 1, "ffx", -1, "ffy", -5, "fbx", 4, "fby", -8, "fx", 5, "fy", -19, "bx", 3, "by", -18));

        private static readonly Act ACT = new Act
        {
            onBody = true,
            follow = 0,
            poses = new List<Key>
            {
                new Key(0, R1),
                new Key(0.1, R2, "snap"),
                new Key(0.2, R3, "snap"),
                new Key(0.3, R4, "snap"),
                new Key(0.4, R1, "snap"),
                new Key(0.5, R2, "snap"),
                new Key(0.6, R3, "snap"),
                new Key(0.7, R4, "snap"),
                new Key(0.8, R1, "snap"),
                new Key(0.9, R2, "snap"),
                new Key(1, R3, "snap"),
                new Key(1.1, R4, "snap"),
                new Key(1.2, R1, "snap"),
            },
        };

        public override Act act => ACT;

        private const double D = 1.2;
        private static readonly int[] EVERY = { 0, 3, 4, 0 };

        [ThreadStatic] private static ConditionalWeakTable<Mask, (int x, int y, int v)[]> _LEVELS;
        private static ConditionalWeakTable<Mask, (int x, int y, int v)[]> LEVELS => _LEVELS ??= new ConditionalWeakTable<Mask, (int x, int y, int v)[]>();

        private static (int x, int y, int v)[] levels(Actor a)
        {
            if (LEVELS.TryGetValue(a.mask, out var cached)) return cached;
            var S = StatusLib.shape(a);
            var l = new (int, int, int)[S.body.Count];
            for (var i = 0; i < S.body.Count; i++)
            {
                var (x, y) = S.body[i];
                double v = luma(StatusLib.colorAt(a, x, y));
                l[i] = (x, y, v < 0.24 ? 1 : v < 0.66 ? 2 : 3);
            }
            LEVELS.Add(a.mask, l);
            return l;
        }

        private static void lines(Painter p, int[] C, Actor a, double t, double seed, bool front)
        {
            cycle(t, D, front ? 5 : 11, seed + (front ? 9 : 7), r => r.range(0.12, 0.26), (age, life, r, _) =>
            {
                double u = age / life, y = a.y + r.range(2, a.h - 3), len = r.range(10, 26) * (front ? 0.7 : 1);
                double x = r.range(-14, 4) - age * r.range(160, 240);
                for (var d = 0; d < len; d++)
                {
                    if (d > len * 0.45 && d % 2 != 0) continue;
                    p.dot(x + d, y, d < 2 ? C[6] : d < len * 0.4 ? C[5] : C[3], (1 - d / len) * (1 - u) * (front ? 0.7 : 1.1));
                }
                p.light(x, y, C[4], 0.4 * (1 - u));
            });
        }

        public override void drawBack(Painter p, double t, Opts o)
        {
            var C = fit(o.colors("palette"), 7);
            var a = o.as_<Actor>("actor");
            var L = levels(a);
            var S = StatusLib.shape(a);
            int f = (int)Math.Floor(t * 30);
            for (var g = 3; g >= 1; g--)
            {
                double dx = -g * 14 - round(rand(f >> 1, g, 3) * 1.6);
                int every = EVERY[g];
                int col = C[5 - g];
                p.outline(a.mask, a.x + dx, a.y, colorFn((mx, my) => g == 3 && (((int)mx + (int)my) % 2) != 0 ? 0 : col));
                if (every != 0)
                    foreach (var (x, y, v) in L)
                    {
                        if ((((y + f) % every) + every) % every != 0) continue;
                        p.px(a.x + x + dx, a.y + y, C[Math.Max(0, Math.Min(6, 5 - g + v - 2))]);
                    }
                p.glow(a.x + a.w / 2 + dx, a.y + a.h * 0.45, 16, C[3], 0.12 * (1 - g * 0.25));
            }
            foreach (var (x, y, dir) in S.side)
            {
                if (dir > 0 || (y + (f >> 1)) % 3 != 0) continue;
                int len = 3 + (int)Math.Floor(rand(y, f >> 1, 5) * 6);
                for (var d = 1; d <= len; d++) p.dot(a.x + x - d, a.y + y, d < 3 ? C[5] : C[4], 1 - (double)d / (len + 1));
            }
            lines(p, C, a, t, o.num("seed"), false);
            int dust = o.color("dust");
            cycle(t, D, 12, o.num("seed") + 5, r => r.range(0.45, 0.7), (age, life, r, i) =>
            {
                double u = age / life, foot = i % 2 != 0 ? -7 : 3;
                double x = foot + StatusLib.travel(-r.range(50, 100), 0, 3.5, age), y = -1.5 - StatusLib.travel(r.range(6, 18), 0, 3.5, age);
                double rad = r.range(2.6, 4.6) * (0.6 + 1 * u), k = pow(1 - u, 1.2) * Math.Min(1, u * 10);
                p.disc(x, y, rad, dust, k * 0.5);
                p.disc(x + rad * 0.05, y + rad * 0.08, rad * 0.74, dust, k * 0.62);
                p.disc(x - rad * 0.22, y - rad * 0.3, rad * 0.5, C[5], k * 0.25);
            });
        }

        public override void draw(Painter p, double t, Opts o)
        {
            var C = fit(o.colors("palette"), 7);
            var a = o.as_<Actor>("actor");
            var S = StatusLib.shape(a);
            int f15 = (int)Math.Floor(t * 15);
            foreach (var (x, y, dir) in S.side)
                if (dir > 0 && rand(x, y, f15) < 0.85) p.px(a.x + x, a.y + y, rand(y, f15, 2) < 0.3 ? C[6] : C[5]);
            lines(p, C, a, t, o.num("seed"), true);
            p.glow(-6, a.y + a.h * 0.5, 22, C[3], 0.16);
            p.glow(0, a.y + a.h * 0.45, 30, C[3], 0.16);
            p.glow(a.x + a.w, a.y + a.h * 0.5, 10, C[5], 0.12 + 0.06 * sin((t / D) * TAU * 3));
        }
    }
}
