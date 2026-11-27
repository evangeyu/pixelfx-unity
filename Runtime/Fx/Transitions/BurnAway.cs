// The layered flame tongues and the licks, embers and smoke shed off a burning edge follow Sprite Fusion's
// open-source fire (https://www.spritefusion.com/pixel-art-vfx/fire), MIT License, Copyright (c) 2026 Hugo Duprez.
// port-of: src/fx/transitions/burn-away.js@3b2f70286158e1a568f0dd1f84a0592abc9a0077
using System;
using System.Collections.Generic;
using static PixelFx.Px;

namespace PixelFx.Effects
{
    public sealed class BurnAway : Effect
    {
        public const string ID = "transitions/burn-away";
        public static readonly Meta META = TransitionsLib.screenMeta(
            "Burn away",
            "The screen burns in from its edges behind a ragged ember line of licking flames, embers and smoke; then the black smoulders and burns open from the middle.",
            new[] { "burn", "fire", "embers", "smoke", "wipe" },
            3,
            ("palette", new[] { "#4a1712", "#8a1f17", "#c9281f", "#f2561d", "#ff8a2a", "#ffc23d", "#ffe26b", "#fff3a6", "#ffffff" }),
            ("seed", 3.0)
        );
        public override Meta meta => META;

        private const int W = TransitionsLib.W, H = TransitionsLib.H;
        private const double D = 3, CLOSE = 1.18, COVER = 1.35, SMOULDER = 1.5, POP = 1.8, OPEN = 2.62, SC = 90, HALO = 24, POOL = 48;
        private static readonly int[] ASH = ramp(new[] { "#a39cab", "#7b7484", "#5c5664", "#433e4b" });
        private static readonly (double lw, double lh, int ri)[] LAYERS = { (1, 1, 2), (0.76, 0.86, 4), (0.54, 0.68, 6), (0.3, 0.42, 8) };
        private static readonly double[] RATE_IN = { 0.006, 0.0014, 0.0006, 0.0024, 0.0012, 0.0004 };
        private static readonly double[] RATE_OUT = { 0.006, 0.0005, 0.0004, 0.0012, 0.0004, 0.0004 };

        private static FieldData inField(double seed) => TransitionsLib.field((x, y) =>
        {
            double ux = (x - W / 2.0) / (W / 2.0), uy = (y - H / 2.0) / (H / 2.0);
            double m = pow(pow(ux, 4) + pow(uy, 4), 0.25);
            return (1 - m) * SC + 14 * fbm(x / 44, y / 44, seed, 3) + 2.4 * fbm(x / 7, y / 7, seed + 9, 2) + 7 * (0.5 - y / H);
        });

        private static (FieldData f, double ox, double oy) outField(double seed)
        {
            var R = new Rng(seed * 31 + 5);
            double ox = W / 2.0 + R.range(-26, 26), oy = H / 2.0 + R.range(-14, 6);
            var sats = new (double x, double y, double d)[2];
            int[] signs = { -1, 1 };
            for (int i = 0; i < 2; i++)
                sats[i] = (ox + signs[i] * R.range(70, 110), oy + R.range(-40, 40), R.range(30, 44));
            var f = TransitionsLib.field((x, y) =>
            {
                double v = hypot((x - ox) / (W / 2.0), (y - oy) / (H / 2.0)) * SC;
                foreach (var s in sats) v = Math.Min(v, s.d + hypot((x - s.x) / (W / 2.0), (y - s.y) / (H / 2.0)) * SC * 1.15);
                return v + 13 * fbm(x / 40, y / 40, seed + 21, 3) + 2.4 * fbm(x / 7, y / 7, seed + 33, 2);
            });
            return (f, ox, oy);
        }

