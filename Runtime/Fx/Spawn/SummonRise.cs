// The rubble, dust, grit, embers and smoke recipe is adapted from Sprite Fusion's open-source explosion
// (https://www.spritefusion.com/pixel-art-vfx/explosion), MIT License, Copyright (c) 2026 Hugo Duprez.
// port-of: src/fx/spawn/summon-rise.js@aede4ab2dcbf7898e206280174ccb192f4228e9d
using System;
using System.Collections.Generic;
using static PixelFx.Px;

namespace PixelFx.Effects
{
    public sealed class SummonRise : Effect
    {
        public const string ID = "spawn/summon-rise";

        private static readonly Meta META = new Meta
        {
            name = "Summon rise",
            desc = "A rune circle burns into the floor, the ground bursts, and a horned brute heaves up out of it through dust and rubble, lit from below, until its eyes flare.",
            tags = new[] { "spawn", "summon", "demon", "rise", "runes", "dust", "rubble", "ground", "one-shot" },
            size = new double[] { 176, 116 },
            origin = new double[] { 88, 94 },
            duration = 4.6,
            loop = false,
            fps = 30,
            bg = "ground",
            options = new Opts
            {
                ["palette"] = new[] { "#1a0608", "#3d0c0c", "#7a1a10", "#c0381a", "#f06a1e", "#ffae3a", "#ffe08a", "#ffffff" },
                ["body"] = new[] { "#060409", "#0e0913", "#170f1e", "#211628", "#2d2036" },
                ["horn"] = new[] { "#0c080c", "#201820", "#352a32", "#4e3f48", "#6e5c64" },
                ["stone"] = new[] { "#1a1424", "#2b2639", "#4a4263", "#6c6488", "#9a91b4" },
                ["seed"] = 9.0,
            },
        };

        public override Meta meta => META;

        private const double IGN = 0.5, RUNES = 0.78, BREAK = 1.05, EYES = 2.3, FADE = 3.4, SY = 0.3, R0 = 36, R1 = 27;
        private static readonly int SOOT = hex("#2a1e2a");

        private sealed class BeastModel
        {
            public int w, h;
            public byte[] part, crease;
            public float[] amb, down, rim;
            public List<(int x, int y)> outline, eyes, tusks;
            public (int x, int y)[] glints;
        }

        private static readonly BeastModel BEAST = buildBeast();

