// The coin's pop (a white disc, then a ring and stars) and the trails of flying coins adapt Sprite Fusion's
// open-source pickup (https://www.spritefusion.com/pixel-art-vfx/pickup), MIT License, Copyright (c) 2026 Hugo Duprez.
// port-of: src/fx/ui/coin-collect.js@7bed56e70ec15538b8147f3f8caf16fd2811993b
using System;
using System.Collections.Generic;
using static PixelFx.Px;
using static PixelFx.Effects.UiLib;

namespace PixelFx.Effects
{
    public sealed class CoinCollect : Effect
    {
        public const string ID = "ui/coin-collect";
        private static readonly Meta META = new Meta
        {
            name = "Coin collect",
            desc = "A coin bursts into a fountain of spinning coins that hang, then zip one by one into a HUD counter that pops and ticks up, glints and folds away.",
            tags = new[] { "ui", "coins", "pickup", "reward", "hud", "counter", "one-shot" },
            size = new double[] { 176, 116 },
            origin = new double[] { 60, 102 },
            duration = 2.45,
            loop = false,
            fps = 30,
            bg = "ground",
            options = new Opts
            {
                ["palette"] = new[] { "#2a1405", "#5c3008", "#9a5a0e", "#d48e18", "#f5b92c", "#ffde5e", "#fff4bc", "#ffffff" },
                ["count"] = 10.0,
                ["from"] = 12.0,
                ["seed"] = 4.0,
            },
        };
        public override Meta meta => META;

        private const double POP = 0.3, FLY0 = 0.58, GAP = 0.075, FLY = 0.28, FOLD = 2.0, CY = -16;
        private const double HX = 50, HY = -88, HW = 60, HH = 22, IX = HX + 12, IY = HY + 11;
        private static readonly PanelColors INK = new PanelColors { outline = hex("#0d0a14"), rim = hex("#4a4060"), top = hex("#2a2338"), body = hex("#1e1929"), low = hex("#141019") };

        private static void coin(Painter p, int[] C, double x, double y, double r, double w, bool white = false)
        {
            double rx = Math.Max(0.7, r * w), ry = r;
            p.shade(x - rx - 1, y - ry - 1, x + rx + 1, y + ry + 1, (px, py, _) =>
            {
                double u = (px - x) / rx, v = (py - y) / ry, d = hypot(u, v);
                if (d > 1) return 0;
                double e = (1 - d) * Math.Min(rx * 1.6, ry);
                if (white) return e < 1 ? C[6] : WHITE;
                if (e < 1) return C[1];
                if (rx < 2) return v < -0.2 ? C[6] : v < 0.4 ? C[4] : C[3];
                if (e < 2) return u + v < -0.2 ? C[6] : C[3];
                if (Math.Abs(px - x) < 0.55 && Math.Abs(v) < 0.5) return C[3];
                if (px - x >= 0.55 && px - x < 1.55 && Math.Abs(v) < 0.5) return C[7];
                double l = -(u * 0.6 + v * 0.8);
                return l > 0.4 ? C[7] : l > 0.05 ? C[6] : l > -0.35 ? C[5] : C[4];
            });
        }

        private sealed class CoinItem
        {
            public double x, y, vx, vy, ph, spin, t0, fx, fy, bob;
            public int state;
            public readonly List<(double x, double y)> trail = new List<(double, double)>(8);
        }

        private int[] C;
        private Rng R;
        private Particles ps;
        private Lights lights;
        private CoinItem[] coins;
        private double t, bump, flash;
        private int count;
        private bool popped;
        private readonly double end = META.duration - 0.05;

        public override void create(Opts o)
        {
            C = fit(o.colors("palette"), 8);
            R = new Rng(o.num("seed", 4));
            int N = (int)clamp(round(o.num("count", 10)), 1, 12);
            ps = new Particles(new ParticlesOpts { rng = R, ground = _ => 0, sparks = new[] { C[7], C[6], C[5], C[3] } });
            lights = new Lights();
            coins = new CoinItem[N];
            for (int i = 0; i < N; i++)
            {
                double s = ((double)i / Math.Max(1, N - 1)) * 2 - 1;
                coins[i] = new CoinItem
                {
                    x = 0, y = CY, vx = s * R.range(55, 90) + R.range(-12, 12), vy = -R.range(170, 285),
                    ph = R.range(0, TAU), spin = R.range(9, 14) * R.sign(), state = 0, t0 = FLY0 + i * GAP, bob = R.range(0, TAU),
                };
            }
            t = 0; popped = false; count = (int)round(o.num("from", 12)); bump = 0; flash = 0;
        }

