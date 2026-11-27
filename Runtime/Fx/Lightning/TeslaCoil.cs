// The arcs (forking bolts re-struck every frame, inked with halo, body, core and light), their flicker and the
// zaps that strike the floor in a spray of sparks follow Sprite Fusion's open-source lightning and energy orb
// (https://www.spritefusion.com/pixel-art-vfx/lightning), MIT License, Copyright (c) 2026 Hugo Duprez.
// port-of: src/fx/lightning/tesla-coil.js@0096de912155bb4faa52eb338a9abfa42b75fedd
using System;
using System.Collections.Generic;
using static PixelFx.Px;
using static PixelFx.Effects.LightningLib;

namespace PixelFx.Effects
{
    public sealed class TeslaCoil : Effect
    {
        public const string ID = "lightning/tesla-coil";

        private static readonly Meta META = new Meta
        {
            name = "Tesla coil",
            desc = "A copper coil under a steel torus throws branching arcs that lash out in volleys and now and then strike the floor in a spray of sparks, lighting the metal and the ground.",
            tags = new[] { "lightning", "electric", "tesla", "machine", "prop", "loop" },
            size = new double[] { 224, 136 },
            origin = new double[] { 112, 120 },
            duration = 2.4,
            loop = true,
            fps = 30,
            bg = "ground",
            options = new Opts
            {
                ["palette"] = VOLT,
                ["sparks"] = PLASMA,
                ["copper"] = new[] { "#2a120c", "#5a2814", "#8e4a1e", "#c4772f", "#eaa65a", "#ffd9a0" },
                ["steel"] = new[] { "#0f121c", "#1f2433", "#353d52", "#556078", "#7f8ba3", "#b8c3d6", "#f2f6ff" },
                ["seed"] = 4.0,
            },
        };

        public override Meta meta => META;

        // JS: const P = N / FPS (the period)
        private const int N = 72;
        private const double FPS = 30, PER = N / FPS, TY = -57, RR = 12, TR = 3.6, SY = 0.45, CTOP = -50, CBOT = -12;
        private static readonly int[] IRON = { hex("#120f18"), hex("#1e1a27"), hex("#2c2637"), hex("#3f374d"), hex("#5a5068") };
        private static readonly int ASH = hex("#5b5566");
        // an arc's brightness over the frames it lives: struck, flickered, re-struck, gone
        private static readonly double[] FL = { 1, 0.7, 0.95, 0.55, 0.85, 0.45, 0.7, 0.35 };
        private static readonly double[] ZK = { 1, 0.75, 1, 0.6, 0.85, 0.4 };
        private static readonly (int v, int n)[] VOLLEYS = { (2, 3), (20, 3), (30, 1), (38, 3), (56, 3), (66, 1) };
        private static readonly (int f0, int side)[] ZAPS = { (14, 1), (47, -1) };
        private static readonly double[] RIBS = { -10, 10 };

        private sealed class Arc
        {
            public int f0, len, side;
            public double phi, th0, th1, L;
            public bool front;
        }

        private sealed class Strike
        {
            public int f0, side;
            public double x, phi;
        }

        // the loop's events, frame by frame: volleys of arcs off the torus, and two zaps to the floor
        private static (List<Arc> arcs, List<Strike> strikes) plan(double seed)
        {
            var r = rng(seed, 1);
            var arcs = new List<Arc>();
            var strikes = new List<Strike>();
            foreach (var (v, n) in VOLLEYS)
                for (var j = 0; j < n + r.Int(0, 1); j++)
                {
                    var side = r.chance(0.5) ? 1 : -1;
                    var front = r.chance(0.55);
                    var a = r.range(0.15, 1.1);
                    double phi = side > 0 ? (front ? a : -a) : front ? Math.PI - a : Math.PI + a, th0 = r.range(-1.15, 0.35);
                    arcs.Add(new Arc { f0 = (v + j * r.Int(2, 4)) % N, len = r.Int(3, 7), side = side, phi = phi, front = front, th0 = th0, th1 = th0 + r.range(-0.6, 0.6), L = r.range(24, 52) });
                }
            foreach (var (f0, side) in ZAPS) strikes.Add(new Strike { f0 = f0, side = side, x = side * r.range(38, 56), phi = side > 0 ? 0.4 : Math.PI - 0.4 });
            return (arcs, strikes);
        }

        private static int ageOf(int f, int f0) => (((f - f0) % N) + N) % N;
        private static (double x, double y) root(double phi, double up = 0) => (cos(phi) * (RR + TR * 0.6), TY + sin(phi) * RR * SY - up);

