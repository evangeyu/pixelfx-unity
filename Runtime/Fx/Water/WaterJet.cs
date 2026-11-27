// The stream's build (a white core banded out to darker edges, surges running along it, light down its length, a
// flare where it leaves the source) follows Sprite Fusion's open-source energy beam
// (https://www.spritefusion.com/pixel-art-vfx/energy), MIT License, Copyright (c) 2026 Hugo Duprez.
// port-of: src/fx/water/water-jet.js@8bb38c280df5adefa7909eb8570d03407af4b1b2
using System;
using static PixelFx.Px;
using static PixelFx.Effects.WaterLib;

namespace PixelFx.Effects
{
    public sealed class WaterJet : Effect
    {
        public const string ID = "water/water-jet";

        private static readonly Meta META = new Meta
        {
            name = "Water jet",
            desc = "A pressurised stream blasts right: a tight glassy rod with surges running down it that swells, roughens, bends under its weight and breaks into chunks, spray and mist.",
            tags = new[] { "water", "jet", "stream", "hose", "spray", "directional", "loop" },
            size = new double[] { 188, 80 },
            origin = new double[] { 14, 32 },
            duration = 1,
            loop = true,
            fps = 30,
            bg = "dark",
            options = new Opts { ["palette"] = WATER, ["length"] = 118.0, ["seed"] = 3.0 },
        };

        public override Meta meta => META;

        private const double G = 520, SPEED = 260;

        // the stream's centre line drops as it goes, and how thick it is there
        private static double drop(double x, double L) => pow(x / L, 2) * 9;
        private static double thick(double x, double L) => 2.6 + 5.4 * pow(x / L, 1.1);

        public override void draw(Painter p, double t, Opts o)
        {
            var C = fit(o.colors("palette"), 8);
            double D = META.duration, ph = t / D, L = o.num("length"), S = o.num("seed"), T = ph * TAU;
            var LVL = new[] { WHITE, C[6], C[5], C[4] };
            // the stream, column by column: white down its core, banded out to blue edges, shadowed underneath; streaks race
            // along it and surges bulge through; past halfway it roughens, and its far end tears into chunks with gaps
            for (var X = 0; X <= L + 3; X++)
            {
                double x = X + 0.5, u = x / L;
                if (u > 1) break;
                double yc = drop(x, L), rough = smooth(0.25, 1, u), sd = ((((x - ph * SPEED * 2) % 130) + 130) % 130) - 65;
                var w0 = thick(x, L) + exp(-(sd * sd) / 90) * 1.4 * (1 - u * 0.5);
                double up = w0 + tileNoise(x * 0.18 - ph * 30, 9, 30, 0, S + 1) * 2.2 * rough, dn = w0 + tileNoise(x * 0.18 - ph * 30, 3, 30, 0, S + 1) * 2.2 * rough;
                for (var Y = Math.Floor(yc - up); Y <= Math.Ceiling(yc + dn); Y++)
                {
                    double y = Y + 0.5, q = (y - yc) / Math.Max(0.8, y < yc ? up : dn), aq = Math.Abs(q);
                    if (aq > 1) continue;
                    if (u > 0.55 && tileNoise(x * 0.12 - ph * 25, (y - yc) * 0.25, 25, 0, S + 2) < -0.9 + 1.6 * smooth(0.55, 1, u)) continue;
                    var streak = tileNoise(x * 0.06 - ph * 40, Math.Floor(y - yc + 20) * 1.7, 40, 0, S);
                    var lvl = aq < 0.2 ? 0 : aq < 0.48 ? 1 : aq < 0.78 ? 2 : 3;
                    if (streak > 0.35) lvl = Math.Max(0, lvl - 1);
                    if (q > 0.4) lvl = Math.Min(3, lvl + 1);
                    p.px(X, Y, LVL[lvl]);
                    if (lvl == 0) p.light(x, y, C[5], 0.12);
                }
            }
            // the nozzle flare: a white burst where it leaves, ringed with light
            var fl = 0.85 + 0.15 * sin(T * 6);
            p.circle(0, 0, 4.4 * fl, C[5]);
            p.circle(0, 0, 3.4 * fl, C[6]);
            p.circle(0, 0, 2.2 * fl, WHITE);
            for (double a = 0; a < TAU; a += 0.35) p.dot(cos(a + T * 2) * 5.2 * fl, sin(a + T * 2) * 5.2 * fl, C[5], 0.6);
            p.glow(0, 0, 24, C[5], 0.6 * fl);
            p.glow(0, 0, 8, WHITE, 0.4 * fl);
            // where it pinches apart: beads strung out along the end of the stream, racing on
            for (var k = 0; k < 6; k++)
            {
                double x = L * 0.82 + ((k * 13 + ph * SPEED) % 78), y = drop(Math.Min(x, L), L) + (x > L ? pow((x - L) / 60, 2) * 10 : 0) + sin(k * 2.1) * 1.5;
                if (x < L + 34) bead(p, x, y, SPEED, 40, k % 3 == 0 ? 3 : 2, C);
            }
            // spray: a widening cone of drops shed from the stream and torn off its end, arcing down
            cycle(t, D, 70, S + 3, g => g.range(0.2, 0.42), (age, life, r, _) =>
            {
                double f = Math.Sqrt(r.next()), x0 = L * (0.3 + 0.7 * f), y0 = drop(x0, L) + r.range(-1, 1) * thick(x0, L);
                double vx = r.range(150, 270) * (0.55 + 0.45 * f), vy = r.range(-1, 1) * 110 * f + r.range(-10, 20);
                double x = x0 + vx * age, y = y0 + vy * age + 0.5 * G * age * age, k = age / life;
                if (x > L + 50 || y > 40 || y < -28 || (k > 0.75 && r.next() < (k - 0.75) * 4)) return;
                if (r.next() < 0.45) p.px(x, y, k < 0.5 ? WHITE : C[6]);
                else bead(p, x, y, vx, vy + G * age, r.next() < 0.2 ? 2 : 1, C);
            });
            // mist blooming off the end
            cycle(t, D, 12, S + 4, g => g.range(0.7, 1), (age, life, r, _) =>
            {
                double k = age / life, x = L * r.range(0.7, 1) + age * r.range(20, 45), y = drop(Math.Min(x, L), L) + r.range(-5, 5) + age * r.range(4, 14);
                double rad = r.range(3, 5) + k * r.range(5, 9), a = r.range(0.1, 0.18) * Math.Min(1, k / 0.15) * pow(1 - k, 1.5);
                p.disc(x, y, rad, C[6], alphaFn(d => a * (1 - d * d)));
            });
            // light: down the core, brightest near the nozzle
            for (double x = 0; x < L; x += 10) p.glow(x, drop(x, L), 14 + x * 0.1, C[4], 0.26 * (1 - (x / L) * 0.5));
            p.glow(L * 0.9, drop(L * 0.9, L), 26, C[5], 0.22);
        }
    }
}
