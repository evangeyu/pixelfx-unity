// The smear that trails the lash (white at its leading edge, cooling down the ramp as it thins), the glint and
// crack burst at the tip, are adapted from Sprite Fusion's open-source slash (https://www.spritefusion.com/pixel-art-vfx/slash),
// MIT License, Copyright (c) 2026 Hugo Duprez.
// port-of: src/fx/nature/vine-whip.js@b82ba7f3b1591cd3b32b3f18cab8eb41b9a4ac07
using System;
using System.Collections.Generic;
using static PixelFx.Px;
using static PixelFx.Effects.NatureLib;

namespace PixelFx.Effects
{
    public sealed class VineWhip : Effect
    {
        public const string ID = "nature/vine-whip";

        private static readonly Meta META = new Meta
        {
            name = "Vine whip",
            desc = "A thorny vine bursts from the floor, rears back coiled, then lashes out right in a whip crack that sprays sap and tears off leaves, before sliding back into the ground.",
            tags = new[] { "nature", "vine", "plant", "whip", "melee", "directional", "one-shot" },
            size = new double[] { 216, 128 },
            origin = new double[] { 60, 114 },
            duration = 1.4,
            loop = false,
            fps = 30,
            bg = "ground",
            options = new Opts
            {
                ["palette"] = new[] { "#0c1a10", "#173a1a", "#24582a", "#357a34", "#52a03e", "#86c84e", "#c4ec7a", "#f4ffd0" },
                ["thorn"] = new[] { "#2a1410", "#5e2a1a", "#a04c2e", "#e89a6a" },
                ["soil"] = new[] { "#120c0c", "#251917", "#3b2a24", "#553d31", "#715440", "#8f6e52", "#b8966e", "#e6d0a8" },
                ["seed"] = 3.0,
            },
        };

        public override Meta meta => META;

        private const int N = 24;
        private const double LS = 3.3, LASH = 0.36, LAG = 0.0052, TAU_S = 0.055, OMEGA = TAU / 0.21;
        private static readonly double CRACK = LASH + LAG * N + (Math.PI - atan(OMEGA * TAU_S)) / OMEGA;
        private static readonly int[] LEAF_KS = { 7, 13, 18 };

        // a damped spring's step: 0 before u = 0, swings past 1, settles
        private static double spring(double u) => u <= 0 ? 0 : 1 - exp(-u / TAU_S) * (cos(OMEGA * u) + sin(OMEGA * u) / (OMEGA * TAU_S));

        // the vine's points at time t: each segment's angle blends from standing, to reared back with the tip coiled
        // over, to lashed out right; the lash runs up the vine as a wave, so the tip whips through last
        private static void poseInto(double t, double[][] pts)
        {
            double grow = ease.outCubic(clamp(t / 0.14)) * (1 - ease.inCubic(clamp((t - 1.0) / 0.3))), rear = smooth(0.1, LASH, t), relax = smooth(0.82, 1.0, t);
            pts[0][0] = 0;
            pts[0][1] = (1 - grow) * (N * LS + 6);
            for (var i = 0; i < N; i++)
            {
                double s = (double)i / N, stand = -Math.PI / 2 + 0.25 * sin(s * 3 + t * 7) * s;
                double back = -Math.PI / 2 - 0.3 - 1.65 * pow(s, 1.3), out_ = -1.0 + 0.9 * pow(s, 0.6);
                var a = lerp(stand, back, rear);
                a = lerp(a, out_, spring(t - LASH - LAG * i));
                a = lerp(a, stand, relax);
                double x = pts[i][0], y = pts[i][1];
                pts[i + 1][0] = x + cos(a) * LS;
                pts[i + 1][1] = y + sin(a) * LS;
            }
        }

