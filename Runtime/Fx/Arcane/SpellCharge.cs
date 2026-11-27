// The charge recipe (motes spiralling in, pulse rings collapsing onto a layered ball with flickering rays, short
// crackling sparks) is adapted from Sprite Fusion's open-source energy charge
// (https://www.spritefusion.com/pixel-art-vfx/energy), MIT License, Copyright (c) 2026 Hugo Duprez.
// port-of: src/fx/arcane/spell-charge.js@c59d187dbba27d6926385f9977b1758587605eb0
using System;
using System.Collections.Generic;
using static PixelFx.Px;
using static PixelFx.Effects.ArcaneLib;

namespace PixelFx.Effects
{
    public sealed class SpellCharge : Effect
    {
        public const string ID = "arcane/spell-charge";

        private static readonly Meta META = new Meta
        {
            name = "Spell charge",
            desc = "Energy gathers in the caster's hand: streaks and motes spiral in, rings collapse into a swelling orb that crackles with arcs, ready to fire.",
            tags = new[] { "arcane", "charge", "spell", "orb", "cast", "magic", "loop" },
            size = new double[] { 120, 86 },
            origin = new double[] { 44, 80 },
            duration = D,
            loop = true,
            fps = 30,
            bg = "ground",
            actor = 2,
            options = new Opts { ["palette"] = PAL.arcane, ["seed"] = 5.0 },
        };

        public override Meta meta => META;

        private const double D = 1.6, HX = 15, HY = -22, RT = 0.5;
        private const int RINGS = 4;

        private static readonly Pose HOLD = READY.with(Pose.of("x", -3, "crouch", 4, "lean", 2, "fx", 18, "fy", -22, "bx", 11, "by", -17, "ffx", 10, "fbx", -8));
        private static readonly Act ACT = new Act
        {
            poses = new List<Key>
            {
                new Key(-0.46, READY.with(Pose.of("x", -3))),
                new Key(-0.12, HOLD.with(Pose.of("crouch", 3))),
                new Key(0, HOLD),
                new Key(0.4, HOLD.with(Pose.of("crouch", 5))),
                new Key(0.8, HOLD.with(Pose.of("lean", 3))),
                new Key(1.2, HOLD.with(Pose.of("crouch", 5))),
                new Key(1.6, HOLD),
            },
        };

        public override Act act => ACT;

        // each ring is born at k * D / RINGS and lands RT later; the times it lands, wrapped into the loop
        private static readonly double[] LANDINGS = { RT, D / RINGS + RT, (2 * D) / RINGS + RT, (3 * D) / RINGS + RT };
        private static double sinceLast(double t)
        {
            var m = double.PositiveInfinity;
            foreach (var l in LANDINGS)
            {
                var d = (((t - l) % D) + D) % D;
                if (d < m) m = d;
            }
            return m;
        }

        private static readonly double[][] RING_SHAPES =
        {
            new[] { 1.0, 0.0 },
            new[] { 0.38, 0.55 },
            new[] { 1.0, 0.0 },
            new[] { 0.42, -0.7 },
        };

        private static void orb(Painter p, int[] C, double x, double y, double r, double t, double ph)
        {
            // rays flickering round the ball, turning three steps a loop
            for (var i = 0; i < 8; i++)
            {
                var idx = i;
                double a = (i / 8.0) * TAU + ph * (TAU / 8) * 3, l = (1.5 + 4.5 * Math.Abs(loopNoise(ph, 3, i * 7 + 1))) * (i % 2 != 0 ? 0.7 : 1);
                double x0 = x + cos(a) * (r + 1.2), y0 = y + sin(a) * (r + 1.2);
                p.line(x0, y0, x0 + cos(a) * l, y0 + sin(a) * l, colorFn(u => u < 0.4 ? C[6] : idx % 2 != 0 ? C[4] : C[5]), alphaFn(u => u < 0.6 ? 1 : 1.6 - u));
            }
            // the ball: a violet rim, a bright body lit from the top left, a big white heart
            p.circle(x, y, r + 1.3, C[4]);
            p.circle(x, y, r + 0.3, C[5]);
            p.circle(x - r * 0.12, y - r * 0.12, r * 0.8, C[6]);
            p.circle(x, y, r * 0.5, WHITE);
            // filaments crackling out from the heart through the body to the shell, new ones every other frame
            var R = rng(Math.Floor(t * 15), 77);
            for (var i = 0; i < 3; i++)
            {
                var a = R.range(0, TAU);
                var pts = arc(R, x + cos(a) * r * 0.4, y + sin(a) * r * 0.4, x + cos(a + R.range(-0.6, 0.6)) * (r + 0.6), y + sin(a + R.range(-0.6, 0.6)) * (r + 0.6), jag: 0.45, forks: 0)[0].pts;
                p.polyline(pts, colorFn(u => u < 0.6 ? WHITE : C[6]));
            }
            // a glint on the shell
            p.px(x - r * 0.5, y - r * 0.62, WHITE);
        }

        private static void ringAt(Painter p, int[] C, double x, double y, double rr, double sy, double rot, double q)
        {
            var n = (int)Math.Ceiling(rr * TAU * 1.4);
            double c = cos(rot), s = sin(rot);
            int col = q > 0.85 ? WHITE : q > 0.55 ? C[6] : C[5];
            var a = Math.Min(1, q * 3);
            for (var j = 0; j < n; j++)
            {
                double g = ((double)j / n) * TAU, lx = cos(g) * rr, ly = sin(g) * rr * sy, px = x + lx * c - ly * s, py = y + lx * s + ly * c;
                if (py > -0.5) continue; // the floor hides the bottom of a big ring
                p.dot(px, py, col, a);
                if (j % 10 == 0) p.glow(px, py, 5, C[5], 0.12 * a);
            }
        }

