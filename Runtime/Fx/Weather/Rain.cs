// The rain recipe (depth layers of two-tone streaks, far drops that end in the air, near ones that splash and
// throw droplets, mist low on the ground) is adapted from Sprite Fusion's open-source rain
// (https://www.spritefusion.com/pixel-art-vfx/rain), MIT License, Copyright (c) 2026 Hugo Duprez.
// port-of: src/fx/weather/rain.js@20fe94ba69d0262151a65e38ff8a0bf90b043b75
using System;
using System.Collections.Generic;
using static PixelFx.Px;
using static PixelFx.Effects.WeatherLib;

namespace PixelFx.Effects
{
    public sealed class Rain : Effect
    {
        public const string ID = "weather/rain";

        private static readonly Meta META = new Meta
        {
            name = "Rain",
            desc = "Slanted rain at four depths: far drops fade into the dark, near ones glint and splash, drops ring the puddles and a low mist drifts over the wet floor.",
            tags = new[] { "weather", "rain", "storm", "water", "ambient", "loop" },
            size = new double[] { 320, 180 },
            origin = new double[] { 160, 170 },
            duration = 8,
            loop = true,
            fps = 30,
            bg = "sky",
            options = new Opts
            {
                ["palette"] = new[] { "#0e1322", "#1a2440", "#283a5e", "#3a5482", "#5674a8", "#84a6d6", "#c0dcf8", "#f2f8ff" },
                ["density"] = 1.0,
                ["seed"] = 4.0,
            },
        };

        public override Meta meta => META;

        private const double D = 8, SLANT = -0.2;
        private static readonly double UX = SLANT / hypot(SLANT, 1), UY = 1 / hypot(SLANT, 1);

        // the depths, far to near: how many, falls a loop (speed), streak length, colors (tail, body, head), where
        // they end (in the air, or on the floor at depth z), how big their splash
        private sealed class Layer
        {
            public int n;
            public double[] m, stop, z, size;
            public double len;
            public int[] col;
            public bool near;
        }

        private static readonly Layer[] LAYERS =
        {
            new Layer { n = 200, m = new double[] { 10, 13 }, len = 2, col = new[] { 2, 2, 3 }, stop = new double[] { -80, -6 } },
            new Layer { n = 150, m = new double[] { 14, 17 }, len = 4, col = new[] { 2, 3, 4 }, stop = new double[] { -45, -2 } },
            new Layer { n = 96, m = new double[] { 19, 23 }, len = 7, col = new[] { 3, 4, 5 }, z = new[] { 0, 1.4 }, size = new[] { 0.15, 0.4 } },
            new Layer { n = 42, m = new double[] { 25, 29 }, len = 13, col = new[] { 3, 5, 7 }, z = new double[] { 2, 6.5 }, size = new[] { 0.6, 1.0 }, near = true },
        };

        // puddles on the wet floor: long thin strips that hold the sky, at depth y, from x0 to x1
        private sealed class Pool
        {
            public double x0, x1, y;
        }

        private static List<Pool> pools(double S)
        {
            var output = new List<Pool>(5);
            for (var i = 0; i < 5; i++)
            {
                double x = -150 + i * 66 + rand(S, i, 61) * 30, w = 16 + rand(S, i, 63) * 26;
                output.Add(new Pool { x0 = x, x1 = x + w, y = 3 + Math.Floor(rand(S, i, 62) * 3) });
            }
            return output;
        }

        private static Pool poolAt(List<Pool> P, double x, double y) => P.Find(pl => x >= pl.x0 + 2 && x <= pl.x1 - 2 && Math.Abs(y - pl.y) < 1.5);

