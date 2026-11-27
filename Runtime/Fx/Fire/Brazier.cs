// The tongue, lick, flame-puff, smoke, ember and spark recipe is adapted from Sprite Fusion's open-source fire
// (https://www.spritefusion.com/pixel-art-vfx/fire), MIT License, Copyright (c) 2026 Hugo Duprez.
// port-of: src/fx/fire/brazier.js@0f9ab2b138afd733a34503395505b37f34ea68a7
using System;
using System.Collections.Generic;
using static PixelFx.Px;
using static PixelFx.Effects.FireLib;

namespace PixelFx.Effects
{
    public sealed class Brazier : Effect
    {
        public const string ID = "fire/brazier";

        private static readonly Meta META = new Meta
        {
            name = "Brazier",
            desc = "An iron bowl on a tripod heaped with glowing coals and a big roaring fire, sparks and embers streaming up off it, light on the iron and the floor.",
            tags = new[] { "fire", "brazier", "prop", "light", "sparks", "ambient", "loop" },
            size = new double[] { 112, 148 },
            origin = new double[] { 56, 136 },
            duration = 3,
            loop = true,
            fps = 30,
            bg = "ground",
            options = new Opts
            {
                ["palette"] = new[] { "#4a1712", "#8a1f17", "#c9281f", "#f2561d", "#ff8a2a", "#ffc23d", "#ffe26b", "#fff3a6", "#ffffff" },
                ["iron"] = new[] { "#0b0910", "#1c1924", "#302c3a", "#4c4658", "#78708a" },
                ["seed"] = 8.0,
            },
        };

        public override Meta meta => META;

        private static readonly double D = META.duration;
        private static readonly LoopNoise NL = noiseFor(D);
        private const double RIM = -25, RX = 15, RY = 3;
        // the fire: [x, y from the rim, height share, half-width, back row?]
        private static readonly double[][] TONGUES =
        {
            new[] { -7, -1.5, 0.5, 2.0, 1 },
            new[] { 7.2, -1.5, 0.55, 2.0, 1 },
            new[] { -3, -2.5, 0.84, 2.2, 1 },
            new[] { 3.3, -2.5, 0.86, 2.2, 1 },
            new[] { -11.5, 0.5, 0.2, 1.5, 0 },
            new[] { 11.5, 0.5, 0.22, 1.5, 0 },
            new[] { -8.3, 0, 0.34, 2.0, 0 },
            new[] { 8.5, 0, 0.38, 2.0, 0 },
            new[] { -4.7, -0.5, 0.6, 2.8, 0 },
            new[] { 4.9, -0.5, 0.64, 2.8, 0 },
            new[] { 0, -1, 1, 3.6, 0 },
        };

        // the tripod: two legs splayed out and one coming at us, curled feet, a ring holding them together
        private static void stand(Painter p, int[] I, int[] H, double fl)
        {
            void leg(double x0, double y0, double x1, double y1)
            {
                p.line(x0, y0, x1, y1, I[0]);
                p.line(x0 + 1, y0, x1 + 1, y1, I[2]);
                p.line(x0 + 2, y0, x1 + 2, y1, I[0]);
            }
            // the ring: its far half behind the front leg
            p.ellipse(0, -9, 9, 1.8, colorFn(d => d > 0.6 ? I[2] : 0));
            leg(-6, -17, -12, -1);
            leg(4, -17, 10, -1);
            p.rect(-14, -1, 5, 1, I[2]);
            p.rect(-15, 0, 6, 1, I[0]);
            p.px(-15, -1, I[3]);
            p.rect(9, -1, 5, 1, I[2]);
            p.rect(9, 0, 6, 1, I[0]);
            p.px(13, -1, I[3]);
            p.rect(-1, -16, 3, 15, I[0]);
            p.rect(0, -16, 1, 15, mix(I[3], H[4], 0.15 * fl));
            p.rect(-2, -1, 5, 1, I[2]);
            p.rect(-2, 0, 5, 1, I[0]);
            p.ellipse(0, -9, 9, 1.8, colorFn((d, a) => sin(a) > 0 && d > 0.55 ? (d > 0.85 ? I[0] : I[3]) : 0));
        }

        // the bowl, front half: a band of rivets under a rim lit by the fire, rounding down to a dark belly
        private static void bowl(Painter p, int[] I, int[] H, double fl)
        {
            p.shade(-RX - 1, RIM - 1, RX + 1, RIM + 9, (x, y, out_) =>
            {
                double v = (y - RIM) / 9, hw = RX * Math.Sqrt(Math.Max(0, 1 - v * v * 0.9)) - (v > 0.5 ? (v - 0.5) * 6 : 0);
                if (Math.Abs(x) > hw + 0.5 || y < RIM) return 0;
                if (Math.Abs(x) > hw - 0.5 || v > 0.92) return I[0];
                if (y < RIM + 1) return mix(I[3], H[4], 0.5 * fl);
                if (y < RIM + 2) return I[2];
                if (y < RIM + 3) return round(x) % 4 == 0 ? mix(I[4], H[4], 0.25 * fl) : I[0];
                return x < -RX * 0.45 ? I[2] : x < RX * 0.25 ? I[1] : I[0];
            });
        }

