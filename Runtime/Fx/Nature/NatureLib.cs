// Shared by the nature effects: faceted stones that tumble and break, the stone spike they break from, leaves,
// droplets, bubbles and gas. The gas (puffs that drift off their push, rise, swell and thin, a lit cap) is adapted
// from Sprite Fusion's open-source poison (https://www.spritefusion.com/pixel-art-vfx/poison), MIT License, Copyright (c) 2026 Hugo Duprez.
// Ported: stoneShape, drawRock, drawSpike, spikeLook, spikeCrack, floorCrack, drawLeaf, Drops, gasPuff, Gas.
// Not ported (unused): bubble.
// port-of: src/fx/nature/_lib.js@e773ce96af094c90ce01d0f476de1348d7645cb6
using System;
using System.Collections.Generic;
using static PixelFx.Px;

namespace PixelFx.Effects
{
    public static class NatureLib
    {
        public sealed class Notch
        {
            public double u, d;
            public int side;
        }

        public sealed class SpikeLook
        {
            public List<Notch> notches;
            public List<double> strata;
            public double slope;
            public int seed;
        }

        public sealed class SpikeOpts
        {
            public double a = 1, glint = -1, clip = 1, floor = double.PositiveInfinity, crack = 0, heat = 0;
            public bool white = false;
            public int half = 0;
            public List<List<double[]>> cracks;
            public int[] glowRamp;
        }

        public sealed class Drop
        {
            public double x, y, vx, vy, s = 1, delay;
        }

        /// <summary>
        /// Droplets of liquid: arc under gravity with a little drag, drawn as a bright bead with a short tail along
        /// their motion, and land on the floor (onLand(d, y) in update, then they're gone). add(x, y, vx, vy, s, delay).
        /// </summary>
        public sealed class Drops
        {
            public readonly List<Drop> list = new List<Drop>();
            public readonly Func<double, double> ground;

            public Drops(Func<double, double> ground = null)
            {
                this.ground = ground ?? (_ => 0);
            }

            public void add(double x, double y, double vx, double vy, double s = 1, double delay = 0)
            {
                list.Add(new Drop { x = x, y = y, vx = vx, vy = vy, s = s, delay = delay });
            }

            public void update(double dt, Action<Drop, double> onLand = null)
            {
                for (var i = list.Count - 1; i >= 0; i--)
                {
                    var d = list[i];
                    if (d.delay > 0)
                    {
                        d.delay -= dt;
                        continue;
                    }
                    double drag = 0.6 / d.s, py = d.y;
                    d.vy += GRAVITY * dt;
                    d.vx -= d.vx * drag * dt;
                    d.vy -= d.vy * drag * 0.5 * dt;
                    d.x += d.vx * dt;
                    d.y += d.vy * dt;
                    var g = ground(d.x);
                    if (d.vy > 0 && py <= g && d.y >= g)
                    {
                        onLand?.Invoke(d, g);
                        list.RemoveAt(i);
                    }
                }
            }

            /// <summary>C: the liquid's ramp, dark to bright (5+ steps).</summary>
            public void draw(Painter p, int[] C)
            {
                var n = C.Length;
                foreach (var d in list)
                {
                    if (d.delay > 0) continue;
                    var sp = hypot(d.vx, d.vy);
                    if (!truthy(sp)) sp = 1;
                    double ux = d.vx / sp, uy = d.vy / sp, len = Math.Min(5, 0.5 + sp * 0.012);
                    p.line(d.x - ux * len, d.y - uy * len, d.x - ux, d.y - uy, C[n - 4]);
                    p.px(d.x, d.y, C[n - 1]);
                    if (d.s > 1)
                    {
                        p.px(d.x - ux, d.y - uy, C[n - 2]);
                        p.px(d.x + 1, d.y, C[n - 3]);
                    }
                    p.glow(d.x, d.y, 3 + d.s * 1.5, C[n - 2], 0.3);
                }
            }
        }

