// Shared by the water effects: the water ramp, droplets that fly over a water surface seen at a low angle and
// land with rings, ripple trains, lacy foam, foam billows, wet stone. The droplet sprites (a pixel, a shaded 2x2,
// a round bead with a highlight, each trailing a tail along its motion) are adapted from Sprite Fusion's
// open-source blood (https://www.spritefusion.com/pixel-art-vfx/blood), MIT License, Copyright (c) 2026 Hugo Duprez.
// All of it is ported.
// port-of: src/fx/water/_lib.js@86fed1780753d72210930aa703a308e477987edf
using System;
using System.Collections.Generic;
using static PixelFx.Px;

namespace PixelFx.Effects
{
    /// <summary>
    /// A droplet (Drops.add): x across, z into the screen (negative is far), h height above the surface, their
    /// speeds, s (1..3), life, delay. small is free for effects (JS effects mark the splash-back drops with it).
    /// </summary>
    public sealed class Drop
    {
        public double x, z, h, vx, vz, vh, s = 1, delay, life = 4, max;
        public bool small;

        public Drop copy() => (Drop)MemberwiseClone();
    }

    /// <summary>
    /// Droplets in flight over a flat surface seen at a low angle: on screen they sit at (x, z * sy - h). Gravity
    /// pulls h down; when a drop reaches the surface it calls onLand(drop) and is gone.
    /// </summary>
    public sealed class Drops
    {
        public readonly List<Drop> list = new List<Drop>();
        public double sy, g, drag;
        public Action<Drop> onLand;

        public Drops(double sy = 0.22, double g = 820, double drag = 0.35, Action<Drop> onLand = null)
        {
            this.sy = sy;
            this.g = g;
            this.drag = drag;
            this.onLand = onLand;
        }

        /// <summary>Adds a copy of d (JS spreads it into a new record), with max = life.</summary>
        public void add(Drop d)
        {
            var c = d.copy();
            c.max = c.life;
            list.Add(c);
        }

        public int count => list.Count;

        public void update(double dt)
        {
            var k = drag * dt;
            for (var i = list.Count - 1; i >= 0; i--)
            {
                var d = list[i];
                if (d.delay > 0)
                {
                    d.delay -= dt;
                    continue;
                }
                if ((d.life -= dt) <= 0)
                {
                    list.RemoveAt(i);
                    continue;
                }
                d.vh -= g * dt;
                d.vx -= d.vx * k;
                d.vz -= d.vz * k;
                d.vh -= d.vh * k * 0.5;
                d.x += d.vx * dt;
                d.z += d.vz * dt;
                d.h += d.vh * dt;
                if (d.h <= 0 && d.vh < 0)
                {
                    d.h = 0;
                    list.RemoveAt(i);
                    onLand?.Invoke(d);
                }
            }
        }

        /// <summary>Draw the drops behind z = 0 ("back"), in front of it ("front"), or all (null).</summary>
        public void draw(Painter p, IReadOnlyList<int> C, string layer = null)
        {
            foreach (var d in list)
            {
                if (d.delay > 0 || (layer == "back" && d.z >= 0) || (layer == "front" && d.z < 0)) continue;
                double x = d.x, y = d.z * sy - d.h;
                WaterLib.bead(p, x, y, d.vx, d.vz * sy - d.vh, d.s, C, Math.Min(1, d.life / 0.2));
                p.glow(x, y, 2.5 + d.s, C[5], 0.1 + 0.05 * d.s);
            }
        }
    }

    /// <summary>A ripple (Ripples.add).</summary>
    public sealed class Ripple
    {
        public double x, z, r0, r1, life, age, k, n, gap, hot, glint, seed;
    }

    /// <summary>Ripples that spread and fade: add(x, z, r0, r1, life, ...); update(dt); draw(p, C, half) with half as in ring().</summary>
    public sealed class Ripples
    {
        public readonly List<Ripple> list = new List<Ripple>();
        public double sy;
        private double seq;

        public Ripples(double sy = 0.22) => this.sy = sy;

        /// <summary>hot: seconds of white crest; delay: seconds before it starts.</summary>
        public void add(double x, double z, double r0, double r1, double life, double n = 2, double gap = 3, double k = 1, double hot = 0.1, double glint = 0, double delay = 0)
        {
            list.Add(new Ripple { x = x, z = z, r0 = r0, r1 = r1, life = life, age = -delay, k = k, n = n, gap = gap, hot = hot, glint = glint, seed = seq = seq + 1 });
        }

        public int count => list.Count;

        public void update(double dt)
        {
            for (var i = list.Count - 1; i >= 0; i--)
                if ((list[i].age += dt) >= list[i].life) list.RemoveAt(i);
        }

        public void draw(Painter p, IReadOnlyList<int> C, int half = 0)
        {
            foreach (var q in list)
            {
                if (q.age < 0) continue;
                double u = q.age / q.life, r = q.r0 + (q.r1 - q.r0) * (1 - pow(1 - u, 2.6)), k = q.k * pow(1 - u, 1.7);
                WaterLib.ring(p, q.x, q.z * sy, r, sy, k, C, n: q.n, gap: q.gap * (0.55 + 0.6 * u), half: half, hot: q.age < q.hot, glint: q.glint * k, seed: q.seed);
            }
        }
    }

