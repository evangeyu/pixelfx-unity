// The hover, floor shadow and glints follow Sprite Fusion's open-source pickup
// (https://www.spritefusion.com/pixel-art-vfx/pickup), MIT License, Copyright (c) 2026 Hugo Duprez.
// port-of: src/fx/pickups/coin-spin.js@81cb46352223a77eb73e1de2f92694bacb1e8021
using System;
using static PixelFx.Px;
using static PixelFx.Effects.PickupsLib;

namespace PixelFx.Effects
{
    public sealed class CoinSpin : Effect
    {
        public const string ID = "pickups/coin-spin";

        private static readonly Meta META = new Meta
        {
            name = "Coin spin",
            desc = "A thick gold coin turning on its edge: an embossed star face, a reeded rim showing as it goes edge-on, a flash sweeping the face, bobbing over its shadow.",
            tags = new[] { "pickup", "coin", "gold", "money", "loop" },
            size = new double[] { 56, 56 },
            origin = new double[] { 28, 48 },
            duration = 1.6,
            loop = true,
            fps = 30,
            bg = "ground",
            options = new Opts { ["palette"] = new[] { "#1e1206", "#4a2c08", "#86520c", "#c48412", "#f0b424", "#ffe066", "#fff6c4", "#ffffff" }, ["seed"] = 3.0 },
        };

        public override Meta meta => META;

        private const double R = 7, TH = 3, HOVER = 17;
        private readonly Layer L = new Layer(32, 32);

        public override void drawBack(Painter p, double t, Opts o)
        {
            double T = META.duration, ph = t / T, th = ph * TAU, y = -HOVER - 2 * sin(ph * TAU);
            blobShadow(p, 0, 2.5 + 4.5 * Math.Abs(cos(th)) + 1.5 * Math.Abs(sin(th)), 0.85 - (-y - HOVER + 2) * 0.06);
        }

        public override void draw(Painter p, double t, Opts o)
        {
            var C = PickupsLib.fit(o.colors("palette"), 8);
            double seed = o.num("seed", 3);
            double T = META.duration, ph = t / T, th = ph * TAU, y = -HOVER - 2 * sin(ph * TAU);
            double facing = Math.Abs(cos(th));
            p.glow(0, y, 20, C[4], 0.3 + 0.12 * facing);
            double flash = coin3d(L, p, 0, y, R, TH, th, C);
            p.glow(-1, y - 1, 12, C[6], 0.35 * flash);
            if (flash > 0.3) glint(p, -4, y - 4, 1 + 3.2 * flash, C[6], 0.5 * flash);
            for (var i = 0; i < 5; i++)
            {
                double life = 0.35, age = (((t - (i / 5.0) * T - rand(i, seed, 3) * 0.08) % T) + T) % T;
                if (age > life) continue;
                double a = rand(i, seed, 1) * TAU + i * 2.1, d = 10 + rand(i, seed, 2) * 5, k = sin((age / life) * PI);
                glint(p, cos(a) * d, y + sin(a) * d * 0.85 - age * 8, round(2 * k), i % 2 != 0 ? C[6] : WHITE, 0.35 * k);
            }
        }
    }
}