        public sealed class Puff
        {
            public double x, y, vx, vy, r0, r1, t0, end, rise, seed;
        }

        /// <summary>
        /// Puffs of gas with their own clock: add(t, x, y, vx, vy, r0, r1, end, rise) launches one at time t that drifts
        /// off its push (fading drag), rises at `rise` px/s, sways, swells from r0 to r1 and thins out by `end`. Draw
        /// them with draw(p, t, belly, body, cap, hi, k): layered translucent puffs, a little light on the big ones.
        /// </summary>
        public sealed class Gas
        {
            public readonly List<Puff> list = new List<Puff>();
            public int n;

            public void add(double t, double x, double y, double vx, double vy, double r0, double r1, double end, double rise = 0)
            {
                list.Add(new Puff { x = x, y = y, vx = vx, vy = vy, r0 = r0, r1 = r1, t0 = t, end = end, rise = rise, seed = (n++ * 37.7) % 100 });
            }

            public void prune(double t)
            {
                for (var i = list.Count - 1; i >= 0; i--)
                    if (t > list[i].end) list.RemoveAt(i);
            }

            public (double x, double y, double r, double a, double u) at(Puff q, double t)
            {
                double age = t - q.t0, e = 1 - exp(-age * 2.2), sw = Math.Min(1, age);
                double x = q.x + (q.vx / 2.2) * e + sin(t * 1.7 + q.seed) * 2.5 * sw;
                double y = q.y + (q.vy / 2.2) * e - q.rise * age + sin(t * 1.3 + q.seed * 2) * 1.5 * sw;
                double u = clamp(age / Math.Max(0.01, q.end - q.t0));
                double r = q.r0 + (q.r1 - q.r0) * (1 - pow(1 - Math.Min(1, age / 1.2), 3));
                return (x, y, r, clamp(age / 0.15) * (1 - clamp((u - 0.4) / 0.6)), u);
            }

            public void draw(Painter p, double t, int belly, int body, int cap, int hi = 0, double k = 1, int glow = 0)
            {
                foreach (var q in list)
                {
                    var g = at(q, t);
                    if (g.a <= 0.02) continue;
                    gasPuff(p, g.x, g.y, g.r, g.a * k, belly, body, cap, g.u < 0.5 ? hi : 0);
                    if (glow != 0 && g.r > 4) p.glow(g.x, g.y, g.r * 1.6, glow, 0.07 * g.a * k);
                }
            }
        }

        /// <summary>Corners of an irregular stone, unit size, in angular order.</summary>
        public static List<double[]> stoneShape(Rng R) => stoneShape(R, R.Int(5, 7));

        public static List<double[]> stoneShape(Rng R, int n)
        {
            var pts = new List<double[]>(n);
            double a0 = R.range(0, TAU), squash = R.range(0.7, 1);
            for (var i = 0; i < n; i++)
            {
                double a = a0 + ((i + R.range(-0.28, 0.28)) * TAU) / n, r = R.range(0.72, 1.12);
                pts.Add(new[] { cos(a) * r, sin(a) * r * squash });
            }
            return pts;
        }

        private const double LX = -0.6, LY = -0.8;

        private static bool inPoly(List<double[]> V, double x, double y)
        {
            var inside = false;
            for (int i = 0, j = V.Count - 1; i < V.Count; j = i++)
            {
                double xi = V[i][0], yi = V[i][1], xj = V[j][0], yj = V[j][1];
                if ((yi > y) != (yj > y) && x < ((xj - xi) * (y - yi)) / (yj - yi) + xi) inside = !inside;
            }
            return inside;
        }

        private const int ROWS = 400;
        private sealed class RenderBuffers
        {
            public readonly byte[] MASK = new byte[64 * 64];
            public readonly sbyte[] FACE = new sbyte[64 * 64];
            public readonly double[] RL = new double[ROWS], RR = new double[ROWS], RU = new double[ROWS];
        }

