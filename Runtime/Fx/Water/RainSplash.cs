// The streaks falling in (a dim body, a bright head) follow Sprite Fusion's open-source rain
// (https://www.spritefusion.com/pixel-art-vfx/rain), MIT License, Copyright (c) 2026 Hugo Duprez.
// port-of: src/fx/water/rain-splash.js@fc0377abdffa8813dd7b738c614238958149c5e6
using System;
using System.Collections.Generic;
using static PixelFx.Px;
using static PixelFx.Effects.WaterLib;

namespace PixelFx.Effects
{
    public sealed class RainSplash : Effect
    {
        public const string ID = "water/rain-splash";

        private static readonly Meta META = new Meta
        {
            name = "Rain splash",
            desc = "A low close-up on one puddle in the rain: big drops land in crowns that throw beads and a rebound jet, rings spread and interfere, a lamp's reflection wobbles on the water.",
            tags = new[] { "water", "rain", "splash", "puddle", "close-up", "ambient", "loop" },
            size = new double[] { 176, 80 },
            origin = new double[] { 88, 50 },
            duration = 2.4,
            loop = true,
            fps = 30,
            bg = "ground",
            options = new Opts { ["palette"] = WATER, ["seed"] = 9.0 },
        };

        public override Meta meta => META;

        private const double SY = 0.3, RX = 92, G = 640, LAMP = 34;
        private const int N = 8;
        private static double D => META.duration;

        // a big drop: where it lands on the puddle (x across, z into it), when, how tall its crown stands; a, R, k: its
        // age, ring radius and ring strength at the frame being drawn
        private sealed class Big
        {
            public double x, z, t0, H, J, spin, a, R, k;
            public int i;
        }

        private static List<Big> drops(double S)
        {
            var output = new List<Big>(N);
            for (var i = 0; i < N; i++)
                output.Add(new Big
                {
                    x = (rand(i, S) - 0.5) * 120, z = (rand(i, S + 1) - 0.5) * 50, t0 = ((i + 0.25 * rand(i, S + 2)) / N) * D,
                    H = 10 + 4 * rand(i, S + 3), J = 7 + 4 * rand(i, S + 4), spin = rand(i, S + 5) * TAU, i = i,
                });
            return output;
        }

        private static double ageOf(double t, double t0) => (((t - t0) % D) + D) % D;
        // a ring's radius and strength at age a
        private static double ringR(double a) => 3 + 34 * pow(a / 1.8, 0.7);
        private static double ringK(double a) => a < 1.8 ? 1.3 * pow(1 - a / 1.8, 1.3) * Math.Min(1, a / 0.06) : 0;
        // the crown at age a: how high its walls stand and how wide its foot is
        private static double crownH(double a, double H) => H * pow(sin(Math.PI * clamp(a / 0.3)), 0.8) * (a < 0.3 ? 1 : 0);
        private static double crownR(double a) => 1.5 + 4.5 * Math.Sqrt(clamp(a / 0.3));
        // the rebound jet: up and back down after the crown has fallen
        private static double jetH(double a, double J) => a > 0.26 && a < 0.56 ? J * sin((Math.PI * (a - 0.26)) / 0.3) : 0;

        // the water's height at a point: every ring's swell summed, so where two cross they add and cancel
        private static double field(double x, double z, List<Big> list)
        {
            double h = 0;
            foreach (var q in list)
            {
                var dx = x - q.x;
                if (dx > q.R + 10 || dx < -q.R - 10) continue;
                double d = hypot(dx, z - q.z) - q.R, w = 3.6 + q.a * 3;
                if (d > 2 * w || d < -3 * w) continue;
                h += q.k * cos(d * 1.1) * exp(-pow(d / w, 2));
            }
            return h;
        }

