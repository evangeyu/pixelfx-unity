// The column (bands of the ramp across it, strands, pulses scrolling along it, a guide thread before it lands,
// rings riding it) is adapted from Sprite Fusion's open-source holy light
// (https://www.spritefusion.com/pixel-art-vfx/holy-light), MIT License, Copyright (c) 2026 Hugo Duprez.
// port-of: src/fx/scifi/warp-in.js@5c9ed185a8cebac8f1182f546db29c524f6fe28b
using System;
using System.Collections.Generic;
using static PixelFx.Px;

namespace PixelFx.Effects
{
    public sealed class WarpIn : Effect
    {
        public const string ID = "scifi/warp-in";

        private static readonly Meta META = new Meta
        {
            name = "Warp in",
            desc = "A beam slams down, rings run down it and a scanline paints the hero in from head to toe, white-hot pixels cooling to their own colors; the beam pinches shut in sparks.",
            tags = new[] { "scifi", "teleport", "warp", "beam", "spawn", "arrive", "one-shot" },
            size = new double[] { 192, 168 },
            origin = new double[] { 96, 128 },
            duration = 3,
            loop = false,
            fps = 30,
            bg = "ground",
            actor = 2,
            options = new Opts { ["palette"] = new[] { "#0b1030", "#152a63", "#1d4f9e", "#2582d2", "#36b9ee", "#8ae8ff", "#d4fbff", "#ffffff" }, ["width"] = 15.0, ["seed"] = 3.0 },
        };

        public override Meta meta => META;

        private static readonly Pose IN = Pose.of("crouch", 7, "lean", 3, "fx", 9, "fy", -12, "bx", 12, "by", -12, "ffx", 8, "fbx", -6);
        private static readonly Act ACT = new Act
        {
            onBody = true,
            follow = 0,
            poses = new List<Key>
            {
                new Key(0, IN),
                new Key(1.82, IN),
                new Key(2.05, Pose.of("crouch", 3, "fx", 8, "fy", -19, "bx", 8, "by", -18, "ffx", 4, "fbx", -3)),
                new Key(2.5, READY),
                new Key(3, READY),
            },
        };

        public override Act act => ACT;

        private const double SLAM = 0.34, OPEN = 0.52, SCAN0 = 0.62, SCAN1 = 1.4, COOL = 0.42, DONE = SCAN1 + COOL, CLOSE = 1.9, SNAP = 2.16, TOP = -128;

        public override double actorAlpha(double t, Opts o) => t >= DONE ? 1 : 0;

        private static double scanY(double t, double y0) => lerp(y0 - 2, 1, ease.inOutSine(clamp((t - SCAN0) / (SCAN1 - SCAN0))));
        private static double scanT(double y, double y0) => SCAN0 + ((SCAN1 - SCAN0) * Math.Acos(1 - 2 * clamp((y + 0.5 - (y0 - 2)) / (3 - y0)))) / PI;

        private static double widthAt(double t, double W)
        {
            if (t < SLAM) return 0;
            if (t < CLOSE) return W * (1 + 0.45 * Math.Exp(-(t - SLAM) * 14) + 0.03 * sin(t * 31));
            return lerp(W, 0.7, ease.outCubic(clamp((t - CLOSE) / (SNAP - CLOSE))));
        }

        private sealed class BodyPx
        {
            public double x, y, ts, j;
            public int c;
            public bool edge;
        }

        private int[] C;
        private double W, seed, t, nextRing;
        private int lastRow;
        private bool slammed, snapped;
        private Rng R;
        private Actor A;
        private Particles ps;
        private Lights lights;
        private List<BodyPx> body;
        private Dictionary<int, (int minX, int maxX)> rows;
        private List<double> rings;

