// The orb's shading and its glow follow Sprite Fusion's open-source pickup orb
// (https://www.spritefusion.com/pixel-art-vfx/pickup), MIT License, Copyright (c) 2026 Hugo Duprez.
// port-of: src/fx/pickups/xp-orb.js@f7bfafc47760962b0d603d1cce0f0d69dcc751e6
using System;
using static PixelFx.Px;
using static PixelFx.Effects.PickupsLib;

namespace PixelFx.Effects
{
    public sealed class XpOrb : Effect
    {
        public const string ID = "pickups/xp-orb";

        private static readonly Meta META = new Meta
        {
            name = "XP orb",
            desc = "A small glowing orb races a figure-eight, a comet tail tapering behind it along its path, flecks shed from the tail winking out, its light following it over the floor.",
            tags = new[] { "pickup", "xp", "orb", "experience", "energy", "loop" },
            size = new double[] { 72, 56 },
            origin = new double[] { 36, 48 },
            duration = 1.8,
            loop = true,
            fps = 30,
            bg = "ground",
            options = new Opts { ["palette"] = new[] { "#0c1806", "#1e3a0a", "#36620e", "#5c9614", "#8cd024", "#c4f060", "#effcc0", "#ffffff" }, ["seed"] = 2.0 },
        };

        public override Meta meta => META;

        private const double A = 16, B = 9, HOVER = 20, TAIL = 0.48;
        private static readonly int INK = hex("#0a1406");

        private static (double x, double y) at(double t)
        {
            double a = (t / META.duration) * TAU;
            return (A * sin(a), -HOVER + B * sin(a) * cos(a) - 1.2 * cos(a * 2));
        }

        public override void drawBack(Painter p, double t, Opts o)
        {
            var C = PickupsLib.fit(o.colors("palette"), 8);
            double seed = o.num("seed", 2);
            var (x, _) = at(t);
            blobShadow(p, x, 3.5, 0.55);
            pool(p, x, 0.5, 14, 3, C[5], 0.3);
            cycle(t, META.duration, 16, seed, (g) => g.range(0.35, 0.7), (age, life, r, _) =>
            {
                var (fx, fy) = at(t - age);
                double k = 1 - age / life, tw = sin(age * r.range(20, 30) + r.range(0, TAU));
                double x2 = fx + r.range(-2, 2) + age * r.range(-6, 6), y2 = fy + r.range(-2, 2) + age * r.range(4, 10);
                if (tw * k > -0.2) p.px(x2, y2, tw > 0.6 && k > 0.5 ? WHITE : k > 0.5 ? C[6] : C[5]);
                p.glow(x2 + 0.5, y2 + 0.5, 3, C[5], 0.3 * k);
            });
        }

        public override void draw(Painter p, double t, Opts o)
        {
            var C = PickupsLib.fit(o.colors("palette"), 8);
            var (x, y) = at(t);
            double beat = 0.5 + 0.5 * sin((t / META.duration) * TAU * 3);
            const int n = 60;
            for (var i = n; i >= 1; i--)
            {
                double u = (double)i / n;
                var (tx, ty) = at(t - u * TAIL);
                double r = 3.1 * pow(1 - u, 1.1);
                int c = u < 0.25 ? C[5] : u < 0.55 ? C[4] : C[3];
                if (r > 0.6) p.circle(tx, ty, r, c, u < 0.7 ? 1 : (1 - u) * 3.3);
                else p.dot(tx, ty, c, (1 - u) * 3);
                if (i % 6 == 0) p.glow(tx, ty, 7 * (1 - u) + 2, C[5], 0.24 * (1 - u));
            }
            for (var i = (int)Math.Floor(n * 0.6); i >= 1; i--)
            {
                double u = (double)i / n;
                var (tx, ty) = at(t - u * TAIL);
                p.dot(tx, ty, u < 0.2 ? WHITE : C[6], (0.6 - u) * 4);
            }
            int X = roundi(x), Y = roundi(y);
            p.circle(X, Y, 4.4, INK);
            p.circle(X, Y, 3.6, colorFn((double d, double a) => d > 0.72 ? (cos(a + 2.4) > 0.3 ? C[5] : C[3]) : d > 0.4 ? (cos(a + 2.4) > -0.2 ? C[6] : C[5]) : WHITE));
            p.px(X - 2, Y - 2, WHITE);
            p.px(X - 1, Y - 2, C[7]);
            p.glow(x, y, 16 + 3 * beat, C[5], 0.36 + 0.14 * beat);
            double g = ((t / META.duration) * 3) % 1;
            if (g < 0.12) glint(p, X - 2, Y - 2, 2.4 * sin((g / 0.12) * PI), WHITE, 0.4);
        }
    }
}
