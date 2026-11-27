// The pillar's strands of light and the rings climbing it adapt Sprite Fusion's open-source holy light
// (https://www.spritefusion.com/pixel-art-vfx/holy-light), and the streaks rushing in its power-up
// (https://www.spritefusion.com/pixel-art-vfx/power-up), MIT License, Copyright (c) 2026 Hugo Duprez.
// port-of: src/fx/ui/level-up.js@073eb7535ddfa4500150474847085e0c4a7ee62d
using System;
using System.Collections.Generic;
using static PixelFx.Px;
using static PixelFx.Effects.UiLib;

namespace PixelFx.Effects
{
    public sealed class LevelUp : Effect
    {
        public const string ID = "ui/level-up";
        private static readonly Meta META = new Meta
        {
            name = "Level up",
            desc = "Gold gathers at the feet and bursts up as a pillar of light round the hero; rings climb it, LEVEL UP! drops in letter by letter, a shine sweeps it, sparkles twinkle.",
            tags = new[] { "ui", "level", "reward", "text", "light", "one-shot" },
            size = new double[] { 176, 138 },
            origin = new double[] { 88, 114 },
            duration = 3.2,
            loop = false,
            fps = 30,
            bg = "ground",
            actor = 2,
            options = new Opts
            {
                ["palette"] = new[] { "#2a1405", "#5c3008", "#9a5a0e", "#d48e18", "#f5b92c", "#ffde5e", "#fff4bc", "#ffffff" },
                ["text"] = "LEVEL UP!",
                ["seed"] = 5.0,
            },
        };
        public override Meta meta => META;

        private static readonly Pose COIL = Pose.of("turn", 0.9, "crouch", 7, "lean", 2, "fx", -6, "fy", -13, "bx", 7, "by", -13, "ffx", -5, "fbx", 6);
        private static readonly Pose LEAP = Pose.of("turn", 1.1, "y", -16, "crouch", -1, "fx", -6, "fy", -45, "bx", 7, "by", -44, "ffx", -2, "ffy", -8, "fbx", 5, "fby", -3, "toeB", true);
        private static readonly Pose PUMP = Pose.of("turn", 0.9, "crouch", 0, "fx", -6, "fy", -45, "bx", 9, "by", -15, "ffx", -3, "fbx", 4);
        private static readonly Act ACT = new Act
        {
            onBody = true,
            follow = 0,
            poses = new List<Key>
            {
                new Key(-0.3, READY),
                new Key(0.28, COIL),
                new Key(0.3, LEAP, "snap"),
                new Key(0.46, LEAP.with(Pose.of("y", -19))),
                new Key(0.72, LEAP.with(Pose.of("y", 0, "ffy", -4, "fby", -4)), "in"),
                new Key(0.74, COIL.with(Pose.of("crouch", 5)), "snap"),
                new Key(0.95, PUMP, "out"),
                new Key(1.2, PUMP.with(Pose.of("crouch", 1, "fy", -43))),
                new Key(1.45, PUMP),
                new Key(2.3, PUMP.with(Pose.of("fy", -41))),
                new Key(2.8, READY),
                new Key(3.2, READY),
            },
            hits = new List<Hit> { new Hit { t = 0.28, stop = 0.05, shake = 0.14, amp = 2 } },
            dust = new List<Dust> { new Dust { t = 0.3, x = 0, n = 7 }, new Dust { t = 0.74, x = 0, n = 6 } },
        };
        public override Act act => ACT;

        private const double REL = 0.28, RET = 1.02, GONE = 1.34, TOP = 100, TY = -68, DROP = 0.5, STAG = 0.05, LANDED = 1.06, SHINE = 1.24, EXIT = 2.3;

