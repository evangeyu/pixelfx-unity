// The healing light (a soft column of glow, a lit ring on the floor, motes and bevelled crosses drifting up and
// glinting) is adapted from Sprite Fusion's open-source heal (https://www.spritefusion.com/pixel-art-vfx/heal),
// MIT License, Copyright (c) 2026 Hugo Duprez.
// port-of: src/fx/nature/healing-bloom.js@10f753d3d97181996cba65342cfb53c65be58d21
using System;
using System.Collections.Generic;
using static PixelFx.Px;
using static PixelFx.Effects.NatureLib;

namespace PixelFx.Effects
{
    public sealed class HealingBloom : Effect
    {
        public const string ID = "nature/healing-bloom";

        private static readonly Meta META = new Meta
        {
            name = "Healing bloom",
            desc = "A sprout pushes up and unfurls, a bud swells and opens round a glowing golden heart in a flare of healing light; its petals lift away one by one as motes.",
            tags = new[] { "nature", "heal", "flower", "plant", "buff", "ground", "one-shot" },
            size = new double[] { 124, 120 },
            origin = new double[] { 62, 108 },
            duration = 3.3,
            loop = false,
            fps = 30,
            bg = "ground",
            options = new Opts
            {
                ["palette"] = new[] { "#0c1a10", "#173a1a", "#24582a", "#357a34", "#52a03e", "#86c84e", "#c4ec7a", "#f4ffd0" },
                ["petal"] = new[] { "#4a1a3a", "#a8406e", "#ec8ab0", "#ffd8e8" },
                ["heart"] = new[] { "#a8641a", "#f0b42e", "#ffe680", "#fffbe0" },
                ["seed"] = 4.0,
            },
        };

        public override Meta meta => META;

        private const double STEM = 0.42, BUD = 0.75, OPEN = 1.05, LIFT = 1.7, WILT = 2.4, H = 36;
        private const int NPET = 6;

        // a bevelled cross of light
        private static void cross(Painter p, double x, double y, int L, int[] C, double a, bool glint)
        {
            int X = roundi(x), Y = roundi(y);
            bool ins(int dx, int dy) => (dx == 0 && Math.Abs(dy) <= L) || (dy == 0 && Math.Abs(dx) <= L);
            for (var dy = -L - 1; dy <= L + 1; dy++)
                for (var dx = -L - 1; dx <= L + 1; dx++)
                {
                    if (ins(dx, dy)) p.dot(X + dx, Y + dy, glint && dx == 0 && dy == 0 ? WHITE : dy < 0 || dx < 0 ? C[6] : C[5], a);
                    else if (L > 1 && (ins(dx - 1, dy) || ins(dx + 1, dy) || ins(dx, dy - 1) || ins(dx, dy + 1))) p.dot(X + dx, Y + dy, C[2], a * 0.8);
                }
            p.glow(x, y, 5 + L * 2, C[6], 0.35 * a);
        }

        private sealed class Petal
        {
            public double az, off, at;
            public bool gone;
        }

        private sealed class Flying
        {
            public double x, y, vx, vy, a, va, fl, vf, life, max;
        }

        private sealed class Glyph
        {
            public double x, y, t0, life, seed;
            public int L;
        }

        private int[] C, Pt, Ht;
        private Rng R;
        private Particles ps;
        private Lights lights;
        private List<Flying> flying;
        private List<Glyph> glyphs;
        private Petal[] petals;
        private double t;
        private bool popped, sprouted;
        private readonly double[][] stemPts = new double[13][];
        private int[] backPal, frontPal;
        private int[] ringCols;

