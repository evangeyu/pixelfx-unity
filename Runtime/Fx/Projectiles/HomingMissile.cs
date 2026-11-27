// The blast's particle recipe (fire that cools, sparks, embers, grit, rocks, scorch, floor ring, lights) is adapted
// from Sprite Fusion's open-source explosion (https://www.spritefusion.com/pixel-art-vfx/explosion),
// MIT License, Copyright (c) 2026 Hugo Duprez.
// port-of: src/fx/projectiles/homing-missile.js@97b9950edf53b3a8cb804ea0027ecea2c1f0dc4d
using System;
using System.Collections.Generic;
using static PixelFx.Px;
using static PixelFx.Effects.ProjectilesLib;

namespace PixelFx.Effects
{
    public sealed class HomingMissile : Effect
    {
        public const string ID = "projectiles/homing-missile";

        private static readonly Meta META = new Meta
        {
            name = "Homing missile",
            desc = "A missile kicks off, arcs up, rolls over and dives onto its target (the origin), its smoke trail left hanging in the air, and hits in a fiery blast of flame, sparks and rocks.",
            tags = new[] { "projectile", "missile", "rocket", "homing", "smoke", "explosion", "one-shot" },
            size = new double[] { 248, 140 },
            origin = new double[] { 160, 120 },
            duration = 3.8,
            loop = false,
            fps = 30,
            bg = "ground",
            options = new Opts
            {
                ["palette"] = new[] { "#4a1712", "#8a1f17", "#c9281f", "#f2561d", "#ff8a2a", "#ffc23d", "#ffe26b", "#fff3a6", "#ffffff" },
                ["metal"] = new[] { "#25243a", "#3e4058", "#61667f", "#8e97b0", "#c4cce0" },
                ["smoke"] = new[] { "#26222e", "#3b3644", "#544e5e", "#6f6979", "#8c8596", "#aca5b5", "#cbc4d2" },
                ["stone"] = "#4a3f69",
                ["seed"] = 8.0,
            },
        };

        public override Meta meta => META;

        private const double FLY = 1.15;
        // the path: up out of the launcher, over the top, and down onto the target, faster all the way
        private static readonly double[][] PATH = { new double[] { -130, -22 }, new double[] { -114, -110 }, new double[] { -30, -120 }, new double[] { 0, 0 } };

        private static (double x, double y) at(double u)
        {
            double v = 1 - u, a = v * v * v, b = 3 * v * v * u, c = 3 * v * u * u, d = u * u * u;
            return (a * PATH[0][0] + b * PATH[1][0] + c * PATH[2][0] + d * PATH[3][0], a * PATH[0][1] + b * PATH[1][1] + c * PATH[2][1] + d * PATH[3][1]);
        }

        private static double heading(double u)
        {
            var v = 1 - u;
            double d(int i) => 3 * v * v * (PATH[1][i] - PATH[0][i]) + 6 * v * u * (PATH[2][i] - PATH[1][i]) + 3 * u * u * (PATH[3][i] - PATH[2][i]);
            return Math.Atan2(d(1), d(0));
        }

        private static double progress(double t) => pow(clamp(t / FLY), 1.45);

        // the missile, nose right: fins, a body lit on top, a red warhead with a white tip
        private static readonly string[] MISSILE = { "ff..........", ".fhhhhhhhre.", "nmmmmmmmmrrw", ".fsssssssrd.", "ff.........." };
        private static readonly int SCORCH0 = hex("#0d0a12"), SCORCH1 = hex("#17121d"), ROCK_EDGE = hex("#1a1422");

        private int[] F, M, SM, WR;
        private int stLight, stBody, stShade, stDust;
        private Rng R;
        private Particles ps;
        private Smoke smoke;
        private Bits rocks;
        private Lights lights;
        private Dictionary<char, int> pal;
        private double t, emit;
        private bool hit;