        // the coil: an iron plinth, two thick primary turns, the secondary wound in copper wire, catching arc light
        private static void drawCoil(Painter p, int[] Cu, double[] lit, int[] C)
        {
            var n = Cu.Length;
            p.shade(-14, -8, 14, 0, (x, y, o) =>
            {
                if (x < -13 || x > 13 || y < -7) return 0;
                var edge = x < -12 ? 2 : x > 12 ? 0 : 1;
                o.c = y < -6 ? IRON[4] : y < -5 ? IRON[3] : y > -1 ? IRON[0] : IRON[edge + 1 > 2 ? 2 : edge + (y < -3 ? 1 : 0)];
                return 0;
            });
            foreach (var rx in RIBS)
            {
                p.px(rx, -4, IRON[4]);
                p.px(rx, -3, IRON[0]);
            }
            void turn(double y, bool front)
            {
                for (double a = 0; a < TAU; a += 0.04)
                {
                    if ((sin(a) >= 0) != front) continue;
                    double x = cos(a) * 10, yy = y + sin(a) * 2.2, l = 0.5 - 0.4 * cos(a) + (front ? 0.25 : -0.2);
                    p.px(x, yy, Cu[(int)clamp(round(l * (n - 1)), 0, n - 1)]);
                    p.px(x, yy + 1, Cu[(int)clamp(round(l * (n - 1)) - 2, 0, n - 1)]);
                }
            }
            turn(-10.5, false);
            turn(-13.5, false);
            // the secondary: wire on every other row, lit from the left, a bright band down the front, arc light on the rims
            p.shade(-6, CTOP, 6, CBOT, (x, y, o) =>
            {
                if (x < -5 || x > 5) return 0;
                double u = (x + 5.5) / 11, nx = u * 2 - 1;
                var wire = ((int)Math.Floor(y) & 1) == 0;
                var l = 0.62 - 0.55 * nx - 0.35 * nx * nx + (Math.Abs(nx + 0.35) < 0.12 ? 0.3 : 0);
                if (!wire) l -= 0.32;
                o.c = Cu[(int)clamp(round(l * (n - 1)), 0, n - 1)];
                if (wire && ((nx < -0.75 && lit[0] > 0.25) || (nx > 0.75 && lit[1] > 0.25))) o.c = nx < 0 ? (lit[0] > 0.6 ? C[6] : C[4]) : lit[1] > 0.6 ? C[6] : C[4];
                return 0;
            });
            p.line(-5, CTOP - 1, 5, CTOP - 1, IRON[3]);
            p.line(-4, CTOP - 2, 4, CTOP - 2, IRON[2]);
            turn(-10.5, true);
            turn(-13.5, true);
        }

        // the torus, solved once: for every pixel, the normal of the nearest point of a ring tube seen from a little above
        private sealed class TorusMap
        {
            public int X0, Y0, W, H;
            public double[] z, n;
            public double ca, sa;
        }

        private static readonly Lazy<TorusMap> TORUS = new Lazy<TorusMap>(buildTorusMap);

        private static TorusMap torusMap() => TORUS.Value;

        private static TorusMap buildTorusMap()
        {
            double sa = SY, ca = Math.Sqrt(1 - SY * SY);
            int X0 = -(int)Math.Ceiling(RR + TR) - 1, Y0 = (int)Math.Floor(TY - RR * SY - TR) - 2;
            int W = 2 * -X0 + 2, H = (int)Math.Ceiling(TY + RR * SY + TR) + 3 - Y0;
            var z = new double[W * H];
            for (var i = 0; i < z.Length; i++) z[i] = -1e9f;
            var n = new double[W * H * 3];
            for (var i = 0; i < 480; i++)
            {
                double phi = (i / 480.0) * TAU, cp = cos(phi), sp = sin(phi);
                for (var j = 0; j < 96; j++)
                {
                    double psi = (j / 96.0) * TAU, cs = cos(psi), ss = sin(psi), rr = RR + TR * cs, X = rr * cp, Y = TR * ss, Z = rr * sp;
                    double px = Math.Floor(X) - X0, py = Math.Floor(TY - Y * ca + Z * sa) - Y0, d = Z * ca + Y * sa;
                    if (px < 0 || py < 0 || px >= W || py >= H) continue;
                    var k = (int)py * W + (int)px;
                    if (d > z[k])
                    {
                        z[k] = d;
                        n[k * 3] = (cs * cp);
                        n[k * 3 + 1] = ss;
                        n[k * 3 + 2] = (cs * sp);
                    }
                }
            }
            return new TorusMap { X0 = X0, Y0 = Y0, W = W, H = H, z = z, n = n, ca = ca, sa = sa };
        }

