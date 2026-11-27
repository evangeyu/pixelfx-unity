// The caustic light and the bubbles are adapted from Sprite Fusion's open-source bubbles
// (https://www.spritefusion.com/pixel-art-vfx/bubbles), MIT License, Copyright (c) 2026 Hugo Duprez.
// port-of: src/fx/critters/fish-school.js@7b626afa3f515a87fb6be2e0fb2b6d637071df4f
using System;
using static PixelFx.Px;
using static PixelFx.Effects.CrittersLib;

namespace PixelFx.Effects
{
    public sealed class FishSchool : Effect
    {
        public const string ID = "critters/fish-school";
        private static readonly Meta META = new Meta
        {
            name = "Fish school",
            desc = "A school of fish holds station in two depth rows: bodies wag into swinging tails, one darts ahead now and then, bubbles rise and caustic light ripples over them.",
            tags = new[] { "critter", "fish", "school", "sea", "underwater", "swim", "loop" },
            size = new double[] { 136, 80 },
            origin = new double[] { 68, 40 },
            duration = 4.8,
            loop = true,
            fps = 30,
            bg = "dark",
            options = new Opts
            {
                ["palette"] = new[] { "#0a1a2a", "#123552", "#1d5a7e", "#2f8aa8", "#62bccc", "#bfe8e6", "#f4fff8" },
                ["stripe"] = new[] { "#5a1e14", "#d8582a", "#ffa04a" },
                ["seed"] = 1.0,
            },
        };
        public override Meta meta => META;

        private const double D = 4.8;
        [ThreadStatic] private static CritterGrid grid;
        private static readonly (double x, double y, double s, bool back, double ph)[] SCHOOL =
        {
            (-34, -16, 0.72, true, 0.1), (2, -20, 0.68, true, 0.55), (30, -10, 0.7, true, 0.3),
            (-22, 4, 1, false, 0.8), (12, -4, 1, false, 0.2), (-40, -2, 0.95, false, 0.45), (26, 14, 0.96, false, 0.65),
        };

        private static void fish(CritterGrid g, int[] C, int[] Sp, double s, double t, double ph, double dart)
        {
            g.clear();
            double L = 15 * s, H = 8 * s, beats = 12 + (dart > 0 ? 6 : 0), w = (t / D) * TAU * beats + ph * TAU;
            double amp = (1.3 + 1.2 * dart) * s;
            double bend(double u) => amp * pow(u, 1.8) * sin(w - 4 * u);
            double prof(double u) => u < 0.3 ? Math.Sqrt(u / 0.3) : 1 - pow((u - 0.3) / 0.7, 1.5) * 0.72;
            double hh(double u) => (H / 2) * prof(u);

            g.shade(-L, -H, 0, H, (x, y) =>
            {
                double u = -x / L, dy = y - bend(u), h = hh(u);
                if (u < 0 || u > 1 || Math.Abs(dy) > h) return 0;
                double v = dy / h;
                if (v > -0.12 && v < 0.12 && u > 0.22 && u < 0.92) return u < 0.3 ? Sp[1] : Sp[v < 0 ? 2 : 1];
                if (v < -0.6) return u < 0.5 && v < -0.8 ? C[3] : C[2];
                if (v < -0.12) return C[3];
                if (v < 0.5) return C[4];
                return v > 0.86 ? C[4] : C[5];
            });

            double tb = bend(1), ta = Math.Atan(amp * 1.8 * 0.9 * cos(w - 4)) * 0.8, TL = 6 * s, hb = hh(1);
            double[] rot(double dx, double dy) => new[] { -(L + dx * cos(ta) - dy * sin(ta)), tb + dx * sin(ta) + dy * cos(ta) };
            g.poly(new[] { rot(-0.5, -hb), rot(TL, -hb - 3.4 * s), rot(TL * 0.62, 0), rot(TL, hb + 3.4 * s), rot(-0.5, hb) }, (x, y) => y < tb - 1 ? C[4] : C[3], 0.88);

            const double d0 = 0.34, d1 = 0.66;
            g.poly(
                new[] { new[] { -d0 * L, bend(d0) - hh(d0) + 0.5 }, new[] { -(d0 + 0.08) * L, bend(d0) - hh(d0) - 3.6 * s }, new[] { -d1 * L, bend(d1) - hh(d1) + 0.5 } },
                (x, _) => ((int)round(x) % 2 != 0) ? C[3] : C[4],
                0.85
            );
            double pf = sin(w * 0.5) * 1.2;
            g.set(-0.34 * L, bend(0.34) + 1.5 * s + pf * 0.3, C[4], 0.85);
            g.set(-0.34 * L - 1, bend(0.34) + 2 * s + pf * 0.6, C[4], 0.85);
            for (int y = -2; y <= 1; y++) g.set(-0.26 * L, bend(0.26) + y * s, C[2]);
            double ex = -0.13 * L - 1, ey = bend(0.13) - 0.25 * H;
            g.set(ex, ey, C[0]); g.set(ex + 1, ey, C[0]); g.set(ex, ey + 1, C[1]); g.set(ex + 1, ey + 1, C[0]);
            g.set(ex + 1, ey, C[6]);
            g.outline(C[0]);
        }

