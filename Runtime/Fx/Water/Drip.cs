// The bead swelling at the tip and the falling drop's tail follow Sprite Fusion's open-source blood
// (https://www.spritefusion.com/pixel-art-vfx/blood), MIT License, Copyright (c) 2026 Hugo Duprez.
// port-of: src/fx/water/drip.js@ac2ede2ee25d1751b63f9f1cc6d4a75eb686e812
using System;
using static PixelFx.Px;
using static PixelFx.Effects.WaterLib;

namespace PixelFx.Effects
{
    public sealed class Drip : Effect
    {
        public const string ID = "water/drip";

        private static readonly Meta META = new Meta
        {
            name = "Drip",
            desc = "A bead swells under a wet stone tip and catches the light, pinches off, falls stretched by its speed and plinks into a puddle with a crown, a ring and a tiny rebound.",
            tags = new[] { "water", "drip", "drop", "puddle", "cave", "ambient", "loop" },
            size = new double[] { 72, 88 },
            origin = new double[] { 36, 78 },
            duration = 1.6,
            loop = true,
            fps = 30,
            bg = "ground",
            options = new Opts { ["palette"] = WATER, ["height"] = 62.0, ["source"] = true, ["seed"] = 1.0 },
        };

        public override Meta meta => META;

        private const double SY = 0.28, G = 760, LET = 0.78, PRX = 20, REBOUND = 0.06, BACK = 0.2;
        // JS packs these by hand, the same way hex() does
        private static readonly int[] C_WET = ramp(new[] { "#5d6a86", "#9fb6d6" });
        private static readonly double[][] CROWN = { new double[] { -26, 70 }, new double[] { 24, 64 }, new double[] { -6, 90 } };

        // the stone the water gathers on: a lump of ceiling rock tapering to a dripstone point, lit on its left, a dark
        // rim, a wet streak running down to the point
        private static void dripstone(Painter p, double H)
        {
            var ST = rock();
            var top = -H - 14;
            p.shade(-24, top, 22, -H + 0.5, (x, y, out_) =>
            {
                // a ragged underside of ceiling rock that hangs down into a short dripstone, its point at x = 0
                double under = top + 7 + sin(x * 0.45) * 1.2 + sin(x * 1.3 + 1) * 0.6 - Math.Abs(x + 4) * 0.12, cone = -H - Math.Abs(x) * 1.25;
                double bottom = Math.Max(under, Math.Min(cone, -H)), span = x < 0 ? 24 : 22;
                if (y > bottom || Math.Abs(x) > span - Math.Max(0, top + 3 - y) * 4) return 0;
                var rim = y > bottom - 1 || Math.Abs(x) > span - 1;
                double lx = (x + 24) / 46, v = (y - top) / 14;
                out_.c = rim ? ST[0] : v < 0.25 ? ST[1] : y > under && Math.Abs(x) < 6 ? (x < 0 ? ST[4] : ST[2]) : lx < 0.3 ? ST[4] : lx < 0.62 ? ST[3] : ST[2];
                if (!rim && Math.Abs(x - 9 - (y - top) * 0.4) < 0.5 && v > 0.3 && v < 0.7) out_.c = ST[0];
                return 0;
            });
            // a wet streak down to the point, catching the light
            for (var y = -H - 7; y < -H; y++) p.px(-1, y, y > -H - 3 ? C_WET[1] : C_WET[0]);
            p.px(-1, -H - 2, WHITE);
        }

        // the puddle: dark see-through water with a lit far edge, the drop's light in it
        private static void puddle(Painter p, int[] C)
        {
            var ry = PRX * SY;
            for (var Y = Math.Floor(-ry); Y < ry; Y++)
                for (var X = -PRX; X < PRX; X++)
                {
                    double x = X + 0.5, y = Y + 0.5, d = pow(x / PRX, 2) + pow(y / ry, 2);
                    if (d > 1) continue;
                    p.blend(x, y, C[1], 0.72 * Math.Min(1, (1 - d) * 5));
                }
            // the far edge catches the light in one fine line
            for (var X = -PRX + 3; X < PRX - 3; X++)
            {
                double x = X + 0.5, y = -Math.Sqrt(1 - pow(x / PRX, 2)) * ry;
                p.dot(x, y + 0.5, Math.Abs(x) < PRX * 0.5 ? C[4] : C[3], 0.95);
            }
        }

        private static double landAt(double H) => LET + Math.Sqrt((2 * H) / G);

