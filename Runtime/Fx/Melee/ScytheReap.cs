// The crescent and trace recipe is adapted from Sprite Fusion's open-source slash, and the vapour from his
// ice and poison (https://www.spritefusion.com/pixel-art-vfx), MIT License, Copyright (c) 2026 Hugo Duprez.
// port-of: src/fx/melee/scythe-reap.js@9757b43fda2cdacda8d527867172f0a4b7d5899e
using System;
using System.Collections.Generic;
using static PixelFx.Px;
using static PixelFx.Effects.MeleeLib;

namespace PixelFx.Effects
{
    public sealed class ScytheReap : Effect
    {
        public const string ID = "melee/scythe-reap";

        private static readonly Meta META = new Meta
        {
            name = "Scythe reap",
            desc = "A slow, huge dark crescent reaps round the front with a pale ghostly edge; it hangs, then tears away from the tail into curling wisps and cold vapour.",
            tags = new[] { "melee", "scythe", "reap", "dark", "ghost", "death", "slash", "combat", "one-shot" },
            size = new double[] { 184, 116 },
            origin = new double[] { 84, 98 },
            duration = 2.1,
            loop = false,
            fps = 30,
            bg = "ground",
            actor = 2,
            options = new Opts
            {
                ["palette"] = new[] { "#07040c", "#140a22", "#24113a", "#3b1d58", "#5a3a82", "#7fd6c0", "#d8fff2", "#ffffff" },
                ["seed"] = 13.0,
            },
        };

        public override Meta meta => META;

        // the butt rests on the floor in one hand; both hands take it out to the right, and he turns with it round the front
        private static readonly Pose REST_ = READY.with(Pose.of("weapon", "scythe", "x", 2, "sa", -1.5, "fx", 11, "fy", -22, "bx", 7, "by", -16));
        private static readonly Pose OUT_ = REST_.with(Pose.of("two", true, "crouch", 4, "lean", 4, "fx", 17, "fy", -27, "sa", -0.45, "ffx", 11, "fbx", -8));
        private static readonly Pose END = REST_.with(Pose.of("two", true, "x", 0, "yaw", 3.14, "crouch", 6, "lean", 4, "fx", 15, "fy", -24, "sa", 0.3, "ffx", 11, "fbx", -10, "toeB", true));
        private static readonly Act ACT = new Act
        {
            target = new TargetSpec { x = 66 },
            poses = new List<Key>
            {
                new Key(-0.56, REST_),
                new Key(-0.26, OUT_),
                new Key(0.08, OUT_.with(Pose.of("crouch", 5))),
                new Key(0.2, OUT_.with(Pose.of("yaw", 0.8, "crouch", 5, "lean", 3, "fx", 16, "fy", -23, "sa", 0.1, "ghost", 1))),
                new Key(0.3, OUT_.with(Pose.of("x", 1, "yaw", 1.9, "crouch", 6, "lean", 3, "fx", 15, "fy", -23, "sa", 0.2, "ghost", 1))),
                new Key(0.42, END),
                new Key(0.92, END.with(Pose.of("crouch", 5))),
                new Key(1.3, REST_.with(Pose.of("x", 1, "yaw", 1.4, "crouch", 4))),
                new Key(1.7, REST_),
            },
            hits = new List<Hit> { new Hit { t = 0.14, stop = 0.12, shake = 0.16, amp = 2, push = 2.4, straw = 20, skin = "shadow" } },
            dust = new List<Dust> { new Dust { t = 0.3, x = 2, n = 6 } },
        };

        public override Act act => ACT;

        private const double WIND = 0.08, SWEEP = 0.34, HANG = 0.14, TEAR = 0.55;
        private const double T0 = WIND, T1 = WIND + SWEEP, T2 = T1 + HANG, T3 = T2 + TEAR;
        private static double head(double t) => ease.inOutSine(clamp((t - T0) / SWEEP));
        private const double W = 21;

        private sealed class Wisp
        {
            public double x, y, vx, vy, life, max, seed;
            public List<double[]> pts;
            public bool far;
        }

        private int[] C;
        private Rng Rg;
        private Particles ps;
        private Lights lights;
        private Swing A;
        private readonly List<Wisp> wisps = new List<Wisp>();
        private double t, lastTear;

        // how far the tear has eaten in from the tail (0..1 of the span), ragged by a per-pixel threshold
        private double tear() => smooth(T2, T3, t);

        private void addWisp(double x, double y, bool far) => wisps.Add(new Wisp { x = x, y = y, vx = Rg.range(-12, 12), vy = -Rg.range(8, 26), life = Rg.range(0.5, 0.9), max = 0, seed = Rg.range(0, 100), pts = new List<double[]>(), far = far });

        public override void create(Opts o)
        {
            C = fit(o.colors("palette"), 8);
            Rg = new Rng(o.num("seed"));
            ps = new Particles(new ParticlesOpts { rng = Rg, ground = _ => 0, haze = C[5] });
            lights = new Lights();
            // a wide reap from out on the right, round the front of the fighter, to the left
            A = new Swing { cx = 8, cy = -33, R = 52, sy = 0.6, k = 0.1, rot = 0.08, a0 = -0.5, dir = 1, span = 3.5 };
            wisps.Clear();
            t = 0;
            lastTear = 0;
        }

