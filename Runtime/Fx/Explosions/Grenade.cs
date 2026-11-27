// The blast (fire puffs that cool into smoke, sparks, grit, scorch, rings, lights) is adapted from Sprite Fusion's
// open-source explosion (https://www.spritefusion.com/pixel-art-vfx/explosion), MIT License, Copyright (c) 2026 Hugo Duprez.
// port-of: src/fx/explosions/grenade.js@9445937985bf8cbf63fcb1d708cc634c463bcea9
using System;
using System.Collections.Generic;
using static PixelFx.Px;
using static PixelFx.Effects.ExplosionsLib;

namespace PixelFx.Effects
{
    public sealed class Grenade : Effect
    {
        public const string ID = "explosions/grenade";

        private static readonly Meta META = new Meta
        {
            name = "Grenade",
            desc = "A grenade is lobbed in, bounces, rolls to a stop with its fuse fizzing, shudders, then blows: a white flash, shrapnel streaks, sparks, a small fireball and a scorch.",
            tags = new[] { "explosion", "grenade", "shrapnel", "fire", "smoke", "ground", "one-shot" },
            size = new double[] { 300, 200 },
            origin = new double[] { 160, 170 },
            duration = 4.2,
            loop = false,
            fps = 30,
            bg = "ground",
            options = new Opts
            {
                ["palette"] = new[] { "#4a1712", "#c9281f", "#f2561d", "#ff8a2a", "#ffc23d", "#ffe26b", "#fff3a6", "#ffffff" },
                ["body"] = new[] { "#141a10", "#2c3a1e", "#4a5c30", "#6e8446", "#9ab06a" },
                ["seed"] = 6.0,
            },
        };

        public override Meta meta => META;

        private const double BLOW = 1.62, RB = 6.2;
        private static readonly int DUST = hex("#7d7280"), FUSE_SMOKE = hex("#8a8494");
        private static readonly int[] METAL = { hex("#3a3c46"), hex("#6a6e7c"), hex("#a8acb8") };
        private static readonly int[] GRITS = { hex("#5a4f6b"), hex("#3e3650"), hex("#776c88") };
        private static readonly int[] M = { hex("#2a2c36"), hex("#5e6270"), hex("#9a9eac"), hex("#d0d4de") };
        private static readonly Func<double, bool> FarHalf = g => sin(g) < 0, NearHalf = g => sin(g) >= 0;

        private int[] F, FR, HR, G, RING;
        private Rng R;
        private double X0, X1, Y0, Y1;
        private Particles ps;
        private Lights lights;
        private Bits bits;
        // the grenade: lobbed from the left, it bounces, rolls and settles
        private double gx, gy, gvx, gvy, ga, gva;
        private bool grest;
        private double t, bx;
        private bool blown;

        public override void create(Opts o)
        {
            F = fit(o.colors("palette"), 8);
            FR = fireRamp(F);
            HR = heatRamp(FR);
            G = fit(o.colors("body"), 5);
            R = new Rng(o.num("seed"));
            Func<double, double> floor = _ => 0;
            double W = META.size[0], H = META.size[1], OX = META.origin[0], OY = META.origin[1];
            X0 = -OX + 3;
            X1 = W - OX - 3;
            Y0 = -OY + 3;
            Y1 = H - OY - 3;
            ps = new Particles(new ParticlesOpts { rng = R, ground = floor, sparks = new[] { F[6], F[5], F[3], F[2] } });
            lights = new Lights();
            bits = new Bits(floor);
            RING = new[] { hex("#4a3f69"), hex("#6e6390"), F[3], F[6] };
            gx = -140;
            gy = -70;
            gvx = 168;
            gvy = -150;
            ga = 0;
            gva = -9;
            grest = false;
            t = 0;
            blown = false;
            bx = 0;
        }

