// port-of: src/fx/ice/frost-nova.js@ed3ad0e118a720f167f779bb81d5cb2b2623aab2
using System;
using System.Collections.Generic;
using static PixelFx.Px;

namespace PixelFx.Effects
{
    public sealed class FrostNova : Effect
    {
        public const string ID = "ice/frost-nova";

        private static readonly Meta META = new Meta
        {
            name = "Frost nova",
            desc = "Frost spirals into a spinning snowflake, then a wave blooms three rings of ice crystals round the caster; snow drifts, frost creeps, and the ice melts back into the floor.",
            tags = new[] { "ice", "nova", "aoe", "frost", "magic", "one-shot" },
            size = new double[] { 288, 192 },
            origin = new double[] { 144, 150 },
            duration = 3.4,
            loop = false,
            fps = 30,
            bg = "ground",
            actor = 2,
            options = new Opts { ["palette"] = new[] { "#151a3d", "#212f6b", "#2c58aa", "#3a8bd8", "#62c8f4", "#a6ecff", "#dcfbff", "#ffffff" }, ["reach"] = 104.0, ["seed"] = 4.0 },
        };

        public override Meta meta => META;

        private static readonly Pose HIGH = Pose.of("turn", 1.15, "crouch", 0, "fx", -7, "fy", -44, "bx", 8, "by", -44, "ffx", -5, "fbx", 6);
        private static readonly Pose SLAM = Pose.of("turn", 1.15, "crouch", 8, "lean", 3, "fx", -9, "fy", -8, "bx", 11, "by", -8, "ffx", -8, "fbx", 9);
        private static readonly Pose EASE = Pose.of("turn", 1, "crouch", 2, "fx", -8, "fy", -17, "bx", 9, "by", -17, "ffx", -4, "fbx", 5);
        private static readonly Act ACT = new Act
        {
            target = new TargetSpec { x = 76 },
            poses = new List<Key>
            {
                new Key(-0.34, READY),
                new Key(-0.04, HIGH.with(Pose.of("crouch", 2, "fy", -36, "by", -36))),
                new Key(0.36, HIGH),
                new Key(0.42, SLAM, "snap"),
                new Key(0.9, SLAM.with(Pose.of("crouch", 7))),
                new Key(1.9, SLAM.with(Pose.of("crouch", 6))),
                new Key(2.6, EASE),
                new Key(3.4, READY),
            },
            hits = new List<Hit>
            {
                new Hit { t = 0.42, stop = 0.1, shake = 0.26, amp = 2, target = false },
                new Hit { t = 0.66, push = 0.9, straw = 6, y = -10, skin = "ice", shiver = 1.7 },
                new Hit { t = 2.9, push = 0.2, straw = 0, flash = 0, clearSkin = true },
            },
            dust = new List<Dust> { new Dust { t = 0.42, x = 10, n = 5, dir = 1, c = "#d8f2ff" }, new Dust { t = 0.42, x = -10, n = 5, dir = -1, c = "#d8f2ff" } },
        };

        public override Act act => ACT;

        private const double CHARGE = 0.42, SPREAD = 0.62, HOLD = 1.95, MELT = 0.7, CORE_Y = -24;

        private sealed class RingSpec
        {
            public double[] q, h, w;
            public int n, kids;
        }

        // three rings of crystals: tall ones hugging the caster, smaller ones further out
        private static readonly RingSpec[] RINGS =
        {
            new RingSpec { q = new[] { 0.15, 0.24 }, h = new double[] { 24, 32 }, w = new double[] { 10, 13 }, n = 2, kids = 2 },
            new RingSpec { q = new[] { 0.36, 0.52 }, h = new double[] { 13, 19 }, w = new double[] { 7, 9 }, n = 3, kids = 1 },
            new RingSpec { q = new[] { 0.62, 0.9 }, h = new double[] { 5, 10 }, w = new double[] { 4, 6 }, n = 4, kids = 0 },
        };
        private static readonly int[] SIDES = { -1, 1 };

