// The crack-and-burst recipe (cracks walking out from the point of impact, a white frame, the ice flung apart
// as shards with ice dust and glints) is adapted from Sprite Fusion's open-source ice
// (https://www.spritefusion.com/pixel-art-vfx/ice), MIT License, Copyright (c) 2026 Hugo Duprez.
// port-of: src/fx/ice/ice-shatter.js@0167dbb72c3374ef1826c6d5fffeb3bd96628822
using System;
using System.Collections.Generic;
using static PixelFx.Px;
using static PixelFx.Effects.IceLib;

namespace PixelFx.Effects
{
    public sealed class IceShatter : Effect
    {
        public const string ID = "ice/ice-shatter";

        private static readonly Meta META = new Meta
        {
            name = "Ice shatter",
            desc = "A block of ice takes a hit from the left: it jolts, cracks race over its faces, it flashes white and bursts into chunks that tumble, bounce and skid off in a roll of ice dust.",
            tags = new[] { "ice", "shatter", "break", "destroy", "impact", "directional", "one-shot" },
            size = new double[] { 224, 112 },
            origin = new double[] { 68, 90 },
            duration = 2.8,
            loop = false,
            fps = 30,
            bg = "ground",
            options = new Opts { ["palette"] = new[] { "#151a3d", "#212f6b", "#2c58aa", "#3a8bd8", "#62c8f4", "#a6ecff", "#dcfbff", "#ffffff" }, ["seed"] = 6.0 },
        };

        public override Meta meta => META;

        private const double HIT = 0.26, CRACK2 = 0.4, SHIVER = 0.54, FLASH = 0.62, BURST = 0.68;

        private static List<double[]> poly(params double[] xy)
        {
            var l = new List<double[]>();
            for (var i = 0; i < xy.Length; i += 2) l.Add(new[] { xy[i], xy[i + 1] });
            return l;
        }

        // the block, seen from the front and a little above: a front face, a top, a side in shadow
        private static readonly List<double[]> FRONT = poly(-16, 0, -16, -28, 12, -28, 12, 0);
        private static readonly List<double[]> TOP = poly(-16, -28, -8, -34, 20, -34, 12, -28);
        private static readonly List<double[]> SIDE = poly(12, 0, 12, -28, 20, -34, 20, -6);
        private static readonly List<double[]> SIL = poly(-16, 0, -16, -28, -8, -34, 20, -34, 20, -6, 12, 0);
        private static readonly List<double[]> RIM = poly(-17, 1, -17, -28.5, -8.3, -35.2, 21, -35.2, 21, -5.6, 12.5, 1);
        private static readonly double[] HIT_AT = { -16, -15 };
        private static readonly List<double[]> PLANE = poly(-16, -21, -5, -28, 3, -13, -16, -9); // a fracture plane inside, lighter
        private static readonly List<double[]> SHADE = poly(5, -28, 12, -28, 12, -10); // the far corner in shadow

        private sealed class Scuff
        {
            public double x, t;
        }

        private int[] C, RAMP;
        private Rng R;
        private Particles ps;
        private Bits bits;
        private Lights lights;
        private Panes panes;
        private readonly List<Scuff> scuffs = new List<Scuff>();
        // the ice's insides: veins of frost and trapped bubbles in the front face
        private readonly List<double[]> veins = new List<double[]>(), bubbles = new List<double[]>();
        private List<List<double[]>> cracks, cracks2;
        private double t;
        private bool struck, burst, wave2, white;

        private static bool inside(double x, double y) => inPoly(SIL, x, y);

        private void splinter(double x, double y, double vx, int n)
        {
            for (var i = 0; i < n; i++) bits.add(new Bit { kind = B.SHARD, x = x + R.range(-2, 2), y = y - 1, vx = vx * 0.6 + R.range(-35, 45), vy = -R.range(30, 100), g = 0.8, drag = 0.6, bounce = 0.35, life = R.range(0.4, 0.8), a = R.range(0, TAU), va = R.range(-18, 18), s = R.range(1.2, 2.4), c = C[R.Int(4, 7)] });
        }

