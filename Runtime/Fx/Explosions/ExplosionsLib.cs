// Shared by the explosions. The fire balls, rocks and scorch are adapted from Sprite Fusion's open-source explosion
// (https://www.spritefusion.com/pixel-art-vfx/explosion), MIT License, Copyright (c) 2026 Hugo Duprez.
// All of it is ported. JS swaps ps.list for a filtered list around ps.draw (drawPs, drawDirt); here the list's
// contents are swapped, with the same effect.
// port-of: src/fx/explosions/_lib.js@5fef53c22ad77b63afd0cfe30da073b820670484
using System;
using System.Collections.Generic;
using static PixelFx.Px;

namespace PixelFx.Effects
{
    public static class ExplosionsLib
    {
        public static readonly int OUTLINE = hex("#1a1422"), SOOT = hex("#0d0a12"), SOOT2 = hex("#17121d");

        /// <summary>Stone colors from one body color: a lit face, the body, a shaded face, and the dust it makes.</summary>
        public sealed class Stone
        {
            public int light, body, shade, dust;
        }

        public static Stone stone(int c) => new Stone { light = mix(scale(c, 1.35), WHITE, 0.08), body = c, shade = scale(c, 0.64), dust = mix(scale(c, 1.2), rgb(150, 140, 150), 0.3) };

        /// <summary>A 9-step fire ramp, white-hot down to smouldering (the shape of FIRE_RAMP), from an 8-step palette (dark to bright).</summary>
        public static int[] fireRamp(IReadOnlyList<int> F) => new[] { F[7], F[6], F[5], F[4], F[3], F[2], F[1], mix(F[1], F[0], 0.5), F[0] };

        /// <summary>One FIRE particle drawn in the fire ramp FR: a darker rim, a lit core, a tongue on top, a hot heart.</summary>
        public static void fireBall(Painter p, Particle q, IReadOnlyList<int> FR)
        {
            double k = q.life / q.max, age = 1 - k, x = q.x, y = q.y;
            var n = FR.Count;
            var heat = Math.Min(0.999, pow(age, 0.62) + (q.seed % 1) * 0.1);
            var idx = (int)Math.Min(n - 2, Math.Floor(heat * (n - 1)));
            var r = q.size * (0.55 + 0.45 * Math.Min(1, age * 7)) * (1 - age * 0.55);
            var c = FR[idx];
            if (idx >= n - 2)
            {
                p.disc(x, y, r, c, Math.Min(1, k * 3) * 0.85);
                return;
            }
            // the hottest puffs get a rim a step darker still, so a mass of them reads as separate balls
            p.circle(x, y, r, FR[Math.Min(n - 1, idx + (idx <= 2 ? 3 : 2))]);
            p.circle(x - r * 0.16, y - r * 0.22, r * 0.78, c);
            if (r > 1.6) p.circle(x, y - r * 0.9, r * 0.42, c);
            if (idx <= 3 && r > 1.8) p.circle(x - r * 0.28, y - r * 0.34, r * 0.36, FR[Math.Max(0, idx - 1)]);
            if (idx < 6) p.glow(x, y, r * 2.4 + 2, c, 0.18 * k);
        }

        // JS: ps.list = sub; ps.draw(p, layer); ps.list = all
        private static void drawOnly(Painter p, Particles ps, string layer, List<Particle> sub, List<Particle> all)
        {
            ps.list.Clear();
            ps.list.AddRange(sub);
            ps.draw(p, layer);
            ps.list.Clear();
            ps.list.AddRange(all);
        }

        /// <summary>A particle system's layer ("back" or "front") with its FIRE puffs in the fire ramp FR, so a palette recolors them.</summary>
        public static void drawPs(Painter p, Particles ps, string layer, IReadOnlyList<int> FR)
        {
            var all = new List<Particle>(ps.list);
            List<Particle> fires = new List<Particle>(), rest = new List<Particle>();
            foreach (var q in all) (q.k == P.FIRE ? fires : rest).Add(q);
            var back = layer == "back";
            if (!back)
                foreach (var q in fires)
                    if (q.delay <= 0 && (q.flag & PF.BACK) == 0) fireBall(p, q, FR);
            drawOnly(p, ps, layer, rest, all);
            if (back)
                foreach (var q in fires)
                    if (q.delay <= 0 && (q.flag & PF.BACK) != 0) fireBall(p, q, FR);
        }

        private static bool lifts(int k) => k == P.SMOKE || k == P.DUST || k == P.FIRE || k == P.EMBER || k == P.VAPOUR;

