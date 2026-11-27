// port-of: src/fx/nature/toxic-puddle.js@0b2c48177c9583fc2209d40d7ef2a14a39eb69d4
using System;
using static PixelFx.Px;

namespace PixelFx.Effects
{
    public sealed class ToxicPuddle : Effect
    {
        public const string ID = "nature/toxic-puddle";

        private static readonly Meta META = new Meta
        {
            name = "Toxic puddle",
            desc = "Black tar lit from inside by chartreuse veins and a glowing rim, an oily sheen drifting on it; glossy bubbles dome, stretch and pop, vapour curls up in fraying ribbons.",
            tags = new[] { "nature", "poison", "toxic", "sludge", "tar", "puddle", "hazard", "ground", "loop" },
            size = new double[] { 176, 100 },
            origin = new double[] { 88, 86 },
            duration = 4,
            loop = true,
            fps = 30,
            bg = "ground",
            options = new Opts
            {
                ["palette"] = new[] { "#06070a", "#0c100c", "#141a10", "#1e2814", "#2e3c18", "#5a7a1c", "#a6d42a", "#ecff86" },
                ["sheen"] = new[] { "#2a1648", "#5a2e8e", "#1e7a86", "#6adccc" },
                ["width"] = 42.0,
                ["seed"] = 2.0,
            },
        };

        public override Meta meta => META;

        private const double D = 4;
        private static readonly int GREY = hex("#b4b8ae");

        // the surface height above the floor at x: a heavy lens of tar, slow swells rolling through it
        private static double surf(double x, double W, double t)
        {
            double d = Math.Min(1, Math.Abs(x) / W), ph = (TAU * t) / D;
            double lens = Math.Sqrt(1 - d * d) * 6.6 + (d > 0.8 ? 1.6 * smooth(0.8, 0.9, d) : 0);
            double swell = pow(Math.Max(0, sin(x * 0.09 - ph)), 6) * 1.2 + pow(Math.Max(0, sin(x * 0.06 + ph * 2 + 1)), 8) * 0.9;
            return -round(lens + swell * (1 - d));
        }

        // the pool: an oily skin with a violet and teal sheen sliding over it, black depths threaded with veins of light,
        // a chartreuse rim glowing where the tar meets the floor
        private static void pool(Painter p, int[] C, int[] Sh, double W, double t, double seed)
        {
            var ph = t / D;
            for (var x = Math.Floor(-W - 1); x <= Math.Ceiling(W + 1); x++)
            {
                var d = Math.Abs(x + 0.5) / W;
                if (d > 1.03) continue;
                double top = surf(x + 0.5, W, t);
                double oil = 0.6 * tileNoise(x * 0.08, ph * 4, 0, 4, seed) + 0.6 * tileNoise(x * 0.11 - ph * 4, 1, 4, 0, seed + 1);
                double hue = tileNoise(x * 0.05, ph * 2 + 7, 0, 2, seed + 3);
                for (var y = top; y <= 2; y++)
                {
                    if ((y == 2 && d > 0.75) || (y == 1 && d > 0.9)) continue;
                    int c;
                    if (d > 0.93 && y <= 0) c = y == top ? C[7] : C[6];
                    else if (y == top)
                    {
                        // the skin catches light along its top: a lit edge, the sheen sliding over it, specular glints running along
                        var glint = Math.Abs((((x * 0.07 - ph * 3) % 1) + 1) % 1 - 0.5) < 0.012 || rand(x, Math.Floor(t * 10)) < 0.015;
                        c = glint ? WHITE : oil > 0.55 ? (hue > 0 ? Sh[3] : Sh[2]) : oil > 0.15 ? (hue > 0 ? Sh[1] : C[5]) : C[5];
                        if (glint) p.light(x, y, C[7], 0.5);
                    }
                    else if (y == top + 1) c = oil > 0.4 ? Sh[0] : C[3];
                    else if (y >= 1) c = C[0];
                    else
                    {
                        // cracks of light under the crust, writhing slowly and swelling brighter and dimmer in a slow pulse
                        double pulse = 0.5 + 0.5 * sin((TAU * t) / D + x * 0.03);
                        double v = Math.Abs(tileNoise(x * 0.09, y * 0.75 + ph * 4, 0, 4, seed + 7) + 0.2 * sin((TAU * t * 2) / D + x * 0.15));
                        double w = 0.6 + 0.6 * pulse;
                        c = v < 0.035 * w ? C[7] : v < 0.08 * w ? C[6] : v < 0.14 * w ? C[4] : C[1];
                        if (v < 0.08 * w) p.light(x, y, C[6], 0.25 + 0.3 * pulse);
                    }
                    p.px(x, y, c);
                }
                if (d > 0.9 && d <= 1.03) p.px(x, top - 1, C[1]);
            }
            // the glow bleeding out onto the floor at both lips
            foreach (var s in new[] { -1, 1 })
                for (var k = 1; k <= 6; k++) p.dot(s * (W + k), 0, k < 3 ? C[6] : C[5], 1 - k / 7.0);
        }

