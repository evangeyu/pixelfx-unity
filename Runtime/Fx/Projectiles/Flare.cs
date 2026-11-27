// The spark, star and light recipes are adapted from Sprite Fusion's open-source explosion and sparkle
// (https://www.spritefusion.com/pixel-art-vfx/explosion), MIT License, Copyright (c) 2026 Hugo Duprez.
// port-of: src/fx/projectiles/flare.js@12e06947eed1751bdc0efd88e6b849b5f04d4e31
using System;
using System.Collections.Generic;
using static PixelFx.Px;
using static PixelFx.Effects.ProjectilesLib;

namespace PixelFx.Effects
{
    public sealed class Flare : Effect
    {
        public const string ID = "projectiles/flare";

        private static readonly Meta META = new Meta
        {
            name = "Signal flare",
            desc = "A signal flare streaks up off the ground trailing sparks and smoke, bursts, and hangs as a pulsing red star that drips sparks under its own red-lit smoke, then gutters out.",
            tags = new[] { "projectile", "flare", "signal", "fire", "smoke", "light", "one-shot" },
            size = new double[] { 152, 232 },
            origin = new double[] { 76, 226 },
            duration = 5,
            loop = false,
            fps = 30,
            bg = "sky",
            options = new Opts
            {
                ["palette"] = new[] { "#2a0610", "#5c0d1c", "#9a1428", "#d8243a", "#ff4d5e", "#ff8a94", "#ffd0d4", "#ffffff" },
                ["smoke"] = new[] { "#1e1a26", "#2e2938", "#433d4d", "#5b5466", "#77707f", "#958e9c", "#b3acb9" },
                ["height"] = 150.0,
                ["seed"] = 2.0,
            },
        };

        public override Meta meta => META;

        private const double RISE = 0.85, BURN = 3.1;

        private int[] C, SM, WR;
        private double H;
        private Rng R;
        private Particles ps;
        private Smoke smoke;
        private Lights lights;
        private double t, emit, drip;
        private bool burst;

        // the rise: fast off the ground, slowing to the top; then the star hangs, sways and sinks slowly
        private (double x, double y) riseAt(double t) => (sin(t * 3) * 2 * (t / RISE), -H * ease.outCubic(clamp(t / RISE)));

        private (double x, double y) starAt(double t)
        {
            var u = t - RISE;
            return (sin(u * 1.6) * 3 + riseAt(RISE).x, -H + u * 9 + sin(u * 2.3) * 1.5);
        }

        public override void create(Opts o)
        {
            C = fit(o.colors("palette"), 8);
            SM = fit(o.colors("smoke"), 7);
            H = o.num("height");
            R = new Rng(o.num("seed"));
            ps = new Particles(new ParticlesOpts { rng = R, ground = _ => 0, sparks = new[] { WHITE, C[6], C[4], C[2] } });
            smoke = new Smoke(R);
            lights = new Lights();
            WR = new[] { C[0], C[1], mix(C[2], SM[2], 0.45), mix(C[3], SM[3], 0.35), C[4], C[5], C[6] };
            t = 0;
            burst = false;
            emit = 0;
            drip = 0;
            lights.add(0, -3, 26, C[4], 0.8, 0.25);
            for (var i = 0; i < 5; i++) smoke.add(new Smoke.Puff { x = R.range(-3, 3), y = -2, vx = R.range(-25, 25), vy = -R.range(5, 20), r0 = 2, r1 = R.range(4, 6), life = R.range(1, 1.6), a = 0.5, warm = 0.8, rise = 6 });
        }

