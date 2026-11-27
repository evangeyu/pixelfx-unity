// The swirl's texture (streaks laid along a differentially wound flow, light on the brightest pixels) is adapted
// from Sprite Fusion's open-source black hole (https://www.spritefusion.com/pixel-art-vfx/black-hole), MIT License, Copyright (c) 2026 Hugo Duprez.
// port-of: src/fx/water/whirlpool.js@e1772bb1a31c07713612d34e9a64914486888cfc
using System;
using static PixelFx.Px;
using static PixelFx.Effects.WaterLib;

namespace PixelFx.Effects
{
    public sealed class Whirlpool : Effect
    {
        public const string ID = "water/whirlpool";

        private static readonly Meta META = new Meta
        {
            name = "Whirlpool",
            desc = "Seen from above, dark water winds into a vortex: foam arms spiral in, darkening as they're drawn down into a deep eye with a lit far rim, flecks of foam circling in after them.",
            tags = new[] { "water", "whirlpool", "vortex", "maelstrom", "swirl", "top-down", "loop" },
            size = new double[] { 128, 84 },
            origin = new double[] { 64, 42 },
            duration = 3,
            loop = true,
            fps = 30,
            bg = "dark",
            options = new Opts { ["palette"] = WATER, ["seed"] = 5.0 },
        };

        public override Meta meta => META;

        private const double R = 60, SY = 0.6, K = 2.4, EYE = 0.16;
        private static readonly double[][] CROSS = { new double[] { 1, 0 }, new double[] { -1, 0 }, new double[] { 0, 1 }, new double[] { 0, -1 } };

        // the flow at radius rho (0 eye, 1 rim), angle th: thin streaks of foam laid along a log spiral that turns once a
        // loop (a turning log spiral reads as water drawn inward), dashed and brightest where two sets of streaks cross
        private static double foam(double rho, double th, double ph)
        {
            double s = log(Math.Max(rho, 0.02)), a = th + K * s + ph * TAU, b = th + K * 1.35 * s + ph * TAU * 2;
            var one = pow(0.5 + 0.5 * cos(7 * a + 0.9 * sin(3 * a + s * 4)), 26);
            var two = pow(0.5 + 0.5 * cos(11 * b + 1.3), 34) * 0.7;
            // finer streaks crowd in near the eye, where the water runs fastest
            var three = pow(0.5 + 0.5 * cos(17 * (th + K * 0.8 * s + ph * TAU * 3)), 30) * 0.8 * Math.Max(0, 1 - (rho - EYE) * 2.2);
            var dash = 0.55 + 0.45 * sin(s * 22 - ph * TAU * 4 + a * 2);
            return (one + two + three) * dash;
        }

        public override void draw(Painter p, double t, Opts o)
        {
            var C = fit(o.colors("palette"), 8);
            double D = META.duration, ph = t / D, ry = R * SY, seed = o.num("seed");
            p.shade(-R, -ry, R, ry, (x, y, out_) =>
            {
                double dx = x / R, dy = y / ry, rho = hypot(dx, dy);
                if (rho > 1) return 0;
                var th = Math.Atan2(dy, dx);
                // the eye: a hole down into the dark, its far wall lit, a ring of foam racing round its lip
                if (rho < EYE)
                {
                    var far = -dy / rho;
                    // the far wall of the funnel, lit, falling off into the dark below the lip on the near side
                    var wall = (rho / EYE - 0.35) / 0.65;
                    if (far > 0) out_.c = wall > 0.8 ? (far > 0.6 ? C[5] : C[4]) : wall > 0.45 ? C[3] : wall > 0.15 ? C[2] : C[0];
                    else out_.c = wall > 0.85 && far > -0.5 ? C[2] : C[0];
                    return 0;
                }
                double k = (rho - EYE) / (1 - EYE), fade = 1 - smooth(0.62, 1, k);
                // dark see-through water, darker toward the eye, a faint sheen mid-way
                p.blend(x, y, k < 0.25 ? C[0] : C[1], (0.75 - 0.25 * k) * (1 - smooth(0.8, 1, k)));
                if (k > 0.3 && k < 0.8) p.blend(x, y, C[2], 0.18 * sin(Math.PI * (k - 0.3) / 0.5));
                // the foam ring round the eye
                if (k < 0.035)
                {
                    var g = 0.5 + 0.5 * cos(th * 9 - ph * TAU * 6);
                    out_.c = g > 0.7 ? WHITE : g > 0.3 ? C[6] : C[4];
                    return 0;
                }
                var I = foam(rho, th, ph) * fade * Math.Min(1, (k - 0.08) * 4) * (0.45 + 0.55 * sin(Math.PI * Math.Min(1, k * 1.25)));
                if (I > 0.12)
                {
                    out_.c = I > 0.75 ? WHITE : I > 0.45 ? C[6] : I > 0.25 ? C[5] : C[4];
                    if (I > 0.25)
                    {
                        out_.l = C[5];
                        out_.k = 0.08 + 0.14 * Math.Min(1, I);
                    }
                }
                return 0;
            });
            // flecks of foam drawn round and in along the arms, each a short streak along its path
            cycle(t, D, 30, seed, g => g.range(1.2, 2.2), (age, life, r, _) =>
            {
                double u = age / life, rho = 0.8 - 0.62 * u * u, a0 = r.range(0, TAU), th = a0 - K * log(rho);
                double ang = th - age * (1.5 + 2.2 / rho), x = cos(ang) * rho * R, y = sin(ang) * rho * ry;
                double ang2 = ang + 0.12 / rho, x2 = cos(ang2) * rho * R, y2 = sin(ang2) * rho * ry;
                if (u > 0.85 && r.next() < (u - 0.85) * 6) return;
                p.line(x2, y2, x, y, u < 0.2 ? C[5] : u < 0.6 ? WHITE : C[6]);
            });
            // glints winking on the foam
            cycle(t, D, 8, seed + 3, g => g.range(0.25, 0.45), (age, life, r, _) =>
            {
                double rho = r.range(0.35, 0.8), th = r.range(0, TAU) - age * 2.5, k = sin((Math.PI * age) / life);
                double x = cos(th) * rho * R, y = sin(th) * rho * ry;
                if (foam(rho, th, ph) < 0.35) return;
                p.px(x, y, WHITE);
                if (k > 0.55)
                    foreach (var dd in CROSS) p.px(x + dd[0], y + dd[1], C[6]);
                p.glow(x, y, 5, C[5], 0.4 * k);
            });
            // light: a cool sheen on the swirl, a glow off the eye's lit rim
            p.glow(0, 0, R * 0.9, C[4], 0.2);
            p.glow(0, 0, R * EYE * 1.6 + 6, C[5], 0.28);
            p.glow(0, -ry * EYE * 0.8, 14, C[5], 0.32);
        }
    }
}
