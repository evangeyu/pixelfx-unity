// The breakup (the outline flickering on, a white hero frame, the body bursting into bits of light) follows
// Sprite Fusion's open-source blink (https://www.spritefusion.com/pixel-art-vfx/movement), MIT License,
// Copyright (c) 2026 Hugo Duprez.
// port-of: src/fx/scifi/warp-out.js@11d867a9736ea97afe05593cbe613bc402480c36
using System;
using System.Collections.Generic;
using static PixelFx.Px;

namespace PixelFx.Effects
{
    public sealed class WarpOut : Effect
    {
        public const string ID = "scifi/warp-out";

        private static readonly Meta META = new Meta
        {
            name = "Warp out",
            desc = "The hero's outline flickers on, they flash white and break into light from the head down, streaming up a beam that lifts off the floor and pinches shut.",
            tags = new[] { "scifi", "teleport", "warp", "beam", "despawn", "leave", "one-shot" },
            size = new double[] { 128, 168 },
            origin = new double[] { 64, 128 },
            duration = 2.6,
            loop = false,
            fps = 30,
            bg = "ground",
            actor = 2,
            options = new Opts { ["palette"] = new[] { "#0b1030", "#152a63", "#1d4f9e", "#2582d2", "#36b9ee", "#8ae8ff", "#d4fbff", "#ffffff" }, ["seed"] = 4.0 },
        };

        public override Meta meta => META;

        private static readonly Pose SET = Pose.of("turn", 1, "crouch", 3, "fx", -9, "fy", -15, "bx", 10, "by", -15, "ffx", -3, "fbx", 4);
        private static readonly Pose RAISED = SET.with(Pose.of("crouch", 0, "fx", -11, "fy", -29, "bx", 12, "by", -29));
        private static readonly Act ACT = new Act
        {
            onBody = true,
            follow = 0,
            poses = new List<Key>
            {
                new Key(-0.3, READY),
                new Key(0.1, SET),
                new Key(0.42, RAISED, "snap"),
                new Key(2.6, RAISED),
            },
        };

        public override Act act => ACT;

        private const double FLASH = 0.42, BREAK0 = 0.5, BREAK1 = 1.1, LIFT = 1.3, GONE = 1.62, TOP = -128;

        public override double actorAlpha(double t, Opts o) => t < FLASH ? 1 : 0;

        private sealed class WarpBit
        {
            public double x, y, x0, y0, vx, vy, tr, j;
            public int c;
            public bool free, rim;
        }

        private int[] C;
        private Rng R;
        private Particles ps;
        private Lights lights;
        private List<WarpBit> bits;
        private List<(double x, double y)> edge;
        private double t;
        private bool flashed, lifted;

        private double width() => t < BREAK0 ? 0 : t < LIFT ? 2 + 7 * ease.outCubic(clamp((t - BREAK0) / 0.35)) : lerp(9, 0.6, ease.inCubic(clamp((t - LIFT) / (GONE - LIFT))));
        private double foot() => t < LIFT ? 0 : lerp(0, TOP, ease.inQuad(clamp((t - LIFT) / (GONE - LIFT))));

        public override void create(Opts o)
        {
            C = fit(o.colors("palette"), 8);
            R = new Rng(o.num("seed", 4));
            var A = o.as_<Actor>("actor");
            ps = new Particles(new ParticlesOpts { rng = R, ground = _ => 0, sparks = new[] { WHITE, C[6], C[5], C[4] } });
            lights = new Lights();
            bits = new List<WarpBit>();
            edge = new List<(double, double)>();
            int mw = A.mask.w, mh = A.mask.h;
            bool on(int x, int y) => x >= 0 && y >= 0 && x < mw && y < mh && A.mask.data[y * mw + x] != 0;
            for (var my = -1; my <= mh; my++)
                for (var mx = -1; mx <= mw; mx++)
                {
                    if (on(mx, my))
                    {
                        double x = A.x + mx, y = A.y + my, tr = BREAK0 + ((double)my / mh) * (BREAK1 - BREAK0 - 0.12) + R.range(0, 0.12);
                        bool rim = !on(mx - 1, my) || !on(mx + 1, my) || !on(mx, my - 1) || !on(mx, my + 1);
                        bits.Add(new WarpBit { x = x, y = y, x0 = x, y0 = y, tr = tr, c = A.pixels[my * mw + mx] != 0 ? A.pixels[my * mw + mx] : C[3], j = R.next(), rim = rim });
                    }
                    else if (on(mx - 1, my) || on(mx + 1, my) || on(mx, my - 1) || on(mx, my + 1)) edge.Add((A.x + mx, A.y + my));
                }
            t = 0;
            flashed = false;
            lifted = false;
        }

