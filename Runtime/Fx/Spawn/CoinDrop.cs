// The coin's spin (squashed toward its edge), glints and burst of light, and the soft smoke of the poof, follow
// Sprite Fusion's open-source pickup (https://www.spritefusion.com/pixel-art-vfx/pickup), MIT License,
// Copyright (c) 2026 Hugo Duprez.
// port-of: src/fx/spawn/coin-drop.js@82bdaf0e54c7d35a6f400ce69839830121e82415
using System;
using System.Collections.Generic;
using static PixelFx.Px;

namespace PixelFx.Effects
{
    public sealed class CoinDrop : Effect
    {
        public const string ID = "spawn/coin-drop";

        private static readonly Meta META = new Meta
        {
            name = "Coin drop",
            desc = "An enemy goes up in a soft poof and gold coins spin out of it, bounce with a glint on each hit, settle on the floor, twinkle, and wink out one by one.",
            tags = new[] { "spawn", "death", "loot", "coins", "gold", "drop", "pickup", "ground", "one-shot" },
            size = new double[] { 160, 88 },
            origin = new double[] { 80, 78 },
            duration = 3,
            loop = false,
            fps = 30,
            bg = "ground",
            options = new Opts
            {
                ["palette"] = new[] { "#2a1606", "#5c3208", "#9a5a0c", "#d48c14", "#f5b82a", "#ffe066", "#fff6c4", "#ffffff" },
                ["smoke"] = new[] { "#3a3450", "#6c6688", "#a8a2c0", "#dcd8ea" },
                ["coins"] = 7.0,
                ["seed"] = 23.0,
            },
        };

        public override Meta meta => META;

        private const double CY = -16;
        private static readonly string[] COIN = { "..oooo..", ".ohhlmo.", "ohlmmmdo", "ohmdhmdo", "olmdhmdo", "olmmmmdo", ".oddddo.", "..oooo.." };
        private static readonly string[] FLAT = { ".lhhhl.", "olmmmdo", ".odddo." };

        private sealed class SmokeBall
        {
            public double x, y, vx, vy, r, life, max;
        }

        private sealed class CoinItem
        {
            public double x, y, vx, vy, ph, w, @out, glint, born, restAt;
            public bool rest, gone;
            public int hits;
        }

        private int[] C, SM;
        private Dictionary<char, int> PAL;
        private Rng R;
        private Particles ps;
        private Lights lights;
        private List<CoinItem> coins;
        private List<SmokeBall> balls;
        private double t;

        private void drawCoin(Painter p, double x, double y, double ph)
        {
            double c = cos(ph), sx = Math.Abs(c);
            if (sx < 0.28)
            {
                for (var dy = -3; dy <= 3; dy++) p.px(x, y + dy, Math.Abs(dy) == 3 ? C[1] : dy < 0 ? C[6] : C[5]);
                if (sx > 0.12) for (var dy = -2; dy <= 2; dy++) p.px(x + (c > 0 ? 1 : -1), y + dy, C[3]);
                return;
            }
            double half = 4 * sx;
            for (var px = (int)Math.Floor(x - half); px < Math.Ceiling(x + half); px++)
            {
                int col = (int)Math.Floor((px + 0.5 - x) / sx + 4);
                if (col < 0 || col > 7) continue;
                if (c < 0) col = 7 - col;
                for (var row = 0; row < 8; row++)
                {
                    char ch = COIN[row][col];
                    if (ch != '.') p.px(px, round(y - 4 + row), PAL[ch]);
                }
            }
        }

        public override void create(Opts o)
        {
            C = fit(o.colors("palette"), 8);
            SM = fit(o.colors("smoke"), 4);
            R = new Rng(o.num("seed", 23));
            PAL = new Dictionary<char, int> { ['o'] = C[1], ['h'] = C[6], ['l'] = C[5], ['m'] = C[4], ['d'] = C[3] };
            ps = new Particles(new ParticlesOpts { rng = R, ground = _ => 0, sparks = new[] { WHITE, C[6], C[5], C[3] } });
            lights = new Lights();
            coins = new List<CoinItem>();
            balls = new List<SmokeBall>(10);
            for (var i = 0; i < 10; i++)
            {
                double a = (i / 10.0) * TAU + R.range(-0.25, 0.25), sp = R.range(60, 100), life = R.range(0.55, 0.85);
                balls.Add(new SmokeBall { x = cos(a) * 2, y = CY + sin(a) * 2, vx = cos(a) * sp, vy = sin(a) * sp * 0.7 - 10, r = R.range(4, 6), life = life, max = life });
            }
            int n = (int)o.num("coins", 7);
            for (var i = 0; i < n; i++)
            {
                double u = n > 1 ? (double)i / (n - 1) - 0.5 : 0, a = -PI / 2 + u * 1.6 + R.range(-0.1, 0.1), sp = R.range(230, 300);
                coins.Add(new CoinItem
                {
                    x = R.range(-3, 3),
                    y = CY,
                    vx = cos(a) * sp * 0.4,
                    vy = sin(a) * sp,
                    ph = R.range(0, TAU),
                    w = R.range(9, 15) * R.sign(),
                    @out = 2.15 + i * 0.07 + R.range(0, 0.1),
                    glint = R.range(1.2, 1.9),
                    born = R.range(0.04, 0.12),
                });
            }
            for (var i = 0; i < 8; i++)
            {
                double a = R.range(0, TAU), sp = R.range(50, 120);
                ps.spawn(P.STAR, 0, CY, cos(a) * sp, sin(a) * sp - 20, R.range(0.3, 0.6), R.pick(new[] { WHITE, C[6], C[5] }), R.range(0.8, 1.8));
            }
            lights.add(0, CY, 44, C[4], 0.7, 0.4);
            lights.add(0, CY, 20, WHITE, 0.7, 0.1);
            t = 0;
        }

