// port-of: src/fx/scifi/glitch.js@55da9344b2f859b41d3970892c50d8daec636bf6
using System;
using System.Collections.Generic;
using static PixelFx.Px;

namespace PixelFx.Effects
{
    public sealed class Glitch : Effect
    {
        public const string ID = "scifi/glitch";

        private static readonly Meta META = new Meta
        {
            name = "Glitch",
            desc = "The hero's signal breaks up in bursts: an RGB split, slices torn sideways, rows smeared out, junk blocks and dead pixels, then snaps back clean.",
            tags = new[] { "scifi", "glitch", "digital", "corrupt", "hologram", "status", "loop" },
            size = new double[] { 88, 64 },
            origin = new double[] { 44, 54 },
            duration = 2.4,
            loop = true,
            fps = 30,
            bg = "ground",
            actor = 2,
            options = new Opts { ["palette"] = new[] { "#14101f", "#3b1f5c", "#ff2e63", "#ff7aa8", "#2ef2ff", "#b4fbff", "#ffffff" }, ["seed"] = 7.0 },
        };

        public override Meta meta => META;

        private static readonly Pose TWITCH_A = Pose.of("turn", 0.3, "lean", 3, "crouch", 1, "fx", 13, "fy", -31, "bx", 6, "by", -14, "hx", 1);
        private static readonly Pose TWITCH_B = Pose.of("turn", 1.2, "lean", -3, "crouch", 0, "fx", -9, "fy", -14, "bx", 14, "by", -31, "hx", -1);
        private static readonly Pose FINE = new Pose();

        private static readonly Act ACT = new Act
        {
            onBody = true,
            poses = new List<Key>
            {
                new Key(0, FINE),
                new Key(0.3, TWITCH_A, "snap"),
                new Key(0.37, TWITCH_B, "snap"),
                new Key(0.44, TWITCH_A, "snap"),
                new Key(0.53, FINE, "snap"),
                new Key(1.1, TWITCH_B, "snap"),
                new Key(1.23, FINE, "snap"),
                new Key(1.7, TWITCH_A, "snap"),
                new Key(1.8, TWITCH_B.with(Pose.of("crouch", 3)), "snap"),
                new Key(1.9, TWITCH_A, "snap"),
                new Key(2, TWITCH_B, "snap"),
                new Key(2.07, FINE, "snap"),
                new Key(2.4, FINE),
            },
        };

        public override Act act => ACT;

        private const int FPS = 30, NF = 72; // Math.round(2.4 * 30)
        private static readonly (int a, int b, double k)[] BURSTS = { (9, 16, 0.8), (33, 37, 0.5), (51, 62, 1) };

        public override double actorAlpha(double t, Opts o) => 0;

