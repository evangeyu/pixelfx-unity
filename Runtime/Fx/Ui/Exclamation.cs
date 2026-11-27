// port-of: src/fx/ui/exclamation.js@d5dd3a8444b0b8b459f464e707a91920e0bf3095
using System;
using System.Collections.Generic;
using static PixelFx.Px;

namespace PixelFx.Effects
{
    public sealed class Exclamation : Effect
    {
        public const string ID = "ui/exclamation";
        private static readonly Meta META = new Meta
        {
            name = "Exclamation",
            desc = "A bold ! springs up off the hero's head, stretching as it shoots up and squashing as it lands; surprise ticks flick out, it wobbles, then pops away.",
            tags = new[] { "ui", "alert", "surprise", "emote", "character", "one-shot" },
            size = new double[] { 84, 104 },
            origin = new double[] { 42, 92 },
            duration = 1.4,
            loop = false,
            fps = 30,
            bg = "ground",
            actor = 2,
            options = new Opts
            {
                ["palette"] = new[] { "#2a1405", "#6a2e06", "#b85a0a", "#f08c14", "#ffc23a", "#ffe580", "#fff6c8", "#ffffff" },
                ["seed"] = 3.0,
            },
        };
        public override Meta meta => META;

        private static readonly Pose STARTLED = Pose.of("turn", 1, "y", -5, "crouch", -1, "fx", -14, "fy", -34, "bx", 15, "by", -34, "ffx", -3, "ffy", -6, "fbx", 4, "fby", -6);
        private static readonly Act ACT = new Act
        {
            poses = new List<Key>
            {
                new Key(-0.08, READY),
                new Key(0, STARTLED, "snap"),
                new Key(0.14, STARTLED.with(Pose.of("y", 0, "crouch", 4, "ffy", -4, "fby", -4, "fy", -26, "by", -26)), "in"),
                new Key(0.3, Pose.of("turn", 1, "fx", -10, "fy", -23, "bx", 11, "by", -23, "ffx", -3, "fbx", 4)),
                new Key(1.1, Pose.of("turn", 1, "fx", -10, "fy", -23, "bx", 11, "by", -23, "ffx", -3, "fbx", 4)),
                new Key(1.4, READY),
            },
            dust = new List<Dust> { new Dust { t = 0.14, x = 0, n = 4 } },
        };
        public override Act act => ACT;

        private const double HEAD = -40, REST = -45, POP = 1.1;

        private static void bang(Painter p, int[] C, double x, double y, double sx, double sy, double a, bool white)
        {
            double ca = cos(a), sa = sin(a);
            double hw(double V) => 2.3 + (-V - 10) * 0.09;
            bool inBar(double U, double V) => V > -24 && V < -9.5 && Math.Abs(U) < hw(V);
            bool inDot(double U, double V) => hypot(U, V + 3.6) < 3.3;
            bool inside(double U, double V) => inBar(U, V) || inDot(U, V);
            p.shade(x - 16, y - 34, x + 16, y + 6, (px, py, _) =>
            {
                double dx = px - x, dy = py - y, u = (dx * ca + dy * sa) / sx, v = (-dx * sa + dy * ca) / sy, ex = 1 / sx, ey = 1 / sy;
                if (!inside(u, v)) return inside(u - ex, v) || inside(u + ex, v) || inside(u, v - ey) || inside(u, v + ey) ? C[0] : 0;
                if (white) return WHITE;
                if (inDot(u, v)) return hypot(u + 1.2, v + 4.8) < 1.2 ? WHITE : u + v + 3.6 < -0.5 ? C[6] : u + v + 3.6 < 1.5 ? C[5] : C[4];
                double w = hw(v), q = (u + w) / (2 * w);
                if (q < 0.28) return v < -20 ? WHITE : C[7];
                if (q > 0.74) return C[4];
                return v < -18 ? C[6] : C[5];
            });
        }

        private int[] C;
        private Rng R;
        private Particles ps;
        private Lights lights;
        private double my, mvy, msq, t;
        private bool mlanded, popped, sprung;
        private readonly double end = META.duration - 0.05;