        private static void tongue(Painter p, int[] F, double x, double y, double h, double w, double sway, double t, int n)
        {
            foreach (var (lw, lh, ri) in LAYERS)
            {
                double Ht = h * lh;
                int col = F[ri];
                for (int r = 0; r <= Ht; r++)
                {
                    double u = r / Math.Max(1, Ht), half = w * lw * pow(1 - u, 0.85) * Math.Min(1, (r + 1.5) / 3.5) + noise(t * 9 + r * 0.45, n) * 0.5;
                    if (half < 0.3) continue;
                    double cx = x + sway * u * u * lh + noise(t * 4 + r * 0.2, n + 7) * u * 1.1;
                    int px0 = (int)round(cx - half), px1 = (int)round(cx + half), py = (int)round(y - r);
                    for (int px = px0; px <= px1; px++) p.px(px, py, col);
                }
            }
        }

        private int[] F;
        private int ink, CHAR, SCORCH, WARM, SMOKE, LIT, DIM;
        private Rng R;
        private double seed, box, boy, t;
        private FieldData A, B;
        private float[] heat, fleck, jit, vein, FL, HV;
        private byte[] ph, TW;
        private Particles ps, ash;
        private Lights lights;
        private List<int> line;
        private int pin, pout;
        private bool closed, popped;

        private double kIn(double t) => A.lo - 8 + (A.hi - A.lo + 8) * pow(Math.Max(0, t) / CLOSE, 1.25);
        private double kOut(double t) =>
            t < POP ? B.lo - 24 + 24 * ease.inQuad(clamp((t - SMOULDER) / (POP - SMOULDER)))
                : B.lo + (B.hi - B.lo + 16) * ease.outQuad(clamp((t - POP) / (OPEN - POP)));

        public override void create(Opts o)
        {
            F = fit(o.colors("palette"), 9);
            ink = hex(o.str("color"));
            R = new Rng(o.num("seed", 3));
            seed = o.num("seed", 3) * 13;
            CHAR = mix(ink, F[0], 0.45);
            SCORCH = mix(ink, hex("#3a2216"), 0.6);
            WARM = mix(F[4], F[5], 0.4);
            SMOKE = mix(hex("#8a7276"), F[2], 0.2);
            LIT = mix(hex("#8a7276"), F[3], 0.25);
            DIM = Sim.SMOKE_RAMP[3];
            A = inField(seed);
            (B, box, boy) = outField(seed + 1);
            heat = new float[W * H];
            ph = new byte[W * H];
            fleck = new float[W * H];
            jit = new float[W * H];
            vein = new float[W * H];
            for (int i = 0; i < W * H; i++)
            {
                int x = i % W, y = i / W;
                heat[i] = (float)(0.5 + 0.5 * noise2(x / 13.0, y / 13.0, seed + 41));
                ph[i] = (byte)Math.Min(63, (int)Math.Floor((0.5 + 0.5 * noise2(x / 23.0, y / 23.0, seed + 43)) * 64));
                fleck[i] = rand(x, y, seed + 45) < 0.04 ? (float)(9 + 22 * rand(x, y, seed + 47)) : 0f;
                jit[i] = (float)((rand(x, y, seed + 49) - 0.5) * 1.5);
                double rx = x * 0.8 + y * 0.6, ry = y * 0.8 - x * 0.6;
                vein[i] = (float)Math.Min(Math.Abs(noise2(rx / 11, ry / 9, seed + 61)), Math.Abs(noise2(ry / 5.5, rx / 5, seed + 63)) * 1.5);
            }
            FL = new float[64];
            HV = new float[64];
            TW = new byte[64];
            ps = new Particles(new ParticlesOpts { rng = R, sparks = new[] { F[7], F[6], F[4], F[2] } });
            ash = new Particles(new ParticlesOpts { rng = R, sparks = ASH });
            lights = new Lights();
            line = new List<int>();
            t = 0; pin = 0; pout = 0; closed = false; popped = false;
        }