        // frost on the floor: a white crust, little tufts, a dithered bloom under the surface
        private static void frost(Painter p, int[] C, double x0, double x1, double reach, double a, double edge)
        {
            for (var x = Math.Floor(x0); x <= Math.Ceiling(x1); x++)
            {
                double d = Math.Abs(x + 0.5), q = d / reach, k = clamp((a * 1.15 - q) / 0.15);
                if (k <= 0) continue;
                var h = rand(x, 17);
                var fresh = edge > 0 && d > edge - 3;
                double tuft = h < 0.45 ? round((1 + rand(x, 5) * 3) * (1 - q * 0.6)) : 0, D = (4 + rand(x, 11) * 4) * (1 - q * 0.5);
                p.dot(x, 0, fresh || h < 0.25 ? WHITE : C[6], k);
                for (var j = 1; j <= tuft; j++) p.dot(x, -j, j == tuft ? WHITE : C[5], k);
                if (tuft > 1 && rand(x, 9) < 0.5) p.dot(x + (rand(x, 3) < 0.5 ? -1 : 1), -tuft + 1, C[6], k);
                for (var j = 1; j <= D; j++)
                {
                    var v = j / D;
                    p.dot(x, j, rand(x * 31 + j, 7) < 0.06 ? WHITE : v < 0.25 ? C[6] : v < 0.55 ? C[5] : C[4], k * (1.1 - v) * (fresh ? 1.3 : 1));
                }
            }
        }

        // the snowflake the cold gathers into: six arms with side branches, spinning, pulsing
        private static void snowflake(Painter p, int[] C, double x, double y, double L, double spin, double k)
        {
            if (L < 0.8) return;
            for (var i = 0; i < 6; i++)
            {
                double a = spin + (i * TAU) / 6, ca = cos(a), sa = sin(a);
                for (double d = 0; d <= L; d += 0.5) p.dot(x + ca * d, y + sa * d, d < L * 0.4 ? WHITE : C[6], k + 0.2);
                if (L > 3)
                    foreach (var s in SIDES)
                    {
                        double bx = x + ca * L * 0.6, by = y + sa * L * 0.6, ba = a + s * 0.9;
                        for (double d = 0; d <= L * 0.35; d += 0.5) p.dot(bx + cos(ba) * d, by + sin(ba) * d, C[5], k);
                    }
            }
            p.px(x, y, WHITE);
            p.glow(x, y, 10 + L * 3, C[5], 0.35 + 0.5 * k);
        }

        private sealed class Part
        {
            public double dx, h, w, lean;
        }

        private sealed class Site
        {
            public double x, d, h, t0, phase;
            public bool back, up;
            public List<Part> parts;
        }

        private int[] C, DIM;
        private double REACH;
        private Rng R;
        private Particles ps;
        private Bits bits;
        private Lights lights;
        private readonly List<Site> sites = new List<Site>();
        private double t;
        private bool released;

        private double front(double t) => t < CHARGE ? 0 : REACH * (1 - pow(1 - clamp((t - CHARGE) / SPREAD), 3));
        private double reachedAt(double d) => CHARGE + SPREAD * (1 - cbrt(1 - Math.Min(1, d / REACH)));
        private static double sink(double tt) => smooth(HOLD, HOLD + MELT, tt);

        public override void create(Opts o)
        {
            C = fit(o.colors("palette"), 8);
            DIM = new[] { C[0], C[0], C[1], C[2], C[3], C[4], C[5], C[6] };
            REACH = o.num("reach");
            R = new Rng(o.num("seed"));
            Func<double, double> floor = _ => 0;
            ps = new Particles(new ParticlesOpts { rng = R, ground = floor, sparks = new[] { C[7], C[6], C[5], C[4] }, haze = C[5] });
            bits = new Bits(floor);
            lights = new Lights();
            // lay out the crystals: both sides, three rings, alternating back and front rows
            sites.Clear();
            foreach (var side in SIDES)
                for (var ri = 0; ri < RINGS.Length; ri++)
                {
                    var ring = RINGS[ri];
                    for (var i = 0; i < ring.n; i++)
                    {
                        var q = ring.q[0] + ((ring.q[1] - ring.q[0]) * (i + R.range(0.2, 0.8))) / ring.n;
                        double h = R.range(ring.h[0], ring.h[1]), w = R.range(ring.w[0], ring.w[1]);
                        var parts = new List<Part> { new Part { dx = 0, h = h, w = w, lean = side * h * R.range(0.1, 0.28) } };
                        for (var k = 0; k < ring.kids; k++)
                        {
                            var s = k % 2 != 0 ? -side : side;
                            var kh = h * R.range(0.4, 0.62);
                            parts.Insert(0, new Part { dx = s * R.range(0.3, 0.5) * w, h = kh, w = w * 0.62, lean = s * kh * R.range(0.35, 0.6) });
                        }
                        sites.Add(new Site { x = side * q * REACH, d = q * REACH, h = h, back = (i + ri + (side > 0 ? 1 : 0)) % 2 == 1, t0 = reachedAt(q * REACH) + R.range(0, 0.03), up = false, parts = parts, phase = R.next() });
                    }
                }
            t = 0;
            released = false;
        }

