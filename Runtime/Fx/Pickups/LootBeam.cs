// The column recipe (ramp bands out from a white core, drifting strands, dithered edges, light every few rows)
// is adapted from Sprite Fusion's open-source holy light (https://www.spritefusion.com/pixel-art-vfx/holy-light),
// MIT License, Copyright (c) 2026 Hugo Duprez.
// port-of: src/fx/pickups/loot-beam.js@0963f9ff1c7ff97a124d27a0cc8e247e7924c138
using System;
using static PixelFx.Px;
using static PixelFx.Effects.PickupsLib;

namespace PixelFx.Effects
{
    public sealed class LootBeam : Effect
    {
        public const string ID = "pickups/loot-beam";

        private static readonly Meta META = new Meta
        {
            name = "Loot beam",
            desc = "A dropped sword in a tall pillar of rarity light: a white core thinning to the sky, rings pulsing across the floor, motes streaming up, a glint racing up the shaft.",
            tags = new[] { "pickup", "loot", "beam", "rarity", "drop", "item", "loop" },
            size = new double[] { 96, 176 },
            origin = new double[] { 48, 162 },
            duration = 2.4,
            loop = true,
            fps = 30,
            bg = "ground",
            options = new Opts
            {
                ["palette"] = new[] { "#140a24", "#2c1250", "#4b1d86", "#7330c0", "#a050f0", "#c890ff", "#ecd4ff", "#ffffff" },
                ["seed"] = 4.0,
            },
        };

        public override Meta meta => META;

        private const int H = 150, OX = 4;
        private static readonly double[] RINGS = { 0.08, 0.58 };
        private static readonly int[] STEEL = { hex("#151726"), hex("#2c3149"), hex("#4f5775"), hex("#8a93b3"), hex("#d6dcef"), hex("#ffffff") };
        private static readonly int[] GOLD = { hex("#3a2008"), hex("#7a4a10"), hex("#b8801c"), hex("#e8b432"), hex("#ffe27a"), hex("#fff6cc") };
        private static readonly int[] LEATHER = { hex("#1e0f0e"), hex("#3e2016"), hex("#633620") };
        private static readonly int INK = hex("#0d0b14");
        private readonly Layer L = new Layer(40, 24);

        private static double since(double ph, int k) => (((ph - RINGS[k]) % 1) + 1) % 1;
        private static int axis(double x) => (int)Math.Floor(-4 + (x + 4) / 7.0 + 0.5);

        private void sword(Painter p, int[] C, double ph)
        {
            int edgeLit(int x) => Math.Abs(x + OX - 0.5) < 6 ? C[6] : mix(STEEL[4], C[6], 0.45);
            L.begin(-16, -12);
            for (var x = -11; x <= 10; x++)
            {
                int a = axis(x);
                if (x <= -9)
                {
                    int m = x + 10;
                    if (m == 0) { L.set(x + OX, a - 1, C[6]); L.set(x + OX, a, WHITE); L.set(x + OX, a + 1, C[4]); }
                    else L.set(x + OX, a, m < 0 ? C[5] : C[3]);
                }
                else if (x <= -5)
                {
                    L.set(x + OX, a, LEATHER[(x & 1) != 0 ? 2 : 1]);
                    L.set(x + OX, a + 1, LEATHER[(x & 1) != 0 ? 1 : 0]);
                }
                else if (x <= -3)
                {
                    for (var y = a - 3; y <= a + 3; y++)
                    {
                        bool end = y == a - 3 || y == a + 3;
                        L.set(x + OX, y, y == a ? (x == -4 ? C[6] : C[4]) : x == -4 ? (end ? GOLD[3] : mix(GOLD[4], C[6], 0.3)) : end ? GOLD[0] : GOLD[1]);
                    }
                }
                else
                {
                    int tip = x - 8;
                    if (tip < 1) L.set(x + OX, a - 1, edgeLit(x));
                    if (tip < 2) L.set(x + OX, a, tip == 1 ? edgeLit(x) : mix(STEEL[3], C[4], 0.2));
                    L.set(x + OX, a + 1, tip == 2 ? STEEL[2] : STEEL[0]);
                }
            }
            L.outline(INK).draw(p);
            double g = (ph - 0.72) / 0.16;
            if (g > 0 && g < 1)
            {
                double x = -1 + 9 * ease.inOutSine(g);
                glint(p, x + OX, axis(round(x)) - 1, 2.6 * sin(g * PI), WHITE, 0.5);
            }
        }

