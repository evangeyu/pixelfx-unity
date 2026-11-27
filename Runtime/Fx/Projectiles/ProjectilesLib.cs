// Shared by the projectile effects: a steady emitter for loops, motion in a projectile's own frame, soft smoke
// puffs, speed-stretched sparks, muzzle-flash lobes, brass casings that bounce, and outlined pixel shapes.
// The smoke puff, spark streak, flash lobe and casing recipes are adapted from Sprite Fusion's open-source
// muzzle-flash and explosion (https://www.spritefusion.com/pixel-art-vfx/muzzle-flash),
// MIT License, Copyright (c) 2026 Hugo Duprez.
// All of it is ported.
// port-of: src/fx/projectiles/_lib.js@eaef81554766de64940d45946d5c07fe59d20ab7
using System;
using System.Collections.Generic;
using static PixelFx.Px;

namespace PixelFx.Effects
{
    /// <summary>One puff for cloud(): position, radius, alpha, brightness b (0..1), fire light w (0..1).</summary>
    public sealed class CloudPuff
    {
        public double x, y, r, a, b, w;
    }

    /// <summary>One lobe of a muzzle flash (flashShape): offset along the shot, angle, length, width, how much is core.</summary>
    public sealed class Lobe
    {
        public double off, a, len, wid, core;
    }

    /// <summary>Where a casing is (casing()): position, angle, whether it has come to rest, seconds since its last bounce (-1: none).</summary>
    public sealed class CasingAt
    {
        public double x, y, a, hit;
        public bool rest;
    }

    /// <summary>A pixel shape (pixelShape()): its rows, ready for p.sprite at (x0, y0).</summary>
    public sealed class PixelShape
    {
        public string[] rows;
        public double x0, y0;
    }

    /// <summary>
    /// Simulated smoke for one-shots, drawn with cloud(): add(new Smoke.Puff { x, y, vx, vy, r0, r1, life, a, b, warm, drag,
    /// rise, grow, curl, delay }). Puffs push out, slow (drag, 1/s), lift (rise, px/s²), sway, swell from r0 to r1, thin away
    /// and darken as they age; warm (fire light) fades fast; curl (rad/s) keeps turning a puff's heading, so a chain of them
    /// hooks round into a curl. puffs() gives the live list for cloud().
    /// </summary>
    public sealed class Smoke
    {
        public sealed class Puff
        {
            public double x, y, vx = 0, vy = 0, r0, r1, life, drag = 2.5, rise = 12, grow = 2, curl = 0, a = 0.6, b = 0.85, warm = 0, delay = 0, age = 0, seed;

            internal Puff copy() => (Puff)MemberwiseClone();
        }

        private readonly Rng R;
        public readonly List<Puff> list = new List<Puff>();
        public double t;

        public Smoke(Rng rng)
        {
            R = rng;
            t = 0;
        }

        /// <summary>Adds a copy of q, with its sway seed drawn from the rng (as the JS does for every puff).</summary>
        public void add(Puff q)
        {
            var seed = R.next() * 100;
            var o = q.copy();
            o.seed = seed;
            list.Add(o);
        }

        public int count => list.Count;

        public void update(double dt)
        {
            t += dt;
            for (var i = list.Count - 1; i >= 0; i--)
            {
                var q = list[i];
                if (q.delay > 0)
                {
                    q.delay -= dt;
                    continue;
                }
                if ((q.age += dt) >= q.life)
                {
                    list.RemoveAt(i);
                    continue;
                }
                if (q.curl != 0)
                {
                    double c = cos(q.curl * dt), s = sin(q.curl * dt), vx = q.vx;
                    q.vx = vx * c - q.vy * s;
                    q.vy = vx * s + q.vy * c;
                }
                q.vy -= q.rise * dt;
                q.vx += sin(t * 1.3 + q.seed) * 8 * dt;
                q.vx -= q.vx * q.drag * dt;
                q.vy -= q.vy * q.drag * dt;
                q.x += q.vx * dt;
                q.y += q.vy * dt;
            }
        }

        public List<CloudPuff> puffs()
        {
            var o = new List<CloudPuff>();
            foreach (var q in list)
            {
                if (q.delay > 0) continue;
                var k = q.age / q.life;
                o.Add(new CloudPuff { x = q.x, y = q.y, r = q.r0 + (q.r1 - q.r0) * (1 - exp(-q.grow * q.age)), a = q.a * Math.Min(1, q.age * 30) * pow(1 - k, 1.3), b = q.b * (1 - k * 0.5), w = q.warm * exp(-q.age * 5) });
            }
            return o;
        }
    }

