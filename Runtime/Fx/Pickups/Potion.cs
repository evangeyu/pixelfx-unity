// The bubbles (lit and shaded rims, a highlight, a dotted pop) follow Sprite Fusion's open-source bubbles
// (https://www.spritefusion.com/pixel-art-vfx/bubbles), MIT License, Copyright (c) 2026 Hugo Duprez.
// port-of: src/fx/pickups/potion.js@bfefca9ad8b6f82a00c7f29b9c854887986b5aca
using System;
using static PixelFx.Px;
using static PixelFx.Effects.PickupsLib;

namespace PixelFx.Effects
{
    public sealed class Potion : Effect
    {
        public const string ID = "pickups/potion";

        private static readonly Meta META = new Meta
        {
            name = "Potion",
            desc = "A round glass flask of glowing brew rocks in the air: the brew sloshes behind the rock, bubbles rise and pop, light glows through the glass, wisps curl off the cork.",
            tags = new[] { "pickup", "potion", "flask", "brew", "magic", "loop" },
            size = new double[] { 56, 72 },
            origin = new double[] { 28, 64 },
            duration = 2.4,
            loop = true,
            fps = 30,
            bg = "ground",
            options = new Opts { ["palette"] = new[] { "#1a0516", "#3d0a33", "#701560", "#b0228f", "#f53cd1", "#ff86e6", "#ffd2f6", "#ffffff" }, ["seed"] = 5.0 },
        };

        public override Meta meta => META;

        private const double RB = 7, HOVER = 17, NECK = 2, LIP = -12, CORK_TOP = -16;
        private static readonly int INK = hex("#120d1a"), GLASS = hex("#2a2236");
        private static readonly int[] CORK = { hex("#2a160c"), hex("#4e2c16"), hex("#7a4a26"), hex("#a8703a"), hex("#d09a5a") };
        private readonly Layer L = new Layer(40, 44);

        private static (double y, double tilt) pose(double ph) => (-HOVER - 1.4 * sin(ph * TAU), 0.13 * sin(ph * TAU + 0.4));
        private static double surface(double x, double ph) => -0.5 + 0.17 * sin(ph * TAU - 0.9) * x + 0.45 * sin(x * 0.85 + ph * TAU * 3);

