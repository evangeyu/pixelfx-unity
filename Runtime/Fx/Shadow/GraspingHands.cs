// port-of: src/fx/shadow/grasping-hands.js@e47ad0b135d79fbaa2bef7e4d88799c180b30ff8
using System;
using System.Collections.Generic;
using static PixelFx.Px;

namespace PixelFx.Effects
{
    public sealed class GraspingHands : Effect
    {
        public const string ID = "shadow/grasping-hands";

        private static readonly Meta META = new Meta
        {
            name = "Grasping hands",
            desc = "Shadow arms burst up out of a dark pool with a splash, clench their hands into claws, strain, and are dragged back under, fingers clawing at the air.",
            tags = new[] { "shadow", "hands", "arms", "grab", "ground", "dark", "magic", "one-shot" },
            size = new double[] { 200, 116 },
            origin = new double[] { 100, 100 },
            duration = 3.1,
            loop = false,
            fps = 30,
            bg = "ground",
            options = new Opts { ["palette"] = ShadowLib.VOID, ["seed"] = 5.0 },
        };

        public override Meta meta => META;

        private const double RX = 42, OPEN = 0.32, SHUT = 2.35, LX = -0.6, LY = -0.8;

        private struct SpinePt
        {
            public double x, y, th, w, u;
        }

        private sealed class Arm
        {
            public double x, y, L, W, lean, bend, curve, t0, td, ph;
            public bool back, up, shut, down;
            public int curl;
            public bool hasSnap;
            public double snapX, snapY, snapT0;
        }

        private sealed class Splat
        {
            public double x, t0, s;
        }

        private sealed class LightPulse
        {
            public double x, y, r, k, life, max;
        }

        private static double gripOf(Arm A, double t)
        {
            double shut = ease.outBack(clamp((t - A.t0 - 0.3) / 0.12), 2.2), splay = smooth(A.td, A.td + 0.12, t);
            return shut * (1 - splay) - 0.35 * splay;
        }

        private static List<SpinePt> arm(Arm A, double t)
        {
            double e = clamp((t - A.t0) / 0.22), d = clamp((t - A.td) / 0.34);
            if (e <= 0 || d >= 1) return null;
            double rise = ease.outBack(e, 1.6) * (1 - ease.inQuad(d)), hidden = (1 - rise) * A.L;
            double grip = gripOf(A, t), strain = t > A.t0 + 0.5 && t < A.td ? sin(t * 47 + A.ph) * 0.03 : 0;
            double elbow = A.bend * (0.3 + 0.7 * grip) * (1 - d) + strain, lean = A.lean + 0.06 * sin(t * 2.2 + A.ph) + d * A.lean * 0.6;
            double th = -PI / 2 + lean, x = A.x - cos(th) * hidden, y = A.y - sin(th) * hidden;
            int n = (int)Math.Ceiling(A.L / 0.5);
            var pts = new List<SpinePt>(n + 1);
            for (var i = 0; i <= n; i++)
            {
                double s = i * 0.5, u = s / A.L;
                pts.Add(new SpinePt { x = x, y = y, th = th, w = A.W * (1 - 0.5 * u) + 0.4, u = u });
                th += 0.5 * (elbow * exp(-pow((u - 0.52) / 0.07, 2)) / (0.07 * Math.Sqrt(PI) * A.L) + A.curve / A.L);
                x += cos(th) * 0.5;
                y += sin(th) * 0.5;
            }
            return pts;
        }

        private static void drawArm(Painter p, Arm A, List<SpinePt> pts, int[] C)
        {
            double surf = A.y;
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
            for (var i = 0; i < pts.Count; i++)
            {
                var q = pts[i];
                if (q.y > surf) continue;
                double nx = -sin(q.th), ny = cos(q.th), f = nx * LX + ny * LY, ks = f >= 0 ? 1 : -1, l = ks * q.w;
                if (q.y - ny * l <= surf) p.px(q.x - nx * l, q.y - ny * l, C[3]);
                if (q.y + ny * l <= surf) p.px(q.x + nx * l, q.y + ny * l, Math.Abs(f) > 0.8 ? C[7] : C[6]);
            }
            SpinePt? basePt = null;
            for (var i = 0; i < pts.Count; i++)
                if (pts[i].y <= surf) { basePt = pts[i]; break; }
            if (basePt.HasValue)
            {
                var bp = basePt.Value;
                p.line(bp.x - bp.w - 1.5, surf, bp.x + bp.w + 1.5, surf, C[5]);
            }
        }

