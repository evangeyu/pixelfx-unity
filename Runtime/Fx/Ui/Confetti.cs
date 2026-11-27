// The flutter (a swing that slows at its ends, a tilt that follows it, a paper flip that shows the back) adapts
// Sprite Fusion's open-source falling leaves (https://www.spritefusion.com/pixel-art-vfx/falling-leaves),
// MIT License, Copyright (c) 2026 Hugo Duprez.
// port-of: src/fx/ui/confetti.js@735fd4e6ee4ab5ef68812cad339c59cfbc4332cb
using System;
using System.Collections.Generic;
using static PixelFx.Px;

namespace PixelFx.Effects
{
    public sealed class Confetti : Effect
    {
        public const string ID = "ui/confetti";
        private static readonly Meta META = new Meta
        {
            name = "Confetti",
            desc = "Two party poppers bang one after the other: paper bits and curly streamers burst out, stall, then tumble and flutter down, flipping, and settle on the floor.",
            tags = new[] { "ui", "celebration", "confetti", "party", "reward", "one-shot" },
            size = new double[] { 200, 140 },
            origin = new double[] { 100, 126 },
            duration = 3.4,
            loop = false,
            fps = 30,
            bg = "ground",
            options = new Opts
            {
                ["palette"] = new[] { "#ff4a5a", "#ff9a2a", "#ffe03c", "#5ad84a", "#3cc8ff", "#7a6cff", "#f53cd1" },
                ["seed"] = 11.0,
            },
        };
        public override Meta meta => META;

        private static readonly (double x, double y, double a, double t)[] POPPERS =
        {
            (-74, -1, -Math.PI / 2 + 0.62, 0.1),
            (74, -1, -Math.PI / 2 - 0.62, 0.26),
        };
        private static readonly int INK = hex("#141019"), STRIPE_SHADE = hex("#c8c0d8");
        private static readonly string[] SPARKS = { "#ffffff", "#fff3a6", "#ffc23d", "#ff8a2a" };

        private static void popper(Painter p, double x, double y, double a, double k, int[] C, double alpha)
        {
            double ca = cos(a), sa = sin(a), bx = x - ca * k, by = y - sa * k;
            int bodyDark = scale(C[2], 0.75);
            p.shade(bx - 12, by - 12, bx + 12, by + 12, (px, py, @out) =>
            {
                double dx = px - bx, dy = py - by, u = dx * ca + dy * sa, v = -dx * sa + dy * ca;
                if (u < 0 || u > 11) return 0;
                double hw = 0.8 + u * 0.32;
                if (Math.Abs(v) > hw + 0.6) return 0;
                @out.a = alpha;
                if (Math.Abs(v) > hw - 0.4 || u > 10.2 || u < 0.8) return INK;
                bool stripe = ((int)Math.Floor((u + v * 0.6) / 2.2) % 2) == 0;
                return stripe ? (v < 0 ? C[2] : bodyDark) : v < 0 ? WHITE : STRIPE_SHADE;
            });
        }

        private sealed class PaperBit
        {
            public double x, y, vx, vy, w, h, ang, spin, flip, fs, ph, amp, fw, x0, rest, fall;
            public int c, mode;
        }

        private sealed class Ribbon
        {
            public double[][] pts;
            public double vx, vy, ph, amp, fw, x0, curl, fall;
            public int c, mode;
        }

        private int[] C;
        private Rng R;
        private Particles ps;
        private Lights lights;
        private List<PaperBit> bits;
        private List<Ribbon> ribbons;
        private bool[] fired;
        private double t;
        private readonly double end = META.duration - 0.05;

        private static double kick(double t, double pt) => t < pt ? 0 : 3 * Math.Exp(-(t - pt) * 14);