        private struct Strand { public double x, sp, per, duty, ph, end; public int lvl; }
        private static readonly Strand[] STRANDS = MakeStrands();
        private static Strand[] MakeStrands()
        {
            var s = new Strand[9];
            for (int i = 0; i < 9; i++)
                s[i] = new Strand
                {
                    x = (i / 8.0 - 0.5) * 1.5 + (rand(i, 1) - 0.5) * 0.16,
                    sp = 170 + rand(i, 2) * 170, per = 10 + rand(i, 3) * 16, duty = 0.3 + rand(i, 4) * 0.35,
                    ph = rand(i, 5), lvl = rand(i, 6) < 0.35 ? 1 : 2, end = 0.5 + rand(i, 7) * 0.42,
                };
            return s;
        }

        private static double widthAt(double t) => t < REL ? 0 : 12 * (1 + 0.4 * Math.Exp(-(t - REL) * 10)) * (1 - 0.82 * smooth(RET - 0.12, RET + 0.16, t));

        private static void column(Painter p, int[] C, double t)
        {
            double a = t - REL;
            if (a < 0 || t > GONE) return;
            double top = -TOP * ease.outExpo(clamp(a / 0.12)), bot = -TOP * ease.inCubic(seg(t, RET, GONE)), W = widthAt(t), k = 1 - smooth(RET, GONE, t);
            p.glowLine(0, top, 0, Math.Min(bot, -34), W * 1.6 + 6, C[5], 0.2 * k + 0.06);
            p.glowLine(0, top, 0, Math.Min(bot, -40), 5, WHITE, 0.18 * k);
            if (a < 0.04)
            {
                for (int y = (int)Math.Floor(top); y < bot; y++)
                {
                    double wr = W * 0.55 * (1 - 0.3 * (-y / TOP));
                    for (int x = (int)Math.Floor(-wr); x <= Math.Ceiling(wr); x++)
                        p.dot(x, y, Math.Abs(x + 0.5) < wr - 1.5 ? WHITE : C[6], clamp((y + TOP) / 20) * 1.5);
                }
                return;
            }
            for (int y = (int)Math.Ceiling(top); y < Math.Ceiling(bot); y++)
            {
                double h = -y / TOP, fade = clamp((y + TOP) / 16) * (t < RET ? 1 : clamp((bot - y) / 10));
                bool head = y - top < 3 && a < 0.16;
                double wr = W * (1 - 0.3 * h) + 0.9 * noise2(y * 0.2, t * 12, 3);
                foreach (int s in new[] { -1, 1 })
                {
                    bool run = fract(y * 0.06 + t * 3.4 + (s > 0 ? 0.5 : 0)) < 0.78;
                    double xw = s * wr;
                    p.dot(xw, y, head ? WHITE : run ? C[6] : C[5], fade * 1.4);
                    p.dot(xw + s, y, C[4], fade * (run ? 0.5 : 0.25));
                    if (run) p.dot(xw - s, y, C[5], fade * 1.2);
                }
                p.dot(0, y, WHITE, fade * 1.6);
                p.dot(-1, y, noise2(y * 0.3, t * 14, 5) > -0.2 ? WHITE : C[6], fade * 1.3);
                if (noise2(y * 0.25, t * 9, 8) > 0.25) p.dot(1, y, C[6], fade * 1.2);
                foreach (var S in STRANDS)
                {
                    if (h > S.end) continue;
                    double ph = fract((y + t * S.sp) / S.per + S.ph);
                    if (ph > S.duty) continue;
                    double u = ph / S.duty;
                    p.px(S.x * wr, y, head || u < 0.2 ? WHITE : u < 0.65 ? C[7 - S.lvl] : C[6 - S.lvl]);
                }
            }
        }

