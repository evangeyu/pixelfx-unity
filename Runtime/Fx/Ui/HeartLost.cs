// port-of: src/fx/ui/heart-lost.js@dc4ffa2c6ab6c786823cdddf7d4d83752cd66dd3
using System;
using static PixelFx.Px;
using static PixelFx.Effects.UiLib;

namespace PixelFx.Effects
{
    public sealed class HeartLost : Effect
    {
        public const string ID = "ui/heart-lost";
        private static readonly Meta META = new Meta
        {
            name = "Heart lost",
            desc = "A HUD heart is hit: it flashes white and jolts, a crack runs down it, it splits into two halves that tumble away, leaving an empty socket that fades.",
            tags = new[] { "ui", "health", "heart", "hud", "damage", "one-shot" },
            size = new double[] { 96, 88 },
            origin = new double[] { 48, 34 },
            duration = 1.5,
            loop = false,
            fps = 30,
            bg = "dark",
            options = new Opts
            {
                ["palette"] = new[] { "#1a0508", "#4a0b12", "#8c1420", "#d42a2e", "#ff5a4a", "#ff9a86", "#ffd8cc", "#ffffff" },
                ["seed"] = 5.0,
            },
        };
        public override Meta meta => META;

        private const double HIT = 0.14, CRACK = 0.24, SPLIT = 0.5, OX = -9.5, OY = -8;
        private const int MW = 19, MH = 16;
        private static readonly string[] MASK =
        {
            "....xxxx...xxxx....",
            "..xxxxxxx.xxxxxxx..",
            ".xxxxxxxxxxxxxxxxx.",
            "xxxxxxxxxxxxxxxxxxx",
            "xxxxxxxxxxxxxxxxxxx",
            "xxxxxxxxxxxxxxxxxxx",
            "xxxxxxxxxxxxxxxxxxx",
            ".xxxxxxxxxxxxxxxxx.",
            "..xxxxxxxxxxxxxxx..",
            "...xxxxxxxxxxxxx...",
            "....xxxxxxxxxxx....",
            ".....xxxxxxxxx.....",
            "......xxxxxxx......",
            ".......xxxxx.......",
            "........xxx........",
            ".........x.........",
        };
        private static readonly int[] CRACK_X = { 9, 9, 10, 9, 8, 8, 9, 10, 10, 9, 8, 9, 9, 10, 9, 9 };
        private static readonly int[] SOCKET = { hex("#0d0a14"), hex("#2a2338"), hex("#3c3350") };

        private static bool inMask(int i, int j) => i >= 0 && j >= 0 && i < MW && j < MH && MASK[j][i] == 'x';

        private static int shadeAt(int[] C, int i, int j)
        {
            double u = (i - 9) / 9.5, v = (j - 7) / 8.0;
            if ((i == 3 || i == 4) && (j == 2 || j == 3) && !(i == 4 && j == 3)) return WHITE;
            if (i >= 2 && i <= 5 && j >= 2 && j <= 5 && u + v < -0.75) return C[5];
            double l = -(u * 0.55 + v * 0.65);
            return l > 0.25 ? C[4] : l > -0.3 ? C[3] : l > -0.6 ? C[2] : C[1];
        }

        private static void drawPart(Painter p, int[] C, int side, double x, double y, double a, bool white, double crackK, double alpha)
        {
            double ca = cos(a), sa = sin(a), px0 = side < 0 ? -4.5 : side > 0 ? 4.5 : 0, py0 = 0;
            bool own(int i, int j) => inMask(i, j) && (side == 0 || (side < 0 ? i < CRACK_X[j] : i >= CRACK_X[j]));
            p.shade(x - 13, y - 13, x + 13, y + 13, (sx, sy, @out) =>
            {
                double dx = sx - x, dy = sy - y, lx = dx * ca + dy * sa + px0, ly = -dx * sa + dy * ca + py0;
                int i = (int)Math.Floor(lx - OX), j = (int)Math.Floor(ly - OY);
                if (!own(i, j)) return 0;
                @out.a = alpha;
                bool edge = !own(i - 1, j) || !own(i + 1, j) || !own(i, j - 1) || !own(i, j + 1);
                if (white) return edge ? C[6] : WHITE;
                if (edge) return C[0];
                if (side == 0 && (double)j / MH < crackK)
                {
                    if (i == CRACK_X[j]) return C[0];
                    if (i == CRACK_X[j] - 1) return C[6];
                }
                return shadeAt(C, i, j);
            });
        }

        private sealed class Half
        {
            public int s;
            public double x, y, vx, vy, a, va;
        }

        private int[] C;
        private double seed, t;
        private Rng R;
        private Particles ps;
        private Bits bits;
        private Lights lights;
        private Half[] halves;
        private bool hit, split, gone;
        private readonly double end = META.duration - 0.05;

        public override void create(Opts o)
        {
            C = fit(o.colors("palette"), 8);
            seed = o.num("seed", 5);
            R = new Rng(seed);
            ps = new Particles(new ParticlesOpts { rng = R, sparks = new[] { C[7], C[6], C[5], C[3] } });
            bits = new Bits();
            lights = new Lights();
            halves = new Half[2];
            int[] signs = { -1, 1 };
            for (int i = 0; i < 2; i++)
            {
                int s = signs[i];
                halves[i] = new Half { s = s, x = s * 4.5, y = 0, vx = s * R.range(55, 70), vy = -R.range(60, 80), a = 0, va = s * R.range(2.2, 3.2) };
            }
            t = 0; hit = false; split = false; gone = false;
        }

