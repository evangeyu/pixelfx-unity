// The arc's re-struck bowed shape, its halo-body-core inking, its flicker and the nodes where it roots follow
// Sprite Fusion's open-source lightning (https://www.spritefusion.com/pixel-art-vfx/lightning),
// MIT License, Copyright (c) 2026 Hugo Duprez.
// port-of: src/fx/lightning/spark-arc.js@d63414f17b7ff830758cec32cd3334a14989dd1b
using System;
using System.Collections.Generic;
using static PixelFx.Px;
using static PixelFx.Effects.LightningLib;

namespace PixelFx.Effects
{
    public sealed class SparkArc : Effect
    {
        public const string ID = "lightning/spark-arc";

        private static readonly Meta META = new Meta
        {
            name = "Spark arc",
            desc = "A climbing arc between two rods: it strikes white at their narrow foot, climbs on rising heat as it stretches and bows, sputters and snaps at the top, then strikes again.",
            tags = new[] { "lightning", "electric", "arc", "jacobs-ladder", "machine", "prop", "loop" },
            size = new double[] { 124, 120 },
            origin = new double[] { 62, 108 },
            duration = 2,
            loop = true,
            fps = 30,
            bg = "ground",
            options = new Opts { ["palette"] = VOLT, ["sparks"] = PLASMA, ["seed"] = 2.0 },
        };

        public override Meta meta => META;

        // JS: const P = 2 (the period)
        private const double FPS = 30, PER = 2, SNAP = 1.42, H = 58;
        private const int N = 60;
        private static readonly int[] STEEL = { hex("#151823"), hex("#262c3b"), hex("#3d4558"), hex("#5f6a82"), hex("#8f9bb2"), hex("#d2daea") };
        private static readonly int[] CERAMIC = { hex("#4b4458"), hex("#857d96"), hex("#c9c1d6"), hex("#efe9f6") };
        private static readonly int ASH = hex("#6a6478");
        private static readonly int[] SIDES = { -1, 1 };
        private static readonly double[][] DRIPS = { new double[] { 0, 0.45 }, new double[] { 1, 0.8 }, new double[] { 2, 1.15 } };

        // the rods: a V from the insulators up; where the arc roots at height h above the gap
        private static (double x, double y) rodAt(double s, double h) => (s * (4.5 + (h / 60) * 19.5), -9 - h);
        private static double height(double t) => 1.5 + H * pow(clamp(t / SNAP), 1.35);

