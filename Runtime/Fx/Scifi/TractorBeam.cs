// Rocks torn out of the floor with a puff of dust, then hauled up spinning, and matter drawn in as streaks,
// follow Sprite Fusion's open-source black hole (https://www.spritefusion.com/pixel-art-vfx/black-hole),
// MIT License, Copyright (c) 2026 Hugo Duprez.
// port-of: src/fx/scifi/tractor-beam.js@120b64de16152b0598d963091f71d019bf8c0115
using System;
using System.Collections.Generic;
using static PixelFx.Px;
using static PixelFx.Effects.ScifiLib;

namespace PixelFx.Effects
{
    public sealed class TractorBeam : Effect
    {
        public const string ID = "scifi/tractor-beam";

        private static readonly Meta META = new Meta
        {
            name = "Tractor beam",
            desc = "A hovering pod projects a cone of light to the floor; rocks tear loose in puffs of dust and spiral up spinning into the lens while rings of light climb the beam.",
            tags = new[] { "scifi", "beam", "tractor", "lift", "abduct", "debris", "ground", "loop" },
            size = new double[] { 120, 132 },
            origin = new double[] { 60, 114 },
            duration = 3,
            loop = true,
            fps = 30,
            bg = "ground",
            options = new Opts
            {
                ["palette"] = new[] { "#06161a", "#0b2e33", "#11505a", "#1a7f84", "#2bb5a8", "#7ef0c8", "#d6fff0", "#ffffff" },
                ["hull"] = new[] { "#0d0f17", "#1c2030", "#2e3448", "#4a5470", "#7a86a8", "#b8c4e0" },
                ["stone"] = new[] { "#1a1622", "#2e2838", "#4a4258", "#6d6480", "#9a90aa" },
                ["seed"] = 9.0,
            },
        };

        public override Meta meta => META;

        private const double D = 3, LENS = -84, TOPW = 5.5, BOTW = 32;
        private const double POP = 0.1, HOVER = 0.32, RISE = 1.4, LIFE = POP + HOVER + RISE;

        private sealed class RockSpec
        {
            public double id, born, r0, th0, dir, s, a0, va;
        }

        private sealed class RockPose
        {
            public double x, y, z, px, py, size, a, lift;
        }

        private sealed class SetupCache
        {
            public int[] C, S;
            public List<RockSpec> rocks;
            public Ghosts g;
        }

        [ThreadStatic] private static Dictionary<string, SetupCache> _cache;
        private static Dictionary<string, SetupCache> cache => _cache ??= new Dictionary<string, SetupCache>();

        private static double half(double y) => lerp(BOTW, TOPW, clamp(y / LENS));

        private static (double x, double y, double z) haul(double r0, double th0, double dir, double turns, double k)
        {
            double s = pow(clamp(k), 1.8), y = lerp(-2, LENS + 5, s), th = th0 + dir * TAU * turns * s, rr = r0 * (half(y) / BOTW) * (1 - 0.5 * s);
            return (cos(th) * rr, y, sin(th));
        }

        private static RockPose rockAt(RockSpec r, double age)
        {
            double lift = clamp((age - POP - HOVER) / RISE);
            if (lift > 0)
            {
                var (x, y, z) = haul(r.r0, r.th0, r.dir, 1.3, lift);
                var (x1, y1, _) = haul(r.r0, r.th0, r.dir, 1.3, lift - 0.07);
                return new RockPose { x = x, y = y, z = z, px = x1, py = y1, size = r.s * (1 - 0.6 * pow(lift, 2.5)), a = r.a0 + r.va * age * (0.3 + lift * 2), lift = lift };
            }
            double y0 = age < POP ? lerp(3, -2, age / POP) : -2 - 2 * smooth(0, HOVER, age - POP), wob = age > POP ? sin(age * 55 + r.th0 * 9) * 0.7 : 0;
            return new RockPose { x = cos(r.th0) * r.r0 + wob, y = y0, z = 1, size = r.s, a = r.a0 + r.va * age * 0.3, lift = 0 };
        }