        private void flask(Painter p, int[] C, double t, double ph, double cy, double tilt, double seed)
        {
            double ct = cos(tilt), st = sin(tilt);
            L.begin(-20, Math.Floor(cy) - 22);
            L.fill(-20, Math.Floor(cy) - 22, 19, Math.Floor(cy) + 12, (px, py) =>
            {
                double wx = px, wy = py - cy, fx = wx * ct + wy * st, fy = -wx * st + wy * ct, d = hypot(fx, fy);
                if (fy < LIP - 0.5 && fy >= CORK_TOP && Math.Abs(fx) <= NECK + 0.2) return CORK[fy < CORK_TOP + 1 ? 4 : fx < -0.6 ? 3 : fx > 1 ? 1 : 2];
                if (fy >= LIP - 0.5 && fy < LIP + 1 && Math.Abs(fx) <= NECK + 1.4) return fx < 0 ? mix(WHITE, C[6], 0.4) : mix(GLASS, C[5], 0.45);
                bool inNeck = fy >= LIP + 1 && fy < -RB + 2 && Math.Abs(fx) <= NECK + 0.6;
                if (d > RB && !inNeck) return 0;
                bool wall = inNeck ? Math.Abs(fx) > NECK - 0.5 : d > RB - 1;
                double s = surface(wx, ph), depth = wy - s;
                if (!wall && !inNeck && depth > 0)
                {
                    double core = 1 - hypot(wx * 0.85, wy - 1.8) / RB;
                    if (depth < 0.9) return wx < -1.5 && wx > -4.5 ? WHITE : C[6];
                    int k = core > 0.62 ? 5 : core > 0.38 ? 4 : core > 0.18 ? 3 : 2;
                    if (depth < 1.9 && k < 5) k++;
                    if (wx > 1.5 && wy > 2) k--;
                    return C[Math.Max(2, Math.Min(6, k))];
                }
                if (wall)
                {
                    double lit = (-fx * 0.75 - fy * 0.66) / Math.Max(1, d);
                    if (inNeck) return fx < 0 ? mix(GLASS, C[6], 0.55) : mix(GLASS, C[5], 0.3);
                    if (lit > 0.82) return mix(WHITE, C[6], 0.3);
                    if (lit > 0.3) return mix(GLASS, C[6], 0.5);
                    return depth > 0 ? C[3] : mix(GLASS, C[5], 0.28);
                }
                return GLASS;
            });
            L.outline(INK).draw(p);
            for (double a = 3.45; a < 4.35; a += 0.04)
            {
                double lx = cos(a + tilt) * (RB - 2.2), ly = sin(a + tilt) * (RB - 2.2);
                p.px(lx, cy + ly, a > 3.7 && a < 4.1 ? WHITE : mix(WHITE, C[6], 0.5));
            }
            p.px(round(2 * cos(tilt) + 3 * sin(tilt)), round(cy - 3), WHITE);
            cycle(t, META.duration, 10, seed, (g) => g.range(0.7, 1.3), (age, life, r, _) =>
            {
                double x0 = r.range(-4, 4), r0 = r.range(0.6, 1.7), vy = r.range(7, 13);
                double x = x0 + sin(age * r.range(5, 9) + r.range(0, TAU)) * 0.7, y = cy + 5.5 - vy * age, ph2 = (t + age) / META.duration;
                double top = cy + surface(x, ph2);
                if (y > top + 0.8)
                {
                    double rr = r0 * (0.7 + 0.5 * (age / life));
                    if (hypot(x, y - cy) > RB - 1.5) return;
                    if (rr < 0.95) p.px(x, y, C[6]);
                    else
                    {
                        p.px(x, y, C[3]); p.px(x + 1, y, C[6]); p.px(x, y - 1, WHITE); p.px(x + 1, y - 1, C[6]);
                        if (rr > 1.4) { p.px(x - 1, y, C[5]); p.px(x, y + 1, C[4]); }
                    }
                    p.glow(x + 0.5, y, 3, C[6], 0.15);
                }
                else
                {
                    double k = clamp((top + 0.8 - y) / 3);
                    if (k >= 1) return;
                    for (double a = PI; a < TAU; a += 0.6) p.dot(x + cos(a) * (1 + k * 2), top - 0.5 + sin(a) * (1 + k * 2) * 0.5, k < 0.5 ? WHITE : C[6], 1.2 - k);
                    p.dot(x - 1, top - 1.5 - k * 3, C[6], 1 - k);
                    p.dot(x + 1.5, top - 2 - k * 4, WHITE, 1 - k);
                }
            });
        }

        public override void drawBack(Painter p, double t, Opts o)
        {
            var C = PickupsLib.fit(o.colors("palette"), 8);
            double seed = o.num("seed", 5), ph = t / META.duration;
            var (y, _) = pose(ph);
            blobShadow(p, 0, 7.5, 0.8 - (-y - HOVER + 1.4) * 0.06);
            pool(p, 0, 0.5, 18, 3, C[5], 0.3);
            cycle(t, META.duration, 7, seed + 1, (g) => g.range(1.2, 1.8), (age, life, r, _) =>
            {
                double side = r.sign(), f = r.range(3, 4.5), ph0 = r.range(0, TAU), vy = r.range(11, 16), x0 = r.range(-1, 1);
                for (var i = 0; i < 9; i++)
                {
                    double a = age - i * 0.04;
                    if (a < 0) break;
                    double x = x0 + sin(a * f + ph0) * (0.8 + a * 3.2) * side, yy = y + CORK_TOP - 1 - a * vy;
                    double k = (1 - a / life) * Math.Min(1, a / 0.15) * (1 - i / 9.0);
                    p.dot(x, yy, i == 0 ? WHITE : i < 3 ? C[6] : C[5], k * 1.4);
                    if (i == 0) p.glow(x, yy, 4, C[5], 0.3 * k);
                }
            });
        }

        public override void draw(Painter p, double t, Opts o)
        {
            var C = PickupsLib.fit(o.colors("palette"), 8);
            double seed = o.num("seed", 5), ph = t / META.duration;
            var (y, tilt) = pose(ph);
            p.glow(0, y + 1.5, 26, C[4], 0.22);
            flask(p, C, t, ph, y, tilt, seed);
            p.glow(0, y + 2, 10, C[5], 0.38 + 0.08 * sin(ph * TAU * 2));
            double g = ((ph + 0.2) % 0.5) / 0.5;
            if (g < 0.16) glint(p, -4, y - 4, 2.6 * sin((g / 0.16) * PI), WHITE, 0.4);
        }
    }
}
