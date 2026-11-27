// The crescent, trace and glint recipe is adapted from Sprite Fusion's open-source slash, and the rolling dust and
// grit from his explosion (https://www.spritefusion.com/pixel-art-vfx), MIT License, Copyright (c) 2026 Hugo Duprez.
// port-of: src/fx/melee/spear-sweep.js@61979356918fe7ac57e415d82b82736b23b4457d
using System;
using System.Collections.Generic;
using static PixelFx.Px;
using static PixelFx.Effects.MeleeLib;

namespace PixelFx.Effects
{
    public sealed class SpearSweep : Effect
    {
        public const string ID = "melee/spear-sweep";

        private static readonly Meta META = new Meta
        {
            name = "Spear sweep",
            desc = "A wide low sweep at shin height: a long flat crescent swings from behind the legs round the front, and the wind of it kicks a wake of dust and grit along the floor.",
            tags = new[] { "melee", "sweep", "spear", "polearm", "low", "aoe", "ground", "dust", "combat", "one-shot" },
            size = new double[] { 216, 84 },
            origin = new double[] { 104, 70 },
            duration = 1.5,
            loop = false,
            fps = 30,
            bg = "ground",
            actor = 2,
            options = new Opts
            {
                ["palette"] = new[] { "#0f2a2a", "#18504a", "#22806e", "#3fb894", "#8fe6c0", "#dcfff0", "#ffffff" },
                ["sparks"] = new[] { "#fff3a6", "#ffe26b", "#ff8a2a", "#f2561d" },
                ["stone"] = "#4a3f69",
                ["seed"] = 10.0,
            },
        };

        public override Meta meta => META;

        // upright in one hand; two hands take it low across the belt, he winds right round, and it whips through the front
        private static readonly Pose REST_ = READY.with(Pose.of("weapon", "spear", "sa", -1.42, "fx", 11, "fy", -21, "bx", 7, "by", -16));
        private static readonly Pose COCK = REST_.with(Pose.of("two", true, "yaw", 2.5, "crouch", 6, "lean", 2, "fx", 15, "fy", -17, "sa", 0.05, "ffx", 9, "fbx", -8));
        private static readonly Pose OUT_ = REST_.with(Pose.of("two", true, "x", 2, "crouch", 6, "lean", 6, "fx", 20, "fy", -15, "sa", 0.04, "ffx", 12, "fbx", -10, "toeB", true));
        private static readonly Act ACT = new Act
        {
            target = new TargetSpec { x = 62 },
            poses = new List<Key>
            {
                new Key(-0.56, REST_),
                new Key(-0.34, REST_.with(Pose.of("two", true, "crouch", 4, "fx", 14, "fy", -22, "sa", -0.7))),
                new Key(-0.14, COCK),
                new Key(-0.02, COCK.with(Pose.of("crouch", 7, "yaw", 2.7))),
                new Key(0.045, OUT_.with(Pose.of("x", 1, "yaw", 1.3, "ghost", 1)), "snap"),
                new Key(0.09, OUT_.with(Pose.of("ghost", 1)), "snap"),
                new Key(0.14, OUT_, "snap"),
                new Key(0.62, OUT_.with(Pose.of("crouch", 5, "lean", 5))),
                new Key(1.12, REST_.with(Pose.of("two", true, "crouch", 4, "sa", -0.7, "fx", 14, "fy", -22))),
                new Key(1.5, REST_),
            },
            hits = new List<Hit> { new Hit { t = 0.1, stop = 0.12, shake = 0.18, amp = 2, push = 2.6, straw = 18, y = -12 } },
            dust = new List<Dust> { new Dust { t = 0.09, x = 14, n = 6, dir = 1 }, new Dust { t = 0.09, x = -10, n = 5, dir = -1 } },
        };

        public override Act act => ACT;

        private int[] C;
        private Rng Rg;
        private Stone st;
        private Particles ps;
        private Lights lights;
        private Swing A;
        private (double x, double y, double dx, double dy, double a) end;
        private double t, lastU;
        private bool done;