        public override void update(double dt, Opts o)
        {
            t += dt;
            if (t < FLASH - 0.05 && R.chance(0.7))
            {
                double a = R.range(0, TAU), D = R.range(26, 48), T = R.range(0.16, 0.26), v = (D * 3) / (Math.Exp(3 * T) - 1), cy = -19;
                ps.spawn(P.STREAK, cos(a) * D, cy + sin(a) * D * 0.8, -cos(a) * v, -sin(a) * v * 0.8, T, R.chance(0.5) ? C[6] : C[5]);
            }
            if (t >= FLASH && !flashed)
            {
                flashed = true;
                lights.add(0, -20, 80, C[4], 0.9, 0.5);
                lights.add(0, -20, 30, WHITE, 0.8, 0.12);
                for (var i = 0; i < 14; i++) ps.spawn(P.STAR, R.range(-14, 14), -R.range(2, 40), R.range(-20, 20), -R.range(10, 40), R.range(0.3, 0.6), R.chance(0.5) ? WHITE : C[6], R.range(0.8, 1.8));
            }
            for (var i = bits.Count - 1; i >= 0; i--)
            {
                var b = bits[i];
                if (t < b.tr) continue;
                if (!b.free)
                {
                    b.free = true;
                    double ox = b.x + 0.5, oy = b.y + 19;
                    b.vx = ox * R.range(1.5, 4) + R.range(-10, 10);
                    b.vy = oy * R.range(0.5, 1.5) - R.range(10, 40);
                }
                b.vy -= 560 * dt;
                b.vx += (-(b.x + 0.5) * 14 - b.vx * 3) * dt;
                b.x += b.vx * dt;
                b.y += b.vy * dt;
                if (b.y < TOP + 2) bits.RemoveAt(i);
            }
            if (t >= LIFT && !lifted)
            {
                lifted = true;
                lights.add(0, -2, 40, C[4], 0.7, 0.3);
                for (var i = 0; i < 22; i++)
                {
                    double a = -PI / 2 + R.range(-1.4, 1.4), sp = R.range(80, 220);
                    ps.spawn(P.SPARK, R.range(-3, 3), -1, cos(a) * sp, sin(a) * sp, R.range(0.2, 0.55));
                }
                for (var i = 0; i < 16; i++) ps.spawn(P.STAR, R.range(-10, 10), -R.range(4, 70), R.range(-6, 6), -R.range(10, 30), R.range(0.5, 0.95), R.chance(0.4) ? WHITE : C[6], R.range(0.6, 1.6), R.range(0, 0.3));
            }
            ps.update(dt);
            lights.update(dt);
        }

        public override void drawBack(Painter p, double _t, Opts o)
        {
            double k = clamp(t / FLASH), fade = 1 - smooth(LIFT, LIFT + 0.6, t);
            if (fade > 0) band(p, 0, 0, lerp(30, 14, ease.outCubic(k)), 0.16, 1.5, (0.4 + 0.6 * k) * fade, new[] { C[3], C[4], C[5], C[6] }, (g) => sin(g) < 0);
            double w = width(), f = foot();
            if (w > 0.3 && t < GONE)
                for (var y = (int)Math.Floor(TOP); y < f; y++)
                {
                    if (y >= f && t >= LIFT) break;
                    for (var x = (int)Math.Floor(-w) - 1; x <= Math.Ceiling(w); x++)
                    {
                        double q = Math.Abs(x + 0.5) / w;
                        if (q > 1 + 1 / w) continue;
                        if (w < 2.2) p.px(x, y, q < 0.7 ? WHITE : C[6]);
                        else if (q > 1) p.dot(x, y, C[4], 0.5);
                        else if (q > 1 - 1.2 / w) p.px(x, y, C[6]);
                        else p.blend(x + 0.5, y + 0.5, C[5], 0.12 + 0.25 * q * q);
                    }
                    if ((y & 7) == 0) p.glow(0, y, Math.Min(w * 2.5 + 6, y - TOP + 2), C[4], 0.28);
                }
            ps.draw(p, "back");
        }

        public override void draw(Painter p, double _t, Opts o)
        {
            double k = clamp(t / FLASH), fade = 1 - smooth(LIFT, LIFT + 0.6, t);
            if (fade > 0) band(p, 0, 0, lerp(30, 14, ease.outCubic(k)), 0.16, 1.5, (0.4 + 0.6 * k) * fade, new[] { C[3], C[5], C[6], WHITE }, (g) => sin(g) >= 0);
            if (t < FLASH)
            {
                double fr = Math.Floor(t * 24);
                foreach (var (x, y) in edge) if (rand(x, y, fr) < 0.25 + 0.7 * k) p.px(x, y, k > 0.7 && rand(x, y, fr, 1) < 0.5 ? WHITE : C[5]);
                p.glow(0, -20, 26, C[4], 0.4 * k);
            }
            foreach (var b in bits)
            {
                if (b.free || t < FLASH) continue;
                double a = t - FLASH;
                bool scan = ((((int)(b.y + Math.Floor(t * 40)) % 4) + 4) % 4) == 0;
                int c = a < 0.07 ? WHITE : a < 0.16 ? C[6] : b.rim ? C[6] : mix(b.c, scan ? C[6] : C[5], scan ? 0.6 : 0.45);
                p.px(b.x, b.y, b.tr - t < 0.06 ? WHITE : c);
            }
            foreach (var b in bits)
            {
                if (!b.free) continue;
                double sp = Math.Abs(b.vy), L = Math.Min(8, sp * 0.02), u = clamp((b.y - TOP) / (b.y0 - TOP));
                int head = u > 0.75 ? WHITE : u > 0.4 ? C[6] : C[5];
                if (L >= 1 && b.j < 0.33) p.line(b.x, b.y, b.x - b.vx * 0.01, b.y + L, colorFn((double s) => s < 0.25 ? head : s < 0.6 ? C[5] : C[3]));
                else if (b.j < 0.75 || u > 0.6) p.px(b.x, b.y, b.j > 0.9 ? WHITE : head);
            }
            if (t >= FLASH && t < FLASH + 0.12) sparkle(p, 0, -20, 10 * (1 - (t - FLASH) / 0.12), C[6], C[5], 0.6);
            ps.draw(p, "front");
            lights.draw(p);
        }
    }
}
