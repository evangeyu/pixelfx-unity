// The break recipe (a white frame, the ice flung apart as shards with ice dust and glints) is adapted from
// Sprite Fusion's open-source ice (https://www.spritefusion.com/pixel-art-vfx/ice), MIT License,
// Copyright (c) 2026 Hugo Duprez.
// port-of: src/fx/ice/icicle-fall.js@108d204e2082c457a439f08e00fc53cf01e7b5df
using System;
using System.Collections.Generic;
using static PixelFx.Px;
using static PixelFx.Effects.IceLib;

namespace PixelFx.Effects
{
    public sealed class IcicleFall : Effect
    {
        public const string ID = "ice/icicle-fall";

        private static readonly Meta META = new Meta
        {
            name = "Icicle fall",
            desc = "An icicle drips and trembles, snaps off its frosted root, drops, stabs the floor and bursts into skidding shards, splinters and rolling frost.",
            tags = new[] { "ice", "icicle", "fall", "trap", "shatter", "one-shot" },
            size = new double[] { 152, 120 },
            origin = new double[] { 76, 100 },
            duration = 2.6,
            loop = false,
            fps = 30,
            bg = "ground",
            options = new Opts { ["palette"] = new[] { "#151a3d", "#212f6b", "#2c58aa", "#3a8bd8", "#62c8f4", "#a6ecff", "#dcfbff", "#ffffff" }, ["seed"] = 4.0 },
        };

        public override Meta meta => META;

        private const double ROOT = -80, LEN = 36, W = 12; // where it hangs, how long, how wide at the root
        private const double DRIP = 0.16, TREMBLE = 0.3, SNAP = 0.6, FREE = SNAP + 0.04;
        private static readonly double FALL_T = Math.Sqrt((2 * (-ROOT - LEN)) / GRAVITY), IMPACT = FREE + FALL_T;
        private static readonly double[] CUTS = { 0.3, 0.58, 0.8 };
        private static readonly double[][] STREAKS = { new double[] { -3, 0.7 }, new double[] { 0.5, 1 }, new double[] { 4, 0.6 } };
        private static readonly Func<double, bool> FarHalf = a => sin(a) < 0, NearHalf = a => sin(a) >= 0;

        private sealed class IcicleOpts
        {
            public double tilt, cut, glint = -1;
            public bool white;
        }

        // the icicle: a rippled taper hanging from (x, top), lit down its left side with a bright core streak, rings of
        // light at the ripples, deep on the right, a dark rim. white flashes it; cut hides the top rows (snapped root).
        private static void icicle(Painter p, int[] C, double x, double top, double len, double w, IcicleOpts opts)
        {
            double hw(double u) => (w / 2) * pow(1 - u, 0.75) * (1 + 0.14 * sin(u * 13 + 0.5)) * (u < 0.08 ? 1.15 : 1) + 0.3;
            double tilt = opts.tilt, cut = opts.cut;
            p.shade(x - w / 2 - 4, top - 1, x + w / 2 + 4 + Math.Abs(tilt) * len, top + len + 1, (px, py, o) =>
            {
                double u = (py - top) / len, cx = x + tilt * len * u + 0.7 * sin(u * 6 + 1), s = px - cx;
                if (u < cut || u > 1) return 0;
                var h = hw(u);
                if (Math.Abs(s) > h + 1) return 0;
                if (Math.Abs(s) > h)
                {
                    o.c = C[1];
                    return 0;
                }
                if (opts.white) return o.c = WHITE;
                var q = s / h;
                var ring = sin(u * 13 + 0.5) > 0.7;
                var c = u > 0.88 ? WHITE : q < -0.72 ? C[6] : q < -0.2 ? (ring ? C[7] : C[5]) : q < 0.18 ? (u < 0.72 ? C[7] : C[6]) : q > 0.8 ? C[2] : Math.Abs(q - 0.45) < 0.1 && u > 0.15 && u < 0.6 ? C[5] : q < 0.6 ? C[4] : C[3];
                if (opts.glint >= 0 && q < 0.25 && Math.Abs(u - opts.glint) < 0.06) c = WHITE;
                o.c = c;
                return 0;
            });
        }

