// The pull that swirls motes into the core and the collapse burst are adapted from Sprite Fusion's open-source
// black-hole (https://www.spritefusion.com/pixel-art-vfx/black-hole), the sparks, rings and smoke from his explosion,
// MIT License, Copyright (c) 2026 Hugo Duprez.
// port-of: src/fx/shadow/dark-explosion.js@0a088c0633e271d5a0b2a2f089d816c7ab6cf4a0
using System;
using System.Collections.Generic;
using static PixelFx.Px;

namespace PixelFx.Effects
{
    public sealed class DarkExplosion : Effect
    {
        public const string ID = "shadow/dark-explosion";

        private static readonly Meta META = new Meta
        {
            name = "Dark explosion",
            desc = "Motes swirl into a pulsing core, a black star cuts across a violet-white flash, and a black sphere burns at the rim, throws lit shards and smoke, then collapses.",
            tags = new[] { "shadow", "explosion", "void", "dark", "magic", "impact", "one-shot" },
            size = new double[] { 280, 248 },
            origin = new double[] { 140, 206 },
            duration = 3.8,
            loop = false,
            fps = 30,
            bg = "ground",
            options = new Opts { ["palette"] = ShadowLib.VOID, ["seed"] = 6.0 },
        };

        public override Meta meta => META;

        private const double Y = -54, RS = 16, REL = 0.52, BURN = 1.62, POP = 1.84;
        private static readonly int SMOKE = hex("#5d5468");

        private static void sphere(Painter p, int[] C, double r, double t, double heat)
        {
            if (r < 0.6) return;
            double E = r + 12 * heat + 2;
            p.shade(-E, Y - E, E, Y + E, (x, y, @out) =>
            {
                double dx = x, dy = y - Y, d = Math.Sqrt(dx * dx + dy * dy);
                if (d > E) return 0;
                if (d < r - 0.5)
                {
                    double e0 = r - d, a0 = Math.Atan2(dy, dx);
                    if (e0 < 1.4 && cos(a0 - 0.8) > 0.55) return C[2];
                    double qx = dx + r * 0.45, qy = dy + r * 0.45;
                    if (r > 8 && qx * qx + qy * qy < 1.6) return C[3];
                    return C[0];
                }
                double e = d - (r - 0.5);
                if (e < 1)
                {
                    @out.c = sin(Math.Atan2(dy, dx) * 7 + t * 9) > -0.6 ? WHITE : C[7];
                    @out.k = 0.4;
                    return 0;
                }
                double ang = Math.Atan2(dy + e * 0.6, dx), top = Math.Max(0, -sin(ang));
                double a1 = ang - t * 0.9, a2 = ang + t * 1.7;
                double i1 = round((a1 * 9) / TAU), i2 = round((a2 * 15) / TAU);
                double T1 = pow(0.5 + 0.5 * cos(a1 * 9), 3) * (0.55 + 0.45 * noise(t * 7 + i1 * 3.7, 1));
                double T2 = pow(0.5 + 0.5 * cos(a2 * 15), 4) * (0.5 + 0.5 * noise(t * 11 + i2 * 5.1, 2));
                double h = heat * (0.3 + 0.95 * top) * (1.5 + 12 * Math.Max(0, T1) + 6 * Math.Max(0, T2));
                if (e > h + 1) return 0;
                double u = (e - 1) / h;
                @out.c = u < 0.18 ? WHITE : u < 0.4 ? C[7] : u < 0.62 ? C[6] : u < 0.84 ? C[5] : C[4];
                @out.a = u < 0.8 ? 1 : (1 - u) * 5;
                if (u < 0.6 && (((int)Math.Floor(x) + (int)Math.Floor(y)) & 1) == 0) @out.k = 0.25 * (1 - u);
                return 0;
            });
        }

        private sealed class LightPulse
        {
            public double x, y, r;
            public int c;
            public double k, life, max, delay;
        }

        private sealed class ShockRing
        {
            public double r0, r1, life, max, th, delay;
            public bool hot;
        }