        /// <summary>draft()'s options (JS defaults).</summary>
        public sealed class DraftOpts
        {
            public double x = 0, top = double.NegativeInfinity, w = 12, up = 150, squeeze = 4, pull = 0, low = 10, reach = 100, k = 1;
        }

        /// <summary>
        /// An updraft column at x: smoke, dust, fire and embers below `top` and within w of the axis are carried up
        /// (up px/s²) and squeezed toward it; near the floor (within `low` px) they're drawn in from as far as `reach`:
        /// the afterwinds that feed a blast's column. k scales it all.
        /// </summary>
        public static void draft(Particles ps, double dt, DraftOpts o)
        {
            double x = o.x, top = o.top, w = o.w, up = o.up, squeeze = o.squeeze, pull = o.pull, low = o.low, reach = o.reach, k = o.k;
            if (k <= 0) return;
            foreach (var q in ps.list)
            {
                if (q.delay > 0 || !lifts(q.k) || q.y < top) continue;
                double dx = q.x - x, ax = Math.Abs(dx), u = ax / w;
                if (u < 1)
                {
                    var f = (1 - u * u) * k;
                    q.vy -= up * f * dt;
                    q.vx -= dx * squeeze * f * dt;
                }
                if (pull != 0 && q.y > -low && ax > w * 0.4 && ax < reach) q.vx -= Math.Sign(dx) * pull * k * (1 - ax / reach) * dt;
            }
        }

        /// <summary>Drop particles that leave the box (local px), so nothing is drawn past the canvas.</summary>
        public static void cull(Particles ps, double x0, double y0, double x1, double y1)
        {
            var L = ps.list;
            for (var i = L.Count - 1; i >= 0; i--)
            {
                var q = L[i];
                if (q.x < x0 || q.x > x1 || q.y < y0 || q.y > y1) L.RemoveAt(i);
            }
        }

        private static bool soft(int k) => k == P.SMOKE || k == P.DUST || k == P.VAPOUR;

        /// <summary>
        /// Soft particles (smoke, dust, vapour) fade out over w px as they near the sides x0, x1 and go before they reach
        /// them; y1, a bottom edge, gets a thin w of 6 (keep things off it by design).
        /// </summary>
        public static void fadeEdges(Particles ps, double x0, double x1, double w = 30, double y1 = double.PositiveInfinity)
        {
            var L = ps.list;
            for (var i = L.Count - 1; i >= 0; i--)
            {
                var q = L[i];
                if (!soft(q.k)) continue;
                double r = q.size * 1.65, e = Math.Min((Math.Min(q.x - x0, x1 - q.x) - r) / w, (y1 - q.y - r) / 6);
                if (e <= 0) L.RemoveAt(i);
                else if (e < 1) q.life = Math.Min(q.life, q.max * 0.42 * e);
            }
        }

        /// <summary>A soft pool of light, an ellipse rx by ry at (x, y): light falling on the floor (keep ry small, it's perspective).</summary>
        public static void pool(Painter p, double x, double y, double rx, double ry, int c, double k)
        {
            if (k <= 0.004 || rx < 1 || ry < 0.5) return;
            p.shade(x - rx, y - ry, x + rx, y + ry, (px, py, out_) =>
            {
                double dx = (px - x) / rx, dy = (py - y) / ry, d = dx * dx + dy * dy;
                if (d >= 1) return 0;
                var f = 1 - Math.Sqrt(d);
                out_.l = c;
                out_.k = f * f * k;
                return 0;
            });
        }

        /// <summary>A translucent ellipse (blended, never dithered): c and a may be functions of d (0 centre .. 1 rim).</summary>
        public static void haze(Painter p, double x, double y, double rx, double ry, Ink c, Amount a)
        {
            if (rx < 0.5 || ry < 0.5) return;
            p.each(x - rx, y - ry, x + rx, y + ry, (lx, ly, sx, sy) =>
            {
                double dx = (lx - x) / rx, dy = (ly - y) / ry, d2 = dx * dx + dy * dy;
                if (d2 > 1) return;
                var d = Math.Sqrt(d2);
                p.blendPx(sx, sy, c.At(d), a.At(d));
            });
        }

        /// <summary>Heat for a scorch, from a fire ramp (bright to dark) down to cinders.</summary>
        public static int[] heatRamp(IReadOnlyList<int> FR) => new[] { FR[0], FR[1], FR[2], FR[3], FR[4], FR[5], FR[6], FR[7], mix(FR[8], SOOT, 0.3), mix(FR[8], SOOT, 0.65) };

