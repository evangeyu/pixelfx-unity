// The tint that floods the character and the gas round it are adapted from Sprite Fusion's open-source poison
// aura (https://www.spritefusion.com/pixel-art-vfx/poison), MIT License, Copyright (c) 2026 Hugo Duprez.
// port-of: src/fx/shadow/curse.js@882315bee79ce16c16f956a0a15a80c3d3a906c3
using System;
using System.Collections.Generic;
using static PixelFx.Px;

namespace PixelFx.Effects
{
    public sealed class Curse : Effect
    {
        public const string ID = "shadow/curse";

        private static readonly Meta META = new Meta
        {
            name = "Curse",
            desc = "Wisps gather over the head, a skull stamps down with a flash, its eyes burn as the curse floods the body violet, then it cracks and crumbles.",
            tags = new[] { "shadow", "curse", "debuff", "skull", "status", "dark", "magic", "one-shot" },
            size = new double[] { 112, 124 },
            origin = new double[] { 56, 108 },
            duration = 3.4,
            loop = false,
            fps = 30,
            bg = "ground",
            actor = 2,
            options = new Opts { ["palette"] = ShadowLib.VOID, ["bone"] = new[] { "#170f26", "#4a3a6e", "#7f6ea6", "#b3a4d4", "#e2d8f6" }, ["seed"] = 9.0 },
        };

        public override Meta meta => META;

        private static readonly Pose COWER = Pose.of("turn", 1, "crouch", 6, "lean", 2, "hy", 1, "fx", -6, "fy", -38, "bx", 7, "by", -38, "ffx", -4, "fbx", 5);
        private static readonly Act ACT = new Act
        {
            onBody = true,
            poses = new List<Key>
            {
                new Key(-0.2, READY),
                new Key(0.3, Pose.of("turn", 0.9, "hy", -1, "fx", -9, "fy", -19, "bx", 10, "by", -19, "ffx", -3, "fbx", 4)),
                new Key(0.55, COWER, "snap"),
                new Key(0.8, COWER.with(Pose.of("crouch", 7))),
                new Key(1.2, COWER.with(Pose.of("crouch", 6, "lean", 3))),
                new Key(1.72, COWER.with(Pose.of("crouch", 7, "lean", 2))),
                new Key(2.1, Pose.of("turn", 1, "crouch", 4, "lean", 3, "hy", 2, "fx", -8, "fy", -15, "bx", 9, "by", -15, "ffx", -4, "fbx", 5)),
                new Key(2.9, Pose.of("turn", 1, "crouch", 3, "lean", 1, "fx", -8, "fy", -16, "bx", 9, "by", -16, "ffx", -3, "fbx", 4)),
                new Key(3.4, READY),
            },
            hits = new List<Hit> { new Hit { t = 0.55, stop = 0.09, shake = 0.2, amp = 2 } },
        };

        public override Act act => ACT;

        private const double SY = -60, STAMP = 0.55, CRACK = 1.72, BREAK = 1.98;
        private const int SW = 17, SH = 18;

        private static readonly string[] SKULL =
        {
            "......kkkkk......",
            "....kkhhhhlkk....",
            "...khhhhhhlllk...",
            "..khhhhhllllllk..",
            ".khhhhlllllllmmk.",
            ".khhhllllllllmmk.",
            "khhllllllllllmmdk",
            "khlldddllldddmmdk",
            "khleeeeelleeeeedk",
            "kleeeeeelleeeeedk",
            "kleeeeeemleeeeedk",
            "kmleeeelmmleeedkk",
            ".kmmlllmnnmlmddk.",
            "..kmmlmnnnnmddk..",
            "..kdmlllmmlmddk..",
            "...kgtgtgtgtgk...",
            "...kdgtgtgtgdk...",
            "....kkkkkkkkk....",
        };
        private static readonly (double x, double y)[] EYES = { (-3.5, 1.5), (3.5, 1.5) };
        private static bool inSkull(int u, int v) => u >= 0 && v >= 0 && u < SW && v < SH && SKULL[v][u] != '.';