        private static void plate(Painter p, int[] C, double t, double k)
        {
            if (k <= 0.02) return;
            double rx = 9 + 9 * k + sin(t * 9), ry = 2.2;
            p.shade(-rx, -ry, rx, ry, (x, y, @out) =>
            {
                double dx = x / rx, dy = y / ry, d = Math.Sqrt(dx * dx + dy * dy);
                if (d > 1) return 0;
                double u = d / Math.Max(0.05, k);
                @out.c = u < 0.3 ? WHITE : u < 0.55 ? C[6] : u < 0.8 ? C[5] : C[4];
                @out.a = d < 0.6 * k ? 1 : k * (1 - d) * 2.2;
                return 0;
            });
            p.glow(0, -1, rx * 2.2, C[4], 0.35 * k);
        }

        private static void rays(Painter p, int[] C, double t, double k, double cx, double cy)
        {
            if (k <= 0.02) return;
            for (int i = 0; i < 20; i++)
            {
                double an = (i / 20.0) * TAU + 0.08, ca = cos(an), sa = sin(an);
                if (Math.Abs(sa) < 0.4) continue;
                double c52 = ca / 52, s12 = sa / 12;
                double r0 = 1 / Math.Sqrt(c52 * c52 + s12 * s12) + 2 * k;
                double len = ((i & 1) == 0 ? 15 + 7 * rand(i, 9) : 7 + 4 * rand(i, 8)) * k;
                if (len < 1) continue;
                double sh = 0.75 + 0.25 * sin(t * 7 + i * 2.1), x0 = cx + ca * r0, y0 = cy + sa * r0;
                p.line(x0, y0, x0 + ca * len, y0 + sa * len,
                    colorFn((double u) => u < 0.3 ? C[7] : u < 0.6 ? C[6] : C[5]),
                    alphaFn((double u) => sh * (u < 0.55 ? 1.3 : (1.3 * (1 - u)) / 0.45)));
            }
        }

        private sealed class DropLetter
        {
            public Glyph g;
            public int w;
            public double cx, born, pop, off, v, sq, flash;
            public bool on, landed, rest, burst;
        }

        private sealed class RushItem { public double x, y, vx, vy, life, len; public int c; public bool back; }
        private struct Sat { public double x, y, t0, dur, L; }

        private int[] C;
        private int SHADOW;
        private Rng R;
        private Actor A;
        private Particles ps;
        private Lights lights;
        private List<DropLetter> lets;
        private Sat[] sats;
        private List<double> halos;
        private List<RushItem> rush;
        private double X0, right, t, nextHalo, gather;
        private bool released;
        private readonly double end = META.duration - 0.05;
        private const double BASE = TY + 14;

        private void spawn(int k, double x, double y, double vx, double vy, double life, int? col = null, double size = 1, double delay = 0, int flag = 0) =>
            ps.spawn(k, x, y, vx, vy, Math.Min(life, end - t), col, size, delay, flag);

        private void drawRush(Painter p, bool back)
        {
            foreach (var m in rush)
            {
                if (m.back != back) continue;
                double sp = hypot(m.vx, m.vy), ux = m.vx / sp, uy = m.vy / sp, L = m.len;
                p.line(m.x - ux * L, m.y - uy * L, m.x - ux * L * 0.4, m.y - uy * L * 0.4, m.c);
                p.line(m.x - ux * L * 0.35, m.y - uy * L * 0.35, m.x, m.y, WHITE);
                p.glow(m.x, m.y, 4, C[5], 0.25);
            }
        }

