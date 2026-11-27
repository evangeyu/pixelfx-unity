// The flame tail, puffs and embers are adapted from Sprite Fusion's open-source fire
// (https://www.spritefusion.com/pixel-art-vfx/fire), MIT License, Copyright (c) 2026 Hugo Duprez.
// port-of: src/fx/critters/wisp.js@64e55041da44c6ca073ee889a067d5eb03f133fb
using System;
using static PixelFx.Px;
using static PixelFx.Effects.CrittersLib;

namespace PixelFx.Effects
{
    public sealed class WispFx : Effect
    {
        public const string ID = "critters/wisp";
        private static readonly Meta META = new Meta
        {
            name = "Wisp",
            desc = "A will-o'-the-wisp loops a figure-eight over the floor: a little soul-flame with a face, its flame tail licking up and streaming behind, shedding puffs and sparks.",
            tags = new[] { "critter", "wisp", "spirit", "flame", "magic", "flying", "loop" },
            size = new double[] { 128, 104 },
            origin = new double[] { 64, 96 },
            duration = 3.2,
            loop = true,
            fps = 30,
            bg = "ground",
            options = new Opts
            {
                ["palette"] = new[] { "#0a1f2e", "#0f3d52", "#14707e", "#1fa8a8", "#4fe0c8", "#a8fff0", "#ffffff" },
                ["hover"] = 36.0,
                ["seed"] = 1.0,
            },
        };
        public override Meta meta => META;

        private const double D = 3.2;
        [ThreadStatic] private static CritterSwarm swarm;
        private static readonly (double dx, double h, double w, double n)[] TAILS = { (-3.5, 13, 2.5, 3), (3.5, 14, 2.5, 7), (0, 20, 3.2, 11) };

        private static (double x, double y, double vx, double vy) at(double t, double hover)
        {
            double a = (t / D) * TAU;
            return (34 * sin(a), -hover - 10 * sin(2 * a), ((34 * TAU) / D) * cos(a), ((-20 * TAU) / D) * cos(2 * a));
        }

        public override void draw(Painter p, double time, Opts o)
        {
            double seed = o.num("seed", 1), hover = o.num("hover", 36), t = shift(time, D, seed);
            var C = fit(o.colors("palette"), 7);
            var S = at(t, hover);
            var heat = new[] { C[6], C[6], C[5], C[5], C[4], C[4], C[3], C[3], C[3] };
            double lean = clamp(-S.vx / 80, -0.9, 0.9), stretch = clamp(S.vy / 120, -0.3, 0.4), X = S.x, Y = S.y;

            cycle(t, D, 30, seed * 7 + 1, r => r.range(0.3, 0.6), (age, L, r, _) =>
            {
                var S0 = at(wrap(t - age, D), hover);
                var xy = Px.fly(S0.x + r.range(-3, 3), S0.y - r.range(0, 4), r.range(-8, 8), -r.range(6, 16), age, -40, 2.5);
                firePuff(p, xy.x, xy.y, 1 - age / L, r.range(1.2, 2.6), r.next() * 100, heat);
            });

            for (int li = 0; li < 4; li++)
                foreach (var (dx, h, w, n) in TAILS)
                {
                    double hh = (h + 0.25 * h * lnoise(t, D, 9, n, 5)) * (1 + stretch);
                    tongue(p, X + dx, Y - 2, hh, w, lnoise(t, D, 6, n, 40) * 1.5 + lean * hh * 0.9, t, D, n, heat, li);
                }

            const double R = 7.5;
            p.shade(X - R - 2, Y - R - 2, X + R + 2, Y + R + 2, (x, y, _) =>
            {
                double dx = x - X, dy = y - Y, ang = Math.Atan2(dy, dx), rr = R + 0.7 * lnoise(t, D, 16, ang * 1.6 + 10, 3) + (dy > 0 ? -0.6 : 0);
                double d = hypot(dx, dy) / rr;
                if (d > 1) return 0;
                return d < 0.42 ? C[6] : d < 0.68 ? C[5] : d < 0.88 ? C[4] : C[3];
            });

            int look = (int)round(clamp(S.vx / 60, -1, 1));
            double wt = wrap(t, D);
            bool blink = wt > 2.2 && wt < 2.28;
            foreach (int s in new[] { -1, 1 })
            {
                double ex = round(X) + s * 2 - (s > 0 ? 0 : 1) + look, ey = round(Y) - 1;
                if (blink) { p.px(ex, ey + 1, C[1]); p.px(ex + 1, ey + 1, C[1]); }
                else
                {
                    for (int k = 0; k < 3; k++) { p.px(ex, ey + k, C[1]); p.px(ex + 1, ey + k, C[1]); }
                    p.px(ex + (look > 0 ? 1 : 0), ey, C[6]);
                }
            }
            p.px(round(X) + look, round(Y) + 3, C[2]);
            p.px(round(X) - 1 + look, round(Y) + 3, C[2]);

            var sw = (swarm ??= new CritterSwarm()).begin(t);
            sw.ps.sparks = new[] { C[6], C[5], C[4], C[3] };
            cycle(t, D, 26, seed * 7 + 2, r => r.range(0.8, 1.6), (age, L, r, _) =>
            {
                var S0 = at(wrap(t - age, D), hover);
                double s = r.next() * 100;
                var xy = Px.fly(S0.x + r.range(-5, 5), S0.y - r.range(4, 12), r.range(-20, 20), -r.range(20, 45), age, -15, 1.6);
                sw.add(P.EMBER, xy.x + sin(age * 2.3 + s) * 3 * Math.Min(1, age), xy.y, 0, 0, age, L, C[4], r.chance(0.3) ? 2 : 1, 0, s);
            });
            sw.draw(p);

            double fl = 0.85 + 0.15 * lnoise(t, D, 22, 0, 9);
            p.glow(X + lean * 3, Y - 6, 46 * fl, C[4], 0.38);
            p.glow(X, Y - 1, 13, C[5], 0.35 * fl);
        }

        public override void drawBack(Painter p, double time, Opts o)
        {
            double seed = o.num("seed", 1), hover = o.num("hover", 36), t = shift(time, D, seed);
            var C = fit(o.colors("palette"), 7);
            var S = at(t, hover);
            double near = clamp(1 - (-S.y - 24) / 30);
            shadow(p, S.x, 0, 7, 1.2, C[0], 0.4);
            for (int x = -24; x <= 24; x += 6) p.glow(S.x + x, -1, 16, C[4], (0.08 + 0.1 * near) * (1 - Math.Abs(x) / 32.0));
        }
    }
}