        public override void draw(Painter p, double t, Opts o)
        {
            var C = fit(o.colors("palette"), 8);
            double ph = t / D, S = o.num("seed");
            var f = (int)Math.Floor(t * 30);
            double since = sinceLast(t), swell = exp(-pow(since / 0.07, 2)) + 0.5 * exp(-pow(since / 0.18, 2));
            var r = 6.1 + 0.5 * sin(ph * TAU * 4) + 1.4 * swell;
            // unstable: it shivers a pixel as each ring lands
            var jit = swell > 0.4 ? (f % 2 != 0 ? 1 : -1) : 0;
            double x = HX + jit, y = HY;

            // streaks spiralling in from all round, faster as they near the hand
            cycle(t, D, 110, S * 3 + 1, g => g.range(0.2, 0.34), (age, life, R, _) =>
            {
                // they come from the left, above and the upper right; the swirl would carry the rest into the floor
                double a0 = R.range(2.8, 5.75), d0 = R.range(20, 52), spin = R.range(0.6, 1.3);
                (double x, double y) pos(double qv)
                {
                    double a = a0 + spin * qv * qv, d = d0 * (1 - qv * qv) + r;
                    return (HX + cos(a) * d, HY + sin(a) * d * 0.92);
                }
                var q = age / life;
                var (px, py) = pos(q);
                var (qx, qy) = pos(Math.Min(1, q + 0.02));
                // their light dies as they reach the orb, so it isn't washed out by them
                streak(p, px, py, (qx - px) / (0.02 * life), (qy - py) / (0.02 * life), R.chance(0.55) ? C[6] : C[5], Math.Min(1, q * 4) * (1 - smooth(0.9, 1, q)), 7, 0.4 * (1 - smooth(0.6, 0.9, q)));
            });
            // slower motes, drifting in on the same swirl
            int[] moteCols = { C[5], C[6], C[6], WHITE };
            cycle(t, D, 56, S * 3 + 2, g => g.range(0.4, 0.7), (age, life, R, _) =>
            {
                double a0 = R.range(2.6, 5.2), d0 = R.range(12, 32), spin = R.range(1, 2.2), size = R.range(0.6, 1);
                (double x, double y) pos(double qv)
                {
                    double a = a0 + spin * qv, d = d0 * (1 - ease.inQuad(qv)) + r;
                    return (HX + cos(a) * d, HY + sin(a) * d);
                }
                var q = age / life;
                var (px, py) = pos(q);
                var (qx, qy) = pos(Math.Min(1, q + 0.02));
                mote(p, px, py, (qx - px) / (0.02 * life), (qy - py) / (0.02 * life), R.pick(moteCols), size, Math.Min(1, q * 3) * (q > 0.9 ? (1 - q) / 0.1 : 1), 0.3 * (1 - smooth(0.55, 0.85, q)));
            });

            // rings collapsing onto the orb, each tilted its own way
            for (var k = 0; k < RINGS; k++)
                for (var oi = 0; oi < 2; oi++)
                {
                    var off = oi == 0 ? -D : 0;
                    var q = (t - (k * D) / RINGS - off) / RT;
                    if (q < 0 || q >= 1) continue;
                    var rr = r + 1.5 + 22 * (1 - ease.inQuad(q));
                    var shape = RING_SHAPES[k];
                    ringAt(p, C, x, y, rr, shape[0], shape[1], q);
                }

            orb(p, C, x, y, r, t, ph);

            // arcs crackling off it, new ones every other frame
            int w = (int)Math.Floor(f / 2.0);
            var Rw = rng(S, w, 3);
            int n = (Rw.next() < 0.6 ? 1 : 0) + (swell > 0.3 ? 1 : 0);
            var fresh = f % 2 == 0 ? 0.8 : 0.4;
            var cols = new ArcCols { core = WHITE, body = C[5], halo = C[3], glow = C[5] };
            for (var i = 0; i < n; i++)
            {
                double a = Rw.range(0, TAU), L = Rw.range(5, 10) * (1 + swell * 0.4), a1 = a + Rw.range(-0.5, 0.5);
                double x0 = x + cos(a) * (r + 0.5), y0 = y + sin(a) * (r + 0.5), x1 = x0 + cos(a1) * L, y1 = Math.Min(-2, y0 + sin(a1) * L);
                drawArc(p, arc(Rw, x0, y0, x1, y1, jag: 0.35, forks: Rw.next() < 0.5 ? 1 : 0), cols, fresh, 0.3);
            }
            // glints winking round it
            cycle(t, D, 7, S * 3 + 4, _ => 0.22, (age, life, R, _) =>
            {
                double a = R.range(0, TAU), d = R.range(r + 5, r + 15), k = sin((age / life) * Math.PI);
                sparkle(p, x + cos(a) * d, y + sin(a) * d * 0.9, 1 + 2.5 * k, C[6], C[4], 0.4 * k);
            });
            if (since < 0.07) sparkle(p, x, y, 4 + 6 * (1 - since / 0.07), C[6], C[5], 0.5);

            // light: a wide pool that lights the caster, a hot heart, the floor beneath the hand
            var pulse = 0.85 + 0.15 * sin(ph * TAU * 4) + 0.2 * swell;
            p.glow(x, y, 46, C[4], 0.26 * pulse);
            p.glowRing(x, y, r + 3, 8, C[5], 0.3 * pulse);
            p.glow(x, y, r, C[6], 0.12);
            p.glow(HX, -1, 22, C[5], 0.16 * pulse);
        }
    }
}
