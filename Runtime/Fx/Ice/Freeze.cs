// The crack-and-burst recipe (cracks walking out from a point, a white frame, the ice flung apart as shards
// with ice dust and glints) is adapted from Sprite Fusion's open-source ice
// (https://www.spritefusion.com/pixel-art-vfx/ice), MIT License, Copyright (c) 2026 Hugo Duprez.
// JS keeps the facets in module scope and fills in their looks in create(); here every instance has its own.
// port-of: src/fx/ice/freeze.js@471f08c7fcdb2f031927a0456498f543d2d64fbe
using System;
using System.Collections.Generic;
using static PixelFx.Px;
using static PixelFx.Effects.IceLib;

namespace PixelFx.Effects
{
    public sealed class Freeze : Effect
    {
        public const string ID = "ice/freeze";

        private static readonly Meta META = new Meta
        {
            name = "Freeze",
            desc = "Frost races in and climbs the character, turning it to ice; a faceted block crystallizes round it pane by pane, glints, cracks and bursts, and the character thaws free.",
            tags = new[] { "ice", "freeze", "frozen", "status", "crowd-control", "one-shot" },
            size = new double[] { 176, 128 },
            origin = new double[] { 88, 108 },
            duration = 4,
            loop = false,
            fps = 30,
            bg = "ground",
            actor = 2,
            options = new Opts { ["palette"] = new[] { "#151a3d", "#212f6b", "#2c58aa", "#3a8bd8", "#62c8f4", "#a6ecff", "#dcfbff", "#ffffff" }, ["seed"] = 5.0 },
        };

        public override Meta meta => META;

        private static readonly Pose FEAR = Pose.of("turn", 0.9, "lean", -2, "crouch", 2, "fx", -8, "fy", -31, "bx", 9, "by", -31, "ffx", -3, "fbx", 4);
        private static readonly Pose FREE = Pose.of("turn", 1, "crouch", 5, "fx", -12, "fy", -18, "bx", 12, "by", -18, "ffx", -5, "fbx", 6);
        private static readonly Act ACT = new Act
        {
            onBody = true,
            poses = new List<Key>
            {
                new Key(-0.2, READY),
                new Key(0.05, READY),
                new Key(0.16, FEAR, "snap"),
                new Key(0.3, FEAR.with(Pose.of("lean", -1, "fx", -10, "fy", -34))),
                new Key(0.45, FEAR.with(Pose.of("lean", -3, "bx", 11, "by", -34, "fx", -7, "fy", -29))),
                new Key(0.62, FEAR),
                new Key(2.52, FEAR),
                new Key(2.54, FREE, "snap"),
                new Key(2.9, FREE.with(Pose.of("crouch", 4))),
                new Key(3.1, FREE.with(Pose.of("crouch", 3, "lean", 1))),
                new Key(3.3, FREE.with(Pose.of("crouch", 3, "lean", -1))),
                new Key(4, READY),
            },
            hits = new List<Hit> { new Hit { t = 0.62, stop = 0.03, shake = 0.08, amp = 1 }, new Hit { t = 2.52, stop = 0.05, shake = 0.2, amp = 2 } },
        };

        public override Act act => ACT;

        private const double SNAP = 0.16; // frost lines race in along the floor to the feet
        private static readonly double[] CLIMB = { 0.14, 0.62 }; // and climb the character
        private const double SEAL = 0.6; // the block crystallizes, pane by pane
        private static readonly double[] SWEEPS = { 1.12, 1.82 }; // light slides across the faces while it holds
        private const double CRACK = 2.2, CRACK2 = 2.34, FLASH = 2.46, BURST = 2.52, THAW = 0.36;
        private static readonly double[] MELT = { 2.95, 3.7 }; // the floor frost goes
        private const double REACH = 38;
        private static readonly double[] CORE = { 0, -21 };
        private const int X0 = -18, X1 = 18, Y0 = -53, Y1 = 0, BW = X1 - X0;
        private static readonly int[][] NEIGH = { new[] { 1, 0 }, new[] { -1, 0 }, new[] { 0, -1 }, new[] { 0, 1 } };
        private static readonly int[] SIDES = { -1, 1 };