    public static class ProjectilesLib
    {
        /// <summary>
        /// Like cycle(), but particle i is born exactly at i * period / n: an emitter with a steady beat, so a trail has no
        /// clumps or gaps. fn(age, life, r, i), r the same rng every period.
        /// </summary>
        public static void beat(double t, double period, int n, double seed, Func<Rng, double> life, Action<double, double, Rng, int> fn)
        {
            for (var i = 0; i < n; i++)
            {
                var L = life(rng(seed, i, 911));
                for (var age = wrap(t - (i * period) / n + 1e-7, period); age < L; age += period) fn(age, L, rng(seed, i), i);
            }
        }

        public static void beat(double t, double period, int n, double seed, double life, Action<double, double, Rng, int> fn)
        {
            for (var i = 0; i < n; i++)
                for (var age = wrap(t - (i * period) / n + 1e-7, period); age < life; age += period) fn(age, life, rng(seed, i), i);
        }

        /// <summary>
        /// Where something is after `age` seconds in the frame of a projectile that flies right at V px/s, launched from (x, y)
        /// at (vx, vy) relative to the still air, slowed toward the air by drag k (1/s), pulled by g: (x, y, vx, vy) on screen.
        /// </summary>
        public static (double x, double y, double vx, double vy) wake(double x, double y, double vx, double vy, double age, double V, double k, double g = 0)
        {
            double e = exp(-k * age), f = (1 - e) / k, vt = g / k;
            return (x + vx * f - V * age, y + vt * age + (vy - vt) * f, vx * e - V, vt + (vy - vt) * e);
        }

        /// <summary>
        /// A soft smoke puff: a body, a denser core sitting low, a lit cap on top while it's young (cap 0..1), and light from a
        /// fire on one side (warm 0..1 of color wc, coming from angle wa).
        /// </summary>
        public static void puff(Painter p, double x, double y, double r, double a, int c, double cap = 1, double warm = 0, int wc = 0, double wa = 0)
        {
            if (a <= 0.01 || r < 0.5) return;
            p.disc(x, y, r, c, a * 0.45);
            p.disc(x + r * 0.05, y + r * 0.06, r * 0.74, c, a * 0.62);
            if (cap > 0.02) p.disc(x - r * 0.22, y - r * 0.3, r * 0.5, mix(c, WHITE, 0.14), a * 0.42 * cap);
            if (warm > 0.02) p.disc(x + cos(wa) * r * 0.32, y + sin(wa) * r * 0.32, r * 0.55, wc, a * 0.7 * warm);
        }