        public override void create(Opts o)
        {
            F = fit(o.colors("palette"), 9);
            M = fit(o.colors("metal"), 5);
            SM = fit(o.colors("smoke"), 7);
            R = new Rng(o.num("seed"));
            Func<double, double> floor = _ => 0;
            var st = o.color("stone");
            stLight = mix(scale(st, 1.35), WHITE, 0.08);
            stBody = st;
            stShade = scale(st, 0.64);
            stDust = mix(scale(st, 1.2), hex("#968c96"), 0.3);
            ps = new Particles(new ParticlesOpts { rng = R, ground = floor, sparks = new[] { F[7], F[6], F[4], F[3] } });
            smoke = new Smoke(R);
            rocks = new Bits(floor);
            lights = new Lights();
            pal = new Dictionary<char, int> { ['f'] = M[1], ['h'] = M[4], ['m'] = M[3], ['s'] = M[1], ['n'] = M[0], ['r'] = F[2], ['e'] = F[3], ['d'] = F[1], ['w'] = WHITE };
            WR = new[] { SM[0], mix(F[1], SM[1], 0.5), mix(F[2], SM[2], 0.4), F[3], F[4], F[6], F[7] };
            t = 0;
            emit = 0;
            hit = false;
            lights.add(PATH[0][0], PATH[0][1], 30, F[4], 0.7, 0.25);
            for (var i = 0; i < 6; i++) smoke.add(new Smoke.Puff { x = PATH[0][0] + 2, y = PATH[0][1] + 2, vx = R.range(-30, 20), vy = R.range(-10, 15), r0 = 2, r1 = R.range(5, 7.5), life = R.range(1.2, 1.8), a = 0.6, warm = 1, rise = 8 });
        }

        private void blast()
        {
            const double Y = -6;
            lights.add(0, Y - 2, 52, hex("#ffb060"), 0.8, 0.8);
            lights.add(0, Y - 2, 30, WHITE, 0.75, 0.1);
            for (var i = 0; i < 26; i++)
            {
                double a = R.range(0, TAU), d = R.range(0, 6), sp = R.range(30, 170);
                ps.spawn(P.FIRE, cos(a) * d, Y + sin(a) * d, cos(a) * sp, sin(a) * sp * 0.75 - 40, R.range(0.45, 0.95), 0, R.range(3.2, 6.5));
            }
            for (var i = 0; i < 5; i++) ps.spawn(P.FIRE, R.range(-3, 3), Y, R.range(-10, 10), -R.range(90, 150), R.range(0.7, 1.1), 0, R.range(4, 5.5), R.range(0, 0.08));
            for (var i = 0; i < 70; i++)
            {
                double a = R.range(Math.PI + 0.12, TAU - 0.12), sp = R.range(110, 280);
                ps.spawn(P.SPARK, 0, Y, cos(a) * sp, sin(a) * sp - 40, R.range(0.2, 0.65));
            }
            for (var i = 0; i < 22; i++)
            {
                double a = R.range(Math.PI, TAU), sp = R.range(30, 110);
                ps.spawn(P.EMBER, cos(a) * 4, Y + sin(a) * 4, cos(a) * sp, sin(a) * sp - 50, R.range(0.9, 1.6), F[4]);
            }
            for (var i = 0; i < 16; i++)
                rocks.add(new Bit { kind = B.CHUNK, x = R.range(-5, 5), y = -2, vx = R.range(-110, 110), vy = -R.range(140, 290), g = 1, drag = 0.4, bounce = 0.3, life = R.range(1.5, 2.2), a = R.range(0, TAU), va = R.range(-16, 16), s = R.Int(1, 2) });
            for (var i = 0; i < 60; i++)
            {
                var u = R.range(-1, 1);
                double a = -Math.PI / 2 + u * 0.55, sp = R.range(80, 220) * (1 - 0.4 * Math.Abs(u));
                ps.spawn(P.GRIT, u * 4, -1, cos(a) * sp, sin(a) * sp, R.range(1, 1.8), R.pick(new[] { stLight, stBody, stBody, stShade }), R.chance(0.4) ? 2 : 1);
            }
            // the smoke: a column off the fire and dust rolling out along the floor, lit by the blast at first
            for (var i = 0; i < 18; i++)
            {
                double a = R.range(Math.PI * 1.15, Math.PI * 1.85), sp = R.range(20, 90);
                smoke.add(new Smoke.Puff { x = cos(a) * 4, y = Y + sin(a) * 4, vx = cos(a) * sp * 0.7, vy = sin(a) * sp - 45 * (i / 18.0), r0 = 3, r1 = R.range(8, 14), life = R.range(1.7, 2.2), a = 0.62, b = 0.88, warm = 1, rise = 30 + i * 2, drag = 1.8, delay = R.range(0.05, 0.35) });
            }
            for (var i = 0; i < 12; i++)
            {
                var s = R.sign();
                smoke.add(new Smoke.Puff { x = s * R.range(0, 6), y = -3, vx = s * R.range(60, 150), vy = -R.range(3, 12), r0 = 2.5, r1 = R.range(6, 9), life = R.range(1.1, 1.7), a = 0.5, b = 0.75, warm = 0.3, rise = 6, drag = 3 });
            }
        }

