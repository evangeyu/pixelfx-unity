// The hover, floor shadow and glints follow Sprite Fusion's open-source pickup
// (https://www.spritefusion.com/pixel-art-vfx/pickup), MIT License, Copyright (c) 2026 Hugo Duprez.
// port-of: src/fx/pickups/heart-pickup.js@ef219856394e131ae12eb51dd7dd7a77660f7133
using System;
using System.Collections.Generic;
using static PixelFx.Px;
using static PixelFx.Effects.PickupsLib;

namespace PixelFx.Effects
{
    public sealed class HeartPickup : Effect
    {
        public const string ID = "pickups/heart-pickup";

        private static readonly Meta META = new Meta
        {
            name = "Heart pickup",
            desc = "A plump glossy heart hovering over its shadow beats lub-dub: a big squash and stretch, a smaller echo, light and a thin ring pulsing out, tiny hearts drifting off.",
            tags = new[] { "pickup", "heart", "health", "life", "loop" },
            size = new double[] { 56, 60 },
            origin = new double[] { 28, 52 },
            duration = 1.2,
            loop = true,
            fps = 30,
            bg = "ground",
            options = new Opts { ["palette"] = new[] { "#1a0408", "#4a0a14", "#8a1222", "#d02436", "#ff4a56", "#ff8a8e", "#ffd0cc", "#ffffff" }, ["seed"] = 4.0 },
        };

        public override Meta meta => META;

        private const double HOVER = 18, W = 7.2, LUB = 0.04, DUB = 0.24;
        private static readonly int INK = hex("#12060c");
        private static readonly string[] MINI = { ".a.a.", "abbba", ".aba.", "..a.." };
        private readonly Layer L = new Layer(40, 40);

        private static double beat(double ph, double at, double s)
        {
            double u = ph - at;
            if (u < 0 || u > 0.3) return 0;
            return s * Math.Exp(-u * 16) * cos(u * 34);
        }

        private static double pulse(double ph) => beat(ph, LUB, 1) + beat(ph, DUB, 0.55) + beat(ph + 1, LUB, 1);

        public override void drawBack(Painter p, double t, Opts o)
        {
            var C = PickupsLib.fit(o.colors("palette"), 8);
            double seed = o.num("seed", 4), ph = t / META.duration, y = -HOVER - 1.2 * sin(ph * TAU);
            blobShadow(p, 0, 8 + 1.5 * pulse(ph), 0.8);
            cycle(t, META.duration, 4, seed, 0.95, (age, life, r, i) =>
            {
                int side = i % 2 != 0 ? 1 : -1;
                double k = age / life;
                double x = side * (r.range(2, 5) + age * r.range(9, 15)) + sin(age * 7 + r.range(0, TAU)) * 1.5, yy = y - 5 - age * r.range(14, 19);
                double a = Math.Min(1, age / 0.12) * (1 - k * k);
                var pal = new Dictionary<char, int> { ['a'] = k < 0.5 ? C[5] : C[4], ['b'] = k < 0.3 ? WHITE : C[6] };
                p.sprite(MINI, pal, round(x - 2.5), round(yy - 2), new SpriteOpts { a = a * 1.3 });
                p.glow(x, yy, 5, C[4], 0.3 * a);
            });
        }

        public override void draw(Painter p, double t, Opts o)
        {
            var C = PickupsLib.fit(o.colors("palette"), 8);
            double ph = t / META.duration, y = -HOVER - 1.2 * sin(ph * TAU), b = pulse(ph);
            double sx = 1 + 0.16 * b, sy = 1 - 0.13 * b;
            int cy = roundi(y);
            p.glow(0, cy, 22 + 6 * Math.Max(0, b), C[4], 0.26 + 0.3 * Math.Max(0, b));
            L.begin(-20, cy - 20);
            pillow(L, -12, cy - 11, 12, cy + 11,
                (x, yy) => heartSdf(x, yy, 0, cy, W * sx, W * sy),
                (lt, e, _, _) =>
                {
                    if (lt > 0.92 && e > 1.2) return WHITE;
                    return lt > 0.8 ? C[6] : lt > 0.6 ? C[5] : lt > 0.38 ? C[4] : lt > 0.12 ? C[3] : C[2];
                }, bevel: 3.6);
            L.outline(INK).draw(p);
            double u = (((ph - LUB) % 1) + 1) % 1;
            if (u < 0.28)
            {
                double k = u / 0.28, om = 1 - k, r = 9 + 8 * (1 - om * om * om);
                p.ring(0, cy, r, 1, k < 0.2 ? C[6] : C[5], 0.85 * (1 - k));
                p.glowRing(0, cy, r, 4, C[4], 0.25 * (1 - k));
            }
            double g = (((ph - LUB - 0.08) % 0.5) + 0.5) % 0.5;
            if (g < 0.12) glint(p, -3.5, cy - 4, 2.6 * sin((g / 0.12) * PI), WHITE, 0.45);
        }
    }
}
