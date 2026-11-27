// Shared by the ice effects: panes of ice that tumble and skid, polygon helpers, a character turned to ice,
// cracks that race through a shape. The crack walk and the faceted crystal shading are adapted from Sprite
// Fusion's open-source ice (https://www.spritefusion.com/pixel-art-vfx/ice), MIT License, Copyright (c) 2026 Hugo Duprez.
// All of it is ported.
// port-of: src/fx/ice/_lib.js@1a65e9d66a449ec346d2e8c2d36180e81d731f4b
using System;
using System.Collections.Generic;
using static PixelFx.Px;

namespace PixelFx.Effects
{
    /// <summary>
    /// A pane of ice (Panes.add): corners round (0, 0), where it is, how it moves, turns (a) and tumbles (f), how much
    /// light its face catches, how it lands (brittle: breaks on that many hard landings, 0 never; crumble: seconds it
    /// lies still before it crumbles, null never), and how it is drawn (solid: opaque, one tone 0..1 or shaded like a
    /// blade split along ridge, an angle). Set what you need; the rest keep the JS defaults.
    /// </summary>
    public sealed class Pane
    {
        public List<double[]> pts;
        public double x, y, vx, vy, a, va, f, vf, lit = 0.6, g = 1, drag = 0.3, bounce = 0.35;
        public bool rest;
        public int brittle;
        public double life = 1, max;
        public double? crumble, tone, ridge;
        public bool solid;
        public double restT;
        public int hits;
        /// <summary>Free for the effect (JS effects hang their own fields on a pane).</summary>
        public object data;

        public Pane copy() => (Pane)MemberwiseClone();
    }

    /// <summary>
    /// Panes of ice: flat polygons that fly, spin and tumble end over end (they squash as they turn edge-on and
    /// flash as they square up to the light), bounce on the floor, skid, settle and fade. Drawn as glass: a
    /// translucent face, edges lit where they face the light, a glint. update(dt); draw(p, C) with an ice ramp,
    /// dark to bright. onLand(q, x, y, speed) when one hits the floor hard, onCrumble(q) when one that lay still
    /// crumbles away, onSkid(q, x, y) while one slides along the floor.
    /// </summary>
    public sealed class Panes
    {
        private static readonly Func<double, double> NoGround = _ => double.PositiveInfinity;

        public readonly List<Pane> list = new List<Pane>();
        public Func<double, double> ground;
        public Action<Pane, double, double, double> onLand;
        public Action<Pane> onCrumble;
        public Action<Pane, double, double> onSkid;

        public Panes(Func<double, double> ground = null) => this.ground = ground ?? NoGround;

        /// <summary>Adds a copy of q (JS spreads it into a new record), with max = life.</summary>
        public void add(Pane q)
        {
            var c = q.copy();
            c.max = c.life;
            list.Add(c);
        }

        public int count => list.Count;

        /// <summary>The pane's corners as drawn: tumbled (squashed across its own width), turned and placed.</summary>
        public List<double[]> corners(Pane q)
        {
            double ca = cos(q.a), sa = sin(q.a), k = cos(q.f);
            var output = new List<double[]>(q.pts.Count);
            foreach (var pt in q.pts)
            {
                double x = pt[0], yy = pt[1] * k;
                output.Add(new[] { q.x + x * ca - yy * sa, q.y + x * sa + yy * ca });
            }
            return output;
        }

        public double seat(Pane q)
        {
            var low = double.NegativeInfinity;
            foreach (var c in corners(q)) low = Math.Max(low, c[1]);
            return low;
        }