        // the block: a crown of three crystal points over straight sides, eleven corners round the character and
        // eight inside, cut into thirteen panes. Each pane: its corners, how much light it catches (0 shadow .. 1 lit)
        // and when it crystallizes after SEAL (from the floor up).
        private static readonly string[] VNAMES = { "l0", "l1", "l2", "p1", "n1", "p2", "n2", "p3", "r2", "r1", "r0", "i0", "i1", "i2", "i3", "i4", "i5", "i6", "i7" };
        private static readonly double[][] VPTS =
        {
            new double[] { -15, 0 }, new double[] { -17, -10 }, new double[] { -17, -31 }, new double[] { -12, -45 }, new double[] { -6, -42 }, new double[] { 0, -52 }, new double[] { 6, -43 }, new double[] { 12, -47 }, new double[] { 17, -30 }, new double[] { 16, -9 }, new double[] { 14, 0 },
            new double[] { -6, -36 }, new double[] { 6, -35 }, new double[] { -9, -21 }, new double[] { 3, -25 }, new double[] { 9, -13 }, new double[] { -5, -8 }, new double[] { 2, 0 }, new double[] { 0, -40 },
        };
        private static readonly (string k, double lit, double at)[] FACET_SPECS =
        {
            ("l0 l1 i5 i6", 0.62, 0), ("i5 i4 i6", 0.42, 0.03), ("i4 r2 r1 r0 i6", 0.2, 0.05), ("l1 l2 i2 i5", 0.74, 0.08), ("i2 i3 i4 i5", 0.5, 0.1),
            ("i1 r2 i4 i3", 0.28, 0.13), ("l2 i0 i2", 0.7, 0.15), ("i0 i1 i3 i2", 0.58, 0.18), ("n1 i7 n2 i1 i0", 0.52, 0.2), ("i1 n2 p3 r2", 0.4, 0.23),
            ("l2 p1 n1 i0", 0.88, 0.25), ("p2 n2 i7", 0.66, 0.28), ("n1 p2 i7", 1, 0.31),
        };
        private static double[] V(string name) => VPTS[Array.IndexOf(VNAMES, name)];
        private static readonly List<double[]> OUTLINE = names("l0 l1 l2 p1 n1 p2 n2 p3 r2 r1 r0");

        private static List<double[]> names(string k)
        {
            var l = new List<double[]>();
            foreach (var v in k.Split(' ')) l.Add(V(v));
            return l;
        }

        private sealed class Facet
        {
            public List<double[]> pts;
            public double lit, at;
            public int i;
            public (double x, double y, double area) c;
            public int tint;
            public double alpha, d, len, g;
        }

        private sealed class Edge
        {
            public double[] a, b;
            public List<Facet> fs = new List<Facet>();
            public bool outer, floor;
            public double lit, at;
        }

        private sealed class Feather
        {
            public double x, y, dx, dy, L, at;
        }

        // frost on the floor: a crust on the floor line, rime ferns standing up from it, a cold bloom under the surface
        private static void floorFrost(Painter p, int[] C, double t, double outv)
        {
            for (var x = -REACH; x <= REACH; x++)
            {
                double d = Math.Abs(x + 0.5) / REACH, arrive = SNAP * (1 - d), age = t - arrive;
                if (age < 0) continue;
                double a = outv * clamp((1.12 - d) / 0.2), g = smooth(0, 0.4, age), h = rand(x, 31), s = x < 0 ? -1 : 1;
                if (a <= 0) continue;
                p.dot(x, 0, age < 0.05 || h < 0.3 ? WHITE : C[6], a);
                if (h < 0.55)
                {
                    var L = round(g * (1 + rand(x, 7) * 3.4) * (1 - d * 0.55));
                    for (var j = 1; j <= L; j++) p.dot(x, -j, j == L ? WHITE : C[5], a);
                    if (L >= 2) p.dot(x + s, -L + 1, C[6], a);
                    if (L >= 4) p.dot(x - s, -L + 2, C[5], a);
                }
                var D = g * (2 + rand(x, 11) * 4) * (1 - d * 0.5);
                for (var j = 1; j <= D; j++) p.dot(x, j, rand(x * 13 + j, 5) < 0.07 ? WHITE : j < 2 ? C[5] : j < 4 ? C[4] : C[3], a * (1.05 - j / (D + 1)));
            }
        }

        private int[] C;
        private Rng R;
        private Actor A;
        private int W, H;
        private Particles ps;
        private Bits bits;
        private Lights lights;
        private Panes panes;
        private int[] ice;
        private float[] reach;
        private List<int> order;
        private readonly List<Feather> feathers = new List<Feather>();
        private Facet[] FACETS;
        private sbyte[] fid;
        private readonly List<Edge> EDGES = new List<Edge>();
        private List<List<double[]>> cracks, cracks2;
        private double t;
        private int formed, struck;
        private bool sealed_, burst, white;

        private bool inBlock(double x, double y) => inPoly(OUTLINE, x, y);
        private int at(int x, int y) => x < X0 || x >= X1 || y < Y0 || y >= Y1 ? -1 : fid[(y - Y0) * BW + (x - X0)];