        private static readonly Dictionary<int, double> CRACKS = MakeCracks();
        private static Dictionary<int, double> MakeCracks()
        {
            var @out = new Dictionary<int, double>();
            int[][][] paths =
            {
                new[] { new[] { 8, 1 }, new[] { 7, 3 }, new[] { 8, 5 }, new[] { 6, 6 }, new[] { 5, 7 } },
                new[] { new[] { 9, 1 }, new[] { 10, 3 }, new[] { 10, 4 }, new[] { 12, 6 }, new[] { 12, 7 } },
                new[] { new[] { 4, 3 }, new[] { 3, 5 }, new[] { 2, 6 } },
                new[] { new[] { 13, 4 }, new[] { 14, 6 } },
            };
            foreach (var path in paths)
            {
                int len = path.Length - 1;
                for (var k = 0; k < len; k++)
                {
                    int x0 = path[k][0], y0 = path[k][1], x1 = path[k + 1][0], y1 = path[k + 1][1];
                    int steps = Math.Max(Math.Abs(x1 - x0), Math.Abs(y1 - y0));
                    for (var s = 0; s <= steps; s++)
                    {
                        int x = roundi(x0 + ((double)(x1 - x0) * s) / steps), y = roundi(y0 + ((double)(y1 - y0) * s) / steps), key = y * SW + x;
                        if (!@out.ContainsKey(key)) @out[key] = (k + (double)s / Math.Max(1, steps)) / len;
                    }
                }
            }
            return @out;
        }

        private static void skull(Painter p, int[] C, int[] K, double s, double sq, double ox, double oy, bool white, double crack)
        {
            double cx = ox, cy = SY + oy, hw = (SW / 2.0) * s + 1, hh = (SH / 2.0) * s * sq + 1;
            p.shade(cx - hw, cy - hh, cx + hw, cy + hh, (x, y, _) =>
            {
                int u = (int)Math.Floor((x - cx) / s + SW / 2.0), v = (int)Math.Floor((y - cy) / (s * sq) + SH / 2.0);
                if (!inSkull(u, v)) return 0;
                char ch = SKULL[v][u];
                if (white) return ch == 'e' || ch == 'n' ? C[5] : WHITE;
                if (CRACKS.TryGetValue(v * SW + u, out var ck) && ck < crack)
                    return crack > 0.55 && (u + v) % 2 != 0 ? C[6] : K[0];
                return ch switch
                {
                    'k' => K[0],
                    'd' => K[1],
                    'm' => K[2],
                    'l' => K[3],
                    'h' => K[4],
                    'e' => C[0],
                    'n' => C[0],
                    't' => K[3],
                    'g' => K[0],
                    _ => 0,
                };
            });
        }

        private static void eyeFire(Painter p, int[] C, double x, double y, double t, double k, int i)
        {
            if (k <= 0) return;
            foreach (double j in new[] { -0.6, 0.7 })
            {
                double h = (1.5 + 3 * (0.5 + 0.5 * noise(t * 8 + j * 3.1 + i * 7, 4))) * k, sw = noise(t * 4 + j * 2 + i * 3, 8) * 1.2;
                for (double d = 1; d <= h; d += 0.5)
                {
                    double u = d / h;
                    p.dot(x + j + sw * u * u, y - d, u < 0.3 ? C[7] : u < 0.6 ? C[6] : u < 0.85 ? C[5] : C[4], u < 0.75 ? 1 : (1 - u) * 4);
                }
            }
            p.px(x, y, WHITE);
            p.px(x - 1, y, C[6]);
            p.glow(x, y, 8, C[5], 0.5 * k);
        }

        private sealed class LightPulse
        {
            public double x, y, r;
            public int c;
            public double k, life, max;
        }

        private int[] C, K;
        private Rng R;
        private Actor A;
        private Particles ps;
        private Puffs puffs, dust;
        private Bits bits;
        private List<LightPulse> lights;
        private double t, acc, head;
        private bool stamped, broke;