        private static BeastModel buildBeast()
        {
            const int W = 46, H = 46, N = W * H;
            const double C = 22.5;
            var parts = new byte[8][];
            for (var i = 0; i < 8; i++) parts[i] = new byte[N];
            byte[] cur = null;
            void put(double xd, double yd)
            {
                int x = roundi(xd), y = roundi(yd);
                if (x >= 0 && y >= 0 && x < W && y < H) cur[y * W + x] = 1;
            }
            void ell(double cx, double cy, double rx, double ry)
            {
                for (var y = (int)Math.Floor(cy - ry); y <= Math.Ceiling(cy + ry); y++)
                    for (var x = (int)Math.Floor(cx - rx); x <= Math.Ceiling(cx + rx); x++)
                    {
                        double dx = (x + 0.5 - cx) / rx, dy = (y + 0.5 - cy) / ry;
                        if (dx * dx + dy * dy <= 1) put(x, y);
                    }
            }
            void stroke(double[][] pts, double r0, double r1)
            {
                var L = new double[pts.Length - 1];
                double total = 0;
                for (var i = 1; i < pts.Length; i++) total += L[i - 1] = hypot(pts[i][0] - pts[i - 1][0], pts[i][1] - pts[i - 1][1]);
                double acc = 0;
                for (var i = 1; i < pts.Length; acc += L[i - 1], i++)
                {
                    int n = (int)Math.Ceiling(L[i - 1] * 3) + 1;
                    for (var j = 0; j <= n; j++)
                    {
                        double u = (double)j / n, r = r0 + (r1 - r0) * ((acc + L[i - 1] * u) / total);
                        ell(pts[i - 1][0] + (pts[i][0] - pts[i - 1][0]) * u, pts[i - 1][1] + (pts[i][1] - pts[i - 1][1]) * u, r, r);
                    }
                }
            }
            byte[] HEAD = parts[0], HORNS = parts[1], ARMS = parts[2], SHOULDERS = parts[3], CHEST = parts[4], WAIST = parts[5], LEGS = parts[6], TAIL = parts[7];
            foreach (var s in new[] { -1, 1 })
            {
                double X(double d) => C + s * d;
                cur = HORNS;
                stroke(new[] { new[] { X(4), 11 }, new[] { X(8), 8 }, new[] { X(12), 6.5 }, new[] { X(15), 4 }, new[] { X(16), 1.5 }, new[] { X(15.2), 0 } }, 2.3, 0.45);
                cur = SHOULDERS;
                ell(X(10), 16, 7, 5);
                ell(X(8.5), 19.5, 5.5, 4.2);
                cur = ARMS;
                stroke(new[] { new[] { X(14.5), 16.5 }, new[] { X(17.5), 22 }, new[] { X(18.5), 28 } }, 4, 3.2);
                stroke(new[] { new[] { X(18.5), 28 }, new[] { X(19), 33 }, new[] { X(19.2), 36.5 } }, 3.4, 2.8);
                ell(X(19.2), 37.8, 3, 2.3);
                stroke(new[] { new[] { X(17.2), 39 }, new[] { X(16.6), 41.8 } }, 0.9, 0.4);
                stroke(new[] { new[] { X(19.2), 39.5 }, new[] { X(19.3), 42.6 } }, 0.9, 0.4);
                stroke(new[] { new[] { X(21.2), 38.8 }, new[] { X(22), 41.4 } }, 0.9, 0.4);
                cur = LEGS;
                stroke(new[] { new[] { X(5.5), 31 }, new[] { X(8), 37 }, new[] { X(7.5), 42 } }, 4, 3);
                ell(X(8.5), 44.3, 4.2, 1.7);
            }
            cur = TAIL;
            stroke(new[] { new[] { C, 30 }, new[] { C + 0.5, 36 }, new[] { C + 2.5, 41.5 }, new[] { C + 7, 44.6 }, new[] { C + 12.5, 44.2 }, new[] { C + 14.5, 42.5 } }, 2.3, 0.6);
            cur = CHEST;
            ell(C, 22.5, 8.2, 7.5);
            cur = WAIST;
            ell(C, 29.5, 6.2, 4.5);
            cur = HEAD;
            ell(C, 12.5, 5.2, 4.6);
            ell(C, 16, 4.2, 2.8);

            var part = new byte[N];
            for (var i = 0; i < N; i++)
                for (var k = 0; k < parts.Length; k++)
                    if (parts[k][i] != 0) { part[i] = (byte)(k + 1); break; }
            bool on(int x, int y) => x >= 0 && y >= 0 && x < W && y < H && part[y * W + x] > 0;
            float[] blur(byte[] src)
            {
                var a = new float[N];
                for (var i = 0; i < N; i++) a[i] = src[i];
                var b = new float[N];
                for (var pass = 0; pass < 2; pass++)
                {
                    for (var y = 0; y < H; y++)
                        for (var x = 0; x < W; x++)
                        {
                            double s = 0;
                            for (var d = -2; d <= 2; d++) s += x + d >= 0 && x + d < W ? a[y * W + x + d] : 0;
                            b[y * W + x] = (float)(s / 5);
                        }
                    for (var y = 0; y < H; y++)
                        for (var x = 0; x < W; x++)
                        {
                            double s = 0;
                            for (var d = -2; d <= 2; d++) s += y + d >= 0 && y + d < H ? b[(y + d) * W + x] : 0;
                            a[y * W + x] = (float)(s / 5);
                        }
                }
                return a;
            }
            var amb = new float[N];
            var down = new float[N];
            var rim = new float[N];
            var crease = new byte[N];
            var dirs4 = new[] { (1, 0), (-1, 0), (0, 1), (0, -1) };
            for (var k = 0; k < parts.Length; k++)
            {
                var B = blur(parts[k]);
                double at(int x, int y) => x >= 0 && y >= 0 && x < W && y < H ? B[y * W + x] : 0;
                for (var y = 0; y < H; y++)
                    for (var x = 0; x < W; x++)
                    {
                        int i = y * W + x;
                        if (part[i] != k + 1) continue;
                        double gx = at(x + 1, y) - at(x - 1, y), gy = at(x, y + 1) - at(x, y - 1), g = hypot(gx, gy);
                        if (g == 0) g = 1e-6;
                        double ox = -gx / g, oy = -gy / g, e = clamp(g / 0.28);
                        amb[i] = (float)(0.42 + e * (0.4 * Math.Max(0, -oy) + 0.14 * Math.Max(0, -ox) - 0.3 * Math.Max(0, oy) - 0.08 * Math.Max(0, ox)));
                        down[i] = (float)(e * Math.Max(0, oy) * (Math.Abs(x + 0.5 - C) < 7 && y > 27 ? 0.3 : 1));
                        foreach (var (dx, dy) in dirs4)
                        {
                            int j = (y + dy) * W + x + dx;
                            if (on(x + dx, y + dy) && part[j] > k + 1) crease[i] = 1;
                        }
                    }
            }
            for (var y = 0; y < H; y++)
                for (var x = 0; x < W; x++)
                {
                    if (!on(x, y)) continue;
                    double k = !on(x, y + 1) ? 1 : !on(x, y + 2) ? 0.5 : 0;
                    rim[y * W + x] = (float)(Math.Abs(x + 0.5 - C) < 7 && y > 27 ? k * 0.3 : k);
                }
            var outline = new List<(int, int)>();
            for (var y = -1; y <= H; y++)
                for (var x = -1; x <= W; x++)
                    if (!on(x, y) && (on(x - 1, y) || on(x + 1, y) || on(x, y - 1) || on(x, y + 1))) outline.Add((x, y));
            var eyes = new List<(int, int)>(4);
            var tusks = new List<(int, int)>(4);
            foreach (var s in new[] { -1, 1 })
            {
                eyes.Add((roundi(C + s * 2.2 - 0.5), 12));
                eyes.Add((roundi(C + s * 3.2 - 0.5), 12));
                tusks.Add((roundi(C + s * 3.4 - 0.5), 16));
                tusks.Add((roundi(C + s * 3.6 - 0.5), 15));
            }
            var glints = new[] { (roundi(C - 2.7 - 0.5) - W / 2, 12 - H), (roundi(C + 2.7 - 0.5) - W / 2, 12 - H) };
            return new BeastModel { w = W, h = H, part = part, amb = amb, down = down, rim = rim, crease = crease, outline = outline, eyes = eyes, tusks = tusks, glints = glints };
        }