        private static void drawHand(Painter p, Arm A, List<SpinePt> pts, int[] C, double t)
        {
            var tip = pts[pts.Count - 1];
            if (tip.y > A.y - 2) return;
            double th = tip.th, dx = cos(th), dy = sin(th), nx = -dy, ny = dx, g = gripOf(A, t);
            int side = A.curl;
            double cx = tip.x + dx * 2.6, cy = tip.y + dy * 2.6;
            p.shade(cx - 5, cy - 5, cx + 5, cy + 5, (x, y, _) =>
            {
                double a = (x - cx) * dx + (y - cy) * dy, b = (x - cx) * nx + (y - cy) * ny, d = (a / 3) * (a / 3) + (b / 2.7) * (b / 2.7);
                if (d > 1.25) return 0;
                if (d > 1) return b * side < 0 ? C[6] : C[3];
                return b * side < -1 ? C[2] : C[1];
            });
            (double, double) bone(double x0, double y0, double ang, double len, bool last)
            {
                double x1 = x0 + cos(ang) * len, y1 = y0 + sin(ang) * len;
                double ox = round(-sin(ang) * side * -1), oy = round(cos(ang) * side * -1);
                p.line(x0, y0, x1, y1, C[1]);
                p.line(x0 + ox, y0 + oy, x1 + ox, y1 + oy, C[5]);
                if (last)
                {
                    p.px(x1, y1, WHITE);
                    p.px(x1 + cos(ang), y1 + sin(ang), C[7]);
                }
                return (x1, y1);
            }
            double spread = 1 - 0.65 * Math.Max(0, g), curl = g * 1.2;
            double[] fOffsets = { -2.2, -0.75, 0.75, 2.2 };
            for (var i = 0; i < fOffsets.Length; i++)
            {
                double fo = fOffsets[i];
                double bx = cx + dx * 2.6 + nx * fo * 0.9, by = cy + dy * 2.6 + ny * fo * 0.9, len = i == 0 || i == 3 ? 2.6 : 3.2;
                double a0 = th + fo * 0.2 * spread;
                var (fx, fy) = bone(bx, by, a0 + curl * side * 0.6, len, false);
                bone(fx, fy, a0 + curl * side * 1.5, len * 0.85, true);
            }
            var (tx, ty) = bone(cx - nx * side * 2.4, cy - ny * side * 2.4, th - side * (1 - 0.6 * g), 2.4, false);
            bone(tx, ty, th - side * (0.6 - 1.4 * g), 2, true);
            p.glow(cx, cy, 8, C[5], 0.18 + 0.3 * Math.Max(0, g));
        }

        private int[] C, DIM;
        private Rng R;
        private Particles ps;
        private Puffs puffs;
        private InkDrops drops;
        private List<PoolRipple> ripples;
        private List<Splat> splats;
        private List<LightPulse> lights;
        private List<Arm> arms;
        private double t, acc;

        private static double rxAt(double tt) => RX * ease.outCubic(clamp(tt / OPEN)) * (1 - ease.inCubic(clamp((tt - SHUT) / 0.45)));