        /// <summary>
        /// Puffs merged into one translucent volume: each puff is lit on top and shaded underneath, densities add up, and tone
        /// and density come out in clean steps, so a trail reads as one billowing cloud with lit crowns instead of a string of
        /// beads. R: smoke ramp, dark to bright; WR: the same smoke lit by fire (as long as R), which young puffs (w) lean to.
        /// clip(x, y) can keep it off part of the canvas.
        /// </summary>
        public static void cloud(Painter p, IReadOnlyList<CloudPuff> list, IReadOnlyList<int> R, IReadOnlyList<int> WR, double dens = 1.5, double max = 0.86, Func<double, double, bool> clip = null, double lit = 1)
        {
            if (list.Count == 0) return;
            double X0 = double.PositiveInfinity, Y0 = double.PositiveInfinity, X1 = double.NegativeInfinity, Y1 = double.NegativeInfinity;
            foreach (var q in list)
            {
                X0 = Math.Min(X0, Math.Floor(q.x - q.r));
                X1 = Math.Max(X1, Math.Ceiling(q.x + q.r));
                Y0 = Math.Min(Y0, Math.Floor(q.y - q.r));
                Y1 = Math.Max(Y1, Math.Ceiling(q.y + q.r));
            }
            int W = (int)(X1 - X0 + 3), H = (int)(Y1 - Y0 + 3);
            float[] D = new float[W * H], L = new float[W * H], F = new float[W * H];
            X0--;
            Y0--;
            foreach (var q in list)
            {
                double r = q.r, r2 = r * r;
                for (var y = Math.Floor(q.y - r); y <= Math.Ceiling(q.y + r); y++)
                {
                    var dy = y + 0.5 - q.y;
                    for (var x = Math.Floor(q.x - r); x <= Math.Ceiling(q.x + r); x++)
                    {
                        double dx = x + 0.5 - q.x, d2 = (dx * dx + dy * dy) / r2;
                        if (d2 >= 1) continue;
                        // a ball's thickness: flat in the middle, steep at the rim, so every lump keeps its own crown
                        var k = Math.Sqrt(1 - d2) * q.a;
                        var i = (int)((y - Y0) * W + (x - X0));
                        D[i] = (float)(D[i] + k);
                        L[i] = (float)(L[i] + k * q.b);
                        F[i] = (float)(F[i] + k * q.w * (0.5 + 0.5 * clamp(0.5 + dx / r)));
                    }
                }
            }
            // light the merged surface: where density climbs downward the cloud faces up and catches the light. The gradient
            // comes off a blurred copy, so only lump-sized features catch it, never the crossing rims
            var B = blur(blur(D, W, H, 1, 2), W, H, W, 2);
            var n = R.Count;
            p.each(X0 + 1, Y0 + 1, X1 + 1, Y1 + 1, (lx, ly, sx, sy) =>
            {
                double cx = Math.Floor(lx) - X0, cy = Math.Floor(ly) - Y0;
                if (cx < 1 || cy < 1 || cx >= W - 1 || cy >= H - 1) return;
                var i = (int)(cy * W + cx);
                double d = D[i];
                if (d < 0.05 || (clip != null && !clip(lx, ly))) return;
                var a = Math.Min(max, Math.Ceiling((1 - exp(-d * dens)) * 6) / 6);
                if (a < 0.15) return;
                double gy = (double)B[i + W] - B[i - W], gx = (double)B[i + 1] - B[i - 1], up = clamp(0.5 + atan((gy * 0.9 + gx * 0.35) / (B[i] * 0.16 + 0.03)) * 0.42 * lit);
                var w = F[i] / d;
                var j = (int)clamp(round((L[i] / d) * (0.3 + 0.7 * up) * (n - 1) + 0.25 + w * 1.5), 0, n - 1);
                p.blendPx(sx, sy, w > 0.03 ? mix(R[j], WR[j], Math.Min(0.9, Math.Ceiling(w * 10) / 10)) : R[j], a);
            });
        }

        // a box blur of radius r along one axis of a w x h field (step 1 for rows, w for columns)
        private static float[] blur(float[] src, int w, int h, int step, int r)
        {
            var o = new float[src.Length];
            int n = step == 1 ? w : h, lines = step == 1 ? h : w;
            var k = 1.0 / (2 * r + 1);
            for (var l = 0; l < lines; l++)
            {
                var b0 = step == 1 ? l * w : l;
                double acc = 0;
                for (var j = -r; j <= r; j++) acc += j >= 0 && j < n ? src[b0 + j * step] : 0;
                for (var j = 0; j < n; j++)
                {
                    o[b0 + j * step] = (float)(acc * k);
                    int a = j - r, b = j + r + 1;
                    if (a >= 0) acc -= src[b0 + a * step];
                    if (b < n) acc += src[b0 + b * step];
                }
            }
            return o;
        }

        /// <summary>A spark: a streak stretched along its velocity, colors S [hot, warm, cool, tail], and a point of light.</summary>
        public static void spark(Painter p, double x, double y, double vx, double vy, double k, IReadOnlyList<int> S, double glow = 0.45, double stretch = 0.022, double max = 9)
        {
            double sp = orOne(hypot(vx, vy)), ux = vx / sp, uy = vy / sp, len = Math.Min(max, 1 + sp * stretch);
            var head = k > 0.6 ? S[0] : k > 0.3 ? S[1] : S[2];
            p.line(x - ux * len, y - uy * len, x - ux * len * 0.4, y - uy * len * 0.4, k > 0.5 ? head : S[3]);
            p.line(x - ux * len * 0.45, y - uy * len * 0.45, x, y, head);
            p.glow(x, y, 3, head, glow * k);
        }

