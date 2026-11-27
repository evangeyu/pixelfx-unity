// The hop timing, the link shapes that re-strike every other frame, the glowing nodes and the crawling arcs
// follow Sprite Fusion's open-source lightning (https://www.spritefusion.com/pixel-art-vfx/lightning),
// MIT License, Copyright (c) 2026 Hugo Duprez.
// port-of: src/fx/lightning/chain-lightning.js@3600eb2a1e914fe08e478758092f95d28c70086e
using System;
using System.Collections.Generic;
using static PixelFx.Px;
using static PixelFx.Effects.LightningLib;

namespace PixelFx.Effects
{
    public sealed class ChainLightning : Effect
    {
        public const string ID = "lightning/chain-lightning";

        private static readonly Meta META = new Meta
        {
            name = "Chain lightning",
            desc = "A bolt leaps from the caster's hand through three targets in turn; each flashes, sparks and grounds itself to the floor while the arcs between them flicker, then the chain snaps.",
            tags = new[] { "lightning", "electric", "chain", "spell", "combat", "directional", "one-shot" },
            size = new double[] { 248, 104 },
            origin = new double[] { 40, 82 },
            duration = 1.8,
            loop = false,
            fps = 30,
            bg = "ground",
            actor = 2,
            options = new Opts { ["palette"] = VOLT, ["sparks"] = PLASMA, ["seed"] = 3.0 },
        };

        public override Meta meta => META;

        private static readonly Pose AIM = READY.with(Pose.of("x", -6, "crouch", 4, "lean", 4, "fx", 16, "fy", -16, "bx", -6, "by", -23, "ffx", 11, "fbx", -9));
        private static readonly Pose BACK = READY.with(Pose.of("x", -6, "crouch", 4, "lean", -3, "fx", -5, "fy", -32, "bx", 8, "by", -24, "armsFront", true, "ffx", 9, "fbx", -7));
        private static Hit zap(int at, double t, double stop = 0.03) => new Hit { t = t, at = at, stop = stop, push = 1.2, straw = 6, skin = "shock", shiver = 0.7, y = -22 };
        private static readonly Act ACT = new Act
        {
            targets = new List<TargetSpec> { new TargetSpec { x = 58 }, new TargetSpec { x = 104 }, new TargetSpec { x = 150 } },
            poses = new List<Key>
            {
                new Key(-0.46, READY.with(Pose.of("x", -6))),
                new Key(-0.22, BACK),
                new Key(0, BACK.with(Pose.of("crouch", 5))),
                new Key(0.04, AIM, "snap"),
                new Key(0.7, AIM.with(Pose.of("crouch", 3))),
                new Key(1.35, AIM.with(Pose.of("crouch", 3, "fy", -18))),
                new Key(1.8, READY.with(Pose.of("x", -6))),
            },
            hits = new List<Hit>
            {
                zap(0, 0.05),
                zap(1, 0.14),
                withShake(zap(2, 0.23, 0.07)),
                new Hit { t = 1.35, push = 0, straw = 0, flash = 0, clearSkin = true },
            },
        };

        private static Hit withShake(Hit h)
        {
            h.shake = 0.14;
            h.amp = 1;
            return h;
        }

        public override Act act => ACT;

        private static readonly double[] HAND = { 10, -16 };
        private static readonly double[][] HOPS = { new double[] { 58, -22 }, new double[] { 104, -30 }, new double[] { 150, -19 } };
        private const double WIND = 0.12, LEAP = 0.05, GAP = 0.075, HOLD = 0.78, BREAK = 0.16;
        private static readonly int ASH = hex("#5b5566");
        private static readonly double[] FIRST = { 1, 0.55, 1 };
        private static double on(int i) => WIND + i * GAP + LEAP; // when link i lands on its target
        private static double off(int i) => HOLD + i * 0.05; // when it starts to give out

        // a link's strength: a hard first flash, a restless hum, then it stutters out
        private static double level(int i, double t)
        {
            var a = t - on(i);
            if (a < 0) return 0;
            double hum;
            if (a < 0.1)
            {
                var fi = (int)Math.Floor(a * 30);
                hum = fi < FIRST.Length ? FIRST[fi] : 1;
            }
            else hum = 0.78 + 0.22 * sin(t * 61 + i) * sin(t * 23 + i * 2);
            var b = t - off(i);
            return b < 0 ? hum : b < BREAK ? hum * (1 - b / BREAK) * (Math.Floor(b * 60) % 3 == 1 ? 0.5 : 1) : 0;
        }

        private int[] C;
        private Rng R;
        private double seed;
        private Particles ps, hot;
        private Lights lights;
        private double[][] pts;
        private bool[] hit, popped;
        // where each target grounds itself: a spot on the floor below it
        private double[] ground;
        private double t;

