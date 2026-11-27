// The gathering motes, star particles and burst flare follow Sprite Fusion's open-source energy bolt
// (https://www.spritefusion.com/pixel-art-vfx/energy), MIT License, Copyright (c) 2026 Hugo Duprez.
// port-of: src/fx/projectiles/magic-missile.js@f82a9e8405efda2e78f2288d3cb6a5480dca3256
using System;
using System.Collections.Generic;
using static PixelFx.Px;

namespace PixelFx.Effects
{
    public sealed class MagicMissile : Effect
    {
        public const string ID = "projectiles/magic-missile";

        private static readonly Meta META = new Meta
        {
            name = "Magic missile",
            desc = "Motes gather into an arcane orb at a hand `height` px above the floor (the origin); it weaves to its target trailing a twisting ribbon and bursts into a star of light.",
            tags = new[] { "projectile", "magic", "arcane", "missile", "spell", "directional", "one-shot" },
            size = new double[] { 208, 112 },
            origin = new double[] { 24, 104 },
            duration = 1.9,
            loop = false,
            fps = 30,
            bg = "ground",
            options = new Opts { ["palette"] = new[] { "#140a26", "#2b1252", "#481c88", "#6b2cc0", "#9a48ec", "#c684ff", "#ecc8ff", "#ffffff" }, ["height"] = 26.0, ["reach"] = 112.0, ["seed"] = 6.0 },
        };

        public override Meta meta => META;

        private const double CHARGE = 0.2, FLY = 0.62;

        private sealed class TrailPt
        {
            public double x, y, t;
        }

        private int[] C;
        private double H, X1;
        private Rng R;
        private Particles ps;
        private Lights lights;
        private double t;
        private bool burst;
        private readonly List<TrailPt> trail = new List<TrailPt>();

        // the path: out of the hand, weaving up and down twice, homing in on the target at the same height
        private (double x, double y) pos(double u) => (X1 * ease.inOutSine(u) + sin(u * Math.PI) * 6, -H + sin(u * TAU * 1.5) * 9 * sin(u * Math.PI));

        public override void create(Opts o)
        {
            C = fit(o.colors("palette"), 8);
            H = o.num("height");
            X1 = o.num("reach");
            R = new Rng(o.num("seed"));
            ps = new Particles(new ParticlesOpts { rng = R, ground = _ => 0, sparks = new[] { WHITE, C[6], C[5], C[4] } });
            lights = new Lights();
            t = 0;
            burst = false;
            trail.Clear();
        }

        public override void update(double dt, Opts o)
        {
            t += dt;
            if (t < CHARGE)
            {
                // motes spiral in to the hand
                if (R.chance(0.8))
                {
                    double a = R.range(0, TAU), d = R.range(12, 26), sp = d / 0.14;
                    ps.spawn(P.MOTE, cos(a) * d, -H + sin(a) * d, -cos(a) * sp - sin(a) * sp * 0.5, -sin(a) * sp + cos(a) * sp * 0.5, 0.14, R.pick(new[] { C[5], C[6], WHITE }), 0.8);
                }
            }
            else if (t < CHARGE + FLY)
            {
                var u = (t - CHARGE) / FLY;
                var (x, y) = pos(u);
                trail.Add(new TrailPt { x = x, y = y, t = t });
                if (R.chance(0.6)) ps.spawn(P.MOTE, x, y, R.range(-50, 50), R.range(-50, 50), R.range(0.2, 0.4), R.pick(new[] { C[4], C[5], C[6] }), 0.7);
                if (R.chance(0.25)) ps.spawn(P.STAR, x + R.range(-3, 3), y + R.range(-3, 3), R.range(-10, 10), R.range(-10, 10), R.range(0.25, 0.5), C[6], R.range(0.6, 1.6));
            }
            else if (!burst)
            {
                burst = true;
                var y = -H;
                lights.add(X1, y, 52, C[4], 0.95, 0.55);
                lights.add(X1, y, 22, WHITE, 0.8, 0.12);
                for (var i = 0; i < 26; i++)
                {
                    double a = R.range(0, TAU), sp = R.range(60, 150) * (1 - 0.65 * Math.Max(0, sin(a)));
                    ps.spawn(i % 3 != 0 ? P.MOTE : P.STAR, X1, y, cos(a) * sp, sin(a) * sp, R.range(0.25, 0.45), R.pick(new[] { C[5], C[6], WHITE }), R.range(0.8, 1.8));
                }
                for (var i = 0; i < 18; i++)
                {
                    double a = R.range(0, TAU), sp = R.range(110, 240) * (1 - 0.5 * Math.Max(0, sin(a)));
                    ps.spawn(P.SPARK, X1, y, cos(a) * sp, sin(a) * sp - 30, R.range(0.12, 0.3));
                }
                for (var i = 0; i < 14; i++)
                {
                    double a = R.range(0, TAU), d = R.range(4, 22);
                    ps.spawn(P.STAR, X1 + cos(a) * d, y + sin(a) * d * 0.8, 0, -R.range(2, 8), R.range(0.5, 1.1), R.pick(new[] { C[6], WHITE, C[5] }), R.range(0.8, 2.6), R.range(0.05, 0.45));
                }
            }
            ps.update(dt);
            lights.update(dt);
        }