        public override void create(Opts o)
        {
            C = fit(o.colors("palette"), 8);
            Pt = fit(o.colors("petal"), 4);
            Ht = fit(o.colors("heart"), 4);
            R = new Rng(o.num("seed"));
            ps = new Particles(new ParticlesOpts { rng = R, ground = _ => 0, sparks = new[] { Ht[3], Ht[2], Ht[1], Ht[0] } });
            lights = new Lights();
            flying = new List<Flying>();
            glyphs = new List<Glyph>();
            petals = new Petal[NPET];
            for (var i = 0; i < NPET; i++)
                petals[i] = new Petal { az = ((double)i / NPET) * TAU + 0.3, off = (i * 0.7) % 1, gone = false, at = LIFT + ((i * 0.37) % 1) * 0.55 };
            for (var i = 0; i < 13; i++) stemPts[i] = new double[2];
            backPal = new[] { Pt[0], Pt[0], Pt[1], Pt[2] };
            frontPal = new[] { Pt[0], Pt[1], Pt[2], Pt[3] };
            ringCols = new[] { C[3], C[5], Ht[2], Ht[3] };
            t = 0;
            popped = false;
            sprouted = false;
        }

        private double grow() => ease.outCubic(clamp(t / STEM)) * (1 - ease.inCubic(clamp((t - WILT) / 0.6)));
        private double sway() => sin(t * 2.6) * 1.4 * smooth(0.2, 0.6, t);

        private double[][] stem()
        {
            var g = grow();
            for (var i = 0; i <= 12; i++)
            {
                var s = i / 12.0;
                stemPts[i][0] = sin(s * 3.2) * 2.2 * s + sway() * s * s;
                stemPts[i][1] = (1 - g) * H * 1.1 - s * H;
            }
            return stemPts;
        }

        private double open() => ease.outBack(clamp((t - BUD) / (OPEN - BUD)), 1.4);

        public override void update(double dt, Opts o)
        {
            t += dt;
            var f = Math.Min(1, dt * 120);
            var top = stem()[12];
            if (!sprouted)
            {
                sprouted = true;
                for (var i = 0; i < 8; i++) ps.spawn(P.GRIT, R.range(-3, 3), -1, R.range(-40, 40), -R.range(40, 100), R.range(0.5, 0.8), R.pick(new[] { C[2], C[3] }), 1);
                for (var i = 0; i < 3; i++) ps.spawn(P.DUST, R.range(-3, 3), -1, R.sign() * R.range(10, 30), -R.range(4, 10), R.range(0.4, 0.6), C[3], R.range(1.5, 2.5));
            }
            // the bud draws light in as it swells
            if (t > STEM && t < BUD && R.chance(0.3 * f))
            {
                double a = R.range(0, TAU), d = R.range(14, 26), x = top[0] + cos(a) * d, y = top[1] - 3 + sin(a) * d * 0.8;
                ps.spawn(P.STREAK, x, y, (top[0] - x) * 3.4, (top[1] - 3 - y) * 3.4, R.range(0.18, 0.26), R.chance(0.5) ? Ht[2] : C[6]);
            }
            if (!popped && t >= OPEN - 0.12)
            {
                popped = true;
                lights.add(top[0], top[1] - 3, 22, WHITE, 0.45, 0.08);
                lights.add(top[0], top[1] - 3, 70, Ht[2], 0.5, 0.8);
                for (var i = 0; i < 16; i++)
                {
                    double a = R.range(0, TAU), sp = R.range(40, 120);
                    ps.spawn(P.MOTE, top[0], top[1] - 3, cos(a) * sp, sin(a) * sp - 20, R.range(0.4, 0.8), R.chance(0.5) ? Ht[3] : C[7], 0.7);
                }
                for (var i = 0; i < 5; i++) ps.spawn(P.STAR, top[0] + R.range(-10, 10), top[1] - R.range(0, 14), 0, -6, R.range(0.3, 0.6), Ht[3], R.range(1, 2.4), R.range(0, 0.3));
            }
            // while it blooms: crosses and motes of light drift up round it
            if (t > OPEN && t < WILT && R.chance(0.13 * f))
                glyphs.Add(new Glyph { x = R.range(-22, 22), y = -R.range(2, 36), t0 = t, life = Math.Min(R.range(0.7, 1.1), META.duration - 0.05 - t), L = R.chance(0.35) ? 3 : 2, seed = R.next() * 9 });
            if (t > OPEN - 0.1 && t < WILT && R.chance(0.35 * f))
                ps.spawn(P.EMBER, R.range(-20, 20), -R.range(0, 8), R.range(-6, 6), -R.range(25, 55), Math.Min(R.range(0.6, 1.1), META.duration - 0.05 - t), R.chance(0.6) ? C[6] : Ht[2], R.chance(0.3) ? 2 : 1);
            for (var i = glyphs.Count - 1; i >= 0; i--)
                if (t - glyphs[i].t0 > glyphs[i].life) glyphs.RemoveAt(i);
            // petals let go one by one and lift away, turning, until they twinkle out
            foreach (var q in petals)
                if (!q.gone && t >= q.at)
                {
                    q.gone = true;
                    double e = Math.PI / 2 - 0.15, dx = sin(e) * cos(q.az), L = 10;
                    var fl = new Flying
                    {
                        x = top[0] + dx * L * 0.6,
                        y = top[1] - 3 - cos(e) * L * 0.6,
                        vx = dx * 30 + R.range(-10, 10),
                        vy = -R.range(25, 45),
                        a = Math.Atan2(-cos(e), dx),
                        va = R.range(-5, 5),
                        fl = 0,
                        vf = R.range(5, 9),
                        life = Math.Min(R.range(0.75, 1.0), META.duration - 0.45 - t),
                        max = 0,
                    };
                    fl.max = fl.life;
                    flying.Add(fl);
                }
            for (var i = flying.Count - 1; i >= 0; i--)
            {
                var q = flying[i];
                if ((q.life -= dt) <= 0)
                {
                    ps.spawn(P.STAR, q.x, q.y, 0, -8, Math.Min(0.35, META.duration - 0.05 - t), Pt[3], 1.8);
                    flying.RemoveAt(i);
                    continue;
                }
                q.vx -= q.vx * 1.5 * dt;
                q.vy -= q.vy * 0.8 * dt + 10 * dt;
                q.x += q.vx * dt + sin(q.fl) * 12 * dt;
                q.y += q.vy * dt;
                q.a += q.va * dt;
                q.fl += q.vf * dt;
            }
            ps.update(dt);
            lights.update(dt);
        }

