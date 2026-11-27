// The lit floor line is adapted from Sprite Fusion's open-source heal (https://www.spritefusion.com/pixel-art-vfx/heal),
// MIT License, Copyright (c) 2026 Hugo Duprez.
// port-of: src/fx/holy/resurrection.js@3e58ca3ab5ef83a5080fa92aa74305a065f927c2
using System;
using System.Collections.Generic;
using static PixelFx.Px;
using static PixelFx.Effects.HolyLib;

namespace PixelFx.Effects
{
    public sealed class Resurrection : Effect
    {
        public const string ID = "holy/resurrection";

        private static readonly Meta META = new Meta
        {
            name = "Resurrection",
            desc = "Light pours down on the fallen and life climbs back up the body; wings of light unfold, a halo forms, one great wingbeat, then the wings scatter into feathers.",
            tags = new[] { "holy", "revive", "resurrect", "wings", "halo", "light", "character", "one-shot" },
            size = new double[] { 192, 160 },
            origin = new double[] { 96, 140 },
            duration = 4.8,
            loop = false,
            fps = 30,
            bg = "ground",
            actor = 2,
            options = new Opts { ["palette"] = GOLD, ["ash"] = ASH, ["seed"] = 5.0 },
        };

        public override Meta meta => META;

        private static readonly Pose DOWN = Pose.of("turn", 0.9, "crouch", 8, "lean", 6, "hy", 2, "fx", -4, "fy", -10, "bx", 9, "by", -10, "ffx", 8, "fbx", -7);
        private static readonly Pose RISEN = Pose.of("turn", 1.15, "crouch", -1, "fx", -15, "fy", -33, "bx", 16, "by", -33, "hy", -1, "ffx", -3, "ffy", -5, "fbx", 4, "fby", -5);
        private static readonly Act ACT = new Act
        {
            onBody = true,
            follow = 0.6,
            poses = new List<Key>
            {
                new Key(0, DOWN),
                new Key(0.5, DOWN),
                new Key(0.85, DOWN.with(Pose.of("crouch", 6, "lean", 4, "hy", 1))),
                new Key(1.15, Pose.of("turn", 1, "crouch", 2, "fx", -8, "fy", -17, "bx", 9, "by", -17)),
                new Key(1.5, RISEN.with(Pose.of("y", -2))),
                new Key(1.95, RISEN.with(Pose.of("y", -3))),
                new Key(2.1, RISEN.with(Pose.of("y", -2, "crouch", 1, "fy", -37, "by", -37))),
                new Key(2.3, RISEN.with(Pose.of("y", -9, "fx", -15, "fy", -38, "bx", 16, "by", -38))),
                new Key(2.95, RISEN.with(Pose.of("y", -6))),
                new Key(3.8, Pose.of("turn", 1, "y", 0, "crouch", 2, "fx", -8, "fy", -17, "bx", 9, "by", -17)),
                new Key(4.3, READY),
                new Key(4.8, READY),
            },
            dust = new List<Dust> { new Dust { t = 3.8, x = 0, n = 5 } },
        };

        public override Act act => ACT;

        private const double TOP = -140;
        // the story: the light pours, life climbs the body, wings and halo, the beat, the wings come apart
        private const double POUR = 0.34, CL0 = 0.5, CL1 = 1.15, W0 = 1.1, H0 = 1.24, H1 = 1.5, B0 = 1.95, B1 = 2.25, B2 = 2.37, B3 = 2.8, SC = 2.95, GONE = 3.85;
        private const double HX = 0, HY = -47, HRX = 9.5, HRY = 2.6;

