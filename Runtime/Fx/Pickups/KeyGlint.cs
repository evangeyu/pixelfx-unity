// The hover, floor shadow and star glints follow Sprite Fusion's open-source pickup and sparkle
// (https://www.spritefusion.com/pixel-art-vfx/pickup), MIT License, Copyright (c) 2026 Hugo Duprez.
// port-of: src/fx/pickups/key-glint.js@54c0c595030bb998d8d29298b6eb3ebd12a7ec83
using System;
using static PixelFx.Px;
using static PixelFx.Effects.PickupsLib;

namespace PixelFx.Effects
{
    public sealed class KeyGlint : Effect
    {
        public const string ID = "pickups/key-glint";

        private static readonly Meta META = new Meta
        {
            name = "Key glint",
            desc = "An ornate silver key hovering and rocking; a glint runs from its bow down the shaft to the teeth and bursts off the tip as falling sparks.",
            tags = new[] { "pickup", "key", "unlock", "item", "loop" },
            size = new double[] { 72, 60 },
            origin = new double[] { 36, 54 },
            duration = 2,
            loop = true,
            fps = 30,
            bg = "ground",
            options = new Opts { ["palette"] = new[] { "#0e1018", "#222838", "#3c4660", "#5e6d8e", "#8c9cbc", "#bccae2", "#e6eeff", "#ffffff" }, ["seed"] = 7.0 },
        };

        public override Meta meta => META;

        private const double HOVER = 19, MID = 8, TIP = 17.5, G0 = 0.18, G1 = 0.5;
        private readonly Layer L = new Layer(48, 40);

        private static (double y, double a) pose(double ph) => (-HOVER - 1.6 * sin(ph * TAU), 0.42 + 0.11 * sin(ph * TAU + 0.9));
        private static (double x, double y) toWorld(double u, double v, double cx, double cy, double a) => (cx + (u - MID) * cos(a) - v * sin(a), cy + (u - MID) * sin(a) + v * cos(a));

        private static int part(double u, double v)
        {
            double rb = hypot(u, v);
            if (rb <= 4.6 && rb >= 2.1) return 1;
            if (u >= 4.3 && u <= 6 && Math.Abs(v) <= 1.9) return 2;
            if (u >= 6 && u <= TIP && Math.Abs(v) <= 1) return 3;
            if (u >= 12.6 && u <= TIP - 0.3 && v > 1 && v <= 4.6 && !(u > 14.3 && u < 15.4 && v > 2.7)) return 4;
            return 0;
        }

        private void key(Painter p, int[] C, double cx, double cy, double a, double gu)
        {
            double ca = cos(a), sa = sin(a);
            L.begin((int)Math.Floor(cx) - 24, (int)Math.Floor(cy) - 20);
            L.fill(Math.Floor(cx) - 24, Math.Floor(cy) - 20, Math.Floor(cx) + 23, Math.Floor(cy) + 19, (px, py) =>
            {
                double dx = px - cx, dy = py - cy, u = dx * ca + dy * sa + MID, v = -dx * sa + dy * ca;
                int k = part(u, v);
                if (k == 0) return 0;
                double ny;
                if (k == 1)
                {
                    double rb = hypot(u, v), @out = rb > 3.4 ? 1 : -1, wx = (u / rb) * @out, wy = (v / rb) * @out;
                    ny = -(((wx * ca - wy * sa) * -0.6) + (wx * sa + wy * ca) * -0.8);
                }
                else ny = v < -0.35 ? 0.8 : v > 0.35 && k != 4 ? -0.6 : k == 4 ? (v > 3.6 ? -0.5 : 0.1) : 0.2;
                int c = ny > 0.55 ? 6 : ny > 0.15 ? 4 : ny > -0.3 ? 3 : 2;
                if (k == 2) c = Math.Min(7, c + 1);
                double g = Math.Abs(u + v * 0.45 - gu);
                if (g < 0.8) return WHITE;
                if (g < 2) c = Math.Min(7, c + 2);
                return C[c];
            });
            L.outline(C[0]).draw(p);
        }

        public override void drawBack(Painter p, double t, Opts o)
        {
            var (y, _) = pose(t / META.duration);
            blobShadow(p, 0, 10, 0.8 - (-y - HOVER + 1.6) * 0.06);
        }

        public override void draw(Painter p, double t, Opts o)
        {
            var C = PickupsLib.fit(o.colors("palette"), 8);
            double seed = o.num("seed", 7);
            double T = META.duration, ph = t / T;
            var (y, a) = pose(ph);
            double q = (ph - G0) / (G1 - G0), gu = q > 0 && q < 1 ? -5 + (TIP + 7) * ease.inOutSine(q) : -100;
            var (bx, by) = toWorld(0, 0, 0, y, a);
            var (ex, ey) = toWorld(TIP, 0, 0, y, a);
            p.glow(0, y, 24, C[4], 0.3);
            p.glowLine(bx, by, ex, ey, 7, C[5], 0.16);
            key(p, C, 0, y, a, gu);
            for (var i = 0; i < 4; i++)
            {
                double life = 0.4, age = (((t - ((i + 0.6) / 4) * T) % T) + T) % T;
                if (age > life) continue;
                double an = rand(i, seed, 8) * TAU, d = 9 + rand(i, seed, 9) * 6, k = sin((age / life) * PI);
                glint(p, cos(an) * d, y + sin(an) * d * 0.8 - age * 6, round(1.8 * k), i % 2 != 0 ? C[6] : WHITE, 0.35 * k);
            }
            if (gu > -6)
            {
                var (gx, gy) = toWorld(clamp(gu, 0, TIP), 0, 0, y, a);
                p.glow(gx, gy, 10, C[6], 0.45 * sin(q * PI));
            }
            var (tx, ty) = toWorld(TIP, 0, 0, y, a);
            double at = (ph - G1 + 0.02) * T;
            if (at > 0 && at < 0.3) glint(p, tx, ty, 4.5 * (1 - at / 0.3), C[6], 0.6 * (1 - at / 0.3));
            for (var i = 0; i < 9; i++)
            {
                double life = 0.32 + rand(i, seed, 4) * 0.3, age = at - rand(i, seed, 5) * 0.05;
                if (age < 0 || age > life) continue;
                double sp = 25 + rand(i, seed, 1) * 45, an = a + (rand(i, seed, 2) - 0.5) * 2.2;
                var (x, yy) = fly(tx, ty, cos(an) * sp, sin(an) * sp - 25, age, 380, 2.5);
                var (vx, vy) = flyV(cos(an) * sp, sin(an) * sp - 25, age, 380, 2.5);
                if (yy > -0.5) continue;
                double s = orOne(hypot(vx, vy)), L2 = Math.Min(4, 1 + s * 0.03), k = 1 - age / life;
                p.line(x - (vx / s) * L2, yy - (vy / s) * L2, x, yy, colorFn((double u) => u > 0.6 ? WHITE : C[5]), k * 1.6);
                p.glow(x, yy, 3, C[5], 0.4 * k);
            }
        }
    }
}