        private static double[] norm(double x, double y, double z)
        {
            var l = hypot(x, y, z);
            return new[] { x / l, y / l, z / l };
        }

        private static readonly double[] KEY = norm(-0.55, 0.75, 0.45);

        // steel shaded by a key light from the upper left, a hard specular, dark inner faces, the arcs' light on the sides
        private static void drawTorus(Painter p, int[] St, int[] C, double[] lit)
        {
            var T = torusMap();
            var m = St.Length;
            var HALF = norm(KEY[0], KEY[1] + T.sa, KEY[2] + T.ca);
            bool on(int x, int y) => x >= 0 && y >= 0 && x < T.W && y < T.H && T.z[y * T.W + x] > -1e8;
            for (var y = 0; y < T.H; y++)
                for (var x = 0; x < T.W; x++)
                {
                    var k = y * T.W + x;
                    if (T.z[k] < -1e8) continue;
                    double nx = T.n[k * 3], ny = T.n[k * 3 + 1], nz = T.n[k * 3 + 2];
                    double dif = Math.Max(0, nx * KEY[0] + ny * KEY[1] + nz * KEY[2]), spec = pow(Math.Max(0, nx * HALF[0] + ny * HALF[1] + nz * HALF[2]), 28);
                    var inner = nx * (x + T.X0 + 0.5) + nz * 0 < 0 && Math.Abs(x + T.X0 + 0.5) < RR ? 0.75 : 1;
                    var c = spec > 0.55 ? St[m - 1] : St[(int)clamp(Math.Floor((0.12 + 0.8 * dif * inner + spec) * (m - 1.01)), 0, m - 2)];
                    for (var si = 0; si < 2; si++)
                    {
                        double s = si == 0 ? -1 : 1, l = lit[si];
                        var r = Math.Max(0, s * nx * 0.85 + ny * 0.25 + nz * 0.45) * Math.Min(1, l);
                        if (r > 0.88) c = C[6];
                        else if (r > 0.62) c = mix(c, C[5], 0.6);
                        else if (r > 0.38) c = mix(c, C[4], 0.3);
                    }
                    if (!on(x, y + 1) && ny < 0.3) c = St[0];
                    p.px(x + T.X0, y + T.Y0, c);
                }
        }