        // the right wing (the left mirrors it), from its shoulder: the arm folded and spread, then each feather
        // [where along the arm 0..1, angle spread, length, width, kind]: 0 primary, 1 secondary, 2 covert
        private static readonly double[] SHOULDER = { 4, -20 };
        private static readonly double[][] ARM_OPEN = { new double[] { 0, 0 }, new double[] { 7, -9 }, new double[] { 15, -19 }, new double[] { 20, -27 } };
        private static readonly double[][] ARM_FOLD = { new double[] { 0, 0 }, new double[] { 2, -2 }, new double[] { 3, -3 }, new double[] { 4, -3 } };
        private static readonly double[][] QUILLS =
        {
            new double[] { 0.14, 1.35, 11, 2.6, 1 }, new double[] { 0.26, 1.12, 14, 2.8, 1 }, new double[] { 0.38, 0.88, 17, 3, 1 }, new double[] { 0.5, 0.62, 19, 3.1, 1 }, new double[] { 0.62, 0.35, 21, 3.2, 1 }, new double[] { 0.72, 0.08, 23, 3.3, 1 },
            new double[] { 0.8, -0.2, 26, 3.4, 0 }, new double[] { 0.85, -0.45, 29, 3.5, 0 }, new double[] { 0.9, -0.72, 31, 3.6, 0 }, new double[] { 0.95, -1, 30, 3.6, 0 }, new double[] { 1, -1.3, 26, 3.4, 0 },
            new double[] { 0.22, 1.2, 7, 2.2, 2 }, new double[] { 0.34, 0.98, 8, 2.3, 2 }, new double[] { 0.46, 0.75, 9, 2.4, 2 }, new double[] { 0.58, 0.5, 10, 2.5, 2 }, new double[] { 0.7, 0.22, 10, 2.5, 2 }, new double[] { 0.81, -0.1, 11, 2.6, 2 }, new double[] { 0.92, -0.5, 11, 2.6, 2 },
        };
        private static readonly double[] FLEX = { 1, 0.5, 0.3 };

        private static double[] along(IReadOnlyList<double[]> pts, double s)
        {
            double L = 0;
            var seglen = new double[pts.Count - 1];
            for (var i = 1; i < pts.Count; i++) L += seglen[i - 1] = hypot(pts[i][0] - pts[i - 1][0], pts[i][1] - pts[i - 1][1]);
            var d = s * L;
            for (var i = 0; i < seglen.Length; i++)
            {
                if (d <= seglen[i] || i == seglen.Length - 1)
                {
                    var f = truthy(seglen[i]) ? clamp(d / seglen[i]) : 0;
                    return new[] { lerp(pts[i][0], pts[i + 1][0], f), lerp(pts[i][1], pts[i + 1][1], f) };
                }
                d -= seglen[i];
            }
            return pts[pts.Count - 1];
        }

        // the beat: a slow raise, a hard fast downstroke, a recovery that overshoots a touch
        private static double beat(double t)
        {
            if (t < B0) return 0;
            if (t < B1) return -0.34 * ease.inOutSine(seg(t, B0, B1));
            if (t < B2) return lerp(-0.34, 0.66, ease.inQuad(seg(t, B1, B2)));
            return 0.66 * (1 - ease.outBack(seg(t, B2, B3), 1.3));
        }

        private sealed class Ray
        {
            public double o, w, b, f, ph;
        }

        private sealed class Mote
        {
            public double q, y, v, amp, ph, f;
        }

        private sealed class Quill
        {
            public double s, ang, len, wid, fold, open;
            public int kind;
            public double[] off;
            public bool[] gone;
        }

        private sealed class WingFeather
        {
            public int i;
            public Quill q;
            public double x, y, ang, len, wid, a, hot;
        }

        private int[] C, C3, AS, WING;
        private Actor A;
        private Shape S;
        private Rng R;
        private Particles ps;
        private Lights lights;
        private Feathers loose;
        private Dictionary<int, List<int>> rows;
        private Ray[] rays;
        private List<Ray> cores;
        private Mote[] motes;
        private Quill[] quills;
        private float[] profile;
        private double t;
        private bool poured, flashed, formed, beaten;