        // a translucent polygon: the soft body of the smear under its streaks
        private static void haze(Painter p, double[][] pts, int c, double a)
        {
            double x0 = double.PositiveInfinity, y0 = double.PositiveInfinity, x1 = double.NegativeInfinity, y1 = double.NegativeInfinity;
            foreach (var pt in pts)
            {
                x0 = Math.Min(x0, pt[0]);
                x1 = Math.Max(x1, pt[0]);
                y0 = Math.Min(y0, pt[1]);
                y1 = Math.Max(y1, pt[1]);
            }
            for (var y = (int)Math.Floor(y0); y <= Math.Ceiling(y1); y++)
                for (var x = (int)Math.Floor(x0); x <= Math.Ceiling(x1); x++)
                {
                    var inside = false;
                    for (int i = 0, j = pts.Length - 1; i < pts.Length; j = i++)
                    {
                        double xi = pts[i][0], yi = pts[i][1], xj = pts[j][0], yj = pts[j][1];
                        if ((yi > y + 0.5) != (yj > y + 0.5) && x + 0.5 < ((xj - xi) * (y + 0.5 - yi)) / (yj - yi) + xi) inside = !inside;
                    }
                    if (inside) p.blend(x, y, c, a);
                }
        }

        private static double width(double s) => 1.2 + 4.8 * pow(1 - s, 0.7);

        // the vine itself: a thick stroke lit on its upper side with a bright edge, dark beneath, bark notches
        private static void vine(Painter p, double[][] pts, int[] C)
        {
            for (var i = 0; i < N; i++)
            {
                double ax = pts[i][0], ay = pts[i][1], bx = pts[i + 1][0], by = pts[i + 1][1];
                double dx = bx - ax, dy = by - ay, L = hypot(dx, dy);
                if (!truthy(L)) L = 1;
                double nx = -dy / L, ny = dx / L, w0 = width((double)i / N) / 2, w1 = width((i + 1.0) / N) / 2;
                var up = nx * -0.6 + ny * -0.8 > 0 ? 1 : -1;
                int X0 = (int)Math.Floor(Math.Min(ax, bx) - 4), X1 = (int)Math.Ceiling(Math.Max(ax, bx) + 4);
                int Y0 = (int)Math.Floor(Math.Min(ay, by) - 4), Y1 = (int)Math.Ceiling(Math.Max(ay, by) + 4);
                for (var y = Y0; y <= Y1; y++)
                    for (var x = X0; x <= X1; x++)
                    {
                        if (y > 0) continue;
                        double px = x + 0.5 - ax, py = y + 0.5 - ay, u = (px * dx + py * dy) / (L * L);
                        if (u < -0.15 || u > 1.15) continue;
                        double d = px * nx + py * ny, w = lerp(w0, w1, clamp(u)) + 0.35;
                        if (Math.Abs(d) > w) continue;
                        double side = sign(d) * up, q = Math.Abs(d) / w, arc = (i + u) * LS;
                        var c = q > 0.8 ? (side > 0 ? C[5] : C[1]) : side > 0 ? (q > 0.35 ? C[4] : C[3]) : q > 0.4 ? C[2] : C[3];
                        if (w > 1.6 && Math.Abs(((arc + d * 0.8) % 5) - 2.5) < 0.45 && q < 0.8) c = C[2];
                        p.px(x, y, c);
                    }
            }
        }

