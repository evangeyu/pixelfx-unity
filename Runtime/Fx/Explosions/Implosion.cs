// The gathering streaks, the pulse rings and the release (cross flare, rings, light) are adapted from Sprite Fusion's
// open-source energy charge (https://www.spritefusion.com/pixel-art-vfx/energy), MIT License, Copyright (c) 2026 Hugo Duprez.
// port-of: src/fx/explosions/implosion.js@a5688ab93bdd3199533cc2f6f1b378f5734eef8d
using System;
using System.Collections.Generic;
using static PixelFx.Px;
using static PixelFx.Effects.ExplosionsLib;

namespace PixelFx.Effects
{
    public sealed class Implosion : Effect
    {
        public const string ID = "explosions/implosion";

        private static readonly Meta META = new Meta
        {
            name = "Implosion",
            desc = "Everything is sucked in: streaks and grit rush inward, rings contract and a dark sphere collapses onto a crushed white point; a beat of stillness, then a sharp pop.",
            tags = new[] { "implosion", "energy", "magic", "collapse", "pop", "one-shot" },
            size = new double[] { 208, 184 },
            origin = new double[] { 104, 92 },
            duration = 1.65,
            loop = false,
            fps = 30,
            bg = "dark",
            options = new Opts { ["palette"] = new[] { "#0a0614", "#1c1236", "#3a2470", "#6a44c0", "#a080f0", "#d8c8ff", "#ffffff" }, ["seed"] = 2.0 },
        };

        public override Meta meta => META;

        private const double SUCK = 0.8, STILL = 1.02;
        private static readonly int VOID = hex("#05040a");

        private sealed class Speck
        {
            public double a, d, t0, T, spin;
            public int c;
        }

        private int[] C;
        private Rng R;
        private Particles ps;
        private Lights lights;
        private Speck[] grit;
        private double[] rays;
        private double t;
        private bool popped;

        public override void create(Opts o)
        {
            C = fit(o.colors("palette"), 7);
            R = new Rng(o.num("seed"));
            ps = new Particles(new ParticlesOpts { rng = R, sparks = new[] { C[6], C[5], C[4], C[3] } });
            lights = new Lights();
            // grit pulled in: specks that spiral toward the middle, faster and faster
            grit = new Speck[70];
            for (var i = 0; i < 70; i++)
            {
                var t0 = R.range(0, 0.4);
                grit[i] = new Speck { a = R.range(0, TAU), d = R.range(40, 86), t0 = t0, T = R.range(0.3, SUCK - 0.04 - t0), spin = R.sign() * R.range(0.6, 1.6), c = R.pick(new[] { C[2], C[3], C[4], hex("#4a4458"), hex("#6e6880") }) };
            }
            rays = new double[4];
            for (var i = 0; i < 4; i++) rays[i] = (i * TAU) / 4 + Math.PI / 4;
            t = 0;
            popped = false;
        }

        public override void update(double dt, Opts o)
        {
            t += dt;
            if (t < SUCK - 0.26)
            {
                // streaks of light rushing in from all round, accelerating, more of them as it goes
                var k = t / SUCK;
                for (var n = 0; n < 1 + Math.Floor(k * 4); n++)
                {
                    if (!R.chance(0.9)) continue;
                    double a = R.range(0, TAU), D = R.range(34, 82) * (1 - 0.3 * k), T = R.range(0.14, 0.24), v = (D * 3) / (exp(3 * T) - 1);
                    ps.spawn(P.STREAK, cos(a) * D, sin(a) * D, -cos(a) * v, -sin(a) * v, T, R.chance(0.5) ? C[5] : C[4]);
                }
                // vapour drawn in along the way
                if (R.chance(14 * dt))
                {
                    double a = R.range(0, TAU), D = R.range(50, 80);
                    ps.spawn(P.VAPOUR, cos(a) * D, sin(a) * D, -cos(a) * 90, -sin(a) * 90, R.range(0.4, 0.6), C[3], R.range(3, 5));
                }
            }
            if (!popped && t >= STILL)
            {
                popped = true;
                lights.add(0, 0, 90, C[4], 1, 0.4);
                lights.add(0, 0, 30, WHITE, 0.9, 0.08);
                for (var i = 0; i < 34; i++)
                {
                    double a = R.range(0, TAU), sp = R.range(120, 330);
                    ps.spawn(R.chance(0.6) ? P.MOTE : P.STAR, 0, 0, cos(a) * sp, sin(a) * sp, R.range(0.2, 0.45), R.pick(new[] { C[6], C[5], C[4] }), R.range(0.8, 1.8));
                }
            }
            ps.update(dt);
            cull(ps, -META.origin[0] + 3, -META.origin[1] + 3, META.size[0] - META.origin[0] - 3, META.size[1] - META.origin[1] - 3);
            lights.update(dt);
        }