        public override void create(Opts o)
        {
            C = fit(o.colors("palette"), 8);
            C3 = new[] { C[3], C[4], C[5], C[6], C[7] };
            AS = fit(o.colors("ash"), 6);
            A = o.get("actor") as Actor;
            S = shapeOf(A);
            R = new Rng(o.num("seed"));
            WING = new[] { C[2], C[3], C[4], C[5], C[6], WHITE };
            ps = new Particles(new ParticlesOpts { rng = R, ground = _ => 0, sparks = new[] { WHITE, C[6], C[5], C[3] }, haze = C[4] });
            lights = new Lights();
            loose = new Feathers(R, 0);
            rows = new Dictionary<int, List<int>>();
            foreach (var pt in S.edge)
            {
                if (!rows.TryGetValue(pt.y, out var xs)) rows[pt.y] = xs = new List<int>();
                xs.Add(pt.x);
            }
            // the shaft of light: a few rays of their own width and shimmer
            rays = new Ray[6];
            for (var i = 0; i < 6; i++)
                rays[i] = new Ray { o = -0.75 + i * 0.3 + R.range(-0.08, 0.08), w = R.range(0.1, 0.2), b = R.range(0.55, 1), f = R.range(1.5, 3.5), ph = R.range(0, TAU) };
            cores = sort(new List<Ray>(rays), (a, b) => b.b - a.b).GetRange(0, 2);
            motes = new Mote[34];
            for (var i = 0; i < 34; i++)
                motes[i] = new Mote { q = R.range(-1, 1), y = R.range(0, 1), v = R.range(4, 11), amp = R.range(0.6, 2.4), ph = R.range(0, TAU), f = R.range(0.6, 1.4) };
            // each feather opens on its own beat, outer ones last, and comes off at its own time, tips first
            var reach = new double[QUILLS.Length];
            var far = double.NegativeInfinity;
            for (var i = 0; i < QUILLS.Length; i++)
            {
                double s = QUILLS[i][0], ang = QUILLS[i][1], len = QUILLS[i][2];
                var b = along(ARM_OPEN, s);
                reach[i] = hypot(b[0] + cos(ang) * len, b[1] + sin(ang) * len);
                if (reach[i] > far) far = reach[i];
            }
            quills = new Quill[QUILLS.Length];
            for (var i = 0; i < QUILLS.Length; i++)
            {
                double s = QUILLS[i][0], ang = QUILLS[i][1], len = QUILLS[i][2], wid = QUILLS[i][3];
                var kind = (int)QUILLS[i][4];
                double off() => SC + (1 - reach[i] / far) * 0.2 + R.range(0, 0.04);
                quills[i] = new Quill
                {
                    s = s, ang = ang, len = len, wid = wid, kind = kind,
                    fold = 1.45 + (i % 6) * 0.04,
                    open = kind == 0 ? 0.06 + (s - 0.8) * 0.45 : kind == 1 ? s * 0.06 : 0.03 + s * 0.05,
                    off = new[] { off(), off() },
                    gone = new[] { false, false },
                };
            }
            profile = new float[121];
            t = 0;
            poured = false;
            flashed = false;
            formed = false;
            beaten = false;
        }

        private double climbY(double tt) => lerp(1, S.top - 2, ease.inOutSine(seg(tt, CL0, CL1)));
        private static double shaftK(double tt) => smooth(0, 0.12, tt) * (1 - smooth(3.0, 3.75, tt));
        private static double shaftW(double tt) => lerp(0.4, 1, ease.outCubic(seg(tt, 0, 0.6))) * lerp(1, 0.12, ease.inCubic(seg(tt, 2.9, 3.6)));
        private static double halfW(double y, double tt) => lerp(8, 25, (y - TOP) / -TOP) * shaftW(tt);

        // the pose of every feather of one wing at time tt: quill base (x, y), angle, length, width, alpha, hot
        private (List<WingFeather> outList, double[][] arm) wing(double tt, int side)
        {
            double oa = ease.outBack(seg(tt, W0, W0 + 0.4), 1.6), rot = beat(tt), om = (beat(tt) - beat(tt - 0.03)) / 0.03;
            var arm = new double[ARM_FOLD.Length][];
            for (var i = 0; i < ARM_FOLD.Length; i++)
                arm[i] = new[] { lerp(ARM_FOLD[i][0], ARM_OPEN[i][0], oa), lerp(ARM_FOLD[i][1], ARM_OPEN[i][1], oa) };
            double cr = cos(rot), sr = sin(rot);
            double[] place(double[] pt) => new[] { side * (SHOULDER[0] + pt[0] * cr - pt[1] * sr), SHOULDER[1] + pt[0] * sr + pt[1] * cr };
            var a0 = smooth(W0, W0 + 0.1, tt);
            var outList = new List<WingFeather>();
            for (var i = 0; i < quills.Length; i++)
            {
                var q = quills[i];
                var si = side > 0 ? 0 : 1;
                if (tt >= q.off[si] + 0.05) continue;
                var of = ease.outBack(seg(tt, W0 + q.open, W0 + q.open + 0.42), 2);
                var bpt = place(along(arm, q.s));
                var ang = lerp(q.fold, q.ang, of) + rot - clamp(om * 0.045 * FLEX[q.kind], -0.5, 0.5);
                outList.Add(new WingFeather
                {
                    i = i, q = q, x = bpt[0], y = bpt[1],
                    ang = side > 0 ? ang : Math.PI - ang,
                    len = q.len * lerp(0.3, 1, of), wid = q.wid, a = a0,
                    hot = tt < W0 + q.open + 0.07 || tt >= q.off[si] ? 1 : 0,
                });
            }
            var placedArm = new double[arm.Length][];
            for (var i = 0; i < arm.Length; i++) placedArm[i] = place(arm[i]);
            return (outList, placedArm);
        }