        private static readonly double[][][][] GLYPHS =
        {
            new[] { new[] { new[] { 0.0, -2.0 }, new[] { 0.0, 2.0 } }, new[] { new[] { -1.5, -1.0 }, new[] { 1.5, 1.0 } } },
            new[] { new[] { new[] { -1.5, 2.0 }, new[] { 0.0, -2.0 }, new[] { 1.5, 2.0 } }, new[] { new[] { -0.8, 0.4 }, new[] { 0.8, 0.4 } } },
            new[] { new[] { new[] { -1.5, -2.0 }, new[] { -1.5, 2.0 }, new[] { 1.5, 2.0 } }, new[] { new[] { 0.0, -2.0 }, new[] { 1.5, -0.5 } } },
            new[] { new[] { new[] { 0.0, -2.0 }, new[] { 0.0, 2.0 } }, new[] { new[] { 0.0, -2.0 }, new[] { 1.6, -0.6 }, new[] { 0.0, 0.6 } } },
            new[] { new[] { new[] { -1.5, -2.0 }, new[] { 1.5, 2.0 } }, new[] { new[] { 1.5, -2.0 }, new[] { -1.5, 2.0 } }, new[] { new[] { -1.5, 0.0 }, new[] { 1.5, 0.0 } } },
            new[] { new[] { new[] { -1.4, -2.0 }, new[] { 1.4, -2.0 }, new[] { -1.4, 2.0 }, new[] { 1.4, 2.0 } } },
        };

