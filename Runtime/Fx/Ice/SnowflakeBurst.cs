// The pop recipe (a gathering, a white flash with a ring and flares, twinkling motes that linger and fade) is
// adapted from Sprite Fusion's open-source sparkle (https://www.spritefusion.com/pixel-art-vfx/sparkle),
// MIT License, Copyright (c) 2026 Hugo Duprez.
// port-of: src/fx/ice/snowflake-burst.js@26d60c74a7b850479cca215709d76e5c1514dc55
using System;
using System.Collections.Generic;
using static PixelFx.Px;
using static PixelFx.Effects.IceLib;

namespace PixelFx.Effects
{
    public sealed class SnowflakeBurst : Effect
    {
        public const string ID = "ice/snowflake-burst";

        private static readonly Meta META = new Meta
        {
            name = "Snowflake burst",
            desc = "A cold pop: frost gathers and flashes white in a ring, then crisp six-armed snowflakes spin out, slow, twinkle and drift down to settle and melt.",
            tags = new[] { "ice", "snow", "snowflake", "burst", "magic", "one-shot" },
            size = new double[] { 140, 120 },
            origin = new double[] { 70, 106 },
            duration = 3.2,
            loop = false,
            fps = 30,
            bg = "ground",
            options = new Opts { ["palette"] = new[] { "#151a3d", "#212f6b", "#2c58aa", "#3a8bd8", "#62c8f4", "#a6ecff", "#dcfbff", "#ffffff" }, ["count"] = 9.0, ["seed"] = 8.0 },
        };

        public override Meta meta => META;

        private const double POP = 0.16, CY = -48;
        private static readonly int[] SIZES = { 2, 0, 1, 0, 2, 0, 1, 0, 1 };

        private sealed class Flake
        {
            public double x, y, vx, vy, r, rot, w0, w1;
            public FlakeDesign d;
            public double life, age, ph, tw, tw0;
            public bool rest, popped;
        }

        private int[] C;
        private Rng R;
        private Particles ps;
        private Lights lights;
        private readonly List<Flake> flakes = new List<Flake>();
        private double t;
        private bool popped;

        public override void create(Opts o)
        {
            C = fit(o.colors("palette"), 8);
            R = new Rng(o.num("seed"));
            Func<double, double> floor = _ => 0;
            ps = new Particles(new ParticlesOpts { rng = R, ground = floor, sparks = new[] { C[7], C[6], C[5], C[4] }, haze = C[5] });
            lights = new Lights();
            // the flakes: two big, a few middling, the rest small; small ones fly further
            flakes.Clear();
            var count = o.num("count");
            for (var i = 0; i < count; i++)
            {
                var z = SIZES[i % SIZES.Length];
                var r = z == 2 ? R.range(9.5, 11.5) : z == 1 ? R.range(6, 7.5) : R.range(3, 4.5);
                double a = (i / count) * TAU + R.range(-0.3, 0.3) + 0.4, sp = R.range(80, 120) * (1.4 - r / 14);
                flakes.Add(new Flake
                {
                    x = 0, y = CY, vx = cos(a) * sp, vy = sin(a) * sp * 0.85 - 20, r = r, rot = R.range(0, TAU), w0 = R.sign() * R.range(7, 12), w1 = R.sign() * R.range(0.4, 1),
                    d = flakeDesign(R), life = R.range(2.1, 2.8), age = 0, ph = R.range(0, TAU), tw = R.range(0.5, 0.85), tw0 = R.range(0.15, 0.6), rest = false, popped = false,
                });
            }
            t = 0;
            popped = false;
        }

        private static double sz(Flake f) => f.r * Math.Min(1, ease.outBack(clamp(f.age / 0.18), 2)) * Math.Min(1, (f.life - f.age) / 0.35);