        public override void drawBack(Painter p, double t, Opts o)
        {
            var C = fit(o.colors("palette"), 8);
            double S = o.num("seed"), ry = RX * SY, ph = t / D;
            var list = new List<Big>();
            foreach (var q in drops(S))
            {
                q.a = ageOf(t, q.t0);
                if (q.a >= 1.8) continue;
                q.R = ringR(q.a);
                q.k = ringK(q.a);
                list.Add(q);
            }
            for (var Y = Math.Floor(-ry); Y < ry; Y++)
            {
                double y = Y + 0.5, z = y / SY, far = (y + ry) / (2 * ry);
                var act = list.FindAll(q => Math.Abs(z - q.z) <= q.R + 12);
                // the lamp's reflection on this row: a dash of light, its width shimmering, pushed about by the swell
                var dashW = (1.5 + far * 4) * (0.35 + 0.65 * (0.5 + 0.5 * sin(Y * 1.73 + ph * TAU * 3 + sin(Y * 0.61) * 3)));
                double hPrev = 0;
                for (var X = -88; X < 88; X++)
                {
                    double x = X + 0.5, d = pow(x / RX, 2) + pow(y / ry, 2);
                    if (d > 1) continue;
                    var edge = Math.Min(1, (1 - d) * 6);
                    // the puddle: dark see-through water, the far part holding a little of the sky
                    p.blend(x, y, C[0], (0.62 + 0.2 * far) * edge);
                    if (far < 0.45) p.blend(x, y, C[2], 0.3 * (1 - far / 0.45) * edge);
                    // its swell: every ring summed, so crests catch the light, troughs go dark, and crossings beat
                    var h = act.Count > 0 ? field(x, z, act) : 0;
                    var hx = h - hPrev;
                    hPrev = h;
                    if (h > 0.24) p.blend(x, y, h > 0.75 ? C[5] : C[4], Math.Min(0.95, (h - 0.24) * 2.2) * edge);
                    else if (h < -0.4) p.blend(x, y, C[0], Math.Min(0.85, (-h - 0.4) * 1.8) * edge);
                    if (x < LAMP - 14 || x > LAMP + 14) continue;
                    var lx = Math.Abs(x - LAMP - hx * 9 - sin(y * 0.8 + ph * TAU * 2) * 1.4);
                    if (lx < dashW)
                    {
                        var k = (1 - lx / dashW) * edge;
                        p.px(X, Y, k > 0.72 ? WHITE : k > 0.35 ? C[6] : C[5]);
                        p.light(x, y, C[5], 0.2 * k);
                    }
                }
            }
            // the far rim of the puddle catches the light
            for (var X = -82; X < 82; X++)
            {
                double x = X + 0.5, y = -Math.Sqrt(Math.Max(0, 1 - pow(x / RX, 2))) * ry;
                p.px(X, y + 0.5, Math.Abs(x - LAMP) < 10 ? C[6] : C[3]);
            }
            // the back halves of the crowns, behind their own front walls
            foreach (var q in drops(S)) crown(p, C, q, ageOf(t, q.t0), true);
        }

        // a crown: a ring of fingers thrown up round the drop's hole, a bead on each tip until they tear away
        private static void crown(Painter p, int[] C, Big q, double a, bool back)
        {
            var h = crownH(a, q.H);
            if (h < 1) return;
            double r0 = crownR(a), cy = q.z * SY;
            var ink = back ? colorFn(u => u > 0.7 ? C[5] : C[3]) : colorFn(u => u > 0.75 ? WHITE : u > 0.35 ? C[6] : C[5]);
            for (var f = 0; f < 10; f++)
            {
                double ang = q.spin + (f / 10.0) * TAU, s = sin(ang);
                if ((s < 0) != back) continue;
                double tip = h * (0.75 + 0.25 * rand(q.i, f, 7)), lean = 0.35 * tip, x0 = q.x + cos(ang) * r0, y0 = cy + s * r0 * SY;
                double x1 = q.x + cos(ang) * (r0 + lean), y1 = cy + s * (r0 + lean) * SY - tip;
                p.line(x0, y0, x1, y1, ink);
                if (a > 0.08 && a < 0.17) p.px(x1, y1 - 1, back ? C[5] : WHITE);
            }
            if (!back) p.glow(q.x, cy - h * 0.6, 6 + h * 0.6, C[5], 0.3 * (h / q.H));
        }

