// The flame-puff, smoke and spark recipe is adapted from Sprite Fusion's open-source explosion
// (https://www.spritefusion.com/pixel-art-vfx/explosion), MIT License, Copyright (c) 2026 Hugo Duprez.
// port-of: src/fx/fire/flamethrower.js@fd7a2da6ad55ef6fca734298aed7baf819d954ce
using System;
using System.Collections.Generic;
using static PixelFx.Px;
using static PixelFx.Effects.FireLib;

namespace PixelFx.Effects
{
    public sealed class Flamethrower : Effect
    {
        public const string ID = "fire/flamethrower";

        private static readonly Meta META = new Meta
        {
            name = "Flamethrower",
            desc = "A pressurised jet shooting right: a blue pilot at the nozzle, a tight stream with surges racing down it, a sputter, burning drops falling off, a tip that curls up into smoke.",
            tags = new[] { "fire", "flamethrower", "stream", "weapon", "directional", "loop" },
            size = new double[] { 184, 104 },
            origin = new double[] { 30, 60 },
            duration = 1.6,
            loop = true,
            fps = 30,
            bg = "dark",
            options = new Opts
            {
                ["palette"] = new[] { "#4a1712", "#8a1f17", "#c9281f", "#f2561d", "#ff8a2a", "#ffc23d", "#ffe26b", "#fff3a6", "#ffffff" },
                ["pilot"] = new[] { "#1b2a8a", "#3a62e0", "#a8d4ff" },
                ["reach"] = 112.0,
                ["speed"] = 280.0,
                ["seed"] = 3.0,
            },
        };

        public override Meta meta => META;

        private static readonly double D = META.duration;
        private static readonly LoopNoise NL = noiseFor(D);
        private static readonly int SOOT = hex("#2a2430");
        // the sputter: the jet coughs once a loop, then surges back
        private const double COUGH = 0.55;
        private static readonly double[] STRANDS = { 0, Math.PI };

        private static double flow(double te)
        {
            var u = ((te % D) + D) % D;
            return 1 - smooth(COUGH, COUGH + 0.04, u) * (1 - smooth(COUGH + 0.1, COUGH + 0.16, u)) + 0.25 * exp(-pow((u - COUGH - 0.2) / 0.05, 2));
        }

        private sealed class Curl : Looped
        {
            public double a0, R, w, up, dx, fl, sl, s, f;
        }

        private sealed class Drop : Looped
        {
            public double d, vx, vy;
        }

        private sealed class Spit : Looped
        {
            public double born, a, v;
        }

        private sealed class Blob : Looped
        {
            public double born, v, vy, s;
        }