        private int[] C, SH, HR, ST, RUB;
        private int DUST;
        private Rng R;
        private Particles ps;
        private Bits rocks;
        private Lights lights;
        private List<(double a, double[][][] g)> runes;
        private List<List<(double x, double y)>> cracks;
        private HashSet<string> done;
        private double t;

        private static double rise(double t)
        {
            if (t < BREAK) return 0;
            double a = ease.outCubic(clamp((t - BREAK) / 0.4)) * 0.56, sag = 0.04 * sin(PI * clamp((t - BREAK - 0.42) / 0.3));
            double b = ease.outBack(clamp((t - BREAK - 0.62) / 0.45), 1.4) * 0.44;
            return a - sag + b;
        }

        private static double heat(double t)
        {
            double db = t - BREAK, de = t - EYES;
            return smooth(0, IGN, t) * (1 - smooth(FADE, FADE + 0.8, t)) * (1 - 0.25 * smooth(EYES + 0.2, EYES + 0.9, t))
                * (0.85 + 0.15 * noise(t * 9, 3) + 0.5 * Math.Exp(-(db * db) / 0.02) + 0.3 * Math.Exp(-(de * de) / 0.01));
        }

        private double left(double a, double b) => Math.Max(0.05, Math.Min(R.range(a, b), META.duration - 0.1 - t));
        private bool once(string k, double at) => t >= at && done.Add(k);

        private List<(double x, double y)> topEdge()
        {
            double off = BEAST.h * (1 - rise(t));
            var pts = new List<(double, double)>();
            for (var x = 0; x < BEAST.w; x++)
                for (var y = 0; y < BEAST.h; y++)
                    if (BEAST.part[y * BEAST.w + x] != 0)
                    {
                        double ly = y - BEAST.h + off;
                        if (ly < 0) pts.Add((x - BEAST.w / 2.0, ly));
                        break;
                    }
            return pts;
        }

        public override void create(Opts o)
        {
            C = fit(o.colors("palette"), 8);
            SH = fit(o.colors("body"), 5);
            HR = fit(o.colors("horn"), 5);
            ST = fit(o.colors("stone"), 5);
            DUST = mix(ST[2], hex("#7a6c78"), 0.45);
            R = new Rng(o.num("seed", 9));
            ps = new Particles(new ParticlesOpts { rng = R, ground = _ => 0, sparks = new[] { C[6], C[5], C[4], C[3] } });
            RUB = new[] { ST[0], ST[1], mix(ST[2], C[2], 0.3), mix(ST[3], C[4], 0.3), mix(ST[4], C[5], 0.35) };
            rocks = new Bits(_ => 0);
            lights = new Lights();
            runes = new List<(double, double[][][])>(12);
            for (var i = 0; i < 12; i++) runes.Add(((i / 12.0) * TAU + 0.13, GLYPHS[(i * 5 + 2) % GLYPHS.Length]));
            cracks = new List<List<(double, double)>>(7);
            for (var i = 0; i < 7; i++)
            {
                double a = (i / 7.0) * TAU + R.range(-0.25, 0.25), r = 3, len = R.range(R1 * 0.6, R1 * 1.05);
                var pts = new List<(double, double)> { (0, 0) };
                while (r < len)
                {
                    r += R.range(2, 4);
                    a += R.range(-0.3, 0.3);
                    pts.Add((cos(a) * r, sin(a) * r * SY));
                }
                cracks.Add(pts);
            }
            done = new HashSet<string>();
            t = 0;
        }

