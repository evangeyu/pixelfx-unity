// port-of: src/fx/shadow/life-steal.js@939c1776e763ff4e387fc325d9529a042e027650
using System;
using System.Collections.Generic;
using static PixelFx.Px;

namespace PixelFx.Effects
{
    public sealed class LifeSteal : Effect
    {
        public const string ID = "shadow/life-steal";

        private static readonly Meta META = new Meta
        {
            name = "Life steal",
            desc = "A target on the right is struck and bleeds red orbs; they hang a moment, then whip home as comet streaks and flood the caster crimson.",
            tags = new[] { "shadow", "life-steal", "drain", "blood", "heal", "directional", "magic", "one-shot" },
            size = new double[] { 184, 100 },
            origin = new double[] { 36, 92 },
            duration = 2.2,
            loop = false,
            fps = 30,
            bg = "ground",
            actor = 2,
            options = new Opts { ["palette"] = new[] { "#14040a", "#3a0a14", "#6a101c", "#a01824", "#d42a30", "#ff5a50", "#ff9a8a", "#ffe6de" }, ["dark"] = "#2a1040", ["seed"] = 11.0 },
        };

        public override Meta meta => META;

        private static readonly Pose GRASP = READY.with(Pose.of("crouch", 3, "lean", 3, "fx", 17, "fy", -28, "bx", -6, "by", -21, "ffx", 10, "fbx", -9));
        private static readonly Pose FED = Pose.of("turn", 1.15, "crouch", 0, "lean", -3, "hy", -1, "fx", -13, "fy", -37, "bx", 14, "by", -37, "ffx", -3, "fbx", 4);

        private static readonly Act ACT = new Act
        {
            onBody = true,
            follow = 0,
            target = new TargetSpec { x = 104 },
            poses = new List<Key>
            {
                new Key(-0.46, READY),
                new Key(-0.2, READY.with(Pose.of("crouch", 4, "lean", -2, "fx", 3, "fy", -27, "bx", 8, "by", -20))),
                new Key(0, GRASP, "snap"),
                new Key(0.4, GRASP),
                new Key(0.7, GRASP.with(Pose.of("fx", 13, "fy", -26, "lean", 1))),
                new Key(0.8, FED.with(Pose.of("crouch", 2)), "snap"),
                new Key(1.22, FED),
                new Key(1.7, Pose.of("turn", 1, "crouch", 2, "fx", -11, "fy", -26, "bx", 12, "by", -26, "ffx", -3, "fbx", 4)),
                new Key(2.2, READY),
            },
            hits = new List<Hit>
            {
                new Hit { t = 0.01, stop = 0.07, shake = 0.12, amp = 1, push = 1.6, straw = 12, skin = "red", y = -24 },
                new Hit { t = 1.6, push = 0, straw = 0, flash = 0, clearSkin = true },
            },
        };

        public override Act act => ACT;

        private const double TX = 104, TY = -24, HX = 1, HY = -20;
        private const int N = 7;

        private sealed class Orb
        {
            public double x, y, vx, vy, home, at, size;
            public bool done;
            public readonly List<(double x, double y)> trail = new List<(double, double)>(28);
        }

        private sealed class Stain
        {
            public double x, t0;
        }

        private sealed class LightPulse
        {
            public double x, y, r;
            public int c;
            public double k, life, max;
        }

        private int[] C;
        private Rng R;
        private Actor A;
        private Particles ps;
        private InkDrops drops;
        private List<Stain> stains;
        private List<LightPulse> lights;
        private List<Orb> orbs;
        private double t, flush;
        private bool hit;

        public override void create(Opts o)
        {
            C = fit(o.colors("palette"), 8);
            R = new Rng(o.num("seed"));
            A = o.as_<Actor>("actor");
            Func<double, double> floor = _ => 0;
            ps = new Particles(new ParticlesOpts { rng = R, ground = floor, sparks = new[] { WHITE, C[7], C[6], C[5] } });
            stains = new List<Stain>();
            lights = new List<LightPulse>();
            drops = new InkDrops(new InkDropsOpts { onLand = (x, _, __, ___) => stains.Add(new Stain { x = x, t0 = t }) });
            orbs = new List<Orb>(N);
            for (var i = 0; i < N; i++)
            {
                double a = -PI / 2 + (i - (N - 1) / 2.0) * 0.4 + R.range(-0.12, 0.12), sp = R.range(100, 170);
                orbs.Add(new Orb { x = TX, y = TY, vx = cos(a) * sp + 10, vy = sin(a) * sp, home = 0.36 + i * 0.05 + R.range(0, 0.04), size = R.range(1.6, 2.4) });
            }
            t = 0; hit = false; flush = 0;
        }

        private void light(double x, double y, double r, int c, double k, double life) =>
            lights.Add(new LightPulse { x = x, y = y, r = r, c = c, k = k, life = life, max = life });

