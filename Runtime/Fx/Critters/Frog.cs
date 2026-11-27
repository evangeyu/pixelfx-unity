// port-of: src/fx/critters/frog.js@5c116ce43223212e7dc4f6f5ccff3313435106c9
using System;
using System.Collections.Generic;
using static PixelFx.Px;
using static PixelFx.Effects.CrittersLib;

namespace PixelFx.Effects
{
    public sealed class Frog : Effect
    {
        public const string ID = "critters/frog";
        private static readonly Meta META = new Meta
        {
            name = "Frog",
            desc = "A frog puffs its throat, blinks, crouches and leaps to snap a buzzing fly out of the air, then lands with a squash and a puff of dust, gulps and settles.",
            tags = new[] { "critter", "frog", "animal", "hop", "ground", "loop" },
            size = new double[] { 112, 88 },
            origin = new double[] { 56, 80 },
            duration = 2.6,
            loop = true,
            fps = 30,
            bg = "ground",
            options = new Opts
            {
                ["palette"] = new[] { "#0a160c", "#173a18", "#256024", "#3a8a2e", "#62b440", "#a8e070", "#e8ffc0" },
                ["belly"] = new[] { "#5e5a24", "#bdb45a", "#efe9a8" },
                ["seed"] = 1.0,
            },
        };
        public override Meta meta => META;

        private const double D = 2.6, T_CROUCH = 0.95, T_UP = 1.2, T_LAND = 1.62, T_SNAP = 1.4, T_BACK = 1.95, G = 1000;
        private static readonly double HOP = (G * pow(T_LAND - T_UP, 2)) / 8;
        [ThreadStatic] private static CritterGrid grid;
        [ThreadStatic] private static CritterSwarm swarm;
        private static readonly int[] EYE = { hex("#3a2a08"), hex("#c89420"), hex("#ffd860") };
        private static readonly int TONGUE = hex("#e8607a"), FLY = hex("#141018"), WINGS = hex("#c8d0e0"), DUST = hex("#8a7f92");

        private struct Pose { public double by, rot, sq, leg, throat, shut; public bool air; }

        private static Pose pose(double t)
        {
            double by = 0, rot = 0, sq = 0, leg = 0, throat = 0, shut = 0;
            double age = wrap(t - T_LAND, D);
            foreach (var (a, b) in new[] { (0.05, 0.45), (0.5, 0.85), (1.75, 1.95) })
                if (t > a && t < b) throat = pow(sin(PI * ((t - a) / (b - a))), 0.7) * (a > 1 ? 0.6 : 1);
            if (t > 0.88 && t < 0.95) shut = 1;
            if (t >= T_CROUCH && t < T_UP)
            {
                double u = ease.inOutSine(seg(t, T_CROUCH, T_UP));
                sq = -0.18 * u;
                rot = -0.12 * u;
            }
            else if (t >= T_UP && t < T_LAND)
            {
                double q = (t - T_UP) / (T_LAND - T_UP);
                by = -HOP * 4 * q * (1 - q);
                rot = lerp(0.42, -0.25, q);
                sq = lerp(0.18, 0.02, Math.Min(1, q * 2));
                leg = q < 0.75 ? 1 : 1 - (q - 0.75) / 0.25;
            }
            else
            {
                sq = -0.24 * spring(age, 2.4, 6.5);
                rot = -0.08 * Math.Exp(-age * 6);
            }
            return new Pose { by = by, rot = rot, sq = sq, leg = leg, throat = throat, shut = shut, air = t >= T_UP && t < T_LAND };
        }

        private static (double x, double y)? flyPos(double t)
        {
            if (t > T_SNAP && t < T_BACK) return null;
            double a = (t / D) * TAU * 3;
            double hx = 16 + 6 * sin(a), hy = -40 + 3 * sin(2 * a);
            double inn = wrap(t - T_BACK, D);
            if (inn < 0.45)
            {
                double u = ease.outCubic(inn / 0.45);
                return (lerp(-52, hx, u), lerp(-46, hy, u) + sin(inn * 30) * 1.5);
            }
            return (hx, hy);
        }