        /// <summary>
        /// The lobes of one muzzle flash, drawn from rng r: a fat fireball at the muzzle, a spike forward, and a burst of rays
        /// round it, longest forward, shortest blown back, each side on its own (diagonals, crossways, back), so every shot is a
        /// different spiky star. Frame f 2 is the same shape cooled, shorter and thinner; the same r sequence gives the same
        /// shape, so a shot keeps its shape across its frames. spike, diag, cross, back: [min, max] lengths.
        /// </summary>
        public static List<Lobe> flashShape(Rng r, int f, double size = 1, double spike0 = 12, double spike1 = 20, double diag0 = 5, double diag1 = 10, double cross0 = 3, double cross1 = 6, double back0 = 2, double back1 = 4.5, double core = 0.7)
        {
            double k = f == 1 ? 1 : 0.6, w = f == 1 ? 1 : 0.72, S = size;
            var L = new List<Lobe>
            {
                new Lobe { off = 0.5, a = r.range(-0.08, 0.08), len = r.range(5.5, 8) * S * k, wid = r.range(2.1, 2.6) * S * w, core = 0.5 * core },
                new Lobe { off = 2, a = r.range(-0.07, 0.07), len = r.range(spike0, spike1) * S * k, wid = r.range(1, 1.3) * S * w, core = 0.35 * core },
            };
            void ray(double a, double len, double wid, bool on)
            {
                if (on) L.Add(new Lobe { off = r.range(0.5, 2), a = a, len = len * S * k, wid = wid * S * w, core = 0.25 * core });
            }
            foreach (var s in new[] { -1, 1 })
            {
                ray(s * r.range(0.3, 0.8), r.range(diag0, diag1), r.range(1.1, 1.5), r.chance(0.85));
                ray(s * r.range(1.15, 1.7), r.range(cross0, cross1), r.range(1, 1.3), r.chance(0.6));
                ray(s * r.range(2, 2.7), r.range(back0, back1), 1, r.chance(0.7) && f == 1);
            }
            return L;
        }

        private static double profile(Lobe l, double u)
        {
            var k = u / l.len;
            return l.wid * pow(Math.Max(0, 1 - k), 0.8) * Math.Min(1, 0.45 + k * 3);
        }

        /// <summary>
        /// Draw flash lobes L at (x, y) pointing along angle a: a white (or hot) core, a hot inner flame, a body and a ragged
        /// rim, chosen by how deep a pixel sits inside its lobe. C: [core, inner, body, rim]. seed varies the ragged edge.
        /// Returns the flash's reach.
        /// </summary>
        public static double flash(Painter p, double x, double y, double a, IReadOnlyList<Lobe> L, IReadOnlyList<int> C, double seed)
        {
            double c = cos(a), s = sin(a);
            double ext = 2;
            foreach (var l in L) ext = Math.Max(ext, l.off + l.len + 2);
            p.shade(x - ext, y - ext, x + ext, y + ext, (px, py, out_) =>
            {
                double dx = px - x, dy = py - y, along = dx * c + dy * s, across = -dx * s + dy * c;
                double m = -9;
                bool hot = false, warm = false;
                foreach (var l in L)
                {
                    double ca = cos(l.a), sa = sin(l.a), lu = (along - l.off) * ca + across * sa, lv = -(along - l.off) * sa + across * ca;
                    if (lu < -1.5 || lu > l.len + 1) continue;
                    double r = profile(l, Math.Max(0, lu)), mm = r - Math.Abs(lv);
                    if (mm > m) m = mm;
                    if (lu < l.len * l.core && Math.Abs(lv) <= r * 0.5) hot = true;
                    if (mm > r * 0.4) warm = true;
                }
                var dm = 1.6 - hypot(along - 0.5, across);
                if (dm > m) m = dm;
                if (dm > 0.6) hot = true;
                m += (rand(Math.Floor(px) * 73 + Math.Floor(py) * 151, seed) - 0.5) * 0.5 * Math.Min(1, ext / 14);
                if (m < -0.85) return 0;
                return m < 0 ? C[3] : hot ? C[0] : warm ? C[1] : C[2];
            });
            return ext;
        }