        public override void update(double dt, Opts o)
        {
            t += dt;
            // the cold gathers: streaks of frost spiral in, snow motes drift in
            if (t < POP - 0.03 && R.chance(0.8))
            {
                double a = R.range(0, TAU), D = R.range(22, 44), T = R.range(0.12, 0.16), v = (D * 3) / (exp(3 * T) - 1);
                ps.spawn(P.STREAK, cos(a) * D, CY + sin(a) * D, -cos(a) * v, -sin(a) * v, T, R.chance(0.5) ? C[6] : C[5]);
            }
            if (!popped && t >= POP)
            {
                popped = true;
                lights.add(0, CY, 44, WHITE, 0.8, 0.1);
                lights.add(0, CY, 72, C[4], 0.5, 0.6);
                // frost thrown out: streaking motes, snow, glints that come and go round it
                for (var i = 0; i < 22; i++)
                {
                    double a = R.range(0, TAU), sp = R.range(80, 150);
                    ps.spawn(P.MOTE, 0, CY, cos(a) * sp, sin(a) * sp, R.range(0.25, 0.5), R.chance(0.5) ? C[6] : C[5], R.range(0.6, 1));
                }
                for (var i = 0; i < 18; i++)
                {
                    double a = R.range(-Math.PI, 0.2), sp = R.range(30, 110);
                    ps.spawn(P.FLAKE, 0, CY, cos(a) * sp, sin(a) * sp, R.range(1, 1.6), R.chance(0.6) ? WHITE : C[6], R.range(0.5, 1.5));
                }
                for (var i = 0; i < 12; i++)
                {
                    double a = R.range(0, TAU), d = R.range(10, 44);
                    ps.spawn(P.STAR, cos(a) * d, CY + sin(a) * d * 0.85, 0, R.range(2, 6), R.range(0.3, 0.6), R.chance(0.5) ? WHITE : C[6], R.range(0.8, 2.2), R.range(0.08, 1.6));
                }
            }
            if (popped)
                foreach (var f in flakes)
                {
                    f.age += dt;
                    if (f.age >= f.life) continue;
                    if (!f.rest)
                    {
                        f.vx -= f.vx * 2.8 * dt;
                        f.vy -= f.vy * 2.8 * dt - 26 * dt;
                        f.x += f.vx * dt + sin(t * 1.8 + f.ph) * 5 * dt;
                        f.y += f.vy * dt;
                        f.rot += (f.w1 + (f.w0 - f.w1) * exp(-f.age * 2.5)) * dt;
                        // it settles on the floor, flat and still, and melts there
                        if (f.y > -sz(f) * 0.3)
                        {
                            f.rest = true;
                            f.y = -1;
                            f.life = Math.Min(f.life, f.age + 0.6);
                        }
                    }
                    // a melted or spent flake goes out with a glint or two
                    if (!f.popped && f.life - f.age < 0.1)
                    {
                        f.popped = true;
                        for (var i = 0; i < 2; i++) ps.spawn(P.STAR, f.x + R.range(-2, 2), f.y + R.range(-2, 2), R.range(-6, 6), -R.range(2, 8), R.range(0.2, 0.4), R.chance(0.5) ? WHITE : C[6], R.range(0.8, 1.6));
                    }
                }
            ps.update(dt);
            lights.update(dt);
            endBy(t, META.duration, ps);
        }

        public override void draw(Painter p, double tt, Opts o)
        {
            // the gathering: a tiny flake spins up at the heart, faster and brighter
            if (t < POP)
            {
                var k = t / POP;
                snowflake(p, 0, CY, 1 + 3.2 * k * k, t * 20, flakes[0].d, C, hot: k);
                p.glow(0, CY, 8 + 14 * k, C[5], 0.3 + 0.4 * k);
            }
            // the pop: a white flash, a flare and a ring of frost running out
            var q = t - POP;
            if (q >= 0 && q < 0.4)
            {
                if (q < 0.07) p.circle(0, CY, 6 * (1 - q / 0.07) + 1, WHITE);
                flare(p, 0, CY, 28 * pow(Math.Max(0, 1 - q / 0.26), 1.5), 1 - q / 0.26, C);
                double e = ease.outCubic(q / 0.4), r = 5 + 34 * e;
                p.ring(0, CY, r, Math.Max(1, 2.4 * (1 - e)), q < 0.08 ? WHITE : q < 0.2 ? C[6] : C[5], 1.15 - e);
                p.glowRing(0, CY, r, 5, C[5], 0.4 * (1 - e));
            }
            // the cold light left where it burst, fading
            if (popped) p.glow(0, CY, 46, C[4], 0.3 * (1 - smooth(POP, POP + 1.6, t)));
            // the flakes: spinning out, twinkling now and then, landing and melting
            foreach (var f in flakes)
            {
                if (!popped || f.age >= f.life) continue;
                double r = sz(f), tw = pow(Math.Max(0, sin(((f.age - f.tw0) / f.tw) * TAU)), 8) * (f.age > f.tw0 ? 1 : 0);
                if (f.rest)
                {
                    // lying on the floor: flattened to a sparkling smear that shrinks away
                    var L = Math.Max(1, round(r * 1.2 * ((f.life - f.age) / 0.6)));
                    for (var i = -L; i <= L; i++) p.px(f.x + i, -1, Math.Abs(i) == L ? C[5] : i == 0 ? WHITE : C[6]);
                    p.glow(f.x, -1, 3 + L, C[4], 0.3);
                    continue;
                }
                snowflake(p, f.x, f.y, r, f.rot, f.d, C, hot: Math.Max(tw, 1 - clamp(f.age / 0.12)));
                p.glow(f.x, f.y, 6 + r * 1.4, C[4], 0.12);
                if (tw > 0.5) flare(p, f.x, f.y, (3 + r * 0.7) * tw, tw, C);
            }
            ps.draw(p);
            lights.draw(p);
        }
    }
}
