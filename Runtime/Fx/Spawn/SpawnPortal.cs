// The streaks pulled in, the rings and lights at the burst and the collapse pop are adapted from Sprite
// Fusion's open-source black-hole (https://www.spritefusion.com/pixel-art-vfx/black-hole),
// MIT License, Copyright (c) 2026 Hugo Duprez.
// port-of: src/fx/spawn/spawn-portal.js@c7130998e522af99d0b88316dfd4d742e9c3177a
using System;
using System.Collections.Generic;
using static PixelFx.Px;

namespace PixelFx.Effects
{
    public sealed class SpawnPortal : Effect
    {
        public const string ID = "spawn/spawn-portal";

        private static readonly Meta META = new Meta
        {
            name = "Spawn portal",
            desc = "A rift tears open on the floor and swirls, belches violet smoke and sparks, spits a fountain of wisps up out of itself, then twists shut with a pop.",
            tags = new[] { "spawn", "portal", "summon", "rift", "arcane", "smoke", "ground", "one-shot" },
            size = new double[] { 208, 150 },
            origin = new double[] { 104, 122 },
            duration = 3.8,
            loop = false,
            fps = 30,
            bg = "ground",
            options = new Opts
            {
                ["palette"] = new[] { "#12081f", "#2a0f4d", "#481b8c", "#7330d0", "#a35cff", "#cf9bff", "#f1dcff", "#ffffff" },
                ["width"] = 28.0,
                ["seed"] = 6.0,
            },
        };

        public override Meta meta => META;

        private const double OPEN = 0.3, BURST = 1.0, SHUT = 1.9, POP = 2.22, SY = 0.34;
        private static readonly double[] BELCH = { 0.52, 0.76 };
        private static readonly int VOID = hex("#06030b"), FUME = hex("#3a3046"), DUST = hex("#5a5070");
        private static readonly int[] STONE = { hex("#1a1424"), hex("#2b2639"), hex("#4a4263"), hex("#6c6488"), hex("#9a91b4") };

        private sealed class SwirlMote
        {
            public double a, r, w, @in;
            public int c;
        }

        private sealed class WispItem
        {
            public double x, y, vx, vy, life, max, acc, ph;
            public readonly List<(double x, double y)> tr = new List<(double, double)>(13);
        }

        private sealed class RingItem
        {
            public double t0, life, r0, r1, th;
            public bool hot;
        }

        private int[] C, SM;
        private double RX, t;
        private Rng R;
        private Particles ps;
        private Bits rocks;
        private Lights lights;
        private List<SwirlMote> swirl;
        private List<WispItem> wisps;
        private List<RingItem> rings;
        private HashSet<string> done;

        private static double radius(double t, double RX)
        {
            if (t < OPEN) return RX * ease.outBack(clamp(t / OPEN), 2.2);
            if (t < SHUT)
            {
                double dtb = t - BURST - 0.05;
                return RX * (1 + 0.035 * sin(t * 9) + 0.1 * exp(-(dtb * dtb) / 0.006));
            }
            double k = clamp((t - SHUT) / (POP - SHUT));
            return RX * (k < 0.35 ? 1 + 0.1 * sin((k / 0.35) * PI * 0.5) : 1.1 * (1 - pow((k - 0.35) / 0.65, 1.6)));
        }

        private static double spinAt(double t) => t * 2.4 + 1.5 * smooth(BURST - 0.1, BURST + 0.3, t) + 10 * pow(clamp((t - SHUT) / (POP - SHUT)), 2.2);
        private static double lipAt(double th, double spin) => 1 + 0.05 * noise(th * 3 + spin * 0.6, 5) + 0.035 * noise(th * 8 - spin * 1.3, 9);

