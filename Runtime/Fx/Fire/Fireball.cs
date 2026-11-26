// The flame-puff, smoke and spark recipe is adapted from Sprite Fusion's open-source explosion
// (https://www.spritefusion.com/pixel-art-vfx/explosion), MIT License, Copyright (c) 2026 Hugo Duprez.
// port-of: src/fx/fire/fireball.js@cacac879984d9ffb8a8ed34d0770744eb0f57fb6
using System;
using System.Collections.Generic;
using static PixelFx.Px;
using static PixelFx.Effects.FireLib;

namespace PixelFx.Effects
{
    public sealed class Fireball : Effect
    {
        public const string ID = "fire/fireball";

        private static readonly Meta META = new Meta
        {
            name = "Fireball",
            desc = "A fireball flying right: a churning white-hot head with a corona of flame, a long torn tail of flame puffs cooling into smoke, embers shed behind.",
            tags = new[] { "fire", "fireball", "projectile", "magic", "directional", "loop" },
            size = new double[] { 136, 56 },
            origin = new double[] { 112, 28 },
            duration = 1.2,
            loop = true,
            fps = 30,
            bg = "dark",
            options = new Opts
            {
                ["palette"] = new[] { "#4a1712", "#8a1f17", "#c9281f", "#f2561d", "#ff8a2a", "#ffc23d", "#ffe26b", "#fff3a6", "#ffffff" },
                ["radius"] = 5.0,
                ["speed"] = 120.0,
                ["seed"] = 5.0,
            },
        };

        public override Meta meta => META;

        private static readonly double D = META.duration;
        private static readonly LoopNoise NL = noiseFor(D);
        private static readonly int SMOKE1 = hex("#5b5566");
        // the comet body: tongues rooted in the head streaming back, the longest behind [length, half-width, y offset]
        private static readonly double[][] BODY = { new[] { 30, 4.2, 0 }, new[] { 23, 4.4, -1.6 }, new[] { 22, 4.4, 1.6 }, new[] { 15, 4.6, 0 } };
        // the corona: thin licks peeling back off the head [angle on the head (0 is the nose), length, half-width]
        private static readonly double[][] CORONA = { new[] { -1.3, 6, 1.1 }, new[] { -1.8, 8, 1.2 }, new[] { -2.3, 7, 1.1 }, new[] { 1.3, 6, 1.1 }, new[] { 1.8, 8, 1.2 }, new[] { 2.3, 7, 1.1 } };

        // the head: a ball whose outline churns and whose heat swirls in a spiral, white at the heart, swept back
        private static void head(Painter p, int[] H, double t, double R0, double S, double hx, double hy)
        {
            var ph = t / D;
            p.shade(hx - R0 * 2.4, hy - R0 * 1.7, hx + R0 * 1.5, hy + R0 * 1.7, (x, y, out_) =>
            {
                x -= hx;
                y -= hy;
                double d = hypot(x, y), th = Math.Atan2(y, x), back = Math.Max(0, -Math.Cos(th)), a = th / TAU;
                var bump = 0.55 * pnoise(a * 9 + ph * 9, 9, S) + 0.35 * pnoise(a * 5 - ph * 10, 5, S + 1);
                var rim = R0 * (1 + 0.55 * back * back) + bump;
                if (d > rim) return 0;
                var swirl = pnoise(a * 5 - ph * 10 + d * 0.45, 5, S + 2);
                var h = 1 - d / rim + 0.26 * swirl + 0.1 * (1 - back);
                // the leading edge: a crisp hot rim where it cuts the air
                if (rim - d < 1 && back < 0.3) return h > 0.3 ? H[3] : H[5];
                return h > 0.74 ? H[0] : h > 0.58 ? H[1] : h > 0.42 ? H[2] : h > 0.27 ? H[4] : h > 0.13 ? H[5] : H[6];
            });
        }

        private sealed class Puff : Looped
        {
            public double x, y, v, vy, fl, sl, s, f;
            public bool sm;
        }

        private sealed class Mote : Looped
        {
            public double a, v;
        }

        private sealed class Ember : Looped
        {
            public double x, y, v, vy, ph;
            public bool big;
        }

