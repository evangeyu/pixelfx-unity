// port-of: src/fx/nature/poison-cloud.js@f045358ea239e5ba376008fd018b8aa7a4f4eb1f
using System;
using System.Collections.Generic;
using static PixelFx.Px;

namespace PixelFx.Effects
{
    public sealed class PoisonCloud : Effect
    {
        public const string ID = "nature/poison-cloud";

        private static readonly Meta META = new Meta
        {
            name = "Poison cloud",
            desc = "A miasma hugging the floor: ragged sheets of gas lit yellow-green from within, fading to violet, creep out in tongues that curl over at their tips; plumes twist up as ribbons.",
            tags = new[] { "nature", "poison", "gas", "cloud", "miasma", "toxic", "area", "ground", "loop" },
            size = new double[] { 256, 100 },
            origin = new double[] { 128, 86 },
            duration = 4,
            loop = true,
            fps = 30,
            bg = "ground",
            options = new Opts
            {
                ["palette"] = new[] { "#0e0816", "#24123a", "#3e2056", "#5a3a62", "#6a6a3a", "#96aa30", "#cce040", "#f4ffa0" },
                ["spread"] = 1.0,
                ["seed"] = 3.0,
            },
        };

        public override Meta meta => META;

        private const double D = 4;

        private sealed class Sheet
        {
            public double h, e, a;
            public int dim, flow, n;
            public bool back;
        }

        // sheets of gas, back to front: how tall, how wide, how thick, how much dimmer, how fast their edges flow
        private static readonly Sheet[] SHEETS =
        {
            new Sheet { h = 36, e = 0.84, a = 0.46, dim = 2, flow = 4, n = 2, back = true },
            new Sheet { h = 26, e = 0.96, a = 0.5, dim = 1, flow = 8, n = 2, back = true },
            new Sheet { h = 16, e = 1.04, a = 0.56, dim = 0, flow = 8, n = 3, back = false },
        };

        private sealed class Tongue
        {
            public int s;
            public double q, x, h;
        }

        // tongues creeping out along the floor from the middle: where each one's front is, how tall, how far along
        private static List<Tongue> tongues(Sheet sh, int si, double E, double ph)
        {
            var out_ = new List<Tongue>();
            foreach (var s in new[] { -1, 1 })
                for (var i = 0; i < sh.n; i++)
                {
                    var q = (ph + (double)i / sh.n + si * 0.17 + (s > 0 ? 0.5 / sh.n : 0)) % 1;
                    out_.Add(new Tongue { s = s, q = q, x = s * E * (0.3 + 0.82 * q), h = sh.h * (0.75 - 0.45 * q) });
                }
            return out_;
        }

        // a sheet's height above the floor at x: flat through the middle, falling away at its ends, its top torn by
        // noise that flows outward, raised behind each tongue's front
        private static double height(Sheet sh, int si, double E, double x, double ph, List<Tongue> T, double seed)
        {
            double ax = Math.Abs(x), env = 1 - smooth(0.5, 1, ax / (E * sh.e)), r = tileNoise(ax * 0.07 - ph * sh.flow, si * 3.7, sh.flow, 0, seed + si);
            var h = sh.h * env * (0.55 + 0.45 * r);
            foreach (var g in T)
            {
                var behind = g.s * (g.x - x);
                if (behind < -1.5 || behind > 30) continue;
                h = Math.Max(h, g.h * Math.Sqrt(Math.Max(0, 1 - behind / 30)) * smooth(-1.5, 1.5, behind) * (1 - smooth(0.75, 1, g.q)));
            }
            return h;
        }

        // one sheet: brightest down at the floor where it's lit from within, darkening to violet toward its torn top,
        // streaked in thin layers, a pale rim along its edge
        private static void sheet(Painter p, int[] C, Sheet sh, int si, double E, double t, double seed)
        {
            double ph = t / D;
            var T = tongues(sh, si, E, ph);
            int d = sh.dim, X = (int)Math.Ceiling(E * 1.25);
            for (var x = -X; x <= X; x++)
            {
                var H = height(sh, si, E, x + 0.5, ph, T, seed);
                if (H < 0.6) continue;
                var top = -roundi(H);
                for (var y = top; y <= 1; y++)
                {
                    double v = clamp(-y / H), streak = 0.7 + 0.3 * tileNoise(x * 0.05 - ph * sh.flow * sign(x != 0 ? x : 1), y * 0.55, sh.flow, 0, seed + 9 + si);
                    double lv = v - (streak - 0.7) * 0.6;
                    var c = y == top ? C[Math.Max(1, 4 - d)] : lv < 0.16 ? C[6 - d] : lv < 0.42 ? C[5 - d] : lv < 0.68 ? C[4 - d] : C[Math.Max(1, 3 - d)];
                    p.blend(x, y, c, sh.a * (y == top ? 0.65 : (0.6 + 0.4 * (1 - v)) * streak));
                }
            }
            // the tongues' leading edges roll over in curls as they creep forward
            foreach (var g in T)
            {
                var k = sin(Math.PI * g.q);
                if (k < 0.15 || g.h < 4) continue;
                double r = 1.8 + g.h * 0.22, cx = g.x - g.s * r * 0.6, cy = -g.h * 0.72, spin = -g.s * g.q * TAU * 2.2;
                // a roll of gas: a thick soft band winding in on itself, lighter along its outer edge
                for (double a = 0; a < 4.6; a += 0.1)
                {
                    double rr = r * (1 - a * 0.12), px = cx + g.s * cos(spin + a) * rr, py = cy + sin(spin + a) * rr, w = 1.6 * (1 - a / 6);
                    for (var o = -w; o <= w; o += 0.8)
                    {
                        double qx = px + g.s * cos(spin + a) * o, qy = py + sin(spin + a) * o;
                        p.blend(qx, qy, o > w * 0.4 ? C[5 - d] : C[4 - d], sh.a * 0.75 * k * (1 - a / 5.5));
                    }
                }
            }
        }