        public override void update(double dt, Opts o)
        {
            t += dt;
            // the cold gathers on the blade before it moves
            if (t < WIND && Rg.chance(0.5))
            {
                var (x, y) = onSwing(A, A.R - 4, 0);
                ps.spawn(P.VAPOUR, x + Rg.range(-14, 14), y + Rg.range(-8, 8), Rg.range(-10, 10), Rg.range(-6, 6), Rg.range(0.3, 0.5), C[5], Rg.range(1.5, 2.5));
            }
            // the edge sheds a little vapour as it goes
            if (t > T0 && t < T1 && Rg.chance(0.5))
            {
                var tr = travel(A, A.span * head(t) * Rg.range(0.75, 1));
                ps.spawn(P.VAPOUR, tr.x, tr.y, tr.dx * 20, -Rg.range(4, 14), Rg.range(0.5, 0.9), C[6], Rg.range(2, 3.5), 0, sin(tr.a) < 0 ? PF.BACK : 0);
            }
            // tearing away: wisps peel off where the crescent is coming apart
            var k = tear();
            for (var u = lastTear; u < k * 1.15; u += 0.022)
            {
                var uu = Math.Min(1, u) * A.span;
                var s = A.copy();
                s.R = A.R - Rg.range(0, 8);
                var tr = travel(s, uu);
                var far = sin(tr.a) < 0;
                addWisp(tr.x, tr.y, far);
                if (Rg.chance(0.5)) ps.spawn(P.VAPOUR, tr.x, tr.y, Rg.range(-10, 10), -Rg.range(6, 18), Rg.range(0.55, 0.85), Rg.chance(0.5) ? C[5] : C[4], Rg.range(2.5, 4.5), 0, far ? PF.BACK : 0);
                if (Rg.chance(0.2)) ps.spawn(P.STAR, tr.x + Rg.range(-3, 3), tr.y + Rg.range(-3, 3), 0, -6, Rg.range(0.25, 0.5), Rg.chance(0.5) ? C[6] : WHITE, Rg.range(0.6, 1.6), 0, far ? PF.BACK : 0);
            }
            lastTear = Math.Max(lastTear, k * 1.15);
            // wisps rise, sway and curl, leaving a fading thread behind them
            for (var i = wisps.Count - 1; i >= 0; i--)
            {
                var w = wisps[i];
                w.max += dt;
                if (w.max > w.life)
                {
                    wisps.RemoveAt(i);
                    continue;
                }
                w.vy -= 30 * dt;
                w.vx += sin(w.max * 9 + w.seed) * 120 * dt;
                w.vx -= w.vx * 2 * dt;
                w.vy -= w.vy * 1.2 * dt;
                w.x += w.vx * dt;
                w.y += w.vy * dt;
                w.pts.Add(new[] { w.x, w.y });
                if (w.pts.Count > 14) w.pts.RemoveAt(0);
            }
            ps.update(dt);
            lights.update(dt);
        }

        public override void drawBack(Painter p, double tt, Opts o)
        {
            blade(p, -1);
            ps.draw(p, "back");
            threads(p, true);
        }

        public override void draw(Painter p, double tt, Opts o)
        {
            blade(p, 1);
            // the blade's point glints cold as it sets off and where it stops
            if (t < WIND + 0.05)
            {
                var (x, y) = onSwing(A, A.R - 3, 0);
                sparkle(p, x, y, 6 * Math.Min(1, t / 0.04) * (1 - smooth(WIND - 0.02, WIND + 0.05, t)), C[6], C[5], 0.45);
            }
            var g = t - T1 + 0.06;
            if (g > 0 && g < 0.3)
            {
                var (x, y) = onSwing(A, A.R - 3, A.span);
                sparkle(p, x, y, 9 * ease.outBack(Math.Min(1, g / 0.06)) * (1 - g / 0.3), C[6], C[5], 0.55);
            }
            ps.draw(p, "front");
            threads(p, false);
            lights.draw(p);
        }

        private void blade(Painter p, int half)
        {
            double U = A.span * head(t), k = tear();
            if (U < 0.02 || k >= 1) return;
            var ramp = half < 0 ? new[] { C[0], C[0], C[1], C[2], C[3], C[4], C[5], C[6] } : C;
            smear(p, A, 0, U, W, (u, r, out_, a) =>
            {
                double v = u / U, w = W * pow(sin(Math.PI * pow(v, 1.7)), 0.55);
                if (w < 0.5) return 0;
                var q = (A.R - r) / w;
                if (q < 0 || q > 1) return 0;
                // torn away from the tail: a ragged front of per-pixel thresholds
                var n = rand(Math.Floor(u * 40), Math.Floor(r), 7);
                if (k > 0 && (u / A.span) < k * 1.2 - n * 0.2) return 0;
                // a pale ghostly rim, a dark body that deepens inward, a faint lit seam
                var ci = q < 0.08 ? 7 : q < 0.16 ? 6 : q < 0.25 ? 5 : q < 0.4 ? 4 : q < 0.62 ? 3 : 2;
                out_.c = ramp[t > T1 && q < 0.2 ? ci - 1 : ci];
                out_.a = Math.Min(1, v / 0.25);
                return 0;
            }, half);
            glowAlong(p, A, A.R - 2, Math.Max(0, k * 1.2 * A.span - 0.3), U, 14, C[5], alphaFn(u => 0.3 * (u / U)), half, 0.25);
        }

        private void threads(Painter p, bool back)
        {
            foreach (var w in wisps)
            {
                if (w.far != back) continue;
                var life = 1 - w.max / w.life;
                for (var i = 1; i < w.pts.Count; i++)
                {
                    var f = (double)i / w.pts.Count;
                    p.line(w.pts[i - 1][0], w.pts[i - 1][1], w.pts[i][0], w.pts[i][1], f > 0.75 ? C[6] : f > 0.4 ? C[5] : C[3], life * (0.3 + 0.7 * f));
                }
                if (life > 0.5) p.glow(w.x, w.y, 5, C[5], 0.25 * life);
            }
        }
    }
}