        private void drawWing(Painter p, int side)
        {
            var (outList, arm) = wing(t, side);
            if (outList.Count == 0) return;
            var order = sort(new List<WingFeather>(outList), (a, b) => b.q.ang - a.q.ang);
            // the lowest feathers first, so each one above lays its warm trailing edge over the next; coverts on top
            foreach (var f in order) if (f.q.kind != 2) feather(p, f.x, f.y, f.ang, f.len, f.wid, WING, f.a, side, f.hot);
            foreach (var f in order) if (f.q.kind == 2) feather(p, f.x, f.y, f.ang, f.len, f.wid, WING, f.a, side, f.hot);
            // the leading edge: a white bone of light with a gold underside
            var k = (double)outList.Count / quills.Length;
            if (k > 0.5)
            {
                var under = new double[arm.Length][];
                for (var i = 0; i < arm.Length; i++) under[i] = new[] { arm[i][0], arm[i][1] + 1 };
                p.polyline(under, C[5], outList[0].a);
                p.polyline(arm, WHITE, outList[0].a);
            }
            p.glow(side * 28, -36, 38, C[4], 0.26 * outList[0].a * k);
            var g = ((t - W0 - 0.45) * 1.3) % 1;
            if (k > 0.9 && t > W0 + 0.45 && g < 0.8)
            {
                var gp = along(arm, g / 0.8);
                sparkle(p, gp[0], gp[1], 2 + sin((g / 0.8) * Math.PI) * 2, WHITE, C[6], 0.4);
            }
            p.glowLine(arm[0][0], arm[0][1], arm[3][0], arm[3][1], 7, C[5], 0.25 * outList[0].a * k);
            // the tips of the primaries leave trails of light as they come down
            if (t > B1 + 0.03 && t < B2 + 0.14)
            {
                int[] tipIndices = { 6, 8, 10 };
                foreach (var i in tipIndices)
                {
                    var pts = new List<double[]>();
                    for (var j = 0; j < 10; j++)
                    {
                        var tt = Math.Max(B1 + 0.01, t - j * 0.012);
                        var w = wing(tt, side).outList.Find(f => f.i == i);
                        if (w != null) pts.Add(new[] { w.x + cos(w.ang) * (w.len - 1), w.y + sin(w.ang) * (w.len - 1) });
                    }
                    var fade = 1 - smooth(B2, B2 + 0.14, t);
                    for (var j = 1; j < pts.Count; j++) p.line(pts[j - 1][0], pts[j - 1][1], pts[j][0], pts[j][1], j < 3 ? WHITE : j < 6 ? C[6] : C[4], fade * (1.1 - j / 10.0));
                }
            }
        }