        public override void draw(Painter p, double t, Opts o)
        {
            var C = fit(o.colors("palette"), 8);
            var S = o.num("seed");
            foreach (var q in drops(S))
            {
                double a = ageOf(t, q.t0), cy = q.z * SY;
                // falling in: a streak dropping into the frame just before it lands
                var pre = D - a;
                if (pre < 0.14 && cy - pre * 520 - 10 > -48)
                {
                    var y = cy - pre * 520;
                    p.line(q.x, y - 10, q.x, y - 4, C[4]);
                    p.line(q.x, y - 4, q.x, y, C[6]);
                }
                // the hit: a white fleck and a flash of light, then the crown
                if (a < 0.05)
                {
                    p.px(q.x, cy, WHITE);
                    p.glow(q.x, cy - 2, 12, C[5], 0.5 * (1 - a / 0.05));
                }
                crown(p, C, q, a, false);
                // beads torn off the crown's tips arc out and fall back, each with a fleck and a little ring
                if (a > 0.16 && a < 0.8)
                    for (var f = 0; f < 10; f += 2)
                    {
                        double ang = q.spin + (f / 10.0) * TAU, tip = crownH(0.16, q.H) * (0.75 + 0.25 * rand(q.i, f, 7)), r0 = crownR(0.16) + tip * 0.35;
                        double v = 22 + 18 * rand(q.i, f, 8), vh = 40 + 30 * rand(q.i, f, 9), tt = a - 0.16, hh = tip + vh * tt - 0.5 * G * tt * tt;
                        double bx = q.x + cos(ang) * (r0 + v * tt), bz = q.z + sin(ang) * (r0 + v * tt), by = bz * SY;
                        if (hh > 0) bead(p, bx, by - hh, cos(ang) * v, -(vh - G * tt) + sin(ang) * v * SY, rand(q.i, f, 10) < 0.4 ? 2 : 1, C);
                        else
                        {
                            double land = (vh + Math.Sqrt(vh * vh + 2 * G * tip)) / G, since = tt - land;
                            if (since < 0.05) p.px(bx, by, WHITE);
                            if (since < 0.35) ring(p, bx, by, 1 + since * 12, SY, 1 - since / 0.35, C, n: 1, half: 1, seed: q.i * 10 + f);
                        }
                    }
                // the rebound jet, with a bead that pinches off its top and drops back
                var jh = jetH(a, q.J);
                if (jh > 0.8)
                {
                    p.line(q.x, cy - 1, q.x, cy - jh, colorFn(u => u > 0.6 ? WHITE : C[6]));
                    p.px(q.x + 1, cy - 1, C[5]);
                    if (a < 0.41) p.circle(q.x, cy - jh - 0.5, 1.2, C[6]);
                    p.glow(q.x, cy - jh * 0.6, 6, C[5], 0.3);
                }
                double ba = a - 0.41, bh = q.J + 1 + 24 * ba - 0.5 * G * ba * ba;
                if (ba > 0 && bh > 0)
                {
                    p.circle(q.x, cy - bh, 1.1, C[6]);
                    p.px(q.x, cy - bh - 1, WHITE);
                }
            }
            // the near halves of the main rings, crisp, so each splash has its own edge in the swell
            foreach (var q in drops(S))
            {
                var a = ageOf(t, q.t0);
                if (a < 1.8) ring(p, q.x, q.z * SY, ringR(a), SY, 0.75 * ringK(a), C, n: 1, half: 1, hot: a < 0.1, seed: q.i, wob: 0.5 + a);
            }
            // finer rain dimpling the water, and a few streaks falling past
            cycle(t, D, 16, S + 20, 0.5, (age, life, r, _) =>
            {
                double x = r.range(-80, 80), z = r.range(-26, 26), y = z * SY, s = age - 0.1;
                if (s < 0)
                {
                    var yy = y - (0.1 - age) * 600;
                    if (yy - 6 < -48) return;
                    p.line(x, yy - 6, x, yy, colorFn(u => u > 0.6 ? C[5] : C[3]));
                }
                else if (s < 0.4 && pow(x / RX, 2) + pow(y / (RX * SY), 2) < 0.9)
                {
                    if (s < 0.04) p.px(x, y, C[6]);
                    ring(p, x, y, 1 + s * 9, SY, 0.8 * (1 - s / 0.4), C, n: 1, half: 1, seed: 40);
                }
            });
            // the lamp's glow on the water
            p.glow(LAMP, -6, 30, C[4], 0.16);
        }
    }
}