        private static void rock(Painter p, RockPose q, RockSpec r, int[] S, int[] C, bool back)
        {
            const int n = 6;
            double R = Math.Max(0.9, q.size), ca = cos(q.a), sa = sin(q.a);
            int lit = mix(S[4], C[6], 0.3 + 0.6 * q.lift);
            double rad(double ang)
            {
                double f = ((((ang / TAU) * n) % n) + n) % n;
                int i = (int)Math.Floor(f);
                double k = f - i;
                return R * (0.75 + 0.35 * lerp(rand(r.id, i), rand(r.id, (i + 1) % n), k));
            }
            if (q.lift > 0.15 && !back)
            {
                p.line(q.px, q.py, q.x, q.y, colorFn((double u) => u > 0.6 ? C[5] : C[3]), alphaFn((double u) => 0.7 * u));
                for (var i = 1; i <= 3; i++) p.disc(lerp(q.x, q.px, i / 3.0), lerp(q.y, q.py, i / 3.0) + 1, R * (0.5 + 0.25 * i), mix(S[3], C[5], 0.4), 0.22 * (1 - i / 4.0) * q.lift);
            }
            p.shade(q.x - R - 2, q.y - R - 2, q.x + R + 2, q.y + R + 2, (x, y, @out) =>
            {
                double dx = x - q.x, dy = y - q.y, u = dx * ca + dy * sa, v = -dx * sa + dy * ca, d = hypot(u, v), e = rad(Math.Atan2(v, u));
                if (d > e + 0.8) return 0;
                @out.c = d > e ? S[0] : back ? (dy < -0.3 * R ? S[3] : S[1]) : dy < -0.45 * R ? (q.lift > 0.35 && d > e - 1 ? C[6] : lit) : dy < -0.1 * R ? (dx < 0 ? S[4] : S[3]) : dy > 0.35 * R ? S[1] : S[2];
                return 0;
            });
            if (!back && q.lift > 0) p.glow(q.x, q.y - R, 5 + R, C[5], 0.25 * q.lift);
        }

        private static void pod(Painter p, double t, int[] C, int[] H, double y0)
        {
            int y = roundi(y0);
            p.shade(-21, y - 12, 21, y + 6, (x, yy, @out) =>
            {
                double dy = yy - y;
                double cx = x / 8.5, cy = (dy + 5) / 6;
                if (cy < 0 && cx * cx + cy * cy <= 1)
                {
                    double d = cx * cx + cy * cy, l = -cx * 0.6 - cy * 0.8;
                    @out.c = d > 0.8 ? H[0] : l > 0.85 ? WHITE : l > 0.6 ? C[6] : l > 0.2 ? C[4] : C[3];
                    return 0;
                }
                double hx = x / 20, hy = (dy + 0.5) / 4.5;
                if (dy <= 0 && hx * hx + hy * hy <= 1)
                {
                    double d = hx * hx + hy * hy, l = -hx * 0.55 - hy * 0.7;
                    @out.c = d > 0.88 ? H[0] : dy == -2 ? H[1] : l > 0.55 ? H[5] : l > 0.25 ? H[4] : l > -0.1 ? H[3] : H[2];
                    return 0;
                }
                double w = 19.5 - dy * 2.4;
                if (dy > 0 && dy <= 5 && Math.Abs(x) <= w)
                    @out.c = Math.Abs(x) > w - 1 ? H[0] : dy == 1 ? H[2] : dy >= 4 && Math.Abs(x) < 9 ? C[3] : H[1];
                return 0;
            });
            for (var i = 0; i < 6; i++)
            {
                double lx = -15 + i * 6, k = 0.5 + 0.5 * cos(TAU * (4 * (t / D) - i / 6.0));
                p.px(lx, y + 1, k > 0.7 ? WHITE : k > 0.35 ? C[5] : C[2]);
                if (k > 0.5) p.glow(lx, y + 1, 5, C[5], 0.35 * k);
            }
            p.ellipse(0, y + 5.5, 7.5, 2.2, colorFn((double d) => d < 0.45 ? WHITE : d < 0.75 ? C[6] : d < 0.9 ? C[5] : C[3]));
        }

        private static void hoop(Painter p, double y, double rx, int c, bool back)
        {
            double ry = rx * 0.17;
            int n = (int)Math.Ceiling(rx * 7);
            for (var i = 0; i < n; i++)
            {
                double g = ((double)i / n) * TAU, s = sin(g);
                if ((s >= 0) == back) continue;
                p.px(cos(g) * rx, y + s * ry, c);
            }
        }

