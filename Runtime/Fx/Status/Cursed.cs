// The soft lit smoke puffs and the shaded, outlined skull are
// adapted from Sprite Fusion's open-source poison (https://www.spritefusion.com/pixel-art-vfx/poison),
// MIT License, Copyright (c) 2026 Hugo Duprez.
// port-of: src/fx/status/cursed.js@00358c595ae03f09fca39d379fdd13d17f6f8a1e
using System;
using System.Collections.Generic;
using static PixelFx.Px;

namespace PixelFx.Effects
{
    public sealed class Cursed : Effect
    {
        public const string ID = "status/cursed";

        private static readonly Meta META = new Meta
        {
            name = "Cursed",
            desc = "Hexed: violet smoke rises off the body in winding trails, a dark stain creeps up from the feet with a glowing edge, the eyes burn, a skull glitches in overhead.",
            tags = new[] { "status", "curse", "hex", "dark", "debuff", "shadow", "loop" },
            size = new double[] { 64, 84 },
            origin = new double[] { 32, 76 },
            duration = 2.4,
            loop = true,
            fps = 30,
            bg = "ground",
            actor = 2,
            options = new Opts { ["palette"] = new[] { "#0c0612", "#1f0f2e", "#3a1a55", "#5e2a85", "#8a3fc0", "#b86ef0", "#e0b0ff", "#ffffff" }, ["seed"] = 9.0 },
        };

        public override Meta meta => META;

        private static readonly Pose HUNCH = Pose.of("turn", 1, "crouch", 4, "lean", 3, "hy", 1, "fx", -7, "fy", -33, "bx", 8, "by", -33, "ffx", -3, "fbx", 4);
        private static readonly Act ACT = new Act
        {
            onBody = true,
            poses = new List<Key>
            {
                new Key(0, HUNCH),
                new Key(0.6, HUNCH.with(Pose.of("crouch", 5))),
                new Key(1.2, HUNCH.with(Pose.of("lean", 2))),
                new Key(1.8, HUNCH.with(Pose.of("crouch", 5))),
                new Key(2.4, HUNCH),
            },
        };

        public override Act act => ACT;

        private const double D = 2.4, IN = 0.5, HOLD = 0.75, OUT = 1.85, GONE = 2.1;
        private static readonly Func<int, int, char> SKULL = StatusLib.bitmap(new[]
        {
            "...#####...",
            ".#########.",
            "###########",
            "##eee#eee##",
            "##eEe#eEe##",
            "##eee#eee##",
            "#####.#####",
            ".####.####.",
            "..#######..",
            "..#.#.#.#..",
            "...#####...",
        });

        private static double tide(double t) => 0.3 + 0.12 * sin((t / D) * TAU);
        private static double reach(double x, double t, double seed) => tide(t) + 0.13 * tileFbm(x * 0.35, (t / D) * 4, 0, 4, seed, 2);

        private static void trails(Painter p, int[] C, Actor a, ActorShape S, double t, double seed, bool front)
        {
            (double q, int side)[] spots = { (0.12, -1), (0.1, 1), (0.5, -1), (0.48, 1) };
            for (var j = 0; j < spots.Length; j++)
            {
                if ((j % 2 == 0) != front) continue;
                var (q, side) = spots[j];
                int my = roundi(S.h * q);
                var (l, r) = my >= 0 && my < S.rows.Length ? S.rows[my] : (0, 0);
                double x0 = a.x + (side < 0 ? l : r + 1), y0 = a.y + my, life = 1.6;
                const int n = 18;
                for (var i = n - 1; i >= 0; i--)
                {
                    double age = (((t - ((double)i / n) * D - j * 0.37) % D) + D) % D, tb = t - age, u = age / life;
                    if (u >= 1) continue;
                    double sway = sin((tb / D) * TAU * 2 + j * 1.7) * 4 * Math.Min(1, u * 1.6);
                    double x = x0 + side * u * 7 + sway + (rand(i, j, 71) - 0.5) * 2.5 * u, y = y0 - age * 19 - 5 * u * u;
                    double rad = (1.3 + 3.6 * (1 - pow(1 - u, 3))) * (0.7 + 0.6 * rand(i, j, 72)), k = smooth(0, 0.12, u) * (1 - smooth(0.45, 1, u)) * (front ? 0.5 : 0.62);
                    int c = mix(rand(i, j, 70) < 0.5 ? C[4] : mix(C[4], C[3], 0.4), C[1], u * 0.85);
                    p.disc(x, y, rad * 1.08, c, k * 0.4);
                    p.disc(x + rad * 0.05, y + rad * 0.08, rad * 0.76, c, k * 0.55);
                    p.disc(x - rad * 0.22, y - rad * 0.3, rad * 0.48, mix(c, C[6], 0.25), k * 0.38 * (1 - u * 0.6));
                    if (i % 3 == 0) p.glow(x, y, rad * 1.6, C[4], 0.08 * k);
                }
            }
        }