        public override void create(Opts o)
        {
            C = fit(o.colors("palette"), 8);
            var seed = o.num("seed");
            R = new Rng(seed);
            A = o.get("actor") as Actor;
            Func<double, double> floor = _ => 0;
            ps = new Particles(new ParticlesOpts { rng = R, ground = floor, sparks = new[] { C[7], C[6], C[5], C[4] }, haze = C[5] });
            bits = new Bits(floor);
            lights = new Lights();
            panes = new Panes(floor)
            {
                onLand = (q, x, y, v) =>
                {
                    // a pane that lands breaks into splinters that skip along the floor, with a puff of ice dust and a glint
                    for (var i = 0; i < 3; i++) bits.add(new Bit { kind = B.SHARD, x = x + R.range(-2, 2), y = y - 1, vx = q.vx * 0.6 + R.range(-50, 50), vy = -R.range(30, 100), g = 0.8, drag = 0.6, bounce = 0.35, life = R.range(0.4, 0.8), a = R.range(0, TAU), va = R.range(-18, 18), s = R.range(1.2, 2.4), c = C[R.Int(5, 7)] });
                    ps.spawn(P.VAPOUR, x, y - 1, R.range(-25, 25), -R.range(2, 10), R.range(0.4, 0.7), C[6], R.range(1.4, 2.4));
                    if (R.chance(0.4)) ps.spawn(P.STAR, x, y - 2, 0, -6, R.range(0.2, 0.4), WHITE, R.range(0.8, 1.6));
                },
            };

            // ---- the character: each pixel's frozen color and when the frost reaches it. A randomized flood up from the
            // feet, quicker round the outline, so the front creeps up the edges first in ragged fingers.
            W = (int)A.w;
            H = (int)A.h;
            var N = W * H;
            bool on(int x, int y) => x >= 0 && y >= 0 && x < W && y < H && A.mask.data[y * W + x] > 0;
            var dist = new float[N];
            for (var i = 0; i < N; i++) dist[i] = float.PositiveInfinity;
            ice = new int[N];
            var rim = new byte[N];
            var open = new List<int>();
            for (var y = 0; y < H; y++)
                for (var x = 0; x < W; x++)
                {
                    if (!on(x, y)) continue;
                    var i = y * W + x;
                    rim[i] = (byte)(!on(x - 1, y) || !on(x + 1, y) || !on(x, y - 1) ? 1 : 0);
                    var up = !on(x - 1, y) || !on(x, y - 1);
                    ice[i] = mix(up ? C[Math.Min(7, Array.IndexOf(C, iceOf(A.pixels[i], C)) + 1)] : iceOf(A.pixels[i], C), C[6], 0.2);
                    if (y == H - 1 || !on(x, y + 1))
                        if (y >= H - 4)
                        {
                            dist[i] = (float)R.range(0, 1.5);
                            open.Add(i);
                        }
                }
            var done = new byte[N];
            while (open.Count > 0)
            {
                var bi = 0;
                for (var j = 1; j < open.Count; j++)
                    if (dist[open[j]] < dist[open[bi]]) bi = j;
                var i = open[bi];
                open[bi] = open[open.Count - 1];
                open.RemoveAt(open.Count - 1);
                if (done[i] != 0) continue;
                done[i] = 1;
                int x = i % W, y = i / W;
                foreach (var dd in NEIGH)
                {
                    int nx = x + dd[0], ny = y + dd[1];
                    if (!on(nx, ny)) continue;
                    var j = ny * W + nx;
                    var w = (rim[j] != 0 ? 0.55 : 1) * (dd[1] < 0 ? 1 : 1.3) + R.range(0, 1.5);
                    if (dist[i] + w < dist[j])
                    {
                        dist[j] = (float)(dist[i] + w);
                        open.Add(j);
                    }
                }
            }
            double maxD = 0;
            for (var i = 0; i < N; i++)
                if (dist[i] < float.PositiveInfinity) maxD = Math.Max(maxD, dist[i]);
            reach = new float[N];
            order = new List<int>();
            for (var i = 0; i < N; i++)
                if (dist[i] < float.PositiveInfinity)
                {
                    reach[i] = (float)(CLIMB[0] + (CLIMB[1] - CLIMB[0]) * pow(dist[i] / maxD, 0.85));
                    order.Add(i);
                }
            var rc = reach;
            order = sort(order, (a, b) => (double)rc[a] - rc[b]);
            // rime feathers: little ticks of frost standing out from the outline once the frost has passed
            feathers.Clear();
            foreach (var i in order)
            {
                int x = i % W, y = i / W;
                if (rim[i] == 0 || rand(i, seed, 3) > 0.42 || y > H - 3) continue;
                double dx = !on(x - 1, y) ? -1 : !on(x + 1, y) ? 1 : rand(i, 9) < 0.5 ? -1 : 1, dy = !on(x, y - 1) ? -1 : rand(i, 4) < 0.5 ? -1 : 0;
                feathers.Add(new Feather { x = A.x + x + dx, y = A.y + y + dy, dx = dx, dy = dy, L = 1 + Math.Floor(rand(i, 7) * 2.6), at = reach[i] + 0.04 });
            }

            // ---- the block: which pane every pixel belongs to, the panes' looks, the edges they share
            FACETS = new Facet[FACET_SPECS.Length];
            for (var i = 0; i < FACET_SPECS.Length; i++) FACETS[i] = new Facet { pts = names(FACET_SPECS[i].k), lit = FACET_SPECS[i].lit, at = SEAL + FACET_SPECS[i].at, i = i };
            fid = new sbyte[BW * (Y1 - Y0)];
            for (var i = 0; i < fid.Length; i++) fid[i] = -1;
            for (var y = Y0; y < Y1; y++)
                for (var x = X0; x < X1; x++)
                {
                    if (!inBlock(x + 0.5, y + 0.5)) continue;
                    var f = -1;
                    for (var k = 0; k < FACETS.Length; k++)
                        if (inPoly(FACETS[k].pts, x + 0.5, y + 0.5))
                        {
                            f = k;
                            break;
                        }
                    if (f < 0)
                    {
                        f = 0;
                        for (var k = 0; k < FACETS.Length; k++)
                        {
                            var ck = centroid(FACETS[k].pts);
                            var cb = centroid(FACETS[f].pts);
                            if (hypot(ck.x - x, ck.y - y) < hypot(cb.x - x, cb.y - y)) f = k;
                        }
                    }
                    fid[(y - Y0) * BW + (x - X0)] = (sbyte)f;
                }
            foreach (var F in FACETS)
            {
                F.c = centroid(F.pts);
                F.tint = C[3 + (int)round(F.lit * 3)];
                F.alpha = 0.2 + 0.24 * F.lit;
                F.d = clamp((F.c.x + 0.55 * F.c.y + 36) / 46);
                double len = 0;
                for (var k = 0; k < F.pts.Count; k++)
                {
                    double[] q = F.pts[k], nq = F.pts[(k + 1) % F.pts.Count];
                    len += hypot(nq[0] - q[0], nq[1] - q[1]);
                }
                F.len = len;
            }
            // every edge once: its ends, the panes it borders, whether it's on the outline and how it faces the light
            EDGES.Clear();
            foreach (var F in FACETS)
                for (var k = 0; k < F.pts.Count; k++)
                {
                    double[] a = F.pts[k], b = F.pts[(k + 1) % F.pts.Count];
                    var e = EDGES.Find(ee => (ReferenceEquals(ee.a, a) && ReferenceEquals(ee.b, b)) || (ReferenceEquals(ee.a, b) && ReferenceEquals(ee.b, a)));
                    if (e == null)
                    {
                        e = new Edge { a = a, b = b };
                        EDGES.Add(e);
                    }
                    e.fs.Add(F);
                }
            foreach (var e in EDGES)
            {
                double x0 = e.a[0], y0 = e.a[1], x1 = e.b[0], y1 = e.b[1];
                var c = e.fs[0].c;
                double nx = y1 - y0, ny = x0 - x1;
                if (nx * ((x0 + x1) / 2 - c.x) + ny * ((y0 + y1) / 2 - c.y) < 0)
                {
                    nx = -nx;
                    ny = -ny;
                }
                e.outer = e.fs.Count == 1;
                e.lit = (-nx * 0.55 - ny * 0.84) / hypot(nx, ny);
                e.floor = y0 == 0 && y1 == 0;
                var m = double.PositiveInfinity;
                foreach (var F in e.fs) m = Math.Min(m, F.at);
                e.at = m;
            }
            cracks = fractures(R, inBlock, CORE[0], CORE[1], 3, new FractureOpts { len = 9, a0 = -2.2, spread = 3.6 });
            cracks2 = fractures(R, inBlock, CORE[0] + 1, CORE[1] - 2, 6, new FractureOpts { len = 16, fork = 0.22 });
            t = 0;
            formed = 0;
            sealed_ = false;
            struck = 0;
            burst = false;
            white = false;
        }