        public override void update(double dt, Opts o)
        {
            t += dt;
            if (!hit)
            {
                hit = true;
                light(TX, TY, 54, C[5], 1, 0.35);
                light(TX, TY, 18, WHITE, 1, 0.08);
                for (var i = 0; i < 14; i++) drops.add(TX + R.range(-3, 3), TY + R.range(-3, 3), R.range(-40, 90), R.range(-140, -20), R.chance(0.4) ? 2 : 1);
                for (var i = 0; i < 12; i++)
                {
                    double a = R.range(0, TAU), sp = R.range(80, 170);
                    ps.spawn(P.SPARK, TX, TY, cos(a) * sp, sin(a) * sp, R.range(0.15, 0.35));
                }
            }
            foreach (var b in orbs)
            {
                if (b.done) continue;
                if (t < b.home)
                {
                    b.vx -= b.vx * 5 * dt;
                    b.vy -= b.vy * 5 * dt;
                }
                else
                {
                    double dx = HX - b.x, dy = HY - b.y, d = hypot(dx, dy);
                    if (d == 0) d = 1;
                    double pull = 2600 * Math.Min(1, (t - b.home) * 3);
                    b.vx += (dx / d) * pull * dt;
                    b.vy += (dy / d) * pull * dt;
                    b.vx -= b.vx * 2.2 * dt;
                    b.vy -= b.vy * 2.2 * dt;
                    if (d < 6)
                    {
                        b.done = true;
                        b.at = t;
                        flush = Math.Min(1.5, flush + 0.45);
                        light(HX, HY, 30, C[5], 0.8, 0.25);
                        for (var i = 0; i < 6; i++)
                        {
                            double a = R.range(0, TAU), sp = R.range(40, 100);
                            ps.spawn(P.SPARK, HX, HY, cos(a) * sp, sin(a) * sp - 20, R.range(0.12, 0.3));
                        }
                        for (var i = 0; i < 3; i++) ps.spawn(P.EMBER, HX + R.range(-8, 8), HY + R.range(-6, 14), R.range(-10, 10), -R.range(15, 35), R.range(0.6, 1.1), C[6]);
                    }
                }
                b.x += b.vx * dt;
                b.y += b.vy * dt;
                b.trail.Insert(0, (b.x, b.y));
                if (b.trail.Count > 26) b.trail.RemoveAt(b.trail.Count - 1);
            }
            flush -= flush * 2.6 * dt;
            for (var i = lights.Count - 1; i >= 0; i--) if ((lights[i].life -= dt) <= 0) lights.RemoveAt(i);
            for (var i = stains.Count - 1; i >= 0; i--) if (t - stains[i].t0 > 0.8) stains.RemoveAt(i);
            drops.update(dt);
            ps.update(dt);
        }

        public override void drawBack(Painter p, double _, Opts o)
        {
            double k = 1 - smooth(0.1, 0.9, t);
            if (k > 0)
            {
                p.disc(TX, TY, 6 + t * 10, C[2], 0.5 * k);
                p.glow(TX, TY, 30, C[4], 0.35 * k);
            }
            foreach (var s in stains) p.dot(s.x, -0.5, C[3], 1 - (t - s.t0) / 0.8);
        }

        public override void draw(Painter p, double _, Opts o)
        {
            double fk = Math.Min(1, flush) * (1 - smooth(1.5, 2.05, t));
            if (A != null && fk > 0.03)
            {
                for (var my = 0; my < A.h; my++)
                    for (var mx = 0; mx < A.w; mx++)
                    {
                        int c0 = A.pixels[my * A.mask.w + mx];
                        if (c0 == 0) continue;
                        double l = luma(c0);
                        p.blend(A.x + mx, A.y + my, l > 0.6 ? C[6] : l > 0.4 ? C[5] : l > 0.2 ? C[4] : C[3], 0.45 * fk);
                    }
                if (fk > 0.12) p.outline(A.mask, A.x, A.y, fk > 0.6 ? C[6] : fk > 0.3 ? C[5] : C[3]);
                p.glow(HX, HY, 28, C[5], 0.45 * fk);
            }
            if (t < 0.12) sparkle(p, TX, TY, 10 * (1 - t / 0.12), C[7], C[5], 0.6);
            double ru = t / 0.28;
            if (ru < 1) ShadowLib.ringFast(p, TX, TY, 4 + 16 * ease.outCubic(ru), Math.Max(1, 2 * (1 - ru)), ru < 0.4 ? C[7] : C[5]);
            drops.draw(p, C[3], C[6]);
            foreach (var b in orbs)
            {
                if (b.done && t - b.at > 0.2) continue;
                int n = b.done ? (int)Math.Floor(b.trail.Count * (1 - (t - b.at) / 0.2)) : b.trail.Count;
                for (var i = n - 1; i >= 1; i--)
                {
                    double u = i / 25.0;
                    var (x0, y0) = b.trail[i - 1];
                    var (x1, y1) = b.trail[i];
                    p.line(x1, y1, x0, y0, u < 0.15 ? C[7] : u < 0.35 ? C[6] : u < 0.6 ? C[5] : u < 0.8 ? C[4] : C[2]);
                    if (i < 7) p.disc(x1, y1, (b.size + 0.4) * (1 - i / 7.0), u < 0.12 ? C[6] : C[5], 0.8);
                    if (i % 6 == 3) p.glow(x1, y1, 6, C[5], 0.2 * (1 - u));
                }
                if (b.done) continue;
                double pulse = t < b.home ? 0.8 + 0.2 * sin(t * 30 + b.size * 9) : 1;
                p.circle(b.x, b.y, b.size + 0.9, C[4]);
                p.circle(b.x, b.y, b.size * pulse, C[6]);
                p.px(b.x - 0.5, b.y - 0.5, WHITE);
                p.glow(b.x, b.y, 9, C[5], 0.5);
            }
            ps.draw(p);
            foreach (var l in lights)
            {
                double q = l.life / l.max;
                p.glow(l.x, l.y, l.r * (0.6 + 0.4 * q), l.c, l.k * q * q);
            }
        }
    }
}