        public void update(double dt)
        {
            for (var i = list.Count - 1; i >= 0; i--)
            {
                var q = list[i];
                if ((q.life -= dt) <= 0)
                {
                    list.RemoveAt(i);
                    continue;
                }
                var floor = ground(q.x) - 0.5;
                if (q.rest && q.crumble.HasValue && (q.restT += dt) > q.crumble.Value)
                {
                    onCrumble?.Invoke(q);
                    list.RemoveAt(i);
                    continue;
                }
                if (q.rest)
                {
                    // skidding: friction slows the slide and the spin, the pane stays seated on the floor
                    if (Math.Abs(q.vx) > 8) onSkid?.Invoke(q, q.x, floor + 0.5);
                    q.x += q.vx * dt;
                    q.vx -= q.vx * 7 * dt;
                    q.a += q.va * dt;
                    q.va -= q.va * 9 * dt;
                    q.vf -= q.vf * 9 * dt;
                    q.f += q.vf * dt;
                    q.y -= seat(q) - floor;
                    continue;
                }
                q.vy += GRAVITY * q.g * dt;
                q.vx -= q.vx * q.drag * dt;
                q.vy -= q.vy * q.drag * dt;
                q.x += q.vx * dt;
                q.y += q.vy * dt;
                q.a += q.va * dt;
                q.f += q.vf * dt;
                var low = seat(q);
                if (q.g <= 0 || low < floor || q.vy <= 0) continue;
                q.y -= low - floor;
                if (q.vy > 70)
                {
                    q.hits++;
                    onLand?.Invoke(q, q.x, floor + 0.5, q.vy);
                }
                if (q.brittle != 0 && q.vy > 70 && q.hits >= q.brittle)
                {
                    list.RemoveAt(i);
                    continue;
                }
                if (q.vy > 70 && q.bounce > 0)
                {
                    q.vy = -q.vy * q.bounce;
                    q.vx *= 0.75;
                    q.va *= 0.6;
                    q.vf *= 0.5;
                }
                else
                {
                    q.rest = true;
                    q.vy = 0;
                }
            }
        }

        public void draw(Painter p, IReadOnlyList<int> C)
        {
            var n = C.Count;
            foreach (var q in list)
            {
                var a = Math.Min(1, q.life / 0.35);
                var pts = corners(q);
                double k = cos(q.f), face = Math.Abs(k);
                // the face: glassy, brighter the more it faces us and the more light it catches; it flashes as it squares up
                var lv = q.lit * (0.35 + 0.65 * face);
                var flash = face > 0.97 && !q.rest;
                if (face > 0.25)
                {
                    if (q.solid && q.tone.HasValue)
                    {
                        // a chunk of one face: its tone, brighter as it squares up to the light
                        p.poly(pts, flash ? C[n - 1] : C[(int)clamp(round(1 + q.tone.Value * 5 * (0.6 + 0.4 * face)), 1, n - 2)], a);
                    }
                    else if (q.solid)
                    {
                        // shaded like the blade it broke from: a lit side, a pale ridge, a deep side
                        double rr = q.ridge ?? -Math.PI / 2, cr = cos(rr), sr = sin(rr), ca = cos(q.a), sa = sin(q.a);
                        double rx = cr * ca - sr * k * sa, ry = cr * sa + sr * k * ca;
                        double nx = -ry, ny = rx;
                        if (nx * -0.55 + ny * -0.84 < 0)
                        {
                            nx = -nx;
                            ny = -ny;
                        }
                        int lit = flash ? C[n - 1] : C[(int)clamp(round(3 + lv * 3), 3, n - 2)], deep = C[(int)clamp(round(1 + lv * 2), 1, 3)];
                        p.poly(pts, colorFn((x, y) =>
                        {
                            var d = (x - q.x) * nx + (y - q.y) * ny;
                            return d > 0.6 ? lit : d > -0.6 ? C[n - 2] : deep;
                        }), a);
                    }
                    else IceLib.glassPoly(p, pts, flash ? C[n - 1] : C[(int)clamp(round(3 + lv * 3), 3, n - 2)], (0.3 + 0.35 * lv + (flash ? 0.3 : 0)) * a);
                }
                double cx = 0, cy = 0;
                var top = 0;
                foreach (var pt in pts)
                {
                    cx += pt[0];
                    cy += pt[1];
                }
                cx /= pts.Count;
                cy /= pts.Count;
                // edges: lit where they face the light (up and left), cool where they face away
                for (var i = 0; i < pts.Count; i++)
                {
                    double x0 = pts[i][0], y0 = pts[i][1], x1 = pts[(i + 1) % pts.Count][0], y1 = pts[(i + 1) % pts.Count][1];
                    double nx = y1 - y0, ny = x0 - x1;
                    if (nx * ((x0 + x1) / 2 - cx) + ny * ((y0 + y1) / 2 - cy) < 0)
                    {
                        nx = -nx;
                        ny = -ny;
                    }
                    double l = orOne(hypot(nx, ny)), lit = (-nx * 0.55 - ny * 0.84) / l;
                    p.line(x0, y0, x1, y1, face < 0.25 || lit > 0.35 ? C[n - 1] : lit > -0.25 ? C[n - 2] : q.solid ? C[1] : C[Math.Max(2, n - 4)], a);
                    if (pts[i][1] < pts[top][1]) top = i;
                }
                if (face > 0.7) p.dot(pts[top][0], pts[top][1], WHITE, a);
                p.glow(cx, cy, 5, C[n - 3], (flash ? 0.5 : 0.14) * a);
            }
        }
    }

