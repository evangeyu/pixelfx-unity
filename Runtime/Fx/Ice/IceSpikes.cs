// The eruption recipe (a frost line racing ahead, each spike punching up white with a spray of shards, a puff
// and a glint, the floor frosting behind) is adapted from Sprite Fusion's open-source ice
// (https://www.spritefusion.com/pixel-art-vfx/ice), MIT License, Copyright (c) 2026 Hugo Duprez.
// port-of: src/fx/ice/ice-spikes.js@3dfab7eec367e17d933e0421966ae634b9f2660d
using System;
using System.Collections.Generic;
using static PixelFx.Px;
using static PixelFx.Effects.IceLib;

namespace PixelFx.Effects
{
    public sealed class IceSpikes : Effect
    {
        public const string ID = "ice/ice-spikes";

        private static readonly Meta META = new Meta
        {
            name = "Ice spikes",
            desc = "A frost line races along the floor and clusters of jagged ice blades burst up behind it in a rising wave, glint, flash white together and shatter into toppling shards.",
            tags = new[] { "ice", "spikes", "ground", "wave", "directional", "magic", "one-shot" },
            size = new double[] { 264, 112 },
            origin = new double[] { 24, 96 },
            duration = 3,
            loop = false,
            fps = 30,
            bg = "ground",
            options = new Opts { ["palette"] = new[] { "#151a3d", "#212f6b", "#2c58aa", "#3a8bd8", "#62c8f4", "#a6ecff", "#dcfbff", "#ffffff" }, ["reach"] = 172.0, ["height"] = 56.0, ["seed"] = 3.0 },
        };

        public override Meta meta => META;

        private const double START = 0.04, RUN = 0.44; // the frost line runs out
        private const double SHIMMER = 0.74; // a glint runs down the line
        private const double TREMBLE = 1.2, FLASH = 1.36, SHATTER = 1.42; // they shiver, flash white together and break
        private const double MELT = 1.75; // the frost goes, oldest first

        private sealed class SBlade
        {
            public double dx, h, w, lean, delay, jag;
            public bool back, main;
        }

        private sealed class Cluster
        {
            public double x, q, H, W, t0;
            public List<SBlade> blades;
            public SBlade main;
            public bool up;
        }

        private struct BladeNow
        {
            public double g, x, tx, ty;
            public bool white;
        }

        private int[] C, RAMP;
        private Rng R;
        private double REACH;
        private Particles ps;
        private Bits bits;
        private Lights lights;
        private Panes panes;
        private readonly List<Cluster> clusters = new List<Cluster>();
        private Cluster crest;
        private double t;
        private bool broke, trembled;

        private void splinter(double x, double y, double vx, int n)
        {
            for (var i = 0; i < n; i++) bits.add(new Bit { kind = B.SHARD, x = x + R.range(-2, 2), y = y - 1, vx = vx * 0.5 + R.range(-45, 45), vy = -R.range(30, 100), g = 0.8, drag = 0.6, bounce = 0.35, life = R.range(0.4, 0.75), a = R.range(0, TAU), va = R.range(-18, 18), s = R.range(1.2, 2.4), c = C[R.Int(4, 7)] });
        }

        private double front(double t) => REACH * (1 - pow(1 - seg(t, START, START + RUN), 1.7));
        private double reachedAt(double x) => START + RUN * (1 - pow(1 - clamp(x / REACH), 1 / 1.7));
        // clusters along the line: heights swelling to a crest past the middle and falling off at the end
        private static double env(double q) => 0.28 + 0.72 * exp(-pow((q - 0.64) / 0.3, 2));

