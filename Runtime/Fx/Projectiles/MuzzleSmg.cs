// The flash lobes, spark, smoke wisp and casing recipes are adapted from Sprite Fusion's open-source
// muzzle-flash (https://www.spritefusion.com/pixel-art-vfx/muzzle-flash), MIT License, Copyright (c) 2026 Hugo Duprez.
// port-of: src/fx/projectiles/muzzle-smg.js@f0c6a5696fe02db15ab2480bef7e1b7455dcef39
using System;
using System.Collections.Generic;
using static PixelFx.Px;
using static PixelFx.Effects.ProjectilesLib;

namespace PixelFx.Effects
{
    public sealed class MuzzleSmg : Effect
    {
        public const string ID = "projectiles/muzzle-smg";

        private static readonly Meta META = new Meta
        {
            name = "SMG burst",
            desc = "Sustained fire at twelve rounds a second: each shot a different spiky flash with a white core, sparks, smoke wisps piling up and drifting, brass casings bouncing on the floor.",
            tags = new[] { "projectile", "muzzle", "gun", "automatic", "flash", "smoke", "casing", "directional", "loop" },
            size = new double[] { 112, 72 },
            origin = new double[] { 56, 66 },
            duration = 1,
            loop = true,
            fps = 30,
            bg = "ground",
            options = new Opts
            {
                ["palette"] = new[] { "#4a1712", "#8a1f17", "#c9281f", "#f2561d", "#ff8a2a", "#ffc23d", "#ffe26b", "#fff3a6", "#ffffff" },
                ["brass"] = new[] { "#4a2e10", "#8c5c1c", "#d9a441", "#ffe39a" },
                ["smoke"] = new[] { "#26222e", "#3b3644", "#544e5e", "#6f6979", "#8c8596", "#aca5b5", "#cbc4d2" },
                ["height"] = 26.0,
                ["seed"] = 6.0,
            },
        };

        public override Meta meta => META;

        private const int SHOTS = 12;
        private const double F1 = 1.0 / 30;

        // every live copy of every shot: fn(s, age) for shot s fired at s * D / SHOTS, while age < life
        private static void shots(double t, double D, double life, Action<int, double> fn)
        {
            for (var s = 0; s < SHOTS; s++)
                for (var age = wrap(t - (s * D) / SHOTS + 1e-7, D); age < life; age += D) fn(s, age);
        }

        public override void draw(Painter p, double t, Opts o)
        {
            int[] F = fit(o.colors("palette"), 9), B = fit(o.colors("brass"), 4), SM = fit(o.colors("smoke"), 7);
            double S = o.num("seed"), D = META.duration, H = o.num("height");
            double MX = 0, MY = -H, top = -META.origin[1] + 1;
            var SP = new[] { F[7], F[6], F[4], F[3] };
            // the latest shot's pop of light, for the smoke it lights up
            double pop = 0;
            shots(t, D, 0.2, (s, age) => pop = Math.Max(pop, exp(-(age + 0.008) / 0.035)));

            // smoke: every shot leaves a few wisps that push forward, slow, swell and rise, piling up into a drifting haze
            var puffs = new List<CloudPuff>();
            shots(t, D, 2.2, (s, age) =>
            {
                for (var j = 0; j < 3; j++)
                {
                    var r = rng(S, s, j, 3);
                    double life = r.range(1.5, 2.2), dl = j * 0.03;
                    if (age < dl || age - dl >= life) continue;
                    double a = age - dl, k = a / life;
                    var port = j == 2;
                    // a push forward that dies fast, then the warm gas lifts it and the air drifts it back over the gun
                    var vx = port ? r.range(-12, 6) : r.range(45, 100) * (1 - j * 0.4);
                    var vy = port ? -r.range(14, 26) : -r.range(4, 16);
                    var x = (port ? -7 : MX + 3) + (vx * (1 - exp(-3.2 * a))) / 3.2 - r.range(3, 7) * a * a + sin(a * 2.1 + r.range(0, TAU)) * a * 2.5;
                    var y = (port ? MY - 2 : MY) + (vy * (1 - exp(-2.4 * a))) / 2.4 - 0.5 * r.range(9, 16) * a * a;
                    var rad = (port ? 1 : 1.2) + r.range(2, 4.5) * (1 - exp(-1.4 * a));
                    if (y - rad < top + 1) continue;
                    var edge = Math.Min(1, (y - rad - top) / 12);
                    puffs.Add(new CloudPuff { x = x, y = y, r = rad, a = Math.Min(1, a * 10) * pow(1 - k, 1.6) * (port ? 0.24 : 0.34) * edge, b = clamp(0.92 - k * 0.6), w = pop * exp(-hypot(x - MX, y - MY) / 9) });
                }
            });
            cloud(p, puffs, SM, new[] { SM[0], mix(F[1], SM[1], 0.5), mix(F[2], SM[2], 0.4), F[3], F[4], F[5], F[7] }, dens: 1.4, max: 0.7, lit: 1.3);

            // casings: thrown up and back out of the ejection port, tumbling, bouncing on the floor, then lying a moment
            shots(t, D, D, (s, age) =>
            {
                var r = rng(S, s, 7);
                var k = casing(-7, MY - 1, -r.range(18, 48), -r.range(85, 135), r.sign() * r.range(20, 32), age, 850, -0.5, 0.42, r.range(0, TAU));
                drawCasing(p, k, B, clamp((D - age) / 0.25));
            });

            // the flash: a hero frame with a white core, then a cooler, smaller one; every shot its own shape
            shots(t, D, 2 * F1, (s, age) =>
            {
                var r = rng(S, s);
                var f = age < F1 ? 1 : 2;
                var tilt = r.range(-0.06, 0.06);
                var L = flashShape(r, f, size: r.range(0.95, 1.2), spike0: 12, spike1: 21, diag0: 6, diag1: 11, cross0: 4, cross1: 7.5, back0: 2.5, back1: 5);
                var C = f == 1 ? new[] { WHITE, F[7], F[6], F[3] } : new[] { F[7], F[6], F[4], F[2] };
                flash(p, MX, MY, tilt, L, C, s * 7 + f);
            });

            // sparks and unburnt grains spat forward with each shot, dropping as they slow
            shots(t, D, 0.3, (s, age) =>
            {
                for (var j = 0; j < 5; j++)
                {
                    var r = rng(S, s, j, 11);
                    var life = r.range(0.05, 0.16) * (j > 2 ? 1.8 : 1);
                    if (age >= life) continue;
                    double a = r.range(-0.3, 0.3), sp = r.range(170, 380) * (j > 2 ? 0.5 : 1);
                    var (x, y) = fly(MX + 2, MY, cos(a) * sp, sin(a) * sp, age, 420, 2.2);
                    var (vx, vy) = flyV(cos(a) * sp, sin(a) * sp, age, 420, 2.2);
                    if (j > 2) p.px(x, y, age / life < 0.5 ? F[6] : F[4]);
                    else spark(p, x, y, vx, vy, 1 - age / life, SP, 0.45, 0.011);
                }
            });

            // light: a hot pop at the muzzle on every shot, the floor and smoke catching it
            shots(t, D, 0.15, (s, age) =>
            {
                var k = exp(-(age + 0.008) / 0.03);
                p.glow(MX + 4, MY, 26, F[4], 0.8 * k);
                p.glow(MX + 2, MY, 7, WHITE, 0.45 * k);
                p.glow(MX + 2, 0, 12, F[4], 0.16 * k);
            });
        }
    }
}