    /// <summary>blade()'s options (JS { a, white, glint, jag, dim }).</summary>
    public sealed class BladeOpts
    {
        public double a = 1;
        public bool white;
        public double glint = -1, jag = -1;
        public int dim;
    }

    /// <summary>A snowflake design (flakeDesign): side branches [where, length], a plate round the heart, forked tips.</summary>
    public sealed class FlakeDesign
    {
        public List<double[]> branches;
        public bool plate, fork;
    }

    /// <summary>fractures()'s options (JS { step, len, fork, a0, spread }; null: left out).</summary>
    public sealed class FractureOpts
    {
        public double[] step;
        public int? len;
        public double? fork, a0, spread;
    }

    /// <summary>drawFractures()'s options (JS { ox, oy, hot, a }).</summary>
    public sealed class DrawFractureOpts
    {
        public double ox, oy, a = 1;
        public bool hot = true;
    }

    public static class IceLib
    {
        /// <summary>Is (x, y) inside the polygon pts [[x, y], ...]? (even-odd rule)</summary>
        public static bool inPoly(IReadOnlyList<double[]> pts, double x, double y)
        {
            var inside = false;
            for (int i = 0, j = pts.Count - 1; i < pts.Count; j = i++)
            {
                double xi = pts[i][0], yi = pts[i][1], xj = pts[j][0], yj = pts[j][1];
                if ((yi > y) != (yj > y) && x < ((xj - xi) * (y - yi)) / (yj - yi) + xi) inside = !inside;
            }
            return inside;
        }

        /// <summary>A polygon's centroid and area.</summary>
        public static (double x, double y, double area) centroid(IReadOnlyList<double[]> pts)
        {
            double a = 0, cx = 0, cy = 0;
            for (int i = 0, j = pts.Count - 1; i < pts.Count; j = i++)
            {
                double x0 = pts[j][0], y0 = pts[j][1], x1 = pts[i][0], y1 = pts[i][1], k = x0 * y1 - x1 * y0;
                a += k;
                cx += (x0 + x1) * k;
                cy += (y0 + y1) * k;
            }
            if (Math.Abs(a) < 1e-6)
            {
                var n = pts.Count;
                double sx = 0, sy = 0;
                foreach (var q in pts) sx += q[0];
                foreach (var q in pts) sy += q[1];
                return (sx / n, sy / n, 0);
            }
            return (cx / (3 * a), cy / (3 * a), Math.Abs(a) / 2);
        }