        private static void ring(Painter p, int[] C, double a, bool back)
        {
            const double L1 = 1.1;
            double k = a / L1;
            if (k >= 1) return;
            double r = 3 + 24 * ease.outCubic(k), th = Math.Max(1, 3.2 * (1 - k));
            band(p, 0.5, 0, r, 0.2, th, Math.Min(1, 1.25 * (1 - k)), new[] { C[2], C[4], C[5], C[6] }, (g) => (sin(g) < 0) == back, k < 0.12);
            if (!back) foreach (var s in new[] { -1, 1 }) p.glow(0.5 + s * r, -1, 8, C[5], 0.35 * (1 - k));
        }

        private static void column(Painter p, int[] C, double t, double T)
        {
            double ph = t / T, beat = 0;
            for (var k = 0; k < RINGS.Length; k++)
            {
                double s = since(ph, k) * T;
                beat = Math.Max(beat, Math.Max(Math.Exp(-s * 7) * (s < 0.5 ? 1 : 0), Math.Exp(-((T - s) * 30))));
            }
            double gq = (ph - 0.22) / 0.42, gh = gq > 0 && gq < 1 ? 4 + (H - 4) * ease.inQuad(gq) : -100;
            double shimmer = Math.Floor(ph * 24);
            for (var y = -1; y >= -H; y--)
            {
                double h = -y - 0.5, u = h / H, fade = 1 - smooth(0.25, 1, u);
                double w = (4.2 * (1 - 0.45 * u) + 3.2 * Math.Exp(-h / 7)) * (1 + 0.2 * beat);
                double seg = Math.Floor(h / 3 + rand(Math.Floor(h / 9), 5) * 2), flick = Math.Floor(ph * 12);
                if (u > 0.66 && rand(seg, flick, 7) > 1.75 - u * 1.65) continue;
                bool thread = u > 0.58 && rand(seg, flick, 9) < (u - 0.58) * 3;
                int climb = (((h / 30 - ph * 3) % 1) + 1) % 1 < 0.1 ? 1 : 0;
                double trail = gh - h > 0 && gh - h < 18 ? 1 - (gh - h) / 18 : 0;
                int X = thread ? 0 : (int)Math.Ceiling(w * 1.6);
                for (var x = -X; x <= X; x++)
                {
                    double q = Math.Abs(x) / w, cw = 0.2 + 0.18 * (1 - smooth(0, 0.5, u));
                    int lvl = q < cw ? 0 : q < 0.47 ? 1 : q < 0.72 ? 2 : q < 1 ? 3 : 4;
                    for (var s = 0; s < 3; s++)
                    {
                        double sx = (s - 1) * w * 0.55 + sin(h * 0.09 + ph * TAU * (s + 1) + s * 2) * 0.9;
                        if (Math.Abs(x - sx) < 0.5) lvl = Math.Max(0, lvl - 1);
                    }
                    if (rand(y, shimmer, 3) < 0.05 && lvl > 0) lvl--;
                    if (q < 0.72) lvl = Math.Max(0, lvl - climb - (trail > 0.3 ? 1 : 0));
                    double a = lvl <= 2 ? 1 : ((1.55 - q) / 0.75) * fade * 1.2;
                    if (a <= 0) continue;
                    p.dot(x, y, thread ? (u > 0.85 ? C[6] : WHITE) : lvl == 0 ? (u > 0.8 ? C[6] : WHITE) : C[7 - lvl], a);
                }
                double near = smooth(8, 20, h);
                if ((y & 3) == 0) p.glow(0.5, y, w * 2.6 + 6, C[5], 0.36 * near * (0.3 + 0.7 * fade) * (1 + 0.4 * beat));
                if ((y & 15) == 0) p.glow(0.5, y, 34, C[4], 0.2 * near * (0.25 + 0.75 * fade));
            }
            if (gh > 0)
            {
                glint(p, 0, -gh, 3.5 * (1 - gq * 0.5), C[6], 0.6);
                p.glow(0.5, -gh, 14, C[5], 0.45);
            }
            flare(p, 0.5, -5, 8 + 3 * beat + sin(ph * TAU * 4) * 0.8, 0.6 + 0.4 * beat, C);
            p.glow(0.5, -16, 16, C[4], 0.12 + 0.25 * beat);
        }