        // thorns along it, alternating sides, hooked back toward the root; leaves on short stalks
        private static void thorns(Painter p, double[][] pts, int[] T, int[] leafPal, double t)
        {
            for (var i = 2; i < N - 1; i += 2)
            {
                double ax = pts[i][0], ay = pts[i][1], bx = pts[i + 1][0], by = pts[i + 1][1];
                double dx = bx - ax, dy = by - ay, L = hypot(dx, dy);
                if (!truthy(L)) L = 1;
                var side = (i / 2) % 2 != 0 ? 1 : -1;
                double nx = (-dy / L) * side, ny = (dx / L) * side, w = width((double)i / N) / 2, len = 1.8 + 2.4 * (1 - (double)i / N), tx0 = dx / L, ty0 = dy / L;
                double x0 = ax + nx * (w - 0.5), y0 = ay + ny * (w - 0.5), tx = x0 + nx * len - tx0 * len * 0.7, ty = y0 + ny * len - ty0 * len * 0.7;
                if (y0 > 0) continue;
                // a hooked thorn: a broad foot on the stem, a sharp lit point raking back toward the root
                p.tri(x0 - tx0 * 1.6, y0 - ty0 * 1.6, x0 + tx0 * 1.4, y0 + ty0 * 1.4, tx, ty, T[1]);
                p.line(x0 + tx0 * 0.8, y0 + ty0 * 0.8, tx, ty, T[2]);
                p.px(tx, ty, T[3]);
            }
            foreach (var k in LEAF_KS)
            {
                double ax = pts[k][0], ay = pts[k][1], bx = pts[k + 1][0], by = pts[k + 1][1], a = Math.Atan2(by - ay, bx - ax);
                var side = k % 2 != 0 ? 1 : -1;
                if (ay > -2) continue;
                double la = a + side * 1.1 + sin(t * 9 + k) * 0.2, lx = ax + cos(la) * 4, ly = ay + sin(la) * 4;
                drawLeaf(p, lx, ly, 7, 2.2, la, 0.3 + sin(t * 5 + k) * 0.4, leafPal);
            }
        }

        private sealed class Chip
        {
            public double x, y, vx, vy, a, va, s, life;
            public List<double[]> pts;
        }

        private sealed class Torn
        {
            public double x, y, vx, vy, a, va, fl, vf, life, max;
        }

        private sealed class Spot
        {
            public double x, t0, w;
        }

        private int[] C, T, S, leafPal;
        private Rng R;
        private Particles ps;
        private NatureLib.Drops drops;
        private Lights lights;
        private List<Chip> chips;
        private List<Torn> torn;
        private List<Spot> spots;
        private double t;
        private bool burst, cracked, sunk;
        private readonly double[][][] hist = new double[12][][];
        private readonly double[][] poseA = new double[N + 1][], poseB = new double[N + 1][], quad = new double[4][];

        public override void create(Opts o)
        {
            C = fit(o.colors("palette"), 8);
            T = fit(o.colors("thorn"), 4);
            S = fit(o.colors("soil"), 8);
            R = new Rng(o.num("seed"));
            ps = new Particles(new ParticlesOpts { rng = R, ground = _ => 0, sparks = new[] { C[7], C[6], C[5], C[4] } });
            drops = new NatureLib.Drops(_ => 0);
            lights = new Lights();
            chips = new List<Chip>();
            torn = new List<Torn>();
            spots = new List<Spot>();
            leafPal = new[] { C[1], C[3], C[5], C[6] };
            for (var k = 0; k < 12; k++)
            {
                hist[k] = new double[N + 1][];
                for (var i = 0; i <= N; i++) hist[k][i] = new double[2];
            }
            for (var i = 0; i <= N; i++)
            {
                poseA[i] = new double[2];
                poseB[i] = new double[2];
            }
            t = 0;
            burst = false;
            cracked = false;
            sunk = false;
        }

        private void dirt(int n, double sp)
        {
            for (var i = 0; i < n; i++)
            {
                double a = -Math.PI / 2 + R.range(-1.2, 1.2), v = R.range(60, 200) * sp;
                chips.Add(new Chip { x = R.range(-3, 3), y = -1, vx = cos(a) * v, vy = sin(a) * v, a = R.range(0, TAU), va = R.range(-15, 15), s = R.range(1.4, 2.6), pts = stoneShape(R), life = Math.Min(R.range(0.6, 0.9), META.duration - 0.05 - t) });
            }
            for (var i = 0; i < n * 3; i++)
            {
                double a = -Math.PI / 2 + R.range(-1, 1), v = R.range(50, 200) * sp;
                ps.spawn(P.GRIT, R.range(-3, 3), -1, cos(a) * v, sin(a) * v, Math.Min(R.range(0.5, 0.9), META.duration - 0.05 - t), R.pick(new[] { S[5], S[4], S[3] }), R.chance(0.3) ? 2 : 1);
            }
            for (var i = 0; i < n; i++) ps.spawn(P.DUST, R.range(-4, 4), -R.range(0, 3), R.sign() * R.range(15, 60), -R.range(4, 20), Math.Min(R.range(0.4, 0.8), META.duration - 0.05 - t), S[5], R.range(2, 4));
        }