        private void fire((double x, double y, double a, double t) pp)
        {
            double mx = pp.x + cos(pp.a) * 11, my = pp.y + sin(pp.a) * 11;
            lights.add(mx, my, 34, WHITE, 0.6, 0.12);
            lights.add(mx, my, 50, C[2], 0.4, 0.4);
            int smk = hex("#5d5660");
            for (int i = 0; i < 6; i++)
                ps.spawn(P.SMOKE, mx, my, cos(pp.a) * R.range(20, 60) + R.range(-10, 10), sin(pp.a) * R.range(20, 60), R.range(0.6, 1), smk, R.range(2.5, 4));
            for (int i = 0; i < 12; i++)
            {
                double an = pp.a + R.range(-0.5, 0.5), sp = R.range(120, 260);
                ps.spawn(P.SPARK, mx, my, cos(an) * sp, sin(an) * sp, R.range(0.1, 0.25));
            }
            for (int i = 0; i < 46; i++)
            {
                double an = pp.a + R.range(-0.38, 0.38), sp = R.range(200, 380);
                bits.Add(new PaperBit
                {
                    x = mx, y = my, vx = cos(an) * sp, vy = sin(an) * sp, c = R.pick(C),
                    w = R.range(2, 3), h = R.range(3, 4.6), ang = R.range(0, TAU), spin = R.range(-14, 14),
                    flip = R.range(0, TAU), fs = R.range(5, 13), ph = R.range(0, TAU), amp = R.range(5, 12),
                    fw = R.range(2, 3.4), fall = R.range(26, 40),
                });
            }
            for (int i = 0; i < 4; i++)
            {
                double an = pp.a + R.range(-0.25, 0.25), sp = R.range(220, 330);
                const int n = 11;
                var pts = new double[n][];
                for (int k = 0; k < n; k++) pts[k] = new[] { mx, my };
                ribbons.Add(new Ribbon
                {
                    pts = pts, vx = cos(an) * sp, vy = sin(an) * sp, c = R.pick(C),
                    ph = R.range(0, TAU), amp = R.range(6, 12), fw = R.range(1.5, 2.4), curl = R.range(0.7, 1.1), fall = R.range(22, 32),
                });
            }
        }

        public override void create(Opts o)
        {
            C = fit(o.colors("palette"), 7);
            R = new Rng(o.num("seed", 11));
            ps = new Particles(new ParticlesOpts { rng = R, ground = _ => 0, sparks = ramp(SPARKS) });
            lights = new Lights();
            bits = new List<PaperBit>(92);
            ribbons = new List<Ribbon>(8);
            fired = new bool[2];
            t = 0;
        }

        public override void update(double dt, Opts o)
        {
            t += dt;
            for (int i = 0; i < POPPERS.Length; i++)
                if (!fired[i] && t >= POPPERS[i].t) { fired[i] = true; fire(POPPERS[i]); }
            foreach (var b in bits)
            {
                if (b.mode == 2) { b.rest += dt; continue; }
                b.flip += b.fs * dt;
                if (b.mode == 0)
                {
                    b.vx -= b.vx * 3.4 * dt;
                    b.vy -= b.vy * 3.4 * dt - 140 * dt;
                    b.x += b.vx * dt;
                    b.y += b.vy * dt;
                    b.ang += b.spin * dt;
                    if (hypot(b.vx, b.vy) < 40) { b.mode = 1; b.x0 = b.x - sin(b.ph) * b.amp; }
                }
                else
                {
                    b.ph += b.fw * dt;
                    b.x0 += b.vx * dt;
                    b.vx -= b.vx * 2 * dt;
                    b.x = b.x0 + sin(b.ph) * b.amp;
                    b.y += b.fall * (0.4 + 0.9 * Math.Abs(cos(b.ph))) * dt;
                    b.ang = cos(b.ph) * 0.9;
                    if (b.y >= -1) { b.y = -0.5; b.mode = 2; b.ang = R.range(-0.3, 0.3); b.flip = 0; }
                }
            }
            foreach (var r in ribbons)
            {
                var h = r.pts[0];
                if (r.mode == 0)
                {
                    r.vx -= r.vx * 3 * dt;
                    r.vy -= r.vy * 3 * dt - 120 * dt;
                    h[0] += r.vx * dt;
                    h[1] += r.vy * dt;
                    if (hypot(r.vx, r.vy) < 35) { r.mode = 1; r.x0 = h[0] - sin(r.ph) * r.amp; }
                }
                else if (h[1] < -1)
                {
                    r.ph += r.fw * dt;
                    r.x0 += r.vx * dt;
                    r.vx -= r.vx * 2 * dt;
                    h[0] = r.x0 + sin(r.ph) * r.amp;
                    h[1] += r.fall * (0.5 + 0.7 * Math.Abs(cos(r.ph))) * dt;
                }
                for (int i = 1; i < r.pts.Length; i++)
                {
                    var a = r.pts[i - 1];
                    var b = r.pts[i];
                    b[1] = Math.Min(-0.5, b[1] + 20 * dt);
                    double dx = b[0] - a[0], dy = b[1] - a[1], d = orOne(hypot(dx, dy));
                    if (d > 2.6) { b[0] = a[0] + (dx / d) * 2.6; b[1] = a[1] + (dy / d) * 2.6; }
                }
            }
            ps.update(dt);
            lights.update(dt);
        }

