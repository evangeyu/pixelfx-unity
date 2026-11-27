// The shaded, outlined icons and the twinkles are
// adapted from Sprite Fusion's open-source heal (https://www.spritefusion.com/pixel-art-vfx/heal),
// MIT License, Copyright (c) 2026 Hugo Duprez.
// port-of: src/fx/status/stunned.js@a780fbc3549a49fa8d20d01e5eb8c27c3d6e4f09
using System;
using System.Collections.Generic;
using static PixelFx.Px;

namespace PixelFx.Effects
{
    public sealed class Stunned : Effect
    {
        public const string ID = "status/stunned";

        private static readonly Meta META = new Meta
        {
            name = "Stunned",
            desc = "Seeing stars: three spinning stars and two little birds circle the head on a tilted ring, ducking behind it and sweeping round in front, trailing glitter.",
            tags = new[] { "status", "stun", "dizzy", "daze", "stars", "birds", "debuff", "loop" },
            size = new double[] { 60, 64 },
            origin = new double[] { 30, 56 },
            duration = 2,
            loop = true,
            fps = 30,
            bg = "ground",
            actor = 2,
            options = new Opts
            {
                ["palette"] = new[] { "#3a1e0c", "#8a4a12", "#d88a1c", "#f5c030", "#ffe36e", "#fff6c8", "#ffffff" },
                ["birds"] = new[] { "#1a1422", "#6a7fae", "#b8c8e8", "#f4f8ff" },
                ["beak"] = "#ffae35",
                ["seed"] = 2.0,
            },
        };

        public override Meta meta => META;

        private static readonly Pose DAZE = Pose.of("turn", 1, "fx", -7, "fy", -15, "bx", 8, "by", -15, "ffx", -3, "fbx", 4);
        private static readonly Act ACT = new Act
        {
            onBody = true,
            poses = new List<Key>
            {
                new Key(0, DAZE.with(Pose.of("x", -1, "lean", -3, "hx", -1))),
                new Key(0.5, DAZE.with(Pose.of("x", 0, "lean", 0, "crouch", 2, "hy", 1, "ffx", -2))),
                new Key(1, DAZE.with(Pose.of("x", 1, "lean", 3, "hx", 1))),
                new Key(1.5, DAZE.with(Pose.of("x", 0, "lean", 0, "crouch", 2, "hy", 1, "fbx", 3))),
                new Key(2, DAZE.with(Pose.of("x", -1, "lean", -3, "hx", -1))),
            },
        };

        public override Act act => ACT;

        private const double D = 2, TURNS = 2;
        private const int N = 5;
        private static readonly Func<int, int, char> STAR7 = StatusLib.bitmap(new[] { "...#...", "..###..", "#######", ".#####.", "..###..", ".##.##.", ".#...#." });
        private static readonly Func<double, double, bool> STAR_UNIT = StatusLib.starShape(0.44);

        private static readonly (int a, int b)[] WING_UP = { (-1, -1), (-1, -2), (-2, -2), (-2, -3), (-3, -3), (-3, -4) };
        private static readonly (int a, int b)[] WING_DN = { (-1, 1), (-1, 2), (-2, 2), (-2, 3), (0, 1) };

        private static Func<int, int, char> MakeBird(bool up)
        {
            var wing = up ? WING_UP : WING_DN;
            return (dx, dy) =>
            {
                double x = dx + 0.5, y = dy + 0.5;
                if (dx == 3 && dy == -2) return 'e';
                if ((dx == 5 || dx == 4) && dy == -1) return dx == 5 ? 'b' : '#';
                foreach (var (a, b) in wing) if (a == dx && b == dy) return 'w';
                if (pow(x / 3.3, 2) + pow((y - 0.6) / 1.9, 2) <= 1 || pow(x - 2.8, 2) + pow(y + 1.2, 2) <= 1.7 * 1.7) return '#';
                if ((dx == -4 && (dy == -1 || dy == 0)) || (dx == -5 && dy == -1)) return '#';
                return '\0';
            };
        }

        private static readonly Func<int, int, char>[] BIRD = { MakeBird(true), MakeBird(false) };

        private struct RingItem
        {
            public int i;
            public double th, x, y, depth, rx, ry, cy;
            public bool near, bird;
        }