        public override void create(Opts o)
        {
            C = fit(o.colors("palette"), 8);
            W = o.num("width", 15);
            seed = o.num("seed", 3);
            R = new Rng(seed);
            A = o.as_<Actor>("actor");
            ps = new Particles(new ParticlesOpts { rng = R, ground = _ => 0, sparks = new[] { WHITE, C[6], C[5], C[3] }, haze = C[5] });
            lights = new Lights();
            body = new List<BodyPx>();
            rows = new Dictionary<int, (int, int)>();
            int mw = A.mask.w, mh = A.mask.h;
            bool on(int x, int y) => x >= 0 && y >= 0 && x < mw && y < mh && A.mask.data[y * mw + x] != 0;
            for (var my = 0; my < mh; my++)
                for (var mx = 0; mx < mw; mx++)
                {
                    int i = my * mw + mx;
                    if (A.mask.data[i] == 0) continue;
                    double x = A.x + mx, y = A.y + my;
                    int yi = (int)y, xi = (int)x;
                    bool edge = !on(mx - 1, my) || !on(mx + 1, my) || !on(mx, my - 1) || !on(mx, my + 1);
                    body.Add(new BodyPx { x = x, y = y, c = A.pixels[i] != 0 ? A.pixels[i] : C[2], edge = edge, ts = scanT(y, A.y), j = rand(seed, mx, my) });
                    rows[yi] = rows.TryGetValue(yi, out var r) ? (Math.Min(r.minX, xi), Math.Max(r.maxX, xi)) : (xi, xi);
                }
            rings = new List<double>();
            t = 0;
            slammed = false;
            snapped = false;
            nextRing = SLAM + 0.08;
            lastRow = (int)A.y - 3;
        }

        private void column(Painter p)
        {
            double w = widthAt(t, W);
            if (w <= 0.05 || t > SNAP + 0.14) return;
            double bottom = t - SLAM < 0.06 ? lerp(TOP, 0, ease.inCubic(clamp((t - SLAM) / 0.06) * 0.5 + 0.5)) : t > SNAP ? lerp(0, TOP, ease.outExpo((t - SNAP) / 0.14)) : 0;
            bool hero = t - SLAM < 0.07;
            double hollow = 0.78 * smooth(OPEN - 0.16, OPEN, t), thin = 1 - clamp((w - 1.5) / (W - 1.5));
            for (var y = (int)Math.Floor(TOP); y < bottom; y++)
            {
                int pulse = ((((y - TOP) * 0.028 - t * 2.6) % 1) + 1) % 1 < 0.09 ? 1 : 0;
                for (var x = (int)Math.Floor(-w * 1.35); x <= Math.Ceiling(w * 1.35); x++)
                {
                    double q = Math.Abs(x + 0.5) / w;
                    if (q > 1.35) continue;
                    if (hero) { p.dot(x, y, q < 0.55 ? WHITE : q < 0.8 ? C[6] : q < 1 ? C[5] : C[4], q < 1 ? 1 : (1.35 - q) / 0.35); continue; }
                    if (w < 2.4) { p.dot(x, y, q < 0.7 ? WHITE : C[6], q < 1 ? 1 : (1.35 - q) / 0.35); continue; }
                    int strand = 0;
                    for (var s = 0; s < 5; s++) if (Math.Abs((x + 0.5) / w - (rand(seed, s) - 0.5) * 1.3 - 0.06 * sin(t * (1.5 + s) + s * 2)) < 0.05) strand = 1;
                    if (q < hollow) p.blend(x + 0.5, y + 0.5, strand != 0 || pulse != 0 ? C[6] : C[5], clamp(0.12 + 0.3 * q * q + 0.3 * strand + 0.25 * pulse + 0.7 * thin));
                    else if (q < 0.78)
                    {
                        int lvl = Math.Max(0, (q < 0.22 ? 0 : q < 0.45 ? 1 : 2) - pulse - strand);
                        p.px(x, y, lvl == 0 ? WHITE : C[7 - lvl]);
                    }
                    else if (q < 0.96) p.px(x, y, q > 0.86 && q < 0.93 ? WHITE : C[6]);
                    else p.dot(x, y, q < 1.1 ? C[5] : C[4], (1.35 - q) / 0.39);
                }
                if ((y & 7) == 0)
                {
                    double r = Math.Min(w + 8, y - TOP + 2);
                    if (hollow < 0.4) p.glow(0, y, Math.Min(w * 2.6 + 6, y - TOP + 2), C[4], hero ? 0.55 : 0.32);
                    else foreach (var s in new[] { -1, 1 }) p.glow(s * (w + 3), y, r, C[4], 0.24);
                }
            }
        }

