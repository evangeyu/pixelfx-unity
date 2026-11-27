// The pop's star and slivers follow Sprite Fusion's open-source impact, and the sparks his slash
// (https://www.spritefusion.com/pixel-art-vfx), MIT License, Copyright (c) 2026 Hugo Duprez.
// port-of: src/fx/melee/whip-crack.js@92794f205ad2aa49b6e98a0abc48152570b98ec7
using System;
using System.Collections.Generic;
using static PixelFx.Px;
using static PixelFx.Effects.MeleeLib;

namespace PixelFx.Effects
{
    public sealed class WhipCrack : Effect
    {
        public const string ID = "melee/whip-crack";

        private static readonly Meta META = new Meta
        {
            name = "Whip crack",
            desc = "A whip rolls out to the right as a loop running down its length, faster and faster, until the tip flips over and cracks: a white pop, a ring of air, sparks and a puff of smoke.",
            tags = new[] { "melee", "whip", "crack", "lash", "combat", "directional", "one-shot" },
            size = new double[] { 192, 80 },
            origin = new double[] { 30, 68 },
            duration = 0.85,
            loop = false,
            fps = 30,
            bg = "ground",
            actor = 2,
            options = new Opts
            {
                ["palette"] = new[] { "#2a1a10", "#5c3a1e", "#9c6a34", "#d8a45a", "#ffd890", "#fff4d6", "#ffffff" },
                ["sparks"] = new[] { "#fff3a6", "#ffe26b", "#ff8a2a", "#f2561d" },
                ["length"] = 76.0,
                ["seed"] = 3.0,
            },
        };

        public override Meta meta => META;

        private static readonly Pose STANCE = READY.with(Pose.of("weapon", "handle", "x", -7, "sa", -0.3, "fx", 13, "fy", -21, "bx", 7, "by", -18));
        private static readonly Pose COCK = STANCE.with(Pose.of("crouch", 4, "lean", -3, "fx", -6, "fy", -38, "sa", -2.2, "bx", 9, "by", -23, "armsFront", true, "ffx", 9, "fbx", -7));
        private static readonly Pose CRACK_ = STANCE.with(Pose.of("crouch", 4, "lean", 5, "fx", 18, "fy", -21, "sa", 0, "bx", -8, "by", -23, "ffx", 12, "fbx", -10, "toeB", true));
        private static readonly Act ACT = new Act
        {
            target = new TargetSpec { x = 94 },
            poses = new List<Key>
            {
                new Key(-0.46, STANCE),
                new Key(-0.22, COCK),
                new Key(0.02, COCK.with(Pose.of("lean", -4))),
                new Key(0.06, CRACK_.with(Pose.of("fx", 15, "fy", -34, "sa", -0.7, "lean", 2, "ghost", 1)), "snap"),
                new Key(0.12, CRACK_, "snap"),
                new Key(0.21, CRACK_),
                new Key(0.26, CRACK_.with(Pose.of("fx", 15, "fy", -27, "sa", -0.3, "lean", 2, "crouch", 3)), "snap"),
                new Key(0.44, CRACK_.with(Pose.of("fx", 17, "fy", -22, "sa", 0.1, "lean", 3, "crouch", 3))),
                new Key(0.92, STANCE),
            },
            hits = new List<Hit> { new Hit { t = 0.21, stop = 0.1, shake = 0.14, amp = 2, push = 2.4, straw = 14, y = -28 } },
            dust = new List<Dust> { new Dust { t = 0.06, x = 2, n = 4, dir = 1 } },
        };

        public override Act act => ACT;

        private const double ROLL0 = 0.02, ROLL = 0.19, CRACK = ROLL0 + ROLL; // the loop runs out; the tip cracks when it gets there
        private const double RECOIL = 0.16;
        private const double HX = 11, HY = -21;
        private static readonly double[] SPIKE_A = { 0, 0.8, 1.6, 2.4, 3.14, 3.9, 4.7, 5.5 };
        private static readonly double[] SLIVER_A = { -1.2, -0.3, 0.5, 1.3 };

        private sealed class Sliver
        {
            public double a, r, v, arc;
        }

        private sealed class TipPt
        {
            public double[] p;
            public double t;
        }