        private int[] C;
        private Rng R;
        private Particles ps, embers;
        private Puffs puffs;
        private Bits bits;
        private List<LightPulse> lights;
        private List<ShockRing> rings;
        private double t, acc, dustAcc, flick;
        private bool released, collapsing, popped;

        private static double coreR(double tt) => tt < REL - 0.07 ? 1.5 + 5 * ease.inQuad(tt / REL) : 1;
        private static double sphereR(double tt)
        {
            if (tt < REL) return 0;
            if (tt < BURN) return RS * ease.outBack(clamp((tt - REL) / 0.14), 2.4) * (1 + 0.06 * smooth(REL + 0.3, BURN, tt) + 0.02 * sin(tt * 11));
            if (tt < POP) return RS * 1.08 * (1 - ease.inQuad((tt - BURN) / (POP - BURN)));
            return 0;
        }
        private static double starL(double tt) => tt < REL || tt > REL + 0.26 ? 0 : 60 * (1 - ease.inQuad(clamp((tt - REL - 0.05) / 0.21)));
        private static double starRot(double tt) => 0.32 + (tt - REL) * 2.2;
        private static double burning(double tt) => tt < REL ? clamp(tt / REL) * 0.7 : tt < BURN ? 1 : tt < POP ? 1.2 : Math.Max(0, 1 - (tt - POP) / 0.35);

        private void light(double x, double y, double r, int c, double k, double life) =>
            lights.Add(new LightPulse { x = x, y = y, r = r, c = c, k = k, life = life, max = life });

        private static (double x, double y) rim(double a, double r) => (cos(a) * r, Y + sin(a) * r);

        public override void create(Opts o)
        {
            C = fit(o.colors("palette"), 8);
            R = new Rng(o.num("seed"));
            Func<double, double> floor = _ => 0;
            ps = new Particles(new ParticlesOpts { rng = R, ground = floor, sparks = new[] { WHITE, C[7], C[6], C[5] } });
            embers = new Particles(new ParticlesOpts { rng = R, ground = floor, sparks = new[] { C[7], C[6], C[5], C[4] } });
            puffs = new Puffs(new PuffsOpts
            {
                rng = R,
                flame = new[] { WHITE, C[7], C[6], C[5], C[5], C[4], C[4], C[3], C[2] },
                soot = new[] { mix(mix(C[3], C[1], 0.3), SMOKE, 0.45), mix(C[1], SMOKE, 0.3) },
                cap = mix(mix(C[4], C[2], 0.5), SMOKE, 0.4),
                rim = new[] { C[6], C[5], C[4] },
                floor = floor,
            });
            bits = new Bits(floor);
            lights = new List<LightPulse>();
            rings = new List<ShockRing>();
            t = 0; released = false; collapsing = false; popped = false; acc = 0; dustAcc = 0; flick = 1;
        }

