// The arc's halo-body-core inking, its flicker and the light that strobes as it dies follow Sprite Fusion's
// open-source lightning (https://www.spritefusion.com/pixel-art-vfx/lightning), MIT License, Copyright (c) 2026 Hugo Duprez.
// port-of: src/fx/lightning/zap-hit.js@cf5a8d0dcc8f77e70291697c63068c2a6e35cdde
using System;
using System.Collections.Generic;
using static PixelFx.Px;
using static PixelFx.Effects.LightningLib;

namespace PixelFx.Effects
{
    public sealed class ZapHit : Effect
    {
        public const string ID = "lightning/zap-hit";

        private static readonly Meta META = new Meta
        {
            name = "Zap hit",
            desc = "A contact zap: an arc snaps in from the left, the hit point overloads into a knot of tiny crackling zigzags, a fern of burn marks glows outward, sparks jink away, ozone puffs.",
            tags = new[] { "lightning", "electric", "hit", "impact", "combat", "directional", "one-shot" },
            size = new double[] { 144, 112 },
            origin = new double[] { 76, 56 },
            duration = 0.9,
            loop = false,
            fps = 30,
            bg = "dark",
            options = new Opts { ["palette"] = VOLT, ["seed"] = 3.0 },
        };

        public override Meta meta => META;

        private const double SNAP = 0.05;
        private static readonly int ASH = hex("#6a6680");

        private sealed class Frond
        {
            // x, y, distance along the burn from the hit
            public List<double[]> pts;
            public double w;
        }

        private sealed class Kink
        {
            public double x, y, vx, vy, life, age, next;
            public List<double[]> trail;
        }

        // the burn the current leaves on what it hit: a Lichtenberg fern, main fronds radiating, side fronds alternating
        private static List<Frond> fern(Rng R)
        {
            var output = new List<Frond>();
            void grow(double x, double y, double a, double len, double w, double d, int depth)
            {
                var pts = new List<double[]> { new[] { x, y, d } };
                var side = R.sign();
                for (double s = 0; s < len; s += 1.4)
                {
                    a += R.range(-0.3, 0.3);
                    x += cos(a) * 1.4;
                    y += sin(a) * 1.4;
                    d += 1.4;
                    pts.Add(new[] { x, y, d });
                    if (depth < 2 && s > 2 && R.chance(0.24))
                    {
                        side = -side;
                        grow(x, y, a + side * R.range(0.55, 1.05), (len - s) * R.range(0.3, 0.55), w * 0.6, d, depth + 1);
                    }
                }
                output.Add(new Frond { pts = pts, w = w });
            }
            for (var i = 0; i < 6; i++) grow(0, 0, (i / 6.0) * TAU + R.range(-0.35, 0.35), R.range(18, 32), 1, 0, 0);
            return output;
        }

        private int[] C;
        private Rng R;
        private double seed;
        private Particles ps;
        private Lights lights;
        private List<Frond> tree;
        private double Y0;
        private Kink[] kinked;
        private double t;
        private bool hit;

        public override void create(Opts o)
        {
            C = fit(o.colors("palette"), 8);
            seed = o.num("seed");
            R = new Rng(seed);
            ps = new Particles(new ParticlesOpts { rng = R });
            lights = new Lights();
            tree = fern(R);
            Y0 = R.range(-14, 6);
            // sparks that jink: they fly out and jerk to a new heading every few hundredths of a second
            kinked = new Kink[16];
            for (var i = 0; i < 16; i++)
            {
                double a = R.range(-1.2, 1.2) + (R.chance(0.7) ? 0 : Math.PI), sp = R.range(130, 250);
                kinked[i] = new Kink { x = 0, y = 0, vx = cos(a) * sp, vy = sin(a) * sp - 40, life = R.range(0.2, 0.36), age = -SNAP, next = R.range(0.02, 0.05), trail = new List<double[]>() };
            }
            t = 0;
            hit = false;
        }

        public override void update(double dt, Opts o)
        {
            t += dt;
            if (!hit && t >= SNAP)
            {
                hit = true;
                lights.add(0, 0, 60, C[4], 0.7, 0.3);
                lights.add(0, 0, 14, WHITE, 0.5, 0.07);
                for (var i = 0; i < 3; i++) ps.spawn(P.SMOKE, R.range(-3, 5), R.range(-4, 2), R.range(-5, 8), -R.range(8, 16), R.range(0.55, 0.75), mix(ASH, C[4], 0.3), R.range(2.5, 3.8), R.range(0.08, 0.16));
            }
            foreach (var s in kinked)
            {
                if ((s.age += dt) < 0 || s.age >= s.life) continue;
                if ((s.next -= dt) <= 0)
                {
                    s.next = R.range(0.025, 0.055);
                    double sp = hypot(s.vx, s.vy), a = Math.Atan2(s.vy, s.vx) + R.sign() * R.range(0.6, 1.3);
                    s.vx = cos(a) * sp;
                    s.vy = sin(a) * sp;
                    s.trail.Add(new[] { s.x, s.y });
                    if (s.trail.Count > 4) s.trail.RemoveAt(0);
                }
                s.vx -= s.vx * 3 * dt;
                s.vy -= s.vy * 3 * dt - 140 * dt;
                s.x += s.vx * dt;
                s.y += s.vy * dt;
            }
            ps.update(dt);
            lights.update(dt);
        }