        public override void create(Opts o)
        {
            C = fit(o.colors("palette"), 8);
            DIM = new[] { C[0], C[0], C[1], C[1], C[3], C[4], C[5], C[6] };
            R = new Rng(o.num("seed"));
            Func<double, double> floor = _ => 0;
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
                onLand = (x, y, v, s) =>
                {
                    if (Math.Abs(x) < rxAt(t) * 0.95) ripples.Add(new PoolRipple { x = x, t0 = t, life = 0.5, w = 0.6 });
                    else splats.Add(new Splat { x = x, t0 = t, s = s });
                },
            });
            (double x, double y, int toward)[] lay = { (-20, -2.5, 1), (17, -2.5, -1), (-30, 2.5, 1), (28, 2.5, -1) };
            int[] t0Ord = { 1, 3, 0, 2 }, tdOrd = { 2, 0, 3, 1 };
            arms = new List<Arm>(lay.Length);
            for (var i = 0; i < lay.Length; i++)
            {
                var (x, y, toward) = lay[i];
                bool back = y < 0;
                arms.Add(new Arm
                {
                    x = x + R.range(-3, 3),
                    y = y,
                    back = back,
                    L = back ? R.range(44, 52) : R.range(36, 44),
                    W = back ? R.range(3.2, 3.8) : R.range(3.6, 4.2),
                    lean = -toward * R.range(0.16, 0.3),
                    bend = toward * R.range(0.35, 0.6),
                    curve = toward * R.range(0.05, 0.15),
                    curl = toward,
                    t0 = 0.3 + t0Ord[i] * 0.06 + R.range(0, 0.03),
                    td = 1.45 + tdOrd[i] * 0.09 + R.range(0, 0.05),
                    ph = R.range(0, TAU),
                });
            }
        }

        private void splash(double x, double y, int n, double k)
        {
            for (var i = 0; i < n; i++) drops.add(x + R.range(-2, 2), y - 1, R.range(-70, 70) * k, -R.range(90, 220) * k, R.chance(0.4) ? 2 : 1);
            ripples.Add(new PoolRipple { x = x, t0 = t, life = 0.7, w = 1 });
            lights.Add(new LightPulse { x = x, y = y - 7, r = 30, k = 0.55 * k, life = 0.25, max = 0.25 });
        }

        public override void update(double dt, Opts o)
        {
            t += dt;
            for (var ai = 0; ai < arms.Count; ai++)
            {
                var A = arms[ai];
                if (!A.up && t >= A.t0)
                {
                    A.up = true;
                    splash(A.x, A.y, 12, 1);
                }
                if (!A.shut && t >= A.t0 + 0.36)
                {
                    A.shut = true;
                    var pts = arm(A, t);
                    if (pts != null)
                    {
                        var q = pts[pts.Count - 1];
                        lights.Add(new LightPulse { x = q.x, y = q.y, r = 22, k = 0.7, life = 0.2, max = 0.2 });
                        A.hasSnap = true;
                        A.snapX = q.x + cos(q.th) * 4;
                        A.snapY = q.y + sin(q.th) * 4;
                        A.snapT0 = t;
                        for (var i = 0; i < 6; i++)
                        {
                            double a = R.range(0, TAU), sp = R.range(60, 130);
                            ps.spawn(P.SPARK, A.snapX, A.snapY, cos(a) * sp, sin(a) * sp - 20, R.range(0.12, 0.3));
                        }
                        puffs.spawn(PK.SOOT, A.snapX, A.snapY, 0, -12, 0.6, 3.5);
                    }
                }
                if (!A.down && t >= A.td + 0.28)
                {
                    A.down = true;
                    splash(A.x, A.y, 8, 0.7);
                }
            }
            double r = rxAt(t);
            if (r > 8 && t < SHUT - 0.4)
            {
                for (acc += dt * 8; acc > 1; acc--)
                    puffs.spawn(PK.SOOT, R.range(-0.8, 0.8) * r, -R.range(1, 4), R.range(-8, 8), -R.range(14, 28), R.range(0.6, 0.85), R.range(3, 6));
                if (R.chance(dt * 12)) ps.spawn(P.MOTE, R.range(-0.8, 0.8) * r, -2, R.range(-8, 8), -R.range(30, 70), R.range(0.5, 0.9), R.pick(new[] { C[7], C[6], C[5] }), R.range(0.6, 1));
                if (R.chance(dt * 6)) ps.spawn(P.VAPOUR, R.range(-0.7, 0.7) * r, -R.range(2, 8), R.range(-6, 6), -R.range(10, 22), R.range(0.6, 0.9), R.chance(0.5) ? C[3] : C[4], R.range(3, 6));
                if (R.chance(dt * 3)) ripples.Add(new PoolRipple { x = R.range(-0.7, 0.7) * r, t0 = t, life = 0.6, w = 0.5 });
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
                p.glow(0, -16, 80, C[4], 0.2 * k);
                p.glow(0, -8, r * 1.7 + 12, C[4], 0.3 * k);
                p.glow(0, 0, r * 1.15, C[5], 0.16 * k);
            }
            puffs.draw(p, PK.SOOT, new PuffLight { x = 0, y = 6, k = k, reach = 70 });
            ps.draw(p, "back");
            foreach (var A in arms)
                if (A.back)
                {
                    var pts = arm(A, t);
                    if (pts != null)
                    {
                        drawArm(p, A, pts, DIM);
                        drawHand(p, A, pts, DIM, t);
                    }
                }
        }

        public override void draw(Painter p, double _, Opts o)
        {
            foreach (var A in arms)
                if (!A.back)
                {
                    var pts = arm(A, t);
                    if (pts != null)
                    {
                        drawArm(p, A, pts, C);
                        drawHand(p, A, pts, C, t);
                    }
                }
            foreach (var A in arms)
                if (A.hasSnap && t - A.snapT0 < 0.22)
                {
                    double u = (t - A.snapT0) / 0.22;
                    ShadowLib.ringFast(p, A.snapX, A.snapY, 2 + 5 * ease.outCubic(u), 1, u < 0.4 ? C[6] : u < 0.7 ? C[5] : C[3]);
                }
            drops.draw(p, C[1], C[5]);
            foreach (var s in splats)
            {
                double a = 1 - (t - s.t0) / 0.6;
                p.dot(s.x, -0.5, C[1], a * 1.5);
                p.dot(s.x + 1, -0.5, C[2], a);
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
