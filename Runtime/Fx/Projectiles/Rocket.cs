// The spark and fire-ball recipes are adapted from Sprite Fusion's open-source explosion
// (https://www.spritefusion.com/pixel-art-vfx/explosion), MIT License, Copyright (c) 2026 Hugo Duprez.
// port-of: src/fx/projectiles/rocket.js@f932d473c6560de8f5c78fb1ef60bd98602a6615
using System;
using System.Collections.Generic;
using static PixelFx.Px;
using static PixelFx.Effects.ProjectilesLib;

namespace PixelFx.Effects
{
    public sealed class Rocket : Effect
    {
        public const string ID = "projectiles/rocket";

        private static readonly Meta META = new Meta
        {
            name = "Rocket",
            desc = "A steel rocket roars along: a flickering jet with shock diamonds and a white-hot nozzle, a thick billowing smoke trail lit by the flame, sparks shed behind.",
            tags = new[] { "projectile", "rocket", "missile", "smoke", "fire", "directional", "loop" },
            size = new double[] { 288, 76 },
            origin = new double[] { 252, 42 },
            duration = 1.2,
            loop = true,
            fps = 30,
            bg = "sky",
            options = new Opts
            {
                ["palette"] = new[] { "#4a1712", "#8a1f17", "#c9281f", "#f2561d", "#ff8a2a", "#ffc23d", "#ffe26b", "#fff3a6", "#ffffff" },
                ["metal"] = new[] { "#0f0d16", "#25243a", "#3e4058", "#61667f", "#8e97b0", "#c4cce0", "#f2f6ff" },
                ["paint"] = new[] { "#3a0d14", "#7c1a22", "#bd2f2c", "#ec5a45", "#ff9b7e" },
                ["smoke"] = new[] { "#26222e", "#3d3846", "#5a5463", "#7e7887", "#a7a1ad", "#d0cad2", "#f1ecee" },
                ["speed"] = 120.0,
                ["seed"] = 5.0,
            },
        };

        public override Meta meta => META;

        private static readonly int OUTLINE = hex("#100d17");
        private const double NOZZLE = -14; // the bell's exit: the jet starts here
        private const double J0 = 22; // the jet's mean length

        // the rocket: a steel body lit from above with a specular line, a painted ogive nose and band, swept fins with lit
        // leading edges, a dark bell with a glowing lip
        private static readonly PixelShape SHIP = pixelShape(-15, -9, 30, 19, set =>
        {
            // body, seam and paint by row y = -3..3
            var body = new[] { '4', '6', '5', '4', '3', '2', '1' };
            var seam = new[] { '3', '4', '4', '3', '2', '1', '1' };
            var paint = new[] { 'd', 'e', 'e', 'd', 'c', 'b', 'a' };
            for (var y = -3; y <= 3; y++)
                for (var x = -11; x <= 5; x++) set(x, y, body[y + 3]);
            for (var y = -3; y <= 3; y++)
            {
                set(-3, y, seam[y + 3]);
                set(-9, y, paint[y + 3]);
                set(-8, y, paint[y + 3]);
            }
            var nose = new[] { (6, 3), (7, 3), (8, 2), (9, 2), (10, 1), (11, 1), (12, 0), (13, 0) };
            foreach (var (xs, h) in nose)
                for (var y = -h; y <= h; y++) set(xs, y, paint[y + 3]);
            set(7, -2, 'w');
            set(8, -2, 'w');
            set(9, -1, 'e');
            set(13, 0, 'e');
            // fins, the top one in the light, the bottom one in shadow; each leading edge catches a highlight
            var fins = new[] { (-13, -8), (-13, -9), (-13, -10), (-13, -11) };
            for (var i = 0; i < fins.Length; i++)
            {
                var (a, b) = fins[i];
                for (var x = a; x <= b; x++)
                {
                    set(x, -4 - i, x == b ? '5' : i > 1 ? '4' : '3');
                    set(x, 4 + i, x == b ? '3' : i > 1 ? '1' : '2');
                }
            }
            // the bell: a throat and a flared exit, its lip glowing
            for (var y = -2; y <= 2; y++) set(-12, y, y < 0 ? '3' : '2');
            for (var y = -3; y <= 3; y++) set(-13, y, y < -1 ? '2' : '1');
            set(-14, -3, 'h');
            set(-14, 3, 'h');
            for (var y = -2; y <= 2; y++) set(-14, y, Math.Abs(y) < 2 ? 'x' : 'h');
        });

