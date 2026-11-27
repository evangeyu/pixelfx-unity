// A floating pickup that bobs, glints, glows and has motes circling in front and behind follows the recipe
// in Sprite Fusion's open-source pickup gem (https://www.spritefusion.com/pixel-art-vfx/pickup),
// MIT License, Copyright (c) 2026 Hugo Duprez.
// port-of: src/fx/ice/ice-crystal.js@cf0330c93189518219ee68e86f6c49ee04ba2c1c
using System;
using System.Collections.Generic;
using static PixelFx.Px;

namespace PixelFx.Effects
{
    public sealed class IceCrystal : Effect
    {
        public const string ID = "ice/ice-crystal";

        private static readonly Meta META = new Meta
        {
            name = "Ice crystal",
            desc = "A floating ice crystal turning slowly in its own cold light: its facets brighten and darken as they turn, glints flash on them, frost motes circle it.",
            tags = new[] { "ice", "crystal", "gem", "pickup", "float", "magic", "loop" },
            size = new double[] { 96, 100 },
            origin = new double[] { 48, 92 },
            duration = 3,
            loop = true,
            fps = 30,
            bg = "ground",
            options = new Opts { ["palette"] = new[] { "#151a3d", "#212f6b", "#2c58aa", "#3a8bd8", "#62c8f4", "#a6ecff", "#dcfbff", "#ffffff" }, ["height"] = 34.0, ["seed"] = 21.0 },
        };

        public override Meta meta => META;

        private const double TIP = 0.28; // how far it leans toward us, so the upper facets show
        private static readonly double[] LIGHT = norm(-0.55, -0.75, -0.45); // toward the light: upper left, in front
        private static readonly double[][] CROSS = { new double[] { 1, 0 }, new double[] { -1, 0 }, new double[] { 0, 1 }, new double[] { 0, -1 } };

        private static double[] norm(double x, double y, double z)
        {
            var l = orOne(hypot(x, y, z));
            return new[] { x / l, y / l, z / l };
        }

        private sealed class Face
        {
            public List<double[]> pts;
            public double lit, spec, cx, cy;
        }

        // the crystal: a hexagonal prism with a tall point above and a shorter one below, turned by th, tipped toward
        // the viewer. Returns the visible faces (projected corners, brightness, glint) and the silhouette.
        private static List<Face> crystalFaces(double th, double R)
        {
            double ct = cos(TIP), st = sin(TIP);
            double[] P(double x, double y, double z) => new[] { x, y * ct - z * st, y * st + z * ct }; // tip toward the viewer (z toward us is negative)
            double[][] ring(double y)
            {
                var r = new double[6][];
                for (var k = 0; k < 6; k++) r[k] = P(cos(th + (k * TAU) / 6) * R, y, sin(th + (k * TAU) / 6) * R);
                return r;
            }
            double[][] top = ring(-R * 0.45), bot = ring(R * 0.45);
            double[] A = P(0, -R * 2.2, 0), Z = P(0, R * 1.7, 0);
            var faces = new List<double[][]>();
            for (var k = 0; k < 6; k++)
            {
                var j = (k + 1) % 6;
                faces.Add(new[] { A, top[j], top[k] });
                faces.Add(new[] { top[k], top[j], bot[j], bot[k] });
                faces.Add(new[] { bot[k], bot[j], Z });
            }
            var output = new List<Face>();
            foreach (var f in faces)
            {
                double[] a = f[0], b = f[1], c = f[2];
                double[] u = { b[0] - a[0], b[1] - a[1], b[2] - a[2] }, v = { c[0] - a[0], c[1] - a[1], c[2] - a[2] };
                var n = norm(u[1] * v[2] - u[2] * v[1], u[2] * v[0] - u[0] * v[2], u[0] * v[1] - u[1] * v[0]);
                double cx = 0, cy = 0, cz = 0;
                foreach (var q in f) cx += q[0];
                cx /= f.Length;
                foreach (var q in f) cy += q[1];
                cy /= f.Length;
                foreach (var q in f) cz += q[2];
                cz /= f.Length;
                if (n[0] * cx + n[1] * cy + n[2] * cz < 0) n = new[] { -n[0], -n[1], -n[2] }; // outward
                if (n[2] >= -0.02) continue; // facing away
                var lit = Math.Max(0, n[0] * LIGHT[0] + n[1] * LIGHT[1] + n[2] * LIGHT[2]);
                // a glint where the face mirrors the light toward the viewer (half way between the light and the eye)
                var h = norm(LIGHT[0], LIGHT[1], LIGHT[2] - 1);
                var spec = Math.Max(0, n[0] * h[0] + n[1] * h[1] + n[2] * h[2]);
                var pts = new List<double[]>();
                foreach (var q in f) pts.Add(new[] { q[0], q[1] });
                output.Add(new Face { pts = pts, lit = lit, spec = spec, cx = cx, cy = cy });
            }
            return output;
        }