        /// <summary>
        /// The floor under a blast: a burn that spreads out in a blink, glows white-hot and cools through the heat ramp
        /// HR to soot over `cool` seconds; a few cracks hold their glow twice as long. rows deep, fade 0..1.
        /// </summary>
        public static void scorch(Painter p, IReadOnlyList<int> HR, double t, double rx0, double cool, double fade, int rows = 3)
        {
            if (fade <= 0) return;
            double rx = rx0 * Math.Min(1, t / 0.08), ry = rows + 1.5;
            var n = HR.Count;
            for (var y = 0; y < rows; y++)
                for (var x = (int)Math.Floor(-rx); x <= Math.Ceiling(rx); x++)
                {
                    double dx = (x + 0.5) / rx, dy = (y + 0.5) / ry, d = Math.Sqrt(dx * dx + dy * dy);
                    if (d > 1) continue;
                    double k = rand(x * 31 + y, 3), T = pow(clamp(1 - t / cool), 1.4) * (1.25 - d) - k * 0.35;
                    double crack = k > 0.88 && d < 0.85 ? pow(clamp(1 - t / (cool * 2)), 1.2) * (1.15 - d) * 0.8 : 0, H = Math.Max(T, crack);
                    if (H > 0.06)
                    {
                        var c = HR[(int)Math.Min(n - 1, Math.Floor((1 - Math.Min(1, H)) * (n - 1)))];
                        p.dot(x, y, c, fade);
                        if ((x & 3) == 0 || crack > T) p.glow(x + 0.5, y, 6, c, 0.18 * H * fade);
                    }
                    else p.dot(x, y, d < 0.5 ? SOOT : SOOT2, (d < 0.95 - k * 0.3 ? 1 : 1 - d) * fade);
                }
        }

        /// <summary>
        /// A rock (a Bits CHUNK): a lit side, a shaded side and an outline, turning as it spins. b.heat (0..1) makes
        /// it molten: its heart and shaded side glow through the fire ramp FR and it gives off light, cooling to stone.
        /// </summary>
        public static void rock(Painter p, Bit b, Stone st, IReadOnlyList<int> FR)
        {
            double r = 0.6 + b.s * 0.75, fade = Math.Min(1, b.life / 0.5), lx = cos(b.a) * r * 0.4, ly = sin(b.a) * r * 0.4, heat = b.heat;
            p.shade(b.x - r - 1, b.y - r - 1, b.x + r + 1, b.y + r + 1, (x, y, out_) =>
            {
                double dx = x - b.x, dy = y - b.y, d = hypot(dx * 1.15, dy);
                if (d > r + 0.9) return 0;
                out_.a = fade;
                if (d > r) return OUTLINE;
                var lit = dx * lx + dy * ly;
                if (heat > 0.08)
                {
                    var g = heat * (1.1 - d / (r + 0.5)) + (lit > 0.3 ? heat * 0.45 : 0);
                    if (g > 0.5) return FR[g > 1 ? 1 : g > 0.8 ? 2 : g > 0.62 ? 3 : 4];
                    if (g > 0.32) return FR[5];
                }
                return lit < -0.4 ? st.light : lit > 0.6 ? st.shade : st.body;
            });
            if (heat > 0.05) p.glow(b.x, b.y, r * 2 + 3, FR[3], 0.32 * heat * fade);
        }

        private static readonly double[] NoBox = { double.NegativeInfinity, double.NegativeInfinity, double.PositiveInfinity, double.PositiveInfinity };

        /// <summary>
        /// Light hugging the upper half of a circle of radius R at (x, y) (a dome's shock), falling off over width w.
        /// box [x0, y0, x1, y1] (local) keeps it inside a canvas.
        /// </summary>
        public static void glowDome(Painter p, double x, double y, double R, double w, int c, double k, double[] box = null)
        {
            box ??= NoBox;
            if (k <= 0.004 || w < 1) return;
            p.shade(Math.Max(box[0], x - R - w), Math.Max(box[1], y - R - w), Math.Min(box[2], x + R + w), Math.Min(box[3], y + 0.5), (px, py, out_) =>
            {
                var d = Math.Abs(hypot(px - x, py - y) - R) / w;
                if (d >= 1) return 0;
                out_.l = c;
                out_.k = (1 - d) * (1 - d) * k;
                return 0;
            });
        }

        /// <summary>A point of a trail: where it was and when.</summary>
        public sealed class TrailPt
        {
            public double x, y, t;
        }

