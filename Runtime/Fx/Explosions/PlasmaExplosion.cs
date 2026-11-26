// The release (flash, rings, flare, light) and the arcs are adapted from Sprite Fusion's open-source energy
// (https://www.spritefusion.com/pixel-art-vfx/energy), MIT License, Copyright (c) 2026 Hugo Duprez.
// port-of: src/fx/explosions/plasma-explosion.js@5ab1c800b2a6785f63d41e6e5a1c8bb7d075dfef
using System;
using System.Collections.Generic;
using static PixelFx.Px;
using static PixelFx.Effects.ExplosionsLib;

namespace PixelFx.Effects
{
    public sealed class PlasmaExplosion : Effect
    {
        public const string ID = "explosions/plasma-explosion";

        private static readonly Meta META = new Meta
        {
            name = "Plasma explosion",
            desc = "A blue-violet energy blast with no smoke: a white flash, a ball of plasma swelling into a thinning shell, shock rings in and out of depth, lightning arcs crackling off it.",
            tags = new[] { "explosion", "plasma", "energy", "electric", "magic", "sci-fi", "one-shot" },
            size = new double[] { 224, 200 },
            origin = new double[] { 112, 100 },
            duration = 1.7,
            loop = false,
            fps = 30,
            bg = "dark",
            options = new Opts
            {
                ["palette"] = new[] { "#0a0828", "#1a1c6e", "#2c3cc0", "#4a7cf0", "#7cc0ff", "#c8ecff", "#ffffff" },
                ["accent"] = new[] { "#1c0a30", "#4a1a8c", "#8a3ce0", "#c48cff", "#f0d8ff" },
                ["seed"] = 7.0,
            },
        };

        public override Meta meta => META;

        private const double BALL = 0.55;

        private int[] C, Vc;
        private Rng R;
        private Particles ps;
        private Lights lights;
        private double t, seed;

        public override void create(Opts o)
        {
            C = fit(o.colors("palette"), 7);
            Vc = fit(o.colors("accent"), 5);
            seed = o.num("seed");
            R = new Rng(seed);
            ps = new Particles(new ParticlesOpts { rng = R, sparks = new[] { C[6], C[5], C[4], Vc[3] } });
            lights = new Lights();
            lights.add(0, 0, 96, C[4], 1, 0.6);
            lights.add(0, 0, 40, WHITE, 0.9, 0.1);
            lights.add(0, 0, 70, Vc[2], 0.5, 1.1);
            for (var i = 0; i < 46; i++)
            {
                double a = R.range(0, TAU), sp = R.range(140, 360);
                ps.spawn(P.MOTE, Math.Cos(a) * 4, Math.Sin(a) * 4, Math.Cos(a) * sp, Math.Sin(a) * sp, R.range(0.2, 0.42), R.pick(new[] { C[6], C[5], C[4], Vc[3] }), R.range(0.7, 1.1));
            }
            for (var i = 0; i < 26; i++)
            {
                double a = R.range(0, TAU), sp = R.range(40, 140);
                ps.spawn(P.FLAKE, Math.Cos(a) * 10, Math.Sin(a) * 10, Math.Cos(a) * sp, Math.Sin(a) * sp, R.range(0.8, 1.5), R.pick(new[] { C[5], Vc[3], Vc[4] }), R.range(0.6, 1.6));
            }
            t = 0;
        }

        public override void update(double dt, Opts o)
        {
            t += dt;
            // the shell sheds sparkles and motes as it thins
            if (t > 0.12 && t < 0.9 && R.chance(30 * dt))
            {
                double a = R.range(0, TAU), r = shell(t);
                ps.spawn(P.STAR, Math.Cos(a) * r, Math.Sin(a) * r, Math.Cos(a) * R.range(10, 40), Math.Sin(a) * R.range(10, 40), R.range(0.3, 0.6), R.chance(0.5) ? C[5] : Vc[4], R.range(0.5, 1.8));
            }
            ps.update(dt);
            cull(ps, -META.origin[0] + 3, -META.origin[1] + 3, META.size[0] - META.origin[0] - 3, META.size[1] - META.origin[1] - 3);
            lights.update(dt);
        }

        // the tilted ring's far half, behind the ball
        public override void drawBack(Painter p, double tt, Opts o) => tilted(p, t, C, Vc, true);