        private static void hole(Painter p, int[] C, double rx, double spin, double heat, double wind = 2.3)
        {
            if (rx < 1) return;
            double ry = rx * SY;
            p.shade(-rx - 2, -ry - 2, rx + 2, ry + 2, (x, y, @out) =>
            {
                double u = x / rx, v = y / ry, q = hypot(u, v), th = Math.Atan2(v, u), lip = lipAt(th, spin);
                if (q > lip) return 0;
                double w = q / lip;
                @out.c = v < 0 && w > 0.72 ? (w > 0.86 ? C[2] : C[1]) : w > 0.55 ? C[0] : VOID;
                return 0;
            });
            int n = Math.Max(40, roundi(rx * 5));
            for (var i = 0; i < 3; i++)
                for (var j = 0; j <= n; j++)
                {
                    double q = 0.14 + 0.82 * ((double)j / n), th = spin + (i * TAU) / 3 - wind * log(q), l = lipAt(th, spin);
                    double x = cos(th) * q * l * rx, y = sin(th) * q * l * ry;
                    int c = q > 0.8 ? (heat > 1.1 ? WHITE : C[6]) : q > 0.55 ? C[5] : q > 0.32 ? C[4] : C[3];
                    p.dot(x, y, c, q > 0.3 ? 1 : q / 0.3);
                    if (q > 0.4 && j % 2 == 0)
                    {
                        double t2 = th - 0.32, x2 = cos(t2) * q * 0.94 * l * rx, y2 = sin(t2) * q * 0.94 * l * ry;
                        p.dot(x2, y2, q > 0.7 ? C[4] : C[3], 0.85);
                    }
                }
            p.glow(0, 0, rx * 0.45, C[3], 0.35 * heat);
        }

        private static void lip(Painter p, int[] C, double rx, double spin, double heat, bool near)
        {
            if (rx < 1) return;
            double ry = rx * SY;
            int n = (int)Math.Ceiling(rx * 7);
            for (var j = 0; j < n; j++)
            {
                double th = ((double)j / n) * TAU, s = sin(th);
                if ((s >= 0) != near) continue;
                double l = lipAt(th, spin), x = cos(th) * rx * l, y = s * ry * l, f = noise(th * 9 + spin * 3, 13);
                p.dot(cos(th) * (rx * l + 1.2), s * (ry * l + 1), C[1]);
                p.dot(x, y, near ? (f > -0.3 || heat > 1.1 ? WHITE : C[6]) : f > 0.2 ? C[6] : C[5]);
                if (j % 6 == 0) p.glow(x, y, 7, C[5], (near ? 0.3 : 0.2) * Math.Min(1.4, heat));
            }
        }

        private static void ring(Painter p, int[] C, RingItem r, double t, bool near)
        {
            double k = (t - r.t0) / r.life;
            if (k < 0 || k >= 1) return;
            band(p, 0, 0, r.r0 + (r.r1 - r.r0) * ease.outCubic(k), SY * 0.62, Math.Max(1, r.th * (1 - k)), 1.15 - k, C, (g) => (sin(g) >= 0) == near, r.hot && k < 0.15);
        }

        private void drawSwirl(Painter p, bool near)
        {
            double rx = radius(t, RX);
            foreach (var s in swirl)
            {
                for (var j = 0; j < 3; j++)
                {
                    double a = s.a - j * 0.08 * (1.4 / Math.Max(0.3, s.r)), x = cos(a) * s.r * rx, y = sin(a) * s.r * rx * SY;
                    if ((sin(a) >= 0) != near) continue;
                    p.dot(x, y - 0.5, j != 0 ? C[5] : s.c, j != 0 ? 0.9 - j * 0.3 : 1);
                    if (j == 0) p.glow(x, y, 3, C[5], 0.35);
                }
            }
        }

        private void pull()
        {
            double a = R.range(PI * 1.03, PI * 1.97), D = R.range(40, 86), T = R.range(0.24, 0.42);
            double x = cos(a) * D * 1.08, y = sin(a) * D * 0.85, l = hypot(x, y), v = (0.6 * l) / (1 - exp(-0.6 * T));
            ps.spawn(P.MOTE, x, y, (-x / l) * v, (-y / l) * v, T, R.pick(new[] { WHITE, C[6], C[5], C[5], C[4] }), R.range(1, 1.7));
        }

        private void puff(int n, bool big, double sp)
        {
            for (var i = 0; i < n; i++)
            {
                double a = R.range(0, TAU), d = R.range(0, 0.55) * RX;
                ps.spawn(P.SMOKE, cos(a) * d, sin(a) * d * SY - 2, R.range(-1, 1) * sp * 0.6, -R.range(0.4, 1) * sp, R.range(1.2, 2.2) * (big ? 1.15 : 0.8), R.pick(SM), R.range(2.8, 4.6) * (big ? 1.15 : 0.9), big ? R.range(0, 0.3) : R.range(0, 0.1), big ? PF.BIG : 0);
            }
        }

        private void sparks(int n, double up, double spread)
        {
            for (var i = 0; i < n; i++)
            {
                double a = -PI / 2 + R.range(-spread, spread), sp = R.range(0.5, 1) * up;
                ps.spawn(P.SPARK, R.range(-0.5, 0.5) * RX, -1, cos(a) * sp, sin(a) * sp, R.range(0.35, 0.8));
            }
        }

