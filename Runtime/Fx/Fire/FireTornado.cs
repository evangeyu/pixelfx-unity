// The flame-puff, smoke and ember recipe is adapted from Sprite Fusion's open-source fire
// (https://www.spritefusion.com/pixel-art-vfx/fire), MIT License, Copyright (c) 2026 Hugo Duprez.
// port-of: src/fx/fire/fire-tornado.js@97f818d4fed54128218e3393e32fd60e5c3d889b
using System;
using System.Collections.Generic;
using static PixelFx.Px;
using static PixelFx.Effects.FireLib;

namespace PixelFx.Effects
{
    public sealed class FireTornado : Effect
    {
        public const string ID = "fire/fire-tornado";

        private static readonly Meta META = new Meta
        {
            name = "Fire tornado",
            desc = "A spinning funnel of fire: spiral bands turning round it, licks flung off its sides, a ring of flame whirling at its foot, embers orbiting it in and out of view.",
            tags = new[] { "fire", "tornado", "vortex", "spell", "aoe", "loop" },
            size = new double[] { 120, 152 },
            origin = new double[] { 60, 136 },
            duration = 2,
            loop = true,
            fps = 30,
            bg = "ground",
            options = new Opts
            {
                ["palette"] = new[] { "#4a1712", "#8a1f17", "#c9281f", "#f2561d", "#ff8a2a", "#ffc23d", "#ffe26b", "#fff3a6", "#ffffff" },
                ["height"] = 80.0,
                ["seed"] = 4.0,
            },
        };

        public override Meta meta => META;

        private static readonly double D = META.duration;
        private static readonly LoopNoise NL = noiseFor(D);
        private static readonly int SMOKE1 = hex("#5b5566");
        private const double SPIN = 3; // turns of the surface a loop

        private sealed class Orbiter : Looped
        {
            public double v0, rise, a, w, out_;
            public bool big;
        }

        private sealed class OrbitAt
        {
            public double x, y, z, k, vx, vy;
            public bool big;
        }

        private sealed class SmokeWisp : Looped
        {
            public double a, s, vy;
        }

        private sealed class Flung : Looped
        {
            public double v, sp, s, f;
            public int side;
        }