        public override void drawBack(Painter p, double t, Opts o)
        {
            var C = fit(o.colors("palette"), 8);
            puddle(p, C);
            var u = t - landAt(o.num("height"));
            if (u >= 0) ring(p, 0, 0, 2 + 17 * ease.outCubic(u / 0.75), SY, 1.1 * (1 - u / 0.75), C, n: 2, gap: 2.5, half: -1, seed: 1, wob: 0.4);
            var v = t - landAt(o.num("height")) - REBOUND - BACK;
            if (v >= 0) ring(p, 0, 0, 1.5 + 9 * ease.outCubic(v / 0.5), SY, 0.9 * (1 - v / 0.5), C, n: 1, half: -1, seed: 2);
        }

        public override void draw(Painter p, double t, Opts o)
        {
            var C = fit(o.colors("palette"), 8);
            double H = o.num("height"), land = landAt(H);
            if (o.flag("source")) dripstone(p, H);
            // the bead swells at the tip, wobbling, and catches the light; its neck stretches before it lets go
            if (t < LET)
            {
                double k = t / LET, r = 0.7 + 2.3 * ease.inQuad(k), wob = 0.15 * sin(t * 26) * k, neck = smooth(0.82, 1, k) * 2.5;
                var cy = -H + r + neck;
                if (neck > 0.2) p.line(0, -H, 0, cy - r, C[5]);
                p.ellipse(0, cy, r * (1 - wob), r * (1 + wob) + 0.3 * k, colorFn((d, a) => d > 0.72 ? (cos(a) < 0 && sin(a) < 0.3 ? C[5] : C[3]) : d < 0.35 && cos(a) > 0 ? C[6] : C[4]));
                if (r > 1) p.px(-r * 0.4, cy - r * 0.45, WHITE);
                p.glow(0, cy, 4 + r * 2, C[5], 0.14 + 0.14 * k);
            }
            else
            {
                // a little of it springs back up the tip after it lets go
                var s = (t - LET) / 0.15;
                if (s < 1) p.ellipse(0, -H + 0.8, 1.2 * (1 - s * 0.6), 1 + sin(s * Math.PI) * 0.8, C[4]);
            }
            // the fall, stretched by its speed
            var f = t - LET;
            if (f > 0 && t < land)
            {
                double y = -H + 3 + 0.5 * G * f * f, vy = G * f;
                bead(p, 0, y, 0, vy, 3, C);
                p.glow(0, y, 6, C[5], 0.2);
            }
            // the plink: a white fleck, a little crown thrown up, the near half of the ring, light
            var u = t - land;
            if (u >= 0)
            {
                ring(p, 0, 0, 2 + 17 * ease.outCubic(u / 0.75), SY, 1.1 * (1 - u / 0.75), C, n: 2, gap: 2.5, half: 1, hot: u < 0.08, seed: 1, wob: 0.4, glint: u < 0.5 ? 1 - u * 2 : 0);
                if (u < 0.06)
                {
                    p.px(0, 0, WHITE);
                    p.px(-1, 0, C[6]);
                    p.px(1, 0, C[6]);
                    p.glow(0, -1, 10, C[5], 0.5 * (1 - u / 0.06));
                }
                // the crown: three flecks thrown out and back
                foreach (var cw in CROWN)
                {
                    double vx = cw[0], vh = cw[1], hh = vh * u - 0.5 * G * u * u;
                    if (hh > 0 && u < 0.3) p.px(vx * u, -hh, u < 0.1 ? WHITE : C[6]);
                }
                // the rebound: a bead pops up out of the middle and drops back
                double r = u - REBOUND, h = 52 * r - 0.5 * G * 0.5 * r * r * 2;
                if (r > 0 && h > 0)
                {
                    p.line(0, -1, 0, -h + 1, C[5]);
                    p.circle(0, -h, 1.1, C[6]);
                    p.px(0, -h - 1, WHITE);
                }
                var v = u - REBOUND - BACK;
                if (v >= 0) ring(p, 0, 0, 1.5 + 9 * ease.outCubic(v / 0.5), SY, 0.9 * (1 - v / 0.5), C, n: 1, half: 1, seed: 2, hot: v < 0.06);
                p.glow(0, 0, 18, C[4], 0.22 * (1 - clamp(u / 0.6)));
            }
            // the tip and the drop shimmer in the puddle
            var sh = sin(t * 20) > 0 ? 0 : 1;
            p.px(-1 + sh, 2, C[4]);
            if (f > 0 && t < land)
            {
                var ry = 2 + 0.5 * G * f * f * 0.04;
                p.px(sh, Math.Min(4, ry), C[5]);
            }
            // the wet light under the tip and in the puddle
            p.glow(0, -H + 2, 8, C[5], 0.16);
            p.glow(0, 0, 26, C[3], 0.14);
        }
    }
}