        /// <summary>
        /// A burning thing's trail: pts [{ x, y, t }] (oldest first) at time t, drawn as a ribbon that is fire near the
        /// head (fire ramp FR) and swells into thin smoke behind (smoke ramp SM, light to dark) over life seconds.
        /// </summary>
        public static void trail(Painter p, IReadOnlyList<TrailPt> pts, double t, IReadOnlyList<int> FR, IReadOnlyList<int> SM, double life = 0.5, double w = 1, double heat = 1)
        {
            double lx = double.NaN, ly = double.NaN;
            for (var i = pts.Count - 1; i >= 0; i--)
            {
                var q = pts[i];
                var age = (t - q.t) / life;
                if (age >= 1) break;
                if (hypot(q.x - lx, q.y - ly) < 1.6) continue;
                lx = q.x;
                ly = q.y;
                var r = w * (0.7 + age * 2.6);
                if (age < 0.12 * heat) p.circle(q.x, q.y - age * 6, r * 0.8, FR[age < 0.05 ? 3 : 5]);
                else p.disc(q.x, q.y - age * 6, r, SM[(int)Math.Min(SM.Count - 1, 1 + Math.Floor(age * 3))], 0.55 * (1 - age));
            }
        }

        /// <summary>
        /// Draw a particle system's GRIT as dirt in flight: fast bits stretch into short streaks (a darker tail, the bit at
        /// the head), slow ones are the usual 1 or 2 px chips. The rest of the system draws as usual. layer as in draw.
        /// </summary>
        public static void drawDirt(Painter p, Particles ps, string layer)
        {
            var all = new List<Particle>(ps.list);
            List<Particle> grit = new List<Particle>(), rest = new List<Particle>();
            foreach (var q in all) (q.k == P.GRIT ? grit : rest).Add(q);
            drawOnly(p, ps, layer, rest, all);
            if (layer == "back") return;
            foreach (var q in grit)
            {
                if (q.delay > 0) continue;
                double k = q.life / q.max, sp = hypot(q.vx, q.vy);
                if (k < 0.25 && k * 4 < 0.5) continue;
                if (sp > 140)
                {
                    double L = Math.Min(5, sp * 0.012), ux = q.vx / sp, uy = q.vy / sp;
                    var col = q.col;
                    p.line(q.x - ux * L, q.y - uy * L, q.x, q.y, colorFn(u => u < 0.5 ? scale(col, 0.7) : col));
                }
                else
                {
                    p.px(q.x, q.y, q.col);
                    if (q.size >= 2)
                    {
                        p.px(q.x + 1, q.y, q.col);
                        p.px(q.x, q.y + 1, scale(q.col, 0.8));
                        p.px(q.x + 1, q.y + 1, scale(q.col, 0.7));
                    }
                }
            }
        }

        /// <summary>
        /// A crater in the floor at x: a dark pit (an ellipse in perspective) with its far wall lit, dirt heaped in a lip on
        /// either side, and loose earth scattered round it. E: an earth ramp (dark to bright, 5+ steps); r: half-width;
        /// k: 0..1 how far it has opened; a: alpha (fade it out).
        /// </summary>
        public static void crater(Painter p, IReadOnlyList<int> E, double x, double r, double k, double a = 1)
        {
            if (k <= 0 || a <= 0) return;
            var n = E.Count;
            double rx = r * k, ry = Math.Max(1.5, r * 0.17 * k);
            for (double py = -1; py <= Math.Ceiling(ry) + 1; py++)
                for (var px = Math.Floor(-rx - 1); px <= Math.Ceiling(rx + 1); px++)
                {
                    double dx = (px + 0.5) / rx, dy = (py + 0.5 - ry * 0.35) / ry, d = Math.Sqrt(dx * dx + dy * dy);
                    if (d > 1.08) continue;
                    // the pit: darkest at its far side under the lit rim, the near wall a step lighter
                    var c = d > 0.92 ? (dy < 0 ? E[n - 2] : E[2]) : dy < -0.2 ? E[0] : dy < 0.35 ? E[1] : E[2];
                    p.dot(x + px, py, c, a);
                }
            // the lip: dirt heaped up either side, lit on top, and a scatter of loose earth
            foreach (var s in new[] { -1, 1 })
                for (var i = 0; i < 9; i++)
                {
                    var u = i / 8.0;
                    var h = round(sin(Math.PI * u) * 2.2 * k + (rand(i, s > 0 ? 3 : 4) < 0.4 ? 1 : 0) * k);
                    var hx = x + s * (rx * 0.82 + u * r * 0.55);
                    for (double j = 0; j <= h; j++) p.dot(hx, -j, j == h ? E[n - 2] : j == h - 1 ? E[3] : E[2], a);
                }
            for (var i = 0; i < 26; i++)
            {
                double s = rand(i, 7) < 0.5 ? -1 : 1, d = rx * (1.05 + rand(i, 8) * 1.4), y = round(rand(i, 9) * 3) - 1;
                if (rand(i, 10) < k) p.dot(x + s * d, y, rand(i, 11) < 0.5 ? E[3] : E[2], a);
            }
        }

