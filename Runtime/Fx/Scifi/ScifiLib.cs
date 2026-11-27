// Shared by the scifi effects. Ghosts: the toolkit's simulated particles for loops (sparks that fall and bounce,
// smoke that rises and thins) worked out from their birth each frame, so a loop is a function of t alone and has
// no seam. Also lights that flare in loops, and electric arcs stroked the way Hugo strokes his bolts. Their motion is the toolkit's (src/core/sim.js), which is adapted from Sprite Fusion's open-source
// pixel art VFX (https://www.spritefusion.com/pixel-art-vfx), MIT License, Copyright (c) 2026 Hugo Duprez.
// port-of: src/fx/scifi/_lib.js@1c8b8fe0b500b3348a9b1f6536cd2bb9ad9f52a8
using System;
using System.Collections.Generic;
using static PixelFx.Px;

namespace PixelFx.Effects
{
    public sealed class Ghosts
    {
        private const double STEP = 1.0 / 240.0;
        private static readonly HashSet<int> SOFT = new HashSet<int> { P.VAPOUR, P.DUST, P.SMOKE };

        private sealed class Spec
        {
            public double born, x, y, vx, vy, life, size, seed;
            public int k, col, flag;
        }

        private sealed class GhostState
        {
            public int k, col, flag, hops;
            public double x, y, vx, vy, life, max, size, seed;
        }

        private readonly double D;
        private readonly Func<double, double> ground;
        private readonly double[] box;
        private readonly Particles ps;
        private readonly List<Spec> specs = new List<Spec>();

        public Ghosts(double period, Func<double, double> ground = null, IReadOnlyList<int> sparks = null, int? haze = null, double[] box = null)
        {
            D = period;
            this.ground = ground ?? (_ => double.PositiveInfinity);
            this.box = box;
            ps = new Particles(new ParticlesOpts { ground = this.ground, sparks = sparks, haze = haze });
        }

        private static void move(GhostState q, double dt, double age, Func<double, double> ground)
        {
            switch (q.k)
            {
                case P.FIRE:
                    q.vy -= 95 * dt;
                    q.vx += sin(age * 17 + q.seed) * 30 * dt;
                    q.vx -= q.vx * 5 * dt;
                    q.vy -= q.vy * 3.2 * dt;
                    break;
                case P.GRIT:
                {
                    q.vy += Sim.GRAVITY * dt;
                    q.vx -= q.vx * 0.8 * dt;
                    double g = ground(q.x), ny = q.y + q.vy * dt;
                    q.x += q.vx * dt;
                    if (q.vy > 0 && q.y <= g && ny >= g)
                    {
                        q.y = g - 0.25;
                        if (q.vy > 130 && rand(q.seed * 1000, q.hops++) < 0.4) { q.vy = -q.vy * 0.25; q.vx = q.vx * 0.5; }
                        else { q.vx = q.vy = 0; q.life = Math.Min(q.life, 0.5); }
                    }
                    else q.y = ny;
                    return;
                }
                case P.SPARK:
                {
                    q.vy += Sim.GRAVITY * 0.45 * dt;
                    q.vx -= q.vx * 2.2 * dt;
                    q.vy -= q.vy * 2.2 * dt;
                    double g = ground(q.x), ny = q.y + q.vy * dt;
                    q.x += q.vx * dt;
                    if (q.vy > 0 && q.y <= g && ny >= g) { q.vy = -q.vy * 0.45; q.vx *= 0.7; q.y = g - 0.25; }
                    else q.y = ny;
                    return;
                }
                case P.STREAK:
                    q.vx += q.vx * 3 * dt;
                    q.vy += q.vy * 3 * dt;
                    break;
                case P.FLAKE:
                    q.vx -= q.vx * 2.2 * dt;
                    q.vy -= q.vy * 2.2 * dt - 35 * dt;
                    q.x += sin(age * 2.5 + q.seed) * 7 * dt;
                    break;
                case P.EMBER:
                    q.vy += (-30 + sin(age * 3 + q.seed) * 20) * dt;
                    q.vx += cos(age * 2.3 + q.seed) * 45 * dt;
                    q.vx -= q.vx * 1.6 * dt;
                    q.vy -= q.vy * 1.6 * dt;
                    break;
                case P.SMOKE:
                {
                    bool big = (q.flag & PF.BIG) != 0;
                    q.vy -= (big ? 23 : 16) * dt;
                    q.vx += sin(age * 1.3 + q.seed) * 8 * dt;
                    q.vx -= q.vx * 1.6 * dt;
                    q.vy -= q.vy * 1.2 * dt;
                    break;
                }
                case P.MOTE:
                    q.vx -= q.vx * 0.6 * dt;
                    q.vy -= q.vy * 0.6 * dt;
                    break;
                default:
                {
                    double drag = SOFT.Contains(q.k) ? 4 : 1.6;
                    q.vx -= q.vx * drag * dt;
                    q.vy -= q.vy * drag * dt + 5 * dt;
                    break;
                }
            }
            q.x += q.vx * dt;
            q.y += q.vy * dt;
        }