        public override void draw(Painter p, double t, Opts o)
        {
            var F = fit(o.colors("palette"), 9);
            var H = hotFirst(F);
            var PL = fit(o.colors("pilot"), 3);
            double S = o.num("seed"), L = o.num("reach"), V = o.num("speed");
            var N = noiseAt(NL, t);
            int GLOW = mix(mix(H[3], H[4], 0.5), WHITE, 0.25), SMOKE = mix(SOOT, H[7], 0.3);
            int[] SPARKS = { H[1], H[2], H[4], H[5] };
            // the stream's centre line: dead straight at the nozzle, sagging and wavering as it runs out
            double cy(double x) => 5 * pow(x / L, 2) + N(1.2, S + 9, x * 0.02) * 2.2 * pow(x / L, 1.5);
            double width(double x) => (2.1 + 5 * pow(x / L, 0.7)) * flow(t - x / V);

            // the curl: where the stream runs out of push, burning fuel rolls up and back on itself and turns to smoke
            var fire = new List<(double u, double x, double y, Curl q, double k)>();
            var smoke = new List<(double u, double x, double y, Curl q)>();
            looped(t, D, 80, S + 100, (r, i) =>
            {
                var q = new Curl { a0 = r.range(-0.3, 0.5), R = r.range(9, 15), w = r.range(5, 7.5), up = r.range(4, 12), dx = r.range(-6, 2), fl = r.range(0.38, 0.62), sl = r.range(0.6, 1.0), s = r.range(2.4, 4.4), f = r.next() };
                q.life = 1.6;
                return q;
            }, (q, age, i) =>
            {
                double tb = t - age, k = flow(tb - L / V);
                if (k < 0.4) return;
                // round a curl: forward, up and back over the top, rising as it goes
                double x0 = L + q.dx, y0 = cy(L), a = Math.Min(age, q.fl) * q.w + q.a0;
                double x = x0 + q.R * sin(a), y = y0 - q.R * (1 - cos(a)) - q.up * age;
                if (age < q.fl)
                {
                    fire.Add((age / q.fl, x, y, q, k));
                    return;
                }
                if (age - q.fl < q.sl) smoke.Add(((age - q.fl) / q.sl, x - (age - q.fl) * 6, y - (age - q.fl) * 16, q));
            });
            foreach (var (u, x, y, q) in smoke) smokePuff(p, x, y, 1 - u, q.s * 1.2, SMOKE, true, 0.85);
            sort(fire, (a, b) => b.u - a.u);
            foreach (var (u, x, y, q, k) in fire) firePuff(p, x, y, 1 - u, q.s * (0.8 + 1.1 * u) * k, q.f, H, 0.1);

            // flames licking up off the burning fuel, riding along the stream, swept back by the wind of it
            for (var i = 0; i < 13; i++)
            {
                double n = (S * 3 + i) * 19, ph = ((i * 0.618 + t / D) % 1), x = 10 + ph * (L - 14), k = flow(t - x / V);
                if (k < 0.35) continue;
                var h = (2 + 11 * (x / L)) * (0.55 + 0.6 * (0.5 + 0.5 * N(5, n + 1))) * k * Math.Min(1, (1 - ph) * 6);
                flameTongue(p, x, cy(x) - width(x) * 0.6, h, 1.1 + 1.6 * (x / L), -h * 0.55, N, n, H, LAYERS);
            }
            // the stream: a white core in yellow, orange and a red skin, surges racing down it
            var PN = round(D * 3); // JS: P
            var SKIN = new[] { H[0], H[2], H[4], H[6], H[7] };
            for (double x = 0; x <= L; x++)
            {
                double c = cy(x), w = width(x) * (1 + 0.15 * pnoise(x * 0.4 - (t / D) * 24, 24, S + 4));
                if (w < 0.4) continue;
                var surge = ((x * 0.035 - (t / D) * PN) % 1 + 1) % 1 < 0.12 ? 1 : 0;
                for (var y = Math.Floor(c - w - 1); y <= Math.Ceiling(c + w + 1); y++)
                {
                    var q = Math.Abs(y + 0.5 - c) / w;
                    if (q > 1.15) continue;
                    // a white core near the nozzle cooling to yellow down the stream; ragged red skin
                    var lvl = (q < 0.3 ? 0 : q < 0.55 ? 1 : q < 0.78 ? 2 : q < 1 ? 3 : 4) + (x > L * 0.45 && q < 0.55 ? 1 : 0);
                    lvl = Math.Max(0, Math.Min(4, lvl - surge));
                    if (lvl == 4 && pnoise(x * 0.5 + y * 7.3 - (t / D) * 40, 40, S + 6) < 0) continue;
                    p.px(x, y, SKIN[lvl]);
                }
                // two hot strands twisting through the fuel, racing downstream
                foreach (var sph in STRANDS)
                {
                    double a = x * 0.22 - (t / D) * Math.PI * 2 * 9 + sph, sy = c + sin(a) * w * 0.55;
                    if (cos(a) > -0.1 && w > 1.2) p.px(x, sy, cos(a) > 0.55 ? H[0] : H[1]);
                }
            }
            // the pilot at the nozzle: a blue cone of gas where it lights
            var pk = flow(t);
            for (var x = 0; x < 6; x++)
                for (var y = -2; y <= 2; y++)
                    if (Math.Abs(y) <= 2 - x * 0.3) p.px(x, y, Math.Abs(y) < 1 ? (x < 2 ? PL[2] : PL[1]) : PL[0]);
            solid(p, 1, 0, 1.6 * pk, WHITE);

            // burning drops shaken off the stream: they arc down trailing flame and burn out
            looped(t, D, 10, S + 200, (r, i) =>
            {
                var q = new Drop { d = r.range(20, 95), vx = r.range(0.3, 0.6), vy = r.range(-25, 15) };
                q.life = r.range(0.35, 0.6);
                return q;
            }, (q, age, i) =>
            {
                var tb = t - age;
                if (flow(tb - q.d / V) < 0.5) return;
                (double x, double y, double vx, double vy) at(double a) => drift(q.d, cy(q.d), V * q.vx, q.vy, a, 0, 260, 1.2, 0.5);
                for (var j = 4; j >= 1; j--)
                {
                    var a = age - j * 0.035;
                    if (a < 0) continue;
                    var (jx, jy, _, _) = at(a);
                    firePuff(p, jx, jy, 1 - Math.Min(0.99, j * 0.18 + age / q.life * 0.4), 1.8 - j * 0.25, 0.3, H, 0.06);
                }
                var (x, y, _, _) = at(age);
                var k = 1 - age / q.life;
                p.px(x, y, k > 0.5 ? H[0] : H[2]);
                p.px(x + 1, y, H[3]);
                p.glow(x, y, 6, H[3], 0.45 * k);
            });
            // the cough: when the jet sputters the nozzle spits sparks and a puff of smoke
            looped(t, D, 12, S + 300, (r, i) =>
            {
                var q = new Spit { born = COUGH + r.range(0, 0.08), a = r.range(-0.8, 0.8), v = r.range(120, 240) };
                q.life = r.range(0.2, 0.45);
                return q;
            }, (q, age, i) =>
            {
                var u = ((t - age) % D + D) % D;
                if (Math.Abs(u - q.born) > 0.06) return;
                var (x, y, vx, vy) = drift(4, 0, cos(q.a) * q.v, sin(q.a) * q.v, age, 0, 300, 2.5, 2.5);
                spark(p, x, y, vx, vy, 1 - age / q.life, SPARKS);
            });
            // and spits a few blobs of burning fuel that fall short
            looped(t, D, 5, S + 350, (r, i) =>
            {
                var q = new Blob { born = COUGH + r.range(0.01, 0.1), v = r.range(90, 170), vy = r.range(-30, 10) };
                q.life = r.range(0.25, 0.4);
                q.s = r.range(1.6, 2.6);
                return q;
            }, (q, age, i) =>
            {
                var u = ((t - age) % D + D) % D;
                if (Math.Abs(u - q.born) > 0.05) return;
                var (x, y, _, _) = drift(4, 0, q.v, q.vy, age, 0, 200, 2, 1);
                firePuff(p, x, y, 1 - age / q.life, q.s, 0.2, H, 0.1, -0.86, -0.5);
            });
            {
                double u = ((t % D) + D) % D, a = u - COUGH;
                if (a > 0 && a < 0.7) smokePuff(p, 8 + a * 20, -a * 18, 1 - a / 0.7, 3, SMOKE, false, 0.8);
            }

            // light: the pilot, the stream, the burning tip
            p.glow(2, 0, 34 * pk, GLOW, 0.8 * pk);
            p.glow(2, 0, 9, PL[2], 0.45 * pk);
            for (double d = 8; d <= L; d += 8) p.glow(d, cy(d), 12 + d * 0.16, GLOW, 0.3 * flow(t - d / V));
            p.glow(L, cy(L) - 10, 52, GLOW, 0.34 * flow(t - L / V));
        }
    }
}
