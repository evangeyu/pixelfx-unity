// The charge (streaks spiralling in, a core that swells with an accelerating pulse, little arcs spitting off
// it) and the release (flash, rings, a spray of motes and stars) follow Sprite Fusion's open-source energy charge
// (https://www.spritefusion.com/pixel-art-vfx/energy), MIT License, Copyright (c) 2026 Hugo Duprez.
// port-of: src/fx/lightning/charge-up.js@ef7c5201698fa75c0bc0ebd9abd4aad5cf238513
using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using static PixelFx.Px;
using static PixelFx.Effects.LightningLib;

namespace PixelFx.Effects
{
    public sealed class ChargeUp : Effect
    {
        public const string ID = "lightning/charge-up";

        private static readonly Meta META = new Meta
        {
            name = "Charge up",
            desc = "Sparks streak and arcs whip in to a crackling core at the caster's hand that swells and pulses faster, then it flashes and bursts: bolts every way, a ring, a spray of sparks.",
            tags = new[] { "lightning", "electric", "charge", "spell", "power-up", "actor", "one-shot" },
            size = new double[] { 272, 184 },
            origin = new double[] { 124, 148 },
            duration = 2.7,
            loop = false,
            fps = 30,
            bg = "ground",
            actor = 2,
            options = new Opts { ["palette"] = VOLT, ["sparks"] = PLASMA, ["charge"] = 1.6, ["seed"] = 4.0 },
        };

        public override Meta meta => META;

        private static readonly Pose HOLD = READY.with(Pose.of("crouch", 3, "lean", -2, "fx", 15, "fy", -21, "bx", 9, "by", -17, "ffx", 9, "fbx", -7));
        private static readonly Pose BURST = Pose.of("turn", 1.15, "y", -2, "crouch", 0, "lean", -2, "fx", -13, "fy", -37, "bx", 14, "by", -36, "ffx", -2, "ffy", -6, "fbx", 3, "fby", -6);
        private static readonly Act ACT = new Act
        {
            onBody = true,
            follow = 0,
            poses = new List<Key>
            {
                new Key(-0.36, READY),
                new Key(0, HOLD),
                new Key(0.8, HOLD.with(Pose.of("crouch", 4))),
                new Key(1.4, HOLD.with(Pose.of("crouch", 6, "lean", 0))),
                new Key(1.59, HOLD.with(Pose.of("crouch", 7, "lean", 0))),
                new Key(1.6, BURST, "snap"),
                new Key(1.95, BURST.with(Pose.of("y", 0, "crouch", 2, "fy", -30, "by", -30, "ffy", -4, "fby", -4))),
                new Key(2.7, READY),
            },
            hits = new List<Hit> { new Hit { t = 1.6, stop = 0.14, shake = 0.3, amp = 3 } },
            dust = new List<Dust> { new Dust { t = 1.6, x = 10, n = 6, dir = 1 }, new Dust { t = 1.6, x = -10, n = 6, dir = -1 } },
        };

        public override Act act => ACT;

        private const double CX = 15, CY = -21;
        private static readonly double[] BK = { 1, 0.7, 0.95, 0.5, 0.8, 0.35 };
        private static readonly int ASH = hex("#5b5566");
        private static readonly double[] TWIN = { 0, Math.PI };
        [ThreadStatic] private static ConditionalWeakTable<Mask, List<double[]>> _edges;
        private static ConditionalWeakTable<Mask, List<double[]>> edges => _edges ??= new ConditionalWeakTable<Mask, List<double[]>>();

        // the silhouette's edge pixels (their top-left corners), in local space
        private static List<double[]> edgeOf(Actor A)
        {
            if (edges.TryGetValue(A.mask, out var e)) return e;
            var m = A.mask;
            bool on(int x, int y) => x >= 0 && y >= 0 && x < m.w && y < m.h && m.data[y * m.w + x] != 0;
            e = new List<double[]>();
            for (var y = 0; y < m.h; y++)
                for (var x = 0; x < m.w; x++)
                    if (on(x, y) && (!on(x - 1, y) || !on(x + 1, y) || !on(x, y - 1) || !on(x, y + 1))) e.Add(new[] { A.x + x, A.y + y });
            edges.Add(A.mask, e);
            return e;
        }

        private sealed class Fork
        {
            public double x1, y1, t0;
        }

        private sealed class Whip
        {
            public double x, y, t, seed;
        }

        private int[] C;
        private Rng R;
        private double seed, REL;
        private Particles ps;
        private Lights lights;
        private Fork[] bolts;
        private readonly List<Whip> arcs = new List<Whip>();
        private List<double> beats = new List<double>();
        private double t, phase;
        private bool released;

