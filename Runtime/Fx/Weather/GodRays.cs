// The banded light (posterized steps from a hot core to the edges, fine strands through it, light laid over the top)
// is adapted from Sprite Fusion's open-source holy light (https://www.spritefusion.com/pixel-art-vfx/holy-light),
// MIT License, Copyright (c) 2026 Hugo Duprez.
// port-of: src/fx/weather/god-rays.js@5902f1d614ec621a4516cf3bccfa5d1a8ecb3c5a
using System;
using System.Collections.Generic;
using static PixelFx.Px;
using static PixelFx.Effects.WeatherLib;

namespace PixelFx.Effects
{
    public sealed class GodRays : Effect
    {
        public const string ID = "weather/god-rays";

        private static readonly Meta META = new Meta
        {
            name = "God rays",
            desc = "Shafts of light slant down from high on the left, breathing and swaying, pooling on the floor, as drifting dust motes light up whenever they cross a beam.",
            tags = new[] { "weather", "god rays", "light", "sunbeam", "dust", "ambient", "loop" },
            size = new double[] { 320, 180 },
            origin = new double[] { 160, 170 },
            duration = 10,
            loop = true,
            fps = 30,
            bg = "sky",
            options = new Opts
            {
                ["palette"] = new[] { "#1a1208", "#3a2810", "#7a5a24", "#c89a44", "#f2d27a", "#fff2c4", "#ffffff" },
                ["seed"] = 3.0,
            },
        };

        public override Meta meta => META;

        private const double D = 10, SX = -230, SY = -300;
        private const int W = 320;
        // the fan's axis (down and to the right) and its normal; a pixel's place across the fan is its angle from it
        private static readonly double AX = cos(0.94), AY = sin(0.94), NX = -AY, NY = AX;

        // the shafts: angle off the axis, half width (radians), strength, breathing (cycles a loop), sway
        private sealed class Shaft
        {
            public double c, h, k, b, sw;
        }

        private static readonly Shaft[] SHAFTS =
        {
            new Shaft { c = -0.27, h = 0.03, k = 0.65, b = 1, sw = 0.006 },
            new Shaft { c = -0.17, h = 0.022, k = 0.55, b = 2, sw = 0.005 },
            new Shaft { c = -0.07, h = 0.05, k = 1, b = 1, sw = 0.008 },
            new Shaft { c = 0.03, h = 0.018, k = 0.6, b = 3, sw = 0.004 },
            new Shaft { c = 0.12, h = 0.042, k = 0.85, b = 2, sw = 0.007 },
            new Shaft { c = 0.23, h = 0.026, k = 0.6, b = 1, sw = 0.005 },
        };

        // a Float32Array in JS
        private static readonly float[] STR = new float[512];

        // light at a point: the shafts it's in, softened at their edges, fading with distance, threaded with strands
        private static double lightAt(double x, double y, List<Shaft> sh)
        {
            double dx = x - SX, dy = y - SY, r = dx * AX + dy * AY, ang = (dx * NX + dy * NY) / r;
            double e = 0;
            foreach (var s in sh)
            {
                var q = Math.Abs(ang - s.c) / s.h;
                if (q < 1) e += s.k * pow(1 - q * q, 1.5);
            }
            if (e <= 0) return 0;
            double strand = STR[(int)clamp(Math.Floor((ang + 0.36) * 700), 0, 511)], fall = clamp(1.25 - (r - 230) / 420);
            return e * fall * (0.7 + 0.45 * strand);
        }