        // the convex hull of a set of points (monotone chain), for the crystal's silhouette
        private static List<double[]> hullOf(List<double[]> pts)
        {
            var P = sort(new List<double[]>(pts), (a, b) => a[0] - b[0] != 0 ? a[0] - b[0] : a[1] - b[1]);
            double cross(double[] o, double[] a, double[] b) => (a[0] - o[0]) * (b[1] - o[1]) - (a[1] - o[1]) * (b[0] - o[0]);
            List<double[]> lo = new List<double[]>(), hi = new List<double[]>();
            foreach (var q in P)
            {
                while (lo.Count >= 2 && cross(lo[lo.Count - 2], lo[lo.Count - 1], q) <= 0) lo.RemoveAt(lo.Count - 1);
                lo.Add(q);
            }
            P.Reverse();
            foreach (var q in P)
            {
                while (hi.Count >= 2 && cross(hi[hi.Count - 2], hi[hi.Count - 1], q) <= 0) hi.RemoveAt(hi.Count - 1);
                hi.Add(q);
            }
            var output = lo.GetRange(0, Math.Max(0, lo.Count - 1));
            output.AddRange(hi.GetRange(0, Math.Max(0, hi.Count - 1)));
            return output;
        }

        public override void drawBack(Painter p, double t, Opts o)
        {
            var C = fit(o.colors("palette"), 8);
            double ph = t / META.duration, bob = sin(TAU * ph) * 2.5, Y = -o.num("height") + bob;
            // its shadow on the floor, smaller and darker as it dips, and a cold pool of light
            double s = 1 - bob / 12, rx = 11 * s;
            for (var x = Math.Floor(-rx); x <= rx; x++)
            {
                var f = 1 - pow(x / rx, 2);
                p.blend(x + 0.5, 0, C[0], 0.65 * f);
                if (Math.Abs(x) < rx * 0.6) p.blend(x + 0.5, 1, C[0], 0.4 * f);
            }
            p.glow(0, -1, 24, C[4], 0.2 + 0.05 * sin(TAU * ph * 2));
            motes(p, C, t, o, Y, false);
        }

        private static void motes(Painter p, int[] C, double t, Opts o, double Y, bool front)
        {
            var D = META.duration;
            cycle(t, D, 16, o.num("seed"), g => g.range(1.6, 2.6), (age, life, r, i) =>
            {
                double th = r.range(0, TAU) + age * r.range(1.6, 2.6), R = r.range(14, 22), y = Y + r.range(-14, 12) - age * r.range(3, 7), s = sin(th), k = age / life;
                if ((s >= 0) != front) return;
                double x = cos(th) * R, yy = y + s * R * 0.3, a = Math.Min(1, age / 0.2) * (k > 0.75 ? (1 - k) / 0.25 : 1);
                if (front)
                {
                    p.dot(x, yy, i % 4 == 0 ? WHITE : C[6], a);
                    if (i % 4 == 0)
                        foreach (var dd in CROSS) p.dot(x + dd[0], yy + dd[1], C[5], a);
                    p.glow(x, yy, 4, C[5], 0.3 * a);
                }
                else p.dot(x, yy, C[4], a * 0.9);
            });
        }

        public override void draw(Painter p, double t, Opts o)
        {
            var C = fit(o.colors("palette"), 8);
            double ph = t / META.duration, bob = sin(TAU * ph) * 2.5, Y = -o.num("height") + bob;
            const double R = 8;
            // its own cold light
            p.glow(0, Y, 34, C[3], 0.26);
            p.glow(0, Y, 14, C[5], 0.18 + 0.08 * sin(TAU * ph * 3));
            // a sixth of a turn a loop: a hexagon looks the same after it, so the loop never seams
            var faces = crystalFaces((TAU / 6) * ph, R);
            // a dark rim round the silhouette, then the facets: deep in shadow, pale toward the light, white in a glint
            var all = new List<double[]>();
            foreach (var f in faces) all.AddRange(f.pts);
            var hull = hullOf(all);
            double mx = 0, my = 0;
            foreach (var q in hull)
            {
                mx += q[0];
                my += q[1];
            }
            mx /= hull.Count;
            my /= hull.Count;
            var rim = new List<double[]>();
            foreach (var q in hull)
            {
                double x = q[0], y = q[1], d = orOne(hypot(x - mx, y - my));
                rim.Add(new[] { x + ((x - mx) / d) * 1.2, y + Y + ((y - my) / d) * 1.2 });
            }
            p.poly(rim, C[1]);
            foreach (var f in faces)
            {
                var c = f.spec > 0.985 ? WHITE : C[(int)clamp(round(1 + pow(f.lit, 1.4) * 6.6), 1, 7)];
                var pts = new List<double[]>();
                foreach (var q in f.pts) pts.Add(new[] { q[0], q[1] + Y });
                p.poly(pts, c);
            }
            // edges: pale where two faces meet, a dark rim round the outside, a white ridge on the lit side
            foreach (var f in faces)
                for (var i = 0; i < f.pts.Count; i++)
                {
                    double x0 = f.pts[i][0], y0 = f.pts[i][1], x1 = f.pts[(i + 1) % f.pts.Count][0], y1 = f.pts[(i + 1) % f.pts.Count][1];
                    p.line(x0, y0 + Y, x1, y1 + Y, f.lit > 0.6 ? C[7] : f.lit > 0.3 ? C[6] : C[4]);
                }
            // glints: a star flashes on a face as it turns into the light
            foreach (var f in faces)
                if (f.spec > 0.96) sparkle(p, f.cx, f.cy + Y, round(2 + (f.spec - 0.96) * 150), C[6], C[4], 0.5);
            // a glint at the tip now and then
            var g = (ph * 2) % 1;
            if (g < 0.12) sparkle(p, 0, Y - R * 2.2 * cos(TIP), round(5 * sin((g / 0.12) * Math.PI)), C[6], C[4], 0.6);
            motes(p, C, t, o, Y, true);
        }
    }
}