        public override void drawBack(Painter p, double t, Opts o)
        {
            t = round(t * 3e4) / 3e4;
            var q = clip(p, META);
            var S = o.num("seed");
            var C = fit(o.colors("palette"), 8);
            var P = pools(S);
            // an overcast haze, thicker toward the ground, that hides the stars
            var haze = mix(C[0], C[1], 0.6);
            pass(p, META, -170, -0.5, (x, y, out_) =>
            {
                out_.c = haze;
                out_.a = 0.3 + 0.26 * smooth(-170, 0, y);
                out_.b = 1;
            });
            floor(q, t, S, C, P);
            for (var L = 0; L < 3; L++) layer(q, t, S, C, P, L, o.num("density"));
            mist(p, t, S, C);
        }

        public override void draw(Painter p, double t, Opts o)
        {
            t = round(t * 3e4) / 3e4;
            var q = clip(p, META);
            var S = o.num("seed");
            var C = fit(o.colors("palette"), 8);
            var P = pools(S);
            layer(q, t, S, C, P, 3, o.num("density"));
        }

        // one depth of rain: each slot falls a whole number of times a loop, somewhere new each time
        private static void layer(Painter q, double t, double S, int[] C, List<Pool> P, int L, double density)
        {
            var Ly = LAYERS[L];
            var sd = S * 11 + L;
            int c0 = C[Ly.col[0]], c1 = C[Ly.col[1]], c2 = C[Ly.col[2]];
            var len = Ly.len;
            var n = (int)round(Ly.n * density);
            var G = field(S + 21, 256, 128, new[] { 4, 8, 16 });
            var sweep = (256 * t) / D;
            var ink = new SplashInk { hot = C[6], cool = C[4], white = WHITE };
            trips(t, D, n, sd, Ly.m[0], Ly.m[1], (u, k, m, i) =>
            {
                var j = wrap(k, m);
                // gusts: sheets of heavier and lighter rain sweep across with the wind
                if (L < 2 && rand(sd, i, j, 7) > 0.35 + 1.3 * (sample(G, (-166 + rand(sd, i, j, 2) * 332) * 0.8 + sweep, 9 + L * 40) - 0.32)) return;
                var end = Ly.z != null ? Ly.z[0] + rand(sd, i, j, 1) * (Ly.z[1] - Ly.z[0]) : Ly.stop[0] + rand(sd, i, j, 1) * (Ly.stop[1] - Ly.stop[0]);
                double y0 = -172 - len, y = y0 + (end - y0) * u, x = -166 + rand(sd, i, j, 2) * 332 - (end - y) * SLANT;
                // far drops thin out before they end; near ones are whole
                var a = Ly.z != null ? 1 : Math.Min(1, (1 - u) * 5);
                if (len <= 2)
                {
                    q.dot(x, y, c2, a);
                    q.dot(x - UX, y - UY, c1, a * 0.8);
                }
                else
                {
                    q.line(x - UX * len, y - UY * len, x - UX * len * 0.45, y - UY * len * 0.45, c0, alphaFn(v => a * (0.35 + 0.65 * v)));
                    q.line(x - UX * len * 0.45, y - UY * len * 0.45, x - UX, y - UY, c1, a);
                    q.dot(x, y, c2, a);
                }
                // near drops catch the light
                if (Ly.near) q.glow(x, y - 2, 4, C[5], 0.12);
                if (Ly.z == null) return;
                // the drops before this one landed: a crown on the ground, or rings sliding apart along a puddle
                var dur = D / m;
                for (var back = 1; back < 4; back++)
                {
                    var age = u * dur + (back - 1) * dur;
                    if (age > 0.7) break;
                    var jp = wrap(k - back, m);
                    double z = Ly.z[0] + rand(sd, i, jp, 1) * (Ly.z[1] - Ly.z[0]), xp = -166 + rand(sd, i, jp, 2) * 332;
                    if (rand(sd, i, jp, 5) > (Ly.near ? 1 : 0.7)) continue;
                    var size = Ly.size[0] + ((z - Ly.z[0]) / (Ly.z[1] - Ly.z[0])) * (Ly.size[1] - Ly.size[0]);
                    var pool = Ly.near ? poolAt(P, xp, z) : null;
                    if (pool != null) rings(q, xp, pool, age, C);
                    else if (crown(q, xp, z, age, size, ink, rand(sd, i, jp, 4)) && Ly.near && age < 0.1) q.glow(xp, z - 1, 5, C[5], 0.3 * (1 - age / 0.1));
                }
            });
        }

