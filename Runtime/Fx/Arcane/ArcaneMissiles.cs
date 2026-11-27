// The bolt and its pop (a layered head with spinning rays, a flash disc, a cross, a ring, plasma sparks and stars)
// are adapted from Sprite Fusion's open-source energy bolt (https://www.spritefusion.com/pixel-art-vfx/energy),
// MIT License, Copyright (c) 2026 Hugo Duprez.
// port-of: src/fx/arcane/arcane-missiles.js@e992bce1af5fd7f2f8013cf428458528392d225b
using System;
using System.Collections.Generic;
using static PixelFx.Px;

namespace PixelFx.Effects
{
    public sealed class ArcaneMissiles : Effect
    {
        public const string ID = "arcane/arcane-missiles";

        private static readonly Meta META = new Meta
        {
            name = "Arcane missiles",
            desc = "A volley of violet bolts fans out of the hand, curls round on twisting ribbons and pops on the target one after another.",
            tags = new[] { "arcane", "missile", "projectile", "homing", "volley", "magic", "directional", "one-shot" },
            size = new double[] { 240, 116 },
            origin = new double[] { 26, 88 },
            duration = 1.75,
            loop = false,
            fps = 30,
            bg = "ground",
            actor = 2,
            options = new Opts { ["palette"] = PAL.arcane, ["seed"] = 3.0 },
        };

        public override Meta meta => META;

        private const double HX = 15, HY = -24, TX = 152, TY = -22;
        private const int N = 5, TRAIL = 18;

        private static readonly Pose OPEN = READY.with(Pose.of("x", -3, "crouch", 4, "lean", 4, "fx", 18, "fy", -24, "bx", -6, "by", -22, "ffx", 11, "fbx", -9));
        private static readonly Pose KICK = OPEN.with(Pose.of("fx", 15, "fy", -26, "lean", 2));
        private static readonly Pose GATHER = READY.with(Pose.of("x", -3, "crouch", 4, "lean", -2, "fx", 6, "fy", -24, "bx", 8, "by", -24, "ffx", 9, "fbx", -7));
        private static readonly Act ACT = new Act
        {
            target = new TargetSpec { x = 152 },
            poses = new List<Key>
            {
                new Key(-0.52, READY.with(Pose.of("x", -3))),
                new Key(-0.24, GATHER),
                new Key(0, GATHER.with(Pose.of("crouch", 5))),
                new Key(0.05, KICK, "snap"),
                new Key(0.1, OPEN, "snap"),
                new Key(0.15, KICK, "snap"),
                new Key(0.2, OPEN, "snap"),
                new Key(0.25, KICK, "snap"),
                new Key(0.29, OPEN, "snap"),
                new Key(0.33, KICK, "snap"),
                new Key(0.38, OPEN, "snap"),
                new Key(0.43, KICK, "snap"),
                new Key(0.48, OPEN, "snap"),
                new Key(1.2, OPEN.with(Pose.of("crouch", 3))),
                new Key(1.7, READY.with(Pose.of("x", -3))),
            },
            hits = new List<Hit>
            {
                new Hit { t = 0.77, stop = 0.02, push = 0.7, straw = 4, y = -24, flash = 0.03 },
                new Hit { t = 0.85, stop = 0.02, push = 0.7, straw = 4, y = -24, flash = 0.03 },
                new Hit { t = 0.95, stop = 0.02, push = 0.7, straw = 4, y = -24, flash = 0.03 },
                new Hit { t = 1.08, stop = 0.02, push = 0.7, straw = 4, y = -24, flash = 0.03 },
                new Hit { t = 1.2, stop = 0.07, shake = 0.14, amp = 1, push = 1.4, straw = 9, y = -24 },
            },
        };

        public override Act act => ACT;

        private static readonly double[] FAN = { -1.05, 0.7, -0.5, 1.1, -1.4 };

        private sealed class BoltItem
        {
            public double t0, x, y, vx, vy, hit, tx, ty, tw, acc;
            public bool on;
            public readonly List<double[]> trail = new List<double[]>();
        }

        private sealed class PopItem
        {
            public double t, x, y;
        }

        private int[] C, pick0;
        private Rng R;
        private Particles ps;
        private Lights lights;
        private BoltItem[] bolts;
        private List<PopItem> pops;
        private double t;