        public override void update(double dt, Opts o)
        {
            t += dt;
            if (!popped && t >= POP)
            {
                popped = true;
                lights.add(0, CY, 46, WHITE, 0.8, 0.14);
                lights.add(0, CY, 48, C[5], 0.6, 0.5);
                for (int i = 0; i < 14; i++)
                {
                    double an = (i / 14.0) * TAU + R.range(-0.2, 0.2), sp = R.range(80, 170);
                    ps.spawn(P.SPARK, cos(an) * 3, CY + sin(an) * 3, cos(an) * sp, sin(an) * sp - 30, R.range(0.15, 0.35));
                }
                int dustC = hex("#5a4f6e");
                for (int i = 0; i < 4; i++) ps.spawn(P.DUST, R.range(-6, 6), -1, R.sign() * R.range(15, 40), -R.range(2, 8), R.range(0.3, 0.5), dustC, R.range(1.5, 2.5));
                var starC = new[] { C[7], C[6], C[5] };
                for (int i = 0; i < 10; i++)
                {
                    double an = (i / 10.0) * TAU + R.range(-0.2, 0.2), sp = R.range(70, 130), down = sin(an) > 0 ? 0.25 : 1;
                    ps.spawn(P.STAR, cos(an) * 6, CY + sin(an) * 6, cos(an) * sp, sin(an) * sp * down, R.range(0.35, 0.6), R.pick(starC), i % 3 != 0 ? 0.6 : R.range(1.2, 2));
                }
            }
            var c76 = new[] { C[7], C[6] };
            foreach (var c in coins)
            {
                if (!popped || c.state == 3) continue;
                c.ph += c.spin * dt;
                if (c.state < 2)
                {
                    if (c.state == 0)
                    {
                        c.vy += 640 * dt;
                        c.vx -= c.vx * 2.2 * dt;
                        if (c.vy > 0) c.state = 1;
                    }
                    else
                    {
                        c.vy -= c.vy * 7 * dt;
                        c.vx -= c.vx * 4 * dt;
                    }
                    c.x += c.vx * dt;
                    c.y += c.vy * dt;
                    if (t >= c.t0) { c.state = 2; c.fx = c.x; c.fy = c.y + sin(t * 6 + c.bob) * 1.5; }
                }
                if (c.state == 2)
                {
                    double u = clamp((t - c.t0) / FLY), e = u * u, ome = 1 - e, mx = c.fx + (IX - c.fx) * 0.35, my = Math.Min(c.fy, IY) - 26;
                    c.x = ome * ome * c.fx + 2 * ome * e * mx + e * e * IX;
                    c.y = ome * ome * c.fy + 2 * ome * e * my + e * e * IY;
                    c.trail.Insert(0, (c.x, c.y));
                    if (c.trail.Count > 7) c.trail.RemoveAt(c.trail.Count - 1);
                    if (R.chance(0.25)) ps.spawn(P.STAR, c.x + R.range(-2, 2), c.y + R.range(-2, 2), R.range(-8, 8), R.range(-4, 10), R.range(0.2, 0.4), R.pick(c76), 0.6);
                    if (u >= 1)
                    {
                        c.state = 3;
                        count++;
                        bump = 1;
                        flash = 1;
                        lights.add(IX, IY, 26, C[5], 0.6, 0.25);
                        for (int i = 0; i < 3; i++)
                        {
                            double an = R.range(0, TAU), sp = R.range(18, 40);
                            ps.spawn(P.STAR, IX + cos(an) * 5, IY + sin(an) * 5, cos(an) * sp, sin(an) * sp, Math.Min(R.range(0.25, 0.45), end - t), R.pick(c76), i != 0 ? 0.6 : R.range(1.2, 1.8));
                        }
                    }
                }
            }
            bump = Math.Max(0, bump - dt / 0.14);
            flash = Math.Max(0, flash - dt / 0.07);
            ps.update(dt);
            lights.update(dt);
        }

        public override void drawBack(Painter p, double _t, Opts o)
        {
            double k = (t - POP) / 0.45;
            if (k > 0 && k < 1) band(p, 0, 0, 4 + 34 * ease.outCubic(k), 0.22, Math.Max(1, 3 * (1 - k)), 1.15 - k, C, (g) => sin(g) < 0);
            ps.draw(p, "back");
        }

