// The tongue, lick, flame-puff, smoke and ember recipe is adapted from Sprite Fusion's open-source fire
// (https://www.spritefusion.com/pixel-art-vfx/fire), MIT License, Copyright (c) 2026 Hugo Duprez.
// port-of: src/fx/fire/torch.js@e4fc006bf9ce6b4c54f06869fdac765498f5a1d0
using System;
using System.Collections.Generic;
using static PixelFx.Px;
using static PixelFx.Effects.FireLib;

namespace PixelFx.Effects
{
    public sealed class Torch : Effect
    {
        public const string ID = "fire/torch";

        private static readonly Meta META = new Meta
        {
            name = "Torch",
            desc = "A wall torch on an iron bracket: a licking flame leaping off a pitch-soaked wrap, licks and puffs torn off its tips, smoke, embers, a flickering light on the wall.",
            tags = new[] { "fire", "torch", "prop", "light", "wall", "dungeon", "loop" },
            size = new double[] { 72, 120 },
            origin = new double[] { 36, 94 },
            duration = 2,
            loop = true,
            fps = 30,
            bg = "dark",
            options = new Opts
            {
                ["palette"] = new[] { "#4a1712", "#8a1f17", "#c9281f", "#f2561d", "#ff8a2a", "#ffc23d", "#ffe26b", "#fff3a6", "#ffffff" },
                ["wood"] = new[] { "#0e080a", "#24130f", "#3b2216", "#5a3520", "#8a5a34", "#b9884f" },
                ["iron"] = new[] { "#0d0b12", "#1e1b26", "#363242", "#5b5566", "#8a8396" },
                ["seed"] = 4.0,
            },
        };

        public override Meta meta => META;

        private static readonly double D = META.duration;
        private static readonly LoopNoise NL = noiseFor(D);
        private const double BASE = -16;
        // the flame: [x, y from the wrap's top, height share, half-width, back row?]
        private static readonly double[][] TONGUES =
        {
            new[] { -1.9, -1, 0.74, 2.0, 1 },
            new[] { 2.1, -1, 0.7, 2.0, 1 },
            new[] { -3.4, 0.5, 0.42, 1.6, 0 },
            new[] { 3.6, 0.5, 0.46, 1.6, 0 },
            new[] { 0, 0, 1, 2.9, 0 },
        };

        // the bracket: a bevelled iron plate on the wall with two rivets, and a ring round the handle
        private static void plate(Painter p, int[] I, int[] H, double fl)
        {
            p.shade(-5.5, -5.5, 5.5, 11.5, (x, y, out_) =>
            {
                if (x < -5 || x > 5 || y < -5 || y > 11) return I[0];
                var rv = Math.Abs(x) < 0.6 && (Math.Abs(y + 3.5) < 0.6 || Math.Abs(y - 9.5) < 0.6);
                if (rv) return mix(I[4], H[3], 0.35 * fl);
                if (y < -4 || x < -4) return mix(I[3], H[4], 0.3 * fl);
                if (y > 10 || x > 4) return I[1];
                return y < 2 ? I[2] : I[1];
            });
        }

        private static void handle(Painter p, int[] W)
        {
            p.shade(-3, -12, 3, 15, (x, y, out_) =>
            {
                var half = 1.3 + clamp((14 - y) / 26) * 0.9;
                if (Math.Abs(x) > half + 0.5 || y > 14.5) return 0;
                if (Math.Abs(x) > half - 0.5 || y > 13.5) return W[0];
                var g = rand(Math.Floor(y / 3), round(x), 9);
                return x < -0.3 ? (g < 0.3 ? W[2] : W[4]) : g < 0.4 ? W[1] : W[2];
            });
        }

        private static void ringOf(Painter p, int[] I, int[] H, double fl)
        {
            p.rect(-3, -2, 7, 4, I[0]);
            p.rect(-2, -1, 5, 1, mix(I[4], H[3], 0.3 * fl));
            p.rect(-2, 0, 5, 1, I[2]);
        }

        // the head: rags bound with cord and soaked in pitch, flaring into a cup at the top, charred where it burns with
        // embers breathing in the folds (JS: wrap)
        private static void wrapHead(Painter p, int[] W, int[] I, int[] H, double t)
        {
            p.shade(-6, BASE - 2, 6, -9, (x, y, out_) =>
            {
                double v = (y - (BASE - 1.5)) / 7.5, half = 4.6 - v * 1.9;
                if (Math.Abs(x) > half + 0.5 || y < BASE - 1.5 || y > -9.5) return 0;
                if (Math.Abs(x) > half - 0.5 || y > -10.5) return W[0];
                var cord = Math.Floor(y - x * 0.6 + 40) % 3 == 0;
                var h = rand(Math.Floor(x), Math.Floor(y), 31);
                if (v < 0.45)
                {
                    if (h < 0.42)
                    {
                        var g = 0.5 + 0.5 * sin((t / D) * Math.PI * 4 + h * 40);
                        out_.k = 0.3 * g;
                        return g > 0.66 ? H[2] : g > 0.33 ? H[4] : H[5];
                    }
                    return h < 0.75 ? W[0] : W[1];
                }
                if (cord) return I[2];
                return x < -1 ? W[3] : x < 1.5 ? W[2] : W[1];
            });
        }

        public override void draw(Painter p, double t, Opts o)
        {
            var F = fit(o.colors("palette"), 9);
            var H = hotFirst(F);
            int[] W = fit(o.colors("wood"), 6), I = fit(o.colors("iron"), 5);
            var S = o.num("seed");
            var fl0 = 0.74 + 0.16 * NL(t, 7.3, S + 1) + 0.1 * NL(t, 19, S + 2);
            plate(p, I, H, fl0);
            handle(p, W);
            ringOf(p, I, H, fl0);
            burn(p, t, TONGUES, new BurnOpts
            {
                H = H, D = D, NL = NL, S = S, x = 0, y = BASE, height = 20, lean = 0.12, spread = 4,
                puffs = 10, licks = 5, smoke = 7, smokeSize = 2.3, smokeLife = new[] { 1.3, 2.1 }, embers = 7, glowR = 48, glow = 1.25, wind = 2,
                mid = _ => wrapHead(p, W, I, H, t),
            });
        }
    }
}