        public override void update(double dt, Opts o)
        {
            t += dt;
            for (var i = balls.Count - 1; i >= 0; i--)
            {
                var b = balls[i];
                if ((b.life -= dt) <= 0) { balls.RemoveAt(i); continue; }
                b.vx -= b.vx * 7 * dt;
                b.vy -= b.vy * 7 * dt + 26 * dt;
                b.x += b.vx * dt;
                b.y += b.vy * dt;
            }
            foreach (var c in coins)
            {
                if (!c.gone && t >= c.@out)
                {
                    c.gone = true;
                    for (var j = 0; j < 5; j++)
                    {
                        double a = R.range(-PI, 0), sp = R.range(25, 60);
                        ps.spawn(P.STAR, c.x, -3, cos(a) * sp, sin(a) * sp, R.range(0.3, 0.55), R.pick(new[] { WHITE, C[6], C[5] }), R.range(0.7, 1.4));
                    }
                    lights.add(c.x, -3, 14, C[5], 0.6, 0.2);
                }
                if (t < c.born || t > c.@out || c.rest) continue;
                c.vy += 820 * dt;
                c.vx -= c.vx * 0.4 * dt;
                c.x += c.vx * dt;
                c.y += c.vy * dt;
                c.ph += c.w * dt;
                if (c.y >= -1.5 && c.vy > 0)
                {
                    c.y = -1.5;
                    c.hits++;
                    ps.spawn(P.STAR, c.x, -3, 0, -8, 0.25, WHITE, c.hits == 1 ? 2.2 : 1.4);
                    for (var j = 0; j < 2; j++) ps.spawn(P.DUST, c.x + R.range(-1, 1), -0.5, R.sign() * R.range(8, 24), -R.range(2, 8), R.range(0.25, 0.45), SM[1], R.range(1, 1.8));
                    lights.add(c.x, -3, 12, C[5], 0.5, 0.15);
                    if (c.vy > 110) { c.vy *= -0.45; c.vx *= 0.7; c.w = c.w * 0.8 + R.range(-2, 2); }
                    else { c.rest = true; c.vx = c.vy = 0; c.restAt = t; }
                }
            }
            ps.update(dt);
            lights.update(dt);
        }

        public override void drawBack(Painter p, double _t, Opts o)
        {
            foreach (var c in coins) if (c.rest && t < c.@out) p.glow(c.x, -1, 7, C[4], 0.18);
            ps.draw(p, "back");
        }

        public override void draw(Painter p, double _t, Opts o)
        {
            for (var layer = 0; layer < 3; layer++)
                foreach (var b in balls)
                {
                    double age = b.max - b.life, k = b.life / b.max, r = b.r * (0.6 + 0.6 * ease.outCubic(clamp(age / 0.2))) * (k < 0.35 ? k / 0.35 : 1);
                    if (r < 0.6) continue;
                    if (layer == 0) p.disc(b.x + r * 0.15, b.y + r * 0.2, r, SM[1], 0.8);
                    else if (layer == 1) p.disc(b.x - r * 0.06, b.y - r * 0.08, r * 0.86, b.y > CY + 2 ? SM[1] : SM[2], 0.85);
                    else if (b.y < CY + 2) p.disc(b.x - r * 0.28, b.y - r * 0.34, r * 0.4, SM[3], 0.85);
                }
            if (t < 0.07)
            {
                double k = t / 0.07;
                p.circle(0, CY, 8 + 2 * k, C[6]);
                p.circle(0, CY, 6 + 2 * k, WHITE);
                flare(p, 0, CY, 16 * (1 - k * 0.5), 1 - k, C);
            }
            foreach (var c in coins)
            {
                if (t < c.born || t > c.@out + 0.12) continue;
                if (t > c.@out)
                {
                    double k = (t - c.@out) / 0.12;
                    sparkle(p, c.x, -2, round(5 * (1 - k)), WHITE, C[5], 0.5);
                    p.ring(c.x, -3, 2 + 5 * ease.outCubic(k), 1, C[6], 1.1 - k);
                    continue;
                }
                if (c.rest)
                {
                    p.sprite(FLAT, PAL, round(c.x) - 3, -3);
                    p.glow(c.x, -2, 6, C[5], 0.25);
                    double g = ((t - c.restAt + c.glint) % 0.95) / 0.95;
                    if (g < 0.2) sparkle(p, c.x - 1, -3, round(3 * sin((g / 0.2) * PI)), WHITE, C[5], 0.4);
                }
                else
                {
                    drawCoin(p, c.x, c.y, c.ph);
                    p.glow(c.x, c.y, 8, C[4], 0.3);
                    if (Math.Abs(cos(c.ph)) > 0.96) p.px(c.x - 1, c.y - 2, WHITE);
                }
            }
            ps.draw(p, "front");
            lights.draw(p);
        }
    }
}