        public override void draw(Painter p, double tt, Opts o)
        {
            // the ball: a white heart, cyan and blue bands, a violet rim boiling at the edge; it swells, then hollows out
            if (t < BALL)
            {
                double u = t / BALL, r = shell(t), hollow = smooth(0.35, 1, u), boil = Math.Floor(t * 20);
                p.shade(-r - 3, -r - 3, r + 3, r + 3, (x, y, out_) =>
                {
                    double d = hypot(x, y), a = Math.Atan2(y, x), edge = r * (1 + 0.1 * noise(a * 3 + boil * 0.7, 3));
                    if (d > edge) return 0;
                    var v = d / edge;
                    if (v < hollow * 0.92) return 0;
                    // turbulent bands swirling round the heart, and bright filaments twisting through them
                    double n = noise(a * 4 + d * 0.25 + boil * 0.5, 5), w = v + n * 0.14;
                    var fil = Math.Abs(Math.Sin(a * 5 + d * 0.32 - t * 14 + n * 2.5)) < 0.1;
                    out_.k = 0.25 * (1 - u);
                    if (v > 0.9) return Vc[2];
                    if (fil && v > 0.3) return u < 0.5 ? WHITE : C[5];
                    return w < 0.32 - u * 0.25 ? WHITE : w < 0.52 ? C[5] : w < 0.72 ? C[4] : w < 0.86 ? (u < 0.5 ? C[3] : Vc[3]) : Vc[2];
                });
                p.glow(0, 0, r * 1.6 + 6, C[4], 0.6 * (1 - u));
            }
            if (t < 0.07) p.circle(0, 0, 9 - t * 60, WHITE);
            if (t < 0.25) flare(p, 0, 0, 52 * Math.Pow(1 - t / 0.25, 1.3), 1 - t / 0.25, C);
            // shock rings: a fast bright one, a slower violet one
            var u1 = t / 0.42;
            if (u1 < 1)
            {
                p.ring(0, 0, 8 + 84 * ease.outCubic(u1), Math.Max(1, 3 * (1 - u1)), u1 < 0.25 ? WHITE : C[5], 1.15 - u1);
                p.glowRing(0, 0, 8 + 84 * ease.outCubic(u1), 5, C[4], 0.35 * (1 - u1));
            }
            var u2 = (t - 0.06) / 0.6;
            if (u2 > 0 && u2 < 1) p.ring(0, 0, 6 + 60 * ease.outCubic(u2), Math.Max(1, 2 * (1 - u2)), Vc[3], 1.1 - u2);
            // arcs: lightning crackling out of the heart, re-struck every few frames, shorter as the charge runs out
            double left = 1 - smooth(0.15, 0.85, t), strike = Math.Floor(t * 18);
            if (left > 0)
            {
                var r = rng(seed, strike, 17);
                var n = 2 + round(4 * left);
                for (var i = 0; i < n; i++)
                {
                    double a = r.range(0, TAU), L = r.range(26, 58) * (0.45 + 0.55 * left);
                    var path = bolt(r, 0, 0, Math.Cos(a) * L, Math.Sin(a) * L, jag: 0.28, depth: 4);
                    arc(p, path, C, Vc, 0.8 * left);
                    if (r.chance(0.5))
                        foreach (var f in forks(r, path, count: 1, len: 14, jag: 0.35)) arc(p, f, C, Vc, 0.5 * left);
                }
                // and little arcs crawling over the shell
                var rs = shell(t);
                for (var i = 0; i < 3; i++)
                {
                    double a = r.range(0, TAU), b = a + r.range(0.3, 0.6);
                    arc(p, bolt(r, Math.Cos(a) * rs, Math.Sin(a) * rs, Math.Cos(b) * rs, Math.Sin(b) * rs, jag: 0.4, depth: 3), C, Vc, 0.6 * left);
                }
            }
            tilted(p, t, C, Vc, false);
            ps.draw(p);
            lights.draw(p);
        }

        // the ball's radius: punched out fast, then easing
        private static double shell(double t) => 5 + 30 * ease.outCubic(clamp(t / BALL));

        // a ring on a tilted plane racing out round the blast: far half behind, near half in front
        private static void tilted(Painter p, double t, int[] C, int[] V, bool back)
        {
            var u = (t - 0.03) / 0.5;
            if (u <= 0 || u >= 1) return;
            band(p, 0, 4, 12 + 86 * ease.outCubic(u), 0.28, Math.Max(1, 4 * (1 - u)), 1.15 - u, new[] { V[1], V[2], C[4], C[5] }, g => (Math.Sin(g) < 0) == back, u < 0.15);
        }

        // one arc: a soft glow along it, a cyan halo line, a white core
        private static void arc(Painter p, IReadOnlyList<double[]> path, int[] C, int[] V, double k)
        {
            if (k <= 0.05) return;
            for (var i = 1; i < path.Count; i++)
            {
                double ax = path[i - 1][0], ay = path[i - 1][1], bx = path[i][0], by = path[i][1];
                p.glowLine(ax, ay, bx, by, 5, V[2], 0.18 * k);
                p.line(ax + 1, ay, bx + 1, by, C[4], k * 0.8);
                p.line(ax, ay, bx, by, i < path.Count * 0.6 ? WHITE : C[5], Math.Min(1, k * 1.4));
            }
        }
    }
}