        public override void create(Opts o)
        {
            C = fit(o.colors("palette"), 8);
            R = new Rng(o.num("seed", 5));
            A = o.as_<Actor>("actor");
            SHADOW = scale(C[0], 0.5);
            ps = new Particles(new ParticlesOpts { rng = R, ground = _ => 0, sparks = new[] { C[7], C[6], C[5], C[3] } });
            lights = new Lights();
            var word = spell(o.str("text", "LEVEL UP!"));
            X0 = -word.w;
            right = X0 + word.w * 2;
            lets = new List<DropLetter>();
            int idx = 0;
            foreach (var L in word.letters)
            {
                if (L.g == null) continue;
                lets.Add(new DropLetter
                {
                    g = L.g, w = L.w, cx = X0 + (L.x + L.w / 2.0) * 2,
                    born = DROP + idx * STAG, pop = EXIT + idx * 0.04, off = -18, v = 60,
                });
                idx++;
            }
            sats = new Sat[8];
            for (int i = 0; i < 8; i++)
            {
                int s = (i & 1) != 0 ? 1 : -1;
                double x = s * R.range(20, 60), y = TY + 7 + (Math.Abs(x) < 50 ? R.sign() * R.range(11, 18) : R.range(-14, 14));
                sats[i] = new Sat { x = x, y = y, t0 = SHINE - 0.1 + i * 0.13 + R.range(0, 0.05), dur = R.range(0.32, 0.5), L = R.range(3, 6) };
            }
            halos = new List<double>();
            rush = new List<RushItem>();
            t = 0; released = false; nextHalo = REL + 0.03; gather = 0;
        }