        // coals heaped in the bowl, showing over the rim, breathing in the heat
        private static void coals(Painter p, int[] I, int[] H, double t, double S)
        {
            p.shade(-RX, RIM - 6, RX, RIM + 1, (x, y, out_) =>
            {
                // a mound: highest in the middle, standing proud of the rim
                var top = RIM - 1 - 4 * Math.Max(0, 1 - pow(x / (RX - 1), 2));
                if (y < top || y > RIM + 0.5 || Math.Abs(x) > RX - 0.5) return 0;
                var lump = rand(Math.Floor((x + Math.Floor(y) * 1.5) / 3), Math.Floor(y / 2), S + 20);
                var edge = y < top + 1;
                // the gaps between lumps stay dark; the lumps breathe, hottest deep in the heap
                if (rand(Math.Floor(x), Math.Floor(y), S + 21) < 0.16 || (edge && lump < 0.3)) return I[0];
                var g = (0.5 + 0.5 * sin((t / D) * Math.PI * 4 + lump * 40)) * (edge ? 0.7 : 1);
                out_.k = 0.3 * g;
                return g > 0.72 ? H[2] : g > 0.5 ? H[3] : g > 0.3 ? H[4] : g > 0.15 ? H[5] : H[6];
            });
        }

        private sealed class Spark : Looped
        {
            public double x, y, vx, vy, a, w, m;
            public bool big;
        }

        public override void draw(Painter p, double t, Opts o)
        {
            var F = fit(o.colors("palette"), 9);
            var H = hotFirst(F);
            var I = fit(o.colors("iron"), 5);
            var S = o.num("seed");
            var fl = 0.74 + 0.16 * NL(t, 7.3, S + 1) + 0.1 * NL(t, 19, S + 2);
            var GLOW = mix(mix(H[3], H[4], 0.5), WHITE, 0.25);
            int[] SPARKS = { H[1], H[2], H[4], H[5] }, EMB = { H[1], H[2], H[4], H[6] };
            floorLight(p, 0, 0.5, 40, 7, GLOW, 0.32 * fl);
            stand(p, I, H, fl);
            // the back of the rim, behind the fire
            p.ellipse(0, RIM, RX, RY, colorFn((d, a) => sin(a) < 0 && d > 0.7 ? (d > 0.88 ? I[0] : mix(I[3], H[4], 0.3 * fl)) : 0));
            burn(p, t, TONGUES, new BurnOpts
            {
                H = H, D = D, NL = NL, S = S, x = 0, y = RIM, height = 32, lean = 0.1, spread = 7,
                puffs = 8, licks = 4, smoke = 14, smokeSize = 3, smokeLife = new[] { 1.6, 2.4 }, embers = 10, glowR = 58, glow = 1.4, wind = 3,
                mid = _ =>
                {
                    coals(p, I, H, t, S);
                    bowl(p, I, H, fl);
                },
            });
            // sparks streaming up in the draught: fast streaks that slow, wander and cool to embers high above
            looped(t, D, 60, S + 600, (r, i) =>
            {
                var side = r.range(-1, 1);
                var q = new Spark { x = side * 8, y = RIM - r.range(4, 18), vx = side * r.range(10, 40), vy = -r.range(70, 150) };
                q.life = r.range(0.7, 1.7);
                q.a = r.range(0, 6.3);
                q.w = r.range(1.8, 3.2);
                q.m = r.range(3, 8);
                q.big = r.chance(0.12);
                return q;
            }, (q, age, i) =>
            {
                var (x, y, vx, vy) = drift(q.x, q.y, q.vx, q.vy, age, 0, -22, 1.9, 1.9);
                var k = 1 - age / q.life;
                // they bend and wander as the draught slows them
                double wob = q.m * (sin(age * q.w + q.a) - sin(q.a)) * Math.Min(1, age * 1.5), wv = q.m * q.w * cos(age * q.w + q.a) * Math.Min(1, age * 1.5);
                if (hypot(vx + wv, vy) > 40) spark(p, x + wob, y, vx + wv, vy, k, SPARKS);
                else ember(p, x + wob, y, k, q.big ? 2 : 1, EMB, age * 40 + q.a);
            });
        }
    }
}