        private void drawCrystals(Painter p, bool back)
        {
            var m = sink(t);
            foreach (var s in sites)
            {
                if (!s.up || s.back != back || m >= 1) continue;
                var g = ease.outBack(clamp((t - s.t0) / 0.1), 2.6);
                var white = t < s.t0 + 0.03;
                var sw = (((t - s.t0) * 0.7 + s.phase * 3) % 1.6) / 0.5;
                foreach (var q in s.parts)
                    crystal(p, s.x + q.dx, back ? -1 : 0, q.h * g * (1 - m), q.w * (1 - m * 0.3), q.lean * g * (1 - m), back ? DIM : C, new CrystalOpts { white = white, glint = sw <= 1 ? sw : -1 });
            }
        }

        private void ring(Painter p, bool back)
        {
            if (t < CHARGE) return;
            var u = clamp((t - CHARGE) / (SPREAD + 0.15));
            if (u >= 1) return;
            band(p, 0, 0, front(t) + 2, 0.16, Math.Max(2, 10 * pow(1 - u, 0.7)), u < 0.75 ? 1 : (1 - u) / 0.25, C, g => (sin(g) < 0) == back, t - CHARGE < 0.1);
            if (!back)
                foreach (var s in SIDES) p.glow(s * (front(t) + 2), -2, 22, C[5], 0.55 * (1 - u));
        }

        public override void update(double dt, Opts o)
        {
            t += dt;
            if (t < CHARGE - 0.06)
            {
                // the cold gathers: streaks spiral in to the core, vapour slides in along the floor
                if (R.chance(0.9))
                {
                    double a = R.range(0, TAU), D = R.range(26, 58), T = R.range(0.2, 0.3), v = (D * 3) / (exp(3 * T) - 1);
                    double x = cos(a) * D, y = Math.Min(CORE_Y + sin(a) * D * 0.8, -2), l = orOne(hypot(x, y - CORE_Y));
                    ps.spawn(P.STREAK, x, y, (-x / l) * v, ((CORE_Y - y) / l) * v, T, R.chance(0.5) ? C[6] : C[5]);
                }
                if (R.chance(0.14))
                {
                    var s = R.sign();
                    ps.spawn(P.VAPOUR, s * R.range(28, 60), -R.range(0, 2), -s * R.range(35, 70), -R.range(0, 3), R.range(0.35, 0.5), C[6], R.range(2, 3));
                }
            }
            if (t >= CHARGE && !released)
            {
                released = true;
                lights.add(0, CORE_Y, 84, C[4], 0.8, 0.55);
                lights.add(0, CORE_Y, 45, WHITE, 0.7, 0.12);
                var shards = new[] { C[7], C[6], C[5] };
                for (var i = 0; i < 22; i++)
                {
                    double a = R.range(-Math.PI, 0.25), sp = R.range(110, 280);
                    bits.add(new Bit { kind = B.SHARD, x = R.range(-3, 3), y = CORE_Y, vx = cos(a) * sp, vy = sin(a) * sp, g = 0.7, drag = 0.6, bounce = 0.3, life = R.range(0.9, 1.5), a = R.range(0, TAU), va = R.range(-20, 20), s = R.range(1.5, 3.5), c = R.pick(shards) });
                }
                for (var i = 0; i < 14; i++)
                {
                    double a = R.range(-Math.PI, 0), sp = R.range(40, 160);
                    ps.spawn(P.FLAKE, 0, CORE_Y, cos(a) * sp, sin(a) * sp, R.range(1.2, 1.8), R.chance(0.6) ? WHITE : C[6], R.range(0.5, 1.6));
                }
            }
            var fr = front(t);
            if (t > CHARGE && t < CHARGE + SPREAD)
                foreach (var s in SIDES)
                {
                    ps.spawn(P.VAPOUR, s * fr + R.range(-2, 2), -R.range(0, 5), s * R.range(15, 75), -R.range(2, 15), R.range(0.6, 1), R.chance(0.7) ? C[6] : C[5], R.range(3, 5.5) * (1 - 0.4 * (fr / REACH)));
                    if (R.chance(0.45)) ps.spawn(P.FLAKE, s * fr, -2, s * R.range(10, 45), -R.range(30, 85), R.range(1.1, 1.9), R.chance(0.5) ? WHITE : C[6], R.range(0.5, 1.2));
                }
            foreach (var s in sites)
            {
                if (!s.up && t >= s.t0)
                {
                    s.up = true;
                    // each crystal punches up with a spray of shards, a puff and a glint
                    var shards = new[] { C[7], C[6], C[5] };
                    for (var i = 0; i < 2 + round(s.h / 8); i++)
                    {
                        double a = -Math.PI / 2 + R.range(-1.3, 1.3), sp = R.range(60, 200) * (0.5 + s.h / 40);
                        bits.add(new Bit { kind = B.SHARD, x = s.x + R.range(-3, 3), y = 0, vx = cos(a) * sp, vy = sin(a) * sp, g = 0.8, drag = 0.6, bounce = 0.3, life = R.range(0.9, 1.6), a = R.range(0, TAU), va = R.range(-18, 18), s = R.range(1.5, 3), c = R.pick(shards) });
                    }
                    ps.spawn(P.VAPOUR, s.x, -1, R.range(-30, 30), -R.range(2, 8), R.range(0.5, 0.9), C[6], R.range(2.5, 4));
                    if (s.h > 10) ps.spawn(P.STAR, s.x + R.range(-3, 3), -R.range(4, s.h * 0.8), 0, -3, R.range(0.3, 0.6), C[6], R.range(1, 2.4));
                }
            }
            // while it holds: glints run over the crystals, snow drifts down
            if (t > CHARGE + 0.2 && t < HOLD + 0.2)
            {
                if (R.chance(0.5))
                {
                    var s = R.pick(sites);
                    if (s.up) ps.spawn(P.STAR, s.x + R.range(-3, 3), -R.range(2, s.h * 0.9), 0, -3, R.range(0.3, 0.6), R.chance(0.6) ? C[6] : WHITE, R.range(0.6, 2.2));
                }
                if (t < HOLD - 0.3 && R.chance(0.16)) ps.spawn(P.FLAKE, R.range(-1, 1) * fr, -R.range(40, 90), R.range(-5, 5), R.range(3, 10), R.range(1.1, 1.5), R.chance(0.5) ? WHITE : C[6], R.range(0.5, 1.4));
            }
            // melting: drips run off the crystals, vapour lifts off the floor
            if (t > HOLD && t < HOLD + MELT)
            {
                if (R.chance(0.5))
                {
                    var s = R.pick(sites);
                    bits.add(new Bit { kind = B.DRIP, x = s.x + R.range(-3, 3), y = -R.range(3, s.h * 0.6 * (1 - sink(t))), vy = 10, g = 0.6, life = 1, c = C[5] });
                }
                if (R.chance(0.25)) ps.spawn(P.VAPOUR, R.range(-1, 1) * REACH * 0.8, -R.range(0, 3), R.range(-10, 10), -R.range(6, 16), R.range(0.6, 1), C[5], R.range(3, 5));
            }
            ps.update(dt);
            bits.update(dt);
            lights.update(dt);
        }