        private int jolt() => t >= CRACK && t < CRACK + 0.06 ? 1 : t >= CRACK2 && t < FLASH ? (Math.Floor(t * 40) % 2 != 0 ? 1 : -1) : 0;

        // the frozen character: each pixel turns as the frost reaches it, white at the front; after the burst the
        // ice runs off it from the top down
        private void drawCharacter(Painter p)
        {
            var thaw = t >= BURST ? ease.inQuad(seg(t, BURST, BURST + THAW)) * (H + 2) - 2 : -1;
            foreach (var i in order)
            {
                var age = t - reach[i];
                if (age < 0) break;
                int x = i % W, y = i / W;
                if (y < thaw) continue;
                p.px(A.x + x, A.y + y, y < thaw + 1.2 && t >= BURST ? C[7] : age < 0.016 ? WHITE : age < 0.045 ? C[6] : ice[i]);
                if (age < 0.03) p.light(A.x + x, A.y + y, C[6], 0.3);
            }
            if (t >= BURST) return;
            foreach (var f in feathers)
            {
                var g = clamp((t - f.at) / 0.08);
                if (g <= 0) continue;
                var L = round(f.L * g);
                for (var j = 0; j < L; j++) p.px(f.x + f.dx * j, f.y + f.dy * j, j == L - 1 ? WHITE : C[6]);
            }
        }