        public override void update(double dt, Opts o)
        {
            double prevT = t;
            t += dt;
            double h = heat(t);
            if (t < IGN)
            {
                double ph = (t / IGN) * PI;
                foreach (var s in new[] { -1, 1 })
                {
                    double a = PI / 2 + s * ph, y = sin(a) * R0 * SY;
                    if (R.chance(0.5))
                    {
                        if (y < -0.5) ps.spawn(P.SPARK, cos(a) * R0, y, R.range(-40, 40), -R.range(40, 130), R.range(0.2, 0.45));
                        else ps.spawn(P.EMBER, cos(a) * R0, y, R.range(-20, 20), -R.range(30, 70), R.range(0.3, 0.6), C[6], 1.4);
                    }
                }
            }
            if (t > 0.2 && t < FADE + 0.6 && R.chance(0.2 * h))
            {
                double a = R.range(0, TAU), r = R.pick(new[] { R0, R1, R0 });
                ps.spawn(P.EMBER, cos(a) * r, sin(a) * r * SY, R.range(-10, 10), -R.range(20, 50), left(0.8, 1.6), C[5], R.range(1, 1.8));
            }
            if (t > 0.15 && R.chance(0.4 * Math.Min(1, h)))
            {
                double a = R.range(0, TAU), r = R.chance(0.7) ? R0 : R1;
                if (t >= IGN || Math.Abs((((a - PI / 2 + PI * 3) % TAU) - PI)) < (t / IGN) * PI)
                    ps.spawn(P.FIRE, cos(a) * r, sin(a) * r * SY - 0.5, R.range(-4, 4), -R.range(6, 16), R.range(0.18, 0.4), 0, R.range(0.8, 1.6) * Math.Min(1, h), 0, R.chance(0.25) ? PF.SMOKES : 0);
            }
            if (t > 0.3 && t < FADE + 0.4 && R.chance(0.05 * h))
            {
                double a = R.range(0, TAU);
                ps.spawn(P.SMOKE, cos(a) * R0 * 0.9, sin(a) * R0 * SY - 1, R.range(-4, 4), -R.range(12, 24), left(1.4, 2.2), 0, R.range(2.2, 3.4));
            }
            if (once("ign", IGN)) lights.add(0, -4, 60, C[4], 0.55, 0.5);
            if (once("runes", RUNES)) lights.add(0, -4, 50, C[5], 0.5, 0.35);
            if (t > RUNES && t < BREAK && R.chance(0.35)) ps.spawn(P.GRIT, R.range(-R1, R1), -0.5, R.range(-20, 20), -R.range(40, 120), R.range(0.5, 0.9), R.pick(new[] { ST[2], ST[3], ST[4] }), 1);
            if (t > RUNES && t < BREAK && R.chance(0.1)) ps.spawn(P.DUST, R.range(-R1, R1), -1, R.range(-12, 12), -R.range(4, 12), R.range(0.4, 0.7), DUST, R.range(1.5, 2.5));
            if (once("break", BREAK))
            {
                lights.add(0, -18, 64, C[4], 0.9, 0.6);
                lights.add(0, -8, 26, C[6], 0.8, 0.14);
                for (var i = 0; i < 18; i++)
                    rocks.add(new Bit { kind = B.CHUNK, x = R.range(-14, 14), y = -2, vx = R.range(-75, 75), vy = -R.range(170, 320), g = 1, drag = 0.7, bounce = 0.32, life = R.range(1.6, 2.4), a = R.range(0, TAU), va = R.range(-14, 14), s = R.range(1.3, 3), ramp = RUB });
                for (var i = 0; i < 60; i++)
                {
                    double u = R.range(-1, 1), a = -PI / 2 + u * 0.7, sp = R.range(80, 230) * (1 - 0.4 * Math.Abs(u));
                    ps.spawn(P.GRIT, u * 10, -1, cos(a) * sp, sin(a) * sp, R.range(1, 1.8), R.pick(new[] { ST[2], ST[3], ST[3], ST[4] }), R.chance(0.4) ? 2 : 1);
                }
                for (var i = 0; i < 12; i++)
                {
                    double s = R.sign();
                    ps.spawn(P.SMOKE, s * R.range(2, 14), -R.range(1, 5), s * R.range(35, 100), -R.range(4, 24), R.range(1.2, 2), DUST, R.range(3.5, 6), R.range(0, 0.1), PF.BIG);
                }
                for (var i = 0; i < 4; i++)
                {
                    double s = R.sign();
                    ps.spawn(P.SMOKE, s * R.range(10, 18), -R.range(2, 8), s * R.range(10, 30), -R.range(40, 90), R.range(1.4, 2.2), DUST, R.range(4, 6.5), R.range(0, 0.12), PF.BIG);
                }
                for (var i = 0; i < 24; i++)
                {
                    double a = -PI / 2 + R.range(-1.1, 1.1), sp = R.range(150, 360);
                    ps.spawn(P.SPARK, R.range(-6, 6), -2, cos(a) * sp, sin(a) * sp, R.range(0.25, 0.65));
                }
            }
            double rv = rise(t) - rise(prevT);
            if (t > BREAK && t < BREAK + 1.2 && rv > 0)
            {
                if (R.chance(Math.Min(0.9, rv * 140)))
                {
                    var e = topEdge();
                    if (e.Count > 0)
                    {
                        var (x, y) = R.pick(e);
                        ps.spawn(P.GRIT, x, y, R.range(-25, 25), -R.range(10, 60), R.range(0.8, 1.4), R.pick(new[] { ST[2], ST[3], ST[4] }), R.chance(0.3) ? 2 : 1);
                    }
                }
                if (R.chance(Math.Min(0.8, rv * 70)))
                {
                    double s = R.sign();
                    ps.spawn(P.SMOKE, s * R.range(10, 22), -R.range(1, 4), s * R.range(30, 80), -R.range(2, 12), R.range(1, 1.8), DUST, R.range(3, 5.5), 0, PF.BIG);
                }
            }
            if (once("heave2", BREAK + 0.64))
            {
                lights.add(0, -10, 56, C[4], 0.6, 0.4);
                for (var i = 0; i < 8; i++)
                    rocks.add(new Bit { kind = B.CHUNK, x = R.sign() * R.range(10, 22), y = -2, vx = R.sign() * R.range(25, 70), vy = -R.range(90, 180), g = 1, drag = 0.7, bounce = 0.3, life = R.range(1.2, 1.8), a = R.range(0, TAU), va = R.range(-12, 12), s = R.range(1.2, 2.4), ramp = RUB });
            }
            if (once("eyes", EYES))
            {
                foreach (var (ex, ey) in BEAST.glints)
                {
                    lights.add(ex, ey, 14, C[6], 0.7, 0.3);
                    for (var i = 0; i < 5; i++) ps.spawn(P.SPARK, ex, ey, R.range(-90, 90), R.range(-90, 20), R.range(0.15, 0.35));
                }
                for (var i = 0; i < 10; i++)
                {
                    double s = R.sign();
                    ps.spawn(P.DUST, s * R.range(8, 20), -1, s * R.range(30, 80), -R.range(3, 10), R.range(0.4, 0.8), DUST, R.range(1.5, 3));
                }
            }
            if (t > FADE + 0.05 && t < FADE + 0.75 && R.chance(0.45))
            {
                int x = R.Int(4, BEAST.w - 5), y = R.Int(2, BEAST.h - 4);
                if (BEAST.part[y * BEAST.w + x] != 0)
                {
                    double lx = x - BEAST.w / 2.0, ly = y - BEAST.h;
                    ps.spawn(P.SMOKE, lx, ly, R.range(-6, 6), -R.range(10, 26), left(0.9, 1.5), SOOT, R.range(2, 3.4));
                    if (R.chance(0.3)) ps.spawn(P.EMBER, lx, ly, R.range(-10, 10), -R.range(15, 40), left(0.6, 1.2), C[4], 1);
                }
            }
            rocks.update(dt);
            foreach (var b in rocks.list)
                if (b.rest && !b.flag)
                {
                    b.flag = true;
                    for (var i = 0; i < 2; i++) ps.spawn(P.DUST, b.x + R.range(-1.5, 1.5), -0.5, R.sign() * R.range(6, 30), -R.range(2, 12), R.range(0.3, 0.6), DUST, R.range(1.2, 2.4));
                }
            ps.update(dt);
            lights.update(dt);
        }

