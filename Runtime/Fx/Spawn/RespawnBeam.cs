// The beam's slam, strands, rings and the sparks thrown along the floor are adapted from Sprite Fusion's
// open-source holy-light (https://www.spritefusion.com/pixel-art-vfx/holy-light), MIT License, Copyright (c) 2026 Hugo Duprez.
// port-of: src/fx/spawn/respawn-beam.js@038aa83e07da2aa3f1b801a9f2682307f2c73998
using System;
using System.Collections.Generic;
using static PixelFx.Px;
using static PixelFx.Effects.SpawnLib;

namespace PixelFx.Effects
{
    public sealed class RespawnBeam : Effect
    {
        public const string ID = "spawn/respawn-beam";

        private static readonly Meta META = new Meta
        {
            name = "Respawn beam",
            desc = "A guide line drops, a pillar of light slams onto the spot, and a scan bar climbs from the feet writing the character back in row by row, white-hot lines cooling to its colors.",
            tags = new[] { "spawn", "respawn", "beam", "teleport", "scanline", "light", "one-shot" },
            size = new double[] { 128, 150 },
            origin = new double[] { 64, 136 },
            duration = 2.5,
            loop = false,
            fps = 30,
            bg = "ground",
            actor = 2,
            options = new Opts
            {
                ["palette"] = new[] { "#061e1b", "#0c3e36", "#136a5a", "#1f9c80", "#45d1a8", "#a8f5d8", "#ffffff" },
                ["width"] = 15.0,
                ["seed"] = 12.0,
            },
        };

        public override Meta meta => META;

        private static readonly Pose SET = Pose.of("turn", 1, "crouch", 4, "fx", -9, "fy", -14, "bx", 10, "by", -14, "ffx", -3, "fbx", 4);
        private static readonly Act ACT = new Act
        {
            onBody = true,
            follow = 0,
            poses = new List<Key>
            {
                new Key(0, SET),
                new Key(1.4, SET),
                new Key(1.72, Pose.of("turn", 1.15, "crouch", -1, "fx", -13, "fy", -36, "bx", 14, "by", -36, "hy", -1, "ffx", -3, "fbx", 4)),
                new Key(2.1, READY),
                new Key(2.5, READY),
            },
        };

        public override Act act => ACT;

        private const double SLAM = 0.32, WRITE0 = SLAM + 0.08, WRITE = 0.95, DONE = WRITE0 + WRITE, LIFT = DONE + 0.12, DROP = 0.07;
        private const int TOPY = -136;

        public override double actorAlpha(double t, Opts o) => t < DONE + 0.04 ? 0 : 1;

        private sealed class Strand
        {
            public double o, f, w;
        }

        private int[] C;
        private double BW, H, top, t;
        private bool slammed, finished;
        private Rng R;
        private SpawnBody body;
        private List<RimCell> rim;
        private Particles ps;
        private Lights lights;
        private List<Strand> strands;

        private double scanY(double t) => -ease.inOutSine(clamp((t - WRITE0) / WRITE)) * (H + 2);
        private double rowT(int my) => WRITE0 + (WRITE * Math.Acos(1 - 2 * clamp((H - my) / (H + 2)))) / PI;
        private double width(double t) => t < SLAM - DROP ? 0 : t < SLAM ? BW * 0.6 : t < LIFT ? BW * (1 + 0.4 * Math.Exp(-(t - SLAM) * 10)) * (0.92 + 0.08 * sin(t * 40)) : BW * (1 - ease.outCubic(clamp((t - LIFT) / 0.3)));
        private static double bottom(double t) => t < LIFT ? 0 : -150 * ease.inCubic(clamp((t - LIFT) / 0.4));

        public override void create(Opts o)
        {
            C = fit(o.colors("palette"), 7);
            R = new Rng(o.num("seed", 12));
            BW = o.num("width", 15);
            body = bodyOf(o.as_<Actor>("actor"), C);
            rim = rimOf(body);
            top = body.y;
            H = body.h;
            ps = new Particles(new ParticlesOpts { rng = R, ground = _ => 0, sparks = new[] { WHITE, C[5], C[4], C[3] } });
            lights = new Lights();
            strands = new List<Strand>(6);
            for (var i = 0; i < 6; i++) strands.Add(new Strand { o = rand(i, 1) * 1.6 - 0.8, f = 1 + rand(i, 2) * 3, w = rand(i, 3) });
            t = 0; slammed = false; finished = false;
        }