        public override void create(Opts o)
        {
            C = fit(o.colors("palette"), 8);
            RAMP = new[] { C[1], C[3], C[4], C[6], C[7] };
            R = new Rng(o.num("seed"));
            REACH = o.num("reach");
            Func<double, double> floor = _ => 0;
            ps = new Particles(new ParticlesOpts { rng = R, ground = floor, sparks = new[] { C[7], C[6], C[5], C[4] }, haze = C[5] });
            bits = new Bits(floor);
            lights = new Lights();
            panes = new Panes(floor)
            {
                onCrumble = q =>
                {
                    splinter(q.x, 0, 0, 3);
                    ps.spawn(P.VAPOUR, q.x, -1, R.range(-12, 12), -R.range(2, 8), R.range(0.4, 0.7), C[6], R.range(1.4, 2.2));
                },
                onLand = (q, x, y, v) =>
                {
                    if (v < 110) return;
                    ps.spawn(P.VAPOUR, x, y - 1, R.range(-20, 20), -R.range(2, 8), R.range(0.4, 0.7), C[6], R.range(1.4, 2.4));
                    splinter(x, y, q.vx, 3);
                    if (R.chance(0.3)) ps.spawn(P.STAR, x, y - 2, 0, -5, R.range(0.2, 0.4), WHITE, R.range(0.8, 1.6));
                },
            };
            // a main blade leaning into the wave and two to four splayed round it
            clusters.Clear();
            var height = o.num("height");
            for (double x = 10; x < REACH - 2; x += R.range(20, 26))
            {
                double q = x / REACH, H = height * env(q) * R.range(0.88, 1.06), W = clamp(H * 0.36, 5, 14), lean = H * R.range(0.2, 0.34);
                // a big blade leaning into the wave, a smaller one behind it leaning further, a stub in front of its foot
                var list = new List<SBlade>
                {
                    new SBlade { dx = W * R.range(0.35, 0.6), h = H * R.range(0.5, 0.7), w = W * 0.7, lean = H * R.range(0.4, 0.6), back = true, delay = R.range(0.02, 0.05), jag = R.chance(0.5) ? R.range(0.35, 0.6) : -1 },
                    new SBlade { dx = 0, h = H, w = W, lean = lean, back = false, delay = 0, jag = R.chance(0.7) ? R.range(0.32, 0.58) : -1, main = true },
                };
                if (H > 14) list.Add(new SBlade { dx = -W * R.range(0.35, 0.55), h = H * R.range(0.24, 0.4), w = W * 0.55, lean = -H * R.range(0, 0.12), back = false, delay = R.range(0.03, 0.07), jag = -1 });
                clusters.Add(new Cluster { x = x, q = q, H = H, W = W, blades = list, main = list[1], t0 = reachedAt(x) + 0.012, up = false });
            }
            crest = clusters[0];
            foreach (var c in clusters)
                if (c.H > crest.H) crest = c;
            t = 0;
            broke = false;
            trembled = false;
        }

        // a blade's base, tip and look right now
        private BladeNow pose(Cluster c, SBlade b)
        {
            var g = ease.outBack(clamp((t - c.t0 - b.delay) / 0.09), 2.2);
            var x = c.x + b.dx;
            return new BladeNow { g = g, x = x, tx = x + b.lean * g, ty = -b.h * g, white = t - c.t0 - b.delay < 0.03 || (t >= FLASH && t < SHATTER) };
        }

        private void drawClusters(Painter p)
        {
            if (t >= SHATTER) return;
            for (var pass = 0; pass < 3; pass++)
                foreach (var c in clusters)
                {
                    if (t < c.t0) continue;
                    var jx = t >= TREMBLE && t < FLASH ? ((Math.Floor(t * 40) + round(c.x)) % 2 != 0 ? 1 : 0) : 0;
                    foreach (var b in c.blades)
                    {
                        if ((pass == 0) != b.back || (pass == 1) != b.main) continue;
                        var s = pose(c, b);
                        if (s.g <= 0) continue;
                        var gl = (t - SHIMMER - c.q * 0.34) / 0.2;
                        blade(p, s.x + jx, 0, s.tx + jx, s.ty, b.w, C, new BladeOpts { white = s.white, jag = b.jag, dim = b.back ? 1 : 0, glint = gl >= 0 && gl <= 1 ? gl : -1 });
                    }
                    if (pass == 2)
                    {
                        // light: a pop at the base as it bursts, a cold glow up its length while it stands
                        var pop = clamp(1 - (t - c.t0) / 0.15);
                        var wh = t >= FLASH;
                        p.glow(c.x + c.main.lean * 0.4, -c.H * 0.45, c.H * 0.9 + 10, C[4], (0.16 + 0.42 * pop + (wh ? 0.4 : 0)) * (0.85 + 0.15 * sin(t * 3 + c.x)));
                        if (pop > 0) p.glow(c.x, -2, 14, WHITE, 0.55 * pop);
                    }
                }
        }

