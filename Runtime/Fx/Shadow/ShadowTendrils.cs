// port-of: src/fx/shadow/shadow-tendrils.js@52783a8329acb2f00707bda6c349cf7876ce0266
using System;
using System.Collections.Generic;
using static PixelFx.Px;

namespace PixelFx.Effects
{
    public sealed class ShadowTendrils : Effect
    {
        public const string ID = "shadow/shadow-tendrils";

        private static readonly Meta META = new Meta
        {
            name = "Shadow tendrils",
            desc = "A dark pool opens on the floor; tentacles with lit rims and hooked tips lash up out of it with a splash, writhe, and sink back as it closes.",
            tags = new[] { "shadow", "tentacle", "tendril", "ground", "dark", "magic", "one-shot" },
            size = new double[] { 208, 130 },
            origin = new double[] { 104, 106 },
            duration = 3.2,
            loop = false,
            fps = 30,
            bg = "ground",
            options = new Opts { ["palette"] = ShadowLib.VOID, ["seed"] = 3.0 },
        };

        public override Meta meta => META;

        private const double RX = 40, OPEN = 0.34, SHUT = 2.5, SINK = 0.5, LX = -0.6, LY = -0.8;

        private struct SpinePt
        {
            public double x, y, th, w, u, s;
        }

        private sealed class Tendril
        {
            public double x, y, L, W, lean, lam, om, ph, A, H, t0, t1;
            public bool back, hasWhip, up, down;
            public int curl;
            public double whipT, whipA;
        }

        private sealed class Splat
        {
            public double x, t0, s;
        }

        private sealed class LightPulse
        {
            public double x, y, r, k, life, max;
        }

        private static List<SpinePt> spine(Tendril T, double t)
        {
            double e = clamp((t - T.t0) / 0.2), s1 = clamp((t - T.t1) / SINK);
            if (e <= 0 || s1 >= 1) return null;
            double lift = 0.07 * sin(PI * clamp(s1 / 0.3)), down = ease.inOutCubic(clamp((s1 - 0.12) / 0.88));
            double rise = ease.outBack(e, 1.8) * (1 + lift) * (1 - down), hidden = (1 - rise) * T.L;
            double writhe = T.A * (0.25 + 0.75 * smooth(T.t0 + 0.08, T.t0 + 0.5, t));
            double hook = (0.04 + T.H * ease.outBack(clamp((t - T.t0 - 0.1) / 0.32), 2.5)) * (1 + 0.5 * s1) * (1 + 0.18 * sin(t * 2.3 + T.ph));
            double lean = T.lean + 0.12 * sin(t * 1.6 + T.ph);
            if (T.hasWhip) lean += T.whipA * exp(-pow((t - T.whipT) / 0.14, 2));
            double th = -PI / 2 + lean, x = T.x - cos(th) * hidden, y = T.y - sin(th) * hidden;
            int n = (int)Math.Ceiling(T.L / 0.5);
            var pts = new List<SpinePt>(n + 1);
            for (var i = 0; i <= n; i++)
            {
                double s = i * 0.5, u = s / T.L;
                pts.Add(new SpinePt { x = x, y = y, th = th, w = T.W * pow(1 - u, 0.75) + 0.45, u = u, s = s });
                th += 0.5 * (writhe * sin((s / T.lam) * TAU - T.om * t + T.ph) + T.curl * hook * smooth(0.58, 1, u));
                x += cos(th) * 0.5;
                y += sin(th) * 0.5;
            }
            return pts;
        }

