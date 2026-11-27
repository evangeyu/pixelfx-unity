// port-of: src/fx/holy/blessing.js@e3e0ed7add397cb71b4c001e6633497aad44fb3c
using System;
using System.Collections.Generic;
using static PixelFx.Px;
using static PixelFx.Effects.HolyLib;

namespace PixelFx.Effects
{
    public sealed class Blessing : Effect
    {
        public const string ID = "holy/blessing";

        private static readonly Meta META = new Meta
        {
            name = "Blessing",
            desc = "A soft cone of light rests on the character from above; sparkles drift down through it, twinkling, and wink out where they land on the head and shoulders.",
            tags = new[] { "holy", "blessing", "buff", "light", "sparkle", "character", "loop" },
            size = new double[] { 80, 128 },
            origin = new double[] { 40, 108 },
            duration = 3,
            loop = true,
            fps = 30,
            bg = "ground",
            actor = 2,
            options = new Opts { ["palette"] = GOLD, ["seed"] = 7.0 },
        };

        public override Meta meta => META;

        private static readonly Pose OPEN = Pose.of("turn", 1.15, "fx", -13, "fy", -31, "bx", 14, "by", -31, "hy", -1, "ffx", -3, "fbx", 4);
        private static readonly Act ACT = new Act
        {
            onBody = true,
            poses = new List<Key>
            {
                new Key(0, OPEN),
                new Key(0.75, OPEN.with(Pose.of("fy", -33, "by", -33))),
                new Key(1.5, OPEN.with(Pose.of("crouch", -1, "fy", -35, "by", -35))),
                new Key(2.25, OPEN.with(Pose.of("fy", -33, "by", -33))),
                new Key(3, OPEN),
            },
        };

        public override Act act => ACT;

        private const double TOP = -108, T = 3;
        private static double halfW(double y) => lerp(5, 20, (y - TOP) / -TOP);
        // the rays in the cone, each shimmering a whole number of times a loop so it closes
        private static readonly double[][] RAYS =
        {
            new[] { -0.62, 0.16, 1, 0.3 },
            new[] { -0.2, 0.2, 2, 1.7 },
            new[] { 0.22, 0.14, 1, 4.1 },
            new[] { 0.6, 0.18, 2, 2.6 },
        };
        private static double ray(double q, double t)
        {
            var I = 0.3 * Math.Max(0, 1 - q * q);
            foreach (var r in RAYS) I += exp(-pow((q - r[0]) / r[1], 2)) * (0.55 + 0.45 * sin((t / T) * TAU * r[2] + r[3])) * 0.6;
            return I * smooth(1.25, 0.75, Math.Abs(q));
        }

        private sealed class Landing
        {
            public double q, v, sway, ph, size, land;
        }

        // where each falling sparkle meets the character or the floor (cached per seed and character)
        [ThreadStatic] private static Dictionary<string, List<Landing>> _LANDS;
        private static Dictionary<string, List<Landing>> LANDS => _LANDS ??= new Dictionary<string, List<Landing>>();
        private static List<Landing> landings(Opts o, Shape S)
        {
            var key = $"{o.num("seed")}:{S.x}:{S.y}:{Rng.traceOn}";
            if (LANDS.TryGetValue(key, out var hit)) return hit;
            var output = new List<Landing>();
            for (var i = 0; i < 20; i++)
            {
                var R = rng(o.num("seed"), i);
                double q = R.range(-0.9, 0.9), v = R.range(22, 34), sway = R.range(1, 3), ph = R.range(0, TAU), size = R.range(0.8, 2.4);
                var land = double.PositiveInfinity;
                for (double a = 0; a < 6; a += 0.02)
                {
                    double y = TOP + 6 + v * a, x = q * halfW(y) + sin(a * 2.2 + ph) * sway;
                    if (y >= -1 || S.at(x, y))
                    {
                        land = a;
                        break;
                    }
                }
                output.Add(new Landing { q = q, v = v, sway = sway, ph = ph, size = size, land = land });
            }
            LANDS[key] = output;
            return output;
        }

