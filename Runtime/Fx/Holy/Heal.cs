// port-of: src/fx/holy/heal.js@b6640aeffdc0d855bb6afe9ac2724f67646e3349
using System;
using System.Collections.Generic;
using static PixelFx.Px;
using static PixelFx.Effects.HolyLib;

namespace PixelFx.Effects
{
    public sealed class Heal : Effect
    {
        public const string ID = "holy/heal";

        private static readonly Meta META = new Meta
        {
            name = "Heal",
            desc = "Petals of light bloom under the feet, a hoop of light rises up the body restoring its colour and leaving sparkles, and motes spiral up and pop into tiny hearts.",
            tags = new[] { "holy", "heal", "restore", "buff", "petals", "hearts", "character", "one-shot" },
            size = new double[] { 80, 104 },
            origin = new double[] { 40, 92 },
            duration = 1.9,
            loop = false,
            fps = 30,
            bg = "ground",
            actor = 2,
            options = new Opts { ["palette"] = new[] { "#3d2027", "#7d3f35", "#c97a4a", "#f2b46a", "#ffd994", "#fff0cf", "#fffaf2", "#ffffff" }, ["seed"] = 2.0 },
        };

        public override Meta meta => META;

        private static readonly Pose HURT = Pose.of("turn", 0.8, "crouch", 5, "lean", 3, "hy", 1, "fx", 1, "fy", -21, "bx", 7, "by", -15, "ffx", 4, "fbx", -3);
        private static readonly Pose UP = Pose.of("turn", 1.15, "crouch", -1, "fx", -13, "fy", -36, "bx", 14, "by", -36, "hy", -1, "ffx", -3, "fbx", 4);
        private static readonly Act ACT = new Act
        {
            onBody = true,
            poses = new List<Key>
            {
                new Key(-0.3, HURT),
                new Key(0.16, HURT.with(Pose.of("crouch", 6))),
                new Key(0.5, HURT.with(Pose.of("crouch", 3, "lean", 1, "hy", 0))),
                new Key(0.78, UP),
                new Key(1.2, UP.with(Pose.of("crouch", 0, "fy", -30, "by", -30, "hy", 0))),
                new Key(1.9, READY),
            },
        };

        public override Act act => ACT;

        private const double SY = 0.3, PR = 16, LIFT0 = 0.16, LIFT1 = 0.74, TOPY = -43;
        private const int NP = 8;
        private static readonly string[] HEART = { ".#.#.", "#####", ".###.", "..#.." };

        // a tiny heart of light: cream body, a white glint, a warm rim
        private static void heart(Painter p, double x, double y, int[] C, double a)
        {
            int X = roundi(x) - 2, Y = roundi(y) - 2;
            bool at(int i, int j) => j >= 0 && j < 4 && i >= 0 && i < 5 && HEART[j][i] == '#';
            for (var j = -1; j <= 4; j++)
                for (var i = -1; i <= 5; i++)
                {
                    if (at(i, j)) p.dot(X + i, Y + j, i == 1 && j == 1 ? WHITE : j >= 2 ? C[5] : C[6], a);
                    else if (at(i - 1, j) || at(i + 1, j) || at(i, j - 1) || at(i, j + 1)) p.dot(X + i, Y + j, C[3], a * 0.9);
                }
            p.glow(x, y, 6, C[5], 0.4 * a);
        }

        private sealed class Petal
        {
            public double a, t0, w;
        }

        private sealed class Mote
        {
            public double t0, th0, r0, y0, w, v, life;
            public bool kind;
        }

        private int[] C;
        private Actor A;
        private Shape S;
        private Rng R;
        private Particles ps;
        private Lights lights;
        private Dictionary<int, List<int>> rows;
        private Petal[] petals;
        private List<Mote> motes;
        private double t;
        private bool burst;
        private int lastRow;