        private void shaft(Painter p)
        {
            var k = shaftK(t);
            if (k <= 0) return;
            for (var i = 0; i < profile.Length; i++)
            {
                var q = (i - 60) / 40.0;
                double I = 0;
                foreach (var r in rays)
                {
                    var d = (q - r.o) / r.w;
                    I += r.b * exp(-d * d) * (0.72 + 0.28 * sin(t * r.f + r.ph));
                }
                profile[i] = (float)((I * 0.6 + 0.35 * Math.Max(0, 1 - q * q)) * smooth(1.25, 0.7, Math.Abs(q)));
            }
            double front = lerp(TOP, 1, ease.inQuad(seg(t, 0, POUR))), w0 = halfW(0, t) * 1.3;
            p.each(-w0 - 1, TOP, w0 + 1, Math.Min(front, 0.5), (x, y, sx, sy) =>
            {
                double w = halfW(y, t), q = x / w;
                if (q < -1.5 || q > 1.5) return;
                var I = profile[roundi(q * 40) + 60] * k * (0.75 + 0.25 * smooth(TOP, 0, y)) * smooth(front, front - 10, y);
                if (I <= 0.01) return;
                p.blendPx(sx, sy, C[6], I * 0.24);
                p.add(sx, sy, C[4], I * 0.3);
            });
            // the brightest rays show as fine lines, light running down them
            foreach (var r in cores)
            {
                var sh = 0.75 + 0.25 * sin(t * r.f + r.ph);
                for (var y = TOP; y < Math.Min(front, 0); y++)
                {
                    var pulse = 0.5 + 0.5 * sin(y * 0.13 - t * 11 + r.ph);
                    p.dot(r.o * halfW(y, t), y, pulse > 0.8 ? WHITE : C[6], k * sh * (0.15 + 0.55 * pulse) * smooth(front, front - 10, y));
                }
            }
            // the head of the pour
            if (t < POUR + 0.05 && front > TOP + 14)
            {
                var fy = Math.Min(front, 0);
                p.glow(0, fy, 14, C[5], 0.7 * k);
                for (var dy = -6; dy <= 0; dy++) p.dot(0, fy + dy, dy > -3 ? WHITE : C[6], 1 + dy / 7.0);
            }
            // dust motes lit where they cross a ray
            foreach (var m in motes)
            {
                var y = TOP + wrap(m.y * -TOP + t * m.v, -TOP);
                if (y > front) continue;
                double w = halfW(y, t), x = m.q * w + sin(t * m.f + m.ph) * m.amp;
                var pi = roundi((x / w) * 40) + 60;
                var I = (pi >= 0 && pi < profile.Length ? profile[pi] : double.NaN) * k;
                if (I < 0.25) continue;
                p.dot(x, y, I > 0.75 ? WHITE : I > 0.5 ? C[6] : C[5], Math.Min(1, I * 1.4));
                p.light(x, y, C[5], I * 0.5);
            }
        }

        private void pool(Painter p, bool back)
        {
            double k = shaftK(t) * smooth(POUR - 0.05, POUR + 0.1, t), w = halfW(0, t) * 1.25;
            if (k <= 0) return;
            if (back)
            {
                p.glow(0, -2, w * 1.6, C[4], 0.3 * k);
                return;
            }
            // the floor catches the light: a bright line, and a pool fading into the stone in front
            for (var y = 0; y <= 3; y++)
                for (var x = (int)Math.Floor(-w); x <= w; x++)
                {
                    var u = hypot(x / w, y / 4.0);
                    if (u >= 1) continue;
                    var a = k * (y == 0 ? Math.Sqrt(1 - u) * 1.2 : (1 - u) * 0.9);
                    p.dot(x, y, u < 0.3 ? (y != 0 ? C[5] : WHITE) : u < 0.6 ? C[5] : u < 0.85 ? C[4] : C[3], a);
                }
        }

        private void halo(Painter p)
        {
            double form = ease.outCubic(seg(t, H0, H1)), k = 1 - smooth(3.35, 3.9, t);
            if (form <= 0 || k <= 0) return;
            var white = t >= H1 && t < H1 + 0.06;
            double gl = (t - H1) * 4.2 + Math.PI / 2;
            var n = 96;
            for (var j = 0; j < n; j++)
            {
                double g = ((double)j / n) * TAU, fromFront = Math.Abs((((g - Math.PI / 2 + Math.PI) % TAU + TAU) % TAU) - Math.PI);
                if (fromFront > form * Math.PI + 0.02) continue;
                double x = HX + cos(g) * HRX * (0.9 + 0.1 * form), y = HY + sin(g) * HRY;
                var near = sin(g) >= 0;
                double dg = Math.Abs((((g - gl + Math.PI) % TAU + TAU) % TAU) - Math.PI);
                var hot = white || dg < 0.22 || fromFront > form * Math.PI - 0.3;
                if (near)
                {
                    p.dot(x, y, hot ? WHITE : C[6], k);
                    p.dot(x, y + 1, hot ? C[6] : C[4], k);
                }
                else p.dot(x, y, hot ? C[6] : C[5], k * 0.9);
            }
            p.glow(HX, HY, 20, C[4], 0.4 * k * form);
            p.glow(HX, HY + 1, 9, WHITE, 0.2 * k * form);
            double gx = HX + cos(gl) * HRX, gy = HY + sin(gl) * HRY;
            if (t > H1 && sin(gl) > 0.2) sparkle(p, gx, gy + 0.5, 2 + 2 * sin(gl), C[6], C[4], 0.35 * k);
            if (t >= H1 && t < H1 + 0.3) sparkle(p, HX, HY + HRY + 0.5, 7 * (1 - (t - H1) / 0.3), WHITE, C[5], 0.6);
        }

