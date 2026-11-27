// The hold-then-break (it closes round the character, holds with glints, cracks, then bursts into tumbling
// pieces, mist and light) is adapted from Sprite Fusion's open-source ice freeze (https://www.spritefusion.com/pixel-art-vfx/ice),
// MIT License, Copyright (c) 2026 Hugo Duprez.
// port-of: src/fx/nature/root-snare.js@e5516f80b0ce27b1cc30fe10dde750b526be1864
using System;
using System.Collections.Generic;
using static PixelFx.Px;
using static PixelFx.Effects.NatureLib;

namespace PixelFx.Effects
{
    public sealed class RootSnare : Effect
    {
        public const string ID = "nature/root-snare";

        private static readonly Meta META = new Meta
        {
            name = "Root snare",
            desc = "The floor cracks and roots burst up round the character, spiralling round its legs; they cinch tight with a snap, hold, then crack and crumble into bark and dust.",
            tags = new[] { "nature", "roots", "plant", "snare", "root", "status", "actor", "one-shot" },
            size = new double[] { 128, 96 },
            origin = new double[] { 64, 78 },
            duration = 2.7,
            loop = false,
            fps = 30,
            bg = "ground",
            actor = 2,
            options = new Opts
            {
                ["palette"] = new[] { "#140c08", "#2a1a10", "#46301e", "#64462a", "#86623a", "#a8824e", "#ccaa70", "#ecd6a0" },
                ["glow"] = new[] { "#123818", "#2f7a2a", "#6cb83a", "#c8f070" },
                ["seed"] = 7.0,
            },
        };

        public override Meta meta => META;

        private static readonly Pose GRAB = Pose.of("turn", 0.9, "crouch", 3, "fx", -12, "fy", -34, "bx", 12, "by", -28, "ffx", -2, "fbx", 3);
        private static readonly Act ACT = new Act
        {
            poses = new List<Key>
            {
                new Key(-0.24, READY.with(Pose.of("ffx", -2, "fbx", 3))),
                new Key(0.3, Pose.of("turn", 0.9, "lean", -1, "crouch", 2, "fx", -10, "fy", -24, "bx", 11, "by", -24, "ffx", -2, "fbx", 3)),
                new Key(0.62, GRAB, "snap"),
                new Key(0.86, GRAB.with(Pose.of("lean", -3, "fy", -37, "by", -27))),
                new Key(1.1, GRAB.with(Pose.of("lean", 3, "fy", -27, "by", -37))),
                new Key(1.34, GRAB.with(Pose.of("lean", -3, "fy", -37, "by", -27))),
                new Key(1.58, GRAB.with(Pose.of("lean", 3, "fy", -27, "by", -37))),
                new Key(1.75, GRAB.with(Pose.of("crouch", 6))),
                new Key(1.8, Pose.of("turn", 1.1, "crouch", -1, "y", -3, "fx", -14, "fy", -36, "bx", 15, "by", -36, "ffx", -3, "ffy", -6, "fbx", 4, "fby", -6), "snap"),
                new Key(2.05, READY.with(Pose.of("y", 0, "crouch", 5))),
                new Key(2.7, READY.with(Pose.of("ffx", -2, "fbx", 3))),
            },
            hits = new List<Hit>
            {
                new Hit { t = 0.62, stop = 0.05, shake = 0.1, amp = 1 },
                new Hit { t = 1.75, stop = 0.04, shake = 0.14, amp = 2 },
            },
        };

        public override Act act => ACT;

        private const double SY = 0.34, CINCH = 0.62, BREAK = 1.75;
        private const int NP = 48;
        private static readonly double[][] SNAP_PTS = { new double[] { -8, -6 }, new double[] { 8, -10 }, new double[] { -7, -15 } };

        private sealed class Root
        {
            public double th0, turns, r0, leg, h, at;
            public int dir;
            public double[] buds;
            public bool burst;
        }

        private struct Pt
        {
            public double x, y, z, s;
        }

        private sealed class Chip
        {
            public double x, y, vx, vy, a, va, s, life;
            public List<double[]> pts;
        }