        public override void create(Opts o)
        {
            C = fit(o.colors("palette"), 8);
            A = o.get("actor") as Actor;
            S = shapeOf(A);
            R = new Rng(o.num("seed"));
            ps = new Particles(new ParticlesOpts { rng = R, ground = _ => 0, sparks = new[] { WHITE, C[6], C[5], C[4] } });
            lights = new Lights();
            rows = new Dictionary<int, List<int>>();
            foreach (var pt in S.edge)
            {
                if (!rows.TryGetValue(pt.y, out var xs)) rows[pt.y] = xs = new List<int>();
                xs.Add(pt.x);
            }
            // petals, each blooming on its own beat round the ring
            petals = new Petal[NP];
            for (var k = 0; k < NP; k++)
                petals[k] = new Petal { a = ((double)k / NP) * TAU + 0.2, t0 = 0.02 + ((k * 3) % NP) * 0.035, w = R.range(4.2, 5.2) };
            // motes riding a spiral up round the body: from the petal tips as they open, and from the hoop when it bursts
            motes = new List<Mote>(NP + 8);
            for (var k = 0; k < NP; k++)
                motes.Add(new Mote { t0 = 0.2 + k * 0.05, th0 = petals[k].a, r0 = PR * 0.9, y0 = -1, w = 4.2 * (k % 2 != 0 ? 1 : -1), v = R.range(46, 58), life = R.range(0.75, 0.95), kind = (k % 2) != 0 });
            for (var k = 0; k < 8; k++)
                motes.Add(new Mote { t0 = LIFT1 + R.range(0, 0.06), th0 = ((double)k / 8) * TAU, r0 = R.range(12, 18), y0 = TOPY + R.range(-2, 4), w = 3.6 * (k % 2 != 0 ? 1 : -1), v = R.range(14, 34), life = R.range(0.35, 0.6), kind = ((k + 1) % 2) != 0 });
            t = 0;
            burst = false;
            lastRow = 1;
        }

        private static double hoopY(double tt) => lerp(0, TOPY, ease.inOutSine(seg(tt, LIFT0, LIFT1)));
        private static double hoopR(double tt) => lerp(PR, 12, seg(tt, LIFT0, LIFT1));

        private double bloom(int k, double tt)
        {
            var pe = petals[k];
            return ease.outBack(seg(tt, pe.t0, pe.t0 + 0.3), 1.8) * (1 - ease.inBack(seg(tt, 1.25 + k * 0.02, 1.6 + k * 0.02), 1.4));
        }

        // a petal of a lotus of light round the feet: rooted on a ring on the floor, leaning out as it opens,
        // foreshortened as it turns away; a lit rim, a white vein, a translucent warm body, a white tip
        private void petal(Painter p, int k, bool back)
        {
            var pe = petals[k];
            double g = pe.a + t * 0.4;
            var near = sin(g) >= 0;
            var b = bloom(k, t);
            if (near == back || b <= 0.02) return;
            double ca = cos(g), sa = sin(g), rb = 6, rt = rb + 9 * Math.Min(1.2, b), h = (k % 2 != 0 ? 7 : 9) * b;
            double bx = ca * rb, by = sa * rb * SY, tx = ca * rt, ty = sa * rt * SY - h, L = hypot(tx - bx, ty - by);
            if (L < 1.5) return;
            double ux = (tx - bx) / L, uy = (ty - by) / L, W = pe.w * Math.Min(1, b) * (0.35 + 0.65 * Math.Abs(sa)), pad = W + 1;
            p.each(Math.Min(bx, tx) - pad, Math.Min(by, ty) - pad, Math.Max(bx, tx) + pad, Math.Max(by, ty) + pad, (x, y, sx, sy) =>
            {
                double dx = x - bx, dy = y - by, u = (dx * ux + dy * uy) / L;
                if (u < 0 || u > 1) return;
                double hw = W * pow(sin(Math.PI * pow(u, 0.6)), 0.7) + 0.2, v = Math.Abs(-dx * uy + dy * ux) / hw;
                if (v > 1) return;
                if (u > 0.9) { p.put(sx, sy, WHITE, 1); return; }
                if (v > 0.7) { p.put(sx, sy, u < 0.3 ? C[3] : u < 0.7 ? C[5] : C[6], 1); return; }
                if (v < 0.2 && u > 0.15 && u < 0.85) { p.put(sx, sy, u < 0.55 ? C[5] : C[6], back ? 0.75 : 0.85); return; }
                p.blendPx(sx, sy, u < 0.45 ? C[3] : C[4], back ? 0.6 : 0.45);
            });
            p.glow(tx, ty, 5, C[5], 0.35 * Math.Min(1, b));
        }

        // the hoop of light rising up the body: far half behind, near half in front, a soft glow round it
        private void hoop(Painter p, bool back)
        {
            if (t < LIFT0 || t > LIFT1 + 0.12) return;
            double y = hoopY(t), r = hoopR(t) * (t > LIFT1 ? 1 - (t - LIFT1) / 0.12 : 1);
            var keep = back ? FAR : NEAR;
            oval(p, 0, y, r, r * SY, colorFn(g => sin(g) > 0.5 ? WHITE : C[6]), back ? 0.8 : 1, keep);
            if (!back)
            {
                oval(p, 0, y + 1, r - 0.5, r * SY, C[4], 1, keep);
                for (var i = -2; i <= 2; i++) p.glow(i * r * 0.45, y, 8, C[5], 0.32);
            }
        }