        private sealed class Rime
        {
            public double x, h, stub;
        }

        private int[] C;
        private Rng R;
        private Particles ps;
        private Bits bits;
        private Lights lights;
        private Panes panes;
        private readonly List<Rime> rime = new List<Rime>();
        private double t;
        private bool snapped, landed, dripped;

        private void splinter(double x, double y, double vx, int n)
        {
            for (var i = 0; i < n; i++) bits.add(new Bit { kind = B.SHARD, x = x + R.range(-2, 2), y = y - 1, vx = vx * 0.5 + R.range(-45, 45), vy = -R.range(30, 100), g = 0.8, drag = 0.6, bounce = 0.35, life = R.range(0.4, 0.75), a = R.range(0, TAU), va = R.range(-18, 18), s = R.range(1.2, 2.4), c = C[R.Int(4, 7)] });
        }

        public override void create(Opts o)
        {
            C = fit(o.colors("palette"), 8);
            var seed = o.num("seed");
            R = new Rng(seed);
            Func<double, double> floor = _ => 0;
            ps = new Particles(new ParticlesOpts { rng = R, ground = floor, sparks = new[] { C[7], C[6], C[5], C[4] }, haze = C[5] });
            bits = new Bits(floor);
            lights = new Lights();
            panes = new Panes(floor)
            {
                onLand = (q, x, y, v) =>
                {
                    if (v < 100) return;
                    ps.spawn(P.VAPOUR, x, y - 1, R.range(-15, 15), -R.range(2, 8), R.range(0.4, 0.6), C[6], R.range(1.4, 2.2));
                    splinter(x, y, q.vx, 2);
                },
                onCrumble = q => splinter(q.x, 0, q.vx, 3),
            };
            // the rime it hangs from: a frosted crust with stubs of older icicles
            rime.Clear();
            for (var x = -18; x <= 18; x++)
            {
                double h = rand(x, seed, 2), d = Math.Abs(x) / 18.0;
                rime.Add(new Rime { x = x, h = 1 + round((0.6 + h * 1.8) * (1 - d * 0.7)), stub = h < 0.3 && Math.Abs(x) > 7 ? 2 + round(rand(x, 5) * 5 * (1 - d * 0.5)) : 0 });
            }
            t = 0;
            snapped = false;
            landed = false;
            dripped = false;
        }

        private double top() => ROOT + (t < FREE ? 0 : 0.5 * GRAVITY * pow(t - FREE, 2));