        public override void create(Opts o)
        {
            C = fit(o.colors("palette"), 7);
            Rg = new Rng(o.num("seed"));
            st = stone(o.color("stone"));
            ps = new Particles(new ParticlesOpts { rng = Rg, ground = _ => 0, sparks = o.colors("sparks") });
            lights = new Lights();
            // from behind the left leg, round the front, out to the right; the far part is behind the fighter
            A = new Swing { cx = 2, cy = -12, R = 50, sy = 0.2, k = 0.19, rot = -0.04, a0 = Math.PI + 0.55, dir = -1, span = Math.PI + 0.35, W = 19, t0 = 0, sweep = 0.13, hold = 0.05, trail = 0.3, ramp = C };
            end = slashEnd(A);
            t = 0;
            lastU = 0;
            done = false;
        }

        public override void update(double dt, Opts o)
        {
            t += dt;
            // the wind under the blade kicks dust up off the floor as it passes, rolling on the way it goes
            var U = A.span * ease.outExpo(clamp(t / A.sweep));
            for (var u = lastU; u < U; u += 0.09)
            {
                var tr = travel(A, u);
                var near = sin(tr.a) >= 0;
                double fy = near ? -1 : -3, sp = Rg.range(30, 90);
                ps.spawn(P.SMOKE, tr.x, fy - Rg.range(0, 2), tr.dx * sp, -Rg.range(4, 16), Rg.range(0.7, 1.15), st.dust, Rg.range(3, 5.5), Rg.range(0, 0.05));
                if (Rg.chance(0.6)) ps.spawn(P.GRIT, tr.x, fy, tr.dx * Rg.range(40, 120) + Rg.range(-20, 20), -Rg.range(40, 130), Rg.range(0.6, 1.0), Rg.pick(new[] { st.light, st.body, st.shade }), Rg.chance(0.3) ? 2 : 1);
                if (Rg.chance(0.35)) ps.spawn(P.MOTE, tr.x, tr.y, tr.dx * Rg.range(40, 100), tr.dy * 40 - Rg.range(5, 20), Rg.range(0.2, 0.4), Rg.chance(0.5) ? C[4] : C[5], 0.6, 0, near ? 0 : PF.BACK);
            }
            lastU = U;
            if (!done && t >= A.sweep)
            {
                done = true;
                lights.add(end.x, end.y - 4, 50, C[3], 0.5, 0.35);
                for (var i = 0; i < 8; i++)
                {
                    double a = Math.Atan2(end.dy, end.dx) + Rg.range(-0.5, 0.3), sp = Rg.range(120, 260);
                    ps.spawn(P.SPARK, end.x, end.y, cos(a) * sp, sin(a) * sp - 40, Rg.range(0.12, 0.3));
                }
                // the wake piles up and rolls on past the tip
                for (var i = 0; i < 6; i++) ps.spawn(P.SMOKE, end.x + Rg.range(-6, 4), -Rg.range(1, 4), Rg.range(30, 90), -Rg.range(4, 14), Rg.range(0.9, 1.25), st.dust, Rg.range(4.5, 7), Rg.range(0, 0.08), PF.BIG);
            }
            ps.update(dt);
            lights.update(dt);
        }

        public override void drawBack(Painter p, double tt, Opts o)
        {
            slash(p, A, t, -1);
            ps.draw(p, "back");
        }

        public override void draw(Painter p, double tt, Opts o)
        {
            slash(p, A, t, 1);
            var g = t - A.sweep * 0.6;
            if (g > 0 && g < 0.24) sparkle(p, end.x, end.y, 9 * ease.outBack(Math.Min(1, g / 0.05)) * (1 - g / 0.24), C[5], C[3], 0.55);
            // light rides the edge
            if (t < A.sweep + 0.12)
            {
                var (x, y) = onSwing(A, A.R - 5, A.span * ease.outExpo(clamp(t / A.sweep)));
                p.glow(x, y, 36, C[3], 0.45 * (1 - t / (A.sweep + 0.12)));
            }
            ps.draw(p, "front");
            lights.draw(p);
        }
    }
}