        private int[] C;
        private Rng Rg;
        private Particles ps;
        private Lights lights;
        private double L;
        private double[] TIP;
        private List<Spike> spikes;
        private Sliver[] slivers;
        private double t;
        private bool cracked;
        private readonly List<TipPt> tipTrail = new List<TipPt>();

        // how far down the whip the loop has run: it starts a third of the way out, cocked, and accelerates
        private double lam(double t) => L * (0.34 + 0.66 * ease.inQuad(clamp((t - ROLL0) / ROLL)));

        // the whip as points, handle to tip: straight out to the loop, round the loop, folded back under it
        private List<double[]> shape(double t)
        {
            var l = lam(t);
            var r = 6.5 - 3.5 * (l / L);
            var pts = new List<double[]>();
            double recoil = smooth(CRACK + 0.04, CRACK + 0.04 + RECOIL, t), len = L * (1 - recoil * 0.85);
            for (double s = 0; s <= len; s += 1)
            {
                double x, y;
                if (s <= l)
                {
                    x = HX + s;
                    y = HY - sin((Math.PI * s) / Math.Max(l, 1)) * 2.5 * (1 - l / L);
                }
                else if (s <= l + Math.PI * r)
                {
                    var th = (s - l) / r;
                    x = HX + l + sin(th) * r;
                    y = HY + r - cos(th) * r;
                }
                else
                {
                    x = HX + l - (s - l - Math.PI * r);
                    y = HY + 2 * r;
                }
                // after the crack it sags as it's pulled back in
                if (recoil > 0) y += sin((Math.PI * s) / L) * 6 * recoil;
                pts.Add(new[] { x, y });
            }
            return pts;
        }

        public override void create(Opts o)
        {
            C = fit(o.colors("palette"), 7);
            Rg = new Rng(o.num("seed"));
            ps = new Particles(new ParticlesOpts { rng = Rg, ground = _ => 0, sparks = o.colors("sparks") });
            lights = new Lights();
            L = o.num("length");
            TIP = new[] { HX + L, HY - 1 };
            spikes = new List<Spike>();
            for (var i = 0; i < SPIKE_A.Length; i++) spikes.Add(new Spike { a = SPIKE_A[i] + Rg.range(-0.15, 0.15), len = (i == 0 ? 13 : i % 2 != 0 ? 6 : 9) + Rg.range(0, 3), w = 1.4 + Rg.range(0, 0.5) });
            slivers = new Sliver[SLIVER_A.Length];
            for (var i = 0; i < SLIVER_A.Length; i++) slivers[i] = new Sliver { a = SLIVER_A[i] + Rg.range(-0.2, 0.2), r = Rg.range(4, 6), v = Rg.range(80, 120), arc = Rg.range(0.4, 0.7) };
            t = 0;
            cracked = false;
            tipTrail.Clear();
        }

        public override void update(double dt, Opts o)
        {
            t += dt;
            if (t > CRACK - 0.05 && t < CRACK + 0.01)
            {
                var pts = shape(t);
                tipTrail.Add(new TipPt { p = pts[pts.Count - 1], t = t });
            }
            for (var i = tipTrail.Count - 1; i >= 0; i--)
                if (t - tipTrail[i].t > 0.06) tipTrail.RemoveAt(i);
            if (!cracked && t >= CRACK)
            {
                cracked = true;
                lights.add(TIP[0], TIP[1], 46, C[4], 0.6, 0.3);
                lights.add(TIP[0], TIP[1], 14, WHITE, 0.8, 0.07);
                for (var i = 0; i < 16; i++)
                {
                    double a = Rg.range(-1.3, 1.2), sp = Rg.range(130, 300);
                    ps.spawn(P.SPARK, TIP[0], TIP[1], cos(a) * sp, sin(a) * sp - 40, Rg.range(0.12, 0.36));
                }
                for (var i = 0; i < 3; i++) ps.spawn(P.SMOKE, TIP[0] + Rg.range(-2, 3), TIP[1] + Rg.range(-2, 2), Rg.range(10, 40), -Rg.range(6, 18), Rg.range(0.5, 0.8), C[2], Rg.range(2.5, 4), Rg.range(0.02, 0.06));
                for (var i = 0; i < 4; i++) ps.spawn(P.STAR, TIP[0] + Rg.range(-8, 10), TIP[1] + Rg.range(-8, 8), 0, -3, Rg.range(0.2, 0.4), Rg.chance(0.5) ? C[5] : WHITE, Rg.range(0.8, 1.8), Rg.range(0.05, 0.2));
            }
            ps.update(dt);
            lights.update(dt);
        }