        private static void tentacle(Painter p, Tendril T, List<SpinePt> pts, int[] C, double t)
        {
            double surf = T.y;
            for (var i = 0; i < pts.Count; i++)
            {
                var q = pts[i];
                if (q.y > surf) continue;
                double nx = -sin(q.th), ny = cos(q.th), ks = nx * LX + ny * LY >= 0 ? 1 : -1;
                for (double v = -q.w; v <= q.w; v += 0.5)
                {
                    double x = q.x + nx * v, y = q.y + ny * v, u = (v / q.w) * ks;
                    if (y <= surf) p.px(x, y, u > 0.55 ? C[2] : u > -0.45 ? C[1] : C[0]);
                }
            }
            double pulse = (t - T.t0) * 150, slow = (((t - T.t0) * 55) % (T.L * 1.8)) - 4;
            for (var i = 0; i < pts.Count; i++)
            {
                var q = pts[i];
                if (q.y > surf) continue;
                double nx = -sin(q.th), ny = cos(q.th), f = nx * LX + ny * LY, ks = f >= 0 ? 1 : -1;
                double lit = ks * q.w, x0 = q.x + nx * lit, y0 = q.y + ny * lit, x1 = q.x - nx * lit, y1 = q.y - ny * lit;
                if (y1 <= surf) p.px(x1, y1, C[3]);
                if (y0 <= surf) p.px(x0, y0, Math.Abs(f) > 0.8 && q.u > 0.15 ? C[7] : q.u > 0.85 ? C[6] : Math.Abs(f) > 0.3 ? C[6] : C[5]);
                if (q.u > 0.62 && q.u < 0.93 && q.s % 3 < 0.5) p.px(q.x + nx * T.curl * q.w * 0.45, q.y + ny * T.curl * q.w * 0.45, C[4]);
                double dp = Math.Min(Math.Abs(q.s - pulse), Math.Abs(q.s - slow) * 1.6);
                if (dp < 2.5) p.px(q.x, q.y, dp < 1 ? C[7] : C[5]);
            }
            var tip = pts[pts.Count - 1];
            if (tip.y <= surf)
            {
                p.px(tip.x, tip.y, WHITE);
                p.glow(tip.x, tip.y, 6, C[6], 0.25);
            }
            for (var i = 0; i < pts.Count; i += 8)
                if (pts[i].y < surf) p.glow(pts[i].x, pts[i].y, 9, C[4], 0.1);
            var pq = pts[Math.Min(pts.Count - 1, Math.Max(0, roundi(pulse * 2)))];
            if (pulse < T.L && pq.y < surf) p.glow(pq.x, pq.y, 10, C[6], 0.45);
            SpinePt? basePt = null;
            for (var i = 0; i < pts.Count; i++)
                if (pts[i].y <= surf) { basePt = pts[i]; break; }
            if (basePt.HasValue)
            {
                var bp = basePt.Value;
                double w = bp.w + 1.5;
                p.line(bp.x - w, surf, bp.x + w, surf, C[5]);
                p.px(bp.x - w - 1, surf + 0.5, C[3]);
                p.px(bp.x + w + 1, surf + 0.5, C[3]);
            }
        }

        private int[] C, DIM;
        private Rng R;
        private Particles ps;
        private Puffs puffs;
        private InkDrops drops;
        private List<PoolRipple> ripples;
        private List<Splat> splats;
        private List<LightPulse> lights;
        private List<Tendril> tents;
        private double t, acc;

        private static double rxAt(double tt) => RX * ease.outCubic(clamp(tt / OPEN)) * (1 - ease.inCubic(clamp((tt - SHUT) / 0.45)));
        private static bool inPool(double x, double tt) => Math.Abs(x) < rxAt(tt) * 0.95;