        private static RingItem[] ring(double t, Actor a)
        {
            double cy = a.y + 2, rx = a.w * 0.62, ry = 4.5;
            var arr = new RingItem[N];
            for (var i = 0; i < N; i++)
            {
                double th = TAU * ((TURNS * t) / D + (double)i / N), s = sin(th);
                arr[i] = new RingItem { i = i, th = th, x = cos(th) * rx, y = cy + s * ry, near = s >= 0, depth = 0.5 + 0.5 * s, bird = i % 2 == 1, rx = rx, ry = ry, cy = cy };
            }
            return arr;
        }

        private static void draw1(Painter p, double t, Opts o, string layer)
        {
            var C = fit(o.colors("palette"), 7);
            var Bd = fit(o.colors("birds"), 4);
            var a = o.as_<Actor>("actor");
            bool far = layer == "back";
            int dim(int c) => far ? mix(c, Bd[0], 0.3) : c;
            int beak = o.color("beak");
            foreach (var it in ring(t, a))
            {
                if (it.near == far) continue;
                if (!it.bird)
                    for (var k = 1; k <= 12; k++)
                    {
                        double th = it.th - k * 0.085, x = cos(th) * it.rx, y = it.cy - 1 + sin(th) * it.ry;
                        if (sin(th) >= 0 == far || rand(it.i, k, Math.Floor(((t / D) * TURNS + k * 0.37) * 9)) < 0.25) continue;
                        p.dot(x, y, dim(k < 4 ? C[6] : k < 8 ? C[5] : C[4]), 1.1 - k / 13.0);
                        if (k < 6) p.light(x, y, C[4], 0.3 * (1 - k / 6.0));
                    }
                if (it.bird)
                {
                    bool up = ((int)Math.Floor(t * 8 + it.i * 0.5) % 2) == 0;
                    double bob = sin((t / D) * TAU * 4 + it.i) * 0.7;
                    bool flip = it.near;
                    var f = BIRD[up ? 0 : 1];
                    Func<int, int, char> ins = flip ? (dx, dy) => f(-dx, dy) : f;
                    StatusLib.icon(p, it.x, it.y - 3 + bob, 7, ins, new[] { Bd[0], dim(Bd[1]), dim(Bd[2]), dim(Bd[3]) }, 1, new Dictionary<char, int> { ['e'] = Bd[0], ['b'] = dim(beak), ['w'] = dim(Bd[1]) });
                }
                else
                {
                    double spin = (t / D) * TAU * 3 + it.i;
                    int[] R = { C[0], dim(C[3]), dim(C[4]), dim(C[5]) };
                    if (it.depth > 0.55) StatusLib.icon(p, it.x, it.y - 1, 7, StatusLib.shaped(STAR_UNIT, 4 + 0.8 * it.depth, spin), R);
                    else StatusLib.icon(p, it.x, it.y - 1, 5, STAR7, R);
                    p.px(it.x, it.y - 1, far ? C[5] : C[6]);
                    p.glow(it.x, it.y - 1, 11, C[4], 0.24 + 0.3 * it.depth);
                    p.glow(it.x, it.y - 1, 4, C[6], 0.3 * it.depth);
                    double fr = exp(-pow(Math.Atan2(sin(it.th - PI / 2), cos(it.th - PI / 2)) / 0.32, 2));
                    if (!far && fr > 0.08) flare(p, it.x, it.y - 1, 9 * fr, fr, new[] { C[3], C[4], C[5], C[6] });
                }
            }
        }

        public override void drawBack(Painter p, double t, Opts o) => draw1(p, t, o, "back");

        public override void draw(Painter p, double t, Opts o)
        {
            var C = fit(o.colors("palette"), 7);
            var a = o.as_<Actor>("actor");
            draw1(p, t, o, "front");
            cycle(t, D, 14, o.num("seed") + 3, r => r.range(0.25, 0.5), (age, life, r, _) =>
            {
                double th = r.range(0, TAU), u = age / life, x = cos(th) * a.w * r.range(0.45, 0.95), y = a.y + 1 + sin(th) * 7 - r.range(0, 9);
                double arm = round(r.range(1, 2.6) * sin(PI * u));
                if (arm < 1) p.dot(x, y, C[6], sin(PI * u) * 1.4);
                sparkle(p, x, y, arm, C[5], C[4], 0.35 * sin(PI * u));
            });
            p.glow(0, a.y + 1, 26, C[4], 0.13);
        }
    }
}