        public override void create(Opts o)
        {
            C = fit(o.colors("palette"), 8);
            seed = o.num("seed");
            R = new Rng(seed);
            REL = o.num("charge");
            Func<double, double> floor = _ => 0;
            ps = new Particles(new ParticlesOpts { rng = R, ground = floor, sparks = o.colors("sparks") });
            lights = new Lights();
            bolts = new Fork[8];
            for (var i = 0; i < 8; i++)
            {
                double a = (i / 8.0) * TAU + R.range(-0.25, 0.25), L = R.range(44, 72), x1 = CX + cos(a) * L, y1 = Math.Min(0, CY + sin(a) * L);
                bolts[i] = new Fork { x1 = x1, y1 = y1, t0 = REL + R.range(0, 0.05) };
            }
            arcs.Clear();
            beats = new List<double>();
            t = 0;
            released = false;
            phase = 0;
        }

        private double level() => clamp(t / REL);

        public override void update(double dt, Opts o)
        {
            t += dt;
            var k = level();
            var e = k * k;
            if (t < REL)
            {
                // energy rushes in: long streaks spiralling in from all round, more and more of them
                for (var acc = (60 + 360 * e) * dt; acc > 0; acc--)
                {
                    if (acc < 1 && !R.chance(acc)) break;
                    double a = R.range(0, TAU), d = R.range(30, 72) * (1 - 0.35 * k), life = R.range(0.16, 0.26), sp = (d / life) * 0.95;
                    ps.spawn(P.MOTE, CX + cos(a) * d, Math.Min(-2, CY + sin(a) * d), -cos(a) * sp - sin(a) * sp * 0.4, -sin(a) * sp + cos(a) * sp * 0.4, life, R.pick(new[] { C[7], C[6], C[5] }), 1);
                }
                // arcs whip in from the air, more and more of them
                if (k > 0.2 && R.chance((2 + 16 * e) * dt))
                {
                    double a = R.range(0, TAU), d = R.range(20, 40);
                    arcs.Add(new Whip { x = CX + cos(a) * d, y = Math.Min(-3, CY + sin(a) * d), t = t, seed = R.Int(0, 1e6) });
                }
                // the pulse quickens
                phase += (1.5 + 11 * e) * dt;
                if (phase >= 1)
                {
                    phase -= 1;
                    beats.Add(t);
                }
                if (R.chance(4 * e * dt)) ps.spawn(P.STAR, CX + R.range(-14, 14), CY + R.range(-14, 10), 0, -4, R.range(0.2, 0.35), C[6], R.range(1, 2));
            }
            else if (!released)
            {
                released = true;
                lights.add(CX, CY, 110, C[4], 0.8, 0.5);
                lights.add(CX, CY, 28, WHITE, 0.6, 0.08);
                for (var i = 0; i < 70; i++)
                {
                    var a = R.range(0, TAU);
                    var sp = R.range(140, 330) * (sin(a) > 0.4 ? 0.55 : 1);
                    ps.spawn(sin(a) < -0.2 && R.chance(0.35) ? P.MOTE : P.SPARK, CX, CY, cos(a) * sp, sin(a) * sp, R.range(0.25, 0.55), R.pick(new[] { C[7], C[6], C[5] }), R.range(0.8, 1.4));
                }
                for (var i = 0; i < 10; i++)
                {
                    double a = R.range(0, TAU), sp = R.range(60, 160);
                    ps.spawn(P.STAR, CX, CY, cos(a) * sp, sin(a) * sp, R.range(0.4, 0.8), R.chance(0.5) ? C[6] : C[5], R.range(1.2, 2.4));
                }
                for (var i = 0; i < 4; i++) ps.spawn(P.SMOKE, CX + R.range(-5, 5), CY + R.range(-4, 4), R.range(-12, 12), -R.range(8, 18), R.range(0.6, 0.85), mix(ASH, C[4], 0.3), R.range(3, 5), R.range(0.05, 0.15));
            }
            beats = beats.FindAll(b => t - b < 0.22);
            for (var i = arcs.Count - 1; i >= 0; i--)
                if (t - arcs[i].t > 0.07) arcs.RemoveAt(i);
            ps.update(dt);
            lights.update(dt);
        }

        public override void drawBack(Painter p, double tt, Opts o)
        {
            var k = level();
            if (t < REL) p.glow(CX * 0.5, -3, 40, C[3], 0.3 * k * k);
            ps.draw(p, "back");
        }