        [ThreadStatic] private static RenderBuffers renderBuffers;

        /// <summary>
        /// A faceted stone at (x, y): corners pts (from stoneShape) scaled by s and turned by a. Each wedge between
        /// neighbouring corners is a facet, lit by how squarely it faces the top left; edges facing the light catch a
        /// bright rim, a dark rim goes round the rest. S: stone ramp, dark to bright (7+ steps). alpha dithers it out.
        /// </summary>
        public static void drawRock(Painter p, double x, double y, double s, double a, List<double[]> pts, int[] S, double alpha = 1, bool white = false)
        {
            var buffers = renderBuffers ??= new RenderBuffers();
            int n = S.Length, top = n - 2;
            double ca = cos(a), sa = sin(a);
            if (s < 1.4)
            {
                p.dot(x, y, S[top - 1], alpha);
                p.dot(x + 1, y, S[top - 3], alpha);
                return;
            }
            var vc = pts.Count;
            var V = new List<double[]>(vc);
            var ang = new double[vc];
            for (var i = 0; i < vc; i++)
            {
                double u = pts[i][0], v = pts[i][1];
                double vx = (u * ca - v * sa) * s, vy = (u * sa + v * ca) * s;
                V.Add(new[] { vx, vy });
                ang[i] = Math.Atan2(vy, vx);
            }
            // each facet's light: its edge's outward normal against the light
            var lit = new double[vc];
            for (var i = 0; i < vc; i++)
            {
                var next = V[(i + 1) % vc];
                double ax = V[i][0], ay = V[i][1], bx = next[0], by = next[1];
                double ex = bx - ax, ey = by - ay, l = hypot(ex, ey);
                if (!truthy(l)) l = 1;
                double nx = ey / l, ny = -ex / l;
                if (nx * (ax + bx) + ny * (ay + by) < 0)
                {
                    nx = -nx;
                    ny = -ny;
                }
                lit[i] = nx * LX + ny * LY;
            }
            int pad = (int)Math.Ceiling(s * 1.25);
            int X0 = (int)Math.Floor(x) - pad - 1, Y0 = (int)Math.Floor(y) - pad - 1, N = Math.Min(62, 2 * pad + 3);
            for (var j = 0; j < N; j++)
                for (var i = 0; i < N; i++)
                {
                    double dx = X0 + i + 0.5 - x, dy = Y0 + j + 0.5 - y;
                    var k = j * 64 + i;
                    buffers.MASK[k] = inPoly(V, dx, dy) ? (byte)1 : (byte)0;
                    if (buffers.MASK[k] == 0) continue;
                    var g = Math.Atan2(dy, dx);
                    var f = 0;
                    for (var q = 0; q < vc; q++)
                    {
                        double a0 = ang[q], a1 = ang[(q + 1) % vc];
                        double d = (g - a0) % TAU, span = (a1 - a0) % TAU;
                        if (d < 0) d += TAU;
                        if (span < 0) span += TAU;
                        if (d <= span)
                        {
                            f = q;
                            break;
                        }
                    }
                    buffers.FACE[k] = (sbyte)f;
                }
            bool at(int i, int j) => i >= 0 && j >= 0 && i < N && j < N && buffers.MASK[j * 64 + i] == 1;
            for (var j = -1; j <= N; j++)
                for (var i = -1; i <= N; i++)
                {
                    int X = X0 + i, Y = Y0 + j;
                    if (!at(i, j))
                    {
                        if (at(i - 1, j) || at(i + 1, j) || at(i, j - 1) || at(i, j + 1)) p.dot(X, Y, S[0], alpha);
                        continue;
                    }
                    if (white)
                    {
                        p.dot(X, Y, WHITE, alpha);
                        continue;
                    }
                    double L = lit[buffers.FACE[j * 64 + i]];
                    bool edge = !at(i - 1, j) || !at(i + 1, j) || !at(i, j - 1) || !at(i, j + 1);
                    var c = L > 0.55 ? S[top] : L > 0.15 ? S[top - 1] : L > -0.3 ? S[top - 2] : S[top - 3];
                    if (edge) c = L > 0.3 ? S[top + 1] : L < -0.2 ? S[Math.Max(1, top - 4)] : c;
                    p.dot(X, Y, c, alpha);
                }
        }