        public override void draw(Painter p, double t, Opts o)
        {
            var C = fit(o.colors("palette"), 8);
            var Cu = fit(o.colors("copper"), 6);
            var St = fit(o.colors("steel"), 7);
            var S = o.colors("sparks");
            var seed = o.num("seed");
            var f = (int)(Math.Floor(t * FPS + 1e-6) % N);
            var (arcs, strikes) = plan(seed);
            var lit = new double[] { 0, 0 };
            var live = arcs.FindAll(a => ageOf(f, a.f0) < a.len);
            foreach (var a in live) lit[a.side > 0 ? 1 : 0] += FL[ageOf(f, a.f0)] * 0.6;
            foreach (var s in strikes)
                if (ageOf(f, s.f0) < 6) lit[s.side > 0 ? 1 : 0] += 1;
            var activity = Math.Min(1, (lit[0] + lit[1]) * 0.5);

            // the floor: a cold pool of light under the coil, scorches and smoke where zaps landed
            p.glow(0, -10, 58, C[3], 0.14 + 0.25 * activity);
            p.ellipse(0, 0.5, 15, 1.6, IRON[0]);
            foreach (var s in strikes)
            {
                var age = (((t - s.f0 / FPS) % PER) + PER) % PER;
                scorch(p, s.x, 0, 7, pow(clamp(1 - age / 1.1), 1.3), 1 - clamp((age - 1.4) / 0.6));
                for (var j = 0; j < 2; j++)
                {
                    var u = (age - 0.12 - j * 0.18) / 1.2;
                    if (u > 0 && u < 1) puff(p, s.x + (j != 0 ? 3 : -2) + u * 5 * s.side, -3 - u * 16 - j * 2, 2.6 + j, u, mix(ASH, C[2], 0.3));
                }
            }

            void drawArc(Arc a)
            {
                var age = ageOf(f, a.f0);
                double u = age / (double)Math.Max(1, a.len - 1), th = a.th0 + (a.th1 - a.th0) * ease.outQuad(u), ang = a.side > 0 ? th : Math.PI - th;
                var (x0, y0) = root(a.phi);
                var L = a.L * (age == 0 ? 0.75 : 1);
                var r = rng(seed, 21, a.f0, f);
                stroke(p, zigzag(r, x0, y0, x0 + cos(ang) * L, y0 + sin(ang) * L, 0.32, 0.75), FL[age], C, 0.6, new StrokeOpts { light = 0.4 });
                p.glow(x0, y0, 10, C[5], 0.5 * FL[age]);
            }
            // arcs off the back of the torus go behind the coil
            foreach (var a in live)
                if (!a.front) drawArc(a);
            drawCoil(p, Cu, lit, C);
            drawTorus(p, St, C, lit);
            // corona: a faint violet fuzz crawling over the torus
            var rc = rng(seed, 9, f);
            for (var i = 0; i < 6; i++)
            {
                double phi = rc.range(0, TAU), d = rc.range(1, 3), x = cos(phi) * (RR + TR + d), y = TY + sin(phi) * (RR * SY + TR + d * 0.7);
                p.px(x, y, rc.chance(0.3) ? C[5] : C[3]);
                if (rc.chance(0.4)) p.px(x + cos(phi), y + sin(phi) * 0.6, C[2]);
                p.glow(x, y, 4, C[3], 0.3);
            }
            // brush discharge: short streamers hiss off the rim every frame
            for (var i = 0; i < 2; i++)
            {
                double phi = rc.range(0, TAU), x0 = cos(phi) * (RR + TR * 0.8), y0 = TY + sin(phi) * (RR * SY + TR * 0.6), a = Math.Atan2(sin(phi) * 0.6 - 0.5, cos(phi)) + rc.range(-0.5, 0.5), l = rc.range(4, 10);
                crackle(p, zigzag(rc, x0, y0, x0 + cos(a) * l, y0 + sin(a) * l, 0.4, 0.4), rc.range(0.35, 0.65), C, 0.3);
            }
            p.glow(0, TY, 34, C[3], 0.18 + 0.3 * activity);
            foreach (var a in live)
                if (a.front) drawArc(a);

            // zaps to the floor: a full bolt, a flash where it lands, sparks thrown and bouncing
            foreach (var s in strikes)
            {
                var age = ageOf(f, s.f0);
                if (age < 6)
                {
                    var k = ZK[age];
                    var (x0, y0) = root(s.phi, -2);
                    var r = rng(seed, 41, s.f0, f);
                    stroke(p, zigzag(r, x0, y0, s.x, 0, 0.22, 0.55), k, C, age == 0 ? 0.95 : 0.8, new StrokeOpts { hero = age == 0 });
                    p.circle(s.x, -1, 3 * k + 1.5, C[2]);
                    p.circle(s.x, -1, 3 * k + 0.5, C[5]);
                    p.circle(s.x, -1, 2 * k, WHITE);
                    p.glow(s.x, -10, 40, C[4], 0.55 * k);
                    p.glow(s.x, -3, 12, C[6], 0.5 * k);
                    if (age < 2) p.glow(0, -50, 120, C[3], 0.25 * k);
                }
                var st = (((t - s.f0 / FPS) % PER) + PER) % PER;
                for (var j = 0; j < 18; j++)
                {
                    var r = rng(seed, 51, s.f0, j);
                    var life = r.range(0.3, 0.65);
                    if (st >= life) continue;
                    double a = -Math.PI / 2 + r.range(-1.3, 1.3), sp = r.range(50, 190);
                    var (x, y, vx, vy) = flight(s.x, -1, cos(a) * sp, sin(a) * sp, st, floor: 0);
                    spark(p, x, y, vx, vy, 1 - st / life, S);
                }
            }
            // sparks spat off the arc tips as they strike
            foreach (var a in arcs)
            {
                var age = (((t - a.f0 / FPS) % PER) + PER) % PER;
                var ang = a.side > 0 ? a.th0 : Math.PI - a.th0;
                var (x0, y0) = root(a.phi);
                for (var j = 0; j < 3; j++)
                {
                    var r = rng(seed, 61, a.f0, j);
                    var life = r.range(0.15, 0.35);
                    if (age >= life) continue;
                    double tx = x0 + cos(ang) * a.L * 0.75, ty = y0 + sin(ang) * a.L * 0.75, b = ang + r.range(-0.9, 0.9), sp = r.range(50, 150);
                    var (x, y, vx, vy) = flight(tx, ty, cos(b) * sp, sin(b) * sp, age, floor: 0);
                    spark(p, x, y, vx, vy, 1 - age / life, S);
                }
            }
        }
    }
}