        /// <summary>A hemisphere of white-hot air on the floor at x, radius r: an orange rim, a hot body, a white core; k 1 → 0 as it dies.</summary>
        public static void dome(Painter p, IReadOnlyList<int> F, double x, double r, double k)
        {
            var e = 1.4 / r;
            p.shade(x - r - 1.5, -r - 1.5, x + r + 1.5, 0.5, (px, py, out_) =>
            {
                var d = hypot(px - x, py) / r;
                if (d > 1 + e) return 0;
                return d > 1 ? F[2] : d > 0.8 ? (k > 0.45 ? F[6] : F[5]) : d > 0.5 ? (k > 0.45 ? WHITE : F[6]) : k > 0.2 ? WHITE : F[6];
            });
        }

        /// <summary>
        /// A lobe of a billowing cloud, shaded like a ball. The sky lights it from the top left through the smoke ramp SM
        /// (light to dark); fire (0..1) burns in its heart in the fire ramp FR (bright to dark), shrinking toward the
        /// middle as it cools, with a darker band and a dark orange-red seam at its edge so a mass of burning lobes reads
        /// apart; glow (0..1) lights its underside from below in fire colors. a: opacity (smoke edges stay soft); z: -1 far
        /// .. 1 near (the far side sits a step darker); dark shifts the smoke down the ramp. style 1 cel-shades the smoke:
        /// a lit crescent on top, a mid tone, a dark underside the fire tints while it's hot.
        /// </summary>
        public static void lobe(Painter p, double x, double y, double r, IReadOnlyList<int> FR, IReadOnlyList<int> SM, double fire, double glow, double a, double z = 0, int dark = 0, int style = 0)
        {
            if (r < 0.7 || a <= 0.01) return;
            int n = FR.Count, m = SM.Count, back = z < -0.35 ? 1 : 0;
            double rim = 1 - Math.Min(0.35, 1.6 / r), seam = 1 - Math.Min(0.3, 1.3 / r);
            // the soft edge: a step more see-through than the body, less of a step as the whole lobe thins (no bubble rims)
            int D(int i) => SM[Math.Min(m - 1, i + back + dark)];
            var soft = 0.55 + 0.4 * (1 - Math.Min(1, a));
            void px(double lx, double ly, int sx, int sy)
            {
                double dx = (lx - x) / r, dy = (ly - y) / r, d2 = dx * dx + dy * dy;
                if (d2 > 1) return;
                double d = Math.Sqrt(d2), nz = Math.Sqrt(1 - d2), sky = -0.5 * dx - 0.66 * dy + 0.56 * nz;
                var v = fire * (1.32 - 0.78 * d) + 0.14 * sky * fire;
                var c = 0;
                double k = 0;
                var solid = false;
                if (v > 0.44)
                {
                    var i = (int)Math.Min(n - 3, Math.Max(0, Math.Floor((1.3 - v) * (n - 1) * 0.78)));
                    if (d > seam) i = Math.Min(6, Math.Max(4, i + 2));
                    else if (d > seam - 0.22) i = Math.Min(n - 3, i + 1);
                    c = FR[i];
                    k = 0.05 * fire;
                    solid = true;
                }
                else if (style != 0)
                {
                    var lam = -0.42 * dx - 0.78 * dy + 0.46 * nz;
                    if (lam > 0.66 && d > 0.4) c = D(0);
                    else if (lam > 0.16) c = D(1);
                    else if (lam > -0.3) c = D(2);
                    else
                    {
                        c = D(lam < -0.64 ? 4 : 3);
                        var g = glow * (0.6 + 0.4 * dy);
                        if (g > 0.55)
                        {
                            c = FR[g > 0.8 ? 5 : 6];
                            k = 0.08 * g;
                        }
                        else if (g > 0.34) c = mix(c, FR[6], 0.6);
                        else if (g > 0.16) c = mix(c, FR[7], 0.45);
                    }
                }
                else
                {
                    var g = glow * (0.82 * dy + 0.3 * nz);
                    if (g > 0.45)
                    {
                        c = FR[g > 0.66 ? 4 : 5];
                        k = 0.1 * glow;
                    }
                    else if (g > 0.3) c = FR[6];
                    else if (g > 0.2) c = FR[7];
                    else
                    {
                        var s = sky * 0.5 + 0.5;
                        c = D(s > 0.8 ? 0 : s > 0.62 ? 1 : s > 0.42 ? 2 : s > 0.22 ? 3 : 4);
                    }
                }
                p.blendPx(sx, sy, c, solid || d <= rim ? a : a * soft);
                if (k > 0) p.add(sx, sy, c, k);
            }
            if (p.sn != 0 || p.cs != 1)
            {
                p.each(x - r, y - r, x + r, y + r, px);
                return;
            }
            // unrotated (the usual case): walk the screen pixels directly
            double ax = p.tx + (x - r) * p.fx, bx = p.tx + (x + r) * p.fx;
            double sx0 = Math.Max(p.ox, Math.Floor(Math.Min(ax, bx))), sx1 = Math.Min(p.ox + p.w - 1, Math.Ceiling(Math.Max(ax, bx)));
            double sy0 = Math.Max(p.oy, Math.Floor(p.ty + y - r)), sy1 = Math.Min(p.oy + p.h - 1, Math.Ceiling(p.ty + y + r));
            for (var sy = sy0; sy <= sy1; sy++)
            {
                double ly = sy + 0.5 - p.ty, q = (ly - y) / r;
                if (q * q >= 1) continue;
                // only the span of this row inside the circle
                double hw = r * Math.Sqrt(1 - q * q), cx = p.tx + x * p.fx;
                for (double sx = Math.Max(sx0, Math.Floor(cx - hw - 0.5)), e = Math.Min(sx1, Math.Ceiling(cx + hw)); sx <= e; sx++) px((sx + 0.5 - p.tx) * p.fx, ly, (int)sx, (int)sy);
            }
        }