        private void ring(Painter p, bool near)
        {
            double w = widthAt(t, W);
            foreach (var t0 in rings)
            {
                double k = (t - t0) / 0.5;
                if (k < 0 || k >= 1) continue;
                double y = lerp(TOP + 6, -1, ease.inQuad(k)), rx = w * 1.18 + 1;
                int c = k < 0.25 ? WHITE : C[6];
                band(p, 0, y, rx, 2.6 / rx, 1.5, 1, new[] { C[3], C[5], c, WHITE }, (g) => (sin(g) >= 0) == near);
                if (near) p.glow(0, y, rx + 6, C[5], 0.25);
            }
        }

        private void floorDraw(Painter p, bool near)
        {
            double on = t < SLAM ? smooth(0, SLAM, t) * 0.5 : 1 - smooth(SNAP, SNAP + 0.5, t);
            if (!near && on > 0.01)
            {
                double rx = W * 1.9 + (t < SLAM ? 0 : 2 * sin(t * 6)), ry = 4;
                for (var y = -4; y <= 4; y++)
                    for (var x = (int)Math.Floor(-rx); x <= Math.Ceiling(rx); x++)
                    {
                        double d = hypot((x + 0.5) / rx, (y + 0.5) / ry);
                        if (d > 1) continue;
                        p.dot(x, y, d < 0.35 ? C[7] : d < 0.6 ? C[6] : d < 0.85 ? C[5] : C[4], on * clamp((1.05 - d) * 2.4));
                    }
                foreach (var x in new[] { -rx * 0.6, 0, rx * 0.6 }) p.glow(x, -1, rx * 1.3, C[4], 0.3 * on);
            }
            bool keep(double g) => (sin(g) >= 0) == near;
            foreach (var t0 in rings)
            {
                double kr = (t - t0 - 0.5) / 0.35;
                if (kr >= 0 && kr < 1) band(p, 0, 0, W * (1.2 + 1.3 * ease.outCubic(kr)), 0.16, 1.5, 1 - kr, new[] { C[3], C[4], C[5], C[6] }, keep);
            }
            foreach (var (d, s) in new[] { (0.0, 1.0), (0.08, 0.65) })
            {
                double ks = (t - SLAM - d) / 0.55;
                if (ks >= 0 && ks < 1) band(p, 0, 0.5, 92 * s * ease.outCubic(ks), 0.16, Math.Max(1, 5 * (1 - ks)), 1.15 - ks, new[] { C[3], C[5], C[6], WHITE }, keep, ks < 0.25);
            }
            double k = (t - SNAP) / 0.45;
            if (k >= 0 && k < 1) band(p, 0, 0, 10 + 26 * ease.outCubic(k), 0.16, 2 * (1 - k) + 0.5, 1.1 - k, new[] { C[4], C[5], C[6], WHITE }, keep, k < 0.3);
        }

        private void hero(Painter p)
        {
            if (t >= DONE || t < SCAN0 - 0.2) return;
            double blink = Math.Floor(t * 24);
            foreach (var b in body)
            {
                double a = t - b.ts;
                if (a < 0)
                {
                    if (b.edge && rand(b.x, b.y, blink) < 0.6) p.dot(b.x, b.y, C[1], 0.8 * smooth(SCAN0 - 0.25, SCAN0 - 0.05, t));
                    continue;
                }
                double k = a / COOL;
                double dx = a < 0.06 && b.j < 0.3 ? (b.j < 0.15 ? -1 : 1) : 0;
                p.px(b.x + dx, b.y, k < 0.18 ? WHITE : k < 0.45 ? mix(b.c, C[6], 0.72) : k < 0.75 ? mix(b.c, C[5], 0.38) : b.c);
                if (k < 0.5) p.light(b.x + dx, b.y, C[5], 0.22 * (1 - k / 0.5));
            }
        }