        public override void create(Opts o)
        {
            C = fit(o.colors("palette"), 8);
            K = fit(o.colors("bone"), 5);
            R = new Rng(o.num("seed"));
            A = o.as_<Actor>("actor");
            Func<double, double> floor = _ => 0;
            ps = new Particles(new ParticlesOpts { rng = R, ground = floor, sparks = new[] { WHITE, C[7], C[6], C[5] }, haze = C[4] });
            puffs = new Puffs(new PuffsOpts
            {
                rng = R,
                flame = new[] { WHITE, C[7], C[6], C[5], C[4], C[3], C[2], C[1], C[0] },
                soot = new[] { mix(C[3], C[2], 0.5), mix(C[1], C[0], 0.3) },
                cap = mix(C[4], C[2], 0.5),
                rim = new[] { C[6], C[5], C[4] },
                floor = floor,
            });
            dust = new Puffs(new PuffsOpts
            {
                rng = R,
                flame = new[] { WHITE, WHITE, WHITE, WHITE, WHITE, WHITE, WHITE, WHITE, WHITE },
                soot = new[] { mix(K[2], K[1], 0.4), mix(K[1], K[0], 0.5) },
                cap = K[3],
                rim = new[] { K[4], K[3], K[2] },
                floor = floor,
            });
            bits = new Bits(floor);
            lights = new List<LightPulse>();
            t = 0; stamped = false; broke = false; acc = 0;
            head = A != null ? A.y : -38;
        }

        private void light(double x, double y, double r, int c, double k, double life) =>
            lights.Add(new LightPulse { x = x, y = y, r = r, c = c, k = k, life = life, max = life });