        // fat bubbles: dome up dark and glossy, stretch thin as light shows through their tops, pop in a ripple ring
        // and a spatter of tar, and loose a ribbon of vapour
        private static void bubbles(Painter p, int[] C, int[] Sh, double W, double t, double seed)
        {
            cycle(t, D, 8, seed, g => g.range(2.4, 3.2), (age, L, R, _) =>
            {
                double swell = R.range(1, 1.6), x = R.range(-0.7, 0.7) * W, rmax = R.range(4.5, 8), sy = surf(x, W, t) + 0.5;
                if (age < swell)
                {
                    double k = age / swell, st = smooth(0.65, 1, k), gr = ease.outCubic(Math.Min(1, k * 1.3));
                    double rx = rmax * gr * (1 - 0.18 * st), ry = rmax * gr * (1 + 0.5 * st);
                    int X = roundi(x), Y = roundi(sy);
                    var inner = 0.35 + 0.65 * k;
                    for (var j = -Math.Ceiling(ry) - 1; j <= 0; j++)
                        for (var i = -Math.Ceiling(rx) - 1; i <= Math.Ceiling(rx) + 1; i++)
                        {
                            var dd = hypot(i / Math.Max(0.6, rx), j / Math.Max(0.6, ry));
                            if (dd > 1.1) continue;
                            // a dark glossy skin with chartreuse light glowing up through it, strongest low in the middle
                            int c;
                            if (dd > 0.9) c = C[0];
                            else if (dd < 0.55 * inner && j > -ry * 0.75) c = dd < 0.3 * inner ? C[6] : C[5];
                            else if (dd < 0.8 * inner) c = C[4];
                            else c = j < -ry * 0.5 ? C[2] : C[3];
                            p.px(X + i, Y + j, c);
                        }
                    // the gloss: a curved band of sheen on its upper left, a bright highlight
                    if (rx > 1.8)
                        for (var a = 3.5; a < 4.7; a += 0.16)
                            p.px(X + cos(a) * rx * 0.68, Y + sin(a) * ry * 0.68, a < 3.9 ? Sh[3] : a < 4.3 ? C[7] : Sh[1]);
                    if (rx > 1.2)
                    {
                        p.px(X - roundi(rx * 0.35), Y - roundi(ry * 0.62), WHITE);
                        p.px(X - roundi(rx * 0.35) + 1, Y - roundi(ry * 0.62), C[7]);
                    }
                    p.glow(x, sy - ry * 0.5, 7 + rx * 1.4, C[6], (0.2 + 0.35 * st) * gr);
                    return;
                }
                var e = age - swell;
                // the pop: a ring rippling out flat across the tar, a flash of the light inside, spatter
                if (e < 0.3)
                {
                    double k = e / 0.3, rr = 2 + 14 * ease.outCubic(k);
                    for (double a = 0; a < TAU; a += 0.5 / rr)
                    {
                        double rx2 = x + cos(a) * rr, ry2 = sy + sin(a) * rr * 0.22;
                        if (Math.Abs(rx2) < W * 0.95) p.dot(rx2, ry2, k < 0.4 ? WHITE : k < 0.7 ? C[7] : C[6], (1 - k) * 1.4);
                    }
                    p.glowRing(x, sy, rr, 3, C[6], 0.35 * (1 - k));
                    if (e < 0.1) p.glow(x, sy - 2, 18, C[6], 0.7 * (1 - e / 0.1));
                }
                for (var j = 0; j < 7; j++)
                {
                    double vx = (rand(j, seed, round(x * 10)) - 0.5) * 80, vy = -45 - rand(j, seed + 3, round(x * 10)) * 70;
                    var (dx, dy) = fly(x, sy - 2, vx, vy, e, 420);
                    if (dy < sy && e < 0.6)
                    {
                        p.px(dx, dy, C[1]);
                        p.px(dx, dy - 1, (j & 1) != 0 ? Sh[3] : C[6]);
                    }
                }
                ribbon(p, C, x, sy - 2, e, L - swell, R, 0.9);
            });
        }