        public override void drawBack(Painter p, double _t, Opts o)
        {
            double h = heat(t);
            if (h <= 0.01) return;
            p.glow(0, -2, 52, C[4], 0.28 * h);
            p.glow(0, -22, 72, C[4], 0.1 * h);
            p.glow(0, -1, 22, C[5], 0.2 * h);
            double ck = smooth(RUNES, BREAK, t) * (1 - smooth(FADE, FADE + 0.7, t));
            if (ck > 0)
                foreach (var pts in cracks)
                    for (var i = 1; i < pts.Count; i++)
                    {
                        double u = (double)i / pts.Count;
                        if (u > ck * 1.1) break;
                        double cool = smooth(BREAK + 0.1, BREAK + 1.1, t);
                        int ci = roundi(6 - u * 2 - cool * 2.6);
                        p.line(pts[i - 1].x, pts[i - 1].y, pts[i].x, pts[i].y, C[(int)clamp(ci, 2, 6)], 1);
                    }
            const int n = 220;
            double prog = clamp(t / IGN) * PI;
            for (var j = 0; j < n; j++)
            {
                double a = ((double)j / n) * TAU, d = Math.Abs((((a - PI / 2 + PI * 3) % TAU) - PI));
                if (d > prog) continue;
                bool fresh = prog - d < 0.25 && t < IGN + 0.1;
                double f = noise(a * 6 + t * 5, 4) * 0.5 + 0.5, k = h * (0.7 + 0.5 * f);
                double ca = cos(a), sa = sin(a);
                p.dot(ca * R0, sa * R0 * SY, fresh ? WHITE : k > 0.95 ? C[6] : k > 0.6 ? C[5] : k > 0.35 ? C[4] : C[3]);
                p.dot(ca * (R0 + 2.2), sa * (R0 + 2.2) * SY, k > 0.8 ? C[4] : C[3], 0.9);
                if (t > RUNES - 0.15) p.dot(ca * R1, sa * R1 * SY, k > 0.9 ? C[5] : k > 0.5 ? C[4] : C[3], smooth(RUNES - 0.15, RUNES + 0.05, t));
                if (j % 11 == 0) p.glow(ca * R0, sa * R0 * SY, 9, C[4], 0.22 * k);
            }
            double rk = smooth(RUNES - 0.1, RUNES + 0.15, t);
            if (rk > 0)
                foreach (var (a, g) in runes)
                {
                    double k = h * rk * (0.75 + 0.35 * noise(t * 4 + a * 5, 8)), mid = (R0 + R1) / 2 + 0.5;
                    double tx = -sin(a), ty = cos(a), nx = cos(a), ny = sin(a);
                    (double x, double y) proj(double[] uv) => (nx * mid + tx * uv[0] * 1.1 + nx * uv[1], (ny * mid + ty * uv[0] * 1.1 + ny * uv[1]) * SY);
                    int col = k > 0.9 ? C[6] : k > 0.55 ? C[5] : C[4];
                    double al = Math.Min(1, k * 1.5);
                    foreach (var st in g)
                        for (var i = 1; i < st.Length; i++)
                        {
                            var (x0, y0) = proj(st[i - 1]);
                            var (x1, y1) = proj(st[i]);
                            p.line(x0, y0, x1, y1, col, al);
                        }
                }
            double hole = smooth(BREAK - 0.05, BREAK + 0.15, t) * (1 - smooth(BREAK + 0.95, BREAK + 1.5, t));
            if (hole > 0)
            {
                double hw = 15 * hole;
                p.shade(-hw - 1, -1, hw + 1, 4, (x, y, @out) =>
                {
                    double d = hypot(x / hw, (y - 0.5) / 3.2);
                    if (d > 1) return 0;
                    @out.c = d > 0.86 ? C[4] : d > 0.62 ? C[1] : C[0];
                    return 0;
                });
                p.glow(0, 0, 24, C[5], 0.3 * hole * h);
            }
            ps.draw(p, "back");
        }