        private void shed(int i, bool inA)
        {
            double[] rates = inA ? RATE_IN : RATE_OUT;
            double fl = rates[0], em = rates[1], sm = rates[2], sh = rates[3], asR = rates[4], li = rates[5];
            double x = (i % W) + 0.5, y = (i / W) + 0.5, end = inA ? POP + 0.1 : D - 0.05;
            double r = R.next();
            if ((r -= fl) < 0)
            {
                double life = TransitionsLib.lifeLeft(R.range(0.18, 0.4), t, end);
                if (life > 0.08) ps.spawn(P.FIRE, x, y - 3, R.range(-8, 8), -R.range(25, 50), life, 0, R.range(0.8, 1.7));
            }
            else if ((r -= em) < 0)
            {
                double life = TransitionsLib.lifeLeft(inA ? R.range(0.6, 1.3) : R.range(0.5, 1), t, end);
                if (life > 0.2) ps.spawn(P.EMBER, x, y - 2, R.range(-30, 30), -R.range(40, 100), life, 0, R.chance(0.25) ? 2 : 1);
            }
            else if ((r -= sm + sh * heat[i] * heat[i]) < 0)
            {
                int n = R.Int(4, 6);
                double vx = R.range(-6, 6);
                bool up = (inA ? A : B).ny[i] < -0.25;
                for (int j = 0; j < n; j++)
                {
                    double life = TransitionsLib.lifeLeft(up ? R.range(0.8, 1.3) : R.range(0.35, 0.65), t + j * 0.05, end);
                    if (life > 0.4) ps.spawn(P.SMOKE, x + R.range(-3.5, 3.5), y - 4 - j * 1.2, vx + R.range(-3, 3), -R.range(18, 34), life, SMOKE, R.range(2.8, 4.8), j * 0.05);
                }
            }
            else if ((r -= asR) < 0)
            {
                double life = TransitionsLib.lifeLeft(R.range(0.9, 1.6), t, end);
                if (life > 0.3) ash.spawn(P.EMBER, x, y - 2, R.range(-18, 18), -R.range(25, 60), life);
            }
            else if ((r -= li) < 0) lights.add(x, y - 4, R.range(20, 32), WARM, R.range(0.14, 0.26), R.range(0.18, 0.4));
        }

        private void drawSmoke(Painter p, Painter p0)
        {
            bool inPhase = t < COVER, open = t >= SMOULDER && t < OPEN + 0.25;
            double k = inPhase ? kIn(t) : kOut(t);
            var f = inPhase ? A.f : B.f;
            foreach (var q in ps.list)
            {
                if (q.k != P.SMOKE || q.delay > 0) continue;
                double kk = q.life / q.max, age = 1 - kk, r = q.size * (0.65 + Math.Min(1, age * 2.5) * 0.45 + age * 0.4);
                int i = (int)clamp(Math.Floor(q.y), 0, H - 1) * W + (int)clamp(Math.Floor(q.x), 0, W - 1);
                double e = inPhase || open ? (inPhase ? k - f[i] : f[i] - k) : 99, lit = clamp(1 - Math.Abs(e) / 30);
                double a = Math.Min(1, age * 12) * Math.Min(1, kk * 2.4) * 0.58 * (e > 0 ? 0.05 + 0.95 * lit : inPhase ? 1 : 0.2 + 0.8 * lit);
                if (a < 0.04) continue;
                int c = mix(mix(DIM, LIT, lit), Sim.SMOKE_RAMP[2], age * 0.5);
                var d = q.x - r > 0 && q.y - r > 0 && q.x + r < W - 1 && q.y + r < H - 1 ? p0 : p;
                d.disc(q.x, q.y, r, c, a * 0.45);
                d.disc(q.x + r * 0.05, q.y + r * 0.06, r * 0.74, c, a * 0.62);
                if (age < 0.5) d.disc(q.x - r * 0.22, q.y - r * 0.3, r * 0.5, mix(c, WHITE, 0.15), a * 0.4 * (1 - age * 2));
            }
        }