        public override void drawBack(Painter p, double t, Opts o)
        {
            var q = clip(p, META);
            var S = o.num("seed");
            var C = fit(o.colors("palette"), 7);
            var sh = shafts(t, S);
            // dark air the light falls through, a dark floor it lands on; each beam posterized into a white-hot core, a
            // gold body and a soft translucent edge, brightest near the sun and fading as it falls
            var L = new int[C.Length];
            for (var i = 0; i < C.Length; i++) L[i] = mix(C[0], C[i], 0.75);
            var n = sh.Count;
            // Float32Arrays in JS
            float[] SC = new float[n], SI = new float[n], SK = new float[n];
            for (var j = 0; j < n; j++)
            {
                SC[j] = (float)sh[j].c;
                SI[j] = (float)(1 / sh[j].h);
                SK[j] = (float)sh[j].k;
            }
            rows(p, META, -170, 9, (y, R) =>
            {
                var floor = y > 0;
                double dy = y - SY, air = floor ? 0.8 : 0.66, boost = floor ? 1.6 : 1;
                double r = (-160 + 0.5 - SX) * AX + dy * AY, nn = (-160 + 0.5 - SX) * NX + dy * NY;
                for (var i = 0; i < R.w; i++)
                {
                    R.a[i] = (float)air;
                    R.b[i] = 1;
                    R.c[i] = C[0];
                }
                for (var i = 0; i < W; i++, r += AX, nn += NX)
                {
                    var ang = nn / r;
                    double e = 0;
                    for (var j = 0; j < n; j++)
                    {
                        var q2 = (ang - SC[j]) * SI[j];
                        if (q2 > -1 && q2 < 1)
                        {
                            var w = 1 - q2 * q2;
                            e += SK[j] * w * Math.Sqrt(w);
                        }
                    }
                    if (e <= 0) continue;
                    var fall = 1.35 - (r - 200) / 330;
                    var si = i32((ang + 0.36) * 700);
                    e *= (fall > 1 ? 1 : fall < 0 ? 0 : fall) * (0.7 + 0.45 * STR[si < 0 ? 0 : si > 511 ? 511 : si]) * boost;
                    if (e < 0.06) continue;
                    var lv = e > 1.05 ? 6 : e > 0.78 ? 5 : e > 0.52 ? 4 : e > 0.3 ? 3 : 2;
                    R.c[i] = floor ? C[lv] : L[lv];
                    R.a[i] = (float)(floor ? 0.85 : Math.Min(0.78, 0.12 + e * 0.5));
                    R.l[i] = C[4];
                    R.k[i] = (float)(e * (floor ? 0.32 : 0.26));
                }
            });
            // the sun's glare where the beams come in
            q.glow(-168, -178, 130, C[3], 0.3);
            q.glow(-168, -178, 50, C[5], 0.35);
            motes(q, t, S, C, sh, false);
        }

        public override void draw(Painter p, double t, Opts o)
        {
            var q = clip(p, META);
            var S = o.num("seed");
            var C = fit(o.colors("palette"), 7);
            motes(q, t, S, C, shafts(t, S), true);
        }

        // each shaft breathes and sways on whole cycles; the strands drift slowly across the beams
        private static List<Shaft> shafts(double t, double S)
        {
            for (var i = 0; i < 512; i++)
            {
                var a = i / 512.0;
                STR[i] = (float)(0.5 + 0.5 * sin(a * 190 + sin((TAU * t) / D) * 2 + S) * sin(a * 77 - (TAU * t) / D + S * 2));
            }
            var output = new List<Shaft>(SHAFTS.Length);
            for (var i = 0; i < SHAFTS.Length; i++)
            {
                var s = SHAFTS[i];
                output.Add(new Shaft { c = s.c + s.sw * sin((TAU * t) / D + i * 1.3), h = s.h * (1 + 0.15 * sin((TAU * s.b * t) / D + i)), k = s.k * (0.72 + 0.28 * sin((TAU * s.b * t) / D + i * 2.1)) });
            }
            return output;
        }

        // dust motes drifting slowly, invisible in the dark, catching the light as they cross a beam
        private static void motes(Painter q, double t, double S, int[] C, List<Shaft> sh, bool front)
        {
            for (var i = front ? 0 : 50; i < (front ? 50 : 160); i++)
            {
                double R(double kk) => rand(S, i, kk);
                double n1 = 1 + Math.Floor(R(1) * 2), n2 = 1 + Math.Floor(R(2) * 2);
                double x = -170 + R(3) * 340 + (8 + R(4) * 14) * sin((TAU * n1 * t) / D + R(5) * TAU), y = -170 + R(6) * 172 + (6 + R(7) * 10) * sin((TAU * n2 * t) / D + R(8) * TAU) + 4 * sin((TAU * 3 * t) / D + i);
                var e = lightAt(x, y, sh);
                if (e < 0.12) continue;
                var big = front && R(9) < 0.5;
                var k = Math.Min(1, e);
                q.px(x, y, k > 0.6 ? WHITE : k > 0.3 ? C[5] : C[4]);
                if (big && k > 0.5)
                {
                    q.px(x + 1, y, C[4]);
                    q.px(x, y + 1, C[4]);
                }
                q.glow(x, y, big ? 6 : 4, C[4], 0.4 * k);
            }
        }
    }
}