        private void body(Painter p)
        {
            if (t >= CL1 + 0.6) return;
            var Ly = climbY(t);
            if (t < CL1)
            {
                recolor(p, A, (c, x, y) =>
                {
                    var d = y - Ly;
                    if (d < -0.5) return toneOf(AS, c);
                    if (d < 0.5) return WHITE;
                    if (d < 1.5) return C[6];
                    var k = exp(-(d - 1.5) / 4) * 0.7;
                    return k > 0.08 ? mix(c, C[5], k) : 0;
                });
                // the outline catches the light where the glow has been
                foreach (var pt in S.out_)
                {
                    var d = pt.y - Ly;
                    if (d < -0.5 || d > 12) continue;
                    p.dot(pt.x, pt.y, d < 1 ? WHITE : d < 5 ? C[5] : C[4], d < 1 ? 1 : 1.1 - d / 12);
                }
                if (t > CL0)
                {
                    p.glow(0, Ly, 26, C[4], 0.5);
                    p.glow(0, Ly, 8, WHITE, 0.3);
                    p.glow(0, -18, 36, C[5], 0.16 * seg(t, CL0, CL1));
                }
                return;
            }
            // the hero frame: the body flashes white, then cools through gold back to itself
            var u = t - CL1;
            recolor(p, A, (c, x, y) => u < 0.06 ? WHITE : u < 0.45 ? mix(c, C[5], 0.55 * pow(1 - u / 0.45, 2)) : 0);
            if (u < 0.25) foreach (var pt in S.out_) p.dot(pt.x, pt.y, u < 0.08 ? WHITE : C[5], 1 - u / 0.25);
        }

