// port-of: src/fx/ui/health-bar-hit.js@14c43a3c6f6b7f46b0827798ccb27c8aed5e23ce
using System;
using System.Collections.Generic;
using static PixelFx.Px;
using static PixelFx.Effects.UiLib;

namespace PixelFx.Effects
{
    public sealed class HealthBarHit : Effect
    {
        public const string ID = "ui/health-bar-hit";
        private static readonly Meta META = new Meta
        {
            name = "Health bar hit",
            desc = "A segmented health bar takes a hit: it jolts and dips, the lost chunk flashes white and sheds chips, holds, then drains away behind a sparking edge.",
            tags = new[] { "ui", "health", "hud", "damage", "bar", "one-shot" },
            size = new double[] { 160, 64 },
            origin = new double[] { 80, 30 },
            duration = 2.0,
            loop = false,
            fps = 30,
            bg = "dark",
            options = new Opts
            {
                ["palette"] = new[] { "#1a0508", "#4a0b12", "#8c1420", "#d42a2e", "#ff5a4a", "#ff9a86", "#ffd8cc", "#ffffff" },
                ["from"] = 0.8,
                ["to"] = 0.45,
                ["seed"] = 3.0,
            },
        };
        public override Meta meta => META;

        private const double HIT = 0.2, DRAIN = 0.62, DRAINED = 1.05, FOLD = 1.62;
        private const double BX = -48, BW = 104, BY = -4, BH = 8;
        private const int CELLS = 10;
        private static readonly int TRACK_COL = hex("#0d0a14"), TOP_BG = hex("#2a2338"), BOT_BG = hex("#191424");
        private static readonly PanelColors INK = new PanelColors { outline = hex("#0d0a14"), rim = hex("#4a4060"), top = hex("#2a2338"), body = hex("#1e1929"), low = hex("#141019") };

        private int[] C;
        private Rng R;
        private double fromVal, toVal, seed, t;
        private Particles ps;
        private Bits bits;
        private Lights lights;
        private int PALE;
        private Dictionary<char, int> pal, whitePal;
        private bool hit;

        private double ghostAt(double t) => t < DRAIN ? fromVal : fromVal - (fromVal - toVal) * ease.inOutQuad(seg(t, DRAIN, DRAINED));

        public override void create(Opts o)
        {
            C = fit(o.colors("palette"), 8);
            seed = o.num("seed", 3);
            R = new Rng(seed);
            fromVal = clamp(o.num("from", 0.8));
            toVal = clamp(Math.Min(o.num("to", 0.45), fromVal));
            ps = new Particles(new ParticlesOpts { rng = R, sparks = new[] { C[7], C[6], C[5], C[3] } });
            bits = new Bits();
            lights = new Lights();
            PALE = mix(C[6], hex("#ffe9a8"), 0.5);
            pal = heartPal(C);
            whitePal = new Dictionary<char, int> { ['k'] = 0, ['w'] = WHITE, ['h'] = WHITE, ['o'] = WHITE, ['m'] = WHITE, ['d'] = C[6] };
            t = 0; hit = false;
        }

        public override void update(double dt, Opts o)
        {
            t += dt;
            if (!hit && t >= HIT)
            {
                hit = true;
                lights.add(BX + (BW * (toVal + fromVal)) / 2, BY + 4, 50, C[5], 0.7, 0.3);
                lights.add(BX + (BW * (toVal + fromVal)) / 2, BY + 4, 24, WHITE, 0.6, 0.08);
                var chipCols = new[] { C[7], C[6], C[5], C[4] };
                for (int i = 0; i < 12; i++)
                {
                    double x = BX + BW * R.range(toVal, fromVal), an = -Math.PI / 2 + R.range(-1.2, 1.2), sp = R.range(50, 130);
                    bits.add(new Bit
                    {
                        kind = B.SHARD, x = x, y = BY + R.range(1, 7), vx = cos(an) * sp, vy = sin(an) * sp,
                        g = 0.45, drag = 1.2, life = R.range(0.35, 0.6), a = R.range(0, TAU), va = R.range(-20, 20), s = R.range(1.5, 3), c = R.pick(chipCols),
                    });
                }
                for (int i = 0; i < 10; i++)
                {
                    double an = R.range(0, TAU), sp = R.range(60, 160);
                    ps.spawn(P.SPARK, BX + BW * R.range(toVal, fromVal), BY + 4, cos(an) * sp, sin(an) * sp * 0.6 - 30, R.range(0.12, 0.26));
                }
            }
            if (t > DRAIN && t < DRAINED && R.chance(0.5))
            {
                double x = BX + BW * ghostAt(t);
                ps.spawn(P.SPARK, x, BY + R.range(1, 7), R.range(-20, 60), -R.range(20, 70), R.range(0.1, 0.22));
            }
            bits.update(dt);
            ps.update(dt);
            lights.update(dt);
        }

