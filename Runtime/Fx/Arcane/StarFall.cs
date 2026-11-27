// The slanted streaks landing with a ring and a kick of bits follow Sprite Fusion's open-source rain
// (https://www.spritefusion.com/pixel-art-vfx/rain), MIT License, Copyright (c) 2026 Hugo Duprez.
// port-of: src/fx/arcane/star-fall.js@cb62831324b95e0ffcbdd2aa718fabe8c5bf0f0e
using System;
using System.Collections.Generic;
using static PixelFx.Px;
using static PixelFx.Effects.ArcaneLib;

namespace PixelFx.Effects
{
    public sealed class StarFall : Effect
    {
        public const string ID = "arcane/star-fall";

        private static readonly Meta META = new Meta
        {
            name = "Star fall",
            desc = "Stars streak down on long trails across an area, each landing with a white flash, a ring across the floor and a kick of sparks.",
            tags = new[] { "arcane", "star", "meteor", "rain", "aoe", "magic", "ground", "one-shot" },
            size = new double[] { 232, 172 },
            origin = new double[] { 124, 150 },
            duration = 2.5,
            loop = false,
            fps = 30,
            bg = "ground",
            options = new Opts { ["palette"] = PAL.arcane, ["seed"] = 13.0 },
        };

        public override Meta meta => META;

        private const int N = 11;
        private const double SPREAD = 46, H = 124, SLANT = 0.38, TRAIL = 0.17;

        private sealed class StarItem
        {
            public double x, y, sx, sy, t0, T, ph;
            public bool landed, big;
        }

        private sealed class HitItem
        {
            public double x, y, t;
            public bool big;
        }

        private int[] C, bandRamp, pick0, pick1;
        private Rng R;
        private Particles ps;
        private Lights lights;
        private StarItem[] stars;
        private List<HitItem> hits;
        private double t;

        public override void create(Opts o)
        {
            C = fit(o.colors("palette"), 8);
            bandRamp = new[] { C[3], C[5], C[6], WHITE };
            pick0 = new[] { WHITE, C[6], C[5] };
            pick1 = new[] { WHITE, C[6] };
            R = new Rng(o.num("seed"));
            ps = new Particles(new ParticlesOpts { rng = R, ground = _ => 0, sparks = new[] { WHITE, C[6], C[5], C[4] } });
            lights = new Lights();
            // where they land: spread over the area in a shuffled order, a little in front of or behind the line
            var xs = new double[N];
            for (var i = 0; i < N; i++) xs[i] = -SPREAD + ((i + R.range(0.2, 0.8)) * 2 * SPREAD) / N;
            for (var i = N - 1; i > 0; i--)
            {
                var j = R.Int(0, i);
                (xs[i], xs[j]) = (xs[j], xs[i]);
            }
            stars = new StarItem[N];
            for (var i = 0; i < N; i++)
            {
                double x = xs[i], y = R.range(-3, 2), h = H * R.range(0.85, 1);
                stars[i] = new StarItem { x = x, y = y, sx = x - h * SLANT, sy = y - h, t0 = 0.04 + i * 0.105 + R.range(0, 0.05), T = R.range(0.3, 0.4), landed = false, big = R.chance(0.35), ph = R.range(0, TAU) };
            }
            hits = new List<HitItem>();
            t = 0;
        }

        private static (double x, double y, double q) at(StarItem s, double tt)
        {
            double q = clamp((tt - s.t0) / s.T), e = q * (0.35 + 0.65 * q);
            return (s.sx + (s.x - s.sx) * e, s.sy + (s.y - s.sy) * e, q);
        }

        private void star(Painter p, StarItem s)
        {
            var (x, y, _) = at(s, t);
            // the trail: a long tapered streak back up its path, white at the head, thinning into violet
            var n = 20;
            for (var k = n; k >= 1; k--)
            {
                var (ax, ay, _) = at(s, t - (k * TRAIL) / n);
                var (bx, by, _) = at(s, t - ((k - 1) * TRAIL) / n);
                var u = (double)k / n;
                if (t - (k * TRAIL) / n < s.t0) continue;
                var c = u < 0.15 ? WHITE : u < 0.4 ? C[6] : u < 0.7 ? C[5] : C[4];
                // a second line beside the first near the head gives it body; the tail thins to a dithered thread
                if (u < (s.big ? 0.55 : 0.35)) p.line(ax + 1, ay, bx + 1, by, u < 0.2 ? C[6] : C[5], 1.1 - u * 1.4);
                p.line(ax, ay, bx, by, c, 1.3 - u);
                if (k % 3 == 0) p.glow(ax, ay, 7 * (1 - u) + 2, C[5], 0.3 * (1 - u));
            }
            // the head: a twinkling four-point star
            if (s.big) flare(p, x, y, 7 + 1.5 * sin(t * 40 + s.ph), 0.8, C);
            else sparkle(p, x, y, 3.5 + sin(t * 40 + s.ph), C[6], C[5], 0.6);
            p.circle(x, y, s.big ? 1.6 : 1.1, WHITE);
            p.glow(x, y, s.big ? 18 : 13, C[5], 0.6);
            p.glow(x, y, 5, WHITE, 0.35);
        }