        private static (double x, double y, double dart) place((double x, double y, double s, bool back, double ph) f, int i, double t)
        {
            double bx = f.x, by = f.y, ph = f.ph, a = (t / D) * TAU;
            double dt = wrap(t - ((i * 0.71 * D) % D), D);
            double dart = i == 4 ? (dt < 0.25 ? ease.outCubic(dt / 0.25) : dt < 1.6 ? 1 - ease.inOutSine((dt - 0.25) / 1.35) : 0) : 0;
            return (bx + 3 * sin(a + ph * TAU) + 8 * dart, by + 1.8 * sin(2 * a + ph * 5), i == 4 && dt < 0.6 ? 1 - dt / 0.6 : 0);
        }

        private static void caustics(Painter p, int[] C, double t)
        {
            double a = (t / D) * TAU;
            for (int y = -38; y < 38; y++)
                for (int x = -66; x < 66; x++)
                {
                    double fall = clamp(1 - (pow(x / 64.0, 2) + pow(y / 40.0, 2))) * (0.6 + 0.4 * clamp(-y / 40.0 + 0.6));
                    if (fall <= 0) continue;
                    double u = x * 0.16 + 1.9 * sin(y * 0.12 + a), v = y * 0.19 + 1.9 * sin(x * 0.1 - a);
                    double n1 = sin(u) + sin(v), sh = 0.75 + 0.25 * sin(x * 0.05 - y * 0.04 + 2 * a);
                    double f = Math.Max(0, 1 - Math.Abs(n1) * 5) * fall * sh;
                    if (f > 0.55) p.light(x, y, C[4], 0.3);
                    else if (f > 0.25) p.light(x, y, C[3], 0.14);
                }
        }

        public override void draw(Painter p, double time, Opts o)
        {
            double seed = o.num("seed", 1), t = shift(time, D, seed);
            var C = fit(o.colors("palette"), 7);
            var Sp = fit(o.colors("stripe"), 3);
            var g = (grid ??= new CritterGrid(-28, -12, 34, 24));
            foreach (var (x0, w, ph) in new[] { (-30.0, 10.0, 0.0), (14.0, 7.0, 2.1), (44.0, 12.0, 4.0) })
            {
                double sw = sin((t / D) * TAU + ph) * 4;
                p.glowLine(x0 + sw - 12, -40, x0 + sw + 8, 40, w, C[4], 0.05);
            }
            foreach (bool back in new[] { true, false })
                for (int i = 0; i < SCHOOL.Length; i++)
                {
                    var f = SCHOOL[i];
                    if (f.back != back) continue;
                    var P2 = place(f, i, t);
                    fish(g, C, Sp, f.s, t, f.ph, P2.dart);
                    if (back) g.recolor((x, y, c, _, _) => mix(c, C[1], 0.42));
                    g.draw(p, 1, P2.x, P2.y);
                }
            var bubCols = new[] { C[6], C[5], C[4], C[3] };
            cycle(t, D, 9, seed * 13 + 1, r => r.range(1.6, 2.6), (age, L, r, i) =>
            {
                var f = SCHOOL[i % SCHOOL.Length];
                var P2 = place(f, i % SCHOOL.Length, wrap(t - age, D));
                double rad = r.range(0.6, 1.6) * f.s;
                double ph = r.next() * TAU, x = P2.x + 1 + sin(age * (4 + 2 / rad) + ph) * (0.5 + rad * 0.7), y = P2.y - 1 - (16 + 12 * rad) * age;
                if (y < -38) return;
                double fade = Math.Min(1, Math.Min(age * 4, Math.Min((L - age) * 3, (y + 38) / 4)));
                bubble(p, x, y, rad, bubCols, fade);
            });
            caustics(p, C, t);
            p.glow(0, -8, 74, C[2], 0.2);
            p.glow(-6, -18, 40, C[3], 0.1);
        }
    }
}
