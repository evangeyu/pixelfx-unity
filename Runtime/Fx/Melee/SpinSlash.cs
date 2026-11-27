// The crescent shading, cooling ramp, dotted trace, glint and spark recipe is adapted from Sprite Fusion's
// open-source slash (https://www.spritefusion.com/pixel-art-vfx/slash), MIT License, Copyright (c) 2026 Hugo Duprez.
// port-of: src/fx/melee/spin-slash.js@59ccca78edd514d81c9f87bbc024d55e660b4a34
using System;
using System.Collections.Generic;
using static PixelFx.Px;
using static PixelFx.Effects.MeleeLib;

namespace PixelFx.Effects
{
    public sealed class SpinSlash : Effect
    {
        public const string ID = "melee/spin-slash";

        private static readonly Meta META = new Meta
        {
            name = "Spin slash",
            desc = "The blade whirls once round the waist on a tilted plane, behind the body and back in front; the closed ring flares white, dissolves into a dotted trace and throws sparks.",
            tags = new[] { "melee", "slash", "spin", "sword", "aoe", "combat", "one-shot" },
            size = new double[] { 208, 104 },
            origin = new double[] { 104, 84 },
            duration = 0.8,
            loop = false,
            fps = 30,
            bg = "ground",
            actor = 2,
            options = new Opts
            {
                ["palette"] = new[] { "#16224a", "#1f4a86", "#2a7fc0", "#48b8ec", "#9fe2ff", "#e2f7ff", "#ffffff" },
                ["sparks"] = new[] { "#fff3a6", "#ffe26b", "#ff8a2a", "#f2561d" },
                ["radius"] = 46.0,
                ["seed"] = 3.0,
            },
        };

        public override Meta meta => META;

        private static readonly Pose STANCE = READY.with(Pose.of("weapon", "sword", "fx", 12, "fy", -21, "sa", -0.85));
        // he really turns: forward, away from us, facing back, towards us, and round to the front
        private static readonly Pose WOUND = STANCE.with(Pose.of("crouch", 6, "lean", -2, "yaw", 1.1, "fx", 13, "fy", -20, "sa", 0.3, "bx", 6, "by", -24, "ffx", 8, "fbx", -8));
        private static readonly Pose WIDE = STANCE.with(Pose.of("crouch", 5, "lean", 3, "fx", 21, "fy", -21, "sa", 0.05, "bx", -9, "by", -23, "ffx", 11, "fbx", -11));
        private static readonly Act ACT = new Act
        {
            target = new TargetSpec { x = 60 },
            poses = new List<Key>
            {
                new Key(-0.46, STANCE),
                new Key(-0.2, WOUND),
                new Key(-0.02, WOUND.with(Pose.of("crouch", 7, "yaw", 1.3))),
                new Key(0, WIDE.with(Pose.of("sa", -0.1, "ghost", 1)), "snap"),
                new Key(0.05, WIDE.with(Pose.of("yaw", -1.57, "ghost", 1)), "snap"),
                new Key(0.09, WIDE.with(Pose.of("yaw", -3.14, "ghost", 1)), "snap"),
                new Key(0.13, WIDE.with(Pose.of("yaw", -4.71, "ghost", 1)), "snap"),
                new Key(0.17, WIDE, "snap"),
                new Key(0.56, WIDE.with(Pose.of("crouch", 4, "lean", 2))),
                new Key(0.92, STANCE),
            },
            hits = new List<Hit> { new Hit { t = 0.17, stop = 0.12, shake = 0.16, amp = 2, push = 2.4, straw = 16 } },
            dust = new List<Dust> { new Dust { t = 0, x = 0, n = 6 }, new Dust { t = 0.17, x = 12, n = 6, dir = 1 } },
        };

        public override Act act => ACT;

        private const double SW = 0.17; // the edge goes once round
        private const double FLARE = 0.3; // the closed ring flares and dissolves
        private static double turn(double t) => 1 - pow(1 - clamp(t / SW), 1.6); // fraction of the turn the edge has made
        private static double passedAt(double f) => SW * (1 - pow(1 - clamp(f), 1 / 1.6)); // when the edge passed fraction f
        private const double W = 16, WE = 5;