        /// <summary>
        /// A faceted stone spike standing on (x, base): h tall, w wide at the base, its tip `lean` px over. A ridge
        /// splits a lit left face from a shaded right face; strata step across both; notches chip the edges; a dark
        /// rim goes round it.
        /// </summary>
        public static void drawSpike(Painter p, double x, double baseY, double h, double w, double lean, SpikeLook sp, int[] S, SpikeOpts opts = null)
        {
            var buffers = renderBuffers ??= new RenderBuffers();
            if (h < 1.5) return;
            opts ??= new SpikeOpts();
            double a = opts.a, glint = opts.glint, clip = opts.clip, floorY = opts.floor;
            bool white = opts.white;
            double hw(double u, int side)
            {
                var v = (w / 2) * pow(Math.Max(0, 1 - u), 0.85) + 0.3;
                foreach (var n in sp.notches)
                    if (n.side == side && u > n.u && u < n.u + 0.07) v -= n.d * (1 - u * 0.5);
                return Math.Max(0, v);
            }
            int half = opts.half, Y0 = (int)Math.Floor(baseY - h) - 2, NR = Math.Min(ROWS, (int)Math.Ceiling(baseY) - Y0 + 2);
            // each row's edges, once
            for (var k = 0; k < NR; k++)
            {
                var u = (baseY - (Y0 + k + 0.5)) / h;
                buffers.RU[k] = u;
                if (u < 0 || u > 1 || Y0 + k + 0.5 > floorY)
                {
                    buffers.RL[k] = double.PositiveInfinity;
                    buffers.RR[k] = double.NegativeInfinity;
                }
                else
                {
                    buffers.RL[k] = (x + lean * u - hw(u, -1));
                    buffers.RR[k] = (x + lean * u + hw(u, 1));
                }
            }
            bool inside(int px, int py)
            {
                int k = py - Y0;
                double fx = px + 0.5;
                if (k < 0 || k >= NR) return false;
                double rl = buffers.RL[k], rr = buffers.RR[k];
                if (fx < rl || fx > rr) return false;
                double ru = buffers.RU[k];
                if (clip < 1 && ru > clip + (rand(px, 77) - 0.5) * 0.07) return false;
                if (half == 0) return true;
                var q = ((fx - rl) / Math.Max(0.5, rr - rl)) * 2 - 1;
                return half < 0 ? q < -0.18 : q >= -0.18;
            }
            int X0 = (int)Math.Floor(x - w / 2 - Math.Abs(lean) - 2), X1 = (int)Math.Ceiling(x + w / 2 + Math.Abs(lean) + 2);
            for (var py = (int)Math.Floor(baseY - h) - 1; py < Math.Ceiling(baseY); py++)
                for (var px = X0; px <= X1; px++)
                {
                    if (!inside(px, py))
                    {
                        if (py + 0.5 <= floorY && (inside(px - 1, py) || inside(px + 1, py) || inside(px, py + 1) || (inside(px, py - 1) && py < baseY - 1)))
                            p.dot(px, py, S[0], a);
                        continue;
                    }
                    if (white)
                    {
                        p.dot(px, py, WHITE, a);
                        continue;
                    }
                    int k0 = py - Y0;
                    double u = buffers.RU[k0], c = x + lean * u, l = buffers.RL[k0], r = buffers.RR[k0], fx = px + 0.5;
                    // which stratum this row sits in: facets jog sideways at each bedding plane, like stacked rock
                    var band = 0;
                    var st = false;
                    foreach (var s in sp.strata)
                    {
                        var d = u * h - s * h - sp.slope * (fx - c);
                        if (d > 0) band++;
                        if (Math.Abs(d) < 0.5) st = true;
                    }
                    double jog = (rand(band, sp.seed) - 0.5) * 0.3, q = ((fx - l) / Math.Max(0.5, r - l)) * 2 - 1, qr = -0.18 + jog;
                    int i;
                    if (u > 0.93) i = q < qr + 0.3 ? 7 : 5;
                    else if (Math.Abs(q - qr) < Math.Max(0.09, 0.55 / Math.Max(1, r - l))) i = 7;
                    else if (q < qr) i = fx - l < 1 ? 7 : q < -0.5 + jog ? 6 : 5;
                    else i = r - fx < 1 ? 3 : q < 0.38 + jog ? 4 : 2;
                    if (st && i < 7) i -= 1;
                    var fleck = rand(px * 7 + 3, py * 13 + 5);
                    if (fleck < 0.035) i = q < qr ? 7 : i - 1;
                    else if (fleck > 0.965) i -= 1;
                    if (glint >= 0 && q < qr + 0.1)
                    {
                        var g = Math.Abs(u - glint);
                        if (g < 0.035) i = 8;
                        else if (g < 0.07) i = Math.Max(i, 7);
                    }
                    p.dot(px, py, i >= 8 ? WHITE : S[(int)clamp(i, 0, S.Length - 1)], a);
                }
            // cracks spreading over it, a lit lip on one side of each
            if (opts.cracks != null && opts.crack > 0)
                foreach (var path in opts.cracks)
                {
                    var m = Math.Max(1, (int)Math.Floor(path.Count * opts.crack));
                    for (var k = 1; k < m; k++)
                    {
                        double u0 = path[k - 1][0], v0 = path[k - 1][1], u1 = path[k][0], v1 = path[k][1];
                        double ax = x + lean * u0 + v0 * hw(u0, v0 < 0 ? -1 : 1), ay = baseY - u0 * h;
                        double bx = x + lean * u1 + v1 * hw(u1, v1 < 0 ? -1 : 1), by = baseY - u1 * h;
                        if (u1 > clip) break;
                        if (!inside((int)Math.Floor(ax), (int)Math.Floor(ay)) || !inside((int)Math.Floor(bx), (int)Math.Floor(by))) continue;
                        double hot = opts.heat;
                        var Gl = opts.glowRamp;
                        if (hot > 0.05 && Gl != null)
                        {
                            // a seam of light inside the crack, a dark lip below it
                            p.line(ax + 1, ay, bx + 1, by, S[0], a);
                            p.line(ax, ay, bx, by, hot > 0.7 ? Gl[4] : hot > 0.4 ? Gl[3] : hot > 0.2 ? Gl[2] : Gl[1], a);
                            if (k % 2 == 0) p.glow(bx, by, 7, Gl[2], 0.35 * hot);
                        }
                        else
                        {
                            p.line(ax, ay, bx, by, S[0], a);
                            p.dot(bx + 1, by - 1, S[6], a * 0.7);
                        }
                    }
                }
        }