        public override void update(double dt, Opts o)
        {
            t += dt;
            for (gather += t < REL ? dt * 420 : 0; gather >= 1; gather--)
            {
                double kind = R.next(), sp = R.range(140, 250) * (1 + t * 2);
                double x, y, tx, ty;
                if (kind < 0.42)
                {
                    double an = R.range(0, TAU), D = R.range(22, 70);
                    x = cos(an) * D; y = -1 - Math.Abs(sin(an)) * D * 0.1; tx = cos(an) * 3; ty = -1;
                }
                else if (kind < 0.84)
                {
                    double an = R.range(0, TAU), D = R.range(34, 64);
                    x = cos(an) * D; y = Math.Min(-3, -20 + sin(an) * D * 0.85); tx = cos(an) * 11; ty = -20 + sin(an) * 14;
                }
                else
                {
                    if (t < REL * 0.4) continue;
                    x = R.range(-9, 9); y = -1; tx = x * 0.7; ty = -R.range(26, 44);
                }
                double dx = tx - x, dy = ty - y, l = orOne(hypot(dx, dy));
                rush.Add(new RushItem { x = x, y = y, vx = (dx / l) * sp, vy = (dy / l) * sp, life = Math.Min(l / sp, REL + 0.06 - t), len = R.range(5, 9), c = R.chance(0.45) ? C[6] : C[5], back = kind > 0.84 && R.chance(0.5) });
            }
            for (int i = rush.Count - 1; i >= 0; i--)
            {
                var m = rush[i];
                if ((m.life -= dt) <= 0) rush.RemoveAt(i);
                else { m.x += m.vx * dt; m.y += m.vy * dt; }
            }
            if (t < REL && R.chance(0.12)) spawn(P.STAR, R.range(-30, 30), -R.range(0, 3), 0, -R.range(10, 30), R.range(0.3, 0.5), C[6], 0.6);
            if (!released && t >= REL)
            {
                released = true;
                lights.add(0, -24, 90, C[5], 0.6, 0.7);
                lights.add(0, -8, 40, WHITE, 0.6, 0.12);
                for (int i = 0; i < 22; i++)
                {
                    double an = (i / 22.0) * TAU + R.range(-0.12, 0.12), sp = R.range(260, 460);
                    double y0 = -18 + sin(an) * 8, vy = sin(an) * sp * 0.8;
                    double life = Math.Min(R.range(0.1, 0.2), Math.Min(vy > 0 ? -y0 / vy : vy < 0 ? (y0 + 104) / -vy : 1, 78 / Math.Abs(cos(an) * sp)));
                    spawn(P.MOTE, cos(an) * 6, y0, cos(an) * sp, vy, life, R.chance(0.4) ? C[7] : C[6], 1, 0, an > 0.3 && an < Math.PI - 0.3 ? PF.BACK : 0);
                }
                for (int i = 0; i < 26; i++)
                {
                    double an = -Math.PI / 2 + R.range(-1.3, 1.3), sp = R.range(120, 290);
                    spawn(P.SPARK, R.range(-5, 5), -2, cos(an) * sp, sin(an) * sp, R.range(0.35, 0.8));
                }
                var sc = new[] { C[7], C[6], C[5] };
                for (int i = 0; i < 16; i++)
                    spawn(P.STAR, R.range(-10, 10), R.range(-36, -4), R.range(-30, 30), -R.range(15, 60), R.range(0.6, 1.3), R.pick(sc), R.chance(0.35) ? R.range(1.5, 2.6) : R.range(0.4, 0.9), 0, R.chance(0.4) ? PF.BACK : 0);
            }
            double W = widthAt(t);
            if (t >= nextHalo && t < RET - 0.1) { halos.Add(t); nextHalo += 0.16; }
            if (t > REL && t < RET + 0.1 && R.chance(0.5))
            {
                double s = R.sign(), y = R.range(-4, -60), vy = -R.range(140, 260);
                spawn(P.MOTE, s * R.range(0.75, 1.6) * W, y, 0, vy, Math.Min(R.range(0.16, 0.32), (y + 96) / -vy), R.chance(0.5) ? C[7] : C[6], R.range(0.6, 1), 0, R.chance(0.5) ? PF.BACK : 0);
            }
            if (t > REL && t < 2.4 && R.chance(0.14 * (1 - seg(t, 1.6, 2.4))))
                spawn(P.EMBER, R.range(-20, 20), -R.range(1, 30), R.range(-15, 15), -R.range(20, 55), R.range(0.8, 1.6), C[5], R.range(1, 2), 0, R.chance(0.4) ? PF.BACK : 0);
            if (A != null && t > REL + 0.1 && t < 2.2 && R.chance(0.09))
            {
                var m = A.mask;
                var sc = new[] { C[7], C[6], C[5] };
                for (int n = 0; n < 12; n++)
                {
                    int i = R.Int(0, m.w - 1), j = R.Int(0, m.h - 1);
                    if (m.data[j * m.w + i] == 0) continue;
                    spawn(P.STAR, A.x + i + 0.5, A.y + j + 0.5, R.range(-8, 8), -R.range(14, 34), R.range(0.6, 1.1), R.pick(sc), R.chance(0.2) ? 1.5 : 0.6, 0, R.chance(0.5) ? PF.BACK : 0);
                    break;
                }
            }
            if (t > 1.0 && t < 2.5 && R.chance(0.13))
            {
                bool up = R.chance(0.6);
                double x = up ? R.range(-58, 58) : R.range(-20, 20), y = up ? TY + 7 + R.range(-16, 16) : R.range(-44, -6);
                var sc4 = new[] { C[7], C[6], C[6], C[5] };
                spawn(P.STAR, x, y, R.range(-6, 6), -R.range(4, 14), R.range(0.4, 0.8), R.pick(sc4), R.chance(0.3) ? R.range(1.5, 2.4) : 0.6, 0, R.chance(0.3) ? PF.BACK : 0);
            }
            foreach (var L in lets)
            {
                if (t < L.born) continue;
                L.on = true;
                if (!L.rest)
                {
                    L.v += 1700 * dt;
                    L.off += L.v * dt;
                    if (L.off >= 0 && L.v > 0)
                    {
                        L.off = 0;
                        if (L.v > 110)
                        {
                            L.sq = 1;
                            if (!L.landed)
                            {
                                L.landed = true;
                                L.flash = 1;
                                lights.add(L.cx, BASE - 7, 18, C[5], 0.55, 0.25);
                                foreach (int s in new[] { -1, 1 })
                                    spawn(P.STAR, L.cx + s * L.w, BASE - R.range(0, 3), s * R.range(15, 40), -R.range(5, 25), R.range(0.25, 0.45), C[6], R.range(0.5, 1.2));
                            }
                            L.v = -L.v * 0.3;
                        }
                        else { L.v = 0; L.rest = true; }
                    }
                }
                L.sq = Math.Max(0, L.sq - dt / 0.1);
                L.flash = Math.Max(0, L.flash - dt / 0.12);
                if (!L.burst && t >= L.pop + 0.06)
                {
                    L.burst = true;
                    var lc = new[] { C[7], C[6] };
                    for (int i = 0; i < 3; i++)
                    {
                        double an = R.range(0, TAU), sp = R.range(20, 55);
                        spawn(P.STAR, L.cx + R.range(-3, 3), BASE - 7 + R.range(-4, 4), cos(an) * sp, sin(an) * sp - 15, R.range(0.3, 0.6), R.pick(lc), i != 0 ? 0.6 : R.range(1.2, 2));
                    }
                }
            }
            ps.update(dt);
            lights.update(dt);
        }