        public void add(double born, int k, double x, double y, double vx, double vy, double life, int? col = null, double size = 1, int flag = 0)
        {
            int n = specs.Count;
            double seed = rand(n, 41) * 100;
            if (k == P.STAR)
            {
                double m = Math.Ceiling((8 * D) / TAU), f = (TAU * m) / D - 8;
                if (f < 5) seed = f + 5 * Math.Floor(rand(n, 43) * 19);
            }
            specs.Add(new Spec { born = ((born % D) + D) % D, k = k, x = x, y = y, vx = vx, vy = vy, life = life, col = col ?? WHITE, size = size, flag = flag, seed = seed });
        }

        public int count => specs.Count;

        private Particle state(Spec s, double age)
        {
            var q = new GhostState { k = s.k, x = s.x, y = s.y, vx = s.vx, vy = s.vy, life = s.life, max = s.life, col = s.col, size = s.size, seed = s.seed, flag = s.flag, hops = 0 };
            double a = 0;
            while (a < age - 1e-9)
            {
                double dt = Math.Min(STEP, age - a);
                move(q, dt, a, ground);
                a += dt;
                q.life -= dt;
                if (q.life <= 0)
                {
                    if (q.k != P.FIRE || (q.flag & PF.SMOKES) == 0) return null;
                    bool big = (q.flag & PF.BIG) != 0;
                    double L = big ? 1.3 + rand(s.seed * 7, 1) : 0.8 + rand(s.seed * 7, 1) * 0.6;
                    q.k = P.SMOKE;
                    q.vx *= 0.6;
                    q.vy = q.vy * 0.6 - 6;
                    q.life = L;
                    q.max = L;
                    q.col = 0;
                    q.size = q.size * (big ? 0.85 : 0.7);
                    q.flag = big ? PF.BIG : 0;
                }
            }
            if (box != null && (q.x < box[0] || q.x > box[2] || q.y < box[1] || q.y > box[3])) return null;
            return new Particle { k = q.k, x = q.x, y = q.y, vx = q.vx, vy = q.vy, life = q.life, max = q.max, col = q.col, size = q.size, seed = q.seed, delay = 0, flag = q.flag };
        }

        public Particles at(double t)
        {
            ps.list.Clear();
            foreach (var s in specs)
            {
                double span = s.k == P.FIRE && (s.flag & PF.SMOKES) != 0 ? s.life + 2.4 : s.life;
                for (double age = (((t - s.born) % D) + D) % D; age < span; age += D)
                {
                    var q = state(s, age);
                    if (q != null) ps.list.Add(q);
                }
            }
            ps.t = t;
            return ps;
        }
    }

    public static class ScifiLib
    {
        public static void flash(Painter p, double t, double t0, double x, double y, double r, int c, double k, double life)
        {
            double a = t - t0;
            if (a < 0 || a >= life) return;
            double q = 1 - a / life;
            p.glow(x, y, r * (0.55 + 0.45 * q), c, k * q * q);
        }

        public static double since(double t, double t0, double D) => (((t - t0) % D) + D) % D;

        public static void strokeArc(Painter p, IReadOnlyList<double[]> pts, int halo, int body, int glow, double k = 1, double w = 1)
        {
            for (var pass = 0; pass < 3; pass++)
                for (var i = 1; i < pts.Count; i++)
                {
                    double ax = pts[i - 1][0], ay = pts[i - 1][1], bx = pts[i][0], by = pts[i][1];
                    double L = Math.Max(1, hypot(bx - ax, by - ay));
                    for (double d = 0; d <= L; d += 0.5)
                    {
                        double x = ax + ((bx - ax) * d) / L, y = ay + ((by - ay) * d) / L;
                        if (pass == 0) p.circle(x, y, (k > 0.6 ? 1.6 : 1.1) * w, halo);
                        else if (pass == 1) p.circle(x, y, (k > 0.6 ? 0.9 : 0.6) * w, body);
                        else if (k > 0.3) p.px(x, y, WHITE);
                    }
                    if (pass == 0 && i % 3 == 0) p.glow(ax, ay, 9 * w, glow, 0.45 * k);
                }
        }
    }
}
