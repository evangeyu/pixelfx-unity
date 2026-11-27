// The orb (a glassy bubble that thickens towards its rim, a hot core, a double rim, a highlight arc and spot,
// motes orbiting in front and behind) is adapted from Sprite Fusion's open-source energy orb
// (https://www.spritefusion.com/pixel-art-vfx/energy), MIT License, Copyright (c) 2026 Hugo Duprez.
// port-of: src/fx/arcane/arcane-orb.js@ed84392d5cda7e6eb8bdabf24c8b63b98a721570
using System;
using static PixelFx.Px;
using static PixelFx.Effects.ArcaneLib;

namespace PixelFx.Effects
{
    public sealed class ArcaneOrb : Effect
    {
        public const string ID = "arcane/arcane-orb";

        private static readonly Meta META = new Meta
        {
            name = "Arcane orb",
            desc = "A floating orb of smoky violet glass with a swirl turning round a white-hot heart, two tilted rings of light orbiting behind and in front.",
            tags = new[] { "arcane", "orb", "sphere", "magic", "floating", "loop" },
            size = new double[] { 136, 112 },
            origin = new double[] { 68, 104 },
            duration = D,
            loop = true,
            fps = 30,
            bg = "ground",
            options = new Opts { ["palette"] = PAL.arcane, ["seed"] = 6.0 },
        };

        public override Meta meta => META;

        private const double D = 2.4, RAD = 17, Y0 = -52;

        private struct RingSpec
        {
            public double r, sy, rot;
            public int beads, turn, c;
        }

        // two rings, each a circle tilted in depth (sy) and rolled in the picture (rot), beads running round it
        private static readonly RingSpec[] RINGS =
        {
            new RingSpec { r = 31, sy = 0.24, rot = 0.36, beads = 3, turn = 2, c = 0 },
            new RingSpec { r = 27, sy = 0.3, rot = -0.55, beads = 2, turn = -3, c = 1 },
        };

        private static (double ph, double cx, double cy) setup(double t)
        {
            var ph = t / D;
            return (ph, 0, Y0 + sin(ph * TAU) * 2);
        }

        // one ring's points on the near (z > 0) or far side; beads brighter, with light
        private static void ring(Painter p, int[] C, double ph, double cx, double cy, RingSpec R, bool near)
        {
            double rot = R.rot + 0.12 * sin(ph * TAU + R.c), cr = cos(rot), sr = sin(rot);
            var n = (int)Math.Ceiling(R.r * TAU * 1.5);
            (double x, double y) pos(double g)
            {
                double lx = cos(g) * R.r, ly = sin(g) * R.r * R.sy;
                return (cx + lx * cr - ly * sr, cy + lx * sr + ly * cr);
            }
            for (var j = 0; j < n; j++)
            {
                double g = ((double)j / n) * TAU, z = sin(g);
                if (z > 0 != near) continue;
                var pt = pos(g);
                p.dot(pt.x, pt.y, near ? C[5] : C[4], near ? 0.7 : 0.4);
            }
            for (var b = 0; b < R.beads; b++)
            {
                var g = ph * TAU * R.turn + ((double)b * TAU) / R.beads;
                for (var k = 0; k < 7; k++)
                {
                    // a bead and its trail along the ring
                    double gg = g - Math.Sign(R.turn) * k * 0.07, z = sin(gg);
                    if (z > 0 != near) continue;
                    var pt = pos(gg);
                    p.dot(pt.x, pt.y, k == 0 ? WHITE : k < 3 ? C[6] : C[5], k < 4 ? 1 : 1 - (k - 3) / 4.0);
                    if (k == 0) p.glow(pt.x, pt.y, near ? 7 : 5, C[6], near ? 0.5 : 0.25);
                }
            }
        }

