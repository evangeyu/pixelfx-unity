// The floor glow and the specks rising off it follow Sprite Fusion's open-source mana heal
// (https://www.spritefusion.com/pixel-art-vfx/heal), MIT License, Copyright (c) 2026 Hugo Duprez.
// port-of: src/fx/arcane/rune-circle.js@6520ffdb3ed1da3cd00a1e69677b18da3d815c05
using System;
using System.Collections.Generic;
using static PixelFx.Px;
using static PixelFx.Effects.ArcaneLib;

namespace PixelFx.Effects
{
    public sealed class RuneCircle : Effect
    {
        public const string ID = "arcane/rune-circle";

        private static readonly Meta META = new Meta
        {
            name = "Rune circle",
            desc = "A rune circle turns on the floor in perspective: a carousel of runes lit by chasing light, a turning square, ticks, motes rising off it.",
            tags = new[] { "arcane", "rune", "circle", "magic", "aura", "ground", "loop" },
            size = new double[] { 136, 100 },
            origin = new double[] { 68, 80 },
            duration = D,
            loop = true,
            fps = 30,
            bg = "ground",
            options = new Opts { ["palette"] = PAL.arcane, ["seed"] = 8.0 },
        };

        public override Meta meta => META;

        // turning a quarter a loop keeps every part seamless: 16 ticks, a square, and 12 runes in a pattern of three
        private const double D = 4, R = 46, RR = 39, RI = 23, RC = 7, SY = 0.3;
        private const int NR = 12;
        private static readonly int[] RUNE_KIND = { 0, 3, 5 };

        private static (double x, double y) at(double g, double r) => (cos(g) * r, sin(g) * r * SY);
        private static double gap(double a, double b) => Math.Abs(Math.Atan2(sin(a - b), cos(a - b)));

        private static void circle(Painter p, int[] C, double t, bool far)
        {
            double ph = t / D, spin = (ph * TAU) / 4;
            Func<double, bool> keep = far ? g => sin(g) < 0 : g => sin(g) >= 0;
            // two sparks of light chase round the outer ring, twice a loop
            var chase = ph * TAU * 2;
            bool lit(double g, double w) => gap(g, chase) < w || gap(g, chase + Math.PI) < w;
            int toneCol(double g, int hi, int lo) => sin(g) < 0 ? lo : hi;
            floorRing(p, 0, 0, R, SY, colorFn(g => lit(g, 0.22) ? WHITE : lit(g, 0.5) ? C[6] : toneCol(g, C[6], C[5])), 1, keep);
            floorRing(p, 0, 0, RI, SY, colorFn(g => toneCol(g, C[5], C[4])), 1, keep);
            floorRing(p, 0, 0, RC, SY, colorFn(g => toneCol(g, C[6], C[5])), 1, keep);
            // studs set round the outside of the ring, turning with it
            for (var j = 0; j < 16; j++)
            {
                var g = spin + ((j + 0.5) * TAU) / 16;
                if (sin(g) < 0 != far) continue;
                var (x, y) = at(g, R + 3.5);
                var hot = lit(g, 0.3);
                p.px(x, y, hot ? WHITE : toneCol(g, j % 2 != 0 ? C[5] : C[6], C[4]));
                if (j % 2 == 0)
                {
                    p.px(x + 1, y, hot ? C[6] : toneCol(g, C[4], C[3]));
                    p.px(x - 1, y, hot ? C[6] : toneCol(g, C[4], C[3]));
                }
            }
            // a square turning the other way inside the inner ring, its corners touching it
            var pts = new (double x, double y)[4];
            for (var k = 0; k < 4; k++) pts[k] = at(-spin + ((double)k * TAU) / 4 + Math.PI / 4, RI);
            for (var k = 0; k < 4; k++)
            {
                var (ax, ay) = pts[k];
                var (bx, by) = pts[(k + 1) % 4];
                if ((ay < 0) != (by < 0))
                {
                    double u = ay / (ay - by), mx = ax + (bx - ax) * u;
                    if ((ay < 0) == far) { bx = mx; by = 0; }
                    else { ax = mx; ay = 0; }
                }
                else if ((ay < 0) != far) continue;
                p.line(ax, ay, bx, by, far ? C[4] : C[5]);
            }
            // the runes stand in the band, riding round; bright at the front, dim behind, flaring as the light passes
            var gs = new List<(int k, double g)>();
            for (var k = 0; k < NR; k++)
            {
                var g = spin + ((k + 0.5) * TAU) / NR;
                if (sin(g) < 0 == far) gs.Add((k, g));
            }
            gs = sort(gs, (a, b) => sin(a.g) - sin(b.g));
            foreach (var (k, g) in gs)
            {
                var (x, y) = at(g, RR);
                var hot = lit(g, 0.2);
                var bob = sin(ph * TAU * 4 + 4 * g) * 0.5;
                glyph(p, RUNE_KIND[k % 3], x, y - 1 + bob, hot ? WHITE : far ? C[5] : C[6], 1, hot ? C[5] : far ? C[2] : C[3]);
                p.glow(x, y - 3, hot ? 10 : 6, C[5], hot ? 0.5 : far ? 0.12 : 0.22);
                p.glow(x, y, 5, C[4], 0.15);
            }
        }