        /// <summary>Plume's options (JS defaults).</summary>
        public sealed class PlumeOpts
        {
            public double x = 0, y = -20, rise = 100, tau = 1.2, drift = 4;
            public double[] tube = { 8, 20 }, ring = { 1, 18 };
            public double grow = 0.9;
            public int n = 40;
            public double[] size = { 5, 10 };
            public double swell = 0.5, spin = 2.4, spinTau = 1.6, heat = 1.15, cool = 0.45, under = 0.5, tilt = 0.2, squash = 0.7;
            public double[] fade = { 4, 6 };
            public double glow = 1, spread = 10;
            public int style = 0;
            public bool inner, hollow;
            /// <summary>[t0, rate, t1] (t1 may be left out); null: no fraying.</summary>
            public double[] fray;
        }

        /// <summary>
        /// A rolling fireball. n lobes ride a vortex ring that climbs (rise px, slowing with time constant tau, then
        /// drifting up at drift px/s), swells (tube and ring radii grow with time constant grow) and rolls (up through
        /// the middle, out over the top, down the outside, back in underneath), while it cools from white-hot fire
        /// into smoke that glows from inside, then thins away. Seen from a little below: the near side sits lower.
        /// update(dt); draw(p, FR (fire ramp, bright to dark), SM (smoke ramp, light to dark), mid) (mid() is drawn
        /// between the far and near lobes: a stem going up into it); shape() its centre and radii; hot() how hot its heart
        /// still is; ember() how strongly its inside still glows. Options for a nuclear cap: style 1 (cel-shaded lobes),
        /// inner (a glow that lingers inside and draws back to the middle as it cools), hollow (the underside sits a step
        /// darker), fray [t0, rate, t1] with onFray(x, y, r, ux, uy) (the rim sheds small puffs late on).
        /// </summary>
        public sealed class Plume
        {
            public sealed class Lobe
            {
                public double th, ph, j, s, h, dx, dy, f, gv;
            }

            public sealed class At
            {
                public double x, y, z, up, out_, heat, fade, r, d, c;
                public Lobe q;
            }

            public readonly PlumeOpts o;
            public readonly Rng R;
            public double t, roll;
            public Action<double, double, double, double, double> onFray;
            public readonly Lobe[] lobes;