        // vapour: a thin ribbon that curls up off the tar, then frays into wisps that wander apart and fade
        private static void ribbon(Painter p, int[] C, double x0, double y0, double age, double life, Rng R, double k)
        {
            double u = age / life, len = R.range(16, 26), rise = R.range(9, 14), amp = R.range(2, 4.5), w = R.range(0.18, 0.3), ph = R.range(0, TAU);
            double head = rise * age, tail = Math.Max(0, head - len), fray = smooth(0.35, 0.85, u), fade = smooth(0, 0.12, u) * (1 - smooth(0.5, 1, u)) * k;
            if (fade < 0.02) return;
            var n = fray > 0.05 ? 3 : 1;
            for (var h = tail; h <= head; h += 0.5)
            {
                double s = (h - tail) / Math.Max(1, head - tail), cx = x0 + amp * sin(h * w + ph + age * 1.6) * (0.3 + s), y = y0 - h, a = fade * sin(Math.PI * s) * 0.45;
                // lit from below by the pool: green and bright low down, greying as it climbs and frays
                double lit = Math.Max(0, 1 - h / 22) * (1 - 0.6 * fray);
                var VAP = mix(GREY, C[6], 0.75 * lit);
                for (var q = 0; q < n; q++)
                {
                    // each wisp wanders off on its own slow curl as the ribbon frays
                    var off = n == 1 ? 0 : fray * s * (q - 1) * 3 + fray * 2.5 * sin(h * (0.35 + q * 0.17) + ph * (q + 1) + age * 2);
                    p.blend(cx + off, y, VAP, a * (n == 1 ? 1 : 0.65 - 0.25 * fray) * (0.8 + 0.4 * lit));
                }
            }
        }

        public override void drawBack(Painter p, double t, Opts o)
        {
            int[] C = fit(o.colors("palette"), 8), Sh = fit(o.colors("sheen"), 4);
            double W = o.num("width"), S = o.num("seed"), pulse = 0.85 + 0.15 * sin((TAU * t * 2) / D);
            // the light comes from inside the pool and its rim
            p.glow(0, -3, W * 1.25, C[5], 0.22 * pulse);
            p.glow(0, -10, W * 1.1, C[6], 0.1 * pulse);
            foreach (var s in new[] { -1, 1 }) p.glow(s * W, -1, 12, C[6], 0.35 * pulse);
            pool(p, C, Sh, W, t, S);
        }

        public override void draw(Painter p, double t, Opts o)
        {
            int[] C = fit(o.colors("palette"), 8), Sh = fit(o.colors("sheen"), 4);
            double W = o.num("width"), S = o.num("seed");
            bubbles(p, C, Sh, W, t, S * 7 + 1);
            // a steady breath of vapour ribbons off the whole pool
            cycle(t, D, 9, S * 13 + 4, g => g.range(2.4, 3.4), (age, L, R, _) =>
            {
                var x = R.range(-0.85, 0.85) * W;
                ribbon(p, C, x, surf(x, W, t) - 1, age, L, R, 0.75);
            });
        }
    }
}