        private void release()
        {
            light(0, Y, 100, C[4], 1.25, 0.85);
            light(0, Y, 86, mix(C[6], WHITE, 0.5), 1.3, 0.22);
            rings.Add(new ShockRing { r0 = RS, r1 = 104, life = 0.46, max = 0.46, th = 3.6, hot = true, delay = 0 });
            rings.Add(new ShockRing { r0 = RS * 0.8, r1 = 62, life = 0.3, max = 0.3, th = 1.6, hot = true, delay = 0.02 });
            rings.Add(new ShockRing { r0 = RS, r1 = 124, life = 0.62, max = 0.62, th = 1.2, hot = false, delay = 0.07 });
            for (var i = 0; i < 34; i++)
            {
                bool big = i < 20;
                double a = R.range(0, TAU);
                var (x, y) = rim(a, RS * 0.7);
                double sp = big ? R.range(80, 170) : R.range(130, 220);
                bits.add(new Bit { kind = B.SHARD, x = x, y = y, vx = cos(a) * sp, vy = sin(a) * sp - R.range(40, 110), g = 0.75, drag = big ? 1.3 : 1.7, bounce = 0.35, life = R.range(1.6, 2.6), a = R.range(0, TAU), va = R.range(-16, 16), s = big ? R.range(6, 11) : R.range(3, 4.5) });
            }
            for (var i = 0; i < 84; i++)
            {
                double a = R.range(0, TAU);
                var (x, y) = rim(a, RS * 0.8);
                double sp = R.range(120, 235);
                ps.spawn(P.SPARK, x, y, cos(a) * sp, sin(a) * sp - 50, R.range(0.2, 0.7));
            }
            for (var i = 0; i < 28; i++)
            {
                double a = R.range(0, TAU);
                var (x, y) = rim(a, RS * 0.9);
                double sp = R.range(30, 130);
                embers.spawn(P.EMBER, x, y, cos(a) * sp, sin(a) * sp - 40, R.range(1.3, 2.5));
            }
            for (var i = 0; i < 24; i++)
            {
                double a = R.range(0, TAU);
                var (x, y) = rim(a, RS * 0.9);
                double sp = R.range(15, 70);
                puffs.spawn(PK.SOOT, x, y, cos(a) * sp, sin(a) * sp * 0.8 - 14, R.range(2, 2.8), R.range(7, 12), R.range(0.02, 0.3));
            }
            for (var i = 0; i < 12; i++)
            {
                double s = i % 2 != 0 ? 1 : -1;
                puffs.spawn(PK.SOOT, s * R.range(10, 40), -R.range(2, 5), s * R.range(50, 120), -R.range(0, 10), R.range(1.6, 2.4), R.range(5, 9), R.range(0.08, 0.2));
            }
            for (var i = 0; i < 10; i++)
            {
                double a = -PI / 2 + R.range(-1.6, 1.6);
                var (x, y) = rim(a, RS);
                double sp = R.range(30, 80);
                puffs.spawn(PK.FLAME, x, y, cos(a) * sp, sin(a) * sp - 30, R.range(0.3, 0.6), R.range(2, 3.6), 0, R.chance(0.5));
            }
            ps.list.Clear();
            puffs.list.RemoveAll(q => q.delay <= 0);
        }

        private void pop()
        {
            light(0, Y, 56, WHITE, 0.9, 0.18);
            light(0, Y, 120, C[5], 0.8, 0.5);
            rings.Add(new ShockRing { r0 = 2, r1 = 40, life = 0.28, max = 0.28, th = 2, hot = true, delay = 0 });
            for (var i = 0; i < 26; i++)
            {
                double a = R.range(0, TAU), sp = R.range(120, 250);
                ps.spawn(P.SPARK, 0, Y, cos(a) * sp, sin(a) * sp - 40, R.range(0.2, 0.6));
            }
            for (var i = 0; i < 14; i++)
            {
                double a = R.range(0, TAU), sp = R.range(20, 90);
                embers.spawn(P.EMBER, 0, Y, cos(a) * sp, sin(a) * sp - 30, R.range(0.9, 1.6));
            }
            for (var i = 0; i < 10; i++)
            {
                double a = R.range(0, TAU), sp = R.range(20, 70);
                puffs.spawn(PK.SOOT, cos(a) * 3, Y + sin(a) * 3, cos(a) * sp, sin(a) * sp - 15, R.range(1.1, 1.7), R.range(3, 6), R.range(0, 0.08));
            }
            for (var i = 0; i < embers.list.Count; i++)
            {
                var q = embers.list[i];
                double dx = q.x, dy = q.y - Y, d = hypot(dx, dy);
                if (d == 0) d = 1;
                double f = 90 * Math.Max(0, 1 - d / 70);
                q.vx += (dx / d) * f;
                q.vy += (dy / d) * f - f * 0.3;
            }
            for (var i = 0; i < puffs.list.Count; i++)
            {
                var q = puffs.list[i];
                double dx = q.x, dy = q.y - Y, d = hypot(dx, dy);
                if (d == 0) d = 1;
                double f = 90 * Math.Max(0, 1 - d / 70);
                q.vx += (dx / d) * f;
                q.vy += (dy / d) * f - f * 0.3;
            }
            for (var i = 0; i < 12; i++)
                puffs.spawn(PK.SOOT, R.range(-6, 6), Y + R.range(-4, 6), R.range(-10, 10), -R.range(20, 55), R.range(1.3, 1.8), R.range(7, 12), R.range(0.02, 0.2));
        }