        // the frosted floor: a crust with rime tufts, a bloom under the surface, a white-hot head while it runs
        private void drawFrost(Painter p)
        {
            var fr = front(t);
            for (var x = -3; x <= Math.Min(fr, REACH + 6); x++)
            {
                double q = clamp(x / REACH), age = t - reachedAt(Math.Max(0, x)), a = 1 - smooth(MELT + q * 0.35, MELT + q * 0.35 + 0.6, t);
                if (a <= 0 || age < 0) continue;
                double h = rand(x, 17), grow = smooth(0, 0.3, age);
                var head = fr - x < 3 && fr < REACH;
                p.dot(x, 0, head || age < 0.06 || h < 0.3 ? WHITE : C[6], a);
                var L = h < 0.45 ? round(grow * (1 + rand(x, 5) * 2.6)) : 0;
                for (var j = 1; j <= L; j++) p.dot(x, -j, j == L ? WHITE : C[5], a);
                if (L > 1 && rand(x, 9) < 0.5) p.dot(x + 1, -L + 1, C[6], a);
                var D = grow * (2 + rand(x, 11) * 4) * (1 - q * 0.3);
                for (var j = 1; j <= D; j++) p.dot(x, j, rand(x * 31 + j, 7) < 0.06 ? WHITE : j < 2 ? C[5] : j < 4 ? C[4] : C[3], a * (1.1 - j / (D + 1)));
                if (head) p.dot(x, -1, WHITE);
            }
            if (fr < REACH && t > START)
            {
                p.glow(fr, -2, 16, C[6], 0.6);
                p.glow(fr, -1, 7, WHITE, 0.6);
            }
        }

        private void breakBlade(Cluster c, SBlade b)
        {
            var s = pose(c, b);
            double ax = s.tx - s.x, ay = s.ty, L = orOne(hypot(ax, ay)), nx = -ay / L, ny = ax / L, hw = b.w / 2;
            var tri = new List<double[]> { new[] { s.x - nx * hw, -ny * hw }, new[] { s.tx, s.ty }, new[] { s.x + nx * hw, ny * hw } };
            var ang = Math.Atan2(ay, ax) + Math.PI / 2;
            var parts = new List<List<double[]>> { tri };
            if (b.h > 9)
            {
                var next = new List<List<double[]>>();
                foreach (var poly in parts) next.AddRange(splitPoly(poly, s.x + ax * 0.4, ay * 0.4, ang));
                parts = next;
            }
            if (b.h > 22)
            {
                var next = new List<List<double[]>>();
                foreach (var poly in parts)
                {
                    if (poly.Exists(pt => pt[1] < ay * 0.5)) next.AddRange(splitPoly(poly, s.x + ax * 0.72, ay * 0.72, ang));
                    else next.Add(poly);
                }
                parts = next;
            }
            foreach (var part in parts)
            {
                double mx = 0, my = 0;
                foreach (var pt in part)
                {
                    mx += pt[0];
                    my += pt[1];
                }
                mx /= part.Count;
                my /= part.Count;
                var up = clamp(-my / 40);
                var rel = new List<double[]>();
                foreach (var pt in part) rel.Add(new[] { pt[0] - mx, pt[1] - my });
                panes.add(new Pane
                {
                    pts = rel, x = mx, y = my, vx = R.range(-25, 60), vy = -R.range(40, 130) * (0.5 + up), a = 0, va = R.range(-8, 8), f = R.range(-0.7, 0.7), vf = R.range(-6, 6),
                    lit = b.back ? 0.45 : 0.75, g = 0.9, drag = 0.6, bounce = 0.3, solid = true, ridge = Math.Atan2(ay, ax), brittle = b.h > 30 ? 2 : 1, crumble = R.range(0.12, 0.4), life = R.range(1, 1.4),
                });
            }
            for (var i = 0; i < 2 + b.h / 7; i++)
            {
                var u = R.next();
                bits.add(new Bit { kind = R.chance(0.15) ? B.CHUNK : B.SHARD, x = s.x + ax * u + R.range(-1.5, 1.5), y = ay * u, vx = R.range(-60, 90), vy = -R.range(60, 230), g = 0.9, drag = 0.6, bounce = 0.3, life = R.range(0.7, 1.3), a = R.range(0, TAU), va = R.range(-20, 20), s = R.range(1.2, 3.2), c = C[R.Int(4, 7)], ramp = RAMP });
            }
        }