        public override void create(Opts o)
        {
            C = fit(o.colors("palette"), 8);
            RAMP = new[] { C[1], C[3], C[4], C[6], C[7] };
            R = new Rng(o.num("seed"));
            Func<double, double> floor = _ => 0;
            ps = new Particles(new ParticlesOpts { rng = R, ground = floor, sparks = new[] { C[7], C[6], C[5], C[4] }, haze = C[5] });
            bits = new Bits(floor);
            lights = new Lights();
            scuffs.Clear();
            panes = new Panes(floor)
            {
                onLand = (q, x, y, v) =>
                {
                    // a chunk hitting the floor: a puff of ice dust, a few splinters, sometimes a glint
                    if (v < 100) return;
                    ps.spawn(P.VAPOUR, x, y - 1, q.vx * 0.3 + R.range(-15, 15), -R.range(2, 10), R.range(0.4, 0.7), C[6], R.range(1.6, 2.8));
                    splinter(x, y, q.vx, 2);
                    if (R.chance(0.3)) ps.spawn(P.STAR, x, y - 3, 0, -5, R.range(0.2, 0.4), WHITE, R.range(0.8, 1.6));
                },
                onSkid = (q, x, y) =>
                {
                    // sliding chunks scuff frost onto the floor
                    if (R.chance(0.5)) scuffs.Add(new Scuff { x = round(x + R.range(-1, 1)), t = 0 });
                },
                onCrumble = q =>
                {
                    splinter(q.x, 0, q.vx, 3);
                    ps.spawn(P.VAPOUR, q.x, -1, R.range(-10, 14), -R.range(2, 6), R.range(0.4, 0.7), C[6], R.range(1.2, 2));
                },
            };
            veins.Clear();
            bubbles.Clear();
            for (var k = 0; k < 3; k++)
            {
                double x = R.range(-12, 8), y = R.range(-24, -6), a = R.range(0, TAU);
                for (var i = 0; i < 9; i++)
                {
                    a += R.range(-0.6, 0.6);
                    x += cos(a) * 1.5;
                    y += sin(a) * 1.2;
                    if (x < -14 || x > 10 || y < -26 || y > -2) break;
                    veins.Add(new[] { Math.Floor(x), Math.Floor(y) });
                }
            }
            for (var k = 0; k < 5; k++) bubbles.Add(new double[] { R.Int(-12, 8), R.Int(-23, -4), R.chance(0.4) ? 1 : 0 });
            cracks = fractures(R, inside, HIT_AT[0] + 1, HIT_AT[1], 4, new FractureOpts { len = 8, a0 = -0.9, spread = 1.9 });
            cracks2 = fractures(R, inside, HIT_AT[0] + 1, HIT_AT[1], 6, new FractureOpts { len = 18, a0 = -1.3, spread = 2.7, fork = 0.16 });
            t = 0;
            struck = false;
            burst = false;
            wave2 = false;
            white = false;
        }

        private int jolt() => t >= HIT && t < HIT + 0.05 ? 2 : t >= HIT + 0.05 && t < HIT + 0.12 ? 1 : t >= SHIVER && t < FLASH ? (Math.Floor(t * 40) % 2 != 0 ? 1 : 0) : 0;