        public override void update(double dt, Opts o)
        {
            t += dt;
            // light streaks pour down the shaft, faster as they fall
            if (t > 0.05 && t < 2.9 && R.chance(0.16))
            {
                double q = R.range(-0.9, 0.9), y = TOP + R.range(8, 24), v0 = R.range(50, 90), life = log(1 + (3 * (-y - 2)) / v0) / 3;
                ps.spawn(P.STREAK, q * halfW(y, t), y, q * 2, v0, life, R.chance(0.5) ? C[6] : C[5]);
            }
            if (t > 0.3 && t < 2.8 && R.chance(0.05)) ps.spawn(P.STAR, R.range(-1, 1) * halfW(-30, t), -R.range(4, 90), R.range(-3, 3), R.range(-4, 6), R.range(0.4, 0.8), R.chance(0.5) ? C[6] : WHITE, R.range(0.6, 1.8));
            if (!poured && t >= POUR)
            {
                poured = true;
                lights.add(0, -12, 42, C[5], 0.9, 0.4);
                lights.add(0, -6, 16, WHITE, 0.6, 0.1);
                for (var i = 0; i < 14; i++) ps.spawn(P.STAR, R.range(-18, 18), -R.range(0, 6), R.range(-20, 20), -R.range(10, 50), R.range(0.5, 1.1), R.chance(0.5) ? WHITE : C[6], R.range(0.6, 2.2));
                for (var i = 0; i < 10; i++)
                {
                    double a = -Math.PI / 2 + R.range(-1.2, 1.2), sp = R.range(60, 150);
                    ps.spawn(P.SPARK, R.range(-3, 3), -1, cos(a) * sp, sin(a) * sp, R.range(0.25, 0.5));
                }
            }
            // life climbs the body: bits of light peel off the rim at the front
            if (t > CL0 && t < CL1)
            {
                var Ly = roundi(climbY(t));
                for (var yi = 0; yi < 2; yi++)
                {
                    var y = Ly + yi;
                    if (!rows.TryGetValue(y, out var xs) || !R.chance(0.35)) continue;
                    var x = R.pick(xs);
                    var s = sign(x + 0.5);
                    ps.spawn(R.chance(0.6) ? P.MOTE : P.STAR, x + s, y, s * R.range(8, 30), -R.range(15, 45), R.range(0.35, 0.7), R.chance(0.5) ? C[6] : C[5], R.range(0.5, 1.1));
                }
            }
            if (!flashed && t >= CL1)
            {
                flashed = true;
                lights.add(0, -24, 64, C[5], 0.7, 0.5);
                lights.add(0, -30, 28, WHITE, 0.7, 0.1);
                for (var i = 0; i < 18; i++)
                {
                    double a = R.range(0, TAU), sp = R.range(30, 110);
                    ps.spawn(P.STAR, cos(a) * 6, -24 + sin(a) * 12, cos(a) * sp, sin(a) * sp * 0.7 - 20, R.range(0.4, 0.9), R.chance(0.5) ? WHITE : C[6], R.range(0.6, 2));
                }
            }
            // motes spiral in to make the halo
            if (t > H0 - 0.2 && t < H0 + 0.1 && R.chance(0.6))
            {
                double g = R.range(0, TAU), D = R.range(14, 24), x = HX + cos(g) * D, y = HY + sin(g) * D * 0.5, tx = HX + cos(g + 0.6) * HRX, ty = HY + sin(g + 0.6) * HRY;
                double T = R.range(0.16, 0.24), l = orOne(hypot(tx - x, ty - y)), v = (l * 3) / (exp(3 * T) - 1);
                ps.spawn(P.STREAK, x, y, ((tx - x) / l) * v, ((ty - y) / l) * v, T, R.chance(0.5) ? C[6] : C[5]);
            }
            if (!formed && t >= H1)
            {
                formed = true;
                lights.add(HX, HY, 30, C[6], 0.8, 0.3);
            }
            // the wings burst open with a scatter of light
            if (t > W0 && t < W0 + 0.35 && R.chance(0.5))
                for (var si = -1; si <= 1; si += 2)
                {
                    var f = R.pick(wing(t, si).outList);
                    if (f != null) ps.spawn(P.STAR, f.x + cos(f.ang) * f.len, f.y + sin(f.ang) * f.len, si * R.range(5, 25), -R.range(5, 25), R.range(0.3, 0.6), R.chance(0.5) ? WHITE : C[6], R.range(0.6, 1.6));
                }
            // while the wings hold, light twinkles on the tips and motes lift off them
            if (t > W0 + 0.45 && t < SC)
                for (var si = -1; si <= 1; si += 2)
                {
                    if (R.chance(0.045))
                    {
                        var f = R.pick(wing(t, si).outList.FindAll(w => w.q.kind == 0));
                        if (f != null) ps.spawn(P.STAR, f.x + cos(f.ang) * (f.len - 2), f.y + sin(f.ang) * (f.len - 2), 0, -R.range(2, 8), R.range(0.3, 0.6), R.chance(0.5) ? WHITE : C[6], R.range(1, 2.4));
                    }
                    if (R.chance(0.03))
                    {
                        var f = R.pick(wing(t, si).outList);
                        if (f != null) ps.spawn(P.EMBER, f.x + cos(f.ang) * f.len * 0.7, f.y + sin(f.ang) * f.len * 0.7, R.range(-8, 8), -R.range(8, 25), R.range(0.6, 1.1), C[5]);
                    }
                }
            // the downstroke: a gust along the floor, light flung off the tips, a few feathers shaken loose
            if (!beaten && t >= B2 - 0.03)
            {
                beaten = true;
                for (var si = -1; si <= 1; si += 2)
                {
                    lights.add(si * 30, -34, 46, C[5], 0.6, 0.4);
                    // the gust skims out along the floor as streaks of lit dust
                    for (var i = 0; i < 7; i++) ps.spawn(P.MOTE, si * R.range(8, 22), -R.range(1, 4), si * R.range(90, 160), -R.range(0, 8), R.range(0.25, 0.45), R.chance(0.5) ? C[6] : C[5], R.range(0.6, 1));
                    var cur = wing(t, si).outList;
                    foreach (var f in cur)
                        if (f.q.kind == 0)
                        {
                            double tx = f.x + cos(f.ang) * f.len, ty = f.y + sin(f.ang) * f.len;
                            ps.spawn(P.SPARK, tx, ty, si * R.range(30, 90), R.range(60, 160), R.range(0.3, 0.6));
                        }
                    var sec = cur.FindAll(w => w.q.kind == 1);
                    for (var i = 0; i < 3; i++)
                    {
                        var f = R.pick(sec);
                        if (f != null) loose.add(new Feather { x = f.x + cos(f.ang) * f.len * 0.6, y = f.y + sin(f.ang) * f.len * 0.6, vx = si * R.range(20, 70), vy = R.range(10, 50), a = f.ang, len = R.range(9, 12), wid = R.range(2.2, 2.8), life = R.range(1.2, 1.6), side = si });
                    }
                }
            }
            // the wings come apart, tips first: each feather flashes and breaks into small ones and motes
            for (var si = -1; si <= 1; si += 2)
            {
                var idx = si > 0 ? 0 : 1;
                foreach (var q in quills)
                {
                    if (q.gone[idx] || t < q.off[idx]) continue;
                    q.gone[idx] = true;
                    var f = wing(q.off[idx] - 0.001, si).outList.Find(w => w.q == q);
                    if (f == null) continue;
                    double ca = cos(f.ang), sa = sin(f.ang);
                    var n = q.kind == 2 ? 0 : 1;
                    for (var j = 0; j < n; j++)
                    {
                        double u = 0.55, x = f.x + ca * f.len * u, y = f.y + sa * f.len * u, ox = x - si * 4, oy = y + 20, l = orOne(hypot(ox, oy)), sp = R.range(60, 150);
                        loose.add(new Feather { x = x, y = y, vx = (ox / l) * sp + R.range(-15, 15), vy = (oy / l) * sp * 0.5 - R.range(20, 50), a = f.ang + R.range(-0.4, 0.4), len = R.range(9, 12), wid = R.range(2.2, 2.8), life = R.range(1, 1.45), side = si, back = R.chance(0.35) });
                    }
                    for (var j = 0; j < 2; j++) ps.spawn(P.EMBER, f.x + ca * f.len * R.range(0.3, 1), f.y + sa * f.len * R.range(0.3, 1), R.range(-15, 15), -R.range(10, 40), R.range(0.6, 1.1), C[5]);
                    if (R.chance(0.6)) ps.spawn(P.STAR, f.x + ca * f.len, f.y + sa * f.len, 0, -R.range(5, 15), R.range(0.3, 0.6), WHITE, R.range(1, 2));
                }
            }
            // the halo melts into rising motes
            if (t > 3.35 && t < 3.75 && R.chance(0.4))
            {
                var g = R.range(0, TAU);
                ps.spawn(P.EMBER, HX + cos(g) * HRX, HY + sin(g) * HRY, R.range(-6, 6), -R.range(10, 25), R.range(0.5, 0.9), C[5]);
            }
            ps.update(dt);
            lights.update(dt);
            loose.update(dt);
        }