        // a stroke of bark along the path: lit on its upper side, dark beneath, a ridge of grain, rootlet hairs
        private static void root(Painter p, Pt[] pts, double g, int[] C, bool back, double a)
        {
            var n = (int)Math.Floor(NP * g);
            for (var i = 0; i < n; i++)
            {
                Pt A = pts[i], Bp = pts[i + 1];
                var front = (A.z + Bp.z) / 2 >= 0;
                if (front == back) continue;
                double dx = Bp.x - A.x, dy = Bp.y - A.y, L = hypot(dx, dy);
                if (!truthy(L)) L = 1;
                double nx = -dy / L, ny = dx / L;
                var up = nx * -0.6 + ny * -0.8 > 0 ? 1 : -1;
                double w = (1.4 + 3.6 * pow(1 - A.s, 0.8)) / 2 + 0.35;
                var dim = back ? 1 : 0;
                for (var y = (int)Math.Floor(Math.Min(A.y, Bp.y) - w - 1); y <= Math.Ceiling(Math.Max(A.y, Bp.y) + w + 1); y++)
                    for (var x = (int)Math.Floor(Math.Min(A.x, Bp.x) - w - 1); x <= Math.Ceiling(Math.Max(A.x, Bp.x) + w + 1); x++)
                    {
                        if (y > 0) continue;
                        double px = x + 0.5 - A.x, py = y + 0.5 - A.y, u = (px * dx + py * dy) / (L * L);
                        if (u < -0.2 || u > 1.2) continue;
                        var d = px * nx + py * ny;
                        if (Math.Abs(d) > w) continue;
                        double side = sign(d) * up, q = Math.Abs(d) / w;
                        var i2 = q > 0.72 ? (side > 0 ? 7 : 1) : side > 0 ? (q > 0.3 ? 6 : 5) : q > 0.35 ? 2 : 3;
                        if (q < 0.25 && rand(round(A.s * 40), 3) < 0.4) i2 = 4;
                        p.dot(x, y, C[Math.Max(1, i2 - dim)], a);
                    }
                // rootlet hairs off its underside now and then
                if (i % 7 == 3 && w > 1.2) p.dot(A.x - nx * up * (w + 1), A.y - ny * up * (w + 1), C[2 - dim], a);
            }
        }

        private int[] C, G, leafPal, barkPal;
        private Rng R;
        private Particles ps;
        private Lights lights;
        private List<Chip> chips;
        private Root[] roots;
        private List<double[]>[] cracks;
        private readonly Pt[] pathBuf = new Pt[NP + 1];
        private double t;
        private bool cinched, broken;

        public override void create(Opts o)
        {
            C = fit(o.colors("palette"), 8);
            G = fit(o.colors("glow"), 4);
            R = new Rng(o.num("seed"));
            ps = new Particles(new ParticlesOpts { rng = R, ground = _ => 0, sparks = new[] { G[3], G[2], G[1], G[0] } });
            lights = new Lights();
            chips = new List<Chip>();
            leafPal = new[] { G[0], G[1], G[2], G[3] };
            barkPal = new[] { C[0], C[1], C[2], C[2], C[3], C[4], C[5] };
            roots = new Root[5];
            for (var i = 0; i < 5; i++)
                roots[i] = new Root
                {
                    th0 = (i / 5.0) * TAU + R.range(-0.3, 0.3),
                    dir = (i % 2) != 0 ? 1 : -1,
                    turns = R.range(1.1, 1.6),
                    r0 = R.range(14, 19),
                    leg = R.range(8, 10),
                    h = R.range(13, 21),
                    at = 0.16 + i * 0.07 + R.range(0, 0.04),
                    buds = new[] { R.range(0.35, 0.55), R.range(0.6, 0.85) },
                };
            cracks = new[] { floorCrack(R, -1, R.range(18, 26)), floorCrack(R, 1, R.range(18, 26)) };
            t = 0;
            cinched = false;
            broken = false;
        }

