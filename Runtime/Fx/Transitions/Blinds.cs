// The dust drifting in the light and the light squeezing through follow Sprite Fusion's open-source holy light
// (https://www.spritefusion.com/pixel-art-vfx/holy-light), MIT License, Copyright (c) 2026 Hugo Duprez.
// port-of: src/fx/transitions/blinds.js@44a8b6d24b636bf1ace8fd91b584a2987aa41de7
using System;
using static PixelFx.Px;

namespace PixelFx.Effects
{
    public sealed class Blinds : Effect
    {
        public const string ID = "transitions/blinds";
        public static readonly Meta META = TransitionsLib.screenMeta(
            "Blinds",
            "Slats catch the light edge-on, then tilt shut top to bottom, lit rims glinting as warm light squeezes through the closing gaps with dust in it; then they tilt open and fade.",
            new[] { "blinds", "slats", "light", "wipe" },
            2.0,
            ("palette", new[] { "#1a120c", "#33241a", "#5a4030", "#8a6848", "#c09a6a", "#e8cc98", "#fff0cc", "#ffffff" })
        );
        public override Meta meta => META;

        private const int N = 12, W = TransitionsLib.W, H = TransitionsLib.H;
        private const double SH = (double)H / N, SHUT0 = 0.08, OPEN0 = 1.02, STEP = 0.038, TURN = 0.42, OSTEP = 0.03, OTURN = 0.4, FADE0 = 1.72, FADE1 = 1.94;
        private static readonly (int, int)[] CROSS = { (1, 0), (-1, 0), (0, 1), (0, -1) };

        private static double angle(int i, double t)
        {
            if (t < OPEN0) return (Math.PI / 2) * ease.outBack(clamp((t - SHUT0 - i * STEP) / TURN), 1.6);
            return (Math.PI / 2) * (1 - ease.inOutCubic(clamp((t - OPEN0 - i * OSTEP) / OTURN)));
        }

        private int[] C;
        private int ink;
        private Rng R;
        private Particles ps;
        private double t;
        private readonly double end = META.duration - 0.05;

        public override void create(Opts o)
        {
            C = fit(o.colors("palette"), 8);
            ink = hex(o.str("color"));
            R = new Rng(o.num("seed", 1));
            ps = new Particles(new ParticlesOpts { rng = R, sparks = new[] { WHITE, C[6], C[5], C[4] } });
            t = 0;
        }

        public override void update(double dt, Opts o)
        {
            t += dt;
            if (t < FADE0 && R.chance(0.8))
            {
                int i = R.Int(0, N - 1);
                double th = angle(i, t);
                if (th > 0.2 && th < 1.45)
                    ps.spawn(P.EMBER, R.range(0, W), (i + 1) * SH + R.range(-2, 2), R.range(-8, 8), -R.range(2, 8), Math.Min(R.range(0.5, 1), end - t), 0, 1);
            }
            ps.update(dt);
        }

        public override void draw(Painter p0, double _t, Opts o)
        {
            var p = TransitionsLib.clipTo(p0);
            var open = new byte[H];
            Array.Fill(open, (byte)1);
            for (int i = 0; i < N; i++)
            {
                double h = Math.Max(1, (SH + 1) * Math.Abs(sin(angle(i, t)))), yc = (i + 0.5) * SH;
                for (int y = Math.Max(0, (int)Math.Ceiling(yc - h / 2 - 0.5)); y <= Math.Min(H - 1, (int)Math.Floor(yc + h / 2 - 0.5)); y++) open[y] = 0;
            }
            foreach (var q in ps.list)
            {
                int y = (int)Math.Floor(q.y);
                double k = q.life / q.max;
                if (q.delay > 0 || y < 0 || y >= H || open[y] == 0 || q.x < 0 || q.x >= W) continue;
                bool tw = (q.seed % 1) < 0.3 && sin(t * 14 + q.seed) > 0;
                p0.px(q.x, y, tw || k > 0.5 ? WHITE : C[5]);
                if (tw)
                    foreach (var (dx, dy) in CROSS)
                    {
                        int ny = y + dy;
                        if (ny >= 0 && ny < H && open[ny] != 0) p.px(q.x + dx, ny, C[6]);
                    }
                p0.light(q.x, y, C[6], (tw ? 0.7 : 0.4) * k);
            }
            double fade = 1 - clamp((t - FADE0) / (FADE1 - FADE0)), appear = clamp(t / SHUT0);
            for (int i = 0; i < N; i++)
            {
                double th = angle(i, t), s = sin(th), c = cos(th), yc = (i + 0.5) * SH;
                double h = Math.Max(1, (SH + 1) * Math.Abs(s));
                int y0 = Math.Max(0, (int)Math.Ceiling(yc - h / 2 - 0.5)), y1 = Math.Min(H - 1, (int)Math.Floor(yc + h / 2 - 0.5));
                bool under = th > Math.PI / 2;
                if (h < 2.5)
                {
                    double k = Math.Min(appear, fade);
                    if (k <= 0) continue;
                    int yy = (int)round(yc - 0.5);
                    TransitionsLib.rect(p0, 0, yy, W, 1, k > 0.66 ? C[6] : k > 0.33 ? C[4] : C[2]);
                    if (h >= 1.5 && yy + 1 < H) TransitionsLib.rect(p0, 0, yy + 1, W, 1, k > 0.5 ? C[3] : C[1]);
                    for (int x = 0; x < W; x += 2) p0.light(x, yy, C[5], 0.18 * k);
                    continue;
                }
                double lit = under ? 0 : c;
                for (int y = y0; y <= y1; y++)
                {
                    int r = y - y0;
                    bool last = y == y1;
                    double v = (double)r / Math.Max(1, y1 - y0), f = lit * (1 - v * 0.8);
                    int col = r == 0 ? (lit > 0.55 ? WHITE : lit > 0.3 ? C[6] : lit > 0.12 ? C[4] : ink)
                        : r == 1 ? (lit > 0.45 ? C[5] : lit > 0.2 ? C[3] : ink)
                        : last ? ink
                        : f > 0.55 ? C[3] : f > 0.35 ? C[2] : f > 0.15 ? C[1] : ink;
                    TransitionsLib.rect(p0, 0, y, W, 1, col);
                    if (r == 0 && lit > 0.12) for (int x = 0; x < W; x += 2) p0.light(x, y, C[5], 0.35 * lit);
                }
                double gap = SH - h;
                if (gap > 0.5 && th > 0.12 && !under)
                {
                    double k = (0.2 + 0.45 * pow(1 - gap / SH, 1.5)) * Math.Min(1, th / 0.4);
                    int gy = y1 + 1;
                    for (int y = gy; y < Math.Min(H, gy + (int)Math.Ceiling(gap)); y++)
                    {
                        double v = (y - gy + 0.5) / gap, kk = k * (1 - Math.Abs(v - 0.5) * 1.2);
                        if (kk > 0.01) for (int x = 0; x < W; x++) { p0.light(x, y, C[6], kk); p0.light(x, y, C[4], kk * 0.5); }
                    }
                }
                double u = t < OPEN0 ? clamp((t - SHUT0 - i * STEP) / TURN) : clamp((t - OPEN0 - i * OSTEP) / OTURN);
                if (lit > 0.3 && u > 0.05 && u < 0.95)
                    TransitionsLib.glint(p, W * (t < OPEN0 ? u : 1 - u), y0, 6 * sin(Math.PI * u), u * 3, C[6], C[5]);
            }
        }
    }
}
