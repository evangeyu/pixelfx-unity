// port-of: src/fx/holy/sunburst.js@2083d4e40049dd9e9b183fddb7db37b640c6bfd9
using System;
using static PixelFx.Px;
using static PixelFx.Effects.HolyLib;

namespace PixelFx.Effects
{
    public sealed class Sunburst : Effect
    {
        public const string ID = "holy/sunburst";

        private static readonly Meta META = new Meta
        {
            name = "Sunburst",
            desc = "A white-hot core in a gold corona; long and short rays turn slowly round it, breathing, with glints running out along them that wink at the tips.",
            tags = new[] { "holy", "sun", "radiant", "rays", "light", "glow", "loop" },
            size = new double[] { 128, 128 },
            origin = new double[] { 64, 64 },
            duration = 4,
            loop = true,
            fps = 30,
            bg = "dark",
            options = new Opts { ["palette"] = GOLD, ["rays"] = 8.0, ["seed"] = 3.0 },
        };

        public override Meta meta => META;

        private const double CORE = 4.5, RING = 7.5, R0 = 9;
        private static double frac(double x) => x - Math.Floor(x);

        // one tapered ray from radius R0 out to R0 + L at angle a: white at the root, cooling to gold, thinning into light
        private static void ray(Painter p, int[] C, double a, double L, double w0, double k)
        {
            double ca = cos(a), sa = sin(a), x1 = ca * (R0 + L), y1 = sa * (R0 + L), pad = w0 + 1;
            p.shade(Math.Min(0, x1) - pad, Math.Min(0, y1) - pad, Math.Max(0, x1) + pad, Math.Max(0, y1) + pad, (x, y, o) =>
            {
                double along = x * ca + y * sa - R0, u = along / L;
                if (u < 0 || u > 1) return 0;
                double across = Math.Abs(-x * sa + y * ca), w = (w0 / 2) * (1 - u * 0.85) + 0.25;
                if (across > w) return 0;
                bool spine = across < 0.5, rim = across > w - 0.6 && w > 0.9;
                o.c = spine ? (u < 0.4 ? WHITE : u < 0.75 ? C[6] : C[5]) : rim && u > 0.15 ? C[3] : u < 0.3 ? C[6] : u < 0.62 ? C[5] : C[4];
                o.a = u < 0.72 ? k : k * (1 - (u - 0.72) / 0.28) * 1.2;
                return 0;
            });
            p.glowLine(ca * R0, sa * R0, ca * (R0 + L * 0.8), sa * (R0 + L * 0.8), 5, C[5], 0.16 * k);
        }

        public override void draw(Painter p, double t, Opts o)
        {
            var C = fit(o.colors("palette"), 8);
            var N = o.num("rays") * 2;
            double T = META.duration, rot = (t / T) * ((2 * TAU) / N);
            p.glow(0, 0, 62, C[4], 0.3 + 0.06 * sin((t / T) * TAU * 2));
            // fine threads of light between the rays
            for (var i = 0; i < N; i++)
            {
                double a = rot + ((i + 0.5) * TAU) / N, L = 14 + 6 * sin(a * 3 + (t / T) * TAU);
                p.line(cos(a) * (R0 + 1), sin(a) * (R0 + 1), cos(a) * (R0 + L), sin(a) * (R0 + L), colorFn(u => u < 0.3 ? C[6] : C[5]), alphaFn(u => 0.7 - u * 0.8));
            }
            // the rays, long and short by turns, breathing as a wave runs round them
            for (var i = 0; i < N; i++)
            {
                double a = rot + (i * TAU) / N;
                var isLong = i % 2 == 0;
                double breathe = 0.86 + 0.14 * sin(a * 3 - (t / T) * TAU * 2), L = (isLong ? 36 : 21) * breathe;
                ray(p, C, a, L, isLong ? 4 : 2.6, 1);
                // a glint runs out along each long ray and winks at the tip
                if (isLong)
                {
                    double g = frac((t / T) * 2 + (a * 3) / TAU), r = R0 + g * L;
                    if (g < 0.9)
                    {
                        p.px(cos(a) * r, sin(a) * r, WHITE);
                        p.glow(cos(a) * r, sin(a) * r, 5, C[6], 0.45 * (1 - g));
                    }
                    else sparkle(p, cos(a) * (R0 + L), sin(a) * (R0 + L), 1 + 3 * sin(((g - 0.9) / 0.1) * Math.PI), WHITE, C[6], 0.5);
                }
            }
            // the corona and the core
            p.shade(-RING - 2, -RING - 2, RING + 2, RING + 2, (x, y, o) =>
            {
                var d = hypot(x, y);
                if (d > RING) return 0;
                var flick = 0.5 + 0.5 * sin(Math.Atan2(y, x) * 5 + (t / T) * TAU * 3);
                o.c = d < CORE ? WHITE : d < CORE + 1.5 ? (flick > 0.6 ? WHITE : C[6]) : flick > 0.5 ? C[5] : C[4];
                return 0;
            });
            p.glow(0, 0, 16, WHITE, 0.28);
            // twinkles round it
            cycle(t, T, 10, o.num("seed"), g => g.range(0.35, 0.7), (age, life, R, _) =>
            {
                double a = R.range(0, TAU), d = R.range(16, 44), k = sin((age / life) * Math.PI);
                sparkle(p, cos(a) * d, sin(a) * d, 1 + 2.4 * k * R.range(0.5, 1), WHITE, C[5], 0.4 * k);
            });
        }
    }
}