        public override void update(double dt, Opts o)
        {
            t += dt;
            flick = 0.88 + 0.12 * sin(t * 37) * sin(t * 23);
            if (t < REL - 0.06)
            {
                double k = t / REL;
                for (acc += dt * (90 + 150 * k); acc > 1; acc--)
                {
                    double a = R.range(0, TAU), D = R.range(36, 84), x = cos(a) * D, y = Math.Min(-3, Y + sin(a) * D), vt = R.range(50, 110), vi = R.range(10, 40);
                    ps.spawn(P.MOTE, x, y, -sin(a) * vt - cos(a) * vi, cos(a) * vt - sin(a) * vi, 0.9, R.pick(new[] { WHITE, C[6], C[6], C[5] }), R.range(0.7, 1.2));
                }
                if (R.chance(0.75))
                {
                    double a = R.range(0, TAU), D = R.range(28, 70), T = R.range(0.18, 0.28), v = (D * 3) / (exp(3 * T) - 1);
                    ps.spawn(P.STREAK, cos(a) * D, Y + sin(a) * D, -cos(a) * v, -sin(a) * v, T, R.chance(0.5) ? C[7] : C[6]);
                }
                if (t < REL - 0.2 && R.chance(0.16))
                {
                    double a = R.range(0, TAU), D = R.range(34, 60);
                    puffs.spawn(PK.SOOT, cos(a) * D, Y + sin(a) * D, -sin(a) * 40, cos(a) * 40, R.range(0.6, 0.9), R.range(3, 6));
                }
                ShadowLib.attract(ps.list, 0, Y, 2.2e6 * (0.3 + k), 110, 0.55, 2.5, dt, q => q.k == P.MOTE ? 1 : 0, 420);
                ShadowLib.attract(puffs.list, 0, Y, 1.2e6 * (0.3 + k), 90, 0.7, 4, dt, _ => 1, 160);
            }
            if (t >= REL && !released)
            {
                released = true;
                release();
            }
            if (released && t < BURN)
            {
                double sr = sphereR(t);
                for (acc += dt * 34; acc > 1; acc--)
                {
                    double a = -PI / 2 + R.gauss() * 1.1;
                    var (x, y) = rim(a, sr + 1);
                    double sp = R.range(10, 35);
                    puffs.spawn(PK.FLAME, x, y, cos(a) * sp, sin(a) * sp - R.range(10, 30), R.range(0.25, 0.45), R.range(1.2, 2.2), 0, R.chance(0.2));
                }
                if (R.chance(dt * 10))
                {
                    double a = -PI / 2 + R.range(-1.4, 1.4);
                    var (x, y) = rim(a, sr * 0.9);
                    puffs.spawn(PK.SOOT, x, y, cos(a) * 20, -R.range(15, 35), R.range(1.2, 1.7), R.range(5, 9));
                }
                if (R.chance(dt * 8))
                {
                    double a = R.range(0, TAU);
                    var (x, y) = rim(a, sr);
                    double sp = R.range(110, 200);
                    ps.spawn(P.SPARK, x, y, cos(a) * sp, sin(a) * sp - 40, R.range(0.2, 0.5));
                }
                if (R.chance(dt * 7))
                {
                    double a = -PI / 2 + R.range(-1.2, 1.2);
                    var (x, y) = rim(a, sr);
                    embers.spawn(P.EMBER, x, y, cos(a) * 30, -R.range(20, 50), R.range(0.9, 1.6));
                }
            }
            if (t >= BURN && !collapsing)
            {
                collapsing = true;
                for (var i = 0; i < 14; i++)
                {
                    double a = R.range(0, TAU), D = R.range(26, 48), T = R.range(0.14, 0.2), v = (D * 3) / (exp(3 * T) - 1);
                    ps.spawn(P.STREAK, cos(a) * D, Y + sin(a) * D, -cos(a) * v, -sin(a) * v, T, R.chance(0.5) ? WHITE : C[6]);
                }
            }
            if (collapsing && !popped)
                ShadowLib.attract(puffs.list, 0, Y, 1.4e6, 64, 0.6, 3, dt, q => q.k == PK.FLAME ? 1 : 0.35, 200);
            if (t >= POP && !popped)
            {
                popped = true;
                pop();
            }
            for (var ri = 0; ri < rings.Count; ri++)
            {
                var r = rings[ri];
                if (r.delay > 0 || !r.hot || r.th < 3) continue;
                double rr = r.r0 + (r.r1 - r.r0) * (1 - pow(r.life / r.max, 3)), rf = rr > -Y ? Math.Sqrt(rr * rr - Y * Y) : 0;
                if (rf > 0)
                    for (dustAcc += dt * 60; dustAcc > 1; dustAcc--)
                    {
                        double s = R.sign();
                        ps.spawn(P.DUST, s * rf + R.range(-2, 2), -R.range(1, 3), s * R.range(20, 50), -R.range(4, 14), R.range(0.4, 0.8), mix(C[2], C[3], R.next()), R.range(1.5, 3));
                    }
            }
            for (var i = lights.Count - 1; i >= 0; i--)
            {
                var q = lights[i];
                if (q.delay > 0) q.delay -= dt;
                else if ((q.life -= dt) <= 0) lights.RemoveAt(i);
            }
            for (var i = rings.Count - 1; i >= 0; i--)
            {
                var q = rings[i];
                if (q.delay > 0) q.delay -= dt;
                else if ((q.life -= dt) <= 0) rings.RemoveAt(i);
            }
            bits.update(dt);
            for (var i = 0; i < bits.list.Count; i++)
            {
                var b = bits.list[i];
                if (b.rest && !b.flag)
                {
                    b.flag = true;
                    b.a = round(b.a / PI) * PI + R.range(-0.2, 0.2);
                    b.y = -1;
                }
                if (b.life < 0.45 && b.aux == 0)
                {
                    b.aux = 1;
                    puffs.spawn(PK.SOOT, b.x, b.y - 1, R.range(-4, 4), -R.range(8, 16), R.range(0.6, 0.9), R.range(1.4, 2.4));
                }
            }
            puffs.update(dt);
            ps.update(dt);
            embers.update(dt);
        }