        private void blast()
        {
            blown = true;
            bx = gx;
            const double y = -5;
            lights.add(bx, y - 10, 70, mix(F[3], F[6], 0.45), 0.85, 0.5);
            lights.add(bx, y, 30, WHITE, 0.7, 0.07);
            // shrapnel: hot streaks flying straight and far, sparks that fall and bounce
            for (var i = 0; i < 38; i++)
            {
                double a = R.range(-Math.PI + 0.04, -0.04), sp = R.range(380, 640);
                ps.spawn(P.MOTE, bx, y, cos(a) * sp, sin(a) * sp, R.range(0.12, 0.26), R.pick(new[] { F[7], F[6], F[5] }), R.range(0.6, 0.9));
            }
            for (var i = 0; i < 60; i++)
            {
                double a = R.range(0, TAU), sp = R.range(140, 360);
                ps.spawn(P.SPARK, bx, y, cos(a) * sp, sin(a) * sp - 60, R.range(0.2, 0.55));
            }
            // a small fireball that cools into smoke
            for (var i = 0; i < 4; i++) ps.spawn(P.FIRE, bx + R.range(-2, 2), y + R.range(-2, 2), R.range(-15, 15), R.range(-30, -8), R.range(0.16, 0.26), 0, R.range(6, 8));
            for (var i = 0; i < 16; i++)
            {
                double a = R.range(-Math.PI - 0.2, 0.2), d = R.range(0, 6), sp = R.range(40, 150);
                ps.spawn(P.FIRE, bx + cos(a) * d, y + sin(a) * d, cos(a) * sp, sin(a) * sp * 0.8 - 30, R.range(0.45, 0.9), 0, R.range(3.5, 7), 0, R.chance(0.5) ? PF.SMOKES : 0);
            }
            for (var i = 0; i < 9; i++)
            {
                double a = R.range(-Math.PI, 0), d = R.range(2, 10);
                ps.spawn(P.SMOKE, bx + cos(a) * d, y + sin(a) * d, cos(a) * 25, -R.range(20, 60), R.range(1.4, 2.1), 0, R.range(6, 10), R.range(0.05, 0.3), PF.BIG);
            }
            for (var i = 0; i < 30; i++)
            {
                double a = R.range(0, TAU), sp = R.range(30, 120);
                ps.spawn(P.EMBER, bx, y, cos(a) * sp, sin(a) * sp - 50, R.range(0.8, 1.8), F[3]);
            }
            // the casing in pieces, and the floor's grit and dust
            for (var i = 0; i < 12; i++)
            {
                double a = R.range(-Math.PI + 0.2, -0.2), sp = R.range(150, 330);
                bits.add(new Bit { kind = B.SHARD, x = bx, y = y, vx = cos(a) * sp, vy = sin(a) * sp, g = 1, drag = 0.5, bounce = 0.3, life = R.range(1.4, 2.1), a = R.range(0, TAU), va = R.range(-24, 24), s = R.range(2, 3.5), c = R.pick(METAL) });
            }
            for (var i = 0; i < 70; i++)
            {
                var u = R.range(-1, 1);
                double a = -Math.PI / 2 + u * 0.8, sp = R.range(100, 300) * (1 - 0.4 * Math.Abs(u));
                ps.spawn(P.GRIT, bx + u * 4, -1, cos(a) * sp, sin(a) * sp, R.range(1, 1.8), R.pick(GRITS), R.chance(0.35) ? 2 : 1);
            }
            for (var i = 0; i < 10; i++)
            {
                var s = R.sign();
                ps.spawn(P.SMOKE, bx + s * R.range(0, 6), -R.range(1, 4), s * R.range(60, 180), -R.range(2, 10), R.range(1, 1.7), DUST, R.range(5, 8), R.range(0, 0.05), PF.BIG);
            }
        }

        public override void update(double dt, Opts o)
        {
            t += dt;
            if (!blown)
            {
                // the lob, the bounces, the roll
                if (!grest)
                {
                    gvy += 900 * dt;
                    gx += gvx * dt;
                    gy += gvy * dt;
                    if (gy >= -RB && gvy > 0)
                    {
                        gy = -RB;
                        if (gvy > 90)
                        {
                            // a clink, a puff of dust
                            for (var i = 0; i < 4; i++) ps.spawn(P.DUST, gx + R.range(-2, 2), -0.5, R.sign() * R.range(10, 40), -R.range(4, 16), R.range(0.3, 0.6), DUST, R.range(1.5, 2.6));
                            for (var i = 0; i < 3; i++) ps.spawn(P.SPARK, gx, -1, R.range(-60, 60), -R.range(40, 120), R.range(0.08, 0.16));
                            gvy = -gvy * 0.36;
                            gvx *= 0.8;
                        }
                        else gvy = 0;
                    }
                    if (gy >= -RB - 0.01 && gvy == 0)
                    {
                        gvx -= gvx * 2.4 * dt;
                        gva = -gvx / RB;
                        if (Math.Abs(gvx) < 3)
                        {
                            grest = true;
                            gvx = 0;
                        }
                    }
                    ga += gva * dt;
                }
                // the fuse: sparks spitting off its tip, a thread of smoke, faster as it runs down
                var tip = fuse(gx, gy, ga);
                var hurry = smooth(BLOW - 0.5, BLOW, t);
                if (R.chance((24 + 50 * hurry) * dt)) ps.spawn(P.SPARK, tip.x, tip.y, R.range(-50, 50), -R.range(30, 110), R.range(0.08, 0.2));
                if (R.chance(9 * dt)) ps.spawn(P.VAPOUR, tip.x, tip.y - 1, R.range(-4, 4), -R.range(10, 20), R.range(0.5, 0.9), FUSE_SMOKE, R.range(1.2, 2));
                if (t >= BLOW) blast();
            }
            bits.update(dt);
            for (var i = bits.list.Count - 1; i >= 0; i--)
                if (bits.list[i].x < X0 + 3 || bits.list[i].x > X1 - 3 || bits.list[i].y < Y0 + 3) bits.list.RemoveAt(i);
            ps.update(dt);
            cull(ps, X0, Y0, X1, Y1);
            fadeEdges(ps, X0, X1, 24, Y1);
            lights.update(dt);
        }

