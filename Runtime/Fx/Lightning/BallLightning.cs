// The layered ball, its tapering wake and the zap to the floor with stars where it lands follow Sprite Fusion's
// open-source energy orb and bolt (https://www.spritefusion.com/pixel-art-vfx/energy),
// MIT License, Copyright (c) 2026 Hugo Duprez.
// port-of: src/fx/lightning/ball-lightning.js@4c7331701d630b3d58746c470764cc60c4459a03
using System;
using System.Collections.Generic;
using static PixelFx.Px;
using static PixelFx.Effects.LightningLib;

namespace PixelFx.Effects
{
    public sealed class BallLightning : Effect
    {
        public const string ID = "lightning/ball-lightning";

        private static readonly Meta META = new Meta
        {
            name = "Ball lightning",
            desc = "A crackling ball of plasma drifts on a wandering loop, spitting arcs off its skin and leaving a wake of fading motes, and zaps the floor when it dips low.",
            tags = new[] { "lightning", "electric", "plasma", "orb", "wisp", "ambient", "loop" },
            size = new double[] { 136, 104 },
            origin = new double[] { 68, 92 },
            duration = 4,
            loop = true,
            fps = 30,
            bg = "ground",
            options = new Opts { ["palette"] = VOLT, ["sparks"] = PLASMA, ["seed"] = 9.0 },
        };

        public override Meta meta => META;

        // JS: const P = 4 (the period)
        private const double FPS = 30, PER = 4, ZAP = 62;
        private const int N = 120;
        private static readonly double[] ZAPK = { 1, 0.6, 0.9, 0.4 };

        // where the ball is: a closed, wandering path that dips toward the floor once a loop
        private static (double x, double y) at(double t)
        {
            var a = (t / PER) * TAU;
            return (38 * sin(a) + 9 * sin(2 * a + 1), -42 + 13 * sin(2 * a + 0.4) + 6 * sin(3 * a + 0.5));
        }

        public override void draw(Painter p, double t, Opts o)
        {
            var C = fit(o.colors("palette"), 8);
            var S = o.colors("sparks");
            var seed = o.num("seed");
            var f = (int)(Math.Floor(t * FPS + 1e-6) % N);
            var r = rng(seed, 1, f);
            var (x, y) = at(t);
            // light under the ball on the floor, stronger as it comes low
            p.glow(x, -2, 30, C[3], 0.12 + 0.3 * clamp((y + 60) / 40));
            // the wake: where it has been, shrinking and cooling, and motes shed along it, drifting and dying
            for (var i = 14; i >= 1; i--)
            {
                var (wx, wy) = at(t - i * 0.034);
                double u = i / 14.0, rr = 3 * (1 - u) + 0.3;
                if (u > 0.6 && (i + f) % 2 != 0) continue;
                p.circle(wx, wy, rr + 0.8, u < 0.35 ? C[3] : C[2]);
                p.circle(wx, wy, rr, u < 0.35 ? C[6] : u < 0.7 ? C[5] : C[4]);
                p.glow(wx, wy, 7 * (1 - u) + 3, C[4], 0.25 * (1 - u));
            }
            cycle(t, PER, 40, seed + 5, g => g.range(0.5, 1), (age, life, q, _) =>
            {
                var born = t - age;
                var (bx, by) = at(born);
                double k = 1 - age / life, a = q.range(0, TAU), sp = q.range(4, 14);
                double mx = bx + cos(a) * sp * age + q.range(-3, 3), my = by + sin(a) * sp * age + 6 * age + q.range(-3, 3);
                if (k > 0.25 || f % 2 != 0) p.px(mx, my, k > 0.6 ? C[6] : k > 0.3 ? C[4] : C[3]);
                p.glow(mx, my, 3, C[4], 0.3 * k);
            });
            // the ball: a churning skin with hot spots rolling round it, a white heart, corona bristling off it
            var R0 = 5.2 + 0.6 * sin(t * 9) + 0.4 * r.range(-1, 1);
            p.circle(x, y, R0 + 1.3, C[2]);
            p.circle(x, y, R0, C[4]);
            p.circle(x - 0.4, y - 0.4, R0 * 0.72, C[5]);
            for (var i = 0; i < 3; i++)
            {
                double a = t * (5 + i * 2.3) + i * 2.1, d = R0 * 0.6;
                p.circle(x + cos(a) * d, y + sin(a) * d * 0.8, 1.2, i != 0 ? C[6] : WHITE);
            }
            p.circle(x - 0.6, y - 0.6, R0 * 0.32, WHITE);
            for (var i = 0; i < 8; i++)
            {
                if (r.next() < 0.35) continue;
                double a = (i / 8.0) * TAU + t * 2 + r.range(-0.2, 0.2), l = r.range(1.5, 4);
                p.line(x + cos(a) * (R0 + 1), y + sin(a) * (R0 + 1), x + cos(a) * (R0 + 1 + l), y + sin(a) * (R0 + 1 + l), i % 2 != 0 ? C[5] : C[4]);
            }
            p.glow(x, y, 30, C[4], 0.3);
            p.glow(x, y, 9, C[6], 0.1);
            // arcs spat off its skin, re-struck every frame
            for (var i = 0; i < 2 + (r.next() < 0.4 ? 1 : 0); i++)
            {
                double a = r.range(0, TAU), l = r.range(5, 11), x0 = x + cos(a) * (R0 + 1), y0 = y + sin(a) * (R0 + 1), b = a + r.range(-0.7, 0.7);
                crackle(p, zigzag(r, x0, y0, x0 + cos(b) * l, y0 + sin(b) * l, 0.4, 0.3), r.range(0.4, 0.7), C, 0.25);
            }
            // once a loop, low over the floor, it zaps down: a bolt, the floor lit, sparks kicked up
            var za = f - (int)ZAP;
            var zx = at(ZAP / FPS).x;
            var gx = zx + rng(seed, 3).range(-10, 10);
            if (za >= 0 && za < 4)
            {
                var k = ZAPK[za];
                stroke(p, zigzag(rng(seed, 4, f), x, y + R0, gx, 0, 0.28, 0.4), k, C, 0.7, new StrokeOpts { hero = za == 0 });
                p.circle(gx, -1, 2.5 * k + 1, C[5]);
                p.px(gx, -1, WHITE);
                p.glow(gx, -4, 34, C[4], 0.6 * k);
            }
            var sa = (((t - ZAP / FPS) % PER) + PER) % PER;
            for (var j = 0; j < 14; j++)
            {
                var q = rng(seed, 7, j);
                var life = q.range(0.25, 0.55);
                if (sa >= life) continue;
                double a = -Math.PI / 2 + q.range(-1.3, 1.3), sp = q.range(50, 170);
                var (sx, sy, vx, vy) = flight(gx, -1, cos(a) * sp, sin(a) * sp, sa, floor: 0);
                spark(p, sx, sy, vx, vy, 1 - sa / life, S);
            }
        }
    }
}