        public override void update(double dt, Opts o)
        {
            t += dt;
            if (t < FLY)
            {
                // the trail: puffs left behind along the path, hanging where they're dropped, swelling and thinning
                var u = progress(t);
                var (x, y) = at(u);
                var h = heading(u);
                double cx = cos(h), cy = sin(h);
                var (px, py) = at(progress(Math.Max(0, t - dt)));
                // one puff every pixel and a half of flight, wherever along this step it fell, so the trail has no beads
                for (emit += hypot(x - px, y - py) / 1.5; emit > 1; emit--)
                {
                    var f = (emit - 1) / Math.Max(1e-6, hypot(x - px, y - py) / 1.5);
                    double ex = x + (px - x) * f, ey = y + (py - y) * f;
                    smoke.add(new Smoke.Puff { x = ex - cx * 7 + R.range(-0.6, 0.6), y = ey - cy * 7 + R.range(-0.6, 0.6), vx = -cx * R.range(10, 30) + R.range(-6, 6), vy = -cy * R.range(10, 30) + R.range(-6, 6), r0 = 1.4, r1 = R.range(3.5, 6), life = R.range(1.5, 2.3), a = 0.5, b = 0.9, warm = 0.8, rise = 4, drag = 3, grow = 1.2 });
                }
                if (R.chance(0.35))
                {
                    double a = h + Math.PI + R.range(-0.5, 0.5), sp = R.range(40, 140);
                    ps.spawn(P.SPARK, x - cx * 7, y - cy * 7, cos(a) * sp, sin(a) * sp, R.range(0.15, 0.35));
                }
            }
            else if (!hit)
            {
                hit = true;
                blast();
            }
            foreach (var b in rocks.list)
                if (b.rest && !b.flag)
                {
                    b.flag = true; // dusted
                    for (var i = 0; i < 2; i++) ps.spawn(P.DUST, b.x + R.range(-1, 1), -0.5, R.sign() * R.range(8, 30), -R.range(2, 14), R.range(0.3, 0.6), stDust, R.range(1.2, 2.2));
                }
            ps.update(dt);
            smoke.update(dt);
            rocks.update(dt);
            lights.update(dt);
        }