        public override void create(Opts o)
        {
            C = fit(o.colors("palette"), 8);
            seed = o.num("seed");
            R = new Rng(seed);
            Func<double, double> floor = _ => 0;
            ps = new Particles(new ParticlesOpts { rng = R, ground = floor, sparks = o.colors("sparks") });
            hot = new Particles(new ParticlesOpts { rng = R, ground = floor });
            lights = new Lights();
            pts = new[] { HAND, HOPS[0], HOPS[1], HOPS[2] };
            hit = new bool[HOPS.Length];
            popped = new bool[HOPS.Length];
            ground = new double[HOPS.Length];
            for (var i = 0; i < HOPS.Length; i++) ground[i] = HOPS[i][0] + R.range(-5, 5);
            t = 0;
        }

        private Bolt shape(int i, double f, double salt = 0)
        {
            var r = rng(seed, 31 + salt, i, f);
            double x0 = pts[i][0], y0 = pts[i][1], x1 = pts[i + 1][0], y1 = pts[i + 1][1], L = hypot(x1 - x0, y1 - y0);
            return bowed(r, x0, y0, x1, y1, -L * r.range(0.05, 0.15), 0.2, 0.08);
        }

        public override void update(double dt, Opts o)
        {
            t += dt;
            // the charge gathers at the hand
            if (t < WIND && R.chance(70 * dt))
            {
                double a = R.range(0, TAU), d = R.range(10, 24), T = R.range(0.06, 0.1), v = (d * 3) / (exp(3 * T) - 1);
                ps.spawn(P.STREAK, HAND[0] + cos(a) * d, HAND[1] + sin(a) * d, -cos(a) * v, -sin(a) * v, T, R.chance(0.5) ? C[6] : C[5]);
            }
            for (var i = 0; i < HOPS.Length; i++)
            {
                double x = HOPS[i][0], y = HOPS[i][1];
                if (!hit[i] && t >= on(i))
                {
                    hit[i] = true;
                    double px = pts[i][0], py = pts[i][1], dir = Math.Atan2(y - py, x - px);
                    lights.add(x, y, 56, C[4], 0.85, 0.22);
                    lights.add(x, y, 16, WHITE, 0.7, 0.08);
                    if (i == 0) lights.add(HAND[0], HAND[1], 40, C[4], 0.6, 0.15);
                    for (var j = 0; j < 18; j++)
                    {
                        var a = R.chance(0.6) ? dir + R.range(-1.1, 1.1) : R.range(0, TAU);
                        var sp = R.range(70, 230);
                        ps.spawn(P.SPARK, x, y, cos(a) * sp, sin(a) * sp - 40, R.range(0.15, 0.4));
                    }
                    for (var j = 0; j < 5; j++) hot.spawn(P.SPARK, x + R.range(-2, 2), y + 2, R.range(-50, 50), R.range(-60, 20), R.range(0.5, 0.9));
                    ps.spawn(P.STAR, x + R.range(-4, 4), y - R.range(3, 7), 0, -6, R.range(0.25, 0.4), C[6], R.range(1.5, 2.5));
                    for (var j = 0; j < 2; j++) ps.spawn(P.SMOKE, x + R.range(-4, 4), y + R.range(-2, 3), R.range(-6, 6), -R.range(8, 16), R.range(0.7, 1), mix(ASH, C[2], 0.35), R.range(2, 3.5), R.range(0.1, 0.25));
                }
                // while the chain holds: sparks shed off the links, spit from the floor where each target grounds
                if (hit[i] && t < off(i))
                {
                    if (R.chance(9 * dt))
                    {
                        var u = R.next();
                        double x0 = pts[i][0], y0 = pts[i][1];
                        ps.spawn(P.SPARK, lerp(x0, x, u), lerp(y0, y, u) - 2, R.range(-60, 60), R.range(-90, 20), R.range(0.1, 0.25));
                    }
                    if (R.chance(7 * dt)) ps.spawn(P.SPARK, ground[i], -1, R.range(-70, 70), -R.range(40, 140), R.range(0.12, 0.3));
                    if (R.chance(2 * dt)) hot.spawn(P.SPARK, x + R.range(-3, 3), y + 3, R.range(-30, 30), R.range(-30, 10), R.range(0.5, 0.8));
                }
                // when it gives out, the target pops once more and smokes
                if (!popped[i] && t >= off(i) + BREAK)
                {
                    popped[i] = true;
                    for (var j = 0; j < 7; j++)
                    {
                        double a = R.range(0, TAU), sp = R.range(40, 140);
                        ps.spawn(P.SPARK, x, y, cos(a) * sp, sin(a) * sp - 30, R.range(0.12, 0.3));
                    }
                    ps.spawn(P.SMOKE, x, y, R.range(-4, 4), -R.range(10, 16), R.range(0.55, 0.7), mix(ASH, C[2], 0.35), R.range(2.5, 3.5));
                    lights.add(x, y, 30, C[4], 0.5, 0.12);
                }
            }
            ps.update(dt);
            hot.update(dt);
            lights.update(dt);
        }