        // the block: panes fill in as they crystallize (edges traced in white, a white flash, then glassy), a light
        // sweep that breaks at every facet, cracks, the white frame before it bursts
        private void drawBlock(Painter p)
        {
            if (t >= BURST || t < SEAL - 0.08) return;
            var jx = jolt();
            var wh = t >= FLASH;
            // light slides across the block: each facet flashes whole as the light passes it, the lit ones brightest
            foreach (var F in FACETS)
            {
                double g = 0;
                foreach (var s0 in SWEEPS) g = Math.Max(g, sin(Math.PI * clamp((t - s0 - F.d * 0.32) / 0.13)));
                F.g = g * (0.35 + 0.65 * F.lit);
            }
            for (var y = Y0; y < Y1; y++)
                for (var x = X0; x < X1; x++)
                {
                    var f = at(x, y);
                    if (f < 0) continue;
                    var F = FACETS[f];
                    var age = t - F.at;
                    if (age < 0) continue;
                    if (wh)
                    {
                        p.px(x + jx, y, WHITE);
                        continue;
                    }
                    if (age < 0.03)
                    {
                        p.blend(x + jx, y, C[7], 0.55);
                        continue;
                    }
                    double fresh = 1 - clamp((age - 0.03) / 0.1), g = F.g;
                    p.blend(x + jx, y, fresh > 0.5 || g > 0.5 ? C[6] : F.tint, F.alpha + 0.25 * fresh + 0.15 * g);
                    if (g > 0.05) p.light(x + jx, y, C[5], 0.42 * g);
                }
            // edges: the outline lit where it faces up and left, cool on the shadow side with a deep rim outside it;
            // inner edges pale; any pane that has just set rings white
            foreach (var e in EDGES)
            {
                if (e.floor || t < e.at) continue;
                double x0 = e.a[0], y0 = e.a[1], x1 = e.b[0], y1 = e.b[1];
                var fresh = e.fs.Exists(F => t - F.at < 0.1 || F.g > 0.6);
                if (e.outer && e.lit < 0 && !wh) p.line(x0 + jx + 1, y0, x1 + jx + 1, y1, C[1]);
                if (e.outer) p.glowLine(x0 + jx, y0, x1 + jx, y1, 5, C[4], 0.1);
                p.line(x0 + jx, y0, x1 + jx, y1, wh ? C[6] : fresh ? WHITE : e.outer ? (e.lit > 0.3 ? WHITE : e.lit > -0.2 ? C[6] : C[4]) : (y0 + y1) / 2 < -30 ? C[6] : C[5]);
            }
            // a pane about to set: its edges traced in white from its first corner round, a bead of light at the head
            foreach (var F in FACETS)
            {
                var age = t - F.at;
                if (age < -0.07 || age >= 0) continue;
                var left = ((age + 0.07) / 0.07) * F.len;
                for (var k = 0; k < F.pts.Count && left > 0; k++)
                {
                    double x0 = F.pts[k][0], y0 = F.pts[k][1], x1 = F.pts[(k + 1) % F.pts.Count][0], y1 = F.pts[(k + 1) % F.pts.Count][1], L = hypot(x1 - x0, y1 - y0), v = Math.Min(1, left / L);
                    left -= L;
                    p.line(x0 + jx, y0, x0 + jx + (x1 - x0) * v, y0 + (y1 - y0) * v, WHITE);
                    if (v < 1) p.glow(x0 + jx + (x1 - x0) * v, y0 + (y1 - y0) * v, 6, C[6], 0.6);
                }
            }
            if (t >= CRACK && !wh) drawFractures(p, cracks, (t - CRACK) * 150, C, new DrawFractureOpts { ox = jx });
            if (t >= CRACK2 && !wh) drawFractures(p, cracks2, (t - CRACK2) * 190, C, new DrawFractureOpts { ox = jx });
        }

