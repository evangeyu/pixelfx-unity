// The hover, floor shadow and twinkle glints follow Sprite Fusion's open-source pickup and sparkle
// (https://www.spritefusion.com/pixel-art-vfx/pickup), MIT License, Copyright (c) 2026 Hugo Duprez.
// port-of: src/fx/pickups/gem-spin.js@b273032bb36b755d44fa87359dec2a9837740dcf
using System;
using static PixelFx.Px;
using static PixelFx.Effects.PickupsLib;

namespace PixelFx.Effects
{
    public sealed class GemSpin : Effect
    {
        public const string ID = "pickups/gem-spin";

        private static readonly Meta META = new Meta
        {
            name = "Gem spin",
            desc = "A brilliant-cut ruby turning on its axis: real facets catch the light in turn, flashes roll over the crown, refracted light slides across the floor, sparkles wink round it.",
            tags = new[] { "pickup", "gem", "jewel", "treasure", "ruby", "loop" },
            size = new double[] { 64, 64 },
            origin = new double[] { 32, 56 },
            duration = 2.4,
            loop = true,
            fps = 30,
            bg = "ground",
            options = new Opts { ["palette"] = new[] { "#16040e", "#3e0a1e", "#760e2e", "#b8163c", "#ec3250", "#ff7482", "#ffc4c8", "#ffffff" }, ["seed"] = 6.0 },
        };

        public override Meta meta => META;

        private const double HOVER = 19;
        private static readonly GemSolid GEM = brilliant(r: 7.5, crown: 3.2, table: 0.5, pavilion: 9.5, girdle: 0.9);
        private readonly Layer L = new Layer(32, 32);

        private static (double y, double spin) pose(double t, double T) => (-HOVER - 1.8 * sin((t / T) * TAU), (t / T) * PI);

        public override void drawBack(Painter p, double t, Opts o)
        {
            var C = PickupsLib.fit(o.colors("palette"), 8);
            double T = META.duration;
            var (y, spin) = pose(t, T);
            double lift = (-y - HOVER + 2) / 4;
            blobShadow(p, 0, 8 - lift * 1.5, 0.75 - lift * 0.2);
            for (var k = 0; k < 3; k++)
            {
                double a = spin * 4 + (k * TAU) / 3, x = sin(a) * 9, k2 = 0.5 + 0.5 * cos(a);
                if (k2 < 0.15) continue;
                p.dot(x, 0, k2 > 0.7 ? C[6] : C[5], k2 * 1.2);
                p.dot(x + 1, 0, C[4], k2 * 0.8);
                p.dot(x - 1, 0, C[4], k2 * 0.6);
                p.glow(x + 0.5, 0, 6, C[5], 0.3 * k2);
            }
        }

        public override void draw(Painter p, double t, Opts o)
        {
            var C = PickupsLib.fit(o.colors("palette"), 8);
            double seed = o.num("seed", 6);
            double T = META.duration;
            var (y, spin) = pose(t, T);
            p.glowRing(0, y - 1, 5, 15, C[4], 0.34);
            p.glow(0, y, 26, C[3], 0.14);
            drawGem(L, p, GEM, 0, y, spin, C, tilt: 0.22);
            double f = ((spin * 4) / TAU) % 1, fk = Math.Max(0, 1 - Math.Abs(f - 0.5) / 0.08);
            if (fk > 0) glint(p, -3, y - 3, 3.4 * ease.outQuad(fk), C[6], 0.45 * fk);
            for (var i = 0; i < 8; i++)
            {
                double life = 0.4, age = (((t - (i / 8.0) * T - rand(i, seed, 3) * 0.1) % T) + T) % T;
                if (age > life) continue;
                double a = rand(i, seed, 1) * TAU + i * 2.4, d = 10 + rand(i, seed, 2) * 7, k = sin((age / life) * PI);
                glint(p, cos(a) * d, y + sin(a) * d * 0.8 - age * 6, round(2.4 * k * (0.6 + 0.4 * rand(i, 9))), i % 3 != 0 ? C[6] : WHITE, 0.4 * k);
            }
        }
    }
}