        private void scanline(Painter p)
        {
            if (t < SCAN0 || t > SCAN1) return;
            int y = (int)Math.Floor(scanY(t, A.y));
            double w = widthAt(t, W) * 1.5;
            bool has = rows.TryGetValue(y, out var r);
            for (var x = (int)Math.Floor(-w); x <= Math.Ceiling(w); x++)
            {
                bool inside = has && x >= r.minX && x <= r.maxX;
                p.dot(x, y, inside ? WHITE : C[6], inside ? 1 : 1 - Math.Abs(x + 0.5) / (w + 1));
            }
            p.glowLine(-w, y, w, y, 5, C[5], 0.5);
            if (has)
            {
                sparkle(p, r.minX + 0.5, y, 2, C[6], C[5], 0.3);
                sparkle(p, r.maxX + 0.5, y, 2, C[6], C[5], 0.3);
            }
        }

        public override void update(double dt, Opts o)
        {
            t += dt;
            if (t < SLAM - 0.04)
            {
                if (R.chance(0.8))
                {
                    double a = R.range(-PI * 0.95, -PI * 0.05), D = R.range(30, 64), T = R.range(0.18, 0.28), v = (D * 3) / (Math.Exp(3 * T) - 1);
                    double x = cos(a) * D, y = sin(a) * D * 0.8 - 2, l = orOne(hypot(x, y + 2));
                    ps.spawn(P.STREAK, x, y, (-x / l) * v, (-(y + 2) / l) * v, T, R.chance(0.5) ? C[6] : C[5]);
                }
                if (R.chance(0.12))
                {
                    double s = R.sign();
                    ps.spawn(P.VAPOUR, s * R.range(30, 56), -R.range(0, 2), -s * R.range(40, 70), -R.range(0, 4), R.range(0.3, 0.45), C[5], R.range(2, 3));
                }
            }
            if (t >= SLAM && !slammed)
            {
                slammed = true;
                lights.add(0, -40, 120, C[4], 1, 0.55);
                lights.add(0, -10, 44, WHITE, 0.9, 0.14);
                for (var i = 0; i < 34; i++)
                {
                    double a = -PI / 2 + R.sign() * R.range(0.35, 1.45), sp = R.range(110, 270);
                    ps.spawn(P.SPARK, R.range(-W, W) * 0.6, -1, cos(a) * sp, sin(a) * sp, R.range(0.25, 0.75));
                }
                for (var i = 0; i < 18; i++)
                {
                    double s = R.sign();
                    ps.spawn(P.VAPOUR, s * R.range(4, 18), -R.range(0, 4), s * R.range(40, 150), -R.range(2, 18), R.range(0.5, 0.95), R.chance(0.6) ? C[6] : C[5], R.range(3, 6));
                }
                for (var i = 0; i < 10; i++) ps.spawn(P.STAR, R.range(-W, W) * 1.3, -R.range(2, 40), R.range(-20, 20), -R.range(10, 40), R.range(0.4, 0.8), R.chance(0.5) ? WHITE : C[6], R.range(1, 2.2));
            }
            if (slammed && t < CLOSE)
            {
                if (t >= nextRing) { rings.Add(nextRing); nextRing += 0.17; }
                double w = widthAt(t, W);
                if (R.chance(0.5)) ps.spawn(P.STREAK, R.range(-0.8, 0.8) * w, TOP + R.range(9, 36), 0, R.range(60, 110), R.range(0.3, 0.45), R.chance(0.5) ? WHITE : C[6]);
                if (R.chance(0.18)) ps.spawn(P.STAR, R.sign() * w * R.range(0.8, 1.3), -R.range(4, 70), 0, -R.range(5, 20), R.range(0.3, 0.6), C[6], R.range(0.6, 1.8));
                if (R.chance(0.1))
                {
                    double s = R.sign();
                    ps.spawn(P.VAPOUR, s * R.range(8, 16), -R.range(0, 3), s * R.range(20, 50), -R.range(2, 8), R.range(0.5, 0.8), C[5], R.range(2.5, 4));
                }
            }
            if (t > SCAN0 && t < SCAN1)
            {
                int y = (int)Math.Floor(scanY(t, A.y));
                if (y != lastRow)
                {
                    lastRow = y;
                    if (rows.TryGetValue(y, out var r) && R.chance(0.7))
                        foreach (var (x, s) in new[] { (r.minX, -1), (r.maxX + 1, 1) })
                            if (R.chance(0.6)) ps.spawn(P.MOTE, x, y, s * R.range(40, 90), R.range(-20, 10), R.range(0.15, 0.3), R.chance(0.5) ? WHITE : C[6], 0.6);
                }
            }
            if (t >= DONE && t - dt < DONE)
            {
                for (var i = 0; i < 6; i++)
                {
                    var b = body[(int)Math.Floor(R.next() * body.Count)];
                    ps.spawn(P.STAR, b.x + 0.5, b.y + 0.5, R.range(-6, 6), -R.range(6, 20), R.range(0.4, 0.8), R.chance(0.5) ? WHITE : C[6], R.range(1, 2));
                }
            }
            if (t >= SNAP && !snapped)
            {
                snapped = true;
                lights.add(0, -1, 32, C[4], 0.5, 0.25);
                lights.add(0, -1, 10, WHITE, 0.5, 0.08);
                for (var i = 0; i < 22; i++)
                {
                    double a = -PI / 2 + R.range(-1.4, 1.4), sp = R.range(90, 260);
                    ps.spawn(P.SPARK, R.range(-2, 2), -1, cos(a) * sp, sin(a) * sp, R.range(0.2, 0.6));
                }
                for (var i = 0; i < 12; i++) ps.spawn(P.STAR, R.range(-16, 16), -R.range(0, 46), R.range(-10, 10), -R.range(8, 26), R.range(0.5, 0.9), R.chance(0.5) ? WHITE : C[6], R.range(0.6, 1.8));
                for (var i = 0; i < 18; i++) ps.spawn(R.chance(0.6) ? P.STAR : P.MOTE, R.range(-6, 6), -R.range(10, 100), R.range(-6, 6), -R.range(14, 40), R.range(0.5, 0.75), R.chance(0.4) ? WHITE : R.chance(0.5) ? C[6] : C[5], R.range(0.5, 1.4), R.range(0, 0.25));
            }
            ps.update(dt);
            lights.update(dt);
        }