        /// <summary>Cut a polygon along the line through (x, y) at angle a: the pieces with three corners or more.</summary>
        public static List<List<double[]>> splitPoly(IReadOnlyList<double[]> pts, double x, double y, double a)
        {
            double nx = -sin(a), ny = cos(a);
            double side(double[] q) => (q[0] - x) * nx + (q[1] - y) * ny;
            List<double[]> L = new List<double[]>(), Rt = new List<double[]>();
            for (var i = 0; i < pts.Count; i++)
            {
                double[] p = pts[i], q = pts[(i + 1) % pts.Count];
                double sp = side(p), sq = side(q);
                (sp >= 0 ? L : Rt).Add(p);
                if ((sp >= 0) != (sq >= 0))
                {
                    var u = sp / (sp - sq);
                    var m = new[] { p[0] + (q[0] - p[0]) * u, p[1] + (q[1] - p[1]) * u };
                    L.Add(m);
                    Rt.Add(m);
                }
            }
            var output = new List<List<double[]>>();
            if (L.Count >= 3) output.Add(L);
            if (Rt.Count >= 3) output.Add(Rt);
            return output;
        }

        /// <summary>A color turned to ice: its brightness picks a step of the ice ramp C (dark to bright), never the darkest.</summary>
        public static int iceOf(int c, IReadOnlyList<int> C)
        {
            var n = C.Count;
            var l = luma(c);
            return C[(int)clamp(round(((l < 0.12 ? 2 : 2 + l * 5.2) * (n - 1)) / 7), 1, n - 1)];
        }

        /// <summary>Fill a polygon with translucent color (true blending, no dither): glass, ice, light.</summary>
        public static void glassPoly(Painter p, IReadOnlyList<double[]> pts, int c, double a)
        {
            double x0 = double.PositiveInfinity, y0 = double.PositiveInfinity, x1 = double.NegativeInfinity, y1 = double.NegativeInfinity;
            foreach (var pt in pts)
            {
                x0 = Math.Min(x0, pt[0]);
                x1 = Math.Max(x1, pt[0]);
                y0 = Math.Min(y0, pt[1]);
                y1 = Math.Max(y1, pt[1]);
            }
            for (var y = Math.Floor(y0); y <= Math.Ceiling(y1); y++)
                for (var x = Math.Floor(x0); x <= Math.Ceiling(x1); x++)
                    if (inPoly(pts, x + 0.5, y + 0.5)) p.blend(x, y, c, a);
        }

        private static readonly BladeOpts NoBlade = new BladeOpts();