        public override void update(double dt, Opts o)
        {
            t += dt;
            // a drop of meltwater swells at the tip and falls
            if (!dripped && t >= DRIP)
            {
                dripped = true;
                bits.add(new Bit { kind = B.DRIP, x = 0.5, y = ROOT + LEN + 1, vy = 20, g = 0.9, life = 1.2, c = C[6] });
            }
            // it trembles: frost sifts down from the root
            if (t > TREMBLE && t < SNAP && R.chance(0.25)) ps.spawn(P.FLAKE, R.range(-6, 6), ROOT + R.range(0, 3), R.range(-8, 8), R.range(5, 20), R.range(0.6, 1.1), R.chance(0.5) ? WHITE : C[6], R.range(0.5, 1.1));
            // it snaps: a crack flashes across the root, chips and a puff burst off
            if (!snapped && t >= SNAP)
            {
                snapped = true;
                lights.add(0, ROOT + 4, 24, WHITE, 0.6, 0.1);
                lights.add(0, ROOT + 4, 32, C[5], 0.4, 0.3);
                for (var i = 0; i < 7; i++)
                {
                    double a = R.range(0, TAU), sp = R.range(30, 110);
                    bits.add(new Bit { kind = B.SHARD, x = R.range(-4, 4), y = ROOT + 2, vx = cos(a) * sp, vy = sin(a) * sp - 20, g = 0.8, drag = 0.8, bounce = 0.3, life = R.range(0.5, 0.9), a = R.range(0, TAU), va = R.range(-20, 20), s = R.range(1, 2), c = C[R.Int(5, 7)] });
                }
                for (var i = 0; i < 3; i++) ps.spawn(P.VAPOUR, R.range(-5, 5), ROOT + 2, R.range(-25, 25), R.range(-5, 5), R.range(0.4, 0.7), C[6], R.range(1.6, 2.6));
                for (var i = 0; i < 5; i++) ps.spawn(P.FLAKE, R.range(-6, 6), ROOT + 2, R.range(-30, 30), R.range(-20, 20), R.range(0.6, 1.2), R.chance(0.5) ? WHITE : C[6], R.range(0.5, 1.3));
            }
            // falling: it sheds frost motes that hang in the air behind it
            if (t > FREE && t < IMPACT && R.chance(0.5))
            {
                var tp = top();
                ps.spawn(P.MOTE, R.range(-3, 3), tp + R.range(0, LEN * 0.6), R.range(-10, 10), R.range(-40, -10), R.range(0.2, 0.35), R.chance(0.5) ? C[6] : C[5], 0.6);
            }
            // it stabs the floor and bursts
            if (!landed && t >= IMPACT)
            {
                landed = true;
                const double tp = -LEN;
                lights.add(0, -16, 46, WHITE, 0.85, 0.12);
                lights.add(0, -16, 58, C[4], 0.5, 0.5);
                // the icicle in pieces: cut across its length, then down the middle
                var parts = new List<List<double[]>> { new List<double[]> { new[] { -W / 2, tp }, new[] { W / 2, tp }, new[] { 0.5, 0 } } };
                foreach (var v in CUTS)
                {
                    var next = new List<List<double[]>>();
                    foreach (var poly in parts) next.AddRange(splitPoly(poly, 0, tp + LEN * v + R.range(-2, 2), R.range(-0.4, 0.4)));
                    parts = next;
                }
                var halves = new List<List<double[]>>();
                foreach (var poly in parts)
                {
                    if (centroid(poly).area > 22)
                    {
                        var cm = centroid(poly);
                        halves.AddRange(splitPoly(poly, cm.x, cm.y, Math.PI / 2 + R.range(-0.5, 0.5)));
                    }
                    else halves.Add(poly);
                }
                parts = halves;
                foreach (var part in parts)
                {
                    var m = centroid(part);
                    var side = m.x < 0.5 ? -1 : 1;
                    var low = clamp(-m.y / LEN);
                    var rel = new List<double[]>();
                    foreach (var pt in part) rel.Add(new[] { pt[0] - m.x, pt[1] - m.y });
                    panes.add(new Pane
                    {
                        pts = rel, x = m.x, y = m.y, vx = side * R.range(30, 110) + R.range(-15, 15), vy = -R.range(70, 200) * (0.4 + low), a = 0, va = R.range(-12, 12), f = R.range(-0.7, 0.7), vf = R.range(-8, 8),
                        lit = 0.75, g = 0.9, drag = 0.6, bounce = 0.35, solid = true, ridge = Math.PI / 2, brittle = 2, crumble = R.range(0.15, 0.45), life = R.range(1, 1.4),
                    });
                }
                var ramp = new[] { C[1], C[3], C[4], C[6], C[7] };
                for (var i = 0; i < 52; i++)
                {
                    double a = -Math.PI / 2 + R.range(-1.25, 1.25), sp = R.range(60, 230);
                    bits.add(new Bit { kind = R.chance(0.15) ? B.CHUNK : B.SHARD, x = R.range(-3, 3), y = -R.range(1, 10), vx = cos(a) * sp, vy = sin(a) * sp, g = 0.85, drag = 0.6, bounce = 0.32, life = R.range(0.6, 1.2), a = R.range(0, TAU), va = R.range(-22, 22), s = R.range(1.2, 3), c = C[R.Int(4, 7)], ramp = ramp });
                }
                for (var i = 0; i < 10; i++)
                {
                    var s = R.sign();
                    ps.spawn(P.VAPOUR, s * R.range(0, 8), -R.range(1, 6), s * R.range(25, 90), -R.range(2, 14), R.range(0.6, 1.1), C[6], R.range(2.2, 3.8));
                }
                for (var i = 0; i < 12; i++) ps.spawn(P.FLAKE, R.range(-6, 6), -R.range(2, 16), R.range(-70, 70), -R.range(30, 110), R.range(1, 1.5), R.chance(0.6) ? WHITE : C[6], R.range(0.5, 1.5));
                for (var i = 0; i < 6; i++) ps.spawn(P.STAR, R.range(-24, 24), -R.range(4, 34), R.range(-10, 10), -R.range(4, 14), R.range(0.4, 0.8), R.chance(0.5) ? WHITE : C[6], R.range(1, 2.2));
            }
            if (landed && t < IMPACT + 0.9 && R.chance(0.08) && bits.list.Count > 0)
            {
                var b = R.pick(bits.list);
                ps.spawn(P.STAR, b.x, b.y - 1, 0, -3, R.range(0.2, 0.4), R.chance(0.5) ? WHITE : C[6], R.range(0.6, 1.4));
            }
            ps.update(dt);
            bits.update(dt);
            panes.update(dt);
            lights.update(dt);
            endBy(t, META.duration, ps, bits, panes);
        }