        // one root: from the floor outside the feet it spirals in round the legs and climbs, thinning to its tip
        private Pt[] path(Root r, double cinch)
        {
            for (var i = 0; i <= NP; i++)
            {
                double s = (double)i / NP, th = r.th0 + r.dir * TAU * r.turns * s, rad = lerp(r.r0, r.leg - cinch * 1.6, ease.outCubic(Math.Min(1, s * 3.5)));
                pathBuf[i] = new Pt { x = cos(th) * rad, y = -r.h * pow(s, 1.05) + sin(th) * rad * SY, z = sin(th), s = s };
            }
            return pathBuf;
        }

        private double grow(Root r) => ease.outCubic(clamp((t - r.at) / 0.32));
        private double squeeze() => smooth(CINCH - 0.03, CINCH + 0.05, t) * (1 - 0.4 * smooth(CINCH + 0.05, CINCH + 0.25, t));

        public override void update(double dt, Opts o)
        {
            t += dt;
            var f = Math.Min(1, dt * 120);
            if (t < 0.4 && R.chance(0.3 * f))
            {
                var sd = R.sign();
                ps.spawn(P.GRIT, sd * R.range(4, 22), -1, R.range(-20, 20), -R.range(30, 90), R.range(0.5, 0.9), R.pick(new[] { C[5], C[4] }), 1);
            }
            foreach (var r in roots)
                if (!r.burst && t >= r.at)
                {
                    r.burst = true;
                    var x = cos(r.th0) * r.r0;
                    for (var i = 0; i < 4; i++) chips.Add(new Chip { x = x, y = -1, vx = R.range(-60, 60), vy = -R.range(60, 160), a = R.range(0, TAU), va = R.range(-15, 15), s = R.range(1.2, 2), pts = stoneShape(R), life = R.range(0.6, 0.9) });
                    for (var i = 0; i < 3; i++) ps.spawn(P.DUST, x, -1, R.range(-25, 25), -R.range(4, 18), R.range(0.4, 0.8), C[5], R.range(2, 3.5));
                    lights.add(x, -4, 20, G[2], 0.35, 0.3);
                }
            if (!cinched && t >= CINCH)
            {
                cinched = true;
                lights.add(0, -10, 40, G[3], 0.5, 0.3);
                lights.add(0, -10, 16, WHITE, 0.4, 0.06);
                for (var i = 0; i < 8; i++) ps.spawn(P.DUST, R.range(-12, 12), -R.range(0, 4), R.sign() * R.range(20, 60), -R.range(4, 14), R.range(0.5, 0.9), C[5], R.range(2, 3.5));
                for (var i = 0; i < 6; i++) ps.spawn(P.STAR, R.range(-9, 9), -R.range(4, 20), 0, -4, R.range(0.25, 0.5), G[3], R.range(0.8, 1.8), R.range(0, 0.1));
            }
            // while it holds, motes of green rise off the roots
            if (t > CINCH && t < BREAK && R.chance(0.06 * f)) ps.spawn(P.MOTE, R.range(-9, 9), -R.range(3, 18), R.range(-6, 6), -R.range(14, 30), R.range(0.5, 0.9), G[3], 0.6);
            if (!broken && t >= BREAK)
            {
                broken = true;
                lights.add(0, -10, 36, G[2], 0.4, 0.25);
                // every root crumbles into bark chunks and splinters along its length
                foreach (var r in roots)
                {
                    var pts = path(r, 1);
                    for (var i = 2; i < NP; i += 4)
                    {
                        var q = pts[i];
                        var w = 1.4 + 3.6 * pow(1 - q.s, 0.8);
                        var sx = q.x != 0 ? sign(q.x) : 1;
                        chips.Add(new Chip { x = q.x, y = Math.Min(q.y, -1), vx = sx * R.range(25, 85) + q.x * 3, vy = -R.range(50, 150), a = R.range(0, TAU), va = R.range(-10, 10), s = clamp(w * 0.75, 1.5, 3), pts = stoneShape(R), life = Math.Min(R.range(0.7, 0.95), META.duration - 0.05 - t) });
                        if (i % 10 == 2) ps.spawn(P.GRIT, q.x, Math.Min(q.y, -1), R.range(-40, 40), -R.range(20, 80), Math.Min(R.range(0.6, 0.9), META.duration - 0.05 - t), R.pick(new[] { C[4], C[3], C[2] }), R.chance(0.3) ? 2 : 1);
                    }
                }
                for (var i = 0; i < 10; i++) ps.spawn(P.SMOKE, R.range(-12, 12), -R.range(2, 16), R.range(-25, 25), -R.range(5, 20), Math.Min(R.range(0.6, 0.9), META.duration - 0.05 - t), C[5], R.range(3, 5), 0, 0);
            }
            for (var i = chips.Count - 1; i >= 0; i--)
            {
                var c = chips[i];
                if ((c.life -= dt) <= 0) chips.RemoveAt(i);
                c.vy += 950 * dt;
                c.x += c.vx * dt;
                c.y += c.vy * dt;
                c.a += c.va * dt;
                if (c.y > 0 && c.vy > 0)
                {
                    if (c.vy > 110)
                    {
                        c.y = 0;
                        c.vy *= -0.3;
                        c.vx *= 0.5;
                    }
                    else
                    {
                        c.y = 0;
                        c.vy = c.vx = c.va = 0;
                    }
                }
            }
            ps.update(dt);
            lights.update(dt);
        }