        /// <summary>
        /// A jagged ice blade standing on its base (bx, by), tip at (tx, ty), w wide at the base. Shaded in an ice ramp
        /// C (dark to bright, 8 steps): a lit facet on the left with a pale edge, a bright ridge, a deep facet on the
        /// right, a white tip, a dark rim, and a notch cut into one side so it reads as a shard, not a cone.
        /// opts: { a (alpha), white (flash it white), glint (0..1: a highlight across it at that height, or -1),
        /// jag (0..1: where the notch starts, or -1), dim (steps darker, for back rows) }.
        /// </summary>
        public static void blade(Painter p, double bx, double by, double tx, double ty, double w, IReadOnlyList<int> C, BladeOpts opts = null)
        {
            opts ??= NoBlade;
            double dx = tx - bx, dy = ty - by, L = hypot(dx, dy);
            if (L < 1.5 || w < 0.5) return;
            double ux = dx / L, uy = dy / L, nx = -uy, ny = ux, a = opts.a, jag = opts.jag, glint = opts.glint;
            var dim = opts.dim;
            int K(int i) => C[(int)clamp(i - dim, 0, C.Count - 1)];
            var hw = w / 2;
            // half widths on the left (lit) and right (shadow) sides at height u; the notch steps the right side in
            double left(double u) => hw * (1 - u) + 0.35;
            double right(double u) => hw * (1 - u) * (jag >= 0 && u > jag ? 0.55 : 1) + 0.35;
            double ridge(double u) => -w * 0.12 * (1 - u);
            var pad = hw + 2;
            p.shade(Math.Min(bx, tx) - pad, Math.Min(by, ty) - pad, Math.Max(bx, tx) + pad, Math.Max(by, ty), (x, y, o) =>
            {
                double rx = x - bx, ry = y - by, u = (rx * ux + ry * uy) / L, s = rx * nx + ry * ny;
                if (u < 0) return 0;
                double l = left(Math.Min(u, 1)), r = right(Math.Min(u, 1));
                if (u > 1 || s < -l || s > r)
                {
                    // a dark rim just outside the blade
                    double over = u > 1 ? (u - 1) * L : 0, outv = Math.Max(over, s < -l ? -l - s : s - r);
                    if (outv < 1 && u < 1 + 1 / L)
                    {
                        o.c = K(0);
                        o.a = a;
                    }
                    return 0;
                }
                o.a = a;
                if (opts.white) return o.c = WHITE;
                var rd = ridge(u);
                int c;
                if (u > 0.88) c = WHITE;
                else if (Math.Abs(s - rd) < 0.55) c = K(6);
                else if (s < rd) c = s + l < 1 ? K(6) : (s + l) / Math.Max(1, rd + l) > 0.55 ? K(5) : K(4);
                else c = r - s < 1.1 ? K(1) : (s - rd) / Math.Max(1, r - rd) > 0.5 ? K(2) : K(3);
                // the notch's ledge catches light; a little glitter in the lit facet
                if (jag >= 0 && Math.Abs(u - jag) * L < 0.8 && s > rd) c = K(6);
                else if (s < rd && c != K(6) && (i32(Math.Floor(x) * 73856093) ^ i32(Math.Floor(y) * 19349663)) % 997 < 30) c = K(7);
                if (glint >= 0 && s <= rd + 0.6)
                {
                    var g = Math.Abs(u - glint) * L;
                    if (g < 0.8) c = WHITE;
                    else if (g < 1.8) c = K(6);
                }
                o.c = c;
                return 0;
            });
        }

        /// <summary>
        /// A snowflake design, seeded: pairs of side branches along each arm ([where 0..1, length 0..1 of the arm]),
        /// maybe a hexagonal plate round the heart, maybe forked tips.
        /// </summary>
        public static FlakeDesign flakeDesign(Rng R)
        {
            var n = R.Int(1, 3);
            var branches = new List<double[]>();
            for (var i = 0; i < n; i++) branches.Add(new[] { 0.38 + (0.4 * (i + R.range(0.2, 0.8))) / n, R.range(0.24, 0.36) * (1 - i * 0.15) });
            return new FlakeDesign { branches = branches, plate = R.chance(0.45), fork = R.chance(0.45) };
        }

        private static readonly double[][] POSE1 = { new double[] { 1, 0 }, new double[] { -1, 0 }, new double[] { 0, 1 }, new double[] { 0, -1 } };
        private static readonly double[][] POSE0 = { new double[] { 1, 1 }, new double[] { -1, -1 }, new double[] { 1, -1 }, new double[] { -1, 1 } };
        private static readonly int[] SIDES = { -1, 1 };
        private static readonly List<double[]> MIDDLING = new List<double[]> { new[] { 0.58, 0.36 } };