        private int[] C, DIM;
        private int n;
        private Rng Rg;
        private Particles ps;
        private Lights lights;
        private Swing A, E;
        private double t, lastU;
        private bool closed;

        public override void create(Opts o)
        {
            C = fit(o.colors("palette"), 7);
            n = C.Length;
            Rg = new Rng(o.num("seed"));
            var R0 = o.num("radius");
            ps = new Particles(new ParticlesOpts { rng = Rg, ground = _ => 0, sparks = o.colors("sparks") });
            lights = new Lights();
            // the spin starts front-right, goes up the right side, behind the body, down the left and back across the front
            A = new Swing { cx = 0, cy = -17, R = R0, sy = 0.27, rot = -0.1, a0 = 0.5, dir = -1, k = 0.15 };
            // a thinner echo just inside, a beat behind
            E = A.copy();
            E.R = R0 * 0.8;
            E.k = 0.1;
            // the far half sits deeper in the ramp
            DIM = new[] { C[0], C[0], C[1], C[2], C[3], C[4], C[5] };
            t = 0;
            closed = false;
            lastU = 0;
        }

        // the smear: thickest just behind the edge, thinning and cooling where the edge passed longer ago
        private void body(Painter p, Swing s, double w0, double lag, int half, bool rim)
        {
            var U = TAU * turn(t - lag);
            var ramp = half < 0 ? DIM : C;
            if (U < 0.02 || t - lag > SW + 0.02) return;
            smear(p, s, 0, U, w0, (u, r, out_, a) =>
            {
                double age = t - lag - passedAt(u / TAU), lead = U - u;
                var w = w0 * pow(clamp(lead / 0.85), 0.5) * (0.3 + 0.7 * exp(-age / 0.075)) * pow(clamp(u / 1.3), 0.7);
                if (w < 0.45) return 0;
                var q = (s.R - r) / w;
                if (q < 0 || q > 1) return 0;
                // white rim while fresh, then darker steps inward, with age and towards the tail
                var ci = rim && q < 0.26 && age < 0.06 ? 0 : round(q * (n - 1) * 0.7 + age * 13 + (rim ? 0.4 : 1.4));
                out_.c = ramp[n - 1 - (int)clamp(ci, 0, n - 1)];
                out_.a = Math.Min(1, u / 1.1 + 0.2);
                return 0;
            }, half);
        }

        private void ring(Painter p, int half)
        {
            // the swept smear and its echo
            body(p, E, WE, 0.025, half, false);
            body(p, A, W, 0, half, true);
            if (t < SW + 0.04) glowAlong(p, A, A.R - 5, 0, TAU * turn(t), 14, C[3], alphaFn(u => (half < 0 ? 0.2 : 0.3) * exp(-(t - passedAt(u / TAU)) / 0.08)), half);
            if (t < SW) return;
            // closed: the ring flares white, swells a little, thins, cools and breaks into dots
            var f = (t - SW) / FLARE;
            var ramp = half < 0 ? DIM : C;
            if (f < 1)
            {
                double R = A.R + 6 * ease.outCubic(f), th = f < 0.13 ? 9 : Math.Max(1, 6 * pow(1 - f, 1.5) + 0.5);
                var S = A.copy();
                S.R = R;
                var step = f < 0.13 ? 6 : f < 0.3 ? 5 : f < 0.55 ? 4 : 3;
                smear(p, S, 0, TAU, th, (u, r, out_, a) =>
                {
                    var q = (R - r) / th;
                    if (q < 0 || q > 1) return 0;
                    out_.c = f < 0.13 ? (q < 0.6 ? WHITE : ramp[5]) : q < 0.45 ? ramp[step] : ramp[step - 1];
                    out_.a = f < 0.4 ? 1 : 1.3 - f;
                    return 0;
                }, half);
                glowAlong(p, S, R - 2, 0, TAU, 14, C[4], 0.32 * (1 - f) * (1 - f), half);
            }
            // a dotted trace of the blade's path lingers where the ring was, fading
            var k = 1 - clamp((t - SW - 0.06) / 0.4);
            if (k > 0) trace(p, A, A.R - 0.5, 0, TAU, ramp[4], alphaFn(u => clamp(k * 1.5 - rand(Math.Floor(u * 30), 5) * 0.8) * 0.95), half);
        }