        private bool once(string k, double at) => t >= at && done.Add(k);

        public override void create(Opts o)
        {
            C = fit(o.colors("palette"), 8);
            RX = o.num("width", 28);
            R = new Rng(o.num("seed", 6));
            SM = new[] { mix(C[4], FUME, 0.4), mix(C[3], FUME, 0.3), mix(C[5], FUME, 0.55) };
            ps = new Particles(new ParticlesOpts { rng = R, ground = _ => 0, sparks = new[] { C[7], C[6], C[5], C[3] } });
            rocks = new Bits(_ => 0);
            lights = new Lights();
            swirl = new List<SwirlMote>();
            wisps = new List<WispItem>();
            rings = new List<RingItem>();
            done = new HashSet<string>();
            t = 0;
        }

        public override void update(double dt, Opts o)
        {
            t += dt;
            bool shutting = t > SHUT && t < POP;
            if ((t < OPEN + 0.15 || shutting) && R.chance(0.55))
            {
                double s = R.sign(), D = R.range(RX * 1.3, RX * 2.4), T = R.range(0.18, 0.3), v = (D * 3) / (exp(3 * T) - 1);
                ps.spawn(P.STREAK, s * D, -R.range(0, 3), -s * v, R.range(-2, 2), T, R.chance(0.5) ? C[6] : C[5]);
            }
            if (t > 0.1 && t < POP - 0.1 && R.chance(shutting ? 0.85 : t < BURST ? 0.55 : 0.1)) pull();
            if (t < POP && t > 0.12 && R.chance(shutting ? 0.5 : 0.25))
            {
                double r0 = R.range(1.1, 1.5);
                swirl.Add(new SwirlMote { a = R.range(0, TAU), r = r0, w = R.range(2.2, 4), @in = R.range(0.3, 0.7), c = R.pick(new[] { WHITE, C[6], C[6], C[5] }) });
            }
            if (once("open", OPEN * 0.7))
            {
                lights.add(0, -8, 50, C[4], 0.75, 0.45);
                rings.Add(new RingItem { t0 = t, life = 0.42, r0 = RX * 0.8, r1 = RX * 1.9, th = 2.5, hot = true });
                for (var i = 0; i < 8; i++) ps.spawn(P.DUST, R.sign() * R.range(0.7, 1.1) * RX, -1, R.sign() * R.range(10, 45), -R.range(4, 14), R.range(0.4, 0.7), DUST, R.range(1.5, 3));
            }
            if (once("b0", BELCH[0])) { puff(6, false, 34); sparks(8, 210, 0.55); lights.add(0, -6, 44, C[4], 0.6, 0.3); }
            if (once("b1", BELCH[1])) { puff(8, false, 40); sparks(12, 240, 0.6); lights.add(0, -6, 48, C[4], 0.65, 0.3); }
            if (once("burst", BURST))
            {
                lights.add(0, -26, 74, C[4], 1, 0.75);
                lights.add(0, -10, 40, WHITE, 0.85, 0.14);
                rings.Add(new RingItem { t0 = t, life = 0.55, r0 = RX * 1.0, r1 = RX * 2.5, th = 3.5, hot = true });
                rings.Add(new RingItem { t0 = t + 0.06, life = 0.45, r0 = RX * 0.8, r1 = RX * 1.8, th = 2, hot = false });
                puff(18, true, 70);
                sparks(34, 400, 0.8);
                for (var i = 0; i < 5; i++)
                {
                    double a = -PI / 2 + (i - 2) * 0.27 + R.range(-0.08, 0.08), sp = R.range(185, 235);
                    wisps.Add(new WispItem { x = R.range(-4, 4), y = -2, vx = cos(a) * sp, vy = sin(a) * sp, life = R.range(0.75, 1.0), max = 1, ph = R.range(0, TAU) });
                }
                for (var i = 0; i < 12; i++)
                    rocks.add(new Bit { kind = B.CHUNK, x = R.sign() * R.range(0.75, 1.05) * RX, y = -1, vx = R.range(-100, 100), vy = -R.range(150, 280), g = 1, drag = 0.4, bounce = 0.3, life = R.range(1.3, 1.9), a = R.range(0, TAU), va = R.range(-14, 14), s = R.range(1, 2.4), ramp = STONE });
                for (var i = 0; i < 14; i++) ps.spawn(P.STAR, R.range(-0.8, 0.8) * RX, -R.range(4, 34), R.range(-30, 30), -R.range(10, 60), R.range(0.5, 1.1), R.pick(new[] { WHITE, C[6], C[5] }), R.range(0.8, 2));
            }
            if (t > OPEN && t < SHUT && R.chance(0.16)) puff(1, false, 22);
            if (t > OPEN && t < SHUT + 0.1 && R.chance(0.06)) sparks(1, 160, 0.4);
            if (once("pop", POP))
            {
                lights.add(0, -4, 50, C[4], 0.95, 0.5);
                lights.add(0, -2, 28, WHITE, 0.9, 0.12);
                rings.Add(new RingItem { t0 = t, life = 0.35, r0 = 2, r1 = RX * 1.9, th = 2.5, hot = true });
                for (var i = 0; i < 18; i++)
                {
                    double a = R.range(-PI, 0), sp = R.range(90, 270);
                    ps.spawn(P.SPARK, 0, -1, cos(a) * sp, sin(a) * sp * 0.8, R.range(0.25, 0.6));
                }
                for (var i = 0; i < 9; i++)
                {
                    double a = R.range(0, TAU), sp = R.range(30, 95);
                    ps.spawn(P.STAR, 0, -2, cos(a) * sp, sin(a) * sp * 0.5 - 20, R.range(0.4, 0.9), R.pick(new[] { WHITE, C[6] }), R.range(0.8, 1.8));
                }
                for (var i = 0; i < 6; i++) ps.spawn(P.SMOKE, R.range(-6, 6), -R.range(1, 4), R.range(-34, 34), -R.range(10, 30), R.range(0.8, 1.3), SM[2], R.range(2.5, 4.5));
                for (var i = 0; i < 14; i++) ps.spawn(P.STAR, R.range(-1, 1) * RX * 0.9, -R.range(0.5, 2), R.range(-4, 4), -R.range(0, 4), R.range(0.6, 1.4), R.pick(new[] { C[6], C[5], C[5] }), R.range(0.4, 0.9), R.range(0, 0.25));
            }
            for (var i = swirl.Count - 1; i >= 0; i--)
            {
                var s = swirl[i];
                double k = shutting ? 2.4 : 1;
                s.a += s.w * k * dt * (1.4 / Math.Max(0.3, s.r));
                s.r -= s.@in * k * dt;
                if (s.r < 0.25 || t > POP) swirl.RemoveAt(i);
            }
            for (var i = wisps.Count - 1; i >= 0; i--)
            {
                var w = wisps[i];
                w.tr.Insert(0, (w.x, w.y));
                if (w.tr.Count > 12) w.tr.RemoveAt(w.tr.Count - 1);
                if ((w.life -= dt) <= 0 || (w.vy > 0 && w.y > -2))
                {
                    for (var j = 0; j < 8; j++)
                    {
                        double a = R.range(0, TAU), sp = R.range(30, 120);
                        ps.spawn(P.SPARK, w.x, w.y, cos(a) * sp + w.vx * 0.2, sin(a) * sp + w.vy * 0.2, R.range(0.2, 0.5));
                    }
                    ps.spawn(P.STAR, w.x, w.y, 0, -6, 0.45, WHITE, 2.4);
                    lights.add(w.x, w.y, 24, C[5], 0.65, 0.25);
                    wisps.RemoveAt(i);
                    continue;
                }
                w.vy += 360 * dt;
                w.vx += sin((w.max - w.life) * 16 + w.ph) * 160 * dt;
                w.vx -= w.vx * 1.1 * dt;
                w.vy -= w.vy * 1.1 * dt;
                w.x += w.vx * dt;
                w.y += w.vy * dt;
                for (w.acc += dt; w.acc > 0.03; w.acc -= 0.03) ps.spawn(P.SMOKE, w.x, w.y, w.vx * 0.05, w.vy * 0.05 - 4, R.range(0.6, 1), SM[0], R.range(1.5, 2.4));
                if (R.chance(0.3)) ps.spawn(P.MOTE, w.x, w.y, -w.vx * 0.2 + R.range(-15, 15), -w.vy * 0.2 + R.range(-15, 15), R.range(0.2, 0.4), C[6], 0.6);
            }
            for (var i = rings.Count - 1; i >= 0; i--) if (t - rings[i].t0 > rings[i].life) rings.RemoveAt(i);
            rocks.update(dt);
            foreach (var b in rocks.list)
                if (b.rest && !b.flag)
                {
                    b.flag = true;
                    for (var i = 0; i < 2; i++) ps.spawn(P.DUST, b.x + R.range(-1.5, 1.5), -0.5, R.sign() * R.range(6, 30), -R.range(2, 12), R.range(0.3, 0.6), DUST, R.range(1.2, 2.4));
                }
            ps.update(dt);
            lights.update(dt);
        }