        public override void draw(Painter p, double _t, Opts o)
        {
            var (jx, jy) = shake(t, 3, HIT, 0.28, seed);
            int dip = t > HIT ? (int)round(3 * Math.Exp(-(t - HIT) * 10) * cos((t - HIT) * 24)) : 0;
            double open = ease.outBack(seg(t, 0, 0.14), 2) * (1 - ease.inBack(seg(t, FOLD, FOLD + 0.18), 2));
            if (open > 0.04)
            {
                double ox = jx, oy = jy + dip, h = 18 * open, y0 = -9 + (18 - h) / 2;
                bool red = t >= HIT && t < HIT + 0.07;
                var col = red ? new PanelColors { outline = C[4], rim = C[6], top = INK.top, body = INK.body, low = INK.low } : INK;
                panel(p, BX - 22 + ox, y0 + oy, BW + 26, h, col, r: Math.Min(5, h / 2));
                if (open > 0.75)
                {
                    double val = t < HIT ? fromVal : toVal, ghost = t < HIT ? fromVal : ghostAt(t);
                    bool white = t >= HIT && t < HIT + 0.07;
                    p.rect(BX + ox, BY + oy, BW, BH, TRACK_COL);
                    p.shade(BX + ox, BY + oy, BX + BW + ox, BY + BH + oy, (x, y, _) =>
                    {
                        double u = (x - BX - ox) / BW, v = y - BY - oy;
                        if (u < val) return v < 1 ? C[6] : v < 2 ? C[5] : v < 5 ? C[4] : v < 7 ? C[3] : C[2];
                        if (u < ghost) return white ? WHITE : v < 1 ? WHITE : v < 6 ? PALE : C[5];
                        return v < 1 ? TOP_BG : BOT_BG;
                    });
                    for (int i = 1; i < CELLS; i++) p.rect(BX + ox + round((BW * i) / CELLS), BY + oy, 1, BH, TRACK_COL);
                    if (t > HIT) p.rect(BX + ox + round(BW * val) - 1, BY + oy, 1, BH, C[7]);
                    if (t > DRAIN && t < DRAINED)
                    {
                        double gx = BX + ox + BW * ghost;
                        p.rect(gx - 1, BY + oy - 1, 2, BH + 2, WHITE);
                        p.glow(gx, BY + oy + 4, 10, C[5], 0.6);
                    }
                    p.glow(BX + ox + BW * val * 0.5, BY + oy + 4, BW * 0.4, C[3], 0.12);
                    double hk = t - HIT;
                    int hop = hk > 0 ? (int)round(-3 * Math.Exp(-hk * 12) * Math.Abs(cos(hk * 22))) : 0;
                    p.sprite(HEART, pal, BX - 17 + ox, oy - 6 + hop);
                    if (hk > 0 && hk < 0.07) p.sprite(HEART, whitePal, BX - 17 + ox, oy - 6 + hop);
                    p.glow(BX - 11 + ox, oy, 10, C[4], 0.25 + (hk > 0 && hk < 0.2 ? 0.4 : 0));
                    if (t < HIT && (t * 2.5) % 1 < 0.3) sparkle(p, BX - 14 + ox, oy - 3, 2, C[7], C[6], 0.3);
                }
            }
            bits.draw(p);
            ps.draw(p);
            lights.draw(p);
        }
    }
}
