// port-of: src/fx/scifi/hologram.js@e7d1ccd898099f842c303e7a8caa7b9a6aa8d211
using System;
using System.Collections.Generic;
using static PixelFx.Px;

namespace PixelFx.Effects
{
    public sealed class Hologram : Effect
    {
        public const string ID = "scifi/hologram";

        private static readonly Meta META = new Meta
        {
            name = "Hologram",
            desc = "A floor projector throws a cone of light holding a turning wireframe model: scanlines roll through it, a data ring circles it, and it flickers, tears and jitters.",
            tags = new[] { "scifi", "hologram", "projector", "wireframe", "display", "glitch", "ground", "loop" },
            size = new double[] { 112, 104 },
            origin = new double[] { 56, 92 },
            duration = 4,
            loop = true,
            fps = 30,
            bg = "ground",
            options = new Opts
            {
                ["palette"] = new[] { "#050c1e", "#0a1f48", "#123b80", "#1d64b8", "#2e98e8", "#6cd0ff", "#c8f0ff", "#ffffff" },
                ["metal"] = new[] { "#0e0d14", "#1e1c27", "#312e3e", "#4b4759", "#6f6a82", "#9d98b0" },
                ["split"] = "#ff4fd8",
                ["seed"] = 21.0,
            },
        };

        public override Meta meta => META;

        private const double D = 4, OY = -50, RAD = 16, LENS = -6;
        private static readonly double[][] VERTS = buildVerts();
        private static readonly int[][] FACES = buildFaces();
        private static readonly int[][] EDGES = buildEdges();
        private static readonly (double g0, double len, double k)[] GLITCHES = { (0.92, 0.12, 1), (2.55, 0.2, 1.4), (3.42, 0.06, 0.7) };

        private static double[][] buildVerts()
        {
            var v = new double[8][];
            v[0] = new[] { 0.0, 1.45, 0.0 };
            v[1] = new[] { 0.0, -1.45, 0.0 };
            for (var i = 0; i < 6; i++)
                v[2 + i] = new[] { cos((i / 6.0) * TAU) * 0.9, 0.12, sin((i / 6.0) * TAU) * 0.9 };
            return v;
        }

        private static int[][] buildFaces()
        {
            var f = new List<int[]>(12);
            for (var i = 0; i < 6; i++)
            {
                f.Add(new[] { 0, 2 + i, 2 + ((i + 1) % 6) });
                f.Add(new[] { 1, 2 + ((i + 1) % 6), 2 + i });
            }
            return f.ToArray();
        }

        private static int[][] buildEdges()
        {
            var e = new List<int[]>(18);
            for (var i = 0; i < 6; i++)
            {
                e.Add(new[] { 0, 2 + i });
                e.Add(new[] { 1, 2 + i });
                e.Add(new[] { 2 + i, 2 + ((i + 1) % 6) });
            }
            return e.ToArray();
        }