        public override void drawBack(Painter p, double _, Opts o)
        {
            double bloom = smooth(OPEN - 0.15, OPEN + 0.2, t) * (1 - smooth(WILT - 0.2, WILT + 0.5, t));
            var top = stem()[12];
            // a column of soft healing light, and a lit ring on the floor that blooms out as it opens
            for (var h = 0; h < 70; h += 7) p.glow(0, -h, 22, C[5], 0.12 * bloom * (1 - h / 80.0));
            var k = clamp((t - OPEN + 0.12) / 0.6);
            if (k > 0 && k < 1) band(p, 0, 0.5, 6 + 30 * ease.outCubic(k), 0.18, Math.Max(1, 3 * (1 - k)), 1.1 - k, ringCols, g => sin(g) < 0);
            var fw = 6 + 16 * smooth(0, 0.8, t);
            for (var x = (int)Math.Floor(-fw); x <= fw; x++)
            {
                double u = Math.Abs(x) / fw, a = Math.Sqrt(1 - u) * smooth(0, 0.4, t) * (1 - smooth(WILT, WILT + 0.6, t));
                p.dot(x, 0, u < 0.3 ? C[6] : u < 0.65 ? C[5] : C[4], a);
                if (x % 5 == 0) p.glow(x, 0, 8, C[5], 0.2 * a * (1 - u));
            }
            // the far petals sit behind the heart
            if (t > BUD - 0.05)
                foreach (var q in petals)
                    if (sin(q.az) < 0 && !q.gone) petal(p, q, top);
            ps.draw(p, "back");
        }

