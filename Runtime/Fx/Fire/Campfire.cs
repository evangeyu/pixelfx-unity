// The tongue, lick, flame-puff, smoke and ember recipe is adapted from Sprite Fusion's open-source fire
// (https://www.spritefusion.com/pixel-art-vfx/fire), MIT License, Copyright (c) 2026 Hugo Duprez.
// port-of: src/fx/fire/campfire.js@2ff5b492f2751ccc43795044d69b33571fd4eb63
using System;
using System.Collections.Generic;
using static PixelFx.Px;
using static PixelFx.Effects.FireLib;

namespace PixelFx.Effects
{
    public sealed class Campfire : Effect
    {
        public const string ID = "fire/campfire";

        private static readonly Meta META = new Meta
        {
            name = "Campfire",
            desc = "Crossed logs on a bed of coals and a lively fire: tongues that lick and leap, popping sparks, embers drifting up, smoke curling off, a warm pool of light.",
            tags = new[] { "fire", "campfire", "prop", "light", "smoke", "ambient", "loop" },
            size = new double[] { 128, 128 },
            origin = new double[] { 64, 112 },
            duration = 3,
            loop = true,
            fps = 30,
            bg = "ground",
            options = new Opts
            {
                ["palette"] = new[] { "#4a1712", "#8a1f17", "#c9281f", "#f2561d", "#ff8a2a", "#ffc23d", "#ffe26b", "#fff3a6", "#ffffff" },
                ["wood"] = new[] { "#0e080a", "#24130f", "#3b2216", "#5a3520", "#8a5a34", "#b9884f" },
                ["height"] = 22.0,
                ["seed"] = 3.0,
            },
        };

        public override Meta meta => META;

        private static readonly double D = META.duration;
        private static readonly LoopNoise NL = noiseFor(D);
        private static readonly int SMOKE1 = hex("#5b5566");
        private static readonly int[] ASH = { hex("#2a2530"), hex("#4a4350"), hex("#6b6270") };

        // the logs, near end first: they cross in an X over the coals, their near ends showing the cut grain and their far
        // ends poking out past the flames
        private static readonly double[][] LOGS = { new double[] { -19, 2, 15, -12, 3.4 }, new double[] { 19, 2, -15, -12, 3.4 } };
        private const double CROSS = 0.56; // the crossing, as a share of each log's length
        // big tongues keep more orange and a smaller white heart, so the light doesn't wash them out
        private static readonly double[][] BIG = { new[] { 1, 1, 6.0 }, new[] { 0.8, 0.9, 5 }, new[] { 0.62, 0.78, 4 }, new[] { 0.44, 0.6, 3 }, new[] { 0.26, 0.4, 1 }, new[] { 0.12, 0.22, 0 } };

        // the fire: [x, base, height (share of o.height), half-width, back row?]
        private static readonly double[][] TONGUES =
        {
            new[] { -7.5, -7, 0.42, 1.8, 1 },
            new[] { 7.5, -7, 0.46, 1.8, 1 },
            new[] { -3, -9, 0.78, 2.0, 1 },
            new[] { 3.2, -9, 0.82, 2.0, 1 },
            new[] { -12, -3, 0.14, 1.3, 0 },
            new[] { 12.5, -3, 0.16, 1.3, 0 },
            new[] { -9.5, -4.5, 0.3, 1.9, 0 },
            new[] { 9.5, -4.5, 0.34, 1.9, 0 },
            new[] { -5, -6, 0.6, 2.6, 0 },
            new[] { 5.2, -6, 0.66, 2.6, 0 },
            new[] { 0, -7, 1, 3.4, 0 },
        };
        private static readonly double[][] LIGHTS = { new[] { -6, -17, 0.85 }, new[] { 0, -21, 1.0 }, new[] { 6, -17, 0.85 } };