        public override void update(double dt, Opts o)
        {
            t += dt;
            if (!hit && t >= HIT)
            {
                hit = true;
                lights.add(0, 0, 40, C[5], 0.6, 0.3);
                for (int i = 0; i < 8; i++)
                {
                    double an = R.range(0, TAU), sp = R.range(80, 170);
                    ps.spawn(P.SPARK, cos(an) * 9, sin(an) * 7, cos(an) * sp, sin(an) * sp - 30, R.range(0.1, 0.22));
                }
            }
            if (!split && t >= SPLIT)
            {
                split = true;
                lights.add(0, 0, 44, WHITE, 0.6, 0.12);
                lights.add(0, 0, 50, C[5], 0.5, 0.4);
                var shardC = new[] { C[6], C[5], C[4], C[3] };
                for (int i = 0; i < 12; i++)
                {
                    int j = R.Int(1, 14);
                    double an = -Math.PI / 2 + R.range(-1.4, 1.4), sp = R.range(40, 100);
                    bits.add(new Bit
                    {
                        kind = B.SHARD, x = CRACK_X[j] + OX, y = j + OY, vx = cos(an) * sp, vy = sin(an) * sp,
                        g = 0.5, drag = 1, life = R.range(0.35, 0.55), a = R.range(0, TAU), va = R.range(-20, 20), s = R.range(1.5, 3), c = R.pick(shardC),
                    });
                }
                for (int i = 0; i < 5; i++) ps.spawn(P.DUST, R.range(-2, 2), R.range(-6, 6), R.range(-25, 25), R.range(-20, 5), R.range(0.35, 0.6), C[2], R.range(2, 3.5));
                var starC = new[] { C[7], C[6] };
                for (int i = 0; i < 6; i++)
                {
                    double an = R.range(0, TAU), sp = R.range(30, 70);
                    ps.spawn(P.STAR, cos(an) * 4, sin(an) * 4, cos(an) * sp, sin(an) * sp, R.range(0.25, 0.45), R.pick(starC), (i & 1) != 0 ? 0.6 : 1.4);
                }
            }
            if (split && !gone && t >= 0.95)
            {
                gone = true;
                var sc = new[] { C[7], C[6], C[5] };
                foreach (var h in halves)
                    for (int i = 0; i < 5; i++)
                    {
                        double an = R.range(0, TAU), sp = R.range(20, 50);
                        ps.spawn(P.STAR, h.x + cos(an) * 4, h.y + sin(an) * 4, cos(an) * sp, sin(an) * sp - 10, Math.Min(R.range(0.2, 0.35), end - t), R.pick(sc), i != 0 ? 0.6 : 1.3);
                    }
            }
            if (split)
                foreach (var h in halves)
                {
                    h.vy += 520 * dt;
                    h.vx -= h.vx * 0.6 * dt;
                    h.x += h.vx * dt;
                    h.y += h.vy * dt;
                    h.a += h.va * dt;
                    if (t < 0.92 && R.chance(0.05))
                        ps.spawn(P.EMBER, h.x, h.y, R.range(-10, 10), R.range(-10, 5), Math.Min(R.range(0.3, 0.5), end - t), C[4], 1);
                }
            bits.update(dt);
            ps.update(dt);
            lights.update(dt);
        }

        public override void draw(Painter p, double _t, Opts o)
        {
            var (jx, jy) = shake(t, 3, HIT, 0.25, seed);
            int tremble = t > CRACK && t < SPLIT ? (int)round(sin(t * 90)) : 0;
            double sk = seg(t, SPLIT - 0.05, SPLIT + 0.1) * (1 - seg(t, 1.15, 1.4));
            if (sk > 0)
                p.shade(-12, -10, 12, 10, (sx, sy, @out) =>
                {
                    int i = (int)Math.Floor(sx - OX), j = (int)Math.Floor(sy - OY);
                    if (!inMask(i, j)) return 0;
                    @out.a = sk;
                    bool edge = !inMask(i - 1, j) || !inMask(i + 1, j) || !inMask(i, j - 1) || !inMask(i, j + 1);
                    return edge ? SOCKET[2] : j < 3 ? SOCKET[1] : SOCKET[0];
                });
            if (t < SPLIT)
            {
                double beat = t < HIT ? 1 + 0.08 * Math.Max(0, sin(t * 22)) : 1;
                bool white = t >= HIT && t < HIT + 0.07;
                drawPart(p, C, 0, jx + tremble, jy, 0, white, seg(t, CRACK, SPLIT - 0.06), 1);
                p.glow(0, 0, 18 * beat, C[4], 0.3 + (white ? 0.5 : 0));
                if (t < HIT) sparkle(p, -6, -5, 2.5 * Math.Max(0, sin(t * 22)), C[7], C[6], 0.3);
            }
            else
            {
                double fade = 1 - seg(t, 0.9, 1.0);
                bool white = t < SPLIT + 0.05;
                if (fade > 0) foreach (var h in halves) drawPart(p, C, h.s, h.x, h.y, h.a, white, 0, fade);
                double rk = (t - SPLIT) / 0.3;
                if (rk < 1) p.ring(0, 0, 8 + 16 * ease.outCubic(rk), Math.Max(1, 2 * (1 - rk)), rk < 0.3 ? WHITE : C[5], 1.2 - rk);
            }
            bits.draw(p);
            ps.draw(p);
            lights.draw(p);
        }
    }
}