        public override void drawBack(Painter p, double tt, Opts o)
        {
            // the scorch: white-hot where it hit, cooling through the fire to soot, fading late
            if (!hit) return;
            double k = t - FLY, fade = 1 - smooth(META.duration - 1, META.duration - 0.2, t), rx = 16 * Math.Min(1, k / 0.06);
            for (var y = 0; y <= 2; y++)
                for (var x = Math.Floor(-rx); x <= Math.Ceiling(rx); x++)
                {
                    var d = hypot((x + 0.5) / rx, (y + 0.5) / 4);
                    if (d > 1) continue;
                    var T = pow(clamp(1 - k / 1.4), 1.4) * (1.25 - d) - rand(x * 31 + y, 3) * 0.35;
                    p.dot(x, y, T > 0.06 ? F[(int)Math.Max(1, Math.Min(8, round(T * 8)))] : d < 0.5 ? SCORCH0 : SCORCH1, fade);
                }
            var q = k / 0.45;
            if (q < 1) band(p, 0, 0.5, 60 * (1 - pow(1 - q, 3)), 0.16, Math.Max(1, 4 * (1 - q)), 1.15 - q, new[] { stBody, stLight, F[4], F[7] }, g => sin(g) < 0);
        }

        public override void draw(Painter p, double tt, Opts o)
        {
            var list = smoke.puffs();
            cloud(p, list, SM, WR, dens: 1.4, max: 0.82, lit: 1.4);
            if (hit)
            {
                var q = (t - FLY) / 0.45;
                if (q < 1) band(p, 0, 0.5, 60 * (1 - pow(1 - q, 3)), 0.16, Math.Max(1, 4 * (1 - q)), 1.15 - q, new[] { stBody, stLight, F[4], F[7] }, g => sin(g) >= 0);
            }
            foreach (var b in rocks.list)
            {
                double r = 0.6 + b.s * 0.75, fade = Math.Min(1, b.life / 0.5), lx = cos(b.a) * r * 0.4, ly = sin(b.a) * r * 0.4;
                p.shade(b.x - r - 1, b.y - r - 1, b.x + r + 1, b.y + r + 1, (x, y, out_) =>
                {
                    double dx = x - b.x, dy = y - b.y, d = hypot(dx * 1.15, dy);
                    if (d > r + 0.9) return 0;
                    var lit = dx * lx + dy * ly;
                    out_.c = d > r ? ROCK_EDGE : lit < -0.4 ? stLight : lit > 0.6 ? stShade : stBody;
                    out_.a = fade;
                    return 0;
                });
            }
            ps.draw(p);
            if (t < FLY)
            {
                var u = progress(t);
                var (x, y) = at(u);
                var h = heading(u);
                double cx = cos(h), cy = sin(h), fr = Math.Floor(t * 30);
                // the motor: a short white-hot jet that flickers, the missile riding its heading
                var J = 5 + 3 * rand(fr, 7);
                for (double d = 0; d <= J; d += 0.5)
                {
                    var v = d / J;
                    var c = v < 0.3 ? WHITE : v < 0.6 ? F[6] : F[4];
                    p.dot(x - cx * (6.5 + d), y - cy * (6.5 + d), c);
                    if (v < 0.5) p.dot(x - cx * (6.5 + d) - cy * 0.8, y - cy * (6.5 + d) + cx * 0.8, F[5]);
                }
                turnSprite(p, MISSILE, pal, x, y, h, 6, 2.5);
                p.glow(x - cx * 8, y - cy * 8, 18, F[4], 0.5);
                p.glow(x - cx * 7, y - cy * 7, 6, F[7], 0.5);
            }
            // the hit's flash: a white ball for two frames and a ring of flame
            var k = t - FLY;
            if (k >= 0 && k < 0.07)
            {
                var r = 14 * (0.8 + 0.2 * (1 - k / 0.07));
                p.circle(0, -6, r + 1.2, F[3]);
                p.circle(0, -6, r, k < 0.035 ? F[7] : F[6]);
                p.circle(0, -6, r * 0.6, k < 0.035 ? WHITE : F[7]);
            }
            if (k >= 0 && k < 0.3)
            {
                var rr = 8 + 30 * (1 - pow(1 - k / 0.3, 3));
                p.ring(0, -6, rr, Math.Max(1, 2.5 * (1 - k / 0.3) + 0.4), F[5], alphaFn((v, ang) => -6 + sin(ang) * rr > 0 ? 0 : Math.Min(1, (1 - k / 0.3) * 1.6)));
            }
            lights.draw(p);
        }
    }
}