        public override void draw(Painter p, double tt, Opts o)
        {
            var k = clamp(t / SUCK);
            if (t < STILL)
            {
                // the void: a dark sphere edged with light, collapsing onto the core
                var vr = 64 * (1 - ease.inCubic(k)) + 3;
                if (k < 1)
                {
                    p.disc(0, 0, vr, VOID, 0.35 + 0.35 * k);
                    p.ring(0, 0, vr + 1, 1, k < 0.5 ? C[3] : C[4], 0.5 + 0.5 * k);
                    p.glowRing(0, 0, vr, 5, C[4], 0.18 + 0.3 * k);
                }
                // rings pulled in after it, one after another, brighter as they go
                for (var i = 0; i < 4; i++)
                {
                    var u = (t - i * 0.17) / 0.34;
                    if (u <= 0 || u >= 1) continue;
                    var r = (70 - i * 8) * (1 - ease.inQuad(u)) + 2;
                    p.ring(0, 0, r, u > 0.7 ? 2 : 1, u > 0.6 ? C[5] : C[3], 0.4 + 0.6 * u);
                }
                // the grit, spiralling in
                foreach (var q in grit)
                {
                    var u = (t - q.t0) / q.T;
                    if (u <= 0 || u >= 1) continue;
                    double d = q.d * (1 - ease.inCubic(u)), a = q.a + q.spin * ease.inQuad(u) * 2, x = cos(a) * d, y = sin(a) * d;
                    double x2 = cos(a - q.spin * 0.1) * (d + 4 * u * u + 0.5), y2 = sin(a - q.spin * 0.1) * (d + 4 * u * u + 0.5);
                    var qc = q.c;
                    p.line(x2, y2, x, y, colorFn(v => v < 0.5 ? mix(qc, VOID, 0.4) : qc));
                }
                // the core: growing hotter as it's crushed, then a white point trembling in the stillness
                var still = t > SUCK;
                double jit = still ? (Math.Floor(t * 40) % 2 != 0 ? 0.5 : -0.5) : 0, cr = still ? 1.6 : 1 + 3.5 * (1 - k) * k * 4;
                p.disc(jit, 0, cr + 3.5, VOID, 0.85);
                p.circle(jit, 0, cr + 1.2, C[4]);
                p.circle(jit, 0, cr, WHITE);
                p.glow(0, 0, 10 + 26 * k, C[4], 0.3 + 0.5 * k);
                if (still) p.glow(0, 0, 8, WHITE, 0.4 + 0.2 * sin(t * 60));
            }
            else
            {
                // the pop: a white point bursting, a cross flare, a fast thin ring and a slower one
                double q = (t - STILL) / 0.5, e = ease.outCubic(clamp(q));
                if (q < 0.08) p.circle(0, 0, 6 * (1 - q / 0.08) + 1, WHITE);
                if (q < 0.35)
                {
                    var L = (1 - q / 0.35) * 34 + 3;
                    foreach (var a in rays)
                        for (double d = 0; d <= L; d += 0.5) p.dot(cos(a) * d, sin(a) * d, d < L * 0.4 ? WHITE : C[5], d < L * 0.7 ? 1 : 1 - (d / L - 0.7) / 0.3);
                    foreach (var a in rays)
                        for (double d = 0; d <= L * 0.45; d += 0.5) p.dot(cos(a + Math.PI / 4) * d, sin(a + Math.PI / 4) * d, C[5], 1 - d / (L * 0.45));
                }
                if (q < 1)
                {
                    p.ring(0, 0, 4 + 74 * e, Math.Max(1, 2.5 * (1 - q)), q < 0.2 ? WHITE : C[5], 1.15 - q);
                    p.ring(0, 0, 2 + 40 * ease.outCubic(clamp(q * 1.4)), 1, C[4], 1 - q);
                }
                if (q < 0.6) sparkle(p, 0, 0, 5 * (1 - q / 0.6), WHITE, C[5], 0.6);
            }
            ps.draw(p);
            lights.draw(p);
        }
    }
}