        // the spiralling motes, each popping into a heart or a sparkle at the end of its ride
        private void ridersDraw(Painter p, bool back)
        {
            foreach (var m in motes)
            {
                var a = t - m.t0;
                if (a < 0) continue;
                (double x, double y, double z) at(double aa)
                {
                    double th = m.th0 + m.w * aa, r = m.r0 * (1 - 0.45 * (aa / m.life));
                    return (cos(th) * r, m.y0 - m.v * aa, sin(th));
                }
                if (a < m.life)
                {
                    var pt = at(a);
                    if ((pt.z < 0) != back) continue;
                    for (var j = 0; j < 7; j++)
                    {
                        var aj = a - j * 0.03;
                        if (aj < 0) break;
                        var tj = at(aj);
                        if ((tj.z < 0) != back) continue;
                        p.dot(tj.x, tj.y, j == 0 ? WHITE : j < 3 ? C[6] : C[5], (1 - j / 7.0) * (back ? 0.6 : 1));
                    }
                    p.glow(pt.x, pt.y, 4, C[5], back ? 0.2 : 0.4);
                    continue;
                }
                // the pop: a quick sparkle, then a heart (or a star) that floats up and fades
                var u = (a - m.life) / 0.36;
                if (u >= 1 || back) continue;
                var end = at(m.life);
                var k = 1 - smooth(0.5, 1, u);
                if (u < 0.12) sparkle(p, end.x, end.y, 3, WHITE, C[6], 0.5);
                else if (m.kind) heart(p, end.x, end.y - u * 6, C, k);
                else sparkle(p, end.x, end.y - u * 5, 1 + 2 * k * (0.7 + 0.3 * sin(a * 30)), WHITE, C[5], 0.45 * k);
            }
        }

        public override void update(double dt, Opts o)
        {
            t += dt;
            // the hoop leaves sparkles on the body as it passes each row
            if (t > LIFT0 && t < LIFT1)
            {
                var Y = roundi(hoopY(t));
                for (var y = lastRow; y > Y; y--)
                {
                    if (!rows.TryGetValue(y, out var xs) || !R.chance(0.45)) continue;
                    ps.spawn(P.STAR, R.pick(xs) + R.range(-1, 1) * 2, y, R.range(-4, 4), -R.range(4, 12), R.range(0.3, 0.55), R.chance(0.5) ? WHITE : C[6], R.range(0.6, 1.6));
                }
                lastRow = Math.Min(lastRow, Y);
            }
            if (!burst && t >= LIFT1)
            {
                burst = true;
                lights.add(0, TOPY, 26, C[5], 0.55, 0.3);
                lights.add(0, TOPY, 10, WHITE, 0.45, 0.08);
            }
            ps.update(dt);
            lights.update(dt);
        }

        public override void drawBack(Painter p, double _, Opts o)
        {
            // a warm pool under the flower
            var pool = smooth(0, 0.2, t) * (1 - smooth(1.3, 1.75, t));
            if (pool > 0) p.glow(0, -2, 30, C[4], 0.3 * pool);
            for (var k = 0; k < NP; k++) petal(p, k, true);
            hoop(p, true);
            ps.draw(p, "back");
            ridersDraw(p, true);
        }

        public override void draw(Painter p, double _, Opts o)
        {
            // drained of colour above the hoop, restored below it with a warm glow at the line
            var drain = smooth(0, 0.08, t);
            if (t < LIFT1 + 0.35)
            {
                var Y = t < LIFT0 ? 1 : hoopY(t);
                var done = t >= LIFT1;
                recolor(p, A, (c, x, y) =>
                {
                    var d = y - Y;
                    if (!done && d < -0.5)
                    {
                        var l = luma(c) * 0.88;
                        return mix(c, rgb(l * 236, l * 226, l * 222), 0.68 * drain);
                    }
                    if (!done && d < 1) return WHITE;
                    if (!done && d < 2.5) return C[6];
                    var k = done ? 0.45 * (1 - seg(t, LIFT1, LIFT1 + 0.35)) : 0.5 * exp(-(d - 2.5) / 5);
                    return k > 0.05 ? mix(c, C[5], k) : 0;
                });
                if (t > LIFT0 && !done) p.glow(0, Y, 18, C[5], 0.35);
            }
            for (var k = 0; k < NP; k++) petal(p, k, false);
            hoop(p, false);
            if (t >= LIFT1 && t < LIFT1 + 0.25) sparkle(p, 0, TOPY, 8 * (1 - (t - LIFT1) / 0.25), WHITE, C[5], 0.6);
            ridersDraw(p, false);
            ps.draw(p, "front");
            lights.draw(p);
        }
    }
}