        public override void drawBack(Painter p, double _, Opts o)
        {
            double k = burning(t);
            foreach (var r in rings) floorRing(p, C, r, true);
            puffs.draw(p, PK.SOOT, new PuffLight { x = 0, y = Y, k = k * flick, reach = 84 });
            ps.draw(p, "back");
            if (k > 0) p.glow(0, -3, 74, C[4], 0.24 * Math.Min(1, k) * flick);
        }

        public override void draw(Painter p, double _, Opts o)
        {
            double sr = sphereR(t), k = burning(t), L = starL(t);
            foreach (var r in rings) floorRing(p, C, r, false);
            double cr = 0;
            if (t < REL)
            {
                double q = t / REL, ring = 3 + 74 * (1 - ease.inQuad(q));
                double beat = 1 + 0.3 * exp(-pow(t - REL * 0.5, 2) / 0.0015) + 0.4 * exp(-pow(t - REL * 0.8, 2) / 0.0015);
                cr = coreR(t) * beat;
                ShadowLib.ringFast(p, 0, Y, ring, 1, q > 0.7 ? C[6] : C[5], 0.2 + 0.7 * q);
                if (t > REL - 0.07) p.circle(0, Y, 1.6, WHITE);
                else sphere(p, C, cr, t, 0.3 + 0.3 * q);
                ShadowLib.halo(p, 0, Y, cr, cr + 14 + 30 * q, C[5], (0.45 + 0.7 * q) * beat);
                p.glow(0, Y, 60 + 30 * q, C[4], 0.12 + 0.3 * q);
            }
            double fu = (t - REL) / 0.12;
            if (fu >= 0 && fu < 1)
            {
                double r = 36 * (1 - 0.3 * fu);
                p.circle(0, Y, r + 1.5, C[5], 1.2 - fu);
                p.circle(0, Y, r, fu < 0.35 ? WHITE : C[6], 1.1 - fu);
                if (fu < 0.6) p.circle(0, Y, r * 0.62, WHITE);
            }
            foreach (var r in rings)
            {
                if (r.delay > 0) continue;
                double q = r.life / r.max, rr = r.r0 + (r.r1 - r.r0) * (1 - q * q * q), th = Math.Max(1, r.th * q + 0.4);
                ShadowLib.ringFast(p, 0, Y, rr, th, colorFn((v, _) => r.hot ? (v > 0.6 ? WHITE : v > 0.3 ? C[6] : C[5]) : (v > 0.5 ? C[5] : C[4])), alphaFn((_, g) => Y + sin(g) * rr > 0.5 ? 0 : Math.Min(1, q * 1.6)));
                if (r.hot) ShadowLib.ringLight(p, 0, Y, rr, 4, C[5], 0.4 * q, (_, y) => y < 0.5);
            }
            sphere(p, C, sr, t, t < BURN ? 1 : 1 + 0.5 * clamp((t - BURN) / (POP - BURN)));
            var star = L > 0 ? ShadowLib.blackStar(Y, L, starRot(t), 0.5, 0.4) : null;
            if (star != null)
            {
                double age = t - REL, fr = age < 0.12 ? 36 * (1 - 0.3 * (age / 0.12)) + 1.5 : 0, cut = Math.Max(fr, sr);
                star.draw(p, C[0], age < 0.1 ? C[5] : C[4], (x, y) => x * x + (y - Y) * (y - Y) < cut * cut);
            }
            puffs.draw(p, PK.FLAME);
            for (var i = 0; i < bits.list.Count; i++) ShadowLib.shard(p, bits.list[i], C, 0, Y, Math.Min(1, k) * 0.9);
            ps.draw(p, "front");
            embers.draw(p, "front");
            double pu = (t - POP) / 0.2;
            if (pu >= 0 && pu < 1) sparkle(p, 0, Y, 12 * (1 - pu), C[6], C[5], 0.7 * (1 - pu));
            foreach (var l in lights)
            {
                double q = l.life / l.max;
                p.glow(l.x, l.y, l.r * (0.55 + 0.45 * q), l.c, l.k * q * q);
            }
            if (sr > 1)
            {
                ShadowLib.halo(p, 0, Y, sr - 0.5, sr + 16, C[6], 0.5 * flick * Math.Min(1, k));
                p.glow(0, Y, sr + 54, C[4], 0.5 * flick * Math.Min(1, k));
            }
            double B0 = Math.Max(sr, cr) + 1;
            if (B0 > 2)
            {
                double rad = Math.Max(sr, cr) - 0.5;
                ShadowLib.unlight(p, -B0, Y - B0, B0, Y + B0, (x, y) => x * x + (y - Y) * (y - Y) < rad * rad);
            }
            if (star != null) star.unlight(p);
        }

        private static void floorRing(Painter p, int[] C, ShockRing r, bool back)
        {
            if (r.delay > 0 || !r.hot || r.th < 3) return;
            double q = r.life / r.max, rr = r.r0 + (r.r1 - r.r0) * (1 - q * q * q);
            if (rr <= -Y) return;
            double rf = Math.Sqrt(rr * rr - Y * Y);
            band(p, 0, 0.5, rf, 0.16, Math.Max(1, 3 * q), Math.Min(1, q * 1.5), new[] { C[3], C[4], C[5], C[6] }, g => (sin(g) < 0) == back);
            if (!back)
            {
                p.glow(-rf, -2, 16, C[5], 0.4 * q);
                p.glow(rf, -2, 16, C[5], 0.4 * q);
            }
        }
    }
}