        private static void motes(Painter p, int[] C, double t, double T, double seed)
        {
            cycle(t, T, 30, seed, (g) => g.range(1.0, 2.2), (age, life, r, _) =>
            {
                bool inner = r.chance(0.3);
                double side = r.sign(), x0 = inner ? r.range(-3, 3) : side * r.range(4, 15), vy = r.range(22, 52) * (inner ? 1.5 : 1);
                double x = x0 + sin(age * r.range(1.5, 3.5) + r.range(0, TAU)) * 1.6, y = -r.range(1, 10) - vy * age;
                double k = Math.Min(1, Math.Min(age / 0.25, (life - age) / 0.5));
                if (k <= 0 || y < -H) return;
                if (r.chance(0.22))
                {
                    double tw = 0.5 + 0.5 * sin(age * r.range(9, 14) + r.range(0, TAU));
                    if (tw * k > 0.3) glint(p, x, y, tw > 0.75 ? 2 : 1, C[6], 0.4 * k);
                    return;
                }
                p.dot(x, y, inner ? WHITE : C[6], k * 1.5);
                p.dot(x, y + 1, inner ? C[6] : C[4], k);
                p.dot(x, y + 2, C[3], k * 0.6);
                p.glow(x + 0.5, y + 0.5, 3.5, C[5], 0.35 * k);
            });
        }

        public override void drawBack(Painter p, double t, Opts o)
        {
            var C = PickupsLib.fit(o.colors("palette"), 8);
            double T = META.duration, ph = t / T;
            pool(p, 0.5, 0, 34, 5, C[4], 0.14);
            p.shade(-30, -0.5, 31, 6, (x, y, @out) =>
            {
                double dx = (x - 0.5) / 30, dy = y / 6, d = dx * dx + dy * dy;
                if (d >= 1) return 0;
                double om = 1 - Math.Sqrt(d);
                @out.l = C[5];
                @out.k = 0.4 * om * om;
                return 0;
            });
            for (var x = -16; x <= 16; x++)
            {
                double q = Math.Abs(x) / 16.5, a = 1.35 - q * 1.25;
                p.dot(x, 0, q < 0.3 ? WHITE : q < 0.6 ? C[6] : C[5], a);
                if (q < 0.75) p.dot(x, 1, q < 0.3 ? C[6] : q < 0.55 ? C[5] : C[4], a * 0.8);
                if (q < 0.4) p.dot(x, 2, C[4], a * 0.5);
            }
            for (var k = 0; k < RINGS.Length; k++) ring(p, C, since(ph, k) * T, true);
            column(p, C, t, T);
        }

        public override void draw(Painter p, double t, Opts o)
        {
            var C = PickupsLib.fit(o.colors("palette"), 8);
            double seed = o.num("seed", 4), T = META.duration, ph = t / T;
            blobShadow(p, OX - 0.5, 12.5, 0.95);
            sword(p, C, ph);
            for (var k = 0; k < RINGS.Length; k++) ring(p, C, since(ph, k) * T, false);
            motes(p, C, t, T, seed);
        }
    }
}