        public override void update(double dt, Opts o)
        {
            t += dt;
            if (t < STAMP - 0.05)
            {
                double k = t / STAMP;
                for (acc += dt * (40 + 60 * k); acc > 1; acc--)
                {
                    double a = R.range(0, TAU), D = R.range(22, 44);
                    ps.spawn(P.MOTE, cos(a) * D, SY + sin(a) * D * 0.8, -sin(a) * 60, cos(a) * 60, 0.8, R.pick(new[] { WHITE, C[7], C[6], C[5] }), R.range(0.6, 1));
                }
                if (R.chance(dt * 14))
                {
                    double a = R.range(0, TAU), D = R.range(20, 34);
                    puffs.spawn(PK.SOOT, cos(a) * D, SY + sin(a) * D * 0.7, -sin(a) * 40, cos(a) * 30, R.range(0.5, 0.7), R.range(3, 5.5));
                }
                ShadowLib.attract(ps.list, 0, SY, 9e5 * (0.4 + k), 70, 0.6, 2.5, dt, q => q.k == P.MOTE ? 1 : 0, 300);
                ShadowLib.attract(puffs.list, 0, SY, 5e5 * (0.4 + k), 60, 0.7, 3.5, dt, _ => 1, 120);
            }
            if (t >= STAMP && !stamped)
            {
                stamped = true;
                ps.list.Clear();
                puffs.list.Clear();
                light(0, SY, 64, C[5], 1, 0.35);
                light(0, SY, 30, WHITE, 1, 0.1);
                light(0, head + 12, 40, C[4], 0.6, 0.5);
                for (var i = 0; i < 22; i++)
                {
                    double a = R.range(0, TAU), sp = R.range(80, 160);
                    ps.spawn(P.SPARK, cos(a) * 6, SY + sin(a) * 6, cos(a) * sp, sin(a) * sp - 30, R.range(0.2, 0.5));
                }
                for (var i = 0; i < 6; i++)
                {
                    double a = R.range(0, TAU), sp = R.range(20, 45);
                    puffs.spawn(PK.SOOT, cos(a) * 8, SY + sin(a) * 6, cos(a) * sp, sin(a) * sp * 0.6 - 10, R.range(0.6, 0.9), R.range(2.5, 4.5));
                }
            }
            if (stamped && !broke)
            {
                foreach (var (ex, ey) in EYES)
                {
                    if (R.chance(dt * 9)) ps.spawn(P.EMBER, ex, SY + ey - 3, R.range(-10, 10), -R.range(20, 45), R.range(0.5, 0.9), C[6]);
                    if (R.chance(dt * 7)) puffs.spawn(PK.SOOT, ex + R.range(-1, 1), SY + ey - 3, R.range(-5, 5), -R.range(14, 26), R.range(0.5, 0.8), R.range(1.4, 2.4));
                }
                if (R.chance(dt * 8)) ps.spawn(P.VAPOUR, R.range(-7, 7), SY + R.range(-6, 6), R.range(-12, 12), R.range(-12, 4), R.range(0.5, 0.8), R.chance(0.5) ? C[3] : C[4], R.range(5, 8));
                if (R.chance(dt * 12)) ps.spawn(P.MOTE, R.range(-4, 4), SY + 9, R.range(-6, 6), R.range(40, 70), R.range(0.25, 0.4), R.chance(0.5) ? C[6] : C[5], 0.8);
                if (R.chance(dt * 10)) puffs.spawn(PK.SOOT, R.range(-3.5, 3.5), SY + 9, R.range(-3, 3), R.range(14, 26), R.range(0.45, 0.7), R.range(1.2, 2.2));
                if (t > STAMP + 0.3 && R.chance(dt * 5)) ps.spawn(P.STAR, R.range(-1, 1) * (A != null ? A.w / 2 : 10), head + R.range(4, A != null ? A.h - 4 : 30), 0, -6, R.range(0.3, 0.5), C[6], R.range(1, 2));
            }
            if (t >= BREAK && !broke)
            {
                broke = true;
                for (var i = 0; i < 24; i++)
                {
                    double x, y;
                    do
                    {
                        x = R.range(-8.5, 8.5);
                        y = R.range(-9, 9);
                    } while (!inSkull((int)Math.Floor(x + SW / 2.0), (int)Math.Floor(y + SH / 2.0)));
                    bits.add(new Bit { kind = B.CHUNK, x = x, y = SY + y, vx = x * R.range(2.5, 6) + R.range(-12, 12), vy = R.range(-70, 10), g = 0.85, drag = 0.4, bounce = 0.35, life = R.range(0.8, 1.2), a = R.range(0, TAU), va = R.range(-14, 14), s = R.range(1, 2.4), ramp = new[] { K[0], K[1], K[2], K[3], K[4] } });
                }
                for (var i = 0; i < 26; i++) ps.spawn(P.GRIT, R.range(-7, 7), SY + R.range(-8, 8), R.range(-32, 32), R.range(-60, 20), R.range(0.8, 1.3), R.pick(new[] { K[2], K[3], K[3], K[4] }), R.chance(0.3) ? 2 : 1);
                for (var i = 0; i < 7; i++) dust.spawn(PK.SOOT, R.range(-7, 7), SY + R.range(-8, 6), R.range(-25, 25), R.range(-20, 5), R.range(0.5, 0.8), R.range(2, 4), R.range(0, 0.1));
                foreach (var (ex, ey) in EYES) puffs.spawn(PK.FLAME, ex, SY + ey, sign(ex) * 6, -30, 0.5, 2.6, 0, false);
                light(0, SY, 40, C[5], 0.5, 0.25);
            }
            for (var i = lights.Count - 1; i >= 0; i--) if ((lights[i].life -= dt) <= 0) lights.RemoveAt(i);
            bits.update(dt);
            for (var i = 0; i < bits.list.Count; i++)
            {
                var b = bits.list[i];
                if (b.rest && !b.flag)
                {
                    b.flag = true;
                    dust.spawn(PK.SOOT, b.x, -1.5, R.range(-12, 12), -R.range(4, 10), R.range(0.35, 0.6), R.range(1.5, 2.5));
                }
            }
            ps.update(dt);
            puffs.update(dt);
            dust.update(dt);
        }

        public override void drawBack(Painter p, double _, Opts o)
        {
            puffs.draw(p, PK.SOOT, new PuffLight { x = 0, y = SY, k = stamped && !broke ? 0.8 : 0.3, reach = 50 });
            dust.draw(p, PK.SOOT);
            ps.draw(p, "back");
        }

