// The flame tongues, embers and thin smoke are
// adapted from Sprite Fusion's open-source fire (https://www.spritefusion.com/pixel-art-vfx/fire),
// MIT License, Copyright (c) 2026 Hugo Duprez.
// port-of: src/fx/status/burning.js@d28f251c8bfae13cd11d1179c849cdbf6f0d7d69
using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using static PixelFx.Px;

namespace PixelFx.Effects
{
    public sealed class Burning : Effect
    {
        public const string ID = "status/burning";

        private static readonly Meta META = new Meta
        {
            name = "Burning",
            desc = "Burning over time: small flames lick from four hot spots, trailing sparks and thin smoke; every 0.6 s they flare, the body flashes white then orange, scorch marks spread.",
            tags = new[] { "status", "fire", "burn", "dot", "debuff", "loop" },
            size = new double[] { 72, 80 },
            origin = new double[] { 36, 70 },
            duration = 1.2,
            loop = true,
            fps = 30,
            bg = "ground",
            actor = 2,
            options = new Opts
            {
                ["palette"] = new[] { "#4a1712", "#8a1f17", "#c9281f", "#f2561d", "#ff8a2a", "#ffc23d", "#ffe26b", "#fff3a6", "#ffffff" },
                ["char"] = new[] { "#120c0a", "#2a1a14", "#4a2c1c" },
                ["smoke"] = "#5b5566",
                ["seed"] = 3.0,
            },
        };

        public override Meta meta => META;

        private static readonly Pose A_ = Pose.of("turn", 1, "crouch", 2, "lean", 2, "fx", -13, "fy", -38, "bx", 12, "by", -17, "ffx", -3, "ffy", -7, "fbx", 5);
        private static readonly Pose B_ = Pose.of("turn", 0.9, "crouch", 3, "lean", -2, "fx", -12, "fy", -17, "bx", 13, "by", -38, "ffx", -4, "fbx", 4, "fby", -7);
        private static readonly Act ACT = new Act
        {
            onBody = true,
            poses = new List<Key>
            {
                new Key(0, A_),
                new Key(0.15, B_, "snap"),
                new Key(0.3, A_, "snap"),
                new Key(0.45, B_, "snap"),
                new Key(0.6, A_, "snap"),
                new Key(0.75, B_, "snap"),
                new Key(0.9, A_, "snap"),
                new Key(1.05, B_, "snap"),
                new Key(1.2, A_, "snap"),
            },
        };

        public override Act act => ACT;

        private const double D = 1.2, TICK = 0.6, WIND = -14;
        private static double since(double t) => ((t % TICK) + TICK) % TICK;
        private static double flare(double t) => exp(-since(t) / 0.12);

        public override double actorAlpha(double t, Opts o) => since(t) < 0.034 ? 0 : 1;

        private sealed class SpotTongue
        {
            public double dx, h, n;
        }

        private sealed class Spot
        {
            public double x, y;
            public SpotTongue[] tongues;
        }

        private struct Scorch
        {
            public double x, y, r;
        }

        private sealed class SpotCache
        {
            public Spot[] list;
            public Scorch[][] scorch;
        }

        [ThreadStatic] private static ConditionalWeakTable<Mask, Dictionary<(double seed, bool trace), SpotCache>> _SPOTS;
        private static ConditionalWeakTable<Mask, Dictionary<(double seed, bool trace), SpotCache>> SPOTS => _SPOTS ??= new ConditionalWeakTable<Mask, Dictionary<(double seed, bool trace), SpotCache>>();