        public override void draw(Painter p, double _, Opts o)
        {
            double[][] pts = stem();
            double[] top = pts[12];
            var g = grow();
            if (g > 0.02)
            {
                // the stem: a 2 px shoot, lit down its left side
                for (var i = 1; i < pts.Length; i++)
                {
                    double x0 = pts[i - 1][0], y0 = pts[i - 1][1], x1 = pts[i][0], y1 = pts[i][1];
                    if (y1 > 0) continue;
                    p.line(x0, y0, x1, y1, C[5]);
                    p.line(x0 + 1, y0, x1 + 1, y1, C[3]);
                }
                // leaves unfurl off it
                var leafSpec = new[] { (4, -1, 0.1), (7, 1, 0.22) };
                var leafPal = new[] { C[1], C[3], C[5], C[6] };
                foreach (var (idx, sd, d) in leafSpec)
                {
                    double lk = ease.outBack(clamp((t - d - 0.12) / 0.3), 1.6) * (1 - smooth(WILT, WILT + 0.5, t) * 0.4);
                    double x = pts[idx][0], y = pts[idx][1];
                    if (lk <= 0 || y > -1) continue;
                    var la = sd < 0 ? -2.6 + 0.4 * (1 - lk) : -0.55 - 0.4 * (1 - lk);
                    drawLeaf(p, x + cos(la) * 6 * lk, y + sin(la) * 6 * lk, 12 * lk, 3.4, la, 0.25, leafPal);
                }
                // the bud, then the heart once it opens
                if (t > STEM - 0.1 && t < OPEN - 0.1)
                {
                    double b = clamp((t - STEM + 0.1) / (BUD - STEM)), w = 2 + 2.5 * b, h = 3.5 + 5 * b;
                    p.ellipse(top[0], top[1] - h * 0.6, w, h, colorFn((d, a) => cos(a) < -0.2 ? Pt[2] : d > 0.7 ? Pt[0] : Pt[1]));
                    p.glow(top[0], top[1] - h * 0.6, 8 + 8 * b, Ht[2], 0.25 * b);
                }
            }
            foreach (var q in petals)
                if (sin(q.az) >= 0 && !q.gone && t > BUD - 0.05) petal(p, q, top);
            if (t > OPEN - 0.12 && t < WILT + 0.3)
            {
                double pulse = 0.85 + 0.15 * sin(t * 9), k = 1 - smooth(WILT - 0.3, WILT + 0.3, t), cy = top[1] - 4;
                p.circle(top[0], cy, 3.3 * k, Ht[1]);
                p.circle(top[0] - 0.5, cy - 0.5, 2.2 * k, Ht[2]);
                p.px(top[0] - 1, cy - 1, Ht[3]);
                p.glow(top[0], cy, 16 * pulse, Ht[2], 0.5 * k);
                p.glow(top[0], cy, 34, C[5], 0.2 * k);
            }
            var e = t - OPEN + 0.12;
            if (e > 0 && e < 0.16) sparkle(p, top[0], top[1] - 3, 10 * (1 - e / 0.16), Ht[3], Ht[2], 0.6);
            foreach (var q in flying) drawLeaf(p, q.x, q.y, 6, 2.2, q.a, q.fl, frontPal, Math.Min(1, q.life / 0.3));
            foreach (var q in glyphs)
            {
                var k = (t - q.t0) / q.life;
                cross(p, q.x + sin(k * 5 + q.seed) * 2, q.y - k * 24, q.L, C, sin(Math.PI * k), sin(k * 14 + q.seed) > 0.8);
            }
            ps.draw(p, "front");
            lights.draw(p);
        }

        // a petal: from closed round the bud to splayed open round the heart, foreshortened by where it points
        private void petal(Painter p, Petal q, double[] top)
        {
            double op = open(), e = lerp(0.15, Math.PI / 2 - 0.2, op), dx = sin(e) * cos(q.az), dz = sin(e) * sin(q.az), dy = -cos(e);
            double L = lerp(8, 12, op), len = L * hypot(dx, dy), ang = Math.Atan2(dy, dx);
            var back = dz < 0;
            var cy = top[1] - 3;
            if (len < 1.5) return;
            drawLeaf(p, top[0] + dx * L * 0.5, cy + dy * L * 0.5, len + 1, 3 + (1 - Math.Abs(dz)) * 0.8, ang, back ? 0.9 : 0.2, back ? backPal : frontPal);
        }
    }
}