        public override void create(Opts o)
        {
            C = fit(o.colors("palette"), 8);
            R = new Rng(o.num("seed", 3));
            ps = new Particles(new ParticlesOpts { rng = R, sparks = new[] { C[7], C[6], C[5], C[3] } });
            lights = new Lights();
            my = HEAD; mvy = -420; msq = 0; mlanded = false;
            t = 0; popped = false; sprung = false;
        }

        public override void update(double dt, Opts o)
        {
            t += dt;
            if (t < POP)
            {
                mvy += (-(my - REST) * 900 - mvy * 14) * dt;
                my += mvy * dt;
                if (!mlanded && mvy > 0) { mlanded = true; msq = 1; }
            }
            msq = Math.Max(0, msq - dt / 0.12);
            if (!sprung && t >= 0.04)
            {
                sprung = true;
                lights.add(0, HEAD - 4, 26, C[5], 0.6, 0.25);
                var sc = new[] { C[7], C[6], C[5] };
                for (int i = 0; i < 8; i++)
                {
                    double an = -Math.PI / 2 + R.range(-1.3, 1.3), sp = R.range(40, 90);
                    ps.spawn(P.STAR, R.range(-4, 4), HEAD - 2, cos(an) * sp, sin(an) * sp, R.range(0.2, 0.4), R.pick(sc), i % 3 != 0 ? 0.6 : 1.3);
                }
            }
            if (!popped && t >= POP + 0.05)
            {
                popped = true;
                lights.add(0, REST - 13, 28, C[5], 0.5, 0.2);
                var sc = new[] { C[7], C[6], C[5] };
                for (int i = 0; i < 7; i++)
                {
                    double an = (i / 7.0) * TAU + R.range(-0.2, 0.2), sp = R.range(30, 60);
                    ps.spawn(P.STAR, cos(an) * 5, REST - 13 + sin(an) * 9, cos(an) * sp, sin(an) * sp, Math.Min(R.range(0.2, 0.35), end - t), R.pick(sc), i % 3 != 0 ? 0.6 : 1.4);
                }
            }
            ps.update(dt);
            lights.update(dt);
        }

        public override void draw(Painter p, double _t, Opts o)
        {
            double k = t;
            var ticks = new[] { (0.04, 6.0), (0.48, 4.5) };
            foreach (var (t0, len) in ticks)
            {
                double u = (k - t0) / 0.24;
                if (u <= 0 || u >= 1) continue;
                foreach (int s in new[] { -1, 1 })
                    for (int i = 0; i < 3; i++)
                    {
                        double an = -Math.PI / 2 + s * (0.55 + i * 0.42), r0 = 14 + 7 * ease.outCubic(u), L = len * sin(u * Math.PI) * (i == 1 ? 1 : 0.75);
                        double cx = 0, cy = REST - 13, ca = cos(an), sa = sin(an);
                        if (L < 0.8) continue;
                        p.line(cx + ca * r0, cy + sa * r0, cx + ca * (r0 + L), cy + sa * (r0 + L), colorFn((double q) => q < 0.5 ? WHITE : C[5]));
                    }
            }
            double pu = (k - POP) / 0.06;
            if (pu < 1)
            {
                double speed = Math.Min(1, Math.Abs(mvy) / 420), up = mvy < 0 ? speed : 0;
                double sx = 1 - 0.3 * up + 0.3 * msq, sy = 1 + 0.45 * up - 0.28 * msq;
                if (k < 0.05) { sx *= k / 0.05; sy *= k / 0.05; }
                if (pu > 0) sx = sy = 1 + 0.3 * pu;
                double wob = 0.28 * Math.Exp(-k * 4) * sin(k * 26);
                bool white = k < 0.06 || pu > 0;
                if (sx > 0.1) bang(p, C, 0, my, sx, sy, wob, white);
                p.glow(0, my - 13, 20, C[5], 0.35 + (white ? 0.3 : 0));
                if (k > 0.6 && k < 0.85) sparkle(p, -3, my - 22, 3.5 * sin(((k - 0.6) / 0.25) * Math.PI), C[7], C[6], 0.4);
            }
            ps.draw(p);
            lights.draw(p);
        }
    }
}