        public override void drawBack(Painter p, double tt, Opts o)
        {
            // the fern burns outward from the hit, glowing white, cooling through the palette, then fading
            if (t < SNAP) return;
            // it cools by stepping down the palette, and only the last embers dither away
            double cool = smooth(0.45, 0.85, t), fade = 1 - smooth(0.78, 0.88, t);
            foreach (var br in tree)
                for (var i = 1; i < br.pts.Count; i++)
                {
                    double x0 = br.pts[i - 1][0], y0 = br.pts[i - 1][1], x = br.pts[i][0], y = br.pts[i][1], d = br.pts[i][2], age = t - SNAP - d / 260;
                    if (age < 0) break;
                    var k = exp(-age / 0.22) - cool * 0.3;
                    var c = k > 0.75 ? WHITE : k > 0.45 ? C[6] : k > 0.25 ? C[5] : k > 0.1 ? C[4] : k > -0.05 ? C[2] : C[1];
                    p.line(x0, y0, x, y, c, fade);
                    if (br.w >= 1 && d < 9) p.line(x0 + 1, y0, x + 1, y, k > 0.45 ? C[5] : C[2], fade);
                    if ((i & 3) == 0 && k > 0) p.glow(x, y, 5, C[5], 0.35 * k * fade);
                }
            ps.draw(p, "back");
        }

        public override void draw(Painter p, double tt, Opts o)
        {
            var f = (int)Math.Floor(t * 30 + 1e-4);
            // the arc snaps in from the left in two frames, holds and flickers, then lets go
            if (t < 0.32)
            {
                var r = rng(seed, 2, f);
                var b = zigzag(r, -66, Y0, 0, 0, 0.22, 0.35);
                var u = clamp(t / SNAP);
                var k = t < SNAP ? 1 : t < 0.2 ? (f % 2 != 0 ? 0.7 : 1) : 0.55 * (1 - (t - 0.2) / 0.12);
                var shown = b;
                if (u < 1)
                {
                    shown = new Bolt();
                    shown.paths.Add(b.paths[0]);
                }
                stroke(p, shown, k, C, t < SNAP + 0.034 ? 0.95 : 0.7, new StrokeOpts { upTo = u, hero = t >= SNAP && t < SNAP + 0.034 });
                if (u < 1)
                {
                    var tp = b.paths[0].pts;
                    var hp = tp[(int)Math.Floor(u * (tp.Count - 1))];
                    p.circle(hp[0], hp[1], 2, WHITE);
                    p.glow(hp[0], hp[1], 14, C[5], 0.6);
                }
            }
            // the hit point overloads: a tight knot of tiny zigzags re-struck every frame round a white heart
            if (t >= SNAP && t < 0.45)
            {
                var a = (t - SNAP) / 0.4;
                var r = rng(seed, 5, f);
                var R0 = 8 * (1 - a * 0.6);
                var m = round(11 * (1 - a * 0.5));
                for (var i = 0; i < m; i++)
                {
                    double ang = r.range(0, TAU), d0 = r.range(0.5, R0 * 0.5), ang2 = ang + r.range(-1.2, 1.2), d1 = r.range(R0 * 0.55, R0);
                    crackle(p, zigzag(r, cos(ang) * d0, sin(ang) * d0, cos(ang2) * d1, sin(ang2) * d1, 0.5, 0), 0.75 * (1 - a) + 0.25, C, 0.25);
                }
                p.circle(0, 0, 3 * (1 - a) + 1, C[5]);
                p.circle(0, 0, 2 * (1 - a) + 0.5, WHITE);
                p.glow(0, 0, 20, C[4], 0.55 * (1 - a));
                if (t < SNAP + 0.07) p.glow(0, 0, 9, WHITE, 0.4);
            }
            // the sparks: a bright head, the zigzag behind it cooling
            foreach (var s in kinked)
            {
                if (s.age < 0 || s.age >= s.life) continue;
                var k = 1 - s.age / s.life;
                var path = new List<double[]>(s.trail) { new[] { s.x, s.y } };
                for (var i = 0; i < path.Count - 1; i++) p.line(path[i][0], path[i][1], path[i + 1][0], path[i + 1][1], i == path.Count - 2 ? (k > 0.5 ? WHITE : C[6]) : k > 0.5 ? C[5] : C[4], 0.6 + 0.4 * ((double)i / path.Count));
                p.px(s.x, s.y, k > 0.4 ? WHITE : C[5]);
                p.glow(s.x, s.y, 4, C[5], 0.4 * k);
            }
            // the light strobes as it dies
            if (t >= SNAP) p.glow(0, 0, 40 * Math.Max(0, 1 - t / 0.85), C[3], 0.45 * exp(-(t - SNAP) * 5) * (f % 2 != 0 ? 0.7 : 1));
            ps.draw(p, "front");
            lights.draw(p);
        }
    }
}
