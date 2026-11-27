// The crescent recipe is adapted from Sprite Fusion's open-source slash, and the star from his impact
// (https://www.spritefusion.com/pixel-art-vfx), MIT License, Copyright (c) 2026 Hugo Duprez.
// port-of: src/fx/melee/uppercut.js@70c719906577a24a1aeb37278a85cc818d1057af
using System;
using System.Collections.Generic;
using static PixelFx.Px;
using static PixelFx.Effects.MeleeLib;

namespace PixelFx.Effects
{
    public sealed class Uppercut : Effect
    {
        public const string ID = "melee/uppercut";

        private static readonly Meta META = new Meta
        {
            name = "Uppercut",
            desc = "A crescent rises from the floor past the face, and at the top a comic impact star bursts: bold outline, hot core, burst lines, twinkles and sparks.",
            tags = new[] { "melee", "uppercut", "punch", "rising", "launcher", "comic", "combat", "directional", "one-shot" },
            size = new double[] { 132, 128 },
            origin = new double[] { 48, 110 },
            duration = 0.85,
            loop = false,
            fps = 30,
            bg = "ground",
            actor = 2,
            options = new Opts
            {
                ["palette"] = new[] { "#3a1408", "#7a2a10", "#c4501a", "#f08a2a", "#ffc94a", "#fff2a8", "#ffffff" },
                ["outline"] = "#2a0a08",
                ["sparks"] = new[] { "#fff3a6", "#ffe26b", "#ff8a2a", "#f2561d" },
                ["seed"] = 11.0,
            },
        };

        public override Meta meta => META;

        private static readonly Pose FISTS = READY.with(Pose.of("fx", 12, "fy", -25, "bx", 9, "by", -27, "crouch", 3, "lean", 1));
        private static readonly Pose COIL = FISTS.with(Pose.of("crouch", 7, "lean", 3, "fx", 8, "fy", -11, "bx", 8, "by", -27, "ffx", 10, "fbx", -9));
        private static readonly Pose TOP = FISTS.with(Pose.of("x", 1, "y", -11, "crouch", -1, "lean", 2, "fx", 12, "fy", -42, "bx", -6, "by", -21, "ffx", 8, "ffy", -8, "fbx", -3, "fby", -2, "toeB", true, "ghost", 1));
        private static readonly Act ACT = new Act
        {
            target = new TargetSpec { x = 44 },
            poses = new List<Key>
            {
                new Key(-0.42, FISTS),
                new Key(-0.16, COIL),
                new Key(0, COIL.with(Pose.of("crouch", 8))),
                new Key(0.03, FISTS.with(Pose.of("y", -4, "crouch", 1, "lean", 4, "fx", 18, "fy", -27, "bx", -5, "by", -23, "ffx", 9, "fbx", -7, "toeB", true, "ghost", 1)), "snap"),
                new Key(0.076, TOP, "snap"),
                new Key(0.3, TOP.with(Pose.of("y", -13, "ghost", null))),
                new Key(0.56, TOP.with(Pose.of("y", 0, "crouch", 2, "fx", 13, "fy", -31, "ffx", 7, "ffy", -6, "fbx", -5, "fby", -5, "ghost", null)), "in"),
                new Key(0.6, FISTS.with(Pose.of("y", 0, "crouch", 7, "lean", 3, "fx", 12, "fy", -14, "bx", -6, "by", -16, "ffx", 10, "fbx", -9)), "snap"),
                new Key(0.98, FISTS),
            },
            hits = new List<Hit> { new Hit { t = 0.076, stop = 0.13, shake = 0.18, amp = 2, push = -2.6, straw = 18, y = -34 } },
            dust = new List<Dust> { new Dust { t = 0.03, x = 8, n = 6 }, new Dust { t = 0.6, x = 0, n = 6 } },
        };

        public override Act act => ACT;

        private static readonly int DUST = hex("#6a6080");

        private sealed class Burst
        {
            public double a, r0, L;
        }

        private int[] C;
        private int INK;
        private Rng Rg;
        private Particles ps;
        private Lights lights;
        private Swing A;
        private double SX, SY, HIT;
        private List<Spike> spikes;
        private Burst[] bursts;
        private double t;
        private bool hit, kicked;

        public override void create(Opts o)
        {
            C = fit(o.colors("palette"), 7);
            INK = o.color("outline");
            Rg = new Rng(o.num("seed"));
            ps = new Particles(new ParticlesOpts { rng = Rg, ground = _ => 0, sparks = o.colors("sparks") });
            lights = new Lights();
            // up from the floor in front, bowing forward past the face, to the top
            A = new Swing { cx = 8, cy = -25, R = 27, sy = 1, rot = 0, a0 = 1.08, dir = -1, span = 2.5, W = 13, t0 = 0.02, sweep = 0.07, hold = 0.05, trail = 0.22, ramp = C };
            var top = slashEnd(A);
            SX = top.x + 3;
            SY = top.y - 5;
            HIT = A.t0 + A.sweep * 0.8;
            spikes = new List<Spike>();
            for (var i = 0; i < 10; i++) spikes.Add(new Spike { a = (i / 10.0) * TAU + Rg.range(-0.12, 0.12) - Math.PI / 2, len = (i % 2 != 0 ? 7 : 13) + Rg.range(0, 4), w = i % 2 != 0 ? 2.2 : 3 });
            bursts = new Burst[8];
            for (var i = 0; i < 8; i++) bursts[i] = new Burst { a = (i / 8.0) * TAU + 0.2 + Rg.range(-0.15, 0.15), r0 = Rg.range(15, 18), L = Rg.range(5, 9) };
            t = 0;
            hit = false;
            kicked = false;
        }