        public override void update(double dt, Opts o)
        {
            t += dt;
            if (t < SLAM && R.chance(0.5))
            {
                double s = R.sign(), D = R.range(18, 40), T = R.range(0.15, 0.25), v = (D * 3) / (Math.Exp(3 * T) - 1);
                ps.spawn(P.STREAK, s * D, -R.range(0, 3), -s * v, 0, T, R.chance(0.5) ? C[5] : C[4]);
            }
            if (!slammed && t >= SLAM)
            {
                slammed = true;
                lights.add(0, -28, 64, C[4], 1, 0.5);
                lights.add(0, -52, 80, C[5], 1.1, 0.4);
                lights.add(0, -9, 24, WHITE, 0.9, 0.12);
                for (var i = 0; i < 40; i++)
                {
                    double s = R.sign(), sp = R.range(60, 135);
                    ps.spawn(P.SPARK, s * R.range(0, 6), -1, s * sp, -R.range(20, 140), R.range(0.25, 0.7));
                }
                for (var i = 0; i < 12; i++) ps.spawn(P.STAR, R.range(-BW, BW), -R.range(2, 40), R.range(-20, 20), -R.range(20, 70), R.range(0.5, 1), R.pick(new[] { WHITE, C[5] }), R.range(0.8, 1.8));
                for (var i = 0; i < 8; i++)
                {
                    double s = R.sign();
                    ps.spawn(P.DUST, s * R.range(4, 10), -1, s * R.range(30, 80), -R.range(3, 10), R.range(0.4, 0.7), C[2], R.range(1.5, 3));
                }
            }
            if (t > WRITE0 && t < DONE && R.chance(0.45))
            {
                double y = scanY(t), s = R.sign();
                ps.spawn(P.SPARK, s * R.range(6, 11), y, s * R.range(40, 140), R.range(-60, 10), R.range(0.15, 0.35));
            }
            if (t > SLAM && t < LIFT + 0.2 && R.chance(0.6))
                ps.spawn(P.STAR, R.range(-1.3, 1.3) * BW, -R.range(0, 90), R.range(-6, 6), -R.range(30, 90), R.range(0.4, 0.9), R.pick(new[] { WHITE, C[5], C[5], C[4] }), R.chance(0.3) ? R.range(1, 1.8) : 0.6);
            if (!finished && t >= DONE)
            {
                finished = true;
                lights.add(0, top + H / 2, 40, C[5], 0.7, 0.3);
                for (var i = 0; i < 14; i++)
                {
                    var c = R.pick(rim);
                    ps.spawn(P.STAR, c.x, c.y, R.range(-25, 25), -R.range(10, 50), R.range(0.4, 0.9), R.pick(new[] { WHITE, C[5] }), R.range(0.8, 1.8));
                }
            }
            ps.update(dt);
            lights.update(dt);
        }