        public override void drawBack(Painter p, double _t, Opts o)
        {
            double rx = radius(t, RX), spin = spinAt(t), db = t - BURST, heat = 0.85 + 0.15 * sin(t * 7) + 0.6 * exp(-(db * db) / 0.01);
            if (t < POP)
            {
                p.glow(0, -4, rx * 1.8 + 10, C[4], 0.32 * clamp(rx / RX));
                p.glowLine(0, -2, 0, -44, rx * 0.7 + 6, C[4], 0.16 * clamp(rx / RX));
            }
            if (t < OPEN * 0.6)
            {
                double k = t / (OPEN * 0.6), L = RX * 1.1 * ease.outCubic(k);
                p.line(-L, 0, L, 0, colorFn((double u) => Math.Abs(u - 0.5) < 0.3 ? WHITE : C[6]));
                p.glowLine(-L, 0, L, 0, 7, C[5], 0.6);
            }
            if (t > OPEN * 0.35 && t < POP)
            {
                hole(p, C, rx, spin, heat + 0.4 * smooth(SHUT, POP, t), 2.3 + 2.6 * smooth(SHUT, POP - 0.05, t));
                lip(p, C, rx, spin, heat, false);
            }
            foreach (var r in rings) ring(p, C, r, t, false);
            drawSwirl(p, false);
            ps.draw(p, "back");
        }