        private static readonly double[] R_PICK = { R, R, RR, RR, RI };

        // motes rising off the circle on a slow helix round its axis, swaying in; twinkles hanging over it
        private static void motes(Painter p, int[] C, double t, double S, bool far)
        {
            cycle(t, D, 76, S * 5 + 1, g => g.range(1.1, 1.9), (age, life, r, _) =>
            {
                double g0 = r.range(0, TAU), r0 = r.pick(R_PICK), q = age / life, g = g0 + q * r.range(0.6, 1.4);
                if (sin(g) < 0 != far) return;
                double rr = r0 * (1 - 0.35 * q), h = 2 + ease.outQuad(q) * r.range(26, 52), x = cos(g) * rr, y = sin(g) * rr * SY - h;
                var a = Math.Min(1, q * 5) * (1 - smooth(0.65, 1, q));
                var big = r.chance(0.2);
                mote(p, x, y, -sin(g) * rr * 0.8, -36 * (1 - q) - 10, r.chance(0.3) ? WHITE : r.chance(0.6) ? C[6] : C[5], big ? 1.1 : r.range(0.55, 0.9), a, big ? 0.5 : 0.3);
            });
            cycle(t, D, 14, S * 5 + 2, _ => 0.45, (age, life, r, _) =>
            {
                var g = r.range(0, TAU);
                if (sin(g) < 0 != far) return;
                double rr = r.range(8, R), x = cos(g) * rr, y = sin(g) * rr * SY - r.range(6, 34), k = sin((age / life) * Math.PI);
                sparkle(p, x, y, 1 + 2.4 * k, C[6], C[5], 0.35 * k);
            });
        }

        public override void drawBack(Painter p, double t, Opts o)
        {
            var C = fit(o.colors("palette"), 8);
            var pulse = 0.85 + 0.15 * sin((t / D) * TAU * 4);
            // the floor glows under the circle, and a soft light stands over it
            p.glow(0, 0, R * 1.4, C[4], 0.24 * pulse);
            p.glow(-R * 0.55, 1, R * 0.7, C[5], 0.12 * pulse);
            p.glow(R * 0.55, 1, R * 0.7, C[5], 0.12 * pulse);
            // a soft column of light standing over it, fading as it rises
            for (var h = 0; h < 66; h += 6) p.glow(0, -h, 26, C[4], 0.11 * pulse * (1 - h / 80.0));
            circle(p, C, t, true);
            motes(p, C, t, o.num("seed"), true);
        }

        public override void draw(Painter p, double t, Opts o)
        {
            var C = fit(o.colors("palette"), 8);
            var chase = (t / D) * TAU * 2;
            circle(p, C, t, false);
            motes(p, C, t, o.num("seed"), false);
            // the two sparks of light running round the ring
            for (var i = 0; i < 2; i++)
            {
                var g = chase + i * Math.PI;
                var (x, y) = at(g, R);
                sparkle(p, x, y, 2.5 + sin(t * 30) * 0.8, C[6], C[5], 0.5);
                p.glow(x, y, 14, C[5], 0.4);
            }
        }
    }
}