        public override void drawBack(Painter p, double tt, Opts o)
        {
            // its shadow gathers on the floor as it comes down
            if (t > TREMBLE && t < IMPACT + 0.05)
            {
                double k = t < FREE ? seg(t, TREMBLE, FREE) * 0.35 : 0.35 + 0.65 * seg(t, FREE, IMPACT), rx = 3 + 7 * k;
                for (var x = Math.Floor(-rx); x <= rx; x++)
                {
                    var f = 1 - pow(x / rx, 2);
                    p.blend(x + 0.5, 0, C[0], 0.7 * k * f);
                    if (Math.Abs(x) < rx * 0.7) p.blend(x + 0.5, 1, C[0], 0.45 * k * f);
                }
            }
            // frost splashed across the floor where it struck, melting away
            if (t >= IMPACT)
            {
                double g = ease.outCubic(seg(t, IMPACT, IMPACT + 0.25)), outv = 1 - smooth(IMPACT + 0.8, IMPACT + 1.5, t);
                for (var x = -26; x <= 26; x++)
                {
                    double d = Math.Abs(x + 0.5) / 26, h = rand(x, 23), a = outv * clamp((g * 1.15 - d) / 0.15);
                    if (a <= 0) continue;
                    p.dot(x, 0, h < 0.35 || d > g - 0.12 ? WHITE : C[6], a);
                    if (h < 0.4)
                        for (var j = 1; j <= round((1 + rand(x, 3) * 2.5) * (1 - d)); j++) p.dot(x + Math.Sign(x) * (j > 1 ? 1 : 0), -j, j > 1 ? WHITE : C[5], a);
                    for (var j = 1; j <= round((2 + rand(x, 7) * 3) * (1 - d * 0.6)); j++) p.dot(x, j, j < 2 ? C[5] : C[4], a * (1.1 - j / 6.0));
                }
                var k = seg(t, IMPACT, IMPACT + 0.35);
                if (k < 1) band(p, 0, 0.5, 6 + 34 * ease.outCubic(k), 0.18, Math.Max(1, 4 * (1 - k)), 1.1 - k, new[] { C[3], C[4], C[5], C[6] }, FarHalf);
            }
            ps.draw(p, "back");
        }