        private static SetupCache setup(Opts o)
        {
            double seed = o.num("seed", 9);
            var C = fit(o.colors("palette"), 8);
            var S = fit(o.colors("stone"), 5);
            string key = $"{seed}:{string.Join(",", C)}:{string.Join(",", S)}:{Rng.traceOn}";
            if (cache.TryGetValue(key, out var v)) return v;
            var rn = new Rng(seed);
            var rocks = new List<RockSpec>(7);
            for (var i = 0; i < 7; i++)
                rocks.Add(new RockSpec
                {
                    id = i + seed * 31,
                    born = (i / 7.0) * D + rn.range(-0.06, 0.06),
                    r0 = rn.range(8, 25),
                    th0 = (i % 2 != 0 ? 0 : PI) + rn.range(-0.45, 0.45),
                    dir = rn.sign(),
                    s = rn.range(2.4, 4.4),
                    a0 = rn.range(0, TAU),
                    va = rn.range(-7, 7),
                });
            var g = new Ghosts(D, ground: _ => 0, box: new double[] { -58, -112, 58, 14 });
            foreach (var r in rocks)
            {
                double x = cos(r.th0) * r.r0;
                for (var i = 0; i < 5; i++) g.add(r.born + 0.02, P.DUST, x + rn.range(-3, 3), -1, rn.range(-34, 34), -rn.range(8, 26), rn.range(0.5, 0.9), mix(S[3], C[4], 0.3), rn.range(2.2, 3.6));
                for (var i = 0; i < 6; i++) g.add(r.born + 0.02, P.GRIT, x + rn.range(-2, 2), -2, rn.range(-45, 45), -rn.range(60, 150), rn.range(0.5, 0.9), rn.pick(new[] { S[2], S[3], S[4] }), rn.chance(0.3) ? 2 : 1);
            }
            for (var i = 0; i < 16; i++)
            {
                double s = rn.sign();
                g.add(rn.range(0, D), P.DUST, s * rn.range(14, 34), -rn.range(0, 3), -s * rn.range(6, 22), -rn.range(4, 14), rn.range(0.9, 1.5), mix(S[3], C[5], 0.3), rn.range(2.6, 4.4));
            }
            v = new SetupCache { C = C, S = S, rocks = rocks, g = g };
            cache[key] = v;
            return v;
        }

        public override void drawBack(Painter p, double t, Opts o)
        {
            var sc = setup(o);
            int[] C = sc.C, S = sc.S;
            for (var y = -6; y <= 6; y++)
                for (var x = (int)-BOTW; x <= BOTW; x++)
                {
                    double d = hypot((x + 0.5) / BOTW, (y + 0.5) / 5.5);
                    if (d <= 1) p.blend(x + 0.5, y + 0.5, d < 0.35 ? C[6] : C[5], 0.2 + 0.55 * pow(1 - d, 1.5));
                }
            hoop(p, 0, BOTW + 1, C[5], true);
            sc.g.at(t).draw(p, "back");
            foreach (var r in sc.rocks)
            {
                double age = since(t, r.born, D);
                if (age >= LIFE) continue;
                var q = rockAt(r, age);
                if (q.z < 0 && q.lift > 0) rock(p, q, r, S, C, true);
            }
        }