        public override void drawBack(Painter p, double tt, Opts o)
        {
            if (blown)
            {
                var u = t - BLOW;
                scorch(p, HR, u, 22, 1.6, 1 - smooth(META.duration - BLOW - 0.8, META.duration - BLOW - 0.15, u), 2);
                var k = u / 0.4;
                if (k < 1) band(p, bx, 0.5, 70 * ease.outCubic(k), 0.16, Math.Max(1, 3.5 * (1 - k)), 1.15 - k, RING, FarHalf);
            }
            drawPs(p, ps, "back", FR);
        }

        public override void draw(Painter p, double tt, Opts o)
        {
            if (!blown)
            {
                // the grenade, shuddering in its last half second, the fuse glowing
                double shake = smooth(BLOW - 0.45, BLOW, t), jx = shake * sin(t * 90) * 0.8;
                drawGrenade(p, G, gx + jx, gy, ga);
                var tip = fuse(gx + jx, gy, ga);
                p.px(tip.x, tip.y, sin(t * 50) > 0 ? F[6] : F[5]);
                p.glow(tip.x, tip.y, 6 + 3 * shake, F[4], 0.5 + 0.3 * sin(t * 37));
            }
            else
            {
                double u = t - BLOW, k = u / 0.4;
                if (k < 1) band(p, bx, 0.5, 70 * ease.outCubic(k), 0.16, Math.Max(1, 3.5 * (1 - k)), 1.15 - k, RING, NearHalf);
            }
            bits.draw(p);
            drawPs(p, ps, "front", FR);
            if (blown)
            {
                var u = t - BLOW;
                // the flash: a hot disc for two frames, a flare, a ring of light
                if (u < 0.07)
                {
                    double k2 = 1 - u / 0.07, r = 11 * (0.8 + 0.2 * k2);
                    p.circle(bx, -6, r + 1.2, F[2]);
                    p.circle(bx, -6, r, k2 > 0.45 ? F[6] : F[5]);
                    p.circle(bx, -6, r * 0.6, k2 > 0.45 ? WHITE : F[6]);
                }
                if (u < 0.2) flare(p, bx, -6, 40 * pow(1 - u / 0.2, 1.4), 1 - u / 0.2, F);
                if (u < 0.3)
                {
                    double k3 = u / 0.3, e = 1 - pow(1 - k3, 3);
                    var r = 8 + 40 * e;
                    p.ring(bx, -6, r, Math.Max(1, 2.5 * (1 - k3) + 0.4), F[5], alphaFn((v, an) => sin(an) * r > 9 ? 0 : Math.Min(1, (1 - k3) * 1.6)));
                }
                pool(p, bx, 1, 70, 12, F[3], 0.55 * Math.Max(0, 1 - u / 0.6));
            }
            lights.draw(p);
        }

        // where the fuse's tip is: on top of the grenade, turning with it
        private static (double x, double y) fuse(double x, double y, double a)
        {
            double ca = cos(a), sa = sin(a);
            return (x + sa * 10.4, y - ca * 10.4);
        }

        // a pineapple grenade turned by a (about 11 x 15 px): an oval body with grooves, lit from the top left, an
        // outline, a metal cap with a ring pin, a lever down its side
        private static void drawGrenade(Painter p, int[] G, double x, double y, double a)
        {
            double ca = cos(a), sa = sin(a);
            p.shade(x - 13, y - 13, x + 13, y + 13, (px, py, out_) =>
            {
                double dx = px - x, dy = py - y, u = dx * ca + dy * sa, v = -dx * sa + dy * ca; // u across, v along (cap at v < 0)
                // the cap, its ring, and the lever pressed down the side
                if (v < -5 && v > -10.2 && Math.Abs(u) < 2.4) return v < -9.4 || Math.Abs(u) > 1.7 ? M[0] : u < -0.6 ? M[3] : M[2];
                if (hypot(u + 3.4, v + 8) < 1.9 && hypot(u + 3.4, v + 8) > 0.9) return M[2];
                if (u > 2.2 && u < 3.6 && v > -8.6 && v < 2) return u > 3 ? M[0] : M[1];
                var e = pow(u / 5.1, 2) + pow((v - 0.6) / 6.4, 2);
                if (e > 1.2) return 0;
                if (e > 1) return OUTLINE;
                // grooves cut the body into knobbly segments; light from the top left in world space
                var lit = -(dx * 0.6 + dy * 0.8) / 6;
                bool gv = Math.Abs(((v + 30) % 3.1) - 1.55) < 0.45, gu = Math.Abs(((u + 30) % 3.4) - 1.7) < 0.45;
                var i = (int)Math.Max(0, Math.Min(4, round(2 + lit * 1.7 - (gv || gu ? 1 : 0) + (e < 0.3 && lit > 0.3 ? 1 : 0))));
                return G[i];
            });
        }
    }
}