        public override void create(Opts o)
        {
            C = fit(o.colors("palette"), 8);
            R = new Rng(o.num("seed"));
            Func<double, double> floor = _ => 0;
            DIM = new[] { C[0], C[0], C[1], C[1], C[3], C[4], C[5], C[6] };
            ps = new Particles(new ParticlesOpts { rng = R, ground = floor, sparks = new[] { C[7], C[6], C[5], C[4] }, haze = C[4] });
            puffs = new Puffs(new PuffsOpts
            {
                rng = R,
                flame = new[] { C[7], C[6], C[5], C[4], C[3], C[2], C[1], C[1], C[0] },
                soot = new[] { mix(C[3], C[2], 0.55), mix(C[2], C[1], 0.5) },
                cap = mix(C[4], C[2], 0.5),
                rim = new[] { C[6], C[5], C[4] },
                floor = floor,
            });
            ripples = new List<PoolRipple>();
            splats = new List<Splat>();
            lights = new List<LightPulse>();
            t = 0; acc = 0;
            drops = new InkDrops(new InkDropsOpts
            {
                onLand = (x, _, __, s) =>
                {
                    if (inPool(x, t)) ripples.Add(new PoolRipple { x = x, t0 = t, life = 0.5, w = 0.6 });
                    else splats.Add(new Splat { x = x, t0 = t, s = s });
                },
            });
            (double x, double y)[] rows = { (-22, -2.5), (-8, -3), (7, -3), (21, -2.5), (-28, 2.5), (-1, 3), (27, 2.5) };
            int[] order = { 3, 0, 5, 2, 4, 1, 6 }, last = { 1, 5, 0, 6, 3, 2, 4 };
            tents = new List<Tendril>(rows.Length);
            for (var i = 0; i < rows.Length; i++)
            {
                var (x, y) = rows[i];
                bool back = y < 0;
                int sx = (int)sign(x);
                if (sx == 0) sx = 1;
                tents.Add(new Tendril
                {
                    x = x + R.range(-3, 3),
                    y = y,
                    back = back,
                    L = back ? R.range(46, 62) : R.range(32, 46),
                    W = back ? R.range(3.2, 4) : R.range(3.8, 4.6),
                    lean = sx * (0.06 + Math.Abs(x) / 120) + R.range(-0.06, 0.06),
                    curl = R.chance(0.75) ? -sx : sx,
                    lam = R.range(36, 50),
                    om = R.range(4.5, 7) * R.sign(),
                    ph = R.range(0, TAU),
                    A = R.range(0.06, 0.085),
                    H = R.range(0.15, 0.32),
                    t0 = 0.3 + order[i] * 0.045 + R.range(0, 0.03),
                    t1 = 1.5 + last[i] * 0.1 + R.range(0, 0.05),
                    hasWhip = R.chance(0.45),
                    whipT = 0,
                    whipA = 0,
                });
                var tr = tents[i];
                if (tr.hasWhip)
                {
                    tr.whipT = R.range(0.9, 1.5);
                    tr.whipA = R.range(0.28, 0.45) * R.sign();
                }
            }
        }

        private void splash(double x, double y, int n, double power)
        {
            for (var i = 0; i < n; i++) drops.add(x + R.range(-2, 2), y - 1, R.range(-70, 70) * power, -R.range(90, 230) * power, R.chance(0.4) ? 2 : 1);
            ripples.Add(new PoolRipple { x = x, t0 = t, life = 0.7, w = 1 });
            lights.Add(new LightPulse { x = x, y = y - 7, r = 30, k = 0.6 * power, life = 0.25, max = 0.25 });
        }