        public override void draw(Painter p, double _, Opts o)
        {
            double flood = smooth(STAMP + 0.04, STAMP + 0.42, t), ebb = 1 - smooth(BREAK + 0.15, BREAK + 0.75, t);
            if (A != null && flood > 0 && ebb > 0)
            {
                double k = ebb, pulse = 0.85 + 0.15 * sin(t * 9);
                for (var my = 0; my < A.h; my++)
                {
                    double u = (double)my / A.h;
                    if (u > flood + 0.06) break;
                    bool edge = flood < 1 && Math.Abs(u - flood) < 0.05;
                    bool band = flood >= 1 && Math.Abs(u - (((t - STAMP) * 1.3) % 1.4) + 0.2) < 0.06;
                    for (var mx = 0; mx < A.w; mx++)
                    {
                        int c0 = A.pixels[my * A.mask.w + mx];
                        if (c0 == 0) continue;
                        double l = luma(c0);
                        int cc = l > 0.72 ? C[6] : l > 0.5 ? C[5] : l > 0.33 ? C[4] : l > 0.18 ? C[3] : C[2];
                        p.blend(A.x + mx, A.y + my, edge ? C[7] : band ? C[6] : cc, edge ? 0.85 : band ? 0.7 * k : 0.6 * k * pulse);
                    }
                }
                p.outline(A.mask, A.x, A.y, colorFn((mx, my) => sin(my * 0.7 - t * 14 + mx * 0.3) > 0.2 ? C[6] : C[4]), alphaFn((mx, my) => my / A.h <= flood ? k : 0));
                p.glow(0, A.y + A.h * 0.45, 30, C[4], 0.3 * k * pulse);
            }
            if (t < STAMP)
            {
                double q = t / STAMP;
                p.glow(0, SY, 14 + 16 * q, C[5], 0.2 + 0.5 * q);
                if (q > 0.15) ShadowLib.ringFast(p, 0, SY, 4 + 30 * (1 - ease.inQuad(q)), 1, q > 0.7 ? C[5] : q > 0.4 ? C[4] : C[3]);
            }
            if (t >= STAMP && t < BREAK)
            {
                double u = (t - STAMP) / 0.1, s = u < 1 ? 1.7 - 0.7 * ease.inQuad(u) : 1, land = t - STAMP - 0.1;
                double sq = land > 0 ? 1 - 0.16 * exp(-land * 18) * cos(land * 40) : 1;
                double sk = t > CRACK ? (t - CRACK) * 4 : 0;
                double ox = round(sin(t * 61) * sk), oy = land > 0 ? round(sin(t * 3.4) * 1.2) : 0;
                skull(p, C, K, s, sq, ox, oy, t < STAMP + 0.067, smooth(CRACK, BREAK, t));
                double burn = smooth(STAMP + 0.1, STAMP + 0.25, t);
                if (u >= 1)
                    for (var i = 0; i < EYES.Length; i++)
                    {
                        var (ex, ey) = EYES[i];
                        eyeFire(p, C, ox + ex, SY + oy + ey, t, burn * (1 + 0.4 * smooth(CRACK, BREAK, t)), i);
                    }
                if (u < 1.2) sparkle(p, 0, SY, 14 * (1 - u / 1.2), C[7], C[5], 0.6);
                p.glow(0, SY, 26, C[4], 0.25);
            }
            double ru = (t - STAMP - 0.08) / 0.3;
            if (ru > 0 && ru < 1) ShadowLib.ringFast(p, 0, SY + 2, 10 + 26 * ease.outCubic(ru), Math.Max(1, 2.5 * (1 - ru)), colorFn((v, __) => v > 0.5 ? WHITE : C[6]), 1.2 - ru);
            bits.draw(p);
            puffs.draw(p, PK.FLAME);
            ps.draw(p, "front");
            foreach (var l in lights)
            {
                double q = l.life / l.max;
                p.glow(l.x, l.y, l.r * (0.6 + 0.4 * q), l.c, l.k * q * q);
            }
            if (t >= STAMP + 0.067 && t < BREAK)
                ShadowLib.unlight(p, -10, SY - 10, 10, SY + 10, (x, y) =>
                {
                    int u = (int)Math.Floor(x + SW / 2.0), v = (int)Math.Floor(y - SY + SH / 2.0);
                    return inSkull(u, v) && SKULL[v][u] != 'e';
                }, 0.2);
        }
    }
}