        /// <summary>
        /// A six-armed snowflake of radius r turned by rot, crisp 1 px lines: pale arms, side branches at 60 degrees,
        /// a plate or forked tips by design, a white heart, light. hot (0..1) makes it twinkle white.
        /// </summary>
        public static void snowflake(Painter p, double x, double y, double r, double rot, FlakeDesign d, IReadOnlyList<int> C, double a = 1, double hot = 0)
        {
            var n = C.Count;
            rot = round(rot / (Math.PI / 18)) * (Math.PI / 18); // turn in 10 degree ticks, like sprite frames
            if (r < 1.2)
            {
                p.dot(x, y, WHITE, a);
                return;
            }
            if (r < 2.6)
            {
                // too small for branches: a six-point star that flips between two poses as it turns
                var pose = Math.Floor(((rot % (Math.PI / 3)) + Math.PI / 3) / (Math.PI / 6)) % 2;
                foreach (var dd in pose != 0 ? POSE1 : POSE0) p.dot(x + dd[0], y + dd[1], hot > 0.5 ? WHITE : C[n - 3], a);
                p.dot(x, y, WHITE, a);
                p.glow(x, y, 4, C[n - 3], 0.2 * a);
                return;
            }
            // detail by size: a bare star when small, one pair of branches when middling, the full design when big
            int arm = hot > 0.5 ? WHITE : C[n - 2], br = hot > 0.5 ? C[n - 2] : C[n - 3];
            var big = r >= 7;
            IReadOnlyList<double[]> branches = r < 4 ? new List<double[]>() : big ? d.branches.GetRange(0, Math.Min(2, d.branches.Count)) : MIDDLING;
            for (var k = 0; k < 6; k++)
            {
                double g = rot + (k * TAU) / 6, ca = cos(g), sa = sin(g);
                p.line(x, y, x + ca * r, y + sa * r, arm, a);
                foreach (var b in branches)
                {
                    double u = b[0], l = b[1], bx = x + ca * r * u, by = y + sa * r * u, bl = Math.Max(1, r * l);
                    foreach (var s in SIDES) p.line(bx, by, bx + cos(g + (s * Math.PI) / 3) * bl, by + sin(g + (s * Math.PI) / 3) * bl, br, a);
                }
                if (d.fork && big && !d.plate)
                    foreach (var s in SIDES) p.dot(x + ca * r + cos(g + s * 0.9) * 1.2, y + sa * r + sin(g + s * 0.9) * 1.2, br, a);
                p.dot(x + ca * r, y + sa * r, WHITE, a);
            }
            if (d.plate && big)
            {
                var q = r * 0.34;
                for (var k = 0; k < 6; k++)
                {
                    double g0 = rot + Math.PI / 6 + (k * TAU) / 6, g1 = g0 + TAU / 6;
                    p.line(x + cos(g0) * q, y + sin(g0) * q, x + cos(g1) * q, y + sin(g1) * q, C[n - 3], a);
                }
            }
            p.px(x, y, WHITE);
            p.glow(x, y, 3 + r * 1.2, C[n - 4], (0.14 + 0.35 * hot) * a);
            if (hot > 0.3) p.glow(x, y, 2 + r * 0.5, WHITE, 0.3 * hot * a);
        }

        /// <summary>Nothing outlives the effect: trims the life of every particle, bit and pane that would last past D.</summary>
        public static void endBy(double t, double D, params object[] systems)
        {
            var left = Math.Max(0.001, D - 0.05 - t);
            foreach (var sys in systems)
            {
                if (sys is Particles ps)
                {
                    foreach (var q in ps.list)
                        if (q.life > left) q.life = left;
                }
                else if (sys is Bits bs)
                {
                    foreach (var q in bs.list)
                        if (q.life > left) q.life = left;
                }
                else if (sys is Panes pn)
                {
                    foreach (var q in pn.list)
                        if (q.life > left) q.life = left;
                }
            }
        }

        private static readonly FractureOpts NoFracture = new FractureOpts();
        private static readonly double[] STEP = { 1.6, 2.6 };