        public override void draw(Painter p, double t, Opts o)
        {
            var sc = setup(o);
            int[] C = sc.C, S = sc.S;
            var H = fit(o.colors("hull"), 6);
            double seed = o.num("seed", 9), ph = t / D, podY = LENS - 5 + 1.5 * sin(TAU * 2 * ph);
            for (var y = (int)Math.Ceiling(LENS + 3); y < 0; y++)
            {
                double w = half(y), v = (y - LENS) / -LENS;
                int pulse = ((((v * 3.2 + ph * 6) % 1) + 1) % 1) < 0.08 ? 1 : 0;
                for (var x = (int)Math.Floor(-w) - 1; x <= Math.Ceiling(w); x++)
                {
                    double q = Math.Abs(x + 0.5) / w;
                    if (q > 1 + 1.2 / w) continue;
                    if (q > 1) p.dot(x, y, C[4], 0.6 - 0.3 * v);
                    else if (q > 1 - 1 / w) p.px(x, y, v < 0.2 ? WHITE : v < 0.45 ? C[6] : C[5]);
                    else
                    {
                        int curtain = 0;
                        for (var s = 0; s < 4; s++) if (Math.Abs((x + 0.5) / w - (rand(seed, s, 7) - 0.5) * 1.4 - 0.12 * sin(TAU * ph + s * 1.7)) < 0.045) curtain = 1;
                        double core = pow(1 - q, 2) * pow(1 - v, 1.6), a = 0.08 + 0.22 * pow(q, 4) + 0.6 * core + 0.12 * pulse + 0.18 * curtain;
                        p.blend(x + 0.5, y + 0.5, core > 0.45 ? WHITE : curtain != 0 || pulse != 0 || v < 0.35 ? C[5] : C[4], clamp(a));
                    }
                }
                if ((y & 3) == 0) foreach (var s in new[] { -1, 1 }) p.glow(s * w, y, 8, C[4], 0.18);
            }
            for (var i = 0; i < 5; i++)
            {
                double k = since(t, (i / 5.0) * D, D) / 1.1;
                if (k >= 1) continue;
                double y = lerp(0, LENS + 5, ease.inQuad(k)), w = half(y) + 1;
                hoop(p, y, w, C[3], true);
                hoop(p, y, w, k < 0.12 ? WHITE : C[6], false);
                p.glow(0, y + w * 0.17, w + 4, C[5], 0.12);
            }
            cycle(t, D, 22, seed + 1, (r) => r.range(0.6, 1), (age, life, r, _) =>
            {
                double k = age / life, y = lerp(-2, LENS + 5, k * k), w = half(y), x = r.range(-0.85, 0.85) * w, L = 2 + 6 * k;
                p.line(x, y, x, y + L, colorFn((double u) => u < 0.3 ? WHITE : C[5]), Math.Min(1, (1 - k) * 3));
            });
            cycle(t, D, 9, seed + 3, (r) => r.range(1.4, 2), (age, life, r, _) =>
            {
                double k = age / life;
                var (x, y, _) = haul(r.range(8, 26), r.range(0, TAU), r.sign(), 0.8, k);
                p.disc(x, y, lerp(4, 1.5, k), mix(S[3], C[5], 0.25 + 0.5 * k), 0.4 * Math.Min(1, k * 6) * (1 - k));
            });
            cycle(t, D, 46, seed + 2, (r) => r.range(0.8, 1.3), (age, life, r, _) =>
            {
                double k = age / life, r0 = r.range(6, 30), th0 = r.range(0, TAU), dir = r.sign(), turns = r.range(1, 1.8);
                bool mote = r.chance(0.45);
                var (x, y, z) = haul(r0, th0, dir, turns, k);
                var (x1, y1, _) = haul(r0, th0, dir, turns, k - (mote ? 0.13 : 0.06));
                int c = mote ? (r.chance(0.5) ? WHITE : C[6]) : r.pick(new[] { S[3], S[4], S[4] });
                p.line(x1, y1, x, y, colorFn((double u) => u > 0.5 ? (z > 0 ? c : scale(c, 0.7)) : mote ? C[4] : S[2]));
                if (mote) { p.px(x, y, WHITE); p.glow(x, y, 4, C[5], 0.45); }
            });
            cycle(t, D, 8, seed + 4, 0.5, (age, life, r, _) =>
            {
                double k = age / life;
                var (x, y, _) = haul(r.range(4, 24), r.range(0, TAU), r.sign(), 0.6, r.range(0.1, 0.7) + k * 0.15);
                int arm = roundi(2 * sin(PI * k));
                if (arm > 0) sparkle(p, x, y, arm, C[6], C[5], 0.4);
            });
            foreach (var r in sc.rocks)
            {
                double age = since(t, r.born, D);
                if (age >= LIFE) continue;
                var q = rockAt(r, age);
                if (q.z >= 0 || q.lift <= 0) rock(p, q, r, S, C, false);
                if (age > LIFE - 0.1) sparkle(p, q.x, LENS + 3, 5, C[6], C[5], 0.5);
            }
            foreach (var r in sc.rocks) flash(p, t, r.born + LIFE - 0.08, 0, LENS + 3, 30, C[5], 0.7, 0.28);
            sc.g.at(t).draw(p, "front");
            hoop(p, 0, BOTW + 1, WHITE, false);
            hoop(p, 1, BOTW, C[5], false);
            pod(p, t, C, H, podY);
            double fl = 0.85 + 0.15 * sin(TAU * 6 * ph);
            p.glow(0, LENS + 6, 36, C[5], 0.7 * fl);
            p.glow(0, LENS + 6, 12, WHITE, 0.7 * fl);
            for (var y = (int)(LENS + 16); y < -8; y += 14) p.glow(0, y, half(y) + 10, C[4], 0.16);
            foreach (var x in new[] { -20, 0, 20 }) p.glow(x, -2, 22, C[4], 0.26);
        }
    }
}