        public override void drawBack(Painter p, double _, Opts o)
        {
            shaft(p);
            pool(p, true);
            if (t > POUR && t < POUR + 0.4) band(p, 0, 0, 4 + 32 * ease.outCubic(seg(t, POUR, POUR + 0.4)), 0.18, 2.5 * (1 - seg(t, POUR, POUR + 0.4)) + 0.5, 1.1 - seg(t, POUR, POUR + 0.4), C3, FAR, t < POUR + 0.06);
            drawWing(p, -1);
            drawWing(p, 1);
            loose.draw(p, WING, "back");
            ps.draw(p, "back");
        }

        public override void draw(Painter p, double _, Opts o)
        {
            pool(p, false);
            if (t > POUR && t < POUR + 0.4) band(p, 0, 0, 4 + 32 * ease.outCubic(seg(t, POUR, POUR + 0.4)), 0.18, 2.5 * (1 - seg(t, POUR, POUR + 0.4)) + 0.5, 1.1 - seg(t, POUR, POUR + 0.4), C3, NEAR, t < POUR + 0.06);
            body(p);
            // the downstroke sends a ripple of light out along the floor
            if (t > B2 - 0.03 && t < B2 + 0.45)
            {
                double u = seg(t, B2 - 0.03, B2 + 0.45), fx = 10 + 70 * ease.outCubic(u);
                for (var s = -1; s <= 1; s += 2)
                    for (var d = 0; d < 12; d++)
                        p.dot(s * (fx - d), 0, d < 2 ? WHITE : d < 5 ? C[6] : C[4], (1 - u) * (1 - d / 12.0) * 1.3);
            }
            // the wings light the character from behind
            var wk = smooth(W0, W0 + 0.2, t) * (1 - smooth(SC, SC + 0.3, t));
            if (wk > 0)
            {
                foreach (var pt in S.out_) if (pt.y < -8) p.light(pt.x, pt.y, C[5], 0.55 * wk);
                p.glow(0, -34, 76, C[4], 0.14 * wk);
            }
            halo(p);
            if (t >= CL1 && t < CL1 + 0.22) flare(p, 0, S.top - 1, 22 * (1 - (t - CL1) / 0.22), 1 - (t - CL1) / 0.22, C3);
            loose.draw(p, WING, "front");
            ps.draw(p, "front");
            lights.draw(p);
        }
    }
}