        public override void draw(Painter p, double _t, Opts o)
        {
            double k = (t - POP) / 0.45;
            if (k > 0 && k < 1) band(p, 0, 0, 4 + 34 * ease.outCubic(k), 0.22, Math.Max(1, 3 * (1 - k)), 1.15 - k, C, (g) => sin(g) >= 0);
            if (t < POP + 0.02)
            {
                double y = CY + sin(t * 9) * 1.5, w = Math.Abs(cos(t * 7));
                p.ellipse(0, 0.5, 6 - 0.5 * sin(t * 9), 1.3, hex("#0d0a14"), 0.6);
                for (int i = 0; i < 2; i++)
                {
                    double an = t * 7 + i * Math.PI, ox = cos(an) * 11, oy = sin(an) * 3;
                    if (sin(an) < 0) p.px(ox, y + oy, C[4]);
                }
                coin(p, C, 0, y, 7, Math.Max(0.12, w), t > POP - 0.04);
                for (int i = 0; i < 2; i++)
                {
                    double an = t * 7 + i * Math.PI, ox = cos(an) * 11, oy = sin(an) * 3;
                    if (sin(an) >= 0) { p.px(ox, y + oy, C[7]); p.glow(ox, y + oy, 4, C[5], 0.4); }
                }
                p.glow(0, y, 20, C[5], 0.45 + 0.4 * seg(t, POP - 0.15, POP));
                if (t > 0.06 && t < 0.2) sparkle(p, -3, y - 3, 3.5 * sin(((t - 0.06) / 0.14) * Math.PI), C[7], C[6], 0.4);
            }
            double pk = (t - POP) / 0.1;
            if (pk > 0 && pk < 1) p.circle(0, CY, 13 * (1 - pk) + 1, pk < 0.5 ? WHITE : C[6]);
            double fk = (t - POP) / 0.2;
            if (fk > 0 && fk < 1) flare(p, 0, CY, 26 * pow(1 - fk, 1.5), 1 - fk, C);
            double rk = (t - POP - 0.03) / 0.35;
            if (rk > 0 && rk < 1) p.ring(0, CY, 6 + 22 * ease.outCubic(rk), Math.Max(1, 2 * (1 - rk)), rk < 0.3 ? WHITE : C[6], 1.2 - rk);
            foreach (var c in coins)
            {
                if (!popped || c.state == 3) continue;
                for (int i = 1; i < c.trail.Count; i++)
                    p.line(c.trail[i - 1].x, c.trail[i - 1].y, c.trail[i].x, c.trail[i].y, i < 3 ? C[6] : C[4], 1.2 - i / 7.0);
                double hover = c.state == 1 ? sin(t * 6 + c.bob) * 1.5 : 0, w = Math.Abs(cos(c.ph));
                coin(p, C, c.x, c.y + hover, 5, Math.Max(0.15, w));
                p.glow(c.x, c.y + hover, 10, C[5], c.state == 2 ? 0.5 : 0.32);
                double gl = (t * 1.7 + c.bob) % 1;
                if (c.state == 1 && gl < 0.12 && w > 0.5) sparkle(p, c.x - 1, c.y + hover - 2, 3 * sin((gl / 0.12) * Math.PI), C[7], C[6], 0.4);
            }
            double open = ease.outBack(seg(t, 0.06, 0.26), 2.2) * (1 - ease.inBack(seg(t, FOLD, FOLD + 0.2), 2));
            if (open > 0.04)
            {
                double h = HH * open, y0 = HY + (HH - h) / 2, sh = seg(t, 1.5, 1.76);
                panel(p, HX, y0, HW, h, INK, r: Math.Min(4, h / 2), shine: sh > 0 && sh < 1 ? HX - 6 + (HW + 16) * sh : null);
                if (open > 0.7)
                {
                    coin(p, C, IX, IY, 5.5 * (1 + 0.3 * bump), 1, flash > 0.5);
                    p.glow(IX, IY, 14, C[5], 0.25 + 0.4 * bump);
                    if (bump > 0) p.ring(IX, IY, 7 + 8 * (1 - bump), 1, bump > 0.6 ? WHITE : C[6], bump * 1.3);
                    double s = 2 * (1 + 0.22 * bump);
                    var word = spell("x" + count);
                    double W = word.w * s, H = 7 * s, x0 = IX + 9, ty = IY - H / 2;
                    var items = new List<WordItem>();
                    foreach (var L in word.letters) if (L.g != null) items.Add(new WordItem { g = L.g, x = x0 + L.x * s, y = ty, sx = s, sy = s, flash = flash > 0.5 ? 1 : 0 });
                    drawWord(p, items, new WordStyle { fill = new[] { C[4], C[5], C[6], C[7] }, edge = WHITE, under = C[3], outline = INK.outline, shadow = 0 });
                    if (bump > 0) p.glow(x0 + W / 2, IY, 16, C[5], 0.3 * bump);
                }
            }
            ps.draw(p, "front");
            lights.draw(p);
        }
    }
}