        public override void drawBack(Painter p, double t, Opts o)
        {
            var C = fit(o.colors("palette"), 8);
            // the cone: soft light with a faint gold haze in it
            p.each(-24, TOP, 24, 0.5, (x, y, sx, sy) =>
            {
                var I = ray(x / halfW(y), t) * (0.6 + 0.4 * smooth(TOP, 0, y));
                if (I < 0.02) return;
                p.blendPx(sx, sy, C[6], I * 0.13);
                p.add(sx, sy, C[4], I * 0.22);
            });
            // two of the rays show as fine lines, light running slowly down them
            for (var ri = 1; ri <= 2; ri++)
            {
                var r = RAYS[ri];
                double o2 = r[0], k = r[2], ph = r[3];
                for (var y = TOP; y < -1; y++)
                {
                    var pulse = 0.5 + 0.5 * sin(y * 0.11 - (t / T) * TAU * 3 + ph);
                    p.dot(o2 * halfW(y), y, pulse > 0.85 ? WHITE : C[6], (0.1 + 0.45 * pulse) * (0.5 + 0.5 * sin((t / T) * TAU * k + ph)) * smooth(TOP, TOP + 20, y));
                }
            }
            p.glow(0, -4, 30, C[4], 0.22);
        }

        public override void draw(Painter p, double t, Opts o)
        {
            var C = fit(o.colors("palette"), 8);
            var A = o.get("actor") as Actor;
            var S = A != null ? shapeOf(A) : null;
            // light catching the top of the head and the shoulders
            if (A != null)
            {
                var m = A.mask;
                for (var i = 0; i < m.w; i++)
                    for (var j = 0; j < m.h; j++)
                    {
                        var c = A.pixels[j * m.w + i];
                        if (c == 0 || luma(c) < 0.15) continue;
                        p.px(A.x + i, A.y + j, mix(c, C[6], 0.35));
                        break;
                    }
                p.glow(0, -30, 20, C[5], 0.22);
            }
            // the floor catches it: a lit line and a pool fading out into the stone
            for (var y = 0; y <= 3; y++)
                for (var x = -24; x <= 24; x++)
                {
                    var u = hypot(x / 24.0, y / 4.0);
                    if (u >= 1) continue;
                    p.dot(x, y, u < 0.3 ? (y != 0 ? C[5] : WHITE) : u < 0.6 ? C[5] : u < 0.85 ? C[4] : C[3], y == 0 ? Math.Sqrt(1 - u) : (1 - u) * 0.7);
                }
            // sparkles drifting down, twinkling, winking out where they land
            if (S != null)
            {
                var L = landings(o, S);
                cycle(t, T, L.Count, o.num("seed"), _ => 3, (age, life, R, i) =>
                {
                    var s = L[i];
                    double y = TOP + 6 + s.v * age, x = s.q * halfW(y) + sin(age * 2.2 + s.ph) * s.sway, fade = Math.Min(1, age / 0.3);
                    if (age > s.land)
                    {
                        var w = (age - s.land) / 0.14;
                        if (w < 1)
                        {
                            double ly = TOP + 6 + s.v * s.land, lx = s.q * halfW(ly) + sin(s.land * 2.2 + s.ph) * s.sway;
                            sparkle(p, lx, ly, 3 * (1 - w) + 1, WHITE, C[6], 0.5 * (1 - w));
                        }
                        return;
                    }
                    var tw = 0.6 + 0.4 * sin(age * (7 + (i % 4)) + s.ph);
                    if (s.size > 1.2) sparkle(p, x, y, s.size * tw * fade, tw > 0.85 ? WHITE : C[6], C[5], 0.35 * fade);
                    else
                    {
                        p.dot(x, y, tw > 0.8 ? WHITE : C[6], fade);
                        p.glow(x, y, 3, C[5], 0.35 * fade);
                    }
                });
            }
            // fine motes hanging in the light
            cycle(t, T, 16, o.num("seed") + 9, g => g.range(1.2, 2.4), (age, life, R, _) =>
            {
                double u = age / life, y = TOP + 10 + R.range(0, 90) + u * R.range(6, 14), q = R.range(-1, 1), x = q * halfW(y) + sin(age * 1.7 + q * 5) * 1.5, k = sin(u * Math.PI) * ray(q, t);
                if (k > 0.12) p.dot(x, y, k > 0.45 ? WHITE : C[6], Math.Min(1, k * 2.2));
            });
        }
    }
}