        // the jet: a cone of flame out of the bell in clean bands (a red rim, orange, a gold core), white-hot at the nozzle,
        // with a chain of shock diamonds down its middle; fr changes every frame so it flickers
        private static void jet(Painter p, IReadOnlyList<int> F, double x0, double y0, double J, double wob, double fr)
        {
            var dia = new double[4];
            for (var i = 0; i < 4; i++) dia[i] = 3.6 + i * 4.3 + (rand(fr, i, 41) - 0.5) * 0.7;
            p.shade(x0 - J - 2, y0 - 6, x0, y0 + 6, (x, y, out_) =>
            {
                var u = x0 - x;
                if (u < 0) return 0;
                var q = u / J;
                if (q > 1.05) return 0;
                double ady = Math.Abs(y - y0), qq = Math.Min(q, 1), w = (2.6 + 2.4 * pow(qq, 0.7)) * (1 - qq * qq) * wob;
                var m = w - ady + (rand(Math.Floor(x) * 7 + Math.Floor(y) * 131, fr) - 0.5) * 0.9 * Math.Min(1, 0.25 + q * 2);
                if (m < -0.5) return 0;
                if (m < 0.5) return F[q < 0.45 ? 3 : 2];
                for (var i = 0; i < dia.Length; i++)
                {
                    if (dia[i] > J * 0.72) break;
                    var d = Math.Abs(u - dia[i]) / (1.9 - i * 0.15) + ady / (1.7 - i * 0.25);
                    if (d < 1) return d < 0.55 && i < 3 ? F[8] : F[7];
                }
                if (u < 1.6 && ady < 1.6) return F[8];
                var lvl = (1 - ady / Math.Max(0.6, w)) * (1 - pow(qq, 1.5));
                return lvl > 0.62 ? (u < 3 ? F[7] : F[5]) : lvl > 0.38 ? F[5] : lvl > 0.16 ? F[4] : F[3];
            });
        }