        // a log from its near end (x0, y0) to its far end, radius r, drawn between u0 and u1 along it: a 1 px dark rim, a lit
        // top, grooves running along the grain, a shadowed underside; charred with glowing cracks in the fire (JS: log)
        private static void logAt(Painter p, double[] L, int[] W, int[] H, double u0, double u1, double t, double S)
        {
            double x0 = L[0], y0 = L[1], x1 = L[2], y1 = L[3], r = L[4], dx = x1 - x0, dy = y1 - y0, len = hypot(dx, dy), ax = dx / len, ay = dy / len;
            double nx = -ay, ny = ax;
            if (ny < 0)
            {
                nx = -nx;
                ny = -ny;
            }
            var rim = 1 - 1.05 / r;
            p.shade(Math.Min(x0, x1) - r - 1, Math.Min(y0, y1) - r - 1, Math.Max(x0, x1) + r + 1, Math.Max(y0, y1) + r + 1, (x, y, out_) =>
            {
                double along = (x - x0) * ax + (y - y0) * ay, u = along / len, s = ((x - x0) * nx + (y - y0) * ny) / r;
                if (u < u0 || u > u1 || Math.Abs(s) > 1) return 0;
                double brn = clamp(1.2 - Math.Abs(x) / 8), lane = round(s * r * 0.85), run = rand(Math.Floor(along / 3), lane, S);
                if (Math.Abs(s) > rim || along > len - 1) return s < 0 && brn > 0.4 ? H[7] : W[0];
                if (brn > 0.35 && lane < 2)
                {
                    // charred: black, with embers breathing in the cracks along the grain
                    if (run < 0.55 && lane > -2)
                    {
                        var g = 0.5 + 0.5 * sin((t / D) * Math.PI * 6 + rand(Math.Floor(along / 2), lane, S + 1) * 6.3);
                        out_.k = 0.3 * brn * g;
                        return g > 0.72 ? H[3] : g > 0.4 ? H[4] : H[5];
                    }
                    return lane < -1 ? W[1] : W[0];
                }
                if (lane <= -2) return run < 0.25 ? W[2] : mix(W[3], H[4], 0.45 * brn);
                if (lane == -1) return run < 0.45 ? W[1] : W[2];
                if (lane == 0) return run < 0.2 ? W[1] : W[2];
                return run < 0.4 ? W[0] : W[1];
            });
            // the near end's cut face: a dark rim, pale sapwood, growth rings round a dark heart
            if (u0 <= 0) p.ellipse(x0, y0, r * 0.62, r + 0.2, colorFn(d => d > 0.78 ? W[0] : d > 0.56 ? W[5] : d > 0.32 ? W[4] : W[3]));
        }

        // the bed of coals under the logs: coals that breathe in the heat, grey ash round the rim
        private static void coals(Painter p, int[] W, int[] H, double t, double S)
        {
            p.shade(-15, -3, 15, 2, (x, y, out_) =>
            {
                double dx = x / 14, dy = (y + 0.3) / 2.2, d = dx * dx + dy * dy;
                if (d > 1) return 0;
                var h = rand(Math.Floor(x / 2), Math.Floor(y), S + 20);
                if (d > 0.55 && h < 0.55) return ASH[h < 0.15 ? 2 : h < 0.32 ? 1 : 0];
                if (h > 0.5)
                {
                    var g = (0.5 + 0.5 * sin((t / D) * Math.PI * 4 + h * 40)) * (1.1 - d);
                    out_.k = 0.35 * g;
                    return g > 0.7 ? H[2] : g > 0.5 ? H[3] : g > 0.3 ? H[4] : H[5];
                }
                return h > 0.3 ? W[1] : W[0];
            });
        }

        private sealed class Tongue
        {
            public double dx, y, h, w, env, n;
            public bool back;
        }

        private sealed class Plume : Looped
        {
            public double x, y, vx, vy, s;
        }

        private sealed class TipPuff : Looped
        {
            public int i;
            public double fire, sl, ox, oy, vx, vy, s, f;
            public bool smokes;
        }

        private sealed class WoodPuff : Looped
        {
            public double x, y, vx, vy, s, f;
        }

        private sealed class Lick : Looped
        {
            public int i;
            public double vx, vy, s;
        }

        private sealed class Pop : Looped
        {
            public double x, y, seed;
            public int n;
        }

        private sealed class Ember : Looped
        {
            public double x, y, vx, vy, s, a, b;
        }