        public override void draw(Painter p, double _t, Opts o)
        {
            double rx = radius(t, RX), spin = spinAt(t), db = t - BURST, heat = 0.85 + 0.15 * sin(t * 7) + 0.6 * exp(-(db * db) / 0.01);
            if (t > OPEN * 0.35 && t < POP) lip(p, C, rx, spin, heat, true);
            foreach (var r in rings) ring(p, C, r, t, true);
            drawSwirl(p, true);
            double b = t - BURST;
            if (b > 0 && b < 0.45)
            {
                double k = b / 0.45, top = -84 * ease.outExpo(clamp(b / 0.14)), bot = -1 - 60 * ease.inQuad(k), w0 = RX * 0.55 * (1 - k * 0.8);
                p.shade(-w0 - 1, top, w0 + 1, bot, (x, y, @out) =>
                {
                    double u = (y - bot) / (top - bot), half = w0 * pow(1 - u, 0.8) * (0.85 + 0.15 * sin(y * 0.7 + t * 40));
                    double d = Math.Abs(x) / Math.Max(0.5, half);
                    if (d > 1) return 0;
                    @out.c = d < 0.35 ? WHITE : d < 0.7 ? C[6] : C[5];
                    return 0;
                });
                p.glowLine(0, bot, 0, top, w0 + 12, C[5], 0.55 * (1 - k));
                if (b < 0.14) flare(p, 0, -4, 36 * (1 - b / 0.14), 1 - b / 0.14, C);
            }
            double q = t - POP;
            if (q > -0.08 && q < 0.25) sparkle(p, 0, -1, round((q < 0 ? 4 : 12) * (1 - clamp(q / 0.25))), WHITE, C[5], 0.7 * (1 - clamp(q / 0.25)));
            rocks.draw(p);
            foreach (var w in wisps)
            {
                double k = w.life / w.max;
                for (var i = 1; i < w.tr.Count; i++)
                {
                    var (x0, y0) = w.tr[i - 1];
                    var (x1, y1) = w.tr[i];
                    double u = (double)i / w.tr.Count;
                    p.line(x0, y0, x1, y1, u < 0.25 ? WHITE : u < 0.55 ? C[6] : C[4], 1.15 - u);
                    if (u < 0.35) p.line(x0 + 1, y0, x1 + 1, y1, C[5], 1);
                }
                p.circle(w.x, w.y, 2, C[5]);
                p.circle(w.x, w.y, 1.2, C[6]);
                p.px(w.x, w.y, WHITE);
                p.glow(w.x, w.y, 12, C[5], 0.5 * k + 0.2);
            }
            ps.draw(p, "front");
            lights.draw(p);
        }
    }
}