        private static void frog(CritterGrid g, int[] C, int[] Bl, Pose Pz)
        {
            g.clear();
            double cs = cos(Pz.rot), sn = sin(Pz.rot), sx = 1 + Pz.sq * -0.6, sy = 1 + Pz.sq;
            (double u, double v) local(double x, double y)
            {
                double dx = x, dy = y + 7;
                return ((dx * cs + dy * sn) / sx, (-dx * sn + dy * cs) / sy - 7);
            }
            bool inBody(double x, double y) => pow((x + 1) / 10.5, 2) + pow((y + 7) / 6, 2) <= 1 || pow((x - 6) / 6.2, 2) + pow((y + 8.6) / 4.8, 2) <= 1;
            bool inEye(double x, double y) => pow(x - 5.5, 2) + pow(y + 13.2, 2) <= 3.2 * 3.2;
            bool lit(double x, double y, double k) => inBody(-4 + (x + 4) / k, -13 + (y + 13) / k);

            g.shade(-15, -22, 15, 1, (x, y) =>
            {
                var (u, v) = local(x, y);
                if (!inBody(u, v) && !inEye(u, v)) return 0;
                if (inEye(u, v))
                {
                    double d = hypot(u - 5.5, v + 13.2);
                    if (Pz.shut != 0) return v < -13.2 ? C[4] : C[3];
                    if (Math.Abs(v + 13) < 0.7 && Math.Abs(u - 6) < 1.8) return C[0];
                    if (u < 4.7 && v < -14) return EYE[2];
                    return d < 2.4 ? EYE[1] : EYE[0];
                }
                if (v > -5 && u > -6) return v > -3 ? Bl[1] : Bl[2];
                foreach (var (px, py, r) in new[] { (-5.0, -10.0, 1.6), (0.0, -11.5, 1.3), (-8.0, -7.0, 1.2), (3.0, -12.5, 0.9) })
                    if (hypot(u - px, v - py) < r) return C[2];
                if (!inBody(u + 2, v + 2.4)) return C[2];
                return lit(u, v, 0.5) ? C[5] : lit(u, v, 0.8) ? C[4] : C[3];
            });

            var legs = new List<double[][]>();
            if (Pz.leg < 0.5)
            {
                g.ellipse(-7.5, -4.5 + (1 - sy) * 3, 5, 3.6, (nx, ny) => nx * -0.6 + ny * -0.8 > 0.35 ? C[4] : ny > 0.4 ? C[2] : C[3]);
                legs.Add(new[] { new[] { -4.0, -1.5 }, new[] { -9.0, -1.0 }, new[] { -3.0, -0.5 }, new[] { 4.0, -0.5 } });
            }
            else
            {
                double ex = -8 - 10 * Pz.leg, ey = 4 + 6 * Pz.leg;
                legs.Add(new[] { new[] { -6.0, -5.0 }, new[] { -10.0, 0.0 }, new[] { ex, ey }, new[] { ex - 5, ey + 2 } });
            }
            foreach (var L in legs)
            {
                g.tube(L, u => lerp(2, 0.7, u), (u, v) => v > 0.55 ? C[2] : u > 0.66 ? C[3] : C[4]);
                double fx = L[L.Length - 1][0], fy = L[L.Length - 1][1], px = L[L.Length - 2][0], py = L[L.Length - 2][1];
                double dx = fx - px, dy = fy - py, l = orOne(hypot(dx, dy));
                foreach (int k in new[] { -1, 0, 1 })
                    g.line(fx, fy, fx + (dx / l) * 2 - (dy / l) * k * 1.6, fy + (dy / l) * 2 + (dx / l) * k * 1.6, C[3]);
            }

            if (Pz.shut == 0)
            {
                const double gx = 4.6, gy = -14.4;
                double X = gx * cs - (gy + 7) * sn, Y = gx * sn + (gy + 7) * cs - 7;
                g.set(X, Y, C[6]);
            }
            for (int u = 3; u <= 11; u++)
            {
                double v = -7.8 + (u - 3) * 0.05, X = (u * sx) * cs - ((v + 7) * sy) * sn, Y = (u * sx) * sn + ((v + 7) * sy) * cs - 7;
                g.set(X, Y, C[1]);
            }

            double[][] fl = Pz.air ? new[] { new[] { 7.0, -4.0 }, new[] { 9.0, -1.0 } } : new[] { new[] { 7.0, -4.0 }, new[] { 8.0, -0.5 } };
            g.line(fl[0][0], fl[0][1], fl[1][0], fl[1][1], C[3]);
            g.set(fl[1][0] + 1, fl[1][1], C[3]); g.set(fl[1][0] - 1, fl[1][1], C[3]);

            if (Pz.throat > 0.05)
            {
                double r = 0.8 + 2.8 * Pz.throat, cx = 7, cy = -5.2 + r * 0.25;
                g.ellipse(cx, cy, r * 1.1, r, (nx, ny) => nx * -0.6 + ny * -0.8 > 0.55 ? Bl[2] : ny > 0.5 ? Bl[1] : mix(Bl[2], C[5], 0.4), 0.9);
                g.set(cx - r * 0.4, cy - r * 0.45, C[6]);
            }
            g.outline(C[0]);
        }