        public override void drawBack(Painter p, double _t, Opts o)
        {
            floorDraw(p, false);
            ring(p, false);
            column(p);
            if (t < SLAM)
            {
                double a = smooth(0, SLAM * 0.8, t) * 0.8, head = lerp(TOP, 0, ease.outCubic(clamp(t / (SLAM * 0.6))));
                for (var y = (int)TOP; y < head; y++) p.dot(0, y, (y & 1) == 0 ? C[6] : C[5], a * (0.35 + 0.65 * ((y - TOP) / -TOP)));
                p.glow(0, head, 10, C[5], 0.5 * a);
                double rx = lerp(34, 12, ease.outCubic(t / SLAM)), k = smooth(0, 0.15, t);
                for (var i = 0; i < 48; i++)
                {
                    double g = (i / 48.0) * TAU + t * 3;
                    if ((i / 4) % 2 != 0) continue;
                    p.dot(cos(g) * rx, sin(g) * rx * 0.16, i % 4 == 0 ? WHITE : C[5], k);
                }
            }
            ps.draw(p, "back");
        }

        public override void draw(Painter p, double _t, Opts o)
        {
            hero(p);
            scanline(p);
            ring(p, true);
            floorDraw(p, true);
            if (t >= DONE && t < DONE + 0.3) p.outline(A.mask, A.x, A.y, C[6], 1 - (t - DONE) / 0.3);
            if (t > SLAM && t < SLAM + 0.16) sparkle(p, 0, -2, 12 * (1 - (t - SLAM) / 0.16), C[6], C[5], 0.6);
            ps.draw(p, "front");
            lights.draw(p);
        }
    }
}