        public override void create(Opts o)
        {
            C = fit(o.colors("palette"), 8);
            pick0 = new[] { WHITE, C[6], C[5] };
            R = new Rng(o.num("seed"));
            ps = new Particles(new ParticlesOpts { rng = R, ground = _ => 0, sparks = new[] { WHITE, C[6], C[5], C[4] } });
            lights = new Lights();
            // each bolt leaves the hand on its own heading, then homes in harder and faster until it lands
            bolts = new BoltItem[N];
            for (var i = 0; i < N; i++)
            {
                var a = FAN[i] + R.range(-0.12, 0.12);
                var sp = R.range(130, 165);
                bolts[i] = new BoltItem
                {
                    t0 = 0.05 + i * 0.1, x = HX, y = HY, vx = cos(a) * sp, vy = sin(a) * sp,
                    hit = -1, on = false, tx = TX + R.range(-3, 3), ty = TY + R.range(-6, 6), tw = R.range(0, TAU), acc = 0,
                };
            }
            pops = new List<PopItem>();
            t = 0;
        }

        private void ribbon(Painter p, BoltItem b)
        {
            var pts = b.trail;
            int n = pts.Count;
            var fade = b.hit < 0 ? 1 : 1 - clamp((t - b.hit) / 0.16);
            if (n < 2 || fade <= 0) return;
            for (var i = 0; i < n - 1; i++)
            {
                double x0 = pts[i][0], y0 = pts[i][1], x1 = pts[i + 1][0], y1 = pts[i + 1][1];
                double L = orOne(hypot(x1 - x0, y1 - y0)), nx = -(y1 - y0) / L, ny = (x1 - x0) / L;
                for (double d = 0; d < L; d += 0.5)
                {
                    double u = (i + d / L) / (n - 1), x = x0 + ((x1 - x0) * d) / L, y = y0 + ((y1 - y0) * d) / L, a = (1 - u) * 1.7 * fade;
                    // the body: a capsule that tapers down the tail, white along its middle near the head, cooling outward
                    var w = 2.6 * pow(1 - u, 0.8) + 0.3;
                    for (var q = -w; q <= w; q += 0.5)
                    {
                        var v = Math.Abs(q) / w;
                        p.dot(x + nx * q, y + ny * q, v < 0.35 ? (u < 0.25 ? WHITE : C[6]) : v < 0.7 ? (u < 0.4 ? C[6] : C[5]) : u < 0.5 ? C[5] : C[4], a * (v < 0.7 ? 1 : 0.75));
                    }
                    // two strands twisting round it: bright where they come round the front, dim behind
                    for (var si = 0; si < 2; si++)
                    {
                        double ph = u * 10 - t * 26 + b.tw + si * Math.PI, off = sin(ph) * (w + 1.4);
                        if (cos(ph) > -0.2) p.dot(x + nx * off, y + ny * off, cos(ph) > 0.4 ? (u < 0.35 ? WHITE : C[6]) : C[4], a);
                    }
                }
                if (i % 3 == 0) p.glow(x0, y0, 9 * (1 - (double)i / n) + 3, C[5], 0.3 * (1 - (double)i / n) * fade);
            }
        }

        private void head(Painter p, BoltItem b)
        {
            double x = b.x, y = b.y;
            for (var i = 0; i < 4; i++)
            {
                double a = t * 24 + (i * TAU) / 4 + b.tw, l = 5.5 + 1.5 * sin(t * 50 + i);
                p.line(x + cos(a) * 3.2, y + sin(a) * 3.2, x + cos(a) * l, y + sin(a) * l, C[6]);
            }
            p.circle(x, y, 3.8, C[4]);
            p.circle(x, y, 3, C[5]);
            p.circle(x, y, 2.1, C[6]);
            p.circle(x, y, 1.2, WHITE);
            p.glow(x, y, 24, C[5], 0.6);
            p.glow(x, y, 7, WHITE, 0.4);
        }

        private void pop(Painter p, double q, double x, double y)
        {
            if (q < 0.16)
            {
                var r = 9 * (1 - q / 0.16) + 1.5;
                p.circle(x, y, r + 1.5, C[5]);
                p.circle(x, y, r, WHITE);
            }
            if (q < 0.4)
            {
                var l = 15 * (1 - q / 0.4) + 3;
                for (var d = -l; d <= l; d++)
                {
                    var a = Math.Abs(d) / l;
                    var c = a < 0.3 ? WHITE : a < 0.65 ? C[6] : C[5];
                    p.dot(x + d, y, c, 1.15 - a);
                    p.dot(x, y + d * 0.7, c, 1.15 - a);
                }
            }
            var rr = 3 + 18 * ease.outCubic(q);
            p.ring(x, y, rr + 0.5, Math.Max(1, 3 * (1 - q)), q < 0.3 ? WHITE : C[6], 1.2 - q);
        }