        private static SpotCache spots(Actor a, double seed)
        {
            if (!SPOTS.TryGetValue(a.mask, out var map))
            {
                map = new Dictionary<(double, bool), SpotCache>();
                SPOTS.Add(a.mask, map);
            }
            var key = (seed, Rng.traceOn);
            if (map.TryGetValue(key, out var cached)) return cached;
            var S = StatusLib.shape(a);
            int H = S.h, W = S.w;
            var R = new Rng(seed * 13 + 5);
            (int x, int y) at(double q, int side)
            {
                int my = roundi(H * q);
                var (l, r) = S.rows[my];
                return (side < 0 ? l : r, my);
            }
            var hairCand = new List<(int x, int y)>();
            var shCand = new List<(int x, int y)>();
            foreach (var pt in S.up)
            {
                if (pt.x < W * 0.42) hairCand.Add(pt);
                if (pt.x > W / 2.0 && pt.y > H * 0.4 && pt.y < H * 0.62) shCand.Add(pt);
            }
            sort(hairCand, (p1, p2) => p1.y != p2.y ? p1.y - p2.y : p1.x - p2.x);
            sort(shCand, (p1, p2) => p1.y - p2.y);
            var hair = hairCand[0];
            var shoulder = shCand.Count > 0 ? shCand[0] : at(0.5, 1);
            ((int x, int y) atPt, int n, double h)[] raw =
            {
                (hair, 3, 4.5),
                (shoulder, 2, 4),
                (at(0.62, -1), 2, 3.5),
                (at(0.6, 1), 2, 3.5),
            };
            var list = new Spot[raw.Length];
            for (var i = 0; i < raw.Length; i++)
            {
                var (atPt, n, h) = raw[i];
                var tongues = new SpotTongue[n];
                for (var j = 0; j < n; j++)
                    tongues[j] = new SpotTongue { dx = (j - (n - 1) / 2.0) * 1.6 + R.range(-0.4, 0.4), h = h * R.range(0.8, 1.2), n = i * 17 + j * 5 + seed };
                list[i] = new Spot { x = a.x + atPt.x + 0.5, y = a.y + atPt.y + 1.5, tongues = tongues };
            }
            var scorch = new Scorch[2][];
            for (var tick = 0; tick < 2; tick++)
            {
                scorch[tick] = new Scorch[2];
                for (var k = 0; k < 2; k++)
                {
                    var sp = list[(tick * 2 + k + 1) % list.Length];
                    var cand = new List<(int x, int y)>();
                    foreach (var (cx, cy) in S.body)
                    {
                        double lm = luma(StatusLib.colorAt(a, cx, cy));
                        if (hypot(a.x + cx + 0.5 - sp.x, a.y + cy + 0.5 - sp.y) < 9 && cy > H * 0.42 && lm > 0.3 && lm < 0.6)
                            cand.Add((cx, cy));
                    }
                    if (cand.Count == 0)
                        foreach (var (cx, cy) in S.body)
                            if (cy > H * 0.45) cand.Add((cx, cy));
                    var (sx, sy) = cand[(int)Math.Floor(R.next() * cand.Count)];
                    scorch[tick][k] = new Scorch { x = a.x + sx + 0.5, y = a.y + sy + 0.5, r = R.range(3.2, 4.4) };
                }
            }
            var @out = new SpotCache { list = list, scorch = scorch };
            map[key] = @out;
            return @out;
        }

        public override void drawBack(Painter p, double t, Opts o)
        {
            var F = fit(o.colors("palette"), 9);
            Array.Reverse(F);
            var a = o.as_<Actor>("actor");
            double fl = flare(t), flick = 0.8 + 0.2 * StatusLib.tnoise(t, D, 7.5, 3);
            p.shade(-30, -3, 30, 7, (x, y, @out) =>
            {
                double d = hypot(x / 26, (y - 0.5) / 4.5);
                if (d < 1)
                {
                    @out.l = mix(F[3], F[4], 0.5);
                    @out.k = (0.16 + 0.22 * fl) * flick * (1 - d) * (1 - d);
                }
                return 0;
            });
            int smokeC = mix(o.color("smoke"), F[6], 0.2);
            var list = spots(a, o.num("seed")).list;
            cycle(t, D, 16, o.num("seed") + 4, r => r.range(0.8, 1.2), (age, life, r, i) =>
            {
                var sp = list[i % list.Length];
                double x = sp.x + StatusLib.travel(WIND * 0.6, WIND * 0.5, 0.8, age) + sin(age * 4 + i) * 1.2;
                double y = sp.y - 3 - StatusLib.travel(18, 6, 1, age);
                StatusLib.smoke(p, x, y, r.range(1.1, 1.9), age / life, smokeC, 0.9);
            });
        }