        /// <summary>The random look of one spike: notches on its edges, strata across it.</summary>
        public static SpikeLook spikeLook(Rng R)
        {
            var notches = new List<Notch>();
            var strata = new List<double>();
            for (int i = 0, n = R.Int(3, 5); i < n; i++) notches.Add(new Notch { u = R.range(0.1, 0.8), side = R.sign(), d = R.range(0.8, 1.8) });
            for (int i = 0, n = R.Int(2, 4); i < n; i++) strata.Add(R.range(0.12, 0.8));
            return new SpikeLook { notches = notches, strata = strata, slope = R.range(-0.25, 0.25), seed = R.Int(1, 9999) };
        }

        /// <summary>A crack that branches up a spike: points [u (height 0..1), v (-1 left edge..1 right edge)].</summary>
        public static List<double[]> spikeCrack(Rng R, double u0, double v0, double dir)
        {
            var pts = new List<double[]> { new[] { u0, v0 } };
            double u = u0, v = v0;
            for (var i = 0; i < 9; i++)
            {
                u += R.range(0.03, 0.08);
                v += dir * R.range(0.05, 0.28) + R.range(-0.12, 0.12);
                if (u > 0.95 || Math.Abs(v) > 1) break;
                pts.Add(new[] { u, v });
            }
            return pts;
        }