    /// <summary>A puff of mist (Mist.add).</summary>
    public sealed class MistPuff
    {
        public double x, y, vx, vy, r0, r1, life, max;
        public int c;
        public double a, delay;
    }

    /// <summary>
    /// Mist: soft puffs with no hard edge (alpha falls off to the rim), lit on top, that swell, drift on a slowing
    /// push and thin away. add(x, y, vx, vy, r0, r1, life, color, a, delay); update(dt); draw(p, haze).
    /// </summary>
    public sealed class Mist
    {
        public readonly List<MistPuff> list = new List<MistPuff>();

        public void add(double x, double y, double vx, double vy, double r0, double r1, double life, int c, double a = 0.25, double delay = 0)
        {
            list.Add(new MistPuff { x = x, y = y, vx = vx, vy = vy, r0 = r0, r1 = r1, life = life, max = life, c = c, a = a, delay = delay });
        }

        public int count => list.Count;

        public void update(double dt)
        {
            for (var i = list.Count - 1; i >= 0; i--)
            {
                var m = list[i];
                if (m.delay > 0)
                {
                    m.delay -= dt;
                    continue;
                }
                if ((m.life -= dt) <= 0)
                {
                    list.RemoveAt(i);
                    continue;
                }
                m.vx -= m.vx * 2.4 * dt;
                m.vy -= m.vy * 2.4 * dt + 7 * dt;
                m.x += m.vx * dt;
                m.y += m.vy * dt;
            }
        }

        /// <summary>haze: a glow color round each puff, or null for none.</summary>
        public void draw(Painter p, int? haze = null)
        {
            foreach (var m in list)
            {
                if (m.delay > 0) continue;
                double age = 1 - m.life / m.max, r = m.r0 + (m.r1 - m.r0) * (1 - pow(1 - age, 2.2));
                var a = m.a * Math.Min(1, age / 0.12) * pow(1 - age, 1.4);
                if (a < 0.01) continue;
                p.disc(m.x, m.y, r, m.c, alphaFn(d => a * (1 - d * d) * (1 - d * 0.5)));
                p.disc(m.x - r * 0.2, m.y - r * 0.32, r * 0.55, WHITE, alphaFn(d => a * 0.25 * (1 - d) * (1 - d)));
                if (haze.HasValue && haze.Value != 0) p.glow(m.x, m.y, r * 1.5, haze.Value, (0.16 * a) / m.a * Math.Min(1, m.a * 3));
            }
        }
    }

    public static class WaterLib
    {
        /// <summary>Water, deep to white: deep color only in shadow, tinted middles, white crests.</summary>
        public static readonly string[] WATER = { "#0a1630", "#123063", "#1b5596", "#2a7fc4", "#45a9e3", "#86d3f5", "#cdf1ff", "#ffffff" };

        /// <summary>Wet stone for props (lips, basins, vents), outline to highlight.</summary>
        public static readonly string[] ROCK = { "#141219", "#221f2b", "#34303f", "#4a4558", "#655f74", "#8a8498" };

        public static int[] rock() => ramp(ROCK);

        /// <summary>
        /// A droplet at (x, y) moving at (vx, vy) px/s: s 1 is a pixel, 2 a shaded 2x2, 3 a round bead with a
        /// highlight; a tail trails back along its motion, longer the faster it goes. C: an 8-step water ramp.
        /// </summary>
        public static void bead(Painter p, double x, double y, double vx, double vy, double s, IReadOnlyList<int> C, double a = 1)
        {
            double sp = orOne(hypot(vx, vy)), ux = vx / sp, uy = vy / sp, tail = Math.Min(5, sp * 0.011);
            if (tail >= 1) p.line(x - ux * (tail + 1), y - uy * (tail + 1), x - ux * 1.2, y - uy * 1.2, colorFn(u => u < 0.45 ? C[3] : s > 1 ? C[5] : C[4]), a);
            if (s >= 3)
            {
                p.circle(x, y, 1.75, C[4], a);
                p.circle(x - 0.25, y - 0.25, 1.15, C[6], a);
                p.dot(x - 0.7, y - 0.7, WHITE, a);
            }
            else if (s >= 2)
            {
                double X = Math.Floor(x), Y = Math.Floor(y);
                p.dot(X, Y, WHITE, a);
                p.dot(X + 1, Y, C[6], a);
                p.dot(X, Y + 1, C[5], a);
                p.dot(X + 1, Y + 1, C[4], a);
            }
            else p.dot(x, y, sp > 160 ? C[6] : C[5], a);
        }