        public override void drawBack(Painter p, double tt, Opts o)
        {
            double outv = 1 - smooth(HOLD + 0.2, HOLD + MELT + 0.6, t), fr = front(t);
            if (outv > 0 && t > CHARGE) frost(p, C, -Math.Max(12, fr + 1), Math.Max(12, fr + 1), REACH, outv, fr);
            ring(p, true);
            drawCrystals(p, true);
            ps.draw(p, "back");
        }

        public override void draw(Painter p, double tt, Opts o)
        {
            ring(p, false);
            drawCrystals(p, false);
            if (t < CHARGE)
            {
                double k = t / CHARGE, beat = 1 + 0.25 * exp(-pow(t - CHARGE * 0.55, 2) / 0.002) + 0.3 * exp(-pow(t - CHARGE * 0.85, 2) / 0.002);
                snowflake(p, C, 0, CORE_Y, (2 + 5.5 * k * k) * beat, t * 4, k);
            }
            else if (t < CHARGE + 0.22)
            {
                var a = (t - CHARGE) / 0.22;
                flare(p, 0, CORE_Y, 36 * pow(1 - a, 1.5), 1 - a, C);
                p.glow(0, CORE_Y, 46, WHITE, 0.6 * (1 - a));
            }
            // the frosted floor gives off a cold light while the ice stands
            if (t > CHARGE)
            {
                double k = (1 - smooth(HOLD, HOLD + MELT + 0.3, t)) * (0.85 + 0.15 * sin(t * 2.4)), fr = front(t);
                for (var i = -3; i <= 3; i++) p.glow((i / 3.5) * fr, -4, 26, C[4], 0.16 * k);
            }
            bits.draw(p);
            ps.draw(p, "front");
            lights.draw(p);
        }
    }
}
