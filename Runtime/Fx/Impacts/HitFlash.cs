// port-of: src/fx/impacts/hit-flash.js@60531d91ee66d5bafa9d0850a62c7244fde7628f
using System;
using System.Collections.Generic;
using static PixelFx.Px;

namespace PixelFx.Effects
{
    public sealed class HitFlash : Effect
    {
        public const string ID = "impacts/hit-flash";

        private static readonly Meta META = new Meta
        {
            name = "Hit flash",
            desc = "The character takes damage: a white frame, then their own colors flushed red and blinking white, cooling off, while comic hit lines jab in at them.",
            tags = new[] { "impact", "hit", "damage", "hurt", "flash", "blink", "actor", "comic", "one-shot" },
            size = new double[] { 80, 64 },
            origin = new double[] { 40, 54 },
            duration = 0.5,
            loop = false,
            fps = 30,
            bg = "ground",
            actor = 2,
            options = new Opts { ["palette"] = new[] { "#14040a", "#3a0a14", "#6a101c", "#a01824", "#d42a30", "#ff5a50", "#ff9a8a" }, ["lines"] = 7.0, ["side"] = 1.0, ["seed"] = 17.0 },
        };

        public override Meta meta => META;

        private static readonly Pose BLOWN = Pose.of("x", -5, "crouch", 4, "lean", -5, "hx", -1, "fx", 8, "fy", -33, "bx", -11, "by", -27, "ffx", 9, "ffy", -7, "fbx", -6);
        private static readonly Act ACT = new Act
        {
            onBody = true,
            poses = new List<Key>
            {
                new Key(-0.26, READY.with(Pose.of("x", 0))),
                new Key(0, BLOWN, "snap"),
                new Key(0.16, BLOWN.with(Pose.of("x", -8, "crouch", 5))),
                new Key(0.42, BLOWN.with(Pose.of("x", -8, "crouch", 5, "lean", -2, "fx", 9, "fy", -22, "bx", 6, "by", -20, "ffy", -4))),
                new Key(0.86, READY.with(Pose.of("x", 0))),
            },
            hits = new List<Hit> { new Hit { t = 0, stop = 0.07, shake = 0.14, amp = 2 } },
        };

        public override Act act => ACT;

        // the beats, by frame at 30 fps: white, white, red, red, white rim, red cooling off
        private static readonly (double end, string b)[] BEATS = { (0.025, "white"), (0.058, "white2"), (0.125, "red"), (0.158, "rim"), (0.36, "cool") };

        private sealed class Line
        {
            public double a, d, len, t0;
        }

        private int[] C;
        private Actor A;
        private Mask M;
        private int[] PX;
        private double cx, cy, hx, hy;
        private Lights lights;
        private int[] reds, tints;
        private Line[] lines;
        private double t;

        private string beat()
        {
            foreach (var (end, b) in BEATS)
                if (t < end) return b;
            return null;
        }

        private void body(Painter p, Func<int, int> color) => p.mask(M, A.x, A.y, colorFn((mx, my) => color((int)(my * M.w + mx))));

        private static int opaque(int c) => c | unchecked((int)0xff000000);

        public override void create(Opts o)
        {
            C = fit(o.colors("palette"), 7);
            var R = new Rng(o.num("seed"));
            A = o.get("actor") as Actor;
            M = A.mask;
            PX = A.pixels;
            var S = o.num("side");
            cx = A.chest[0];
            cy = A.chest[1];
            hx = cx + S * 12; // where the blow lands: the character's front, chest high
            hy = cy - 5;
            lights = new Lights();
            lights.add(hx, hy, 34, WHITE, 0.6, 0.1);
            lights.add(cx, cy, 30, C[4], 0.5, 0.35);
            // the hurt colors: each pixel's own light and shade carried into the red ramp
            reds = new int[PX.Length];
            tints = new int[PX.Length];
            for (var i = 0; i < PX.Length; i++)
            {
                if (PX[i] == 0) continue;
                var l = luma(opaque(PX[i]));
                reds[i] = C[(int)clamp(round(2 + l * 5), 2, 6)];
                tints[i] = mix(opaque(PX[i]), C[4], 0.55);
            }
            // hit lines all round the top and sides, jabbing in at the body
            var n = (int)o.num("lines");
            lines = new Line[n];
            for (var i = 0; i < n; i++)
            {
                var a = -Math.PI - 0.3 + ((i + R.range(0.25, 0.75)) / o.num("lines")) * (Math.PI + 0.6);
                lines[i] = new Line { a = a, d = R.range(15, 19), len = R.range(6, 9), t0 = R.range(0, 0.04) };
            }
            t = 0;
        }