        private List<List<double[]>> chop(List<double[]> pts, int depth)
        {
            var c = centroid(pts);
            if (c.area < 20 || depth > 2) return new List<List<double[]>> { pts };
            var output = new List<List<double[]>>();
            foreach (var q in splitPoly(pts, c.x, c.y, R.range(0, Math.PI))) output.AddRange(chop(q, depth + 1));
            return output;
        }

        public override void update(double dt, Opts o)
        {
            t += dt;
            // frost lines race in along the floor from both sides, vapour riding them
            if (t < SNAP)
                foreach (var s in SIDES)
                {
                    var x = s * REACH * (1 - t / SNAP);
                    if (R.chance(0.12)) ps.spawn(P.VAPOUR, x, -R.range(0, 2), -s * R.range(40, 90), -R.range(0, 5), R.range(0.3, 0.5), C[6], R.range(1.4, 2.4));
                    if (R.chance(0.45)) ps.spawn(P.STREAK, x + s * R.range(0, 6), -R.range(1, 4), -s * R.range(50, 90), 0, R.range(0.1, 0.16), R.chance(0.5) ? C[6] : C[5]);
                }
            // stars and motes kicked off the climbing front
            if (t > CLIMB[0] && t < CLIMB[1] + 0.03)
            {
                var lo = 0;
                while (lo < order.Count && reach[order[lo]] < t - 0.06) lo++;
                var hi = lo;
                while (hi < order.Count && reach[order[hi]] <= t) hi++;
                if (hi > lo && R.chance(0.45))
                {
                    var i = order[R.Int(lo, hi - 1)];
                    ps.spawn(P.STAR, A.x + (i % W) + 0.5, A.y + (i / W), R.range(-8, 8), -R.range(0, 18), R.range(0.2, 0.42), R.chance(0.5) ? C[6] : WHITE, R.range(0.6, 1.9));
                }
                if (hi > lo && R.chance(0.12))
                {
                    var i = order[R.Int(lo, hi - 1)];
                    ps.spawn(P.FLAKE, A.x + (i % W), A.y + (i / W), R.range(-20, 20), -R.range(10, 30), R.range(0.5, 0.9), C[6], R.range(0.5, 1.2));
                }
            }
            // each pane snaps into place with a chip of shards, a puff and a glint
            while (formed < FACETS.Length && t >= FACETS[formed].at)
            {
                var F = FACETS[formed++];
                var c = centroid(F.pts);
                for (var i = 0; i < 3; i++)
                {
                    double a = Math.Atan2(c.y - CORE[1], c.x - CORE[0]) + R.range(-0.7, 0.7), sp = R.range(50, 120);
                    bits.add(new Bit { kind = B.SHARD, x = c.x, y = c.y, vx = cos(a) * sp, vy = sin(a) * sp - 40, g = 0.8, drag = 0.8, bounce = 0.3, life = R.range(0.35, 0.7), a = R.range(0, TAU), va = R.range(-18, 18), s = R.range(1, 2.2), c = C[R.Int(5, 7)] });
                }
                if (c.y > -14) ps.spawn(P.VAPOUR, c.x, -1, (c.x != 0 ? Math.Sign(c.x) : 1) * R.range(10, 30), -R.range(2, 8), R.range(0.5, 0.8), C[6], R.range(2.2, 3.4));
                ps.spawn(P.STAR, c.x + R.range(-2, 2), c.y + R.range(-2, 2), 0, -4, R.range(0.25, 0.45), WHITE, R.range(1.2, 2.2));
                lights.add(c.x, c.y, 16, C[6], 0.4, 0.12);
            }
            if (!sealed_ && formed == FACETS.Length)
            {
                sealed_ = true;
                lights.add(0, -26, 70, C[5], 0.6, 0.4);
                for (var i = 0; i < 5; i++) ps.spawn(P.STAR, R.range(-15, 15), -R.range(6, 44), R.range(-6, 6), -R.range(0, 8), R.range(0.3, 0.6), R.chance(0.5) ? WHITE : C[6], R.range(1, 2.2));
            }
            // while it holds: glints wink on the corners, cold vapour rolls off the foot, a little snow
            if (sealed_ && t < CRACK2)
            {
                if (R.chance(0.035))
                {
                    var v = R.pick(VPTS);
                    ps.spawn(P.STAR, v[0] + R.range(-1, 1), v[1] + R.range(-1, 1), 0, -2, R.range(0.3, 0.6), R.chance(0.6) ? C[6] : WHITE, R.range(0.8, 2.2));
                }
                if (R.chance(0.025))
                {
                    var s = R.sign();
                    ps.spawn(P.VAPOUR, s * R.range(12, 18), -R.range(1, 3), s * R.range(8, 24), -R.range(1, 5), R.range(0.7, 1.1), C[6], R.range(1.8, 3));
                }
                if (R.chance(0.012)) ps.spawn(P.FLAKE, R.range(-30, 30), -R.range(56, 76), R.range(-4, 4), R.range(4, 10), R.range(1.2, 1.8), R.chance(0.5) ? WHITE : C[6], R.range(0.5, 1.4));
            }
            // it cracks: a jolt, chips spall off, light leaks from the cracks
            if (struck == 0 && t >= CRACK)
            {
                struck = 1;
                lights.add(CORE[0], CORE[1], 26, WHITE, 0.4, 0.1);
                for (var i = 0; i < 4; i++) bits.add(new Bit { kind = B.SHARD, x = R.range(-14, 14), y = -R.range(10, 40), vx = R.range(-40, 40), vy = -R.range(10, 60), g = 0.9, drag = 0.6, bounce = 0.3, life = R.range(0.5, 0.9), a = R.range(0, TAU), va = R.range(-20, 20), s = R.range(1, 2), c = C[R.Int(5, 7)] });
            }
            if (struck == 1 && t >= CRACK2)
            {
                struck = 2;
                lights.add(CORE[0], CORE[1], 40, C[6], 0.35, 0.16);
                for (var i = 0; i < 3; i++) ps.spawn(P.STAR, R.range(-12, 12), -R.range(8, 40), 0, -3, R.range(0.15, 0.3), WHITE, R.range(1, 2));
            }
            if (!white && t >= FLASH)
            {
                white = true;
                lights.add(CORE[0], CORE[1], 60, WHITE, 0.9, 0.1);
            }
            // it bursts: the panes fly off tumbling, shards and ice dust, glints, a flurry, a flash of light
            if (!burst && t >= BURST)
            {
                burst = true;
                lights.add(CORE[0], CORE[1], 64, WHITE, 0.85, 0.14);
                lights.add(CORE[0], CORE[1] - 4, 72, C[4], 0.55, 0.6);
                foreach (var F in FACETS)
                    foreach (var part in chop(F.pts, 0))
                    {
                        var m = centroid(part);
                        double dx = m.x - CORE[0], dy = m.y - CORE[1], d = orOne(hypot(dx, dy)), sp = R.range(40, 85) * (1.2 - Math.Min(0.5, m.area / 120));
                        var rel = new List<double[]>();
                        foreach (var pt in part) rel.Add(new[] { pt[0] - m.x, pt[1] - m.y });
                        panes.add(new Pane
                        {
                            pts = rel, x = m.x, y = m.y, vx = (dx / d) * sp + R.range(-15, 15), vy = (dy / d) * sp * 0.6 - R.range(90, 190),
                            a = 0, va = R.range(-9, 9), f = R.range(-0.8, 0.8), vf = R.sign() * R.range(5, 13), lit = F.lit, g = 0.85, drag = 0.7, brittle = 1, life = R.range(1, 1.45),
                        });
                    }
                for (var i = 0; i < 50; i++)
                {
                    int x = 0, y = 0;
                    for (var k = 0; k < 12 && at(x, y) < 0; k++)
                    {
                        x = R.Int(X0, X1 - 1);
                        y = R.Int(Y0, Y1 - 1);
                    }
                    double dx = x - CORE[0], dy = y - CORE[1], d = orOne(hypot(dx, dy)), sp = R.range(50, 130);
                    bits.add(new Bit { kind = B.SHARD, x = x, y = y, vx = (dx / d) * sp, vy = (dy / d) * sp * 0.7 - R.range(60, 170), g = 0.85, drag = 0.9, bounce = 0.3, life = R.range(0.8, 1.4), a = R.range(0, TAU), va = R.range(-22, 22), s = R.range(1.5, 3.2), c = C[R.Int(4, 7)] });
                }
                foreach (var f in feathers)
                    if (R.chance(0.5)) bits.add(new Bit { kind = B.SHARD, x = f.x, y = f.y, vx = f.dx * R.range(20, 70), vy = -R.range(20, 90), g = 0.8, drag = 0.8, bounce = 0.3, life = R.range(0.4, 0.8), a = R.range(0, TAU), va = R.range(-20, 20), s = R.range(1, 1.8), c = WHITE });
                for (var i = 0; i < 12; i++)
                {
                    var s = R.sign();
                    ps.spawn(P.VAPOUR, s * R.range(2, 16), -R.range(1, 6), s * R.range(30, 90), -R.range(4, 16), R.range(0.6, 1.1), C[6], R.range(2.2, 4));
                }
                for (var i = 0; i < 8; i++) ps.spawn(P.VAPOUR, R.range(-14, 14), -R.range(8, 40), R.range(-30, 30), -R.range(10, 30), R.range(0.6, 1), C[6], R.range(3, 5));
                for (var i = 0; i < 18; i++)
                {
                    double a = R.range(-Math.PI, 0), sp = R.range(40, 130);
                    ps.spawn(P.FLAKE, R.range(-10, 10), CORE[1] + R.range(-12, 12), cos(a) * sp, sin(a) * sp, R.range(1, 1.5), R.chance(0.6) ? WHITE : C[6], R.range(0.5, 1.6));
                }
                for (var i = 0; i < 7; i++) ps.spawn(P.STAR, R.range(-26, 26), -R.range(6, 52), R.range(-12, 12), -R.range(4, 16), R.range(0.4, 0.8), R.chance(0.5) ? WHITE : C[6], R.range(1, 2.4));
            }
            // glints wink on the debris as it settles
            if (burst && t < BURST + 0.9 && R.chance(0.07))
            {
                double bx = 0, by = -10;
                if (bits.list.Count > 0)
                {
                    var b = R.pick(bits.list);
                    bx = b.x;
                    by = b.y;
                }
                else R.next(); // JS picks from a one-item stand-in list, which still draws a number
                ps.spawn(P.STAR, bx, by - 1, 0, -3, R.range(0.2, 0.4), R.chance(0.5) ? WHITE : C[6], R.range(0.6, 1.6));
            }
            // the last of the ice runs off the character
            if (burst && t < BURST + THAW && R.chance(0.12))
            {
                var y = -H + ease.inQuad(seg(t, BURST, BURST + THAW)) * H;
                bits.add(new Bit { kind = B.DRIP, x = R.range(-9, 9), y = y, vy = 10, g = 0.5, life = 0.8, c = C[5] });
            }
            ps.update(dt);
            bits.update(dt);
            panes.update(dt);
            lights.update(dt);
            endBy(t, META.duration, ps, bits, panes);
        }