        /// <summary>A jagged floor crack from x = 0 out to side * len: points [x, y], y 0..3 into the floor.</summary>
        public static List<double[]> floorCrack(Rng R, int side, double len)
        {
            var pts = new List<double[]> { new double[] { 0, 0 } };
            for (double x = 0; Math.Abs(x) < len;)
            {
                x += side * R.range(2, 5);
                pts.Add(new double[] { x, R.Int(0, 2) });
            }
            return pts;
        }

        /// <summary>
        /// A leaf len px long and wid px across at its widest, centered on (x, y), turned by ang and flipping about its
        /// midrib by fl (radians: edge on at pi/2, its paler underside showing past it). A pointed blade, lit along its
        /// upper half and shaded along the lower, a darker midrib, a stem, a dark rim. pal: [dark, shade, body, light]
        /// (dark to bright). alpha dithers it out.
        /// </summary>
        public static void drawLeaf(Painter p, double x, double y, double len, double wid, double ang, double fl, int[] pal, double alpha = 1)
        {
            double ca = cos(ang), sa = sin(ang), sq = cos(fl), w = Math.Max(0.55, Math.Abs(sq) * wid);
            var under = sq < 0;
            int R = (int)Math.Ceiling(len / 2 + 2), X = roundi(x), Y = roundi(y);
            int inside(int i, int j)
            {
                double u = (i + 0.5) * ca + (j + 0.5) * sa + len / 2, v = -(i + 0.5) * sa + (j + 0.5) * ca;
                if (u < 0 || u > len) return 0;
                var half = w * pow(sin((Math.PI * u) / len), 0.75);
                return Math.Abs(v) <= half ? (v < 0 ? 1 : 2) : 0;
            }
            for (var j = -R; j <= R; j++)
                for (var i = -R; i <= R; i++)
                {
                    var s = inside(i, j);
                    if (s == 0)
                    {
                        if (inside(i - 1, j) != 0 || inside(i + 1, j) != 0 || inside(i, j - 1) != 0 || inside(i, j + 1) != 0)
                            p.dot(X + i, Y + j, pal[0], alpha);
                        continue;
                    }
                    double u = (i + 0.5) * ca + (j + 0.5) * sa + len / 2, v = -(i + 0.5) * sa + (j + 0.5) * ca;
                    var rib = Math.Abs(v) < 0.5 && u > len * 0.12 && u < len * 0.88 && w > 1.2;
                    p.dot(X + i, Y + j, rib ? pal[1] : (s == 1) != under ? pal[3] : pal[2], alpha);
                }
            // the stem trails off the base
            p.dot(X - ca * (len / 2 + 1), Y - sa * (len / 2 + 1), pal[1], alpha);
        }

        /// <summary>A puff of gas: a darker belly hanging low, a body, a denser core, a lit cap up and to the left (hi: a rim).</summary>
        public static void gasPuff(Painter p, double x, double y, double r, double a, int belly, int body, int cap, int hi = 0)
        {
            if (a < 0.02 || r < 0.6) return;
            p.disc(x + r * 0.06, y + r * 0.28, r * 0.9, belly, a * 0.55);
            p.disc(x, y, r, body, a * 0.45);
            p.disc(x + r * 0.03, y - r * 0.02, r * 0.76, body, a * 0.5);
            p.disc(x - r * 0.2, y - r * 0.34, r * 0.52, cap, a * 0.45);
            if (hi != 0) p.disc(x - r * 0.3, y - r * 0.55, r * 0.26, hi, a * 0.32);
        }
    }
}