        // plumes: columns that lift off the sheets and twist into ribbons, thinning as they climb
        private static void plumes(Painter p, int[] C, double E, double t, double seed)
        {
            cycle(t, D, 5, seed, g => g.range(2.4, 3.2), (age, L, R, _) =>
            {
                double u = age / L, x0 = R.range(-0.55, 0.55) * E, rise = R.range(13, 19), len = R.range(34, 48), ph = R.range(0, TAU), amp = R.range(3, 5);
                double head = 14 + rise * age, tail = Math.Max(10, head - len), fade = smooth(0, 0.15, u) * (1 - smooth(0.5, 1, u));
                for (var h = tail; h <= head; h += 0.7)
                {
                    double s = (h - tail) / Math.Max(1, head - tail), tw = cos(h * 0.22 + age * 2.4 + ph), w = 0.6 + 2.2 * Math.Abs(tw) * (1 - s * 0.5);
                    double x = x0 + amp * sin(h * 0.12 + age + ph) * (0.4 + s), a = fade * sin(Math.PI * Math.Min(1, s * 1.2)) * 0.32;
                    for (var o = -w; o <= w; o += 1)
                        p.blend(x + o, -h, tw > 0 ? (Math.Abs(o) < w * 0.5 ? C[6] : C[5]) : Math.Abs(o) < w * 0.5 ? C[3] : C[2], a);
                }
            });
        }

        // specks drifting out through the gas with its flow, twinkling
        private static void specks(Painter p, int[] C, double E, double t, double seed)
        {
            cycle(t, D, 30, seed, g => g.range(1.5, 2.6), (age, L, R, _) =>
            {
                double u = age / L, s = R.sign(), x = s * (R.range(0.05, 0.7) * E + age * R.range(6, 14)), y = -R.range(2, 20) - sin(age * R.range(1.5, 3) + R.next() * TAU) * 2;
                var a = Math.Min(1, u * 5) * Math.Min(1, (1 - u) * 3) * (0.6 + 0.4 * sin(age * R.range(6, 10) + R.next() * TAU));
                if (a < 0.1) return;
                p.dot(x, y, a > 0.7 ? C[7] : C[6], a * 1.3);
                p.glow(x, y, 4, C[6], 0.3 * a);
            });
        }

        public override void drawBack(Painter p, double t, Opts o)
        {
            var C = fit(o.colors("palette"), 8);
            double E = 96 * o.num("spread"), S = o.num("seed"), pulse = 0.85 + 0.15 * sin((TAU * t * 2) / D);
            // lit from within, low down: a soft line of light along the floor under it all
            for (var x = -E; x <= E; x += 22) p.glow(x, -3, 30, C[5], 0.14 * pulse * (1 - Math.Abs(x) / (E * 1.3)));
            // pockets of light wandering inside it, low down
            for (var i = 0; i < 6; i++)
            {
                var R = rng(S, i, 7);
                double x = sin((TAU * t) / D + R.range(0, TAU)) * E * R.range(0.2, 0.7) + R.range(-0.3, 0.3) * E, k = 0.6 + 0.4 * sin((TAU * t * 3) / D + i);
                p.glow(x, -R.range(4, 10), R.range(14, 22), C[6], 0.2 * k);
            }
            for (var i = 0; i < SHEETS.Length; i++)
                if (SHEETS[i].back) sheet(p, C, SHEETS[i], i, E, t, S);
        }

        public override void draw(Painter p, double t, Opts o)
        {
            var C = fit(o.colors("palette"), 8);
            double E = 96 * o.num("spread"), S = o.num("seed");
            plumes(p, C, E, t, S * 7 + 2);
            for (var i = 0; i < SHEETS.Length; i++)
                if (!SHEETS[i].back) sheet(p, C, SHEETS[i], i, E, t, S);
            specks(p, C, E, t, S * 11 + 5);
            p.glow(0, -6, E * 0.9, C[5], 0.1);
        }
    }
}