        // the orb itself: smoky glass, the swirl, the heart, the rim, the highlights
        private static void orb(Painter p, int[] C, double ph, double cx, double cy)
        {
            // the glass: translucent, thicker towards the rim
            p.disc(cx, cy, RAD, colorFn(d => d > 0.82 ? C[2] : C[1]), alphaFn(d => 0.32 + 0.5 * d * d));
            // the swirl: two bright arms with a lilac edge, and two faint ones between, turning twice a loop
            double[] arms = { 0, Math.PI, Math.PI / 2, (3 * Math.PI) / 2 };
            bool[] mains = { true, true, false, false };
            for (var ai = 0; ai < 4; ai++)
            {
                double s0 = arms[ai];
                var main = mains[ai];
                for (var u = 0.08; u <= 0.85; u += 0.012)
                {
                    double a = ph * TAU * 2 + s0 + u * 3.4, r = u * RAD * 0.92, x = cx + cos(a) * r, y = cy + sin(a) * r, fade = u < 0.6 ? 1 : 1 - (u - 0.6) / 0.25;
                    if (!main)
                    {
                        p.dot(x, y, C[4], fade * 0.8);
                        continue;
                    }
                    // the arm's lit edge trails just behind it
                    double b = a - 0.16, xb = cx + cos(b) * r, yb = cy + sin(b) * r;
                    p.dot(xb, yb, u < 0.4 ? C[6] : C[5], fade);
                    p.dot(x, y, u < 0.3 ? WHITE : u < 0.55 ? C[6] : C[5], fade);
                }
            }
            // the heart
            var pulse = 0.85 + 0.15 * sin(ph * TAU * 3);
            p.circle(cx, cy, 3.6 * pulse + 1, C[5]);
            p.circle(cx, cy, 2.8 * pulse, C[6]);
            p.circle(cx, cy, 1.7 * pulse, WHITE);
            // the rim: a bright line just inside a dark one, a highlight arc and spot top left, a glint bottom right
            p.ring(cx, cy, RAD + 0.4, 1, C[5]);
            p.ring(cx, cy, RAD + 1.3, 1, C[2], 0.8);
            for (var a = 3.5; a < 4.7; a += 0.03) p.dot(cx + cos(a) * (RAD - 2.4), cy + sin(a) * (RAD - 2.4), a > 3.85 && a < 4.35 ? WHITE : C[6]);
            p.circle(cx - RAD * 0.42, cy - RAD * 0.5, 1.3, WHITE);
            p.dot(cx + RAD * 0.52, cy + RAD * 0.55, C[6]);
            p.glow(cx, cy, 20, C[6], 0.26 * pulse);
            p.glowRing(cx, cy, RAD, 6, C[5], 0.25);
        }

        // motes orbiting on tilted paths, and sparks drifting off the orb
        private static void motes(Painter p, int[] C, double ph, double cx, double cy, double S, bool near)
        {
            for (var i = 0; i < 8; i++)
            {
                double a = ((i * 2.4 + S) % TAU) + ph * TAU * (i % 2 != 0 ? 1 : -1) * (1 + (i % 3)), rr = RAD + 5 + ((i * 0.37) % 1) * 12, tilt = (((i * 0.71) % 1) - 0.5) * 1.4;
                double x0 = cos(a) * rr, z = sin(a);
                if (z > 0 != near) continue;
                double x = cx + x0 * cos(tilt), y = cy + x0 * sin(tilt) + z * rr * 0.28;
                var dir = i % 2 != 0 ? 1 : -1;
                p.dot(x, y, near ? WHITE : C[5]);
                p.dot(x - dir, y, near ? C[6] : C[4], near ? 1 : 0.6);
                if (near)
                {
                    p.dot(x - 2 * dir, y, C[4], 0.6);
                    p.glow(x, y, 5, C[6], 0.35);
                }
            }
            if (!near) return;
            cycle(ph * D, D, 10, S * 3 + 1, g => g.range(0.6, 1), (age, life, r, _) =>
            {
                double a = r.range(0, TAU), q = age / life, d = RAD + 1 + q * r.range(8, 18);
                double x = cx + cos(a) * d, y = cy + sin(a) * d - q * 10;
                mote(p, x, y, cos(a) * 25, sin(a) * 25 - 12, r.chance(0.5) ? C[6] : C[5], 0.6, 1 - q, 0.3);
            });
        }

        public override void drawBack(Painter p, double t, Opts o)
        {
            var C = fit(o.colors("palette"), 8);
            var (ph, cx, cy) = setup(t);
            var lift = (cy - Y0) / 2;
            // the light it throws on the floor, stronger as it bobs down
            p.glow(0, -1, 36, C[4], 0.26 - 0.04 * lift);
            for (var x = -20; x <= 20; x++)
            {
                var u = Math.Abs(x + 0.5) / 20;
                p.dot(x, 0, u < 0.3 ? C[6] : C[5], (1.1 - u) * (0.9 - 0.15 * lift));
            }
            p.glow(cx, cy, 60, C[4], 0.36);
            foreach (var R in RINGS) ring(p, C, ph, cx, cy, R, false);
            motes(p, C, ph, cx, cy, o.num("seed"), false);
        }

        public override void draw(Painter p, double t, Opts o)
        {
            var C = fit(o.colors("palette"), 8);
            var (ph, cx, cy) = setup(t);
            orb(p, C, ph, cx, cy);
            foreach (var R in RINGS) ring(p, C, ph, cx, cy, R, true);
            motes(p, C, ph, cx, cy, o.num("seed"), true);
            sparkle(p, cx - RAD * 0.42, cy - RAD * 0.5, 1.5 + Math.Max(0, sin(ph * TAU * 2)) * 2, C[6], C[5], 0.3);
        }
    }
}
