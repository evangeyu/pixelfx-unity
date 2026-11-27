// The tangent spark streaks are adapted from Sprite Fusion's open-source energy and impact effects
// (https://www.spritefusion.com/pixel-art-vfx/energy), MIT License, Copyright (c) 2026 Hugo Duprez.
// port-of: src/fx/projectiles/energy-disc.js@e46a4755323461d7918f479da876af02302291e4
using System;
using System.Collections.Generic;
using static PixelFx.Px;
using static PixelFx.Effects.ProjectilesLib;

namespace PixelFx.Effects
{
    public sealed class EnergyDisc : Effect
    {
        public const string ID = "projectiles/energy-disc";

        private static readonly Meta META = new Meta
        {
            name = "Energy disc",
            desc = "A sawblade of crackling energy spinning flat out as it flies: hooked teeth bright on their leading edges, a white hub, spiral arms churning, sparks flung off the teeth.",
            tags = new[] { "projectile", "disc", "saw", "energy", "sci-fi", "directional", "loop" },
            size = new double[] { 120, 52 },
            origin = new double[] { 92, 26 },
            duration = 0.5,
            loop = true,
            fps = 30,
            bg = "sky",
            options = new Opts { ["palette"] = new[] { "#0a0f2e", "#172a78", "#2550d0", "#3f8cff", "#7cc8ff", "#c8f0ff", "#ffffff" }, ["size"] = 9.0, ["teeth"] = 8.0, ["speed"] = 220.0, ["seed"] = 5.0 },
        };

        public override Meta meta => META;

        private static double frac(double x) => x - Math.Floor(x);

        public override void draw(Painter p, double t, Opts o)
        {
            var C = fit(o.colors("palette"), 7);
            double R = o.num("size"), N = o.num("teeth"), V = o.num("speed"), S = o.num("seed"), D = META.duration, left = -META.origin[0] + 2;
            double rot = (TAU * 3 * t) / D, seg = TAU / N;

            // speed lines peeling off the rim, top and bottom, stretching back and cooling
            beat(t, D, 8, S + 4, r => r.range(0.12, 0.22), (age, life, r, _) =>
            {
                var k = age / life;
                var side = r.chance(0.5) ? -1 : 1;
                double x0 = -2 - age * r.range(180, 260), len = r.range(8, 16) * (0.5 + k), y = side * (R + r.range(0.5, 3));
                if (x0 - len < left) return;
                p.line(x0, y, x0 - len, y, k < 0.35 ? C[5] : k < 0.7 ? C[4] : C[3], alphaFn(u => u < 0.65 ? 1 : (1 - u) / 0.35));
            });
            p.glowLine(-2, 0, -26, 0, 8, C[3], 0.35);

            // sparks flung off the tooth tips along the spin, then left behind in the air
            var SP = new[] { WHITE, C[5], C[4], C[3] };
            beat(t, D, 20, S, r => r.range(0.12, 0.3), (age, life, r, _) =>
            {
                var a = rot - r.range(0, TAU) * 0 + r.range(0, TAU);
                var tip = R + 3.5;
                double x0 = cos(a) * tip, y0 = sin(a) * tip, v = r.range(120, 230);
                var (x, y, vx, vy) = wake(x0, y0, -sin(a) * v, cos(a) * v, age, V * 0.6, 2.4, 60);
                if (x > left + 8 && Math.Abs(y) < 23) spark(p, x, y, vx, vy, 1 - age / life, SP, 0.45, 0.014, 7);
            });

            // the disc: a white hub in a dark collar, spiral arms of energy churning, a bright rim; past the rim, hooked teeth
            // that run white on their leading faces, and a dim blur ring where the teeth have just been
            p.shade(-R - 5, -R - 5, R + 5, R + 5, (x, y, out_) =>
            {
                double r = hypot(x, y), th = Math.Atan2(y, x);
                if (r > R + 4.6) return 0;
                if (r <= R)
                {
                    if (r < 1.8) return WHITE;
                    if (r < 2.9) return C[1];
                    if (r > R - 1.1) return C[5];
                    var arm = sin(3 * (th - rot * 0.5) - r * 0.85);
                    return arm > 0.65 ? C[5] : arm > 0.2 ? C[4] : arm > -0.3 ? C[3] : C[2];
                }
                double ph = frac((th - rot) / seg), h = 4.2 * pow(ph, 1.4);
                if (r - R < h) return ph > 0.86 ? WHITE : ph > 0.6 ? C[6] : ph > 0.35 ? C[5] : C[4];
                if (r - R < 1.6) return C[2];
                return 0;
            });
            // filaments of energy crackling from the hub to the rim, new every frame
            var fr = Math.Floor(t * 30 + 1e-6);
            for (var j = 0; j < 3; j++)
            {
                var g = rng(fr, j, S);
                var a0 = g.range(0, TAU);
                var pts = new List<double[]>();
                for (var i = 0; i <= 4; i++)
                {
                    double rr = 2.5 + ((R - 3) * i) / 4, a = a0 + i * 0.25 + (i != 0 ? g.range(-0.35, 0.35) : 0);
                    pts.Add(new[] { cos(a) * rr, sin(a) * rr });
                }
                p.polyline(pts, j != 0 ? C[6] : WHITE);
            }
            p.ring(0, 0, R + 0.5, 1, C[6]);
            // light: a soft pool, a hot hub, a glint riding the top of the rim
            p.glow(0, 0, 30, C[3], 0.4);
            p.glow(0, 0, 6, C[5], 0.35);
            p.glow(cos(rot) * R, sin(rot) * R, 5, C[6], 0.4);
        }
    }
}