        public override void update(double dt, Opts o)
        {
            t += dt;
            if (t < COVER)
            {
                double k = kIn(t);
                while (pin < A.order.Length && A.f[A.order[pin]] <= k) shed((int)A.order[pin++], true);
                if (!closed && t >= CLOSE)
                {
                    closed = true;
                    int i = (int)A.order[A.order.Length - 1], x = i % W, y = i / W;
                    lights.add(x, y, 64, WARM, 0.5, 0.4);
                    for (int j = 0; j < 12; j++) ps.spawn(P.EMBER, x + R.range(-6, 6), y + R.range(-3, 3), R.range(-50, 50), -R.range(40, 120), R.range(0.5, 0.75), 0, R.chance(0.3) ? 2 : 1);
                    for (int j = 0; j < 5; j++) ps.spawn(P.SMOKE, x + R.range(-8, 8), y + R.range(-4, 2), R.range(-10, 10), -R.range(12, 28), R.range(1.1, 1.6), SMOKE, R.range(3.5, 5.5), R.range(0, 0.15));
                }
            }
            if (t >= SMOULDER && t < POP && R.chance(0.1))
            {
                int i = (int)B.order[R.Int(0, 400)];
                double x = (i % W) + 0.5, y = (i / W) + 0.5;
                if (R.chance(0.6)) ps.spawn(P.SMOKE, x, y, R.range(-4, 4), -R.range(8, 16), TransitionsLib.lifeLeft(R.range(0.9, 1.4), t, D - 0.05), SMOKE, R.range(2, 3.5));
                else ps.spawn(P.EMBER, x, y, R.range(-12, 12), -R.range(15, 40), R.range(0.4, 0.8));
            }
            if (!popped && t >= POP)
            {
                popped = true;
                lights.add(box, boy, 90, WARM, 0.6, 0.45);
                lights.add(box, boy, 34, F[7], 0.7, 0.12);
                for (int j = 0; j < 12; j++)
                {
                    double a = R.range(0, TAU), sp = R.range(50, 150);
                    ps.spawn(P.EMBER, box + cos(a) * 3, boy + sin(a) * 2, cos(a) * sp, sin(a) * sp * 0.7 - 40, R.range(0.4, 0.9), 0, R.chance(0.3) ? 2 : 1);
                }
                for (int j = 0; j < 10; j++)
                {
                    double a = R.range(0, TAU), sp = R.range(120, 260);
                    ps.spawn(P.SPARK, box, boy, cos(a) * sp, sin(a) * sp - 50, R.range(0.15, 0.35));
                }
            }
            if (t >= POP && t < OPEN + 0.2)
            {
                double k = kOut(t);
                while (pout < B.order.Length && B.f[B.order[pout]] <= k) shed((int)B.order[pout++], false);
            }
            ps.update(dt);
            ash.update(dt);
            lights.update(dt);
        }