        public override void drawBack(Painter p, double _t, Opts o)
        {
            rays(p, C, t, ease.outExpo(seg(t, LANDED, LANDED + 0.2)) * (1 - ease.inQuad(seg(t, EXIT - 0.15, EXIT + 0.1))), 0, TY + 7);
            if (t < REL)
            {
                double k = seg(t, 0.02, REL);
                band(p, 0, 0, 4 + 52 * (1 - ease.inQuad(k)), 0.2, 1.5, k * 1.1, C, (g) => sin(g) < 0);
            }
            var bursts = new[] { (0.0, 72.0, 4.0), (0.08, 46.0, 2.5) };
            foreach (var (d, r1, th) in bursts)
            {
                double k = (t - REL - d) / 0.55;
                if (k > 0 && k < 1) band(p, 0, 0, 5 + r1 * ease.outCubic(k), 0.2, Math.Max(1, th * (1 - k)), 1.15 - k, C, (g) => sin(g) < 0, k < 0.15);
            }
            foreach (double h0 in halos)
            {
                double k = (t - h0) / 0.6;
                if (k > 0 && k < 1) band(p, 0, -2 - 72 * ease.outQuad(k), (widthAt(t) * 1.45 + 4) * (1 - 0.4 * k), 0.3, 1.5, (1 - k) * 1.4, C, (g) => sin(g) < 0, k < 0.12);
            }
            column(p, C, t);
            plate(p, C, t, t < REL ? 0.55 * seg(t, 0.05, REL) : 1 - smooth(RET - 0.1, GONE + 0.2, t));
            ps.draw(p, "back");
            drawRush(p, true);
        }

