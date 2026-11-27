// The beads, drops, drying splats and crowns are
// adapted from Sprite Fusion's open-source blood (https://www.spritefusion.com/pixel-art-vfx/blood),
// MIT License, Copyright (c) 2026 Hugo Duprez.
// port-of: src/fx/status/bleeding.js@5c01160f6e1795dc12704834c34654d1644cef2f
using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using static PixelFx.Px;

namespace PixelFx.Effects
{
    public sealed class Bleeding : Effect
    {
        public const string ID = "status/bleeding";

        private static readonly Meta META = new Meta
        {
            name = "Bleeding",
            desc = "Bleeding out: beads swell at three wounds, run, let go and fall to spatter into a glossy pool that ripples; each heartbeat spurts a little and flashes the body red.",
            tags = new[] { "status", "bleed", "blood", "dot", "debuff", "wound", "loop" },
            size = new double[] { 60, 56 },
            origin = new double[] { 30, 46 },
            duration = 2.4,
            loop = true,
            fps = 30,
            bg = "ground",
            actor = 2,
            options = new Opts { ["palette"] = new[] { "#350711", "#5e0c1b", "#931327", "#c71e33", "#f2384a", "#ff8a7a" }, ["seed"] = 5.0 },
        };

        public override Meta meta => META;

        private static readonly Pose CLUTCH = Pose.of("turn", 0.7, "crouch", 3, "lean", 2, "fx", 2, "fy", -21, "bx", 8, "by", -14, "ffx", 3, "fbx", -3);
        private static readonly Pose BEAT_ = CLUTCH.with(Pose.of("crouch", 5, "lean", 4, "hy", 1));
        private static readonly Act ACT = new Act
        {
            onBody = true,
            poses = new List<Key>
            {
                new Key(0, BEAT_),
                new Key(0.18, CLUTCH),
                new Key(1.2, CLUTCH),
                new Key(1.2, BEAT_, "snap"),
                new Key(1.38, CLUTCH),
                new Key(2.4, CLUTCH),
                new Key(2.4, BEAT_, "snap"),
            },
        };

        public override Act act => ACT;

        private const double D = 2.4, BEAT = D / 2, G = 900;

        private struct Wound
        {
            public double x, y0, yb, phase;
            public int mx, drops, side;
        }

        [ThreadStatic] private static ConditionalWeakTable<Mask, Wound[]> _WOUNDS;
        private static ConditionalWeakTable<Mask, Wound[]> WOUNDS => _WOUNDS ??= new ConditionalWeakTable<Mask, Wound[]>();

        private static Wound[] wounds(Actor a)
        {
            if (WOUNDS.TryGetValue(a.mask, out var cached)) return cached;
            var S = StatusLib.shape(a);
            int H = S.h, W = S.w;
            Wound make((int mx, int my) pt, int drops, double phase)
            {
                int mx = pt.mx, my = pt.my, run = 1;
                while (run < 3 && S.on(mx, my + run + 1)) run++;
                return new Wound { x = a.x + mx + 0.5, mx = mx, y0 = a.y + my, yb = a.y + my + run + 1, drops = drops, phase = phase, side = mx < W / 2.0 ? -1 : 1 };
            }
            (int, int) edge(double q, int side)
            {
                int my = roundi(H * q);
                var (l, r) = S.rows[my];
                return (side < 0 ? l + 1 : r - 1, my);
            }
            (int, int)? frontMatch = null;
            foreach (var (fx, fy) in S.body)
                if (fy > H * 0.5 && fy < H * 0.62 && fx > W * 0.55 && fx < W * 0.75 && S.on(fx, fy + 3))
                {
                    frontMatch = (fx, fy);
                    break;
                }
            var front = frontMatch ?? edge(0.55, 1);
            var w = new[] { make(edge(0.57, -1), 3, 0), make(front, 2, 0.35), make(edge(0.6, 1), 2, 0.7) };
            WOUNDS.Add(a.mask, w);
            return w;
        }

        private static void drop(Painter p, int[] C, double x, double y, double v, int s)
        {
            double tail = Math.Min(5, v * 0.012);
            if (tail >= 1) p.line(x, y - tail, x, y - 1, s >= 2 ? C[3] : C[2]);
            if (s >= 2)
            {
                p.px(x, y, C[5]);
                p.px(x + 1, y, C[4]);
                p.px(x, y + 1, C[3]);
                p.px(x + 1, y + 1, C[2]);
            }
            else p.px(x, y, C[4]);
        }