        // a drop in a puddle: a bright point, then rings seen edge-on, so two short dashes sliding apart, twice
        private static readonly int[] SIDES = { -1, 1 };

        private static void rings(Painter q, double x, Pool pool, double age, int[] C)
        {
            var X = round(x);
            var y = pool.y;
            if (age < 0.05) q.px(X, y, C[7]);
            for (var r = 0; r < 2; r++)
            {
                double a = age - r * 0.16, u = a / 0.5;
                if (u <= 0 || u >= 1) continue;
                var w = round(1 + 7 * Math.Sqrt(u));
                var c = u < 0.4 && r == 0 ? C[6] : C[5];
                foreach (var s in SIDES)
                    for (var d = 0; d < (u < 0.6 ? 2 : 1); d++)
                    {
                        var px = X + s * (w - d);
                        if (px > pool.x0 && px < pool.x1) q.px(px, y, c);
                    }
            }
        }

        // the wet floor: a clean wet edge (a lit lip over a dark line), a dark sheen, puddle strips holding the sky
        private static void floor(Painter q, double t, double S, int[] C, List<Pool> P)
        {
            pass(q, META, 0, 9.5, (x, y, out_) =>
            {
                if (y < 1)
                {
                    out_.c = C[4];
                    out_.l = C[5];
                    out_.k = 0.08;
                    return;
                }
                if (y < 2)
                {
                    out_.c = C[1];
                    return;
                }
                out_.c = C[0];
                out_.a = 0.55;
                out_.b = 1;
                foreach (var pl in P)
                    if (x >= pl.x0 && x < pl.x1 && Math.Floor(y) == pl.y)
                    {
                        var edge = x < pl.x0 + 2 || x >= pl.x1 - 2;
                        out_.c = edge ? C[3] : C[4];
                        out_.a = 1;
                        out_.b = 0;
                        out_.l = C[5];
                        out_.k = 0.06;
                    }
            });
            // a glint that slides slowly along each puddle
            for (var i = 0; i < P.Count; i++)
            {
                var pl = P[i];
                var gx = round(pl.x0 + 3 + (pl.x1 - pl.x0 - 6) * (0.5 + 0.5 * sin((Math.PI * 2 * t) / D + i * 1.9)));
                q.px(gx, pl.y, C[6]);
                q.glow(gx, pl.y, 4, C[5], 0.2);
            }
        }

        // mist kicked up by the rain, drifting low along the ground: soft bands with lit crests
        private static void mist(Painter p, double t, double S, int[] C)
        {
            var M = field(S + 9, 256, 128, new[] { 4, 8, 16, 32 });
            var drift = (256 * t) / D;
            var crest = mix(C[4], C[5], 0.5);
            double dens(double x, double y)
            {
                var prof = smooth(-22, -4, y) * (1 - smooth(7, 10, y));
                return prof * (0.62 + (sample(M, x * 0.45 + drift, y * 4 + 30) - 0.5) * 2);
            }
            pass(p, META, -20, 9, (x, y, out_) =>
            {
                var d = dens(x, y);
                if (d < 0.28) return;
                var th = bayer(x, y) * 0.06;
                out_.b = 1;
                if (d > 0.46 + th && dens(x, y - 1) < 0.43)
                {
                    out_.c = crest;
                    out_.a = 0.5;
                }
                else
                {
                    out_.c = d > 0.58 + th ? C[4] : C[3];
                    out_.a = clamp((d - 0.28) * 1.6) * 0.5;
                }
                out_.l = C[4];
                out_.k = (d - 0.3) * 0.1;
            });
        }
    }
}