        /// <summary>
        /// A brass casing thrown from (x, y) at (vx, vy) with spin va, falling under g onto a floor at y = floor: it bounces
        /// (keeping `bounce` of its speed) until it's too slow, then slides to a stop. Closed form, so a loop can draw it at any
        /// age.
        /// </summary>
        public static CasingAt casing(double x, double y, double vx, double vy, double va, double age, double g, double floor, double bounce = 0.42, double a0 = 0)
        {
            double t0 = 0, a = a0, hit = -1;
            for (var n = 0; n < 6; n++)
            {
                // time to reach the floor from (x, y) moving (vx, vy)
                double d = floor - y, T = (-vy + Math.Sqrt(Math.Max(0, vy * vy + 2 * g * d))) / g;
                if (age - t0 < T)
                {
                    var u = age - t0;
                    return new CasingAt { x = x + vx * u, y = y + vy * u + 0.5 * g * u * u, a = a + va * u, rest = false, hit = hit };
                }
                x += vx * T;
                a += va * T;
                t0 += T;
                hit = age - t0;
                var vin = vy + g * T;
                y = floor;
                if (vin * bounce < 45)
                {
                    // too slow to hop again: slide to a stop, settling flat
                    double u = age - t0, k = 7, s = (1 - exp(-k * u)) / k;
                    return new CasingAt { x = x + vx * 0.6 * s, y = floor, a = round(a / Math.PI) * Math.PI, rest = true, hit = hit };
                }
                vy = -vin * bounce;
                vx *= 0.55;
                va *= 0.6;
            }
            return new CasingAt { x = x, y = floor, a = round(a / Math.PI) * Math.PI, rest = true, hit = hit };
        }

        /// <summary>Draw a casing: a 3 px brass slug turned by its angle, lit on one end; a glint when it has just hit.</summary>
        public static void drawCasing(Painter p, CasingAt k, IReadOnlyList<int> B, double fade = 1)
        {
            double ca = cos(k.a), sa = sin(k.a), x = k.x, y = k.y - 0.5;
            p.dot(x - ca, y - sa, B[1], fade);
            p.dot(x, y, B[2], fade);
            p.dot(x + ca, y + sa, B[3], fade);
            if (k.hit >= 0 && k.hit < 0.07)
            {
                p.px(x + ca * 0.5, y - 1, WHITE);
                p.glow(x, y, 5, B[3], 0.55 * (1 - k.hit / 0.07));
            }
        }

        /// <summary>
        /// A little sprite (rows of characters, pal mapping them to colors, "." empty) turned by ang about its pivot (px, py in
        /// sprite pixels) placed at (x, y), sampled nearest-pixel so it stays hard-edged at any angle.
        /// </summary>
        public static void turnSprite(Painter p, IReadOnlyList<string> rows, IReadOnlyDictionary<char, int> pal, double x, double y, double ang, double px, double py, double a = 1)
        {
            int H = rows.Count, W = rows[0].Length;
            double cs = cos(ang), sn = sin(ang), R = hypot(Math.Max(px, W - px), Math.Max(py, H - py)) + 1;
            p.shade(x - R, y - R, x + R, y + R, (lx, ly, out_) =>
            {
                double dx = lx - x, dy = ly - y, i = Math.Floor(dx * cs + dy * sn + px), j = Math.Floor(-dx * sn + dy * cs + py);
                if (i < 0 || j < 0 || i >= W || j >= H) return 0;
                if (!pal.TryGetValue(rows[(int)j][(int)i], out var c) || c == 0) return 0;
                out_.c = c;
                out_.a = a;
                return 0;
            });
        }

        /// <summary>
        /// A pixel shape from a builder: build(set) calls set(px, py, ch) for every interior pixel; an outline ('o') is added
        /// round it. Returns its rows, ready for p.sprite at (x0, y0).
        /// </summary>
        public static PixelShape pixelShape(int x0, int y0, int w, int h, Action<Action<double, double, char>> build)
        {
            var g = new char[h][];
            for (var j = 0; j < h; j++)
            {
                g[j] = new char[w];
                for (var i = 0; i < w; i++) g[j][i] = '.';
            }
            void set(double px, double py, char ch)
            {
                double i = px - x0, j = py - y0;
                // JS sets g[j][i] only for whole indices inside the grid (anything else lands on a property, not a cell)
                if (i >= 0 && j >= 0 && i < w && j < h && i == Math.Floor(i) && j == Math.Floor(j)) g[(int)j][(int)i] = ch;
            }
            build(set);
            bool solid(int i, int j) => i >= 0 && j >= 0 && i < w && j < h && g[j][i] != '.' && g[j][i] != 'o';
            for (var j = 0; j < h; j++)
                for (var i = 0; i < w; i++)
                    if (g[j][i] == '.' && (solid(i - 1, j) || solid(i + 1, j) || solid(i, j - 1) || solid(i, j + 1))) g[j][i] = 'o';
            var rows = new string[h];
            for (var j = 0; j < h; j++) rows[j] = new string(g[j]);
            return new PixelShape { rows = rows, x0 = x0, y0 = y0 };
        }
    }
}
