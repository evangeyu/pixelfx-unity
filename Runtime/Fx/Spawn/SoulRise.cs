// The pale ghost of the body and the motes it sheds follow Sprite Fusion's open-source movement and heal
// (https://www.spritefusion.com/pixel-art-vfx/movement), MIT License, Copyright (c) 2026 Hugo Duprez.
// port-of: src/fx/spawn/soul-rise.js@9521e7525defda730f201405173d38754923cd41
using System;
using System.Collections.Generic;
using static PixelFx.Px;
using static PixelFx.Effects.SpawnLib;

namespace PixelFx.Effects
{
    public sealed class SoulRise : Effect
    {
        public const string ID = "spawn/soul-rise";

        private static readonly Meta META = new Meta
        {
            name = "Soul rise",
            desc = "The body's outline flares and dims, then a pale glowing copy of it lifts out, stretching as its legs melt into a rippling wisp, shedding motes until it thins into light.",
            tags = new[] { "spawn", "death", "soul", "ghost", "spirit", "rise", "light", "one-shot" },
            size = new double[] { 96, 140 },
            origin = new double[] { 48, 126 },
            duration = 3.2,
            loop = false,
            fps = 30,
            bg = "ground",
            actor = 2,
            options = new Opts
            {
                ["palette"] = new[] { "#101a33", "#1f3563", "#35609e", "#5c96d4", "#94c8f0", "#d2f0ff", "#ffffff" },
                ["height"] = 50.0,
                ["seed"] = 27.0,
            },
        };

        public override Meta meta => META;

        private static readonly Pose SLUMP = Pose.of("crouch", 8, "lean", 6, "hy", 2, "fx", 7, "fy", -9, "bx", 11, "by", -9, "ffx", 9, "fbx", -8);
        private static readonly Act ACT = new Act
        {
            onBody = true,
            follow = 0,
            poses = new List<Key>
            {
                new Key(-0.2, READY),
                new Key(0.3, Pose.of("turn", 1, "crouch", 2, "hy", -1, "fx", -10, "fy", -24, "bx", 11, "by", -24, "ffx", -3, "fbx", 4)),
                new Key(0.7, Pose.of("turn", 0.7, "crouch", 4, "lean", 3, "hy", 1, "fx", 2, "fy", -14, "bx", 8, "by", -14, "ffx", 4, "fbx", -3)),
                new Key(1.1, SLUMP),
                new Key(2.7, SLUMP),
                new Key(3.2, SLUMP.with(Pose.of("crouch", 7))),
            },
            dust = new List<Dust> { new Dust { t = 1.1, x = 0, n = 5 } },
        };

        public override Act act => ACT;

        private const double LEAVE = 0.35, TOP = 2.05, GONE = 2.55;
        private static readonly int SHADOW = hex("#0c0f1e");

        public override double actorAlpha(double t, Opts o) => 1;

        private int[] C;
        private double height, t;
        private int W, Hh, waist;
        private bool left;
        private Rng R;
        private SpawnBody body;
        private List<RimCell> rim;
        private sbyte[] toneAt;
        private Particles ps;
        private Lights lights;

        private double lift() => height * ease.inOutSine(clamp((t - LEAVE) / (TOP - LEAVE)));
        private double stretch() => 1 + 0.22 * ease.inOutSine(clamp((t - LEAVE) / (TOP - LEAVE)));
        private double sway(double row) => sin(t * 3 - row * 0.12) * 2.2 * smooth(LEAVE, LEAVE + 0.5, t);
        private double melt() => smooth(LEAVE + 0.1, LEAVE + 0.9, t);
        private double thin() => smooth(TOP - 0.25, GONE, t);

        private void ring(Painter p, bool near)
        {
            double k = (t - LEAVE) / 0.5;
            if (k > 0 && k < 1) band(p, 0, 0, 6 + 26 * ease.outCubic(k), 0.18, Math.Max(1, 3 * (1 - k)), 1.15 - k, C, (g) => (sin(g) >= 0) == near, k < 0.12);
        }

        public override void create(Opts o)
        {
            C = fit(o.colors("palette"), 7);
            height = o.num("height", 50);
            R = new Rng(o.num("seed", 27));
            body = bodyOf(o.as_<Actor>("actor"), C);
            rim = rimOf(body);
            W = body.w; Hh = body.h; waist = roundi(Hh * 0.6);
            toneAt = new sbyte[W * Hh];
            Array.Fill(toneAt, (sbyte)-1);
            foreach (var b in body.list)
                toneAt[b.my * W + b.mx] = (sbyte)(b.edge ? 6 : 3 + Math.Min(2, (int)Math.Floor(luma(b.c) * 3.6)));
            ps = new Particles(new ParticlesOpts { rng = R, ground = _ => 0, sparks = new[] { WHITE, C[5], C[4], C[3] } });
            lights = new Lights();
            t = 0; left = false;
        }