        public override void update(double dt, Opts o)
        {
            t += dt;
            var U = TAU * turn(t);
            // shavings peel off the edge as it goes round, flung along its path
            if (t < SW)
            {
                for (var u = lastU; u < U; u += 0.3)
                {
                    var tr = travel(A, u);
                    double ox = tr.x - A.cx, oy = tr.y - A.cy, l = orOne(hypot(ox, oy)), sp = Rg.range(40, 120);
                    ps.spawn(P.MOTE, tr.x, tr.y, tr.dx * sp + (ox / l) * sp * 0.35, tr.dy * sp * 0.6 - Rg.range(5, 30), Rg.range(0.22, 0.45), C[4 + Rg.Int(0, 1)], 0.55, 0, sin(tr.a) < 0 ? PF.BACK : 0);
                }
                lastU = U;
            }
            if (!closed && t >= SW)
            {
                closed = true;
                lights.add(A.cx, A.cy + 4, 90, C[3], 0.4, 0.4);
                // sparks off the edge where it closes, and all round the ring along its turn
                var end = travel(A, TAU);
                for (var i = 0; i < 9; i++)
                {
                    double a = Math.Atan2(end.dy, end.dx) + Rg.range(-0.45, 0.35), sp = Rg.range(160, 360);
                    ps.spawn(P.SPARK, end.x, end.y, cos(a) * sp, sin(a) * sp - Rg.range(20, 70), Rg.range(0.14, 0.36));
                }
                for (var i = 0; i < 16; i++)
                {
                    var u = Rg.range(0, TAU);
                    var tr = travel(A, u);
                    var sp = Rg.range(110, 260);
                    ps.spawn(P.SPARK, tr.x, tr.y, tr.dx * sp, tr.dy * sp - Rg.range(20, 80), Rg.range(0.12, 0.32), 0, 1, 0, sin(tr.a) < 0 ? PF.BACK : 0);
                }
                // and twinkles left hanging on the ring
                for (var i = 0; i < 6; i++)
                {
                    var u = Rg.range(0, TAU);
                    var (x, y) = onSwing(A, A.R + Rg.range(-1, 3), u);
                    ps.spawn(P.STAR, x, y, 0, -Rg.range(2, 8), Rg.range(0.25, 0.5), Rg.chance(0.5) ? C[5] : WHITE, Rg.range(1.2, 2.6), Rg.range(0.04, 0.16), sin(A.a0 + A.dir * u) < 0 ? PF.BACK : 0);
                }
            }
            ps.update(dt);
            lights.update(dt);
        }

        public override void drawBack(Painter p, double tt, Opts o)
        {
            ring(p, -1);
            ps.draw(p, "back");
        }

        public override void draw(Painter p, double tt, Opts o)
        {
            ring(p, 1);
            // the blade catches the light as it sets off, and glints again where the ring closes
            if (t < 0.06)
            {
                var (x, y) = onSwing(A, A.R - 3, 0);
                sparkle(p, x, y, 7 * (1 - t / 0.06), C[5], C[3], 0.5);
            }
            var g = t - SW * 0.85;
            var tip = onSwing(A, A.R - 3, TAU);
            if (g > 0 && g < 0.24) sparkle(p, tip.x, tip.y, 10 * ease.outBack(Math.Min(1, g / 0.05)) * (1 - g / 0.24), C[5], C[3], 0.6);
            // light rides the edge
            if (t < SW + 0.05)
            {
                var U = TAU * turn(t);
                var (x, y) = onSwing(A, A.R - 5, U);
                var far = sin(A.a0 + A.dir * U) < 0;
                p.glow(x, y, far ? 26 : 38, C[3], (far ? 0.3 : 0.5) * (1 - smooth(SW - 0.04, SW + 0.05, t)));
            }
            ps.draw(p, "front");
            lights.draw(p);
        }
    }
}