            public Plume(Rng R, PlumeOpts o = null)
            {
                this.o = o ??= new PlumeOpts();
                this.R = R;
                t = 0;
                roll = 0;
                onFray = null;
                // spread over the ring evenly: the roll angle on a golden-ratio walk, the turn round the axis in order
                lobes = new Lobe[o.n];
                for (var i = 0; i < o.n; i++)
                    lobes[i] = new Lobe
                    {
                        th = TAU * ((i * 0.618034 + R.range(-0.08, 0.08)) % 1), ph = (TAU * (i + R.range(-0.35, 0.35))) / o.n,
                        j = R.range(-0.55, 0.12), s = R.range(o.size[0], o.size[1]), h = R.range(-0.22, 0.08), dx = R.range(-1, 1), dy = R.range(-1, 0.4),
                        f = R.range(-0.9, 0.5), gv = R.range(0.55, 1.15),
                    };
            }

            public (double x, double y, double tube, double ring, double g) shape() => shape(t);

            public (double x, double y, double tube, double ring, double g) shape(double t)
            {
                double u = Math.Max(0, t), g = 1 - exp(-u / o.grow);
                return (o.x, o.y - o.rise * (1 - exp(-u / o.tau)) - o.drift * u, o.tube[0] + (o.tube[1] - o.tube[0]) * g, o.ring[0] + (o.ring[1] - o.ring[0]) * g, g);
            }

            public double hot() => hot(t);
            public double hot(double t) => clamp(o.heat - o.cool * t + 0.3);

            /// <summary>How strongly the inside still glows (0..1), lingering well after the fire has gone.</summary>
            public double ember() => ember(t);
            public double ember(double t) => clamp((o.heat - o.cool * t + 1) / 1.1);

            // where every lobe is at time t
            public List<At> lobesAt(double t)
            {
                var S = shape(t);
                double basev = o.heat - o.cool * t, span = orOne(S.ring + S.tube);
                var list = new List<At>();
                foreach (var q in lobes)
                {
                    double fade = 1 - smooth(o.fade[0] + q.f, o.fade[1] + q.f * 0.5, t), loose = pow(smooth(o.fade[0] - 1.8 + q.f, o.fade[1], t), 1.5) * o.spread;
                    if (fade <= 0) continue;
                    double th = q.th - roll, rt = S.tube * (1 + q.j), rho = S.ring + rt * cos(th), up = sin(th);
                    double X = rho * cos(q.ph), Z = rho * sin(q.ph);
                    // the outside cools first; the underside keeps its heat, fed from below
                    var heat = basev + q.h - 0.18 * Math.Max(0, cos(th)) * clamp(t * 2) + o.under * Math.Max(0, -up) * clamp(basev + 0.6);
                    var r = q.s * (0.5 + 0.5 * S.g) * (1 + o.swell * clamp(1 - heat)) * (1 + 0.35 * (1 - fade));
                    list.Add(new At { x = S.x + X + q.dx * loose, y = S.y - rt * up * o.squash + Z * o.tilt + q.dy * loose, z = Z / span, up = up, out_ = cos(th), heat = heat, q = q, fade = fade, r = r, d = hypot(X, Z) / span, c = 1 - Math.Min(1, Math.Abs(X) / span) });
                }
                return sort(list, (m, n2) => m.z - n2.z);
            }

            public void update(double dt)
            {
                t += dt;
                roll += o.spin * (0.12 + 0.88 * exp(-t / o.spinTau)) * dt;
                // late on, the rim frays: lobes on the outside shed small puffs that drift off and thin
                if (o.fray != null && onFray != null && t > o.fray[0] && t < (o.fray.Length > 2 ? o.fray[2] : double.PositiveInfinity))
                {
                    var S = shape();
                    var k = o.fray[1] * dt * smooth(o.fray[0], o.fray[0] + 1, t);
                    foreach (var e in lobesAt(t))
                    {
                        if (e.out_ < 0.2 || !R.chance(k * e.fade)) continue;
                        double ux = e.x - S.x, uy = e.y - S.y, l = orOne(hypot(ux, uy));
                        onFray(e.x + (ux / l) * e.r * 0.6, e.y + (uy / l) * e.r * 0.6, e.r, ux / l, uy / l);
                    }
                }
            }