        public override void drawBack(Painter p, double tt, Opts o)
        {
            var outv = 1 - smooth(MELT[0], MELT[1], t);
            if (outv > 0) floorFrost(p, C, t, outv);
            ps.draw(p, "back");
        }

        public override void draw(Painter p, double tt, Opts o)
        {
            drawCharacter(p);
            drawBlock(p);
            // the cold light: a pool under the ice, a glow in it that brightens as it cracks, the climbing front's light
            double hold = smooth(CLIMB[0], SEAL, t) * (1 - smooth(BURST, BURST + 0.6, t)), crk = smooth(CRACK, FLASH, t);
            if (hold > 0)
            {
                p.glow(0, -2, 34, C[4], 0.22 * hold * (0.85 + 0.15 * sin(t * 3)));
                p.glow(CORE[0], CORE[1] - 4, 40, C[3], (0.22 + 0.1 * crk) * hold);
            }
            if (t > CLIMB[0] && t < CLIMB[1]) p.glow(0, -38 * ease.outQuad(seg(t, CLIMB[0], CLIMB[1])), 18, C[5], 0.28);
            // the seal: a star at the crown as the last pane sets
            double top = FACETS[FACETS.Length - 1].at, g = t - top;
            var p2 = V("p2");
            if (g > 0 && g < 0.3) sparkle(p, p2[0], p2[1], 8 * ease.outBack(Math.Min(1, g / 0.06)) * (1 - g / 0.3), C[6], C[4], 0.6);
            if (t >= FLASH && t < BURST + 0.16)
            {
                var a = clamp((t - FLASH) / 0.22);
                flare(p, CORE[0], CORE[1], 34 * pow(1 - a, 1.4), 1 - a, C);
            }
            panes.draw(p, C);
            bits.draw(p);
            ps.draw(p, "front");
            lights.draw(p);
        }
    }
}