        public override void draw(Painter p, double t, Opts o)
        {
            var F = fit(o.colors("palette"), 9);
            Array.Reverse(F);
            var CH = fit(o.colors("char"), 3);
            var a = o.as_<Actor>("actor");
            var S = StatusLib.shape(a);
            var scData = spots(a, o.num("seed"));
            var list = scData.list;
            var scorch = scData.scorch;
            double ph = since(t), fl = flare(t);
            int tick = ((int)Math.Floor(t / TICK)) % 2;
            if (ph < 0.034)
                foreach (var (mx, my) in S.body) p.px(a.x + mx, a.y + my, WHITE);
            else if (ph < 0.22)
            {
                double k = 1 - (ph - 0.034) / 0.186;
                foreach (var (mx, my) in S.body) p.blend(a.x + mx, a.y + my, F[4], 0.55 * k);
            }
            foreach (var sc in scorch[tick])
            {
                double grow = clamp(ph / 0.14), fade = 1 - clamp((ph - 0.25) / 0.33), r = sc.r * (0.4 + 0.6 * grow);
                if (fade <= 0) continue;
                foreach (var (mx, my) in S.body)
                {
                    double x = a.x + mx + 0.5, y = a.y + my + 0.5, d = hypot(x - sc.x, (y - sc.y) * 1.2) + rand(mx, my, 7) * 0.9;
                    if (d > r) continue;
                    bool edge = d > r - 1;
                    if (edge) p.dot(x - 0.5, y - 0.5, rand(mx, my, Math.Floor(t * 20)) < 0.5 ? F[3] : F[4], fade * 1.2);
                    else p.dot(x - 0.5, y - 0.5, d < r * 0.5 ? CH[0] : CH[1], fade * 1.1);
                }
                p.glow(sc.x, sc.y, 6, F[4], 0.3 * fade);
            }
            foreach (var sp in list)
            {
                foreach (var tg in sp.tongues)
                {
                    double h = tg.h * (0.85 + 0.25 * StatusLib.tnoise(t, D, 5, tg.n)) * (1 + 1.6 * fl);
                    StatusLib.tongue(p, sp.x + tg.dx, sp.y, h, 1.1 + 0.3 * fl, WIND * 0.08 * h / 4 + StatusLib.tnoise(t, D, 3, tg.n + 9) * 0.8, F, t, D, tg.n);
                }
                p.glow(sp.x, sp.y - 2, 9 + 6 * fl, F[4], 0.22 + 0.35 * fl);
            }
            cycle(t, D, 20, o.num("seed") + 6, r => r.range(0.5, 0.9), (age, life, r, i) =>
            {
                var sp = list[i % list.Length];
                double x = sp.x + r.range(-1.5, 1.5) + StatusLib.travel(WIND + r.range(-10, 6), WIND * 0.6, 1.2, age) + sin(age * 9 + i) * 1.2 * age;
                double y = sp.y - 2 + StatusLib.travel(-r.range(25, 55), -18, 1.4, age);
                StatusLib.ember(p, x, y, age / life, new[] { F[1], F[3], F[5] }, age + i);
            });
            if (ph < 0.3)
                for (var k = 0; k < list.Length; k++)
                {
                    var sp = list[k];
                    for (var j = 0; j < 4; j++)
                    {
                        double an = -PI / 2 + (rand(k, j, tick) - 0.5) * 2.2, v = 50 + 50 * rand(k, j, 2);
                        double x = sp.x + cos(an) * StatusLib.travel(v, 0, 3, ph), y = sp.y - 2 + sin(an) * StatusLib.travel(v, 0, 3, ph) + 60 * ph * ph;
                        p.px(x, y, ph < 0.12 ? F[1] : F[3]);
                        p.light(x, y, F[3], 0.4 * (1 - ph / 0.3));
                    }
                }
        }
    }
}
