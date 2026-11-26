// Point lists for shapes effects keep reaching for: lightning paths, stars, polygons, trails.
// A point is a double[] { x, y }, like JS's [x, y]; poly() and polyline() take these lists.
// port-of: src/core/shapes.js@a59200b40f137b5852b1f8917dc6c7209f6ffe45
using System;
using System.Collections.Generic;

namespace PixelFx
{
    public static partial class Px
    {
        /// <summary>
        /// A jagged lightning path from (x0, y0) to (x1, y1) by midpoint displacement. jag is how far a midpoint
        /// may move sideways, as a share of the segment's length. Returns [[x, y], ...].
        /// </summary>
        public static List<double[]> bolt(Rng r, double x0, double y0, double x1, double y1, double jag = 0.22, double depth = 5)
        {
            var pts = new List<double[]> { new[] { x0, y0 }, new[] { x1, y1 } };
            for (double d = 0; d < depth; d++)
            {
                var next = new List<double[]> { pts[0] };
                for (var i = 1; i < pts.Count; i++)
                {
                    double ax = pts[i - 1][0], ay = pts[i - 1][1], bx = pts[i][0], by = pts[i][1], dx = bx - ax, dy = by - ay, L = hypot(dx, dy);
                    var off = (r.next() * 2 - 1) * jag * L;
                    next.Add(new[] { (ax + bx) / 2 + (-dy / orOne(L)) * off, (ay + by) / 2 + (dx / orOne(L)) * off });
                    next.Add(pts[i]);
                }
                pts = next;
            }
            return pts;
        }

        /// <summary>Forks off a bolt path: count branches, each up to len px long. Returns a list of paths.</summary>
        public static List<List<double[]>> forks(Rng r, IReadOnlyList<double[]> path, double count = 3, double len = 20, double jag = 0.3, double spread = 0.9)
        {
            var o = new List<List<double[]>>();
            for (double k = 0; k < count; k++)
            {
                var i = 1 + (int)Math.Floor(r.next() * (path.Count - 2));
                double x = path[i][0], y = path[i][1], px = path[i - 1][0], py = path[i - 1][1];
                var a = Math.Atan2(y - py, x - px) + (r.next() < 0.5 ? -1 : 1) * spread * (0.4 + 0.6 * r.next());
                var l = len * (0.4 + 0.6 * r.next());
                o.Add(bolt(r, x, y, x + Math.Cos(a) * l, y + Math.Sin(a) * l, jag, 3));
            }
            return o;
        }

        /// <summary>A star: n points between radii r1 (tips) and r0 (inner corners).</summary>
        public static double[][] star(double cx, double cy, double r0, double r1, int n = 5, double rot = -Math.PI / 2)
        {
            var pts = new double[n * 2][];
            for (var i = 0; i < n * 2; i++)
            {
                double a = rot + (i * Math.PI) / n, r = i % 2 != 0 ? r0 : r1;
                pts[i] = new[] { cx + Math.Cos(a) * r, cy + Math.Sin(a) * r };
            }
            return pts;
        }

        /// <summary>A regular polygon with n sides.</summary>
        public static double[][] ngon(double cx, double cy, double r, int n = 6, double rot = 0)
        {
            var pts = new double[n][];
            for (var i = 0; i < n; i++) pts[i] = new[] { cx + Math.Cos(rot + (i * TAU) / n) * r, cy + Math.Sin(rot + (i * TAU) / n) * r };
            return pts;
        }

        /// <summary>Positions of pos(t - i * dt) for i = 0..n-1: a moving thing's trail, newest first.</summary>
        public static List<T> trail<T>(Func<double, T> pos, double t, double n, double dt)
        {
            var o = new List<T>();
            for (double i = 0; i < n; i++) o.Add(pos(Math.Max(0, t - i * dt)));
            return o;
        }
    }
}