        // the lock: four brackets close on the target and pulse as each bolt lands
        private void lockDraw(Painter p)
        {
            var k = smooth(0, 0.22, t) * (1 - smooth(1.15, 1.45, t));
            if (k <= 0) return;
            double kick = 0;
            foreach (var q in pops) kick = Math.Max(kick, exp(-pow((t - q.t) / 0.06, 2)));
            double r = 9 + 10 * (1 - ease.outCubic(smooth(0, 0.22, t))) + 3 * kick, spin = t * 1.5;
            for (var i = 0; i < 4; i++)
            {
                var a0 = spin + (i * TAU) / 4 - 0.38;
                for (var a = a0; a <= a0 + 0.76; a += 0.06) p.dot(TX + cos(a) * r, TY + sin(a) * r, kick > 0.4 ? WHITE : C[5], k);
            }
            p.glow(TX, TY, 12, C[4], 0.2 * k);
        }

        public override void update(double dt, Opts o)
        {
            t += dt;
            foreach (var b in bolts)
            {
                if (t < b.t0 || b.hit >= 0) continue;
                if (!b.on)
                {
                    b.on = true;
                    lights.add(HX, HY, 28, C[5], 0.7, 0.14);
                    for (var i = 0; i < 4; i++)
                        ps.spawn(P.MOTE, HX, HY,
                            cos(Math.Atan2(b.vy, b.vx) + R.range(-0.6, 0.6)) * R.range(60, 140),
                            sin(Math.Atan2(b.vy, b.vx) + R.range(-0.6, 0.6)) * R.range(60, 140),
                            R.range(0.12, 0.25), C[6], 0.6);
                }
                double age = t - b.t0, dx = b.tx - b.x, dy = b.ty - b.y, d = orOne(hypot(dx, dy));
                double sp = 150 + 560 * age * age, steer = Math.Min(1, (1.4 + 15 * age) * dt);
                b.vx += ((dx / d) * sp - b.vx) * steer;
                b.vy += ((dy / d) * sp - b.vy) * steer;
                b.x += b.vx * dt;
                b.y += b.vy * dt;
                b.trail.Insert(0, new[] { b.x, b.y });
                if (b.trail.Count > TRAIL) b.trail.RemoveAt(b.trail.Count - 1);
                if ((b.acc += dt) > 0.012)
                {
                    b.acc = 0;
                    if (R.chance(0.6)) ps.spawn(P.MOTE, b.x, b.y, -b.vx * 0.08 + R.range(-25, 25), -b.vy * 0.08 + R.range(-25, 25), R.range(0.2, 0.4), R.chance(0.5) ? C[6] : C[5], 0.55);
                }
                if (d < 3 || age > 1.3)
                {
                    b.hit = t;
                    pops.Add(new PopItem { t = t, x = b.x, y = b.y });
                    lights.add(b.x, b.y, 70, C[5], 0.9, 0.3);
                    lights.add(b.x, b.y, 24, WHITE, 0.85, 0.09);
                    for (var i = 0; i < 16; i++)
                    {
                        double a = R.range(0, TAU), v = R.range(80, 230);
                        ps.spawn(P.SPARK, b.x, b.y, cos(a) * v, sin(a) * v - 40, R.range(0.15, 0.45));
                    }
                    for (var i = 0; i < 7; i++)
                    {
                        double a = R.range(-Math.PI, 0.3), v = R.range(40, 140);
                        ps.spawn(i % 2 != 0 ? P.STAR : P.MOTE, b.x, b.y, cos(a) * v, sin(a) * v, R.range(0.25, 0.48), R.pick(pick0), R.range(0.8, 1.6));
                    }
                }
            }
            ps.update(dt);
            lights.update(dt);
        }

        public override void drawBack(Painter p, double _, Opts o)
        {
            // the floor catches the light of each pop
            foreach (var q in pops)
            {
                var k = 1 - clamp((t - q.t) / 0.5);
                if (k > 0) p.glow(q.x, -1, 22, C[5], 0.25 * k * k);
            }
        }

        public override void draw(Painter p, double _, Opts o)
        {
            lockDraw(p);
            foreach (var b in bolts) if (b.on) ribbon(p, b);
            foreach (var b in bolts) if (b.on && b.hit < 0) head(p, b);
            foreach (var q in pops)
            {
                var k = (t - q.t) / 0.35;
                if (k < 1) pop(p, k, q.x, q.y);
            }
            if (t < 0.55) sparkle(p, HX, HY, 3 + 2 * sin(t * 40), C[6], C[5], 0.45 * (1 - t / 0.55));
            ps.draw(p);
            lights.draw(p);
        }
    }
}