        public override void drawBack(Painter p, double _t, Opts o)
        {
            double w = width(t), b = bottom(t);
            if (t < SLAM)
            {
                double k = smooth(0, SLAM * 0.7, t) * (1 - smooth(SLAM - DROP, SLAM, t) * 0.5);
                for (var y = TOPY; y < -1; y += 2) p.dot(0, y + (((int)(t * 60)) % 2), C[5], k * (0.35 + 0.65 * ((double)(y - TOPY) / -TOPY)));
                band(p, 0, 0, 10 - 4 * k, 0.2, 1, k, C, (g) => sin(g) < 0);
                p.glow(0, -2, 16, C[4], 0.4 * k);
            }
            if (w <= 0.2) return;
            double yEnd = t < SLAM ? TOPY + (-1 - TOPY) * ease.inCubic(clamp((t - SLAM + DROP) / DROP)) : -1 + b;
            double writing = smooth(WRITE0 - 0.05, WRITE0 + 0.1, t) * (1 - smooth(DONE, LIFT, t)), fill = 0.2 - 0.1 * writing;
            int fr = (int)(t * 30);
            for (var y = TOPY; y <= yEnd; y++)
            {
                for (var x = (int)Math.Floor(-w); x <= Math.Ceiling(w); x++)
                {
                    double q = Math.Abs((x + 0.5) / w);
                    if (q > 1) continue;
                    if (q > 0.86) { p.dot(x, y, q > 0.94 && rand(x, y, fr) < 0.7 ? WHITE : C[5], 1); continue; }
                    double core = 1 - smooth(SLAM + 0.06, WRITE0 + 0.08, t);
                    if (q < 0.7 * core)
                    {
                        bool hot = q < 0.35 * core;
                        foreach (var s in strands) if (Math.Abs((x + 0.5) / w - s.o * 0.6 - 0.05 * sin(t * s.f * 3 + y * 0.05)) < 0.04) hot = false;
                        p.px(x, y, hot ? WHITE : q < 0.5 * core ? C[6] : C[5]);
                        continue;
                    }
                    double a = fill * (1.2 - q);
                    int c = C[4];
                    foreach (var s in strands) if (Math.Abs((x + 0.5) / w - s.o - 0.06 * sin(t * s.f + s.o * 7)) < 0.045 + 0.03 * s.w) { a = 0.55 - 0.25 * writing; c = C[5]; }
                    p.blend(x, y, c, a);
                }
            }
            if (yEnd > TOPY + 24)
                foreach (var s in new[] { -1, 1 }) p.glowLine(s * w, TOPY + 24, s * w, yEnd, 6, C[4], 0.3);
            p.glow(0, -5, w * 1.5 + 6, C[5], 0.45);
        }

        public override void draw(Painter p, double _t, Opts o)
        {
            double w = width(t), sk = (t - SLAM) / 0.45;
            if (sk > 0 && sk < 1)
            {
                double rx = 14 + 18 * ease.outCubic(sk), ry = 3 + 1.5 * sk;
                p.ellipse(0, 0.5, rx, ry, colorFn((double d) => d < 0.4 ? WHITE : d < 0.7 ? C[6] : C[5]), alphaFn((double d) => (1 - sk) * 1.4 * (1 - d * d)));
                p.glow(0, -2, rx * 1.3, C[5], 0.5 * (1 - sk));
            }
            for (var i = 0; i < 2; i++)
            {
                double k = (t - SLAM - 0.08 * i) / 0.5;
                if (k > 0 && k < 1) band(p, 0, 0, 8 + (i != 0 ? 22 : 34) * ease.outCubic(k), 0.2, Math.Max(1, 3 * (1 - k)), 1.15 - k, C, _ => true, k < 0.15);
            }
            if (t >= WRITE0 && t < DONE + 0.05)
            {
                double sy = scanY(t), fr = Math.Floor(t * 30);
                foreach (var b in body.list)
                {
                    double t0 = rowT(b.my), age = t - t0;
                    if (age < 0) continue;
                    int glitch = age < 0.12 && rand(b.my, fr, 9) < 0.3 ? (rand(b.my, fr, 4) < 0.5 ? -2 : 2) : 0;
                    int c = age < 0.05 ? WHITE : age < 0.14 ? C[5] : age < 0.3 ? mix(b.c, C[5], 0.5 * (1 - (age - 0.14) / 0.16)) : b.c;
                    p.px(b.x + glitch, b.y, b.edge && age < 0.3 ? C[6] : c);
                }
                if (t < DONE)
                {
                    p.line(-w - 2, sy, w + 2, sy, colorFn((double u) => Math.Abs(u - 0.5) < 0.35 ? WHITE : C[5]));
                    p.line(-w, sy + 1, w, sy + 1, C[4], 0.6);
                    p.glowLine(-w, sy, w, sy, 6, C[5], 0.6);
                }
            }
            double fk = (t - DONE) / 0.25;
            if (fk > 0 && fk < 1)
            {
                foreach (var c in rim) p.dot(c.x, c.y, fk < 0.4 ? WHITE : C[5], 1.2 - fk);
                sparkle(p, 6, top + 6, round(6 * (1 - fk)), WHITE, C[5], 0.5);
            }
            if (w > 0.2)
            {
                if (t >= SLAM && t - SLAM < 0.1) p.glow(0, -30, 56, WHITE, 0.6 * (1 - (t - SLAM) / 0.1));
            }
            ps.draw(p);
            lights.draw(p);
        }
    }
}