        public override void draw(Painter p, double _t, Opts o)
        {
            if (t < REL)
            {
                double k = seg(t, 0.02, REL);
                band(p, 0, 0, 4 + 52 * (1 - ease.inQuad(k)), 0.2, 1.5, k * 1.1, C, (g) => sin(g) >= 0);
            }
            var bursts = new[] { (0.0, 72.0, 4.0), (0.08, 46.0, 2.5) };
            foreach (var (d, r1, th) in bursts)
            {
                double k = (t - REL - d) / 0.55;
                if (k > 0 && k < 1) band(p, 0, 0, 5 + r1 * ease.outCubic(k), 0.2, Math.Max(1, th * (1 - k)), 1.15 - k, C, (g) => sin(g) >= 0, k < 0.15);
            }
            foreach (double h0 in halos)
            {
                double k = (t - h0) / 0.6;
                if (k > 0 && k < 1) band(p, 0, -2 - 72 * ease.outQuad(k), (widthAt(t) * 1.45 + 4) * (1 - 0.4 * k), 0.3, 1.5, (1 - k) * 1.4, C, (g) => sin(g) >= 0, k < 0.12);
            }
            double lit = smooth(REL - 0.02, REL + 0.04, t) * (1 - smooth(RET, 2.5, t));
            tintActor(p, A, t < REL ? 0 : t < REL + 0.06 ? 1 : Math.Exp(-(t - REL - 0.06) / 0.07), new[] { C[4], C[5], C[6] });
            lightActor(p, A, C[5], 0.1 * seg(t, 0.05, REL) * (1 - lit) + 0.06 * lit, 0.6 * lit, t);
            haloActor(p, A, C[5], 0.85 * lit * (1 - smooth(RET, GONE + 0.3, t)) + 0.3 * lit, t);
            if (t < REL)
            {
                double k = seg(t, 0.05, REL), dt0 = t - REL * 0.6, beat = 1 + 0.4 * Math.Exp(-(dt0 * dt0) / 0.001);
                sparkle(p, 0, -2, (1 + 4 * k * k) * beat, C[6], C[5], 0.3 + 0.4 * k);
            }
            else if (t < REL + 0.22)
            {
                double a = (t - REL) / 0.22;
                flare(p, 0, -4, 28 * pow(1 - a, 1.5), 1 - a, C);
                p.glow(0, -16, 48, WHITE, 0.3 * (1 - a));
            }
            ps.draw(p, "front");
            drawRush(p, false);
            var items = new List<WordItem>();
            double done = (t - LANDED) / 0.12;
            foreach (var L in lets)
            {
                if (!L.on) continue;
                double sx = 2, sy = 2, flash = L.flash;
                if (!L.landed && L.v > 150) { sx = 1.8; sy = 2.3; }
                if (L.sq > 0) { sx = 2 * (1 + 0.22 * L.sq); sy = 2 * (1 - 0.22 * L.sq); }
                double pu = (t - L.pop) / 0.07, hop = seg(t, L.pop - 0.1, L.pop);
                if (pu >= 1) continue;
                if (hop > 0 && pu <= 0) { sx = 2 * (1 - 0.1 * hop); sy = 2 * (1 + 0.15 * hop); }
                if (pu > 0) { sx = sy = 2 * (1 + 0.3 * pu); flash = 1; }
                flash = Math.Max(flash, done > 0 && done < 1 ? 1 - done : 0);
                double h = 7 * sy, w = L.w * sx;
                items.Add(new WordItem { g = L.g, x = L.cx - w / 2, y = BASE + L.off - h - 3 * ease.outQuad(hop), sx = sx, sy = sy, a = clamp((t - L.born) / 0.05), flash = flash });
            }
            double sh = seg(t, SHINE, SHINE + 0.34);
            double? shine = sh > 0 && sh < 1 ? X0 - 14 + (right - X0 + 30) * ease.inOutSine(sh) : null;
            drawWord(p, items, new WordStyle { fill = new[] { C[3], C[4], C[5], C[6] }, edge = WHITE, under = C[2], outline = C[0], shadow = SHADOW, shine = shine, shineY = TY, glint = C[6] });
            if (shine.HasValue && shine.Value > X0 && shine.Value < right) p.glowLine(shine.Value, TY, shine.Value + 8.4, BASE, 9, C[6], 0.3);
            double hold = smooth(0.9, 1.2, t) * (1 - smooth(EXIT, EXIT + 0.4, t));
            if (hold > 0) p.glow(0, TY + 7, 50, C[5], 0.22 * hold + (done > 0 && done < 1 ? 0.3 * (1 - done) : 0));
            foreach (var L in lets)
            {
                double u = (t - L.pop - 0.07) / 0.16;
                if (u > 0 && u < 1) sparkle(p, L.cx, BASE - 7, 6 * (1 - u) * (1 - u), C[6], C[5], 0.5);
            }
            double g = (t - SHINE - 0.3) / 0.26;
            if (g > 0 && g < 1) sparkle(p, right - 2, TY + 1, 7 * sin(g * Math.PI), C[6], C[5], 0.6);
            foreach (var s in sats)
            {
                double u = (t - s.t0) / s.dur;
                if (u > 0 && u < 1) sparkle(p, s.x, s.y, s.L * pow(sin(u * Math.PI), 0.7), C[6], C[5], 0.5);
            }
            lights.draw(p);
        }
    }
}