        public override void update(double dt, Opts o)
        {
            t += dt;
            for (var ti = 0; ti < tents.Count; ti++)
            {
                var T = tents[ti];
                if (!T.up && t >= T.t0)
                {
                    T.up = true;
                    splash(T.x, T.y, 12, 1);
                    for (var i = 0; i < 4; i++) ps.spawn(P.SPARK, T.x, T.y - 2, R.range(-80, 80), -R.range(120, 260), R.range(0.2, 0.45));
                }
                if (!T.down && t >= T.t1 + SINK * 0.8)
                {
                    T.down = true;
                    splash(T.x, T.y, 6, 0.6);
                }
                if (t > T.t0 + 0.2 && t < T.t1 && R.chance(dt * 1.6))
                {
                    var pts = spine(T, t);
                    if (pts != null)
                    {
                        var q = pts[(int)Math.Floor(R.range(0.3, 0.95) * pts.Count)];
                        if (q.y < T.y) ps.spawn(P.STAR, q.x - sin(q.th) * q.w, q.y + cos(q.th) * q.w, 0, -4, R.range(0.25, 0.5), C[6], R.range(1, 2.2));
                    }
                }
            }
            double r = rxAt(t);
            if (r > 8 && t < SHUT - 0.4)
            {
                for (acc += dt * 9; acc > 1; acc--)
                    puffs.spawn(PK.SOOT, R.range(-0.8, 0.8) * r, -R.range(1, 4), R.range(-8, 8), -R.range(14, 30), R.range(0.6, 0.85), R.range(3, 6));
                if (R.chance(dt * 16)) ps.spawn(P.MOTE, R.range(-0.8, 0.8) * r, -2, R.range(-8, 8), -R.range(30, 80), R.range(0.5, 1), R.pick(new[] { C[7], C[6], C[6], C[5] }), R.range(0.6, 1.1));
                if (R.chance(dt * 5)) ps.spawn(P.EMBER, R.range(-0.8, 0.8) * r, -3, R.range(-10, 10), -R.range(20, 45), R.range(0.6, 1), C[6]);
                if (R.chance(dt * 3)) ripples.Add(new PoolRipple { x = R.range(-0.7, 0.7) * r, t0 = t, life = 0.6, w = 0.5 });
                if (R.chance(dt * 7)) ps.spawn(P.VAPOUR, R.range(-0.7, 0.7) * r, -R.range(2, 8), R.range(-6, 6), -R.range(10, 22), R.range(0.6, 0.9), R.chance(0.5) ? C[3] : C[4], R.range(3, 6));
            }
            for (var i = ripples.Count - 1; i >= 0; i--) if (t - ripples[i].t0 > ripples[i].life) ripples.RemoveAt(i);
            for (var i = splats.Count - 1; i >= 0; i--) if (t - splats[i].t0 > 0.6) splats.RemoveAt(i);
            for (var i = lights.Count - 1; i >= 0; i--) if ((lights[i].life -= dt) <= 0) lights.RemoveAt(i);
            drops.update(dt);
            puffs.update(dt);
            ps.update(dt);
        }

        public override void drawBack(Painter p, double _, Opts o)
        {
            double r = rxAt(t), k = r / RX;
            ShadowLib.floorPool(p, C, r, t, ripples);
            if (k > 0)
            {
                p.glow(0, -16, 86, C[4], 0.22 * k);
                p.glow(0, -8, r * 1.7 + 12, C[4], 0.32 * k * (0.9 + 0.1 * sin(t * 5)));
                p.glow(0, 0, r * 1.15, C[5], 0.18 * k);
            }
            puffs.draw(p, PK.SOOT, new PuffLight { x = 0, y = 6, k = k, reach = 70 });
            ps.draw(p, "back");
            foreach (var T in tents)
                if (T.back)
                {
                    var pts = spine(T, t);
                    if (pts != null) tentacle(p, T, pts, DIM, t);
                }
        }

        public override void draw(Painter p, double _, Opts o)
        {
            foreach (var T in tents)
                if (!T.back)
                {
                    var pts = spine(T, t);
                    if (pts != null) tentacle(p, T, pts, C, t);
                }
            drops.draw(p, C[1], C[5]);
            foreach (var s in splats)
            {
                double a = 1 - (t - s.t0) / 0.6;
                p.dot(s.x, -0.5, C[1], a * 1.5);
                p.dot(s.x + 1, -0.5, C[2], a);
                if (s.s > 1) p.dot(s.x - 1, -0.5, C[2], a);
                p.dot(s.x, -1.5, C[5], a);
            }
            ps.draw(p, "front");
            foreach (var l in lights)
            {
                double q = l.life / l.max;
                p.glow(l.x, l.y, l.r * (0.6 + 0.4 * q), C[5], l.k * q * q);
            }
        }
    }
}