        public override void draw(Painter p, double t, Opts o)
        {
            int[] F = fit(o.colors("palette"), 9), M = fit(o.colors("metal"), 7), A = fit(o.colors("paint"), 5), SM = fit(o.colors("smoke"), 7);
            double S = o.num("seed"), D = META.duration;
            double V = o.num("speed"), fr = Math.Floor(t * 30 + 1e-6);
            double bob(double tt) => round(sin((tt / D) * TAU) * 0.62);
            var by = bob(t);
            double J = J0 * (0.84 + 0.32 * rand(fr, S, 1)), wob = 0.92 + 0.16 * rand(fr, S, 2), fl = J / J0;
            var left = -META.origin[0] + 2;
            var SP = new[] { F[7], F[6], F[4], F[3] };

            // smoke: puffs leave the tail of the flame, stream back, swell and rise, lit by the fire while young
            var list = new List<CloudPuff>();
            beat(t, D, 66, S + 1, r => r.range(1.1, 1.45), (age, life, r, _) =>
            {
                var (x, y, _vx, _vy) = wake(NOZZLE - J0 * r.range(0.62, 0.8), bob(t - age) + r.range(-1, 1), -r.range(75, 105), r.range(-20, 20), age, V, 3, 0);
                double k = age / life, rise = 0.5 * r.range(6, 16) * age * age, sway = sin(age * 2.3 + r.range(0, TAU)) * age * 2;
                var rad = r.range(2.2, 3) + ((r.chance(0.25) ? r.range(14, 19) : r.range(8, 13)) - 2.6) * (1 - exp(-2.2 * age));
                if (x - rad < left + 1) return;
                var a = Math.Min(1, age * 16) * pow(1 - k, 1.25) * 0.68 * smooth(left, left + 40, x - rad);
                list.Add(new CloudPuff { x = x, y = y - rise + sway, r = rad, a = a, b = clamp(0.95 - k * 0.75 + r.range(-0.08, 0.08)), w = exp(-age * r.range(3.5, 6)) });
            });
            cloud(p, list, SM, new[] { mix(F[0], SM[0], 0.5), mix(F[1], SM[1], 0.45), mix(F[2], SM[2], 0.35), F[3], F[4], F[6], F[7] }, dens: 1.3, lit: 1.5);
            // the smoke right behind the flame glows from inside
            p.glow(NOZZLE - J0 - 6, by, 26, F[4], 0.24 * fl);

            // embers carried off in the smoke, cooling and winking out
            beat(t, D, 9, S + 4, r => r.range(0.6, 1.1), (age, life, r, _) =>
            {
                var k = 1 - age / life;
                var (x, y, _vx, _vy) = wake(NOZZLE - J0 * 0.6, bob(t - age), -r.range(40, 120), r.range(-40, 30), age, V, 2.5, -8);
                if (x < left + 2 || (k < 0.3 && rand(fr, r.Int(0, 999)) < 0.5)) return;
                var c = k > 0.6 ? F[6] : k > 0.3 ? F[4] : F[2];
                p.px(x, y, c);
                p.glow(x, y, 3, c, 0.35 * k);
            });

            // tongues of flame torn off the tip of the jet, cooling and shrinking as they fall behind
            beat(t, D, 30, S + 3, r => r.range(0.08, 0.16), (age, life, r, _) =>
            {
                var k = age / life;
                var (x, y, _vx, _vy) = wake(NOZZLE - J0 * r.range(0.6, 0.9), bob(t - age) + r.range(-1.5, 1.5), -r.range(10, 50), r.range(-12, 12), age, V, 4, -30);
                var idx = 7 - (int)Math.Floor(pow(k, 0.7) * 4);
                var rad = r.range(1.2, 2.2) * (1 - k * 0.6);
                p.circle(x, y, rad, F[idx - 2]);
                p.circle(x + rad * 0.25, y - rad * 0.1, rad * 0.65, F[idx]);
                p.glow(x, y, rad * 2.4 + 2, F[idx], 0.2 * (1 - k));
            });

            // sparks shed behind, streaking back and dropping
            beat(t, D, 30, S + 2, r => r.range(0.18, 0.45), (age, life, r, _) =>
            {
                var (x, y, vx, vy) = wake(NOZZLE - r.range(2, J0 * 0.7), bob(t - age) + r.range(-1.5, 1.5), -r.range(20, 190), r.range(-80, 50), age, V, 2.6, 160);
                if (x > left + 10) spark(p, x, y, vx, vy, 1 - age / life, SP);
            });
            beat(t, D, 8, S + 6, r => r.range(0.5, 0.8), (age, life, r, _) =>
            {
                var (x, y, vx, vy) = wake(NOZZLE - r.range(4, J0 * 0.8), bob(t - age) + r.range(-1, 1), -r.range(10, 80), r.range(-60, 10), age, V, 1.8, 170);
                if (x > left + 10) spark(p, x, y, vx, vy, 1 - age / life, SP, 0.5);
            });

            jet(p, F, NOZZLE, by + 0.5, J, wob, fr + S * 31);
            var pal = new Dictionary<char, int>
            {
                ['o'] = OUTLINE, ['1'] = M[1], ['2'] = M[2], ['3'] = M[3], ['4'] = M[4], ['5'] = M[5], ['6'] = M[6],
                ['a'] = A[0], ['b'] = A[1], ['c'] = A[2], ['d'] = A[3], ['e'] = A[4], ['w'] = WHITE, ['h'] = F[5], ['x'] = F[8],
            };
            p.sprite(SHIP.rows, pal, SHIP.x0, SHIP.y0 + by);

            // light: a warm pool round the tail that breathes with the jet, the flame's own glow, a white-hot nozzle
            p.glow(NOZZLE - 10, by, 60, F[4], 0.28 * fl);
            p.glowLine(NOZZLE - 3, by + 0.5, NOZZLE - J * 0.9, by + 0.5, 11, F[4], 0.2);
            p.glow(NOZZLE - 1, by + 0.5, 8, F[7], 0.45);
            p.glow(NOZZLE + 3, by + 5, 12, F[4], 0.22 * fl); // the flame lights the tail from below
        }
    }
}