        // the block: shaded faces, frost veins and bubbles inside, lit edges, a dark rim
        private void drawBlock(Painter p)
        {
            if (t >= BURST) return;
            var jx = jolt();
            var wh = t >= FLASH;
            var sweep = -40 + 70 * seg(t, 0.04, 0.3);
            List<double[]> sh(List<double[]> pts)
            {
                var l = new List<double[]>(pts.Count);
                foreach (var pt in pts) l.Add(new[] { pt[0] + jx, pt[1] });
                return l;
            }
            // rim
            p.poly(sh(RIM), C[0]);
            if (wh)
            {
                p.poly(sh(SIL), WHITE);
                return;
            }
            // the front: lit at the top, deep at the foot, the far edges showing through, a fracture plane catching
            // light, reflections streaked across the upper left
            p.poly(sh(FRONT), colorFn((x, y) =>
            {
                double lx = x - jx, d = lx + y * 0.8;
                if (Math.Abs(d - sweep) < 1.3 && y < -6) return WHITE;
                if (y < -9 && (Math.Abs(d + 21) < 1.1 || Math.Abs(d + 16.5) < 0.6)) return C[6];
                if (((Math.Abs(lx + 7.5) < 0.5 && y < -6) || (Math.Abs(y + 5.5) < 0.5 && lx > -8)) && (Math.Floor(lx) + Math.Floor(y)) % 2 == 0) return C[5];
                if (inPoly(PLANE, lx, y)) return y < -25.5 ? C[6] : C[5];
                if (inPoly(SHADE, lx, y)) return C[3];
                return y < -25.5 ? C[5] : y < -8 ? C[4] : y < -2.5 ? C[3] : C[2];
            }));
            p.poly(sh(TOP), colorFn((x, y) => y > -29.5 ? C[7] : y < -32.5 ? C[5] : rand(Math.Floor(x), Math.Floor(y), 3) < 0.08 ? C[7] : C[6]));
            p.poly(sh(SIDE), colorFn((x, y) =>
            {
                var lx = x - jx;
                return lx < 13.5 ? C[3] : Math.Abs(lx - 16.5) < 0.6 && y < -8 ? C[3] : y > (lx - 12) * -0.75 - 3 ? C[1] : C[2];
            }));
            foreach (var v in veins) p.px(v[0] + jx, v[1], C[5]);
            foreach (var bb in bubbles)
            {
                p.px(bb[0] + jx, bb[1], C[6]);
                if (bb[2] != 0)
                {
                    p.px(bb[0] + jx + 1, bb[1], C[5]);
                    p.px(bb[0] + jx, bb[1] + 1, C[5]);
                }
            }
            void E(double ax, double ay, double bx, double by, int c) => p.line(ax + jx, ay, bx + jx, by, c);
            E(-16, -28, 12, -28, WHITE);
            E(-16, -28, -8, -34, C[6]);
            E(-8, -34, 20, -34, C[5]);
            E(12, -28, 20, -34, C[7]);
            E(-16, -1, -16, -28, C[5]);
            E(12, -1, 12, -28, C[6]);
            E(20, -6, 20, -34, C[3]);
            E(13, -1, 20, -6, C[1]);
            if (t >= HIT) drawFractures(p, cracks, (t - HIT) * 170, C, new DrawFractureOpts { ox = jx });
            if (t >= CRACK2) drawFractures(p, cracks2, (t - CRACK2) * 200, C, new DrawFractureOpts { ox = jx });
        }

        // the floor: a frost patch where the block stands, frost scuffed along by sliding chunks
        private void drawFloor(Painter p)
        {
            var outv = 1 - smooth(BURST + 0.6, BURST + 1.5, t);
            if (outv > 0)
                for (var x = -22; x <= 26; x++)
                {
                    double d = Math.Abs(x - 2) / 24.0, h = rand(x, 41), a = outv * clamp((1.1 - d) / 0.25);
                    if (a <= 0) continue;
                    p.dot(x, 0, h < 0.35 ? WHITE : C[6], a);
                    if (h < 0.4 && (x < -16 || x > 20)) p.dot(x, -1, C[5], a);
                    for (var j = 1; j <= 1 + round(rand(x, 7) * 3 * (1 - d)); j++) p.dot(x, j, j < 2 ? C[5] : C[4], a * (1 - j / 5.0));
                }
            foreach (var s in scuffs)
            {
                var a = 1 - s.t / 0.9;
                if (a > 0)
                {
                    p.dot(s.x, 0, s.t < 0.15 ? WHITE : C[6], a);
                    p.dot(s.x, 1, C[4], a * 0.6);
                }
            }
        }

        // chunks of each face, cut at random
        private List<List<double[]>> chop(List<double[]> pts, double max, int depth)
        {
            var c = centroid(pts);
            if (c.area < max || depth > 4) return new List<List<double[]>> { pts };
            var output = new List<List<double[]>>();
            foreach (var q in splitPoly(pts, c.x + R.range(-1, 1), c.y + R.range(-1, 1), R.range(0, Math.PI))) output.AddRange(chop(q, max, depth + 1));
            return output;
        }