        public override void update(double dt, Opts o)
        {
            t += dt;
            if (!kicked)
            {
                kicked = true;
                // the fist comes up off the floor
                for (var i = 0; i < 4; i++) ps.spawn(P.DUST, 18 + Rg.range(-4, 4), -1, Rg.range(-30, 30), -Rg.range(5, 20), Rg.range(0.3, 0.55), DUST, Rg.range(1.5, 2.6));
            }
            if (!hit && t >= HIT)
            {
                hit = true;
                lights.add(SX, SY, 56, C[4], 0.6, 0.4);
                lights.add(SX, SY, 18, WHITE, 0.7, 0.08);
                for (var i = 0; i < 16; i++)
                {
                    double a = -Math.PI / 2 + Rg.range(-1.6, 1.6), sp = Rg.range(120, 320);
                    ps.spawn(P.SPARK, SX, SY, cos(a) * sp, sin(a) * sp, Rg.range(0.15, 0.45));
                }
                for (var i = 0; i < 6; i++)
                {
                    double a = Rg.range(0, TAU), d = Rg.range(14, 24);
                    ps.spawn(P.STAR, SX + cos(a) * d, SY + sin(a) * d, cos(a) * 20, sin(a) * 20 - 10, Rg.range(0.25, 0.5), Rg.chance(0.5) ? C[5] : WHITE, Rg.range(1.4, 2.6), Rg.range(0.04, 0.18));
                }
            }
            ps.update(dt);
            lights.update(dt);
        }

        public override void draw(Painter p, double tt, Opts o)
        {
            slash(p, A, t);
            // speed lines rising beside the crescent while it goes up
            var u = t - A.t0;
            if (u > 0 && u < 0.16)
            {
                // [dx, y0, L] with dx = A.cx + A.R + 7, A.cx + A.R + 11, A.cx - 4
                var lines = new[] { (A.cx + A.R + 7, -16.0, 18.0), (A.cx + A.R + 11, -30.0, 12.0), (A.cx - 4, -40.0, 10.0) };
                foreach (var (dx, y0, L) in lines)
                {
                    double k = u / 0.16, y = y0 - 30 * k;
                    for (double d = 0; d < L; d += 1) p.dot(dx, y + d, d < 3 ? WHITE : d < L * 0.5 ? C[5] : C[3], (1 - d / L) * (1 - k));
                }
            }
            if (u > 0 && u < A.sweep + 0.06)
            {
                var (x, y) = onSwing(A, A.R - 5, A.span * ease.outExpo(clamp(u / A.sweep)));
                p.glow(x, y, 34, C[3], 0.45 * (1 - u / (A.sweep + 0.06)));
            }
            // the comic star: pops past full size, holds, then shrinks away turning, with burst lines round it
            var q = t - HIT;
            if (q >= 0 && q < 0.36)
            {
                double pop = ease.outBack(clamp(q / 0.05), 2.6), out_ = 1 - smooth(0.16, 0.36, q), sc = pop * (0.35 + 0.65 * out_), turn = q * 1.2;
                var sp = new List<Spike>();
                foreach (var s in spikes) sp.Add(new Spike { a = s.a + turn, len = s.len, w = s.w });
                if (sc > 0.08)
                {
                    star(p, SX, SY, sp, sc * 1.12, 1, INK, INK, INK, INK);
                    star(p, SX, SY, sp, sc, 1, q < 0.05 ? WHITE : C[6], C[4], C[3], C[2]);
                }
                p.glow(SX, SY, 30, C[4], 0.45 * out_);
            }
            if (q >= 0.02 && q < 0.24)
            {
                // a ring bursts out round the star, white to orange, breaking into dots
                double k = (q - 0.02) / 0.22, r = 7 + 17 * ease.outCubic(k), th = Math.Max(1, 2.2 * (1 - k));
                var col = k < 0.25 ? WHITE : k < 0.5 ? C[5] : k < 0.75 ? C[4] : C[3];
                for (double a = 0; a < TAU; a += 0.6 / r)
                    for (double oo = 0; oo < th; oo += 0.5) p.dot(SX + cos(a) * (r - oo), SY + sin(a) * (r - oo), col, 1.15 - k);
            }
            if (q >= 0.02 && q < 0.2)
            {
                var k = (q - 0.02) / 0.18;
                foreach (var b in bursts)
                {
                    double r0 = b.r0 + 10 * ease.outCubic(k), ca = cos(b.a), sa = sin(b.a);
                    p.line(SX + ca * r0, SY + sa * r0, SX + ca * (r0 + b.L * (1 - k)), SY + sa * (r0 + b.L * (1 - k)), k < 0.4 ? WHITE : C[5], 1.1 - k);
                }
            }
            ps.draw(p);
            lights.draw(p);
        }
    }
}