        public override void draw(Painter p, double t, Opts o)
        {
            var C = fit(o.colors("palette"), 8);
            var H = fit(o.colors("metal"), 6);
            int SPLIT = o.color("split", hex("#ff4fd8"));
            double S = o.num("seed", 21), ph = t / D;
            int frame = (int)Math.Floor(t * 30);
            double gl = 0;
            foreach (var (g0, len, k) in GLITCHES) if (t >= g0 && t < g0 + len) gl = Math.Max(gl, k);
            int flick = gl > 0 && rand(S, frame) < 0.5 ? 1 : 0;
            double cx = gl != 0 ? (rand(S, frame, 2) < 0.5 ? -2 : 2) * gl : 0, cy = OY + 1.5 * sin(TAU * ph * 2);

            var tears = new List<(int y0, int h, int dx)>();
            if (gl != 0)
                for (var i = 0; i < 2; i++)
                    tears.Add(((int)Math.Floor(cy - RAD + rand(S, frame, i) * RAD * 2), 2 + (int)Math.Floor(rand(S, frame, i, 1) * 4), roundi((rand(S, frame, i, 2) - 0.5) * 10 * gl)));

            int tearAt(int y)
            {
                foreach (var (y0, h, dx) in tears) if (y >= y0 && y < y0 + h) return dx;
                return 0;
            }

            void put(double x, double y, int c, double a = 1)
            {
                int yy = (int)Math.Floor(y);
                if (flick != 0 && (yy & 1) != 0) return;
                int dx = tearAt(yy);
                if (dx != 0)
                {
                    p.dot(x + dx, y, SPLIT, a * 0.8);
                    p.dot(x + dx + sign(dx), y, c, a);
                    return;
                }
                p.dot(x, y, c, a);
            }

            p.shade(-16, -8, 16, 2, (x, y, @out) =>
            {
                double x15 = x / 15, y5 = (y + 5) / 3, dTop = x15 * x15 + y5 * y5;
                bool top = dTop <= 1, side = Math.Abs(x) <= 15 && y > -5 && y <= 0;
                if (!top && !side) return 0;
                if (top) @out.c = dTop > 0.8 ? H[0] : y < -6 ? H[5] : H[3];
                else @out.c = Math.Abs(x) > 14 || y == 0 ? H[0] : y == -4 ? H[4] : x < -6 ? H[3] : x > 6 ? H[1] : H[2];
                return 0;
            });
            p.ellipse(0, LENS + 0.5, 5.5, 1.6, colorFn((double d) => d < 0.4 ? WHITE : d < 0.8 ? C[6] : C[4]));
            for (var i = 0; i < 4; i++)
            {
                double k = 0.5 + 0.5 * cos(TAU * (2 * ph - i / 4.0));
                p.px(-9 + i * 6, -2, k > 0.7 ? C[6] : C[3]);
            }

            double top = cy + RAD * 1.3;
            for (var y = (int)Math.Ceiling(top); y < LENS; y++)
            {
                double v = (y - LENS) / (top - LENS), w = lerp(4, RAD + 4, v);
                bool lineOn = ((((y + t * 24) % 5) + 5) % 5) < 1;
                for (var x = (int)Math.Floor(-w); x <= Math.Ceiling(w); x++)
                {
                    double q = Math.Abs(x + 0.5) / w;
                    if (q > 1) continue;
                    if (q > 1 - 1 / w) put(x, y, v < 0.5 ? C[5] : C[4]);
                    else p.blend(x + 0.5, y + 0.5, lineOn ? C[5] : C[4], (0.05 + 0.12 * (1 - v)) * (1 - 0.6 * q * q) + (lineOn ? 0.06 : 0));
                }
            }
            p.glow(0, LENS, 12, C[5], 0.6);

            for (var i = 0; i < 56; i++)
            {
                double a = (i / 56.0) * TAU - ph * TAU, x = cos(a) * (RAD + 4), y = top + sin(a) * 3;
                if (i % 7 < 5) put(x, y, sin(a) > 0 ? C[6] : C[4], sin(a) > 0 ? 1 : 0.7);
            }
            p.glowLine(-RAD - 4, top, RAD + 4, top, 4, C[4], 0.2);

            cycle(t, D, 18, S + 1, (r) => r.range(0.8, 1.4), (age, life, r, _) =>
            {
                double k = age / life, y = lerp(LENS - 2, top, k), w = lerp(4, RAD + 2, k);
                put(r.range(-0.8, 0.8) * w, y, r.chance(0.3) ? WHITE : C[5], Math.Min(1, (1 - k) * 2));
            });

            double spin = TAU * ph, tilt = 0.32;
            var P3 = new double[VERTS.Length][];
            for (var i = 0; i < VERTS.Length; i++)
            {
                double x = VERTS[i][0], y = VERTS[i][1], z = VERTS[i][2];
                double x1 = x * cos(spin) + z * sin(spin), z1 = -x * sin(spin) + z * cos(spin);
                double y2 = y * cos(tilt) - z1 * sin(tilt), z2 = y * sin(tilt) + z1 * cos(tilt);
                P3[i] = new[] { cx + x1 * RAD, cy - y2 * RAD, z2 };
            }

            double scanY = lerp(cy + RAD * 1.5, cy - RAD * 1.5, ((ph * 2) % 1) / 0.8);
            foreach (var f in FACES)
            {
                double[] a = P3[f[0]], b = P3[f[1]], c = P3[f[2]];
                double nz = (b[0] - a[0]) * (c[1] - a[1]) - (b[1] - a[1]) * (c[0] - a[0]);
                if (nz >= 0) continue;
                double shade = clamp(0.3 + 0.7 * ((a[2] + b[2] + c[2]) / 3 + 0.5));
                p.poly(new[] { a, b, c },
                    colorFn((double _, double y) => Math.Abs(y - scanY) < 2 ? C[6] : shade > 0.6 ? C[4] : C[3]),
                    alphaFn((double _, double y) =>
                    {
                        int yy = (int)Math.Floor(y);
                        return ((((yy % 3) + 3) % 3) == 0 && !(flick != 0 && (yy & 1) != 0)) || Math.Abs(y - scanY) < 1.5 ? 1 : 0;
                    }));
            }

            var edges = new List<(double[] a, double[] b, double z)>(EDGES.Length);
            foreach (var e in EDGES) edges.Add((P3[e[0]], P3[e[1]], (P3[e[0]][2] + P3[e[1]][2]) / 2));
            Px.sort(edges, (a, b) => a.z - b.z);
            foreach (var (a, b, z) in edges)
            {
                double L = hypot(b[0] - a[0], b[1] - a[1]);
                for (double d = 0; d <= L; d += 0.5)
                {
                    double x = lerp(a[0], b[0], d / L), y = lerp(a[1], b[1], d / L);
                    bool hot = Math.Abs(y - scanY) < 1.5;
                    if (z < -0.15) put(x, y, hot ? C[5] : C[3], 0.7);
                    else put(x, y, hot ? WHITE : z > 0.4 ? C[6] : C[5]);
                }
            }
            foreach (var pt in P3)
            {
                if (pt[2] < -0.15) continue;
                put(pt[0], pt[1], WHITE);
                p.glow(pt[0], pt[1], 4, C[5], 0.3);
            }
            for (var i = 0; i < 64; i++)
            {
                double a = (i / 64.0) * TAU + ph * TAU * 2, x = cx + cos(a) * (RAD + 9), y = cy + 3 + sin(a) * 4;
                if ((i / 3) % 3 == 2) continue;
                put(x, y, sin(a) > 0 ? (i % 9 == 0 ? WHITE : C[5]) : C[3], sin(a) > 0 ? 1 : 0.6);
            }
            double lk = flick != 0 ? 0.5 : 1;
            p.glow(cx, cy, RAD * 2.2, C[4], 0.36 * lk);
            p.glow(cx, cy - RAD * 0.6, RAD, C[5], 0.15 * lk);
            if (Math.Abs(scanY - cy) < RAD * 1.4) p.glowLine(cx - RAD, scanY, cx + RAD, scanY, 5, C[5], 0.3 * lk);
            p.glow(0, -2, 22, C[4], 0.2);
        }
    }
}