        public override void drawBack(Painter p, double _t, Opts o)
        {
            ps.draw(p, "back");
        }

        public override void draw(Painter p, double _t, Opts o)
        {
            double fade = 1 - seg(t, end - 0.45, end - 0.05);
            foreach (var pp in POPPERS)
            {
                double k = kick(t, pp.t);
                popper(p, pp.x, pp.y, pp.a, k, C, 1 - seg(t, 2.5, 2.9));
                double ft = t - pp.t;
                if (ft > 0 && ft < 0.12) sparkle(p, pp.x + cos(pp.a) * 13, pp.y + sin(pp.a) * 13, 7 * (1 - ft / 0.12), WHITE, C[2], 0.7);
            }
            foreach (var r in ribbons)
            {
                double px = r.pts[0][0], py = r.pts[0][1];
                for (int i = 1; i < r.pts.Length; i++)
                {
                    double x1 = r.pts[i][0] + sin(i * r.curl + t * 9 + r.ph) * 1.6, y1 = r.pts[i][1];
                    bool front = sin(i * r.curl + t * 9 + r.ph) > 0;
                    p.line(px, py, x1, y1, front ? r.c : scale(r.c, 0.6), fade);
                    p.line(px + 1, py, x1 + 1, y1, front ? mix(r.c, WHITE, 0.35) : scale(r.c, 0.45), fade);
                    px = x1; py = y1;
                }
            }
            foreach (var b in bits)
            {
                if (b.y > 1) continue;
                double fw = b.mode == 2 ? 1 : cos(b.flip), w = Math.Max(0.5, Math.Abs(fw) * b.w), ca = cos(b.ang), sa = sin(b.ang);
                int c = fw >= 0 ? b.c : scale(b.c, 0.62);
                double a = fade;
                if (b.mode == 2)
                {
                    p.dot(b.x, b.y, scale(b.c, 0.8), a);
                    p.dot(b.x + 1, b.y, scale(b.c, 0.6), a);
                    continue;
                }
                p.shade(b.x - 4, b.y - 4, b.x + 4, b.y + 4, (x, y, @out) =>
                {
                    double dx = x - b.x, dy = y - b.y, u = dx * ca + dy * sa, v = -dx * sa + dy * ca;
                    if (Math.Abs(u) > w / 2 + 0.2 || Math.Abs(v) > b.h / 2) return 0;
                    @out.a = a;
                    return Math.Abs(fw) > 0.92 && v < -b.h / 2 + 1 ? WHITE : c;
                });
                if (Math.Abs(fw) > 0.97) p.glow(b.x, b.y, 5, mix(b.c, WHITE, 0.5), 0.35 * fade);
            }
            ps.draw(p, "front");
            lights.draw(p);
        }
    }
}