        public override void update(double dt, Opts o)
        {
            t += dt;
            lights.update(dt);
        }

        public override void draw(Painter p, double tt, Opts o)
        {
            var b = beat();
            if (b == "white" || b == "white2")
            {
                body(p, _ => WHITE);
                p.outline(M, A.x, A.y, b == "white" ? C[6] : C[5]);
            }
            else if (b == "red")
            {
                body(p, i => reds[i]);
                p.outline(M, A.x, A.y, C[5]);
            }
            else if (b == "rim") p.outline(M, A.x, A.y, WHITE);
            else if (b == "cool")
            {
                var k = 1 - (t - 0.158) / (0.36 - 0.158);
                body(p, i => mix(opaque(PX[i]), tints[i], k));
                if (k > 0.5) p.outline(M, A.x, A.y, C[4], (k - 0.5) * 2);
            }
            // the blow: a small hot burst on the side it came from
            if (t < 0.07)
            {
                double big = t < 0.035 ? 1 : 1.3, k = t < 0.035 ? 0 : 1;
                for (var i = 0; i < 8; i++)
                {
                    double a = (i / 8.0) * TAU + 0.2, L = (i % 2 != 0 ? 4 : 9) * big;
                    p.line(hx + cos(a) * L * 0.45 * k, hy + sin(a) * L * 0.45 * k, hx + cos(a) * L, hy + sin(a) * L, colorFn(u => u < 0.45 && k == 0 ? WHITE : u < 0.75 ? C[6] : C[4]));
                }
                if (k == 0)
                    foreach (var (dx, dy) in new[] { (0, 0), (1, 0), (-1, 0), (0, 1), (0, -1) }) p.px(hx + dx, hy + dy, WHITE);
                p.glow(hx, hy, 14, C[6], 0.5 * (1 - t / 0.07));
            }
            // comic hit lines jab in toward the body, then are gone
            foreach (var l in lines)
            {
                var u = (t - l.t0) / 0.16;
                if (u < 0 || u >= 1) continue;
                double d0 = l.d - 6 * ease.outCubic(u), L = l.len * (1 - u), ca = cos(l.a), sa = sin(l.a) * 1.15;
                if (L < 1) continue;
                // a wedge, its point at the body and its fat end out, white with a red edge
                double w = (2.8 - 1.6 * u) / 2, nx = -sa * w, ny = ca * w, ex = cx + ca * (d0 + L), ey = cy + sa * (d0 + L), px0 = cx + ca * d0, py0 = cy + sa * d0;
                p.poly(new[] { new[] { px0 - ca, py0 - sa }, new[] { ex + nx * 1.5 + ca, ey + ny * 1.5 + sa }, new[] { ex - nx * 1.5 + ca, ey - ny * 1.5 + sa } }, C[3]);
                p.poly(new[] { new[] { px0, py0 }, new[] { ex + nx, ey + ny }, new[] { ex - nx, ey - ny } }, u < 0.5 ? WHITE : C[6]);
            }
            var kk = exp(-t / 0.08);
            if (kk > 0.02) p.glow(cx, cy, 26, b == "white" || b == "white2" ? WHITE : C[5], 0.35 * kk);
            lights.draw(p);
        }
    }
}