        private void hit(Painter p, HitItem h, bool far)
        {
            var k = (t - h.t) / 0.45;
            if (k < 0 || k >= 1) return;
            Func<double, bool> keep = far ? g => sin(g) < 0 : g => sin(g) >= 0;
            band(p, h.x, h.y, 3 + (h.big ? 22 : 16) * ease.outCubic(k), 0.26, Math.Max(1, 2.5 * (1 - k)), 1.15 - k, bandRamp, keep, k < 0.2);
        }

        public override void update(double dt, Opts o)
        {
            t += dt;
            foreach (var s in stars)
            {
                if (t < s.t0 || s.landed) continue;
                var (x, y, q) = at(s, t);
                if (R.chance(0.55)) ps.spawn(P.STAR, x + R.range(-1.5, 1.5), y + R.range(-1.5, 1.5), R.range(-12, 12), R.range(-8, 4), R.range(0.35, 0.7), R.pick(pick0), R.chance(0.7) ? R.range(0.4, 0.9) : R.range(1.2, 1.8));
                if (q >= 1)
                {
                    s.landed = true;
                    hits.Add(new HitItem { x = s.x, y = s.y, t = t, big = s.big });
                    lights.add(s.x, s.y - 12, s.big ? 46 : 38, C[5], 0.9, 0.32);
                    lights.add(s.x, s.y - 3, 16, WHITE, 0.8, 0.08);
                    for (int i = 0, n = s.big ? 14 : 9; i < n; i++)
                    {
                        double a = -Math.PI / 2 + R.range(-1.35, 1.35), sp = R.range(50, 150);
                        ps.spawn(P.SPARK, s.x, Math.Min(-1, s.y - 1), cos(a) * sp, sin(a) * sp, R.range(0.2, 0.5));
                    }
                    for (var i = 0; i < 4; i++) ps.spawn(P.STAR, s.x + R.range(-4, 4), s.y - R.range(2, 8), R.range(-15, 15), -R.range(10, 35), R.range(0.4, 0.8), R.pick(pick1), R.range(0.8, 2));
                }
            }
            ps.update(dt);
            lights.update(dt);
        }

        public override void drawBack(Painter p, double _, Opts o)
        {
            // the area lit beneath while they fall
            var k = clamp(t / 0.3) * (1 - clamp((t - 1.7) / 0.7));
            if (k > 0)
            {
                p.glow(-36, -1, 40, C[4], 0.14 * k);
                p.glow(0, -1, 40, C[4], 0.14 * k);
                p.glow(36, -1, 40, C[4], 0.14 * k);
            }
            foreach (var h in hits) hit(p, h, true);
            // a glowing mark where each landed, cooling away
            foreach (var h in hits)
            {
                var k2 = 1 - (t - h.t) / 0.7;
                if (k2 <= 0) continue;
                p.dot(h.x, h.y, k2 > 0.6 ? WHITE : C[6], k2 * 1.5);
                p.dot(h.x - 1, h.y, C[5], k2 * 1.2);
                p.dot(h.x + 1, h.y, C[5], k2 * 1.2);
                p.glow(h.x, h.y - 1, 10, C[5], 0.35 * k2);
            }
            ps.draw(p, "back");
        }

        public override void draw(Painter p, double _, Opts o)
        {
            foreach (var s in stars) if (t >= s.t0 && !s.landed) star(p, s);
            foreach (var h in hits)
            {
                hit(p, h, false);
                var k = (t - h.t) / 0.22;
                if (k < 0 || k >= 1) continue;
                if (k < 0.35) p.circle(h.x, h.y - 2, 5 * (1 - k / 0.35) + 1, WHITE);
                flare(p, h.x, h.y - 2, (h.big ? 16 : 12) * pow(1 - k, 1.5) + 2, 1 - k, C);
            }
            ps.draw(p, "front");
            lights.draw(p);
        }
    }
}