        private void explode()
        {
            // chunks of each face, cut at random, flung away from the hit, mostly right and up
            foreach (var (face, tone, max) in new[] { (FRONT, 0.6, 46.0), (TOP, 1.0, 40.0), (SIDE, 0.3, 46.0) })
                foreach (var part in chop(face, max, 0))
                {
                    var m = centroid(part);
                    double dx = m.x - HIT_AT[0], dy = m.y - HIT_AT[1], d = orOne(hypot(dx, dy)), sp = R.range(50, 150) * (0.7 + 0.3 * (1 - d / 40));
                    var rel = new List<double[]>();
                    foreach (var pt in part) rel.Add(new[] { pt[0] - m.x, pt[1] - m.y });
                    panes.add(new Pane
                    {
                        pts = rel, x = m.x, y = m.y, vx = (dx / d) * sp * 0.9 + R.range(40, 110), vy = (dy / d) * sp * 0.4 - R.range(60, 200),
                        a = 0, va = R.range(-10, 10), f = R.range(-0.9, 0.9), vf = R.range(-7, 7), tone = tone, lit = tone, g = 0.9, drag = 0.5, bounce = 0.38, solid = true, brittle = 3, crumble = R.range(0.25, 0.6), life = R.range(1.5, 1.9),
                    });
                }
            for (var i = 0; i < 46; i++)
            {
                double x = R.range(-15, 19), y = -R.range(1, 33), dx = x - HIT_AT[0], dy = y - HIT_AT[1], d = orOne(hypot(dx, dy)), sp = R.range(60, 200);
                if (!inside(x, y)) continue;
                bits.add(new Bit { kind = R.chance(0.15) ? B.CHUNK : B.SHARD, x = x, y = y, vx = (dx / d) * sp * 0.8 + R.range(20, 90), vy = (dy / d) * sp * 0.4 - R.range(60, 240), g = 0.85, drag = 0.6, bounce = 0.32, life = R.range(0.8, 1.4), a = R.range(0, TAU), va = R.range(-22, 22), s = R.range(1.2, 3.4), c = C[R.Int(4, 7)], ramp = RAMP });
            }
            // ice dust rolls out along the floor, vapour hangs where it stood, a flurry, glints, a flash of light
            for (var i = 0; i < 9; i++) ps.spawn(P.VAPOUR, R.range(-6, 18), -R.range(1, 6), R.range(10, 130), -R.range(2, 12), R.range(0.6, 1.1), C[6], R.range(2.2, 3.8));
            for (var i = 0; i < 5; i++) ps.spawn(P.DUST, R.range(-6, 16), -R.range(1, 4), R.range(30, 110), -R.range(2, 8), R.range(0.5, 0.9), C[5], R.range(1.6, 2.8));
            for (var i = 0; i < 4; i++) ps.spawn(P.VAPOUR, R.range(-8, 18), -R.range(8, 28), R.range(-10, 50), -R.range(8, 24), R.range(0.6, 1), C[6], R.range(2.6, 4));
            for (var i = 0; i < 16; i++)
            {
                double a = R.range(-Math.PI * 0.9, -0.1), sp = R.range(40, 140);
                ps.spawn(P.FLAKE, R.range(-8, 16), -R.range(6, 28), cos(a) * sp + 20, sin(a) * sp, R.range(1, 1.6), R.chance(0.6) ? WHITE : C[6], R.range(0.5, 1.6));
            }
            for (var i = 0; i < 7; i++) ps.spawn(P.STAR, R.range(-14, 40), -R.range(4, 40), R.range(-8, 16), -R.range(4, 16), R.range(0.4, 0.8), R.chance(0.5) ? WHITE : C[6], R.range(1, 2.4));
            lights.add(2, -17, 64, WHITE, 0.85, 0.14);
            lights.add(16, -18, 86, C[4], 0.5, 0.55);
        }