        public override void update(double dt, Opts o)
        {
            t += dt;
            if (!burst)
            {
                burst = true;
                dirt(6, 1);
            }
            if (!cracked && t >= CRACK)
            {
                cracked = true;
                poseInto(t, poseA);
                poseInto(t - 0.01, poseB);
                double x = poseA[N][0], y = poseA[N][1], vx = (x - poseB[N][0]) / 0.01, vy = (y - poseB[N][1]) / 0.01, sp = hypot(vx, vy);
                if (!truthy(sp)) sp = 1;
                lights.add(x, y, 22, WHITE, 0.5, 0.08);
                lights.add(x, y, 50, C[5], 0.35, 0.4);
                for (var i = 0; i < 18; i++)
                {
                    double ang = Math.Atan2(vy, vx) + R.range(-0.7, 0.7), v = R.range(80, 260);
                    drops.add(x, y, cos(ang) * v, sin(ang) * v - R.range(0, 60), R.chance(0.3) ? 2 : 1);
                }
                for (var i = 0; i < 4; i++)
                    torn.Add(new Torn { x = x, y = y, vx = (vx / sp) * R.range(40, 120) + R.range(-30, 30), vy = R.range(-90, -20), a = R.range(0, TAU), va = R.range(-12, 12), fl = R.range(0, TAU), vf = R.range(8, 16), life = R.range(0.65, 0.8), max = 0 });
                foreach (var l in torn) l.max = l.life;
                for (var i = 0; i < 8; i++) ps.spawn(P.STAR, x + R.range(-6, 6), y + R.range(-6, 6), R.range(-20, 20), R.range(-20, 20), R.range(0.15, 0.35), C[7], R.range(0.6, 1.6));
            }
            if (!sunk && t >= 1.08)
            {
                sunk = true;
                dirt(3, 0.5);
            }
            drops.update(dt, (d, _) => spots.Add(new Spot { x = d.x, t0 = t, w = d.s * 0.7 + R.range(0.2, 1) }));
            for (var i = chips.Count - 1; i >= 0; i--)
            {
                var c = chips[i];
                if ((c.life -= dt) <= 0) chips.RemoveAt(i);
                c.vy += 950 * dt;
                c.x += c.vx * dt;
                c.y += c.vy * dt;
                c.a += c.va * dt;
                if (c.y > 0)
                {
                    c.y = 0;
                    c.vy *= -0.3;
                    c.vx *= 0.6;
                }
            }
            for (var i = torn.Count - 1; i >= 0; i--)
            {
                var l = torn[i];
                if ((l.life -= dt) <= 0) torn.RemoveAt(i);
                l.vy += 160 * dt;
                l.vx -= l.vx * 2.5 * dt;
                l.vy -= l.vy * 2 * dt;
                l.x += l.vx * dt + sin(l.fl) * 20 * dt;
                l.y += l.vy * dt;
                l.a += l.va * dt;
                l.fl += l.vf * dt;
            }
            ps.update(dt);
            lights.update(dt);
        }