        public override void draw(Painter p, double tt, Opts o)
        {
            var k = level();
            var e = k * k;
            var f = (int)Math.Floor(t * 30 + 1e-4);
            var A = o.get("actor") as Actor;
            if (t < REL)
            {
                double jit = k > 0.85 ? (f % 2 != 0 ? 1 : -1) * ((k - 0.85) / 0.15) : 0, x = CX + jit, y = CY, pr = 0.5 + 0.5 * sin(phase * TAU);
                // the body catches the core's light along its near edge
                foreach (var ed in edgeOf(A))
                {
                    double ex = ed[0], ey = ed[1], d = hypot(ex + 0.5 - x, ey + 0.5 - y);
                    if (d < 6 + 10 * k && e > 0.08) p.px(ex, ey, d < 4 + 6 * k && e > 0.4 ? C[6] : C[4]);
                }
                // rings fall inward to the core on every beat
                foreach (var b in beats)
                {
                    var q = (t - b) / 0.22;
                    p.ring(x, y, 4 + 20 * (1 - ease.inQuad(q)) * (0.5 + k), 1, q > 0.6 ? C[6] : C[4], 0.4 + 0.6 * q);
                }
                // arcs whipping in to the core
                foreach (var w in arcs) crackle(p, zigzag(rng(w.seed, f), w.x, w.y, x, y, 0.35, 0.4), 0.85, C, 0.4);
                // the core: swelling, layered, with arcs racing round its skin
                var r = 1.2 + 6.5 * e + pr * (0.5 + 1.2 * k);
                p.circle(x, y, r + 1.3, C[2]);
                p.circle(x, y, r, C[4]);
                p.circle(x - r * 0.12, y - r * 0.12, r * 0.7, C[5]);
                p.circle(x, y, r * 0.38, WHITE);
                if (r > 3)
                    foreach (var s in TWIN)
                        for (double a = 0; a < 1.3; a += 0.12)
                        {
                            double ang = t * 10 + s + a, rr = r * (0.62 + 0.1 * sin(a * 3));
                            p.dot(x + cos(ang) * rr, y + sin(ang) * rr, a < 0.5 ? WHITE : C[6]);
                        }
                if (k > 0.35)
                {
                    var q = rng(seed, 5, f);
                    double a = q.range(0, TAU), l = q.range(3, 6) * (0.5 + k);
                    crackle(p, zigzag(q, x + cos(a) * r, y + sin(a) * r, x + cos(a) * (r + l), y + sin(a) * (r + l), 0.4, 0.3), 0.7, C, 0.3);
                }
                p.glow(x, y, 12 + 30 * k, C[4], 0.35 + 0.45 * k);
                p.glow(x, y, 6 + 6 * k, C[6], 0.25 + 0.3 * k);
            }
            else
            {
                var a = t - REL;
                // the release: the caster flashed white, a flare, a white core blown open
                if (a < 0.07) p.mask(A.mask, A.x, A.y, a < 0.035 ? WHITE : C[6]);
                if (a < 0.22)
                {
                    var q = a / 0.22;
                    flare(p, CX, CY, 46 * pow(1 - q, 1.4), 1 - q, C);
                    if (q < 0.3) p.circle(CX, CY, 12 * (1 - q * 2.5) + 1.5, WHITE);
                }
                // bolts every way, struck and flickering
                for (var i = 0; i < bolts.Length; i++)
                {
                    var b = bolts[i];
                    if (t < b.t0) continue;
                    var ba = (int)Math.Floor((t - b.t0) * 30 + 1e-4);
                    if (ba >= BK.Length) continue;
                    stroke(p, zigzag(rng(seed, 3, i, ba >> 1), CX, CY, b.x1, b.y1, 0.25, 0.75), BK[ba], C, ba == 0 ? 0.95 : 0.75, new StrokeOpts { hero = ba == 0 });
                    if (b.y1 > -1) p.glow(b.x1, -3, 18, C[5], 0.5 * BK[ba]);
                }
                // a ring bursting out with a fainter echo inside it
                var qr = a / 0.45;
                if (qr < 1)
                {
                    var r = 8 + 80 * ease.outCubic(qr);
                    Amount hide(double rr) => alphaFn((v, g) => CY + sin(g) * rr > -1 ? 0 : 1.1 - qr);
                    p.ring(CX, CY, r, Math.Max(1, 3 * (1 - qr)), qr < 0.25 ? WHITE : C[5], hide(r));
                    var r2 = 6 + 56 * ease.outCubic(Math.Min(1, qr * 1.3));
                    p.ring(CX, CY, r2, 1, C[4], alphaFn((v, g) => CY + sin(g) * r2 > -1 ? 0 : 0.8 - qr));
                    p.glow(CX, CY - 6, Math.Min(r * 0.9, 46), C[3], 0.42 * (1 - qr) * (1 - qr));
                }
                // the charge bleeds off in a few last crackles at the hand
                if (a > 0.15 && a < 0.5)
                {
                    var qq = rng(seed, 8, f);
                    double ang = qq.range(0, TAU), l = qq.range(5, 10);
                    crackle(p, zigzag(qq, CX, CY, CX + cos(ang) * l, CY + sin(ang) * l, 0.45, 0.3), 0.8 * (1 - (a - 0.15) / 0.35) + 0.15, C, 0.3);
                }
            }
            ps.draw(p, "front");
            lights.draw(p);
        }
    }
}