        public override void draw(Painter p, double t, Opts o)
        {
            var F = fit(o.colors("palette"), 9);
            var H = hotFirst(F);
            double S = o.num("seed"), R0 = o.num("radius"), V = o.num("speed");
            var N = noiseAt(NL, t);
            int GLOW = mix(mix(H[3], H[4], 0.5), WHITE, 0.25), SMOKE = mix(SMOKE1, H[6], 0.3);
            int[] SPARKS = { H[1], H[2], H[4], H[5] }, EMB = { H[1], H[2], H[4], H[6] };
            // the head bobs a hair as it flies
            double hx = N(3, S + 50) * 0.5, hy = N(2.5, S + 51) * 0.7;

            // the tail: flame puffs thrown off the back that the head leaves behind; they cool, swell, rise and some burn out
            // into smoke. Positions are relative to the head, which outruns them.
            var fire = new List<(double age, double x, double y, Puff q)>();
            var smoke = new List<(double sa, double x, double y, Puff q)>();
            looped(t, D, 130, S + 100, (r, i) =>
            {
                double fl = r.range(0.22, 0.55);
                var sm = r.chance(0.55);
                var x = -r.range(2, 24);
                var q = new Puff { x = x };
                q.y = r.range(-1, 1) * (R0 - 0.1 * -x);
                q.v = V * r.range(0.3, 0.6);
                q.vy = r.range(-16, 16);
                q.fl = fl;
                q.sm = sm;
                q.sl = r.range(0.25, 0.45);
                q.s = r.range(1.3, 2.9);
                q.f = r.next() * 0.5 + 0.5 * (-x / 24);
                q.life = fl + (sm ? 0.45 : 0);
                return q;
            }, (q, age, i) =>
            {
                var ta = Math.Min(age, q.fl);
                var (wx, y, wvx, vy) = drift(0, q.y, q.v, q.vy, ta, 0, -70, 4.5, 3);
                var x = q.x + wx - V * ta;
                if (age < q.fl)
                {
                    fire.Add((age, x, y, q));
                    return;
                }
                if (!q.sm || age - q.fl > q.sl) return;
                var sa = age - q.fl;
                var (sx, sy, _, _) = drift(x, y, wvx - V, vy * 0.6 - 6, sa, V * 2, -30, 2, 1.2);
                smoke.Add((sa, sx, sy, q));
            });
            foreach (var (sa, x, y, q) in smoke) smokePuff(p, x, y, 1 - sa / q.sl, q.s * 0.9, SMOKE);
            sort(fire, (a, b) => b.age - a.age);
            foreach (var (age, x, y, q) in fire)
            {
                var u = age / q.fl;
                firePuff(p, x, y, 1 - u, q.s * (1 + 1.3 * u), q.f, H, 0.07, -0.86, -0.5);
            }

            // the body: tongues of flame rooted in the head streaming back, and a corona licking round it
            for (var i = 0; i < BODY.Length; i++)
            {
                double len = BODY[i][0], w = BODY[i][1], dy = BODY[i][2];
                double n = (S * 5 + i) * 17, L = len * (0.82 + 0.25 * N(4, n)) * (1 + 0.3 * Math.Max(0, N(2.4, n + 3)));
                flameBlade(p, hx + 1, hy + dy * 0.5, -1, dy * 0.02, L, w * R0 / 5, N(3, n + 5) * 3 + dy, N, n, H, LAYERS, 0.5, 1.1 + L * 0.05);
            }
            for (var i = 0; i < CORONA.Length; i++)
            {
                double a = CORONA[i][0], len = CORONA[i][1], w = CORONA[i][2];
                double n = (S * 5 + i + 20) * 17, L = len * (0.7 + 0.4 * (0.5 + 0.5 * N(6, n))), ox = Math.Cos(a) * R0 * 0.85, oy = Math.Sin(a) * R0 * 0.85;
                double dx = Math.Cos(a) * 0.55 - 1, dy = Math.Sin(a) * 0.55, l = hypot(dx, dy);
                flameBlade(p, hx + ox, hy + oy, dx / l, dy / l, L, w, -Math.Sign(a) * 1.5, N, n, H, LAYERS);
            }
            head(p, H, t, R0, S, hx, hy);

            // motes flicked off the head's skin: short hot streaks that die at once
            looped(t, D, 26, S + 200, (r, i) => new Mote { a = r.range(-2.4, 2.4), v = r.range(30, 70), life = r.range(0.08, 0.18) }, (q, age, i) =>
            {
                double ca = Math.Cos(q.a), sa = Math.Sin(q.a), d = R0 * 0.9 + q.v * age, x = hx + ca * d - V * 0.4 * age, y = hy + sa * d;
                double k = 1 - age / q.life, L = 1 + 2 * k;
                p.line(x - ca * L + V * 0.02, y - sa * L, x, y, k > 0.5 ? H[1] : H[3]);
                p.glow(x, y, 3, H[2], 0.4 * k);
            });
            // embers left behind: streaks that the head outruns, falling as they cool
            looped(t, D, 30, S + 300, (r, i) => new Ember { x = -r.range(2, 16), y = r.range(-3, 3), v = V * r.range(0.3, 0.8), vy = r.range(-20, 20), life = r.range(0.25, 0.55), big = r.chance(0.25), ph = r.range(0, 6.3) }, (q, age, i) =>
            {
                var (wx, y, wvx, vy) = drift(0, q.y, q.v, q.vy, age, 0, 50, 3, 2);
                double x = q.x + wx - V * age, k = 1 - age / q.life;
                if (q.big) ember(p, x, y, k, 2, EMB, age * 40 + q.ph);
                else spark(p, x, y, wvx - V, vy, k, SPARKS);
            });

            // light: a hot heart, a warm halo, light running down the tail
            var fl0 = 0.85 + 0.15 * N(9, S + 7);
            p.glowLine(hx - 6, hy, -50, -2, 12, GLOW, 0.2 * fl0);
            p.glow(hx - 2, hy, 42, GLOW, 0.42 * fl0);
            p.glow(hx, hy, 13, H[1], 0.3 * fl0);
        }
    }
}