        public override void drawBack(Painter p, double _, Opts o)
        {
            // a hole torn in the floor where it comes up, sap spots where it sprays
            var k = 1 - smooth(1.15, 1.35, t);
            for (var x = -5; x <= 5; x++) p.dot(x, 0, Math.Abs(x) < 3 ? S[0] : S[1], k * (1 - Math.Abs(x) / 7.0));
            foreach (var s in spots)
            {
                var a = (1 - smooth(0.25, 0.6, t - s.t0)) * (1 - smooth(1.2, 1.35, t));
                for (var x = (int)Math.Floor(s.x - s.w); x <= Math.Ceiling(s.x + s.w); x++) p.dot(x, 0, t - s.t0 < 0.1 ? C[6] : C[4], a);
            }
            ps.draw(p, "back");
        }

        public override void draw(Painter p, double _, Opts o)
        {
            poseInto(t, poseA);
            // the smear: a fan of streaks, each the path one point of the outer vine just swept, the tip's white,
            // the ones further in cooling down the ramp, all fading back along their length
            if (t > LASH + 0.04 && t < CRACK + 0.1)
            {
                var age = clamp((t - CRACK + 0.02) / 0.12);
                for (var k = 0; k < 12; k++) poseInto(t - k * 0.0045, hist[k]);
                for (var k = 0; k < 6; k++)
                {
                    quad[0] = hist[k][N];
                    quad[1] = hist[k + 1][N];
                    quad[2] = hist[k + 1][N - 12];
                    quad[3] = hist[k][N - 12];
                    haze(p, quad, k < 2 ? C[6] : C[5], 0.4 * (1 - k / 6.0) * (1 - age));
                }
                for (var i = N - 12; i <= N; i += 2)
                {
                    double q = (N - i) / 12.0;
                    int col = q < 0.1 ? WHITE : q < 0.3 ? C[7] : q < 0.55 ? C[6] : q < 0.8 ? C[5] : C[4];
                    var len = roundi(11 * (1 - q * 0.6));
                    for (var k = 0; k < len; k++)
                        p.line(hist[k][i][0], hist[k][i][1], hist[k + 1][i][0], hist[k + 1][i][1], k < 2 && q < 0.1 ? WHITE : col, (1 - age) * (k < len * 0.5 ? 1 : 2 * (1 - (double)k / len)));
                }
                p.glowLine(hist[0][N][0], hist[0][N][1], hist[6][N][0], hist[6][N][1], 14, C[5], 0.35 * (1 - age));
            }
            vine(p, poseA, C);
            thorns(p, poseA, T, leafPal, t);
            var lk = smooth(LASH, CRACK, t) * (1 - smooth(CRACK, CRACK + 0.35, t));
            if (lk > 0)
                for (var i = 6; i <= N; i += 6) p.glow(poseA[i][0], poseA[i][1], 12, C[5], 0.18 * lk);
            // the crack: a white burst of air lines and a glint at the tip
            var e = t - CRACK;
            if (e >= 0 && e < 0.12)
            {
                double x = poseA[N][0], y = poseA[N][1], k = 1 - e / 0.12;
                for (var j = 0; j < 7; j++)
                {
                    double a = (j / 7.0) * TAU + 0.3, r0 = 4 + 10 * (1 - k), r1 = r0 + 5 * k;
                    p.line(x + cos(a) * r0, y + sin(a) * r0, x + cos(a) * r1, y + sin(a) * r1, k > 0.5 ? WHITE : C[6]);
                }
                p.ring(x, y, 3 + 8 * (1 - k), 1, C[7], k);
                sparkle(p, x, y, 7 * k, C[7], C[5], 0.4);
            }
            foreach (var c in chips) drawRock(p, c.x, c.y, c.s, c.a, c.pts, S, Math.Min(1, c.life / 0.25));
            foreach (var l in torn) drawLeaf(p, l.x, l.y, 6, 2, l.a, l.fl, leafPal, Math.Min(1, l.life / 0.3));
            drops.draw(p, C);
            ps.draw(p, "front");
            lights.draw(p);
        }
    }
}