        public override void draw(Painter p, double t, Opts o)
        {
            var F = fit(o.colors("palette"), 9);
            var H = hotFirst(F);
            var W = fit(o.colors("wood"), 6);
            var S = o.num("seed");
            var R = new Rng(S);
            var HC = o.num("height");
            var N = noiseAt(NL, t);
            double fla(double tt) => 0.74 + 0.16 * NL(tt, 7.3, S + 1) + 0.1 * NL(tt, 19, S + 2);
            var fl = fla(t);
            int GLOW = mix(mix(H[3], H[4], 0.5), WHITE, 0.25), SMOKE = mix(SMOKE1, H[6], 0.25);
            int[] SPARKS = { H[1], H[2], H[4], H[5] }, EMB = { H[1], H[2], H[4], H[6] };

            var T = new Tongue[TONGUES.Length];
            for (var i = 0; i < TONGUES.Length; i++)
            {
                var row = TONGUES[i];
                var dx = row[0] + R.range(-0.4, 0.4);
                var h = 3 + HC * row[2] * R.range(0.92, 1.08);
                T[i] = new Tongue { dx = dx, y = row[1], h = h, w = row[3] * R.range(0.9, 1.1), back = truthy(row[4]), env = row[2], n = (S * 7 + i) * 13 };
            }
            double lean(double tt) => NL(tt, 0.67, S + 90) * 0.12;
            double height(int i, double tt)
            {
                double h = T[i].h, n = T[i].n, leap = Math.Max(0, NL(tt, 2.6, n + 70) - 0.55) * 1.4;
                return (h + 0.25 * h * NL(tt, 3.3, n) + h * leap) * (0.9 + 0.1 * fla(tt));
            }
            double sweep(int i, double tt, double h) => NL(tt, 2.2, T[i].n + 40) * (1 + h * 0.08) + lean(tt) * h * 0.9 - clamp(T[i].dx * 0.3, -2.5, 2.5);
            (double x, double y, double h) tip(int i, double tt)
            {
                var h = height(i, tt);
                return (T[i].dx + sweep(i, tt, h) * 0.85, T[i].y - h * 0.88 + 3, h);
            }
            void tongueAt(int i)
            {
                var q = T[i];
                var h = height(i, t);
                flameTongue(p, q.dx, q.y, h, q.w, sweep(i, t, h), N, q.n, H, q.back ? BACK_LAYERS : q.w > 2.2 ? BIG : LAYERS, 0.5, 1.1 + h * 0.04);
            }

            // smoke curling off the top, behind everything: each puff keeps the sway the plume had when it left the flames,
            // so the wiggle climbs the plume, and the draught bends it over as it rises
            looped(t, D, 48, S + 300, (r, j) =>
            {
                var q = new Plume { x = r.range(-5, 5), y = -HC * 0.8 - r.range(0, 8), vx = r.range(-2, 2), vy = -r.range(10, 17) };
                q.life = r.range(2, 2.9);
                q.s = r.range(2.4, 3.8);
                return q;
            }, (q, age, j) =>
            {
                var (x, y, _, _) = drift(q.x, q.y, q.vx, q.vy, age, 4, -20, 1.6, 1);
                smokePuff(p, x + NL(t - age, 0.8, S + 60) * (2 + 3 * age), y, 1 - age / q.life, q.s, SMOKE);
            });
            // flame puffs shed from the tips: they burn out above the fire, some into smoke
            var puffs = new List<(double x, double y, double k, double s, double f)>();
            looped(t, D, T.Length * 24, S + 200, (r, j) =>
            {
                var i = j % T.Length;
                var fire = r.range(0.14, 0.3);
                var smokes = r.chance(0.45);
                var q = new TipPuff { i = i, fire = fire, smokes = smokes, sl = r.range(0.8, 1.4), ox = r.range(-1, 1), oy = r.range(0, 4), vx = r.range(-4, 4), vy = -r.range(15, 30) };
                q.s = r.range(0.8, 1.6) * (0.8 + 0.6 * T[i].env);
                q.f = r.next();
                q.life = fire + (smokes ? 1.4 : 0);
                return q;
            }, (q, age, j) =>
            {
                var (tx, ty, _) = tip(q.i, t - age);
                var (x, y, vx, vy) = drift(tx + q.ox, ty + q.oy, q.vx, q.vy, Math.Min(age, q.fire), 0, -95, 5, 3.2);
                if (age < q.fire)
                {
                    puffs.Add((x, y, 1 - age / q.fire, q.s, q.f));
                    return;
                }
                if (age - q.fire > q.sl) return;
                var (sx, sy, _, _) = drift(x, y, vx * 0.6, vy * 0.6 - 6, age - q.fire, 2, -16, 1.6, 1.2);
                smokePuff(p, sx, sy, 1 - (age - q.fire) / q.sl, q.s * 0.7, 0);
            });

            coals(p, W, H, t, S);
            foreach (var L in LOGS) logAt(p, L, W, H, CROSS, 1, t, S + 11);
            for (var i = 0; i < T.Length; i++)
                if (T[i].back) tongueAt(i);
            // flames licking up off the burning wood
            looped(t, D, 90, S + 210, (r, j) =>
            {
                var q = new WoodPuff { x = r.range(-10, 10), y = -r.range(3, 8), vx = r.range(-5, 5), vy = -r.range(20, 40) };
                q.life = r.range(0.16, 0.3);
                q.s = r.range(1, 1.8);
                q.f = r.next();
                return q;
            }, (q, age, j) =>
            {
                var (x, y, _, _) = drift(q.x, q.y, q.vx, q.vy, age, 0, -95, 5, 3.2);
                firePuff(p, x, y, 1 - age / q.life, q.s, q.f, H);
            });
            for (var i = 0; i < T.Length; i++)
                if (!T[i].back) tongueAt(i);
            // licks torn off the tips, rising and shrinking
            looped(t, D, T.Length * 12, S + 220, (r, j) =>
            {
                var q = new Lick { i = j % T.Length, vx = r.range(-3, 3), vy = -r.range(12, 22) };
                q.s = r.range(0.9, 1.6) * (0.8 + 0.5 * T[j % T.Length].env);
                q.life = 0.26;
                return q;
            }, (q, age, j) =>
            {
                var (tx, ty, _) = tip(q.i, t - age);
                lick(p, tx + q.vx * age, ty - 2 + q.vy * age, 1 - age / q.life, q.s, H);
            });
            foreach (var (x, y, k, s, f) in puffs) firePuff(p, x, y, k, s, f, H);
            foreach (var L in LOGS) logAt(p, L, W, H, 0, CROSS, t, S + 11);

            // pops: a crack, a flash, and a fistful of sparks thrown up out of the wood that bounce on the floor
            looped(t, D, 4, S + 400, (r, j) =>
            {
                var q = new Pop { x = r.range(-9, 9), y = -r.range(4, 9), n = r.Int(3, 5), seed = r.Int(0, 1e6) };
                q.life = 0.7;
                return q;
            }, (q, age, j) =>
            {
                if (age < 0.08)
                {
                    p.px(q.x, q.y, WHITE);
                    p.glow(q.x, q.y, 12, H[1], 0.7 * (1 - age / 0.08));
                }
                var rr = new Rng(q.seed);
                for (var m = 0; m < q.n; m++)
                {
                    double a = -Math.PI / 2 + rr.range(-0.8, 0.8), sp = rr.range(110, 220), life = rr.range(0.25, 0.6);
                    if (age >= life) continue;
                    var (x, y, vx, vy) = sparkAt(q.x, q.y, cos(a) * sp, sin(a) * sp, age, 0);
                    spark(p, x, y, vx, vy, 1 - age / life, SPARKS);
                }
            });
            // embers carried up by the heat, wandering and cooling
            looped(t, D, 36, S + 500, (r, j) =>
            {
                var q = new Ember { x = r.range(-7, 7), y = -r.range(8, 18), vx = r.range(-15, 15), vy = -r.range(25, 60) };
                q.life = r.range(1.1, 2.5);
                q.s = r.chance(0.15) ? 2 : r.range(1, 1.6);
                q.a = r.range(0, 6.3);
                q.b = r.range(0, 6.3);
                return q;
            }, (q, age, j) =>
            {
                var (x, y, _, _) = drift(q.x, q.y, q.vx, q.vy, age, 0, -30, 1.6, 1.6);
                ember(p, x + 7 * (sin(age * 2.3 + q.a) - sin(q.a)), y + 2 * (sin(age * 3 + q.b) - sin(q.b)), 1 - age / q.life, q.s, EMB, age * 40 + q.a);
            });

            // light: a big warm room light, a hot heart, a pool on the floor, all breathing with the flames
            var br = 0.92 + 0.08 * N(0.67, S + 3);
            var lx = lean(t) * 12;
            p.glow(lx, -8, 74 * br * (0.9 + 0.1 * fl), GLOW, 0.3 * fl);
            foreach (var lt in LIGHTS)
            {
                double x = lt[0], y = lt[1], k = lt[2];
                p.glow(x + lx, y, 46 * br, GLOW, 0.3 * k * fl);
                p.glow(x * 0.6, y + 13, 15, H[2], 0.16 * k * fl);
            }
            p.glow(0, -3, 9, H[0], 0.16 * fl);
            floorLight(p, 0, 0.5, 48, 8, GLOW, 0.3 * fl);
        }
    }
}