        public override void update(double dt, Opts o)
        {
            t += dt;
            // the hit: a flash on the left face, chips and sparks thrown back, the block jolts
            if (!struck && t >= HIT)
            {
                struck = true;
                lights.add(HIT_AT[0], HIT_AT[1], 24, WHITE, 0.6, 0.08);
                lights.add(HIT_AT[0] + 6, HIT_AT[1], 40, C[5], 0.4, 0.3);
                for (var i = 0; i < 12; i++)
                {
                    double a = Math.PI + R.range(-0.9, 0.9), sp = R.range(50, 120);
                    ps.spawn(P.SPARK, HIT_AT[0] - 1, HIT_AT[1], cos(a) * sp, sin(a) * sp - 40, R.range(0.15, 0.4));
                }
                for (var i = 0; i < 6; i++)
                {
                    double a = Math.PI + R.range(-1, 0.8), sp = R.range(40, 100);
                    bits.add(new Bit { kind = B.SHARD, x = HIT_AT[0] - 1, y = HIT_AT[1] + R.range(-2, 2), vx = cos(a) * sp, vy = sin(a) * sp - 60, g = 0.85, drag = 0.6, bounce = 0.3, life = R.range(0.5, 0.9), a = R.range(0, TAU), va = R.range(-20, 20), s = R.range(1.2, 2.4), c = C[R.Int(5, 7)] });
                }
            }
            if (!wave2 && t >= CRACK2)
            {
                wave2 = true;
                lights.add(0, -16, 36, C[6], 0.35, 0.15);
                for (var i = 0; i < 3; i++) bits.add(new Bit { kind = B.SHARD, x = R.range(-14, 18), y = -R.range(4, 30), vx = R.range(-30, 30), vy = -R.range(10, 50), g = 0.85, drag = 0.6, bounce = 0.3, life = R.range(0.4, 0.7), a = R.range(0, TAU), va = R.range(-20, 20), s = R.range(1, 2), c = C[R.Int(5, 7)] });
            }
            if (!white && t >= FLASH)
            {
                white = true;
                lights.add(2, -17, 44, WHITE, 0.7, 0.08);
            }
            if (!burst && t >= BURST)
            {
                burst = true;
                explode();
            }
            // glints wink on the settling debris
            if (burst && t < BURST + 1 && R.chance(0.08) && bits.list.Count > 0)
            {
                var b = R.pick(bits.list);
                ps.spawn(P.STAR, b.x, b.y - 1, 0, -3, R.range(0.2, 0.4), R.chance(0.5) ? WHITE : C[6], R.range(0.6, 1.5));
            }
            for (var i = scuffs.Count - 1; i >= 0; i--)
                if ((scuffs[i].t += dt) > 0.9) scuffs.RemoveAt(i);
            ps.update(dt);
            bits.update(dt);
            panes.update(dt);
            lights.update(dt);
            endBy(t, META.duration, ps, bits, panes);
        }

        public override void drawBack(Painter p, double tt, Opts o)
        {
            drawFloor(p);
            ps.draw(p, "back");
        }

        public override void draw(Painter p, double tt, Opts o)
        {
            drawBlock(p);
            // the hit: a star and a short flare on the left face
            var h = t - HIT;
            if (h >= 0 && h < 0.2)
            {
                sparkle(p, HIT_AT[0] - 1, HIT_AT[1], 9 * ease.outBack(Math.Min(1, h / 0.04)) * (1 - h / 0.2), C[6], C[4], 0.7);
                if (h < 0.08) flare(p, HIT_AT[0] - 1, HIT_AT[1], 14 * (1 - h / 0.08), 1 - h / 0.08, C);
            }
            // cold light in the ice, brighter as it cracks; a pool on the floor
            double k = 1 - smooth(BURST, BURST + 0.4, t), crk = smooth(HIT, FLASH, t);
            if (k > 0)
            {
                p.glow(2, -17, 34, C[4], (0.16 + 0.22 * crk) * k);
                p.glow(2, -2, 30, C[4], 0.14 * k);
            }
            if (t >= FLASH && t < BURST + 0.12) flare(p, 2, -17, 26 * (1 - clamp((t - FLASH) / 0.18)), 1 - clamp((t - FLASH) / 0.18), C);
            panes.draw(p, C);
            bits.draw(p);
            ps.draw(p, "front");
            lights.draw(p);
        }
    }
}