        public override void draw(Painter p, double time, Opts o)
        {
            double seed = o.num("seed", 1), t = shift(time, D, seed);
            var C = fit(o.colors("palette"), 7);
            var Bl = fit(o.colors("belly"), 3);
            var Pz = pose(t);
            var g = (grid ??= new CritterGrid(-22, -40, 44, 44));
            frog(g, C, Bl, Pz);
            g.draw(p, 1, 0, round(Pz.by));

            double ts = (t - T_SNAP + 0.06) / 0.14;
            if (ts > 0 && ts < 1)
            {
                var f0 = flyPos(T_SNAP - 0.001).Value;
                double e = sin(PI * ts), mx = 11, my = Pz.by - 8;
                double x1 = lerp(mx, f0.x, e), y1 = lerp(my, f0.y, e);
                p.line(mx, my, x1, y1, TONGUE);
                p.line(mx, my + 1, x1, y1 + 1, mix(TONGUE, C[0], 0.4));
                p.circle(x1, y1, 1.4, TONGUE);
            }

            var f = flyPos(t);
            if (f.HasValue)
            {
                bool flap = sin(t * 90) > 0;
                p.px(f.Value.x, f.Value.y, FLY); p.px(f.Value.x + 1, f.Value.y, FLY);
                p.dot(f.Value.x, f.Value.y - (flap ? 1 : 0), WINGS, 0.8);
                p.dot(f.Value.x + 1, f.Value.y - (flap ? 0 : 1), WINGS, 0.8);
                p.glow(f.Value.x, f.Value.y, 3, WINGS, 0.15);
            }

            var sw = (swarm ??= new CritterSwarm()).begin(t);
            foreach (var (t0, n, pw) in new[] { (T_UP, 7, 0.6), (T_LAND, 18, 1.0) })
            {
                double age = wrap(t - t0, D);
                for (int i = 0; i < n; i++)
                {
                    var r = rng(seed, i, t0 * 100);
                    double L = r.range(0.6, 1.1) * pw;
                    if (age > L) continue;
                    double s = r.sign(), v = r.range(24, 70) * pw;
                    double x = s * (7 + (v / 3.5) * (1 - Math.Exp(-age * 3.5))), y = -1.5 - r.range(1, 5) * age;
                    sw.add(P.SMOKE, x, y, 0, 0, age, L, DUST, r.range(2.2, 4.2) * (0.65 + 0.35 * pw), 2);
                }
                if (pw == 1)
                    for (int i = 0; i < 8; i++)
                    {
                        var r = rng(seed, i, 909);
                        var b = toss(r.range(-8, 8), -1, r.range(-40, 40), -r.range(30, 70), age, 700, -0.5);
                        if (age < 0.7) p.dot(b.x, b.y, i % 2 != 0 ? hex("#6a6074") : hex("#9a90a4"), b.landed ? 1.4 - age * 2 : 1);
                    }
            }
            sw.draw(p);
        }

        public override void drawBack(Painter p, double time, Opts o)
        {
            double seed = o.num("seed", 1), t = shift(time, D, seed);
            var C = fit(o.colors("palette"), 7);
            var Pz = pose(t);
            double hgt = clamp(-Pz.by / HOP);
            shadow(p, 0, -0.2, 13 * (1 - 0.35 * hgt), 1.6, C[0], 0.6 - 0.3 * hgt);
        }
    }
}