        public override void drawBack(Painter p, double t, Opts o)
        {
            var C = fit(o.colors("palette"), 8);
            var a = o.as_<Actor>("actor");
            var S = StatusLib.shape(a);
            var (fl, fr) = S.rows[S.h - 1];
            double cx = a.x + (fl + fr + 1) / 2.0, rx = (fr - fl) / 2.0 + 7 + 2 * sin((t / D) * TAU);
            for (var x = (int)Math.Floor(cx - rx - 1); x <= cx + rx + 1; x++)
            {
                double q = Math.Abs(x + 0.5 - cx) / rx, n = rand(x, 31);
                if (q > 1 + n * 0.12) continue;
                p.px(x, 0, q > 0.8 ? C[4] : n < 0.2 ? C[3] : C[2]);
                if (q < 0.85) p.px(x, 1, C[1]);
                if (q < 0.55 && n < 0.7) p.px(x, 2, C[1]);
            }
            p.shade(cx - rx - 6, -4, cx + rx + 6, 5, (x, y, @out) =>
            {
                double d = hypot((x - cx) / (rx + 6), y / 4);
                if (d < 1)
                {
                    @out.l = C[4];
                    @out.k = 0.2 * (1 - d) * (1 - d);
                }
                return 0;
            });
            trails(p, C, a, S, t, o.num("seed"), false);
        }

        public override void draw(Painter p, double t, Opts o)
        {
            var C = fit(o.colors("palette"), 8);
            var a = o.as_<Actor>("actor");
            var S = StatusLib.shape(a);
            int H = S.h;
            double seed = o.num("seed");
            foreach (var (mx, my) in S.body)
            {
                int c = StatusLib.colorAt(a, mx, my);
                double up = 1 - (my + 0.5) / H, lv = reach(mx, t, seed);
                if (up > lv + 0.035) continue;
                double x = a.x + mx, y = a.y + my;
                if (up > lv - 0.02) p.px(x, y, C[6]);
                else if (up > lv - 0.06) p.px(x, y, C[4]);
                else p.px(x, y, mix(C[1], C[3], clamp(luma(c) * 1.6)));
            }
            for (var mx = 0; mx < S.w; mx++)
            {
                double lv = reach(mx, t, seed);
                int my = (int)Math.Floor((1 - lv) * H);
                if (S.on(mx, my)) p.glow(a.x + mx, a.y + my, 4, C[5], 0.14);
            }
            foreach (var e in StatusLib.eyes(a))
            {
                foreach (var (x, y) in e.px) p.px(a.x + x, a.y + y, y == e.y0 ? C[7] : C[5]);
                p.glow(a.x + (e.x0 + e.x1 + 1) / 2.0, a.y + (e.y0 + e.y1 + 1) / 2.0, 5, C[5], 0.4);
            }
            trails(p, C, a, S, t, seed, true);
            if (t >= IN && t < GONE)
            {
                double glitch = t < HOLD ? 1 - (t - IN) / (HOLD - IN) : t > OUT ? (t - OUT) / (GONE - OUT) : 0;
                int f = (int)Math.Floor(t * 30);
                bool on = glitch < 0.15 || rand(f, 3) > glitch * 0.6;
                double x = 0, y = a.y - 12 + sin((t / D) * TAU * 2) * 1.2;
                if (on)
                {
                    char tear(int dx, int dy)
                    {
                        int row = dy + 6;
                        int shift = glitch > 0 && rand(f, row >> 1, 7) < glitch * 0.8 ? roundi((rand(f, row, 9) - 0.5) * 6 * glitch) : 0;
                        return SKULL(dx - shift, dy);
                    }
                    if (glitch > 0)
                    {
                        StatusLib.icon(p, x - 2, y, 7, tear, new[] { 0, C[2], C[2], C[3] }, 0.7 * glitch);
                        StatusLib.icon(p, x + 2, y, 7, tear, new[] { 0, C[6], C[6], C[6] }, 0.5 * glitch);
                    }
                    StatusLib.icon(p, x, y, 8, tear, new[] { C[0], C[4], C[6], C[7] }, 1, new Dictionary<char, int> { ['e'] = C[0], ['E'] = C[7] });
                    p.glow(x - 3, y - 1, 5, C[5], 0.6);
                    p.glow(x + 3, y - 1, 5, C[5], 0.6);
                    p.glow(x, y, 16, C[4], 0.24 + 0.3 * glitch);
                }
                if (glitch > 0.1)
                    for (var k = 0; k < 3; k++)
                    {
                        double ly = y - 5 + Math.Floor(rand(f, k, 11) * 11), lx = round((rand(f, k, 12) - 0.5) * 10), len = 3 + Math.Floor(rand(f, k, 13) * 8);
                        p.line(lx - len / 2, ly, lx + len / 2, ly, k % 2 != 0 ? C[6] : C[4], glitch);
                    }
            }
            p.glow(0, a.y + H * (1 - tide(t)), 24, C[4], 0.2);
            p.glow(0, a.y + H * 0.45, 30, C[3], 0.12);
        }
    }
}