        public override void update(double dt, Opts o)
        {
            t += dt;
            if (!left && t >= LEAVE)
            {
                left = true;
                lights.add(0, -20, 50, C[4], 0.85, 0.55);
                lights.add(0, -20, 24, WHITE, 0.8, 0.12);
                for (var i = 0; i < 10; i++)
                {
                    var c = R.pick(rim);
                    ps.spawn(P.STAR, c.x, c.y, R.range(-20, 20), -R.range(20, 60), R.range(0.4, 0.8), R.pick(new[] { WHITE, C[5] }), R.range(0.8, 1.8));
                }
            }
            if (t > LEAVE && t < GONE)
            {
                double s = stretch(), y0 = body.y * s - lift(), th = thin();
                for (var n = 0; n < (th > 0 ? 3 : 1); n++)
                {
                    if (!R.chance(th > 0 ? 0.9 : 0.5)) continue;
                    var c = R.pick(rim);
                    int row = c.my;
                    if ((double)row / Hh < 1 - th * 1.1 - 0.05 && th > 0) continue;
                    double x = c.x * (1 - 0.12 * (s - 1) * 4) + sway(row), y = y0 + c.my * s;
                    double life = Math.Min(R.range(0.5, 1.1), Math.Min(META.duration - 0.1 - t, (y + 120) / 60));
                    if (life > 0.1) ps.spawn(R.chance(0.7) ? P.MOTE : P.STAR, x, y, R.range(-12, 12), -R.range(25, 60), life, R.pick(new[] { WHITE, C[5], C[5], C[4] }), R.range(0.5, 1));
                }
            }
            ps.update(dt);
            lights.update(dt);
        }

        public override void drawBack(Painter p, double _t, Opts o)
        {
            double k = smooth(0, LEAVE, t) * (1 - smooth(LEAVE + 0.4, TOP, t));
            if (k > 0) p.glow(0, -1, 26, C[4], 0.3 * k);
            ring(p, false);
        }

        public override void draw(Painter p, double _t, Opts o)
        {
            if (t < LEAVE + 0.3)
            {
                double k = t < LEAVE ? t / LEAVE : 1 - (t - LEAVE) / 0.3;
                double fr = Math.Floor(t * 30);
                foreach (var c in rim) if (rand(c.mx, c.my, fr) < 0.25 + 0.7 * k) p.px(c.x, c.y, k > 0.7 ? WHITE : C[5]);
                p.glow(0, -19, 26, C[4], 0.45 * k);
            }
            double dim = smooth(LEAVE, LEAVE + 0.6, t) * (1 - smooth(GONE, META.duration - 0.1, t));
            if (dim > 0) foreach (var b in body.list) p.blend(b.x, b.y, SHADOW, 0.45 * dim);
            ring(p, true);
            if (t < LEAVE || t > GONE + 0.1)
            {
                ps.draw(p);
                lights.draw(p);
                return;
            }
            double s = stretch(), L = lift(), m = melt(), th = thin(), top = body.y * s - L, sx = 1 - 0.12 * (s - 1) * 4;
            int tail = roundi(10 * m);
            double y1 = top + (Hh + tail) * s, fadeIn = clamp((t - LEAVE) / 0.15);
            for (var y = (int)Math.Floor(top); y <= Math.Ceiling(y1); y++)
            {
                int my = (int)Math.Floor((y + 0.5 - top) / s);
                if (my < 0) continue;
                double k = my >= waist ? (double)(my - waist + 1) / (Hh - waist + tail) : 0, narrow = 1 - k * m * 0.95;
                if (narrow <= 0.05) continue;
                double cx = sway(my) + sin(my * 0.7 - t * 8) * 2 * k * m, a = (my >= waist ? 1 - k * 0.45 : 1) * fadeIn;
                for (var x = (int)Math.Floor(cx - W / 2.0 - 4); x <= Math.Ceiling(cx + W / 2.0 + 4); x++)
                {
                    int mx = (int)Math.Floor((x + 0.5 - cx) / (sx * narrow) - body.x);
                    if (th > 0 && (double)my / (Hh + tail) > 1 - th * 1.25 + 0.25 * rand(mx, my, 5) - 0.1) continue;
                    int ti;
                    if (my < Hh)
                    {
                        if (mx < 0 || mx >= W) continue;
                        ti = toneAt[my * W + mx];
                        if (ti < 0) continue;
                    }
                    else
                    {
                        double w = (1 - (double)(my - Hh) / Math.Max(1, tail)) * 3.2 * m, d = Math.Abs(x + 0.5 - cx);
                        if (d > w) continue;
                        ti = d > w - 1 ? 5 : 4;
                    }
                    if (t < LEAVE + 0.07) p.px(x, y, ti >= 6 ? C[5] : WHITE);
                    else if (ti >= 5) p.dot(x, y, ti >= 6 ? WHITE : C[5], Math.Min(1, a * 1.3));
                    else p.blend(x, y, C[ti], a * 0.7);
                }
            }
            double cy = top + Hh * s * 0.45;
            p.glow(sway(10), cy, 30, C[4], 0.42 * fadeIn * (1 - th));
            p.glow(sway(10), cy - 6, 14, C[5], 0.3 * fadeIn * (1 - th));
            ps.draw(p);
            lights.draw(p);
        }
    }
}
