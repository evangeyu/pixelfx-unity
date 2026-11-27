// port-of: src/fx/impacts/impact-frame.js@4cd616d4d3cc442da4ce3cf3c591ca6567e83cb7
using System;
using System.Collections.Generic;
using static PixelFx.Px;

namespace PixelFx.Effects
{
    public sealed class ImpactFrame : Effect
    {
        public const string ID = "impacts/impact-frame";

        private static readonly Meta META = new Meta
        {
            name = "Impact frame",
            desc = "An anime impact: two frames of white with black burst lines rushing at the hit, two frames inverted, then the lines pull out past the edges and vanish.",
            tags = new[] { "impact", "hit", "anime", "manga", "flash", "speed-lines", "screen", "one-shot" },
            size = new double[] { 320, 180 },
            origin = new double[] { 160, 90 },
            duration = 0.3,
            loop = false,
            fps = 30,
            bg = "black",
            options = new Opts { ["palette"] = new[] { "#000000", "#ffffff" }, ["lines"] = 64.0, ["seed"] = 19.0 },
        };

        public override Meta meta => META;

        private const double FRAME = 1.0 / 30; // the beats are whole frames: 2 white, 2 inverted, 4 pulling out

        private sealed class BurstLine
        {
            public double a, inner, w;
        }

        // burst lines: wedges aimed at the hit from past the edges, each its own width and reach, in angle order
        private static BurstLine[] burst(Rng R, int n)
        {
            var o = new BurstLine[n];
            for (var i = 0; i < n; i++)
            {
                var thick = R.chance(0.18);
                var a = ((i + R.range(0.1, 0.9)) / n) * TAU;
                var inner = thick ? R.range(30, 48) : R.range(18, 70);
                o[i] = new BurstLine { a = a, inner = inner, w = thick ? R.range(5, 8) : R.range(1.2, 3.6) };
            }
            return o;
        }

        // the jagged burst at the middle: a spiky star whose points shift every frame
        private static double spikes(double a, double ph) => 10 + 6 * Math.Abs(sin(a * 5 + ph)) + 4 * Math.Abs(sin(a * 11 + ph * 2.7)) + 2 * sin(a * 23 + ph);

        private int INK, PAPER;
        private int W, H;
        private double x0, y0;
        private readonly List<byte[]> masks = new List<byte[]>();
        private double t;

        public override void create(Opts o)
        {
            var C = fit(o.colors("palette"), 3);
            var R = new Rng(o.num("seed"));
            INK = C[0];
            PAPER = C[2];
            W = (int)META.size[0];
            H = (int)META.size[1];
            double OX = META.origin[0], OY = META.origin[1];
            x0 = -OX;
            y0 = -OY;
            var lines = (int)o.num("lines");
            var sets = new[] { burst(R, lines), burst(R, lines) };
            var jit = new double[2][];
            for (var q = 0; q < 2; q++)
            {
                var jx = round(R.range(-2, 2));
                jit[q] = new[] { jx, round(R.range(-1, 1)) };
            }
            var ph = new[] { R.range(0, TAU), R.range(0, TAU), R.range(0, TAU), R.range(0, TAU) };
            // every frame is fixed, so work each one out once: which pixels are ink (1) or paper (2), 0 for nothing
            masks.Clear();
            for (var f = 0; f < 8; f++)
            {
                var m = new byte[W * H];
                var set = sets[f % 2];
                var n = set.Length;
                double jx = f < 4 ? jit[f % 2][0] : 0, jy = f < 4 ? jit[f % 2][1] : 0;
                double reach = f < 4 ? 0 : pow((f - 3) / 4.5, 1.5), thin = f < 4 ? 1 : 1 - (f - 3) / 5.5;
                for (var j = 0; j < H; j++)
                    for (var i = 0; i < W; i++)
                    {
                        double X = x0 + i + 0.5 - jx, Y = y0 + j + 0.5 - jy, rho = hypot(X, Y * 1.35), ang = Math.Atan2(Y * 1.35, X);
                        var slot = (int)Math.Floor((((ang % TAU) + TAU) % TAU) / (TAU / n));
                        var line = false;
                        for (var k = -1; k <= 1 && !line; k++)
                        {
                            var l = set[(slot + k + n) % n];
                            var d = (((ang - l.a) % TAU) + TAU) % TAU;
                            if (d > Math.PI) d = TAU - d;
                            double inner = l.inner + reach * 150, hw = l.w * clamp((rho - inner) / 40) * thin;
                            line = rho > inner && d * rho < Math.Max(0.5, hw);
                        }
                        if (f < 4)
                        {
                            double r2 = hypot(X, Y * 1.1), core = spikes(Math.Atan2(Y * 1.1, X), ph[f]) * (f == 0 ? 0.85 : 1 + f * 0.08);
                            m[j * W + i] = (byte)(r2 < core ? (r2 < 4 + f ? 2 : 1) : line ? 1 : 2);
                        }
                        else m[j * W + i] = (byte)(line ? 2 : 0);
                    }
                masks.Add(m);
            }
            t = 0;
        }

        public override void update(double dt, Opts o)
        {
            t += dt;
        }

        public override void draw(Painter p, double tt, Opts o)
        {
            var f = (int)Math.Floor(t / FRAME + 1e-6);
            if (f >= 8) return;
            // two frames of ink on paper, two inverted, then paper lines pulling out over the scene
            var m = masks[f];
            var inv = f == 2 || f == 3;
            int ink = inv ? PAPER : INK, paper = inv ? INK : PAPER;
            p.shade(x0, y0, x0 + W, y0 + H, (x, y, out_) =>
            {
                double i = Math.Floor(x - x0), j = Math.Floor(y - y0);
                if (i < 0 || j < 0 || i >= W || j >= H) return 0;
                var v = m[(int)(j * W + i)];
                return v == 1 ? ink : v == 2 ? (f < 4 ? paper : PAPER) : 0;
            });
        }
    }
}