        public override void draw(Painter p, double tt, Opts o)
        {
            // the ribbon: a strip that twists as it trails the orb, its bright face and its dark back taking turns, fading from
            // the tail
            var now = t;
            var keep = trail.FindAll(pt => now - pt.t < 0.32);
            for (var i = 1; i < keep.Count; i++)
            {
                TrailPt a = keep[i - 1], b = keep[i];
                double dx = b.x - a.x, dy = b.y - a.y, l = orOne(hypot(dx, dy)), nx = -dy / l, ny = dx / l;
                for (double f = 0; f < 1; f += 0.5 / l)
                {
                    double tt2 = a.t + (b.t - a.t) * f, k = 1 - (now - tt2) / 0.32, tw = sin(tt2 * 26), w = 3.2 * k * Math.Abs(tw) + 0.4;
                    var face = tw > 0;
                    double x = a.x + dx * f, y = a.y + dy * f;
                    for (var s = -w; s <= w; s += 0.5)
                    {
                        var edge = Math.Abs(s) > w - 0.8;
                        var c = face ? (edge ? C[6] : k > 0.6 ? C[5] : C[4]) : edge ? C[4] : C[2];
                        p.dot(x + nx * s, y + ny * s, c, k > 0.35 ? 1 : k / 0.35);
                    }
                }
                if (i % 3 == 0) p.glow(b.x, b.y, 6, C[4], 0.25 * (1 - (now - b.t) / 0.32));
            }
            ps.draw(p);
            // the orb: gathering at the hand, then flying, its heart white, a ring of light turning round it
            if (t < CHARGE + FLY)
            {
                var k = t < CHARGE ? t / CHARGE : 1;
                var (x, y) = t < CHARGE ? (0.0, -H) : pos((t - CHARGE) / FLY);
                var r = 1 + 3 * ease.outBack(k);
                p.circle(x, y, r + 1.4, C[3]);
                p.circle(x, y, r + 0.4, C[5]);
                p.circle(x - 0.4, y - 0.4, r * 0.55, WHITE);
                for (var i = 0; i < 3; i++)
                {
                    var a = t * 14 + (i * TAU) / 3;
                    p.px(x + cos(a) * (r + 3), y + sin(a) * (r + 3) * 0.6, i != 0 ? C[6] : WHITE);
                }
                p.glow(x, y, 20, C[4], 0.65 * k);
                p.glow(x, y, 7, C[6], 0.5 * k);
            }
            // the burst: a star flare and a ring that open out and fade
            var q = t - CHARGE - FLY;
            if (q >= 0 && q < 0.5)
            {
                var e = q / 0.5;
                if (e < 0.5) flare(p, X1, -H, 26 * pow(1 - e * 2, 1.2) + 2, 1 - e * 2, C);
                if (e < 0.12) p.circle(X1, -H, 6 * (1 - e / 0.12) + 1, WHITE);
                p.ring(X1, -H, 4 + 20 * ease.outCubic(e), Math.Max(1, 2.5 * (1 - e)), e < 0.3 ? C[6] : C[5], Math.Min(1, (1 - e) * 1.5));
                if (e < 0.4) sparkle(p, X1, -H, 7 * (1 - e / 0.4), C[6], C[4], 0.6 * (1 - e / 0.4));
            }
            lights.draw(p);
        }
    }
}