        public override void draw(Painter p, double t, Opts o)
        {
            var F = fit(o.colors("palette"), 9);
            var H = hotFirst(F);
            double S = o.num("seed"), HT = o.num("height"), ph = t / D;
            var N = noiseAt(NL, t);
            int GLOW = mix(mix(H[3], H[4], 0.5), WHITE, 0.25), SMOKE = mix(SMOKE1, H[6], 0.25);
            int[] EMB = { H[1], H[2], H[4], H[6] };
            // the funnel: narrow at the foot, flaring at the top, its spine snaking as it turns
            double cx(double v, double tt) => 3.2 * sin(v * 4.2 - (tt / D) * TAU * 2) * v + 2 * sin((tt / D) * TAU) * v;
            double rad(double v) => 3.5 + 15 * pow(v, 1.35);
            double spin(double v) => (t / D) * TAU * SPIN + v * 5.5; // the surface turns, twisted up the column

            // embers orbiting: behind the column first, in front after it
            var orbit = new List<OrbitAt>();
            looped(t, D, 30, S + 500, (r, i) =>
            {
                var q = new Orbiter { v0 = r.range(0.02, 0.7), rise = r.range(0.12, 0.3), a = r.range(0, TAU), w = r.range(4, 7), out_ = r.range(4, 12) };
                q.life = r.range(1.2, 2.4);
                q.big = r.chance(0.2);
                return q;
            }, (q, age, i) =>
            {
                double v = q.v0 + q.rise * age, R = rad(Math.Min(1, v)) + q.out_ + age * 4, a = q.a + q.w * age, k = 1 - age / q.life;
                double x = cx(Math.Min(1, v), t) + cos(a) * R, y = -v * HT + sin(a) * R * 0.28, z = sin(a);
                orbit.Add(new OrbitAt { x = x, y = y, z = z, k = k, vx = -sin(a) * R * q.w, vy = cos(a) * R * q.w * 0.28, big = q.big });
            });
            void embers(bool front)
            {
                foreach (var e in orbit)
                {
                    if ((e.z >= 0) != front || e.k <= 0) continue;
                    double sp = orOne(hypot(e.vx, e.vy)), L = Math.Min(5, 1 + sp * 0.025);
                    var c = e.k > 0.6 ? EMB[0] : e.k > 0.3 ? EMB[1] : EMB[2];
                    p.line(e.x - (e.vx / sp) * L, e.y - (e.vy / sp) * L, e.x, e.y, colorFn(u => u > 0.6 ? c : front ? EMB[3] : H[7]));
                    if (front) p.glow(e.x, e.y, 4, c, 0.4 * e.k);
                    else p.glow(e.x, e.y, 3, c, 0.15 * e.k);
                }
            }
            // the ring of flame whirling at the foot: tongues round an ellipse, the far half dimmer
            void ring(bool front)
            {
                for (var i = 0; i < 12; i++)
                {
                    double a = (i / 12.0) * TAU + (t / D) * TAU * 2, z = sin(a);
                    if ((z >= 0) != front) continue;
                    double n = (S * 3 + i) * 19, R = 12 + 2 * N(2, n), x = cos(a) * R, y = z * R * 0.25, h = (5 + 5 * (0.5 + 0.5 * N(5, n + 1))) * (front ? 1 : 0.8);
                    flameTongue(p, x, y, h, 1.6, -cos(a + Math.PI / 2) * 3, N, n, H, front ? LAYERS : BACK_LAYERS);
                }
            }

            // smoke spiralling off the top
            looped(t, D, 20, S + 300, (r, i) =>
            {
                var q = new SmokeWisp { a = r.range(0, TAU) };
                q.life = r.range(1.2, 2);
                q.s = r.range(2.5, 4);
                q.vy = -r.range(12, 22);
                return q;
            }, (q, age, i) =>
            {
                double R = rad(1) * (0.8 + age * 0.5), a = q.a + age * 3, x = cx(1, t - age) + cos(a) * R, y = -HT - 2 + q.vy * age + sin(a) * R * 0.25;
                smokePuff(p, x, y, 1 - age / q.life, q.s, SMOKE);
            });
            floorLight(p, 0, 0.5, 40, 8, GLOW, 0.4);
            embers(false);
            ring(false);

            // the column: each pixel's place round the funnel picks its heat; spiral bands turn up it; licks at its edges
            var fl = 0.85 + 0.15 * N(7, S + 1);
            for (var y = 0; y >= -HT * 1.2; y--)
            {
                double v = -y / HT, vv = Math.Min(1, v), c = cx(vv, t), r = rad(vv) * (1 + 0.08 * N(3, S + 2, y * 0.1)), sp = spin(v);
                // near the top the funnel comes apart into spiral strands of flame climbing past its rim
                var cut = clamp((v - 0.72) / 0.42);
                double lickL = 0.3 * Math.Max(0, pnoise(-y * 0.22 + ph * 18, 18, S + 3)), lickR = 0.3 * Math.Max(0, pnoise(-y * 0.22 + ph * 18 + 9, 18, S + 4));
                for (var x = Math.Floor(c - r * 1.35); x <= Math.Ceiling(c + r * 1.35); x++)
                {
                    double dx = (x + 0.5 - c) / r, edge = 1 + (dx < 0 ? lickL : lickR);
                    if (Math.Abs(dx) > edge) continue;
                    double th = asin(clamp(dx, -1, 1)), depth = cos(th), tear = 0.18 * pnoise(y * 0.45 + dx * 2 - ph * 30, 30, S + 6);
                    double bnd = 0.5 + 0.5 * sin((th + sp + tear) * 3), streak = bnd * bnd * bnd;
                    if (cut > 0 && bnd < 0.35 + cut * 0.6 + 0.1 * pnoise(x * 0.7 + ph * 20, 20, S + 5)) continue;
                    // a darker body with thin bright streaks spiralling up it, hottest where it faces us, cooling up the column
                    var heat = 0.22 + 0.36 * depth + 0.5 * streak - 0.22 * vv + 0.1 * (1 - vv) - 0.25 * cut;
                    if (Math.Abs(dx) > 1) heat = 0.3 - (Math.Abs(dx) - 1) * 1.5;
                    heat *= fl;
                    var col = heat > 0.95 ? H[0] : heat > 0.82 ? H[1] : heat > 0.7 ? H[2] : heat > 0.58 ? H[3] : heat > 0.46 ? H[4] : heat > 0.34 ? H[5] : heat > 0.2 ? H[6] : H[7];
                    p.px(x, y, col);
                }
                if (y % 10 == 0 && v <= 1) p.glow(c, y, r * 2 + 8, GLOW, 0.22 * fl);
            }

            // flame flung off the spinning sides, cooling as it flies, some into smoke
            looped(t, D, 70, S + 200, (r, i) =>
            {
                var q = new Flung { v = r.range(0.05, 0.95), side = r.sign(), sp = r.range(20, 50) };
                q.life = r.range(0.25, 0.5);
                q.s = r.range(1.4, 2.8);
                q.f = r.next();
                return q;
            }, (q, age, i) =>
            {
                double tb = t - age, x0 = cx(q.v, tb) + q.side * rad(q.v), y0 = -q.v * HT;
                var (x, y, _, _) = drift(x0, y0, q.side * q.sp, -q.sp * 0.6, age, 0, -60, 3, 3);
                firePuff(p, x, y, 1 - age / q.life, q.s, q.f, H, 0.1, -q.side * 0.6, -0.8);
            });
            ring(true);
            embers(true);
            // light: the column's own glow and a wash round it
            p.glow(0, -HT * 0.5, 80, GLOW, 0.28 * fl);
            p.glow(0, -6, 18, H[2], 0.3 * fl);
        }
    }
}