        private static void splat(Painter p, int[] C, double x, double ground, double age, bool big, double seed)
        {
            double life = D * 0.85;
            if (age < 0 || age > life) return;
            double spread = smooth(0, 0.1, age), hw = (big ? 2.2 : 1.4) * (0.5 + 0.5 * spread), fade = 1 - smooth(life - 0.5, life, age);
            int dry = age < 0.35 ? 4 : age < 1 ? 3 : 2;
            int x0 = (int)Math.Floor(x - hw), x1 = (int)Math.Ceiling(x + hw);
            for (var xx = x0; xx <= x1; xx++) p.dot(xx, ground - 1, Math.Abs(xx + 0.5 - x) > hw * 0.75 ? C[dry - 1] : C[dry], fade);
            if (age < 0.3) p.px(x - 0.5, ground - 1, C[5]);
            if (age < 0.4)
            {
                int cnt = big ? 3 : 2;
                for (var j = 0; j < cnt; j++)
                {
                    double vx = (j % 2 != 0 ? 1 : -1) * (18 + 24 * rand(seed, j, 1)), vy = -(40 + 40 * rand(seed, j, 2)), tt = age;
                    double dx = vx * tt, dy = vy * tt + 0.5 * G * tt * tt;
                    if (dy <= 0) p.px(x + dx, ground - 1 + dy, j != 0 ? C[3] : C[4]);
                }
            }
        }

        public override void drawBack(Painter p, double t, Opts o)
        {
            var C = fit(o.colors("palette"), 6);
            var a = o.as_<Actor>("actor");
            var W = wounds(a);
            double px = (W[0].x + W[2].x) / 2 - 1, rx = 6.5, beat = exp(-((((t % BEAT) + BEAT) % BEAT) / 0.25));
            for (var x = (int)Math.Floor(px - rx - 1); x <= px + rx + 1; x++)
            {
                double q = Math.Abs(x + 0.5 - px) / rx;
                if (q > 1.1) continue;
                p.px(x, -1, q > 0.85 ? C[2] : C[1]);
                if (q < 0.8) p.px(x, 0, q < 0.5 ? C[1] : C[0]);
                if (q < 0.45) p.px(x, 1, C[0]);
            }
            p.px(px - 2, -1, C[4]);
            p.px(px - 1, -1, C[3]);
            p.px(px + 3, -1, C[3]);
            p.glow(px, -1, 8, C[3], 0.06 + 0.04 * beat);
        }

        public override void draw(Painter p, double t, Opts o)
        {
            var C = fit(o.colors("palette"), 6);
            var a = o.as_<Actor>("actor");
            var W = wounds(a);
            var S = StatusLib.shape(a);
            double ph = ((t % BEAT) + BEAT) % BEAT, hurt = Math.Max(0, 1 - ph / 0.12);
            if (hurt > 0) foreach (var (mx, my) in S.body) p.blend(a.x + mx, a.y + my, C[4], 0.26 * hurt);
            foreach (var w in W)
            {
                p.px(w.x, w.y0 - 1, C[1]);
                p.px(w.x - w.side, w.y0 - 1, C[0]);
                p.px(w.x - w.side, w.y0, C[2]);
                for (double y = w.y0; y < w.yb; y++) p.px(w.x, y, y == w.y0 ? C[4] : y >= w.yb - 1 ? C[3] : C[2]);
                double period = D / w.drops;
                for (var k = 0; k < w.drops; k++)
                {
                    double born = w.phase * period + k * period, age = (((t - born) % D) + D) % D, swell = period * 0.62;
                    bool big = (k + w.mx) % 2 == 0;
                    double fallH = Math.Max(1, -1 - w.yb), fall = Math.Sqrt((2 * fallH) / G), ground = 0;
                    if (age < swell)
                    {
                        double u = age / swell;
                        int len = u < 0.35 ? 1 : u < 0.75 ? 2 : 3;
                        for (var j = 0; j < len; j++) p.px(w.x, w.yb + j, j == len - 1 ? C[2] : C[3]);
                        if (len == 3) p.px(w.x - 1, w.yb + 2, C[1]);
                        p.px(w.x, w.yb + len - 2, u > 0.5 ? C[5] : C[4]);
                    }
                    else if (age < swell + fall)
                    {
                        double f = age - swell, y = w.yb + 2 + 0.5 * G * f * f;
                        drop(p, C, w.x, y, G * f, big ? 2 : 1);
                    }
                    else splat(p, C, w.x, ground, age - swell - fall, big, w.mx * 31 + k);
                }
            }
            var w0 = W[0];
            if (ph < 0.5)
                for (var j = 0; j < 7; j++)
                {
                    double vx = w0.side * (18 + 42 * rand(j, 7)), vy = -(15 + 50 * rand(j, 8)), tt = ph - j * 0.012;
                    if (tt <= 0) continue;
                    double x = w0.x + StatusLib.travel(vx, 0, 1.2, tt), y = w0.y0 + StatusLib.travel(vy, G * 0.8, 0.6, tt);
                    double x2 = w0.x + StatusLib.travel(vx, 0, 1.2, tt - 0.02), y2 = w0.y0 + StatusLib.travel(vy, G * 0.8, 0.6, tt - 0.02);
                    if (y >= -1) continue;
                    p.line(x2, y2, x, y, j % 3 != 0 ? C[3] : C[2]);
                    p.px(x, y, j % 2 != 0 ? C[5] : C[4]);
                }
            p.glow(w0.x, w0.y0, 6, C[4], 0.25 * hurt);
        }
    }
}