        public override void update(double dt, Opts o)
        {
            t += dt;
            // the cast: a puff and a spray where the line starts
            if (t - dt <= START && t > START)
            {
                for (var i = 0; i < 4; i++) ps.spawn(P.VAPOUR, R.range(0, 6), -R.range(0, 3), R.range(10, 60), -R.range(2, 12), R.range(0.4, 0.7), C[6], R.range(2, 3.2));
                lights.add(4, -4, 26, C[5], 0.6, 0.25);
            }
            // the running front throws frost: streaks along the floor, motes, vapour
            var fr = front(t);
            if (t > START && fr < REACH - 1)
            {
                if (R.chance(0.5)) ps.spawn(P.STREAK, fr - R.range(4, 12), -R.range(1, 3), R.range(40, 80), -R.range(0, 6), R.range(0.08, 0.14), R.chance(0.5) ? C[6] : WHITE);
                if (R.chance(0.3)) ps.spawn(P.FLAKE, fr, -1, R.range(10, 50), -R.range(20, 70), R.range(0.5, 0.9), R.chance(0.5) ? WHITE : C[6], R.range(0.5, 1.2));
                if (R.chance(0.12)) ps.spawn(P.VAPOUR, fr, -R.range(0, 3), R.range(20, 60), -R.range(2, 10), R.range(0.4, 0.7), C[6], R.range(1.6, 2.8));
            }
            foreach (var c in clusters)
            {
                if (c.up || t < c.t0) continue;
                c.up = true;
                // each cluster bursts up: shards sprayed forward, a puff, motes, a glint at the tip once it stands
                var big = ReferenceEquals(c, crest);
                var n = 3 + round(c.H / 8);
                for (var i = 0; i < n; i++)
                {
                    double a = -Math.PI / 2 + R.range(-1.1, 1.0), sp = R.range(60, 190) * (0.45 + c.H / 44);
                    bits.add(new Bit { kind = B.SHARD, x = c.x + R.range(-3, 3), y = -1, vx = cos(a) * sp + 25, vy = sin(a) * sp, g = 0.8, drag = 0.6, bounce = 0.3, life = R.range(0.6, 1.1), a = R.range(0, TAU), va = R.range(-18, 18), s = R.range(1.2, 3), c = C[R.Int(5, 7)] });
                }
                ps.spawn(P.VAPOUR, c.x, -1, R.range(-10, 40), -R.range(2, 10), R.range(0.5, 0.9), C[6], R.range(2.2, 3.4) * (0.6 + c.H / 60));
                for (var i = 0; i < 2; i++) ps.spawn(P.FLAKE, c.x + R.range(-4, 4), -R.range(2, c.H * 0.5), R.range(-20, 40), -R.range(20, 60), R.range(0.6, 1.1), R.chance(0.5) ? WHITE : C[6], R.range(0.5, 1.3));
                if (c.H > 16) ps.spawn(P.STAR, c.x + c.main.lean, -c.H * 0.96, 0, -4, R.range(0.3, 0.5), WHITE, R.range(1.4, 2.6), 0.08);
                lights.add(c.x, -c.H * 0.4, 16 + c.H * 0.6, C[5], 0.5, 0.18);
                if (big)
                {
                    lights.add(c.x, -c.H * 0.5, 54, WHITE, 0.5, 0.14);
                    for (var i = 0; i < 4; i++) ps.spawn(P.VAPOUR, c.x + R.range(-6, 6), -R.range(0, 4), R.range(-40, 60), -R.range(4, 16), R.range(0.6, 1), C[6], R.range(3, 4.5));
                }
            }
            // while they stand: glints wink on the blades
            if (t > START + RUN && t < TREMBLE && R.chance(0.09))
            {
                var c = R.pick(clusters);
                var b = R.pick(c.blades);
                var s = pose(c, b);
                var u = R.range(0.3, 0.95);
                ps.spawn(P.STAR, s.x + (s.tx - s.x) * u, s.ty * u, 0, -3, R.range(0.25, 0.5), R.chance(0.6) ? WHITE : C[6], R.range(0.6, 2));
            }
            // they shiver: chips fall
            if (!trembled && t >= TREMBLE)
            {
                trembled = true;
                foreach (var c in clusters)
                    for (var i = 0; i < 2; i++) bits.add(new Bit { kind = B.SHARD, x = c.x + R.range(-4, 4), y = -R.range(4, c.H * 0.8), vx = R.range(-20, 20), vy = -R.range(0, 30), g = 0.8, drag = 0.5, bounce = 0.3, life = R.range(0.3, 0.6), a = R.range(0, TAU), va = R.range(-18, 18), s = R.range(1, 1.8), c = C[R.Int(5, 7)] });
            }
            if (!broke && t >= SHATTER)
            {
                broke = true;
                // all at once: every blade breaks into toppling pieces, splinters and ice dust, light along the line
                foreach (var c in clusters)
                {
                    foreach (var b in c.blades) breakBlade(c, b);
                    for (var i = 0; i < 2; i++) ps.spawn(P.VAPOUR, c.x + R.range(-6, 6), -R.range(1, 8), R.range(-30, 50), -R.range(4, 18), R.range(0.6, 1.1), C[6], R.range(2.4, 4) * (0.7 + c.H / 60));
                    if (R.chance(0.7)) ps.spawn(P.STAR, c.x + R.range(-6, 6), -R.range(4, c.H), R.range(-10, 10), -R.range(6, 20), R.range(0.4, 0.8), R.chance(0.5) ? WHITE : C[6], R.range(1, 2.2));
                    for (var i = 0; i < 2; i++) ps.spawn(P.FLAKE, c.x + R.range(-6, 6), -R.range(4, c.H), R.range(-30, 60), -R.range(30, 90), R.range(0.9, 1.5), R.chance(0.6) ? WHITE : C[6], R.range(0.5, 1.5));
                    lights.add(c.x, -c.H * 0.5, 22 + c.H, WHITE, 0.45, 0.12);
                }
                for (var i = 0; i < 5; i++) lights.add((REACH * (i + 0.5)) / 5, -18, 40, C[4], 0.4, 0.5);
            }
            // the shatter's dust settles; glints on the debris
            if (broke && t < SHATTER + 0.8 && R.chance(0.1) && bits.list.Count > 0)
            {
                var b = R.pick(bits.list);
                ps.spawn(P.STAR, b.x, b.y - 1, 0, -3, R.range(0.2, 0.4), R.chance(0.5) ? WHITE : C[6], R.range(0.6, 1.5));
            }
            ps.update(dt);
            bits.update(dt);
            panes.update(dt);
            lights.update(dt);
            endBy(t, META.duration, ps, bits, panes);
        }

        public override void drawBack(Painter p, double tt, Opts o)
        {
            drawFrost(p);
            ps.draw(p, "back");
        }

        public override void draw(Painter p, double tt, Opts o)
        {
            drawClusters(p);
            // the cold light the frosted floor gives off
            double k = (1 - smooth(MELT, MELT + 0.9, t)) * smooth(START, START + 0.3, t), fr = front(t);
            for (var i = 0; i < 6; i++) p.glow((fr * (i + 0.5)) / 6, -3, 26, C[4], 0.15 * k);
            if (t >= FLASH && t < SHATTER + 0.1)
                foreach (var c in clusters) sparkle(p, c.x + c.main.lean, -c.H, 6 * (1 - clamp((t - FLASH) / 0.16)), C[6], C[4], 0.4);
            panes.draw(p, C);
            bits.draw(p);
            ps.draw(p, "front");
            lights.draw(p);
        }
    }
}