        public override void drawBack(Painter p, double tt, Opts o)
        {
            // the floor scorches where the targets ground themselves
            for (var i = 0; i < HOPS.Length; i++)
            {
                var a = t - on(i);
                if (a < 0) continue;
                var T0 = Math.Min(1, a / 0.2) * pow(clamp(1 - (t - off(i)) / 0.7), 1.3) * 0.9;
                scorch(p, ground[i], 0, 7, T0, 1 - smooth(1.35, 1.75, t));
            }
            ps.draw(p, "back");
            hot.draw(p, "back");
        }

        public override void draw(Painter p, double tt, Opts o)
        {
            var f = (int)Math.Floor(t * 30 + 1e-4);
            var f2 = f >> 1;
            // the hand: a node that swells while the charge gathers and holds the chain
            var kh = t < WIND ? t / WIND : level(0, t);
            if (kh > 0.02)
            {
                var r = (1.2 + 1.6 * kh + sin(t * 53) * 0.4) * Math.Min(1, kh * 1.5);
                p.circle(HAND[0], HAND[1], r + 1.2, C[4]);
                p.circle(HAND[0], HAND[1], r, C[6]);
                p.circle(HAND[0], HAND[1], r * 0.5, WHITE);
                p.glow(HAND[0], HAND[1], 18, C[4], 0.6 * kh);
                if (t > WIND * 0.5)
                {
                    var r2 = rng(seed, 5, f);
                    double a = r2.range(0, TAU), d = r2.range(4, 8);
                    crackle(p, zigzag(r2, HAND[0], HAND[1], HAND[0] + cos(a) * d, HAND[1] + sin(a) * d, 0.4, 0.3), 0.6 * kh, C, 0.3);
                }
            }
            for (var i = 0; i < HOPS.Length; i++)
            {
                double x = HOPS[i][0], y = HOPS[i][1], t0 = WIND + i * GAP;
                // the leap: the bolt races out from the last node with a hot head
                if (t >= t0 && t < on(i))
                {
                    var u = ease.outQuad((t - t0) / LEAP);
                    var b = shape(i, -1);
                    var trunk = new Bolt();
                    trunk.paths.Add(b.paths[0]);
                    stroke(p, trunk, 1, C, 0.75, new StrokeOpts { upTo = u });
                    var tp = b.paths[0].pts;
                    var hp = tp[(int)Math.Min(tp.Count - 1, Math.Floor(u * (tp.Count - 1)))];
                    p.circle(hp[0], hp[1], 2, WHITE);
                    p.glow(hp[0], hp[1], 16, C[5], 0.7);
                }
                var k = level(i, t);
                if (k > 0)
                {
                    stroke(p, shape(i, f2), k, C, 0.75);
                }
                else if (t >= off(i) + BREAK && t < off(i) + BREAK + 0.35)
                {
                    // the spent channel: a dotted trace that cools and goes
                    var g = 1 - (t - off(i) - BREAK) / 0.35;
                    var b = shape(i, Math.Floor((off(i) + BREAK) * 15));
                    trace(p, b.paths[0].pts, g > 0.5 ? C[4] : C[2], g * 0.9);
                }
                // the target: a flash as the bolt lands, then a node with arcs crawling over it and down to the floor
                var a = t - on(i);
                if (a >= 0 && a < 0.09)
                {
                    var q = a / 0.09;
                    p.circle(x, y, 6 * (1 - q) + 1.5, C[5]);
                    p.circle(x, y, 5 * (1 - q), WHITE);
                    sparkle(p, x, y, round(10 * (1 - q)), C[6], C[4], 0.6);
                }
                if (k > 0.05)
                {
                    var r = (2.6 + sin(t * 47 + i) * 0.7) * k;
                    p.circle(x, y, r + 1.5, C[2]);
                    p.circle(x, y, r + 0.7, C[5]);
                    p.circle(x, y, r * 0.6, WHITE);
                    p.glow(x, y, 26, C[4], 0.6 * k);
                    p.glow(x, y, 8, C[6], 0.5 * k);
                    // arcs crawl over the target as if over a body caught in the current
                    var r2 = rng(seed, 11, i, f);
                    for (var j = 0; j < (t - on(i) < 0.12 ? 2 : 1); j++)
                    {
                        var a0 = r2.range(0, TAU);
                        var a1 = a0 + r2.sign() * r2.range(0.5, 1);
                        double d0 = r2.range(4, 6), d1 = r2.range(5, 8);
                        crackle(p, zigzag(r2, x + cos(a0) * d0, y + sin(a0) * d0, x + cos(a1) * d1, y + sin(a1) * d1, 0.35, 0), r2.range(0.45, 0.7) * k, C, 0.25);
                    }
                    if (r2.next() < 0.3 * k)
                    {
                        var gx = ground[i] + r2.range(-3, 3);
                        crackle(p, zigzag(r2, x + r2.range(-2, 2), y + 3, gx, -0.5, 0.3, 0.35), 0.75 * k, C, 0.35);
                        p.glow(gx, -1, 12, C[5], 0.5 * k);
                        p.px(gx, -1, WHITE);
                    }
                }
            }
            ps.draw(p, "front");
            hot.draw(p, "front");
            lights.draw(p);
        }
    }
}