        public override void draw(Painter p, double tt, Opts o)
        {
            var end = CRACK + 0.04 + RECOIL;
            if (t < end)
            {
                var fade = 1 - smooth(end - 0.06, end, t);
                // afterimages of the whip a beat and two beats back: the loop's motion
                if (t < CRACK)
                    foreach (var (lag, c, a) in new[] { (0.03, C[1], 0.5), (0.015, C[2], 0.7) })
                    {
                        var old = shape(Math.Max(0, t - lag));
                        for (var i = 1; i < old.Count; i += 2) p.dot(old[i][0], old[i][1], c, a);
                    }
                // the whip: thicker and lit near the handle, a single line to the tip
                var pts = shape(t);
                var n = pts.Count;
                var l = lam(t);
                var r = 6.5 - 3.5 * (l / L);
                for (var i = 1; i < n; i++)
                {
                    double x0 = pts[i - 1][0], y0 = pts[i - 1][1], x1 = pts[i][0], y1 = pts[i][1], u = (double)i / n, s = i;
                    // the loop's leading half is moving fastest: it runs hot
                    var inLoop = t < CRACK && s > l && s < l + Math.PI * r;
                    var lead = inLoop && Math.Abs(s - l - (Math.PI * r) / 2) < r * 0.9;
                    p.line(x0, y0, x1, y1, lead ? WHITE : inLoop ? C[5] : u < 0.5 ? C[4] : C[3], fade);
                    if (u < 0.4) p.line(x0, y0 + 1, x1, y1 + 1, C[2], fade);
                }
                // the running loop is the fastest part: it shines
                if (t < CRACK)
                {
                    var l2 = lam(t);
                    var r2 = 6.5 - 3.5 * (l2 / L);
                    p.glow(HX + l2 + r2, HY + r2, 12, C[4], 0.4);
                }
            }
            // the tip's path just before the crack: a white-hot streak
            for (var i = 1; i < tipTrail.Count; i++)
            {
                var k = 1 - (t - tipTrail[i].t) / 0.06;
                p.line(tipTrail[i - 1].p[0], tipTrail[i - 1].p[1], tipTrail[i].p[0], tipTrail[i].p[1], k > 0.6 ? WHITE : C[5], k);
            }
            // the crack: a white pop, a ring of air, slivers
            var q = t - CRACK;
            if (q >= 0 && q < 0.035) star(p, TIP[0], TIP[1], spikes, 1, 1, WHITE, C[5], C[6], C[4]);
            else if (q >= 0.035 && q < 0.07) star(p, TIP[0], TIP[1], spikes, 1.3, 0.5, C[6], C[5], C[5], C[3]);
            if (q >= 0.02 && q < 0.2)
            {
                double k = (q - 0.02) / 0.18, r = 4 + 16 * ease.outCubic(k), th = Math.Max(1, 2.2 * (1 - k));
                var col = k < 0.25 ? WHITE : k < 0.5 ? C[5] : k < 0.75 ? C[4] : C[3];
                for (double a = 0; a < TAU; a += 0.6 / r)
                    for (double oo = 0; oo < th; oo += 0.5) p.dot(TIP[0] + cos(a) * (r - oo), TIP[1] + sin(a) * (r - oo) * 0.8, col, 1.15 - k);
                p.glow(TIP[0], TIP[1], r + 6, C[4], 0.25 * (1 - k));
            }
            if (q >= 0.04 && q < 0.16)
            {
                var k = (q - 0.04) / 0.12;
                foreach (var s in slivers) sliver(p, TIP[0], TIP[1], s.a, s.r + s.v * (q - 0.04), s.arc * (1 - 0.4 * k), k < 0.4 ? C[6] : C[5], 1 - k);
            }
            if (q >= 0 && q < 0.15) p.glow(TIP[0], TIP[1], 26, C[5], 0.7 * exp(-q / 0.04));
            ps.draw(p);
            lights.draw(p);
        }
    }
}