            public void draw(Painter p, IReadOnlyList<int> FR, IReadOnlyList<int> SM, Action mid = null)
            {
                if (t >= o.fade[1] + 0.5) return;
                var S = shape(t);
                double basev = o.heat - o.cool * t, span = orOne(S.ring + S.tube), age = clamp(t / o.fade[1]);
                var list = lobesAt(t);
                double E = ember(t), reach = 0.3 + 1.15 * E;
                var drawn = false;
                foreach (var e in list)
                {
                    if (!drawn && e.z >= 0 && mid != null)
                    {
                        drawn = true;
                        mid();
                    }
                    double h = e.heat, fade = e.fade, fire = clamp((h - 0.2) / 0.75);
                    // the glow from inside: strongest under the middle, uneven from lobe to lobe; with inner, it draws back to the
                    // middle as the cap cools
                    var glow = o.inner
                        ? E * clamp((reach - e.d) / 0.45) * (0.45 + 0.55 * Math.Max(0, -e.up)) * e.q.gv * o.glow
                        : clamp((basev + 0.45) / 0.85) * o.glow * (0.4 + 0.35 * Math.Max(0, -e.up) + 0.4 * e.c) * e.q.gv;
                    lobe(p, e.x, e.y, e.r, FR, SM, fire, glow, fade * (0.82 + 0.18 * fire), e.z, (age > 0.72 ? 1 : 0) + (o.hollow && e.up < -0.35 ? 1 : 0), o.style);
                    if (fire > 0.25) p.glow(e.x, e.y, e.r * 1.25 + 2, FR[2], 0.07 * fire);
                }
                if (!drawn && mid != null) mid();
                var hotv = hot(t);
                if (hotv > 0) p.glow(S.x, S.y, span * 1.8 + 14, FR[3], 0.32 * hotv * o.glow);
                if (o.inner && E > 0.05) p.glow(S.x, S.y + S.tube * 0.3, span * (0.5 + 0.7 * E) + 8, FR[4], 0.22 * E * E);
            }
        }

        /// <summary>Column's options (JS defaults).</summary>
        public sealed class ColumnOpts
        {
            public double w = 7, foot = 16, speed = 70;
            public double[] size = { 5, 8 };
            public double n = 18, sway = 2.5, fade = 0.5;
            public int style = 0;
        }

        /// <summary>
        /// A rising column: lobes boil up a stem from the floor into whatever sits on top, wide at the foot, swaying,
        /// cooling from fire to smoke and dust. update(dt, top, feed): top is the y the stem rises to, feed 0..1 how
        /// strongly it's still being fed (new lobes stop when it's 0, and the stem breaks up from the bottom).
        /// draw(p, top, FR, SM, fire (0..1 heat at the foot), glow (0..1 under-light)).
        /// </summary>
        public sealed class Column
        {
            public sealed class Lobe
            {
                public double y, x, s, ph, a, v;
            }

            public readonly Rng R;
            public readonly ColumnOpts o;
            public double t, acc;
            public readonly List<Lobe> lobes = new List<Lobe>();

            public Column(Rng R, ColumnOpts o = null)
            {
                this.R = R;
                this.o = o ?? new ColumnOpts();
                t = 0;
                acc = 0;
            }

            public void spawn(double y) => lobes.Add(new Lobe { y = y, x = R.range(-1, 1), s = R.range(o.size[0], o.size[1]), ph = R.range(0, TAU), a = 0, v = R.range(0.8, 1.2) });

            public void update(double dt, double top, double feed)
            {
                var L = Math.Max(10, -top);
                t += dt;
                if (feed > 0)
                    for (acc += dt * feed * o.n * (o.speed / L); acc > 1; acc--) spawn(-1);
                for (var i = lobes.Count - 1; i >= 0; i--)
                {
                    var b = lobes[i];
                    var u = clamp(-b.y / L);
                    b.y -= o.speed * b.v * (0.45 + 0.55 * Math.Min(1, -b.y / 24)) * dt;
                    b.a = Math.Min(1, b.a + dt * 4);
                    if (b.y < top || (feed <= 0 && (b.a -= dt * (2 - u)) <= 0)) lobes.RemoveAt(i);
                }
            }

            public void draw(Painter p, double top, IReadOnlyList<int> FR, IReadOnlyList<int> SM, double fire, double glow)
            {
                var L = Math.Max(10, -top);
                // draw from the top down so the foot sits in front
                var list = sort(new List<Lobe>(lobes), (m, n2) => m.y - n2.y);
                foreach (var b in list)
                {
                    double u = clamp(-b.y / L), foot = pow(1 - u, 4), w = o.w + o.foot * foot;
                    var x = b.x * w * 0.45 + sin(t * 1.7 + b.ph + u * 3) * o.sway * u;
                    var r = b.s * (0.75 + 0.5 * foot + 0.35 * u) * Math.Min(1, b.a * 1.5);
                    var end = 1 - smooth(0.85, 1, u);
                    lobe(p, x, b.y - r * 0.3 * foot, r, FR, SM, clamp(fire * (1.1 - u * 0.9)), glow * smooth(0.55, 1, u), Math.Min(1, b.a) * end * 0.9, 0, u > 0.5 ? 0 : 1, o.style);
                }
            }
        }
    }
}