        /// <summary>
        /// A ripple on a surface seen at a low angle: a train of n crests gap px apart around (cx, cy), squashed by sy,
        /// the outer crest brightest. k 0..1+ strength: a crisp 1 px crest that steps down the ramp as k falls and
        /// only breaks into dashes at the very end. half: 0 the whole ring, -1 the far half (draw it behind things),
        /// 1 the near half. hot: a white crest. glint: a white catch-light on the near side. wob: px the crest wanders
        /// in and out round the ring, so it isn't a perfect ellipse.
        /// </summary>
        public static void ring(Painter p, double cx, double cy, double r, double sy, double k, IReadOnlyList<int> C, double n = 2, double gap = 3, double half = 0, bool hot = false, double glint = 0, double seed = 0, double wob = 0)
        {
            if (k <= 0.02 || r < 0.5) return;
            for (var j = 0; j < n; j++)
            {
                var rr = r - j * gap;
                if (rr < 0.6) break;
                double kj = k * (1 - j * 0.42), m = Math.Max(6, Math.Ceiling(rr * TAU * 1.3)), need = 1.15 - 2.3 * Math.Min(1, kj * 1.25);
                for (var i = 0; i < m; i++)
                {
                    double a = (i / m) * TAU, s = sin(a);
                    var near = s > 0;
                    if ((half > 0 && !near) || (half < 0 && near)) continue;
                    // as it weakens the crest breaks into glinting dashes (whole pixels, no dither), fixed to the ring
                    if (noise(a * 4.7 + seed * 13.1 + j * 5.3, seed) * 0.65 + noise(a * 11.3 + seed * 7.7, seed + 3) * 0.35 < need) continue;
                    // the near side and the side toward the light (upper left) read brighter
                    var lit = kj * (near ? 1 : 0.7) * (0.88 - 0.12 * cos(a));
                    var c = hot && near && j == 0 ? WHITE : C[lit > 0.7 ? 6 : lit > 0.38 ? 5 : 4];
                    var ra = wob != 0 ? rr + wob * noise(a * 2.6 + seed * 1.9 + j, seed + 11) : rr;
                    double x = cx + cos(a) * ra, y = cy + s * ra * sy;
                    p.dot(x, y, c);
                    if (j == 0) p.light(x, y, C[4], 0.3 * lit);
                }
            }
            if (glint > 0 && half >= 0)
            {
                double x = cx + cos(2.05) * r, y = cy + sin(2.05) * r * sy;
                p.px(x, y, WHITE);
                p.glow(x, y, 3 + glint * 2, C[5], 0.35 * glint);
            }
        }

        /// <summary>
        /// Lacy foam floating on the surface around (cx, cy), over an rx x ry patch: the crests of a noise field make
        /// a white net with holes, thinning out as k falls (1 thick, 0 gone). t drifts it; seed picks the pattern.
        /// </summary>
        public static void lace(Painter p, double cx, double cy, double rx, double ry, double k, IReadOnlyList<int> C, double t, double seed = 0)
        {
            if (k <= 0.01 || rx < 1) return;
            var sy = ry / rx;
            p.shade(cx - rx, cy - ry, cx + rx, cy + ry, (x, y, o) =>
            {
                double dx = (x - cx) / rx, dy = (y - cy) / ry, d = dx * dx + dy * dy;
                if (d > 1) return 0;
                double u = (x - cx) * 0.36, v = ((y - cy) / sy) * 0.36;
                double n = noise2(u + seed * 7.13, v - t * 0.35, seed), m = noise2(u * 2.2 - t * 0.3, v * 2.2 + seed * 3.1, seed + 9);
                double net = 1 - Math.Abs(n) * 4.6 + m * 0.3, need = 1.02 - k * (1.15 - d * 0.9);
                if (net < need) return 0;
                o.c = net > need + 0.4 ? WHITE : C[6];
                return 0;
            });
        }

        /// <summary>A billow of churning foam: a shadowed underside, a white body, a lit cap. a &lt; 1 dithers it away.</summary>
        public static void billow(Painter p, double x, double y, double r, IReadOnlyList<int> C, double a = 1)
        {
            if (r < 0.9)
            {
                p.dot(x, y, C[6], a);
                return;
            }
            p.circle(x + r * 0.12, y + r * 0.2, r, C[4], a);
            p.circle(x, y, r * 0.84, C[6], a);
            if (r > 1.6) p.circle(x - r * 0.3, y - r * 0.32, r * 0.46, WHITE, a);
        }

        /// <summary>A pebble or rock: lit upper left, shaded lower right, a dark rim. ST: a 6-step stone ramp (ROCK).</summary>
        public static void pebble(Painter p, double x, double y, double r, IReadOnlyList<int> ST)
        {
            p.shade(x - r - 1, y - r - 1, x + r + 1, y + r + 1, (px, py, o) =>
            {
                double dx = px - x, dy = py - y, d = hypot(dx * 1.1, dy);
                if (d > r + 0.8) return 0;
                var lit = (dx + dy) / Math.Max(0.5, r);
                o.c = d > r ? ST[0] : lit < -0.7 ? ST[5] : lit < 0.2 ? ST[4] : lit < 0.8 ? ST[3] : ST[2];
                return 0;
            });
        }
    }
}