        public override void draw(Painter p, double t, Opts o)
        {
            var C = fit(o.colors("palette"), 7);
            var A = o.as_<Actor>("actor");
            double S = o.num("seed", 7);
            int RED = C[2], CYAN = C[4], f = ((int)Math.Floor(t * FPS + 1e-6)) % NF;
            int mw = A.mask.w, mh = A.mask.h;
            (int a, int b, double k)? burst = null;
            foreach (var br in BURSTS) if (f >= br.a && f <= br.b) { burst = br; break; }
            double k = burst?.k ?? 0;
            double r1(double n1) => rand(S, f, n1);
            double r2(double n1, double n2) => rand(S, f, n1, n2);

            int split = burst.HasValue ? roundi(1 + r1(1) * 3 * k) * (r1(2) < 0.5 ? -1 : 1) : 0;
            var tears = new List<(int y0, int h, int dx, double tint)>();
            if (burst.HasValue)
                for (var i = 0; i < 1 + (int)Math.Floor(r1(3) * 4 * k); i++)
                    tears.Add(((int)(A.y + Math.Floor(r2(4, i) * mh)), 1 + (int)Math.Floor(r2(5, i) * 5), roundi((r2(6, i) - 0.5) * 16 * k), r2(7, i)));
            if (!burst.HasValue && r1(8) < 0.07) tears.Add(((int)(A.y + Math.Floor(r1(9) * mh)), 1, r1(10) < 0.5 ? -2 : 2, 1));
            bool interlace = burst.HasValue && r1(11) < 0.3;
            int roll = burst.HasValue && r1(12) < 0.15 ? -2 - (int)Math.Floor(r1(13) * 2) : 0;
            bool poster = burst.HasValue && r1(14) < 0.15 * k;

            (int dx, double tint)? tearAt(int y)
            {
                foreach (var tr in tears) if (y >= tr.y0 && y < tr.y0 + tr.h) return (tr.dx, tr.tint);
                return null;
            }

            double bar = A.y + ((t / META.duration) * 2 * (mh + 12)) % (mh + 12) - 6;

            if (split != 0)
                for (var my = 0; my < mh; my++)
                    for (var mx = 0; mx < mw; mx++)
                    {
                        if (A.mask.data[my * mw + mx] == 0) continue;
                        double y = A.y + my + roll;
                        var tr = tearAt((int)(A.y + my));
                        int dx = tr?.dx ?? 0;
                        p.px(A.x + mx + dx - split, y, RED);
                        p.px(A.x + mx + dx + split, y, CYAN);
                    }

            for (var my = 0; my < mh; my++)
            {
                int ry = (int)(A.y + my);
                double y = ry + roll;
                if (interlace && (my & 1) != 0) continue;
                var tr = tearAt(ry);
                int dx = tr?.dx ?? 0;
                int tint = tr.HasValue && tr.Value.tint < 0.35 ? (tr.Value.tint < 0.18 ? RED : CYAN) : 0;
                double near = Math.Abs(ry - bar);
                for (var mx = 0; mx < mw; mx++)
                {
                    int c = A.pixels[my * mw + mx];
                    if (c == 0) continue;
                    int col = c;
                    if (poster) col = luma(c) > 0.32 ? C[5] : C[1];
                    else if (tint != 0) col = mix(c, tint, 0.6);
                    else if (near < 1) col = mix(c, C[5], 0.35);
                    p.px(A.x + mx + dx, y, col);
                }
                if (tr.HasValue && Math.Abs(dx) > 2 && rand(S, f, ry) < 0.6)
                {
                    bool right = dx > 0;
                    int mx = -1;
                    if (right) { for (var i = 0; i < mw; i++) if (A.mask.data[my * mw + mw - 1 - i] != 0) { mx = mw - 1 - i; break; } }
                    else { for (var i = 0; i < mw; i++) if (A.mask.data[my * mw + i] != 0) { mx = i; break; } }
                    if (mx >= 0 && mx < mw)
                    {
                        int c = A.pixels[my * mw + mx], L = 4 + (int)Math.Floor(rand(S, f, ry, 1) * 10);
                        for (var i = 1; i <= L; i++) p.dot(A.x + mx + dx + (right ? i : -i), y, c, 1 - (double)i / (L + 1));
                    }
                }
            }

            if (roll != 0)
                for (var my = 0; my < -roll; my++)
                    for (var mx = 0; mx < mw; mx++)
                    {
                        int c = A.pixels[my * mw + mx];
                        if (c != 0 && ((mx + my) & 1) != 0) p.px(A.x + mx, A.y + mh + roll + my, mix(c, C[1], 0.5));
                    }

            if (burst.HasValue)
                for (var i = 0; i < 2 + (int)Math.Floor(r1(20) * 5 * k); i++)
                {
                    int w = 2 + (int)Math.Floor(r2(21, i) * 9), h = 1 + (int)Math.Floor(r2(22, i) * 3);
                    double x = A.x - 6 + Math.Floor(r2(23, i) * (mw + 12)), y = A.y + Math.Floor(r2(24, i) * mh);
                    int c = new[] { WHITE, RED, CYAN, C[5], C[3] }[(int)Math.Floor(r2(25, i) * 5)];
                    if (r2(26, i) < 0.4)
                    {
                        for (var yy = 0; yy < h; yy++)
                            for (var xx = 0; xx < w; xx++) p.px(x + xx, y + yy, ((xx + yy) & 1) != 0 ? c : C[0]);
                    }
                    else p.rect(x, y, w, h, c);
                }

            foreach (var (a, b, kk) in BURSTS)
            {
                int age = (f - a + NF) % NF;
                if (age > b - a + 8) continue;
                for (var i = 0; i < 10 * kk; i++)
                {
                    int life = 4 + (int)Math.Floor(rand(S, a, i) * 6), at = (int)Math.Floor(rand(S, a, i, 1) * (b - a + 1)), q = age - at;
                    if (q < 0 || q > life || (q > life / 2.0 && (q & 1) != 0)) continue;
                    double x0 = A.x + rand(S, a, i, 2) * mw, y0 = A.y + rand(S, a, i, 3) * mh;
                    int side = rand(S, a, i, 4) < 0.5 ? -1 : 1;
                    p.px(x0 + side * q * (1 + rand(S, a, i, 5) * 2), y0 - q * 0.5, new[] { WHITE, RED, CYAN }[i % 3]);
                }
            }

            if (burst.HasValue)
            {
                if (f == burst.Value.a) p.glow(A.x + mw / 2.0, A.y + mh / 2.0, 26, C[5], 0.4);
                p.glow(A.x + mw / 2.0 - split * 4, A.y + mh / 2.0, 18, RED, 0.18 * k);
                p.glow(A.x + mw / 2.0 + split * 4, A.y + mh / 2.0, 18, CYAN, 0.18 * k);
            }
            if (Math.Abs(bar - (A.y + mh / 2.0)) < mh / 2.0 + 3) p.glowLine(A.x - 2, bar, A.x + mw + 2, bar, 4, C[4], 0.12);
        }
    }
}