        public override void draw(Painter p, double tt, Opts o)
        {
            // the rime it hangs from, fading at the end
            var ra = 1 - smooth(META.duration - 0.7, META.duration - 0.2, t);
            foreach (var r in rime)
            {
                // a lumpy crust: white on top, pale below, a deep underside; little icicles hang off it
                for (var j = 0; j < r.h + 1; j++) p.dot(r.x, ROOT - 1 - j, j == r.h ? WHITE : j == r.h - 1 ? C[6] : j == 0 ? C[3] : C[5], ra);
                for (var j = 0; j < r.stub; j++) p.dot(r.x, ROOT + j, j == r.stub - 1 ? WHITE : j == 0 ? C[5] : C[4], ra);
                if (r.stub > 4) p.dot(r.x + 1, ROOT, C[3], ra);
            }
            // the snapped root: a jagged stub left behind
            if (snapped)
                for (var x = -W / 2 + 1; x <= W / 2 - 1; x++)
                {
                    var L = 1 + round(rand(x, 77) * 2.5);
                    for (var j = 0; j < L; j++) p.dot(x, ROOT + j, j == L - 1 ? (t < SNAP + 0.15 ? WHITE : C[6]) : x < 0 ? C[5] : C[3], ra);
                }
            p.glow(0, ROOT, 18, C[4], 0.3 * ra);
            if (t >= IMPACT)
            {
                var k = seg(t, IMPACT, IMPACT + 0.35);
                if (k < 1) band(p, 0, 0.5, 6 + 34 * ease.outCubic(k), 0.18, Math.Max(1, 4 * (1 - k)), 1.1 - k, new[] { C[3], C[4], C[5], C[6] }, NearHalf, k < 0.15);
                if (t < IMPACT + 0.22) sparkle(p, 0.5, -3, 10 * ease.outBack(Math.Min(1, (t - IMPACT) / 0.05)) * (1 - (t - IMPACT) / 0.22), C[6], C[4], 0.7);
            }
            if (t < IMPACT)
            {
                // the icicle: trembling before it snaps, then falling with a streak of air behind it
                var tp = top();
                var jx = t > TREMBLE && t < SNAP ? (Math.Floor(t * 36) % 2 != 0 ? 1 : 0) * round(seg(t, TREMBLE, SNAP) * 1.4 + 0.4) : 0;
                var falling = t >= FREE;
                var sp = falling ? GRAVITY * (t - FREE) : 0;
                if (falling)
                    foreach (var st in STREAKS)
                    {
                        double dx = st[0], k = st[1], L = Math.Min(30, sp * 0.07) * k;
                        if (L > 2) p.line(dx, tp - L, dx, tp + 3, colorFn(u => u > 0.75 ? C[6] : u > 0.4 ? C[4] : C[3]));
                    }
                var gl = (t - 0.04) / 0.3;
                icicle(p, C, jx + 0.5, tp, LEN, W, new IcicleOpts { white = t >= IMPACT - 0.025 || (t >= SNAP && t < SNAP + 0.03), glint = gl >= 0 && gl <= 1 ? gl : -1 });
                if (snapped && t < SNAP + 0.12) p.line(-W / 2 - 1, ROOT + 1, W / 2 + 1, ROOT + 1, WHITE);
                p.glow(0.5, tp + LEN * 0.5, 20, C[4], 0.28);
                // the drop of meltwater swelling at the tip
                if (t < DRIP)
                {
                    var s = seg(t, 0, DRIP);
                    p.dot(0.5, ROOT + LEN + 1, C[6], s);
                    if (s > 0.6) p.px(0.5, ROOT + LEN + 2, WHITE);
                }
            }
            panes.draw(p, C);
            bits.draw(p);
            ps.draw(p, "front");
            lights.draw(p);
        }
    }
}