        /// <summary>
        /// Cracks racing out from (x, y) through a shape: n jagged lines that wander, fork now and then and stop at
        /// the shape's edge (inside(x, y) says what's in it). Each point carries its distance from the start along the
        /// crack, so drawFractures can grow them at a speed. Returns polylines [[x, y, d], ...].
        /// </summary>
        public static List<List<double[]>> fractures(Rng R, Func<double, double, bool> inside, double x, double y, int n, FractureOpts opts = null)
        {
            opts ??= NoFracture;
            var output = new List<List<double[]>>();
            var step = opts.step ?? STEP;
            var len = opts.len ?? 18;
            var fork = opts.fork ?? 0.16;
            var a0 = opts.a0 ?? R.range(0, TAU);
            var spread = opts.spread ?? TAU;
            void walk(double wx, double wy, double d, double a, int wlen, int depth)
            {
                var pts = new List<double[]> { new[] { wx, wy, d } };
                for (var s = 0; s < wlen; s++)
                {
                    a += R.range(-0.55, 0.55);
                    var st = R.range(step[0], step[1]);
                    double nx = wx + cos(a) * st, ny = wy + sin(a) * st;
                    if (!inside(nx, ny)) break;
                    wx = nx;
                    wy = ny;
                    d += st;
                    pts.Add(new[] { wx, wy, d });
                    if (depth < 2 && pts.Count > 2 && R.chance(fork)) walk(wx, wy, d, a + R.sign() * R.range(0.6, 1.2), (int)Math.Ceiling(wlen * 0.5), depth + 1);
                }
                if (pts.Count > 1) output.Add(pts);
            }
            for (var i = 0; i < n; i++) walk(x, y, 0, a0 + ((double)i / n) * spread + R.range(-0.3, 0.3) * Math.Min(1, spread / TAU), len, 0);
            return output;
        }

        private static readonly DrawFractureOpts NoDrawFracture = new DrawFractureOpts();

        /// <summary>
        /// Draw cracks grown out to distance `reach` from their start: a bright line over a dark one a pixel lower (an
        /// engraved fracture), a white-hot tip while they run, light leaking out along them. ox, oy shift them.
        /// </summary>
        public static void drawFractures(Painter p, List<List<double[]>> cracks, double reach, IReadOnlyList<int> C, DrawFractureOpts opts = null)
        {
            opts ??= NoDrawFracture;
            var n = C.Count;
            double ox = opts.ox, oy = opts.oy, a = opts.a;
            var hot = opts.hot;
            bool seg(List<double[]> pts, int i, out double sx0, out double sy0, out double sx1, out double sy1, out bool tipNear)
            {
                double x0 = pts[i - 1][0], y0 = pts[i - 1][1], d0 = pts[i - 1][2], x1 = pts[i][0], y1 = pts[i][1], d1 = pts[i][2];
                sx0 = sy0 = sx1 = sy1 = 0;
                tipNear = false;
                if (d0 >= reach) return false;
                var u = Math.Min(1, (reach - d0) / Math.Max(0.01, d1 - d0));
                sx0 = x0 + ox;
                sy0 = y0 + oy;
                sx1 = x0 + ox + (x1 - x0) * u;
                sy1 = y0 + oy + (y1 - y0) * u;
                tipNear = reach - d1 < 3;
                return true;
            }
            foreach (var pts in cracks)
                for (var i = 1; i < pts.Count; i++)
                {
                    if (!seg(pts, i, out var x0, out var y0, out var x1, out var y1, out _)) break;
                    p.line(x0, y0 + 1, x1, y1 + 1, C[Math.Min(2, n - 1)], a);
                }
            foreach (var pts in cracks)
                for (var i = 1; i < pts.Count; i++)
                {
                    if (!seg(pts, i, out var x0, out var y0, out var x1, out var y1, out var near)) break;
                    var tip = hot && near;
                    p.line(x0, y0, x1, y1, tip ? WHITE : C[n - 2], a);
                    if (tip) p.glow(x1, y1, 5, C[n - 3], 0.5 * a);
                    else if (i % 2 != 0) p.glow(x1, y1, 3, C[n - 3], 0.18 * a);
                }
        }
    }
}