        public override void draw(Painter p, double t, Opts o)
        {
            var C = fit(o.colors("palette"), 8);
            var S = o.colors("sparks");
            var seed = o.num("seed");
            var f = (int)(Math.Floor(t * FPS + 1e-6) % N);
            var r = rng(seed, 1, f);
            var climbing = t < SNAP;
            double h = height(t), u = clamp(t / SNAP), a = t - SNAP;
            // the floor and the stand: a pool of cold light while it burns, a plate, two ribbed insulators
            p.glow(0, -14, 50, C[3], climbing ? 0.2 + 0.15 * (1 - u) : 0.06);
            p.rect(-18, -3, 36, 3, STEEL[1]);
            p.line(-18, -3, 17, -3, STEEL[3]);
            foreach (var s in SIDES)
                for (var y = -9; y < -3; y++)
                {
                    var rib = (y & 1) == 0;
                    for (var x = 2; x <= 6; x++) p.px(s * x - (s < 0 ? 1 : 0), y, rib ? CERAMIC[x < 4 ? 3 : x < 6 ? 2 : 1] : CERAMIC[x < 5 ? 1 : 0]);
                }
            // the rods: steel, a lit edge, glowing where the arc has passed and cooling behind it
            foreach (var s in SIDES)
            {
                for (double hh = 0; hh <= 60; hh += 0.5)
                {
                    // when the arc passed this point; not yet this time round, it is still cooling from the last
                    var (x, y) = rodAt(s, hh);
                    var tp = SNAP * pow(clamp((hh - 1.5) / H), 1 / 1.35);
                    var age = t >= tp ? t - tp : t - tp + PER;
                    var hot = hh > H + 2 ? 0 : exp(-age / 0.26);
                    var c = heat(hot * 1.05 - 0.12);
                    p.px(x, y, c != 0 ? c : (s < 0 ? STEEL[4] : STEEL[3]));
                    int edge;
                    if (c != 0 && hot > 0.35)
                    {
                        var h2 = heat(hot * 0.6);
                        edge = h2 != 0 ? h2 : STEEL[2];
                    }
                    else edge = s < 0 ? STEEL[2] : STEEL[1];
                    p.px(x + s, y, edge);
                    if (hot > 0.3 && ((int)round(hh * 2) & 3) == 0) p.glow(x, y, 5, c != 0 ? c : C[4], 0.25 * hot);
                }
                var (tx, ty) = rodAt(s, 60);
                p.circle(tx + s * 0.5, ty, 1.6, STEEL[4]);
                p.px(tx + s * 0.5 - 0.5, ty - 1, STEEL[5]);
            }
            // the arc: struck white at the foot, flickering as it climbs and stretches, sputtering at the top
            if (climbing)
            {
                var (xl, yl) = rodAt(-1, h);
                var (xr, yr) = rodAt(1, h);
                double k0 = t < 1 / FPS ? 1 : 1 - 0.22 * u, sput = u > 0.88 && r.next() < 0.25 ? 0.4 : 1;
                double k = k0 * sput * (0.82 + 0.18 * r.next()), bow = -(1.5 + 13 * u * u) * (0.8 + 0.4 * r.next());
                stroke(p, bowed(r, xl, yl, xr, yr, bow, 0.18 + 0.12 * u, 0.12 + 0.25 * u), k, C, t < 1 / FPS ? 0.95 : 0.8, new StrokeOpts { hero = t < 1 / FPS, light = 0.7 });
                p.glowLine(xl, yl + bow * 0.5, xr, yr + bow * 0.5, 12, C[4], 0.22 * k);
                foreach (var (x, y) in new[] { (xl, yl), (xr, yr) })
                {
                    p.circle(x, y, 1.8 + 0.6 * k, C[5]);
                    p.px(x, y, WHITE);
                    p.glow(x, y, 12, C[5], 0.55 * k);
                }
                if (t < 0.1) p.glow(0, -11, 26, C[6], 0.45 * (1 - t / 0.1));
            }
            else if (a < 2 / FPS)
            {
                // the snap: two stubs left clinging to the rods, a flash where it broke
                var (xl, yl) = rodAt(-1, H + 1.5);
                var (xr, yr) = rodAt(1, H + 1.5);
                foreach (var (x0, y0, s) in new[] { (xl, yl, 1.0), (xr, yr, -1.0) }) crackle(p, zigzag(r, x0, y0, x0 + s * r.range(5, 9), y0 - r.range(2, 6), 0.4, 0.3), 0.7, C, 0.4);
                p.glow(0, yl - 8, 30, C[4], 0.5);
            }
            else if (t > PER - 0.16)
            {
                // anticipation: little sparks jump the narrow gap before it strikes again
                if (r.next() < 0.7) crackle(p, zigzag(r, -4.5, -10.5 - r.range(0, 2), 4.5, -10.5 - r.range(0, 2), 0.5, 0), 0.4 + 0.3 * r.next(), C, 0.35);
            }
            // ozone and smoke rise off the arc while it climbs, and from where it snapped
            for (var j = 0; j < 3; j++)
            {
                double born = ((j + 1) / 3.2) * SNAP, age = (((t - born) % PER) + PER) % PER, life = 1;
                if (age >= life) continue;
                var y0 = -9 - height(born) - 6;
                puff(p, (j % 2 != 0 ? 3 : -3) + sin(age * 3 + j) * 2, y0 - age * 20, 1.8 + j * 0.3, age / life, mix(ASH, C[5], 0.3));
            }
            // sparks: thrown from the roots as it strikes, sprayed up where it snaps, molten drips off the rods
            void burst(double t0, int n, double salt, Func<Rng, int, double[]> from)
            {
                var age = (((t - t0) % PER) + PER) % PER;
                for (var j = 0; j < n; j++)
                {
                    var q = rng(seed, salt, j);
                    var life = q.range(0.25, 0.6);
                    if (age >= life) continue;
                    var fr = from(q, j);
                    double x0 = fr[0], y0 = fr[1], a0 = fr[2], spread = fr[3], sp0 = fr[4], sp1 = fr[5], ang = a0 + q.range(-spread, spread), sp = q.range(sp0, sp1);
                    var (x, y, vx, vy) = flight(x0, y0, cos(ang) * sp, sin(ang) * sp, age, floor: 0);
                    spark(p, x, y, vx, vy, 1 - age / life, S);
                }
            }
            burst(0, 12, 11, (q, j) =>
            {
                var (rx, ry) = rodAt(j % 2 != 0 ? 1 : -1, 1.5);
                return new[] { rx, ry, -Math.PI / 2 + (j % 2 != 0 ? 0.6 : -0.6), 1, 60, 170 };
            });
            burst(SNAP, 14, 12, (q, j) => new[] { rodAt(1, H).x * q.range(-0.8, 0.8), -9 - H - 6, -Math.PI / 2, 1.3, 50, 160 });
            foreach (var kt in DRIPS)
            {
                var tt = kt[1];
                burst(tt, 2, 20 + kt[0], (q, j) =>
                {
                    var (rx, ry) = rodAt(j % 2 != 0 ? 1 : -1, height(tt));
                    return new[] { rx, ry, Math.PI / 2, 0.5, 5, 30 };
                });
            }
            if (climbing || a < 0.25) p.glow(0, -9 - h - 3, 26, C[4], climbing ? 0.25 : 0.4 * (1 - a / 0.25));
        }
    }
}