        public override void draw(Painter p0, double _t, Opts o)
        {
            var p = TransitionsLib.clipTo(p0);
            line.Clear();
            if (t >= COVER && t < SMOULDER) TransitionsLib.rect(p0, 0, 0, W, H, ink);
            else if (t < OPEN + 0.25)
            {
                bool inPhase = t < COVER;
                double k = inPhase ? kIn(t) : kOut(t);
                var Fd = inPhase ? A : B;
                var f = Fd.f;
                var g = Fd.g;
                double fade = inPhase ? 1 - smooth(COVER - 0.15, COVER, t) : 1;
                for (int j = 0; j < 64; j++)
                {
                    double q = j / 63.0;
                    FL[j] = (float)(0.75 + 0.25 * sin(t * 7 + q * 9));
                    HV[j] = (float)(0.3 * sin(t * 5.5 + q * 11));
                    TW[j] = (byte)(sin(t * 13 + q * 40) > -0.5 ? 1 : 0);
                }
                var px = TransitionsLib.pixels(p0);
                var ord = Fd.order;
                int N = ord.Length;
                double su = clamp((t - SMOULDER) / (POP - SMOULDER)), SR = 5 + 17 * su;
                double sk = inPhase || t < SMOULDER ? 0 : t < POP ? 0.3 + 0.7 * su : 1 - (t - POP) / 0.3;
                void shadeAt(int i)
                {
                    double e = inPhase ? k - f[i] : f[i] - k, s = e * g[i];
                    px.at(i);
                    if (e < 0)
                    {
                        if (inPhase && s > -2.5) px.blend(SCORCH, 0.5 * (1 + s / 2.5));
                        double uu = Math.Max(0, 1 + e / HALO), vv = 1 + e / POOL;
                        px.add(WARM, (0.3 * uu * uu + 0.12 * vv * vv) * FL[ph[i]]);
                        return;
                    }
                    double hv = clamp((double)heat[i] + HV[ph[i]]), th = 0.6 + 0.6 * hv, u = s / th;
                    if (u < 6.4)
                    {
                        if (u < 0.9) line.Add(i);
                        px.put(u < 0.9 ? (hv > 0.6 ? F[8] : F[7]) : u < 1.7 ? F[6] : u < 2.4 ? F[5] : u < 3.1 ? F[4] : u < 3.8 ? F[3] : u < 4.6 ? F[2] : u < 5.5 ? F[1] : F[0]);
                        if (u < 4.6) px.add(WARM, 0.45 * (1 - u / 4.6) * (0.7 + 0.3 * hv));
                        return;
                    }
                    if (sk > 0 && f[i] < B.lo + SR)
                    {
                        double hm = (1 - (f[i] - B.lo) / SR) * sk * (0.7 + 0.6 * hv);
                        if (vein[i] < 0.04 + 0.08 * hm)
                        {
                            px.put(hm > 0.95 ? F[6] : hm > 0.75 ? F[5] : hm > 0.55 ? F[4] : hm > 0.38 ? F[3] : hm > 0.22 ? F[2] : F[1]);
                            px.add(WARM, 0.4 * hm);
                            return;
                        }
                        px.add(WARM, 0.2 * hm * hm);
                    }
                    double L = fleck[i] * (0.8 + 0.4 * hv);
                    if (L > 0 && s < L)
                    {
                        double v = (s - 6.4 * th) / Math.Max(1, L - 6.4 * th);
                        if (v < 1 && TW[(ph[i] * 5) & 63] != 0 && !(fade < 1 && fade <= jit[i] / 1.5 + 0.5))
                        {
                            px.put(v < 0.3 ? F[4] : v < 0.55 ? F[3] : v < 0.8 ? F[2] : F[1]);
                            px.add(WARM, 0.3 * (1 - v));
                            return;
                        }
                    }
                    if (e < 22) { double t2 = 1 - e / 22; px.add(WARM, 0.2 * t2 * t2); }
                    px.put(u - 6.4 < 1.6 * th + jit[i] ? CHAR : ink);
                }
                int lo = Fd.below(k - (inPhase ? 33 : POOL)), hi = Fd.below(Math.Max(k + (inPhase ? POOL : 33), sk > 0 ? B.lo + SR : -1e9));
                int c0 = inPhase ? 0 : hi, c1 = inPhase ? lo : N, a0 = lo, a1 = hi;
                for (int j = c0; j < c1; j++)
                {
                    int i = (int)ord[j];
                    if (fleck[i] != 0) shadeAt(i);
                    else { px.at(i); px.put(ink); }
                }
                for (int j = a0; j < a1; j++) shadeAt((int)ord[j]);
                foreach (int i in line)
                {
                    int x = i % W, y = i / W;
                    double dn = inPhase ? -Fd.ny[i] : Fd.ny[i], h0 = rand(x, y >> 3, seed + 51);
                    if (h0 > 0.12 + 0.6 * Math.Max(0, dn)) continue;
                    int n = (x * 7 + (y >> 4) * 131) % 977;
                    double hv = heat[i];
                    double leap = 1 + Math.Max(0, noise(t * 2.6 + n * 3.1, n + 70) - 0.5) * 1.8;
                    double h = (5 + 7 * rand(x, 1, seed + 53)) * (0.6 + 0.4 * noise(t * 3.3 + n * 1.7, n)) * (0.6 + 0.6 * hv) * leap * fade * (dn > 0 ? 0.65 + 0.5 * dn : 0.5);
                    if (h >= 1.5) tongue(p, F, x + 0.5, y + 1, h, (1.1 + 0.7 * hv) * (0.8 + h / 16), noise(t * 2.2 + n, n + 40) * 1.5, t, n);
                }
            }
            drawSmoke(p, p0);
            ash.draw(p, "front");
            ps.draw(p, "front");
            lights.draw(p);
        }
    }
}
