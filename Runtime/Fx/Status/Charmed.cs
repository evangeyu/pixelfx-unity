// The shaded, outlined hearts are
// adapted from Sprite Fusion's open-source heal (https://www.spritefusion.com/pixel-art-vfx/heal),
// MIT License, Copyright (c) 2026 Hugo Duprez.
// port-of: src/fx/status/charmed.js@4b49304cc5da9538e1adfbf880d20c04e9a8e975
using System;
using System.Collections.Generic;
using static PixelFx.Px;

namespace PixelFx.Effects
{
    public sealed class Charmed : Effect
    {
        public const string ID = "status/charmed";

        private static readonly Meta META = new Meta
        {
            name = "Charmed",
            desc = "Smitten: a big heart beats over the head, throwing a ring and a flush of light with every beat, little hearts float up, the eyes go pink and the cheeks blush.",
            tags = new[] { "status", "charm", "love", "hearts", "debuff", "loop" },
            size = new double[] { 60, 76 },
            origin = new double[] { 30, 68 },
            duration = 2.4,
            loop = true,
            fps = 30,
            bg = "ground",
            actor = 2,
            options = new Opts { ["palette"] = new[] { "#3a0a1e", "#7a1238", "#c4245a", "#f04e86", "#ff8ab0", "#ffc8da", "#ffffff" }, ["seed"] = 8.0 },
        };

        public override Meta meta => META;

        private static readonly Pose SWOON = Pose.of("turn", 1.1, "fx", -2, "fy", -28, "bx", 2, "by", -28, "armsFront", true, "ffx", -3, "fbx", 4);
        private static readonly Act ACT = new Act
        {
            onBody = true,
            poses = new List<Key>
            {
                new Key(0, SWOON.with(Pose.of("lean", -2))),
                new Key(0.6, SWOON.with(Pose.of("lean", 0, "crouch", 1))),
                new Key(1.2, SWOON.with(Pose.of("lean", 2))),
                new Key(1.8, SWOON.with(Pose.of("lean", 0, "crouch", 1))),
                new Key(2.4, SWOON.with(Pose.of("lean", -2))),
            },
        };

        public override Act act => ACT;

        private const double D = 2.4, BEAT = D / 2;
        private static readonly Func<int, int, char> HEART5 = StatusLib.bitmap(new[] { ".#.#.", "#####", "#####", ".###.", "..#.." });
        private static readonly Func<int, int, char> HEART7 = StatusLib.bitmap(new[] { ".##.##.", "#######", "#######", ".#####.", "..###..", "...#..." });
        private static double thump(double ph) => exp(-pow((ph - 0.04) / 0.07, 2)) + 0.6 * exp(-pow((ph - 0.26) / 0.07, 2));

        private static void hearts(Painter p, int[] C, Actor a, double t, double seed, bool back)
        {
            cycle(t, D, 12, seed + 4, r => r.range(1.3, 1.9), (age, life, r, i) =>
            {
                if ((i % 3 == 0) != back) return;
                double u = age / life, side = r.next() < 0.5 ? -1 : 1, ph = r.range(0, TAU);
                bool big = r.next() < 0.3;
                double x = side * r.range(4, 15) + sin(age * 4 + ph) * 2.2, y = a.y + r.range(8, 30) - age * r.range(14, 22);
                double k = Math.Min(1, u * 6);
                if (u > 0.88)
                {
                    double q = (u - 0.88) / 0.12;
                    sparkle(p, x, y, round(2 * (1 - q)), C[5], C[4], 0.4 * (1 - q));
                    return;
                }
                int[] R = back ? new[] { C[0], C[1], C[2], C[3] } : new[] { C[0], C[2], C[3], C[4] };
                StatusLib.icon(p, x, y, 4, big ? HEART7 : HEART5, R, k);
                if (!back) p.px(x - (big ? 2 : 1), y - 1, C[6]);
                p.glow(x, y, 6, C[3], (back ? 0.12 : 0.22) * k);
            });
        }

        public override void drawBack(Painter p, double t, Opts o)
        {
            var C = fit(o.colors("palette"), 7);
            var a = o.as_<Actor>("actor");
            double ph = ((t % BEAT) + BEAT) % BEAT, th = thump(ph);
            p.glow(0, a.y - 8, 26 + 8 * th, C[3], 0.16 + 0.22 * th);
            hearts(p, C, a, t, o.num("seed"), true);
        }

        public override void draw(Painter p, double t, Opts o)
        {
            var C = fit(o.colors("palette"), 7);
            var a = o.as_<Actor>("actor");
            double ph = ((t % BEAT) + BEAT) % BEAT, th = thump(ph);
            foreach (var e in StatusLib.eyes(a))
            {
                foreach (var (x, y) in e.px) p.px(a.x + x, a.y + y, y == e.y0 ? C[3] : C[2]);
                p.px(a.x + e.x0, a.y + e.y0 + 1, C[6]);
                int blush = mix(e.skin, C[3], 0.55), @out = e.x0 < a.w / 2 ? -1 : 1, bx = @out < 0 ? e.x0 - 1 : e.x1;
                p.px(a.x + bx, a.y + e.y1 + 1, blush);
                p.px(a.x + bx + 1, a.y + e.y1 + 1, blush);
            }
            hearts(p, C, a, t, o.num("seed"), false);
            double hx = 0, hy = a.y - 10, s = 5.6 * (1 + 0.24 * th);
            foreach (var (t0, kk) in new[] { (0.04, 1.0), (0.26, 0.6) })
            {
                double u = (ph - t0) / 0.5;
                if (u < 0 || u > 1) continue;
                double S1 = 5.6 * (1.25 + 1.3 * u);
                var outer = StatusLib.shaped(StatusLib.heartShape, S1);
                var inner = StatusLib.shaped(StatusLib.heartShape, S1 - 1.3);
                int E = (int)Math.Ceiling(S1 * 1.2) + 1;
                for (var dy = -E; dy <= E; dy++)
                    for (var dx = -E; dx <= E; dx++)
                        if (outer(dx, dy) != '\0' && inner(dx, dy) == '\0')
                            p.dot(hx + dx, hy + dy, u < 0.3 ? C[5] : C[4], (1 - u) * kk * 1.3);
            }
            StatusLib.icon(p, hx, hy, 9, StatusLib.shaped(StatusLib.heartShape, s), new[] { C[0], C[2], C[3], C[4] });
            p.px(hx - round(s * 0.55), hy - round(s * 0.45), C[6]);
            p.px(hx - round(s * 0.55) + 1, hy - round(s * 0.45), C[5]);
            p.px(hx - round(s * 0.55), hy - round(s * 0.45) + 1, C[5]);
            p.glow(hx, hy, 12 + 6 * th, C[4], 0.3 + 0.4 * th);
            if (th > 0.5) sparkle(p, hx + s * 0.9, hy - s * 0.8, round(3 * th), C[5], C[4], 0.4 * th);
            cycle(t, D, 8, o.num("seed") + 2, r => r.range(0.3, 0.5), (age, life, r, _) =>
            {
                double an = r.range(0, TAU), d = r.range(8, 15), u = age / life;
                sparkle(p, hx + cos(an) * d, hy + sin(an) * d * 0.8, round(1.6 * sin(PI * u)), C[5], C[4], 0.3 * sin(PI * u));
            });
        }
    }
}