        public override void update(double dt, Opts o)
        {
            t += dt;
            if (t < RISE)
            {
                var (x, y) = riseAt(t);
                var (px, py) = riseAt(Math.Max(0, t - dt));
                for (emit += hypot(x - px, y - py) / 1.5; emit > 1; emit--)
                    smoke.add(new Smoke.Puff { x = x + R.range(-0.6, 0.6), y = y + 4, vx = R.range(-6, 6), vy = R.range(0, 8), r0 = 1.3, r1 = R.range(3, 4.8), life = R.range(1.4, 2.1), a = 0.5, b = 0.95, warm = 0.9, rise = 3, drag = 2, grow = 1.4 });
                if (R.chance(0.5)) ps.spawn(P.SPARK, x, y + 3, R.range(-40, 40), R.range(20, 90), R.range(0.2, 0.45));
            }
            else if (!burst)
            {
                burst = true;
                var (x, y) = starAt(t);
                lights.add(x, y, 64, C[4], 0.9, 0.5);
                lights.add(x, y, 24, WHITE, 0.8, 0.12);
                for (var i = 0; i < 30; i++)
                {
                    double a = R.range(0, TAU), sp = R.range(70, 190);
                    ps.spawn(P.SPARK, x, y, cos(a) * sp, sin(a) * sp - 30, R.range(0.25, 0.7));
                }
                for (var i = 0; i < 10; i++) smoke.add(new Smoke.Puff { x = x + R.range(-3, 3), y = y + R.range(-3, 3), vx = R.range(-40, 40), vy = R.range(-40, 10), r0 = 2.5, r1 = R.range(6, 9), life = R.range(1.6, 2.4), a = 0.55, warm = 1, rise = 10, drag = 2.5 });
            }
            else if (t < RISE + BURN)
            {
                // the star burns: sparks drip off it, smoke boils up off it into a plume it lights from below
                var (x, y) = starAt(t);
                double k = (t - RISE) / BURN, power = 1 - smooth(0.75, 1, k);
                for (drip += dt * 26 * power; drip > 1; drip--) ps.spawn(P.SPARK, x + R.range(-1.5, 1.5), y + 2, R.range(-30, 30), R.range(10, 60), R.range(0.35, 0.8));
                if (R.chance(dt * 18 * power)) smoke.add(new Smoke.Puff { x = x + R.range(-1.5, 1.5), y = y - 2, vx = R.range(-8, 8), vy = -R.range(15, 30), r0 = 2, r1 = R.range(6, 10), life = R.range(1.6, 2.4) * (1 - 0.4 * k), a = 0.5, b = 0.85, warm = 1, rise = 14, drag = 1.6, grow = 1.2 });
            }
            ps.update(dt);
            smoke.update(dt);
            lights.update(dt);
        }

        public override void draw(Painter p, double tt, Opts o)
        {
            // the smoke lit red by the star, more the closer and the brighter it burns
            var list = smoke.puffs();
            var lit = t > RISE && t < RISE + BURN ? 1 - smooth(0.75, 1, (t - RISE) / BURN) : 0;
            if (lit > 0)
            {
                var (sx, sy) = starAt(t);
                foreach (var q in list) q.w = Math.Max(q.w, lit * exp(-hypot(q.x - sx, q.y - sy) / 26));
            }
            cloud(p, list, SM, WR, dens: 1.4, max: 0.8, lit: 1.3);
            ps.draw(p);
            if (t < RISE)
            {
                // the rising flare: a white-hot head, a short red flame under it
                var (x, y) = riseAt(t);
                p.line(x, y + 1, x, y + 5, colorFn(u => u < 0.3 ? C[6] : u < 0.7 ? C[4] : C[3]));
                p.px(x, y, WHITE);
                p.px(x, y - 1, C[6]);
                p.glow(x, y, 14, C[4], 0.6);
                p.glow(x, y, 4, WHITE, 0.4);
            }
            else if (t < RISE + BURN)
            {
                var (x, y) = starAt(t);
                double u = t - RISE, k = u / BURN, fr = Math.Floor(t * 30);
                double fl = 0.8 + 0.2 * rand(fr, 3) + 0.08 * sin(u * 19), die = 1 - smooth(0.78, 1, k);
                // the burst: a flash of white and rays for a moment
                if (u < 0.25)
                {
                    var e = u / 0.25;
                    flare(p, x, y, 22 * (1 - e) + 3, 1 - e, C);
                    if (e < 0.25) p.circle(x, y, 5 * (1 - e * 3) + 1, WHITE);
                }
                // the star: a hot ball with a long cross of light that pulses, guttering at the end
                var r = (2 + 0.6 * fl) * (0.4 + 0.6 * die);
                p.circle(x, y, r + 1.2, C[3]);
                p.circle(x, y, r, die > 0.4 ? C[5] : C[4]);
                if (die > 0.25) p.circle(x - 0.3, y - 0.3, r * 0.55, die > 0.6 ? WHITE : C[6]);
                if (die > 0.15 && rand(fr, 9) > 0.15) sparkle(p, x, y, round((5 + 3 * fl) * die), C[6], C[4], 0.5 * die);
                p.glow(x, y, 70 * (0.6 + 0.4 * die), C[3], 0.55 * fl * die);
                p.glow(x, y, 22, C[4], 0.5 * fl * die);
                p.glow(x, y, 6, WHITE, 0.35 * die);
            }
            lights.draw(p);
        }
    }
}