        public override void draw(Painter p, double _t, Opts o)
        {
            double r = rise(t), off = BEAST.h * (1 - r), h = heat(t), fade = smooth(FADE + 0.1, FADE + 0.8, t);
            if (r > 0)
            {
                int W = BEAST.w, H = BEAST.h;
                double x0 = -W / 2.0, oy = off - H, k = Math.Min(1, h);
                bool gone(int x, int y) => fade > 0 && fade > 0.06 + 0.86 * (0.55 * (1 - (double)y / H) + 0.45 * rand(x, y, 3));
                foreach (var (x, y) in BEAST.outline)
                    if (y + oy < 0 && !gone(x, Math.Min(H - 1, Math.Max(0, y)))) p.px(x0 + x, y + oy, SH[0]);
                for (var y = 0; y < H; y++)
                {
                    double ly = y + oy;
                    if (ly >= 0) break;
                    double upRim = Math.Exp(ly / 17) * k, upPlane = Math.Exp(ly / 19) * k;
                    for (var x = 0; x < W; x++)
                    {
                        int i = y * W + x, pt = BEAST.part[i];
                        if (pt == 0 || gone(x, y)) continue;
                        var ramp = pt == 2 ? HR : SH;
                        double a = BEAST.amb[i];
                        int si = BEAST.crease[i] != 0 ? 0 : a > 0.74 ? 4 : a > 0.56 ? 3 : a > 0.36 ? 2 : 1;
                        if (pt == 2 && si > 0) si = Math.Min(4, si + (y < 3 ? 2 : 1));
                        double Lr = (double)BEAST.rim[i] * upRim, Lp = (double)BEAST.down[i] * upPlane * 0.6;
                        int c = ramp[si];
                        if (Lr > 0.7) c = C[5];
                        else if (Lr > 0.48) c = C[4];
                        else if (Lr > 0.3 || Lp > 0.42) c = C[3];
                        else if (Lr > 0.17 || Lp > 0.26) c = mix(C[2], ramp[si], 0.3);
                        else if (Lr > 0.08 || Lp > 0.12) c = mix(ramp[si], C[1], 0.6);
                        p.px(x0 + x, ly, c);
                    }
                }
                foreach (var (x, y) in BEAST.tusks) if (y + oy < 0 && !gone(x, y)) p.px(x0 + x, y + oy, mix(HR[4], C[4], 0.35 * k));
                foreach (var (x, y) in BEAST.eyes) if (y + oy < 0 && !gone(x, y)) p.px(x0 + x, y + oy, t > EYES - 0.05 ? (t < EYES + 0.1 ? WHITE : C[6]) : t > BREAK + 0.5 ? C[2] : SH[0]);
                if (t > EYES - 0.05)
                {
                    double k2 = (1 - smooth(FADE + 0.6, FADE + 1.0, t)) * (0.85 + 0.15 * sin(t * 13));
                    foreach (var (ex, ey0) in BEAST.glints)
                    {
                        double ey = ey0 + off;
                        if (ey >= 0) continue;
                        p.glow(ex + 0.5, ey, 6, C[5], 0.5 * k2);
                        double g = (t - EYES) / 0.3;
                        if (g > 0 && g < 1)
                        {
                            double L = 9 * pow(1 - g, 1.5);
                            p.line(ex - L, ey, ex + L, ey, colorFn((double u) => Math.Abs(u - 0.5) < 0.18 ? WHITE : Math.Abs(u - 0.5) < 0.35 ? C[6] : C[5]));
                            if (g < 0.4) p.line(ex, ey - 2 * (1 - g), ex, ey + 2 * (1 - g), C[6]);
                        }
                        else if (fade > 0.6 && k2 > 0.05) p.px(ex, ey, C[6]);
                    }
                }
                p.glow(0, -6, 30, C[4], 0.25 * h * r);
            }
            rocks.draw(p);
            ps.draw(p, "front");
            lights.draw(p);
        }
    }
}
