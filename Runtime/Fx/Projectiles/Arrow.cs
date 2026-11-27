// port-of: src/fx/projectiles/arrow.js@943676edad93d3bea42e4d6f1eb2533e590b7ea2
using System;
using System.Collections.Generic;
using static PixelFx.Px;
using static PixelFx.Effects.ProjectilesLib;

namespace PixelFx.Effects
{
    public sealed class Arrow : Effect
    {
        public const string ID = "projectiles/arrow";

        private static readonly Meta META = new Meta
        {
            name = "Arrow",
            desc = "An arrow in flight: a steel broadhead catching the light, a wooden shaft, fletching fluttering in the wind, streaks of air peeling off its head and swirling off its feathers.",
            tags = new[] { "projectile", "arrow", "bow", "medieval", "directional", "loop" },
            size = new double[] { 112, 32 },
            origin = new double[] { 92, 16 },
            duration = 0.6,
            loop = true,
            fps = 30,
            bg = "sky",
            options = new Opts
            {
                ["palette"] = new[] { "#7a1f2c", "#b8323c", "#e8e2d6", "#ffffff" },
                ["wood"] = new[] { "#3a2414", "#6e4422", "#a8723c", "#d8a868" },
                ["steel"] = new[] { "#2e3648", "#5a6680", "#9aa6ba", "#dfe7f2" },
                ["wind"] = "#b8c8e8",
                ["seed"] = 3.0,
            },
        };

        public override Meta meta => META;

        // the arrow, nose right, tip at (0, 0): fletching (three poses for the flutter), shaft, binding, broadhead
        private static readonly string[] HEAD = { "..LL....", "..sLLL..", "bbsSSSSW", "..dDDD..", "..DD...." };
        private static readonly string[][] FLETCH =
        {
            new[] { "AAa.........", ".aAAa.......", "..aaAAa.....", "nkkkkkkkkkkk", "..cCCc......", ".cCCc.......", "CCc........." },
            new[] { ".AAa........", "..aAAa......", "..aaAAAa....", "nkkkkkkkkkkk", "..cCCCc.....", "..cCCc......", ".CCc........" },
            new[] { "AAAa........", "aAAa........", ".aaAAa......", "nkkkkkkkkkkk", "..ccCc......", "cCCc........", "CCc........." },
        };
        private static readonly int DUSK = hex("#2a2540");

        public override void draw(Painter p, double t, Opts o)
        {
            int[] PL = fit(o.colors("palette"), 4), W = fit(o.colors("wood"), 4), ST = fit(o.colors("steel"), 4);
            var wind = o.color("wind");
            double S = o.num("seed"), D = META.duration;
            double fr = Math.Floor(t * 30 + 1e-6), ph = t / D, left = -META.origin[0] + 2;
            const double LEN = 36;

            // streaks of air peeling off the head and the fletching, stretching back and thinning
            beat(t, D, 9, S, r => r.range(0.14, 0.26), (age, life, r, _) =>
            {
                var k = age / life;
                var top = r.chance(0.5) ? -1 : 1;
                var from = r.chance(0.6) ? -3 : -LEN + 6;
                double x0 = from - age * r.range(160, 240), len = r.range(8, 16) * (0.5 + k), y = 0.5 + top * (r.range(3, 5) + k * r.range(1, 2.5));
                if (x0 - len < left) return;
                var c = k < 0.4 ? wind : mix(wind, DUSK, (k - 0.4) * 1.2);
                p.line(x0, y, x0 - len, y, colorFn(u => u < 0.25 && k < 0.4 ? mix(wind, WHITE, 0.5) : c), alphaFn(u => u < 0.65 ? 1 : (1 - u) / 0.35));
            });
            // little eddies spinning off the feathers
            beat(t, D, 6, S + 3, r => r.range(0.15, 0.25), (age, life, r, _) =>
            {
                var k = age / life;
                double cx = -LEN - 2 - age * r.range(100, 150), cy = 0.5 + r.sign() * r.range(2, 4), a = age * 30 + r.range(0, TAU), rr = 1.2 + k * 1.5;
                if (cx < left + 4) return;
                for (var i = 0; i < 4; i++) p.dot(cx + cos(a + i * 0.5) * rr, cy + sin(a + i * 0.5) * rr, wind, (1 - k) * (1 - i * 0.2));
            });

            // the shaft with a lit top line
            p.line(-LEN + 11, 0, -7, 0, W[2]);
            for (var x = -LEN + 14; x < -8; x += 6) p.px(x, 0, W[3]);
            // the fletching flutters through its poses, faster than the frame rate can quite catch
            var pose = FLETCH[(int)Math.Floor(rand(fr, S) * 3)];
            p.sprite(pose, new Dictionary<char, int> { ['a'] = PL[2], ['A'] = PL[3], ['c'] = PL[0], ['C'] = PL[1], ['k'] = W[1], ['n'] = W[0] }, -LEN, -3);
            // the binding and the broadhead: a lit upper bevel, a shaded lower one, a white point
            p.sprite(HEAD, new Dictionary<char, int> { ['L'] = ST[3], ['s'] = ST[2], ['S'] = ST[2], ['d'] = ST[0], ['D'] = ST[1], ['b'] = W[0], ['W'] = WHITE }, -7, -2);
            // a glint runs down the blade now and then
            var g = (ph * 2) % 1;
            if (g < 0.25) sparkle(p, -5 + g * 16, -1, 1 + round(2 * sin((g / 0.25) * Math.PI)), WHITE, ST[3], 0.25);
        }
    }
}