        public override void drawBack(Painter p, double _, Opts o)
        {
            // cracks run out from the feet, a mossy light seeping up from them
            double open = ease.outCubic(clamp(t / 0.25)), hot = smooth(0, 0.3, t) * (1 - smooth(0.5, 1.4, t)), fade = 1 - smooth(META.duration - 0.6, META.duration - 0.15, t);
            foreach (var c in cracks)
            {
                var m = Math.Max(2, (int)Math.Ceiling(c.Count * open));
                for (var k = 1; k < m; k++)
                {
                    double x0 = c[k - 1][0], y0 = c[k - 1][1], x1 = c[k][0], y1 = c[k][1];
                    p.line(x0, y0 + 1, x1, y1 + 1, C[0], fade);
                    p.line(x0, y0, x1, y1, hot > 0.5 ? G[3] : hot > 0.2 ? G[2] : C[1], fade);
                    if (k % 2 == 0) p.glow(x1, y1, 6, G[2], 0.3 * hot);
                }
            }
            var hold = smooth(0.3, CINCH, t) * (1 - smooth(BREAK, BREAK + 0.3, t)) * (0.8 + 0.2 * sin(t * 8));
            if (hold > 0)
            {
                p.glow(0, -12, 30, G[2], 0.3 * hold);
                p.glow(0, -1, 22, G[3], 0.16 * hold);
            }
            if (t < BREAK)
                foreach (var r in roots)
                    if (t > r.at) root(p, path(r, squeeze()), grow(r), C, true, 1);
            ps.draw(p, "back");
        }

        public override void draw(Painter p, double _, Opts o)
        {
            if (t < BREAK)
            {
                foreach (var r in roots)
                {
                    if (t <= r.at) continue;
                    var pts = path(r, squeeze());
                    var g = grow(r);
                    root(p, pts, g, C, false, 1);
                    // buds open into small leaves once it has hold of them
                    foreach (var b in r.buds)
                    {
                        var q = pts[(int)Math.Floor(b * NP)];
                        var lk = clamp((t - CINCH - 0.1 - b * 0.2) / 0.25);
                        if (b > g || lk <= 0 || q.z < 0) continue;
                        drawLeaf(p, q.x + 2, q.y - 2, 5 * lk, 1.6, -0.6 + sin(t * 5 + b * 9) * 0.2, 0.3, leafPal);
                    }
                }
                // the snap as they cinch
                var e = t - CINCH;
                if (e > 0 && e < 0.12)
                    foreach (var xy in SNAP_PTS) sparkle(p, xy[0], xy[1], 5 * (1 - e / 0.12), C[7], G[3], 0.4);
                // the white flash just before they go
                var w = BREAK - t;
                if (w > 0 && w < 0.05)
                    foreach (var r in roots)
                        foreach (var q in path(r, 1))
                            if (q.z >= 0) p.px(q.x, q.y, WHITE);
            }
            foreach (var c in chips) drawRock(p, c.x, c.y, c.s, c.a, c.pts, barkPal, Math.Min(1, c.life / 0.25));
            ps.draw(p, "front");
            lights.draw(p);
        }
    }
}
