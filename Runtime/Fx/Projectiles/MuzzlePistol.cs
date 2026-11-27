// The flash lobes, spark, smoke and casing recipes are adapted from Sprite Fusion's open-source
// muzzle-flash (https://www.spritefusion.com/pixel-art-vfx/muzzle-flash), MIT License, Copyright (c) 2026 Hugo Duprez.
// port-of: src/fx/projectiles/muzzle-pistol.js@44e57bc92b0f17d9f74c16f68ff10c6baa6f7fce
using System;
using System.Collections.Generic;
using static PixelFx.Px;
using static PixelFx.Effects.ProjectilesLib;

namespace PixelFx.Effects
{
    public sealed class MuzzlePistol : Effect
    {
        public const string ID = "projectiles/muzzle-pistol";

        private static readonly Meta META = new Meta
        {
            name = "Pistol shot",
            desc = "One pistol shot from a muzzle `height` px above the floor (the origin): a spiky white-cored flash, sparks, a curl of smoke hooking up and back, a casing that bounces and settles.",
            tags = new[] { "projectile", "muzzle", "gun", "pistol", "flash", "smoke", "casing", "directional", "one-shot" },
            size = new double[] { 96, 72 },
            origin = new double[] { 44, 66 },
            duration = 1.8,
            loop = false,
            fps = 30,
            bg = "ground",
            options = new Opts
            {
                ["palette"] = new[] { "#4a1712", "#8a1f17", "#c9281f", "#f2561d", "#ff8a2a", "#ffc23d", "#ffe26b", "#fff3a6", "#ffffff" },
                ["brass"] = new[] { "#4a2e10", "#8c5c1c", "#d9a441", "#ffe39a" },
                ["smoke"] = new[] { "#26222e", "#3b3644", "#544e5e", "#6f6979", "#8c8596", "#aca5b5", "#cbc4d2" },
                ["height"] = 26.0,
                ["seed"] = 3.0,
            },
        };

        public override Meta meta => META;

        private const double F1 = 1.0 / 30;

        private int[] F, B, SM, WR;
        private double MY;
        private Particles ps;
        private Smoke smoke;
        private int shapeSeed;
        private double tilt;
        private double shellVx, shellVy, shellVa, shellA0;
        private double t;

        public override void create(Opts o)
        {
            F = fit(o.colors("palette"), 9);
            B = fit(o.colors("brass"), 4);
            SM = fit(o.colors("smoke"), 7);
            var H = o.num("height");
            MY = -H;
            var R = new Rng(o.num("seed"));
            ps = new Particles(new ParticlesOpts { rng = R, ground = _ => 0, sparks = new[] { F[7], F[6], F[4], F[3] } });
            smoke = new Smoke(R);
            // the flash's shape, fixed for this shot
            shapeSeed = R.Int(0, 1e6);
            tilt = R.range(-0.05, 0.05);
            // sparks spat forward, a few grains of unburnt powder that drop
            for (var i = 0; i < 6; i++)
            {
                double a = R.range(-0.3, 0.3), sp = R.range(180, 400);
                ps.spawn(P.SPARK, 3, MY, cos(a) * sp, sin(a) * sp, R.range(0.06, 0.16));
            }
            for (var i = 0; i < 5; i++)
            {
                double a = R.range(-0.35, 0.25), sp = R.range(60, 160);
                ps.spawn(P.EMBER, 3, MY, cos(a) * sp, sin(a) * sp, R.range(0.25, 0.5), F[5]);
            }
            // a puff of gas forward, then a chain of wisps that push out, slow and curl up and back over the muzzle
            for (var i = 0; i < 3; i++) smoke.add(new Smoke.Puff { x = 3, y = MY, vx = R.range(70, 120), vy = R.range(-12, 6), r0 = 1.6, r1 = R.range(4.5, 6), life = R.range(0.8, 1.05), a = 0.55, drag = 3.5, rise = 10, warm = 0.9, delay = i * 0.012 });
            for (var i = 0; i < 14; i++)
            {
                var k = i / 13.0;
                smoke.add(new Smoke.Puff { x = 2, y = MY, vx = 115 - 75 * k + R.range(-12, 12), vy = -6 - 10 * k + R.range(-5, 5), r0 = 1.4, r1 = (3.6 + k * 2.6) * R.range(0.75, 1.25), life = 1.15 + k * 0.3, a = 0.62, b = R.range(0.85, 1), drag = 2.2, rise = 6, curl = -4.4 + k * 1.8 + R.range(-0.5, 0.5), grow = 1.6, warm = 0.7, delay = 0.02 + i * 0.022 });
            }
            smoke.add(new Smoke.Puff { x = -7, y = MY - 2, vx = -6, vy = -18, r0 = 1.2, r1 = 4, life = 1.05, a = 0.4, rise = 8, delay = 0.03 });
            shellVx = -R.range(25, 45);
            shellVy = -R.range(95, 130);
            shellVa = R.sign() * R.range(22, 32);
            shellA0 = R.range(0, 6.28);
            WR = new[] { SM[0], mix(F[1], SM[1], 0.5), mix(F[2], SM[2], 0.4), F[3], F[4], F[5], F[7] };
            t = 0;
        }

        public override void update(double dt, Opts o)
        {
            t += dt;
            ps.update(dt);
            smoke.update(dt);
        }

        public override void draw(Painter p, double tt, Opts o)
        {
            var pop = exp(-(t + 0.008) / 0.035);
            var list = smoke.puffs();
            foreach (var q in list) q.w *= 0.4 + pop;
            cloud(p, list, SM, WR, dens: 1.5, max: 0.8, lit: 1.4);
            // the casing: out of the port, up and back, tumbling, a bounce or two, then it lies there and fades
            if (t < META.duration) drawCasing(p, casing(-7, MY - 1, shellVx, shellVy, shellVa, t, 850, -0.5, 0.42, shellA0), B, Math.Min(1, (META.duration - 0.05 - t) / 0.3));
            // the flash: the hero frame with a white core, then one cooler, smaller frame
            if (t < 2 * F1)
            {
                var f = t < F1 ? 1 : 2;
                var L = flashShape(rng(shapeSeed), f, size: 1.15, spike0: 15, spike1: 22, diag0: 7, diag1: 12, cross0: 4.5, cross1: 8, back0: 3, back1: 5.5);
                flash(p, 0, MY, tilt, L, f == 1 ? new[] { WHITE, F[7], F[6], F[3] } : new[] { F[7], F[6], F[4], F[2] }, f + o.num("seed"));
            }
            ps.draw(p);
            // light: the pop, its warm pool, a touch on the floor below
            p.glow(4, MY, 30, F[4], 0.85 * pop);
            p.glow(2, MY, 8, WHITE, 0.5 * pop);
            p.glow(4, 0, 16, F[4], 0.2 * pop);
        }
    }
}
