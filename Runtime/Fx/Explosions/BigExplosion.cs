// The blast recipe (fire puffs that cool into smoke, sparks, embers, burning brands, grit, rocks, scorch, rings) is
// adapted from Sprite Fusion's open-source explosion (https://www.spritefusion.com/pixel-art-vfx/explosion),
// MIT License, Copyright (c) 2026 Hugo Duprez.
// port-of: src/fx/explosions/big-explosion.js@c65b9b28822279573830d7d6eb2ba4afbd7e5de4
using System;
using System.Collections.Generic;
using static PixelFx.Px;
using static PixelFx.Effects.ExplosionsLib;

namespace PixelFx.Effects
{
    public sealed class BigExplosion : Effect
    {
        public const string ID = "explosions/big-explosion";

        private static readonly Meta META = new Meta
        {
            name = "Big explosion",
            desc = "A huge ground blast in three beats: a white dome, a rolling fireball that climbs into a mushrooming smoke column, heavy rocks, and fires left burning.",
            tags = new[] { "explosion", "fire", "smoke", "debris", "mushroom", "big", "ground", "one-shot" },
            size = new double[] { 360, 300 },
            origin = new double[] { 180, 262 },
            duration = 7.2,
            loop = false,
            fps = 30,
            bg = "ground",
            options = new Opts { ["palette"] = new[] { "#4a1712", "#c9281f", "#f2561d", "#ff8a2a", "#ffc23d", "#ffe26b", "#fff3a6", "#ffffff" }, ["stone"] = "#4a3f69", ["seed"] = 11.0 },
        };

        public override Meta meta => META;

        private const double RAD = 30, POWER = 1.45, EARTH = 1.6;
        // the plume's smoke, lit on top to sooty underneath
        private static readonly int[] SM = { hex("#83777f"), hex("#6e6470"), hex("#575060"), hex("#3f3947"), hex("#29242f") };
        private static readonly int ASH = hex("#221d26");
        private static readonly Func<double, bool> FarHalf = g => sin(g) < 0, NearHalf = g => sin(g) >= 0;

        private sealed class Beat
        {
            public double t, x, y, rad, power;
            public bool main;
        }

        // three detonations, a beat apart, climbing as they go
        private static readonly Beat[] BLASTS =
        {
            new Beat { t = 0, x = 0, y = -9, rad = RAD, power = POWER, main = true },
            new Beat { t = 0.13, x = -17, y = -30, rad = 17, power = 0.9 },
            new Beat { t = 0.25, x = 15, y = -46, rad = 15, power = 0.8 },
        };

        private sealed class Flash
        {
            public double x, y, r, life, max;
        }

        private sealed class Ring
        {
            public double x, y, r0, r1, life, max, thick;
            public int c;
        }

        private int[] F, FR, HR, RING;
        private Stone st;
        private Rng R;
        private int WARM;
        private double X0, X1, Y0, Y1;
        private Particles ps;
        private Blazes blazes;
        private Bits rocks;
        private Lights lights;
        private readonly List<Flash> flashes = new List<Flash>();
        private readonly List<Ring> rings = new List<Ring>();
        private Plume plume;
        private Column column;
        private double t;
        private int next;

        public override void create(Opts o)
        {
            F = fit(o.colors("palette"), 8);
            FR = fireRamp(F);
            HR = heatRamp(FR);
            st = stone(o.color("stone"));
            R = new Rng(o.num("seed"));
            Func<double, double> floor = _ => 0;
            WARM = mix(F[3], F[6], 0.45);
            double W = META.size[0], H = META.size[1], OX = META.origin[0], OY = META.origin[1];
            X0 = -OX + 3;
            X1 = W - OX - 3;
            Y0 = -OY + 3;
            Y1 = H - OY - 3;
            ps = new Particles(new ParticlesOpts { rng = R, ground = floor, sparks = new[] { F[6], F[5], F[3], F[2] }, onLand = (x, y) => blazes.add(x, y - 0.25, R.range(3, 4.4), R.range(0.7, 1.25)) });
            blazes = new Blazes(ps);
            rocks = new Bits(floor);
            lights = new Lights();
            flashes.Clear();
            rings.Clear();
            plume = new Plume(R, new PlumeOpts
            {
                x = 0, y = -34, rise = 118, tau = 1.25, drift = 4, tube = new double[] { 9, 21 }, ring = new double[] { 2, 19 }, grow = 1.0, n = 42, size = new double[] { 6, 11 }, swell = 0.9,
                spin = 2.6, spinTau = 1.7, heat = 1.2, cool = 0.42, under = 0.5, tilt = 0.22, squash = 0.72, fade = new double[] { 4.4, 6.4 }, spread = 22,
            });
            column = new Column(R, new ColumnOpts { w = 5, foot = 18, speed = 85, size = new double[] { 7, 11 }, n = 28, sway = 2.5 });
            RING = new[] { st.body, st.light, F[3], F[6] };
            t = 0;
            next = 0;
        }

        private double top()
        {
            var S = plume.shape();
            return S.y + S.tube * 0.45;
        }

        private void blast(Beat b)
        {
            double x = b.x, y = b.y, rad = b.rad, power = b.power;
            var main = b.main;
            // the later beats flash and ring in the air; the first is a dome on the floor (drawn from t)
            if (!main) flashes.Add(new Flash { x = x, y = y, r = rad * 1.05, life = 0.06, max = 0.06 });
            if (!main)
            {
                rings.Add(new Ring { x = x, y = y, r0 = rad * 0.45, r1 = rad * 2.7, life = 0.36, max = 0.36, thick = 3, c = F[5] });
                rings.Add(new Ring { x = x, y = y, r0 = rad * 0.3, r1 = rad * 1.6, life = 0.24, max = 0.24, thick = 1.8, c = F[3] });
            }
            // light: a big warm flare (raised for a ground blast, so it lights the air and the floor gets a pool)
            lights.add(x, main ? y - 24 : y, main ? 72 : rad * 3.4, WARM, 0.6 * power, 0.8);
            lights.add(x, main ? y - 12 : y, main ? 44 : rad * 1.6, WHITE, 0.6, 0.1);
            var down = main ? 0.25 : Math.PI; // a ground blast throws nothing into the floor
            for (var i = 0; i < 5; i++) ps.spawn(P.FIRE, x + R.range(-2.5, 2.5), y + R.range(-2.5, 2.5), R.range(-20, 20), R.range(-40, -10), R.range(0.18, 0.3), 0, R.range(rad * 0.4, rad * 0.55));
            for (var i = 0; i < round(26 * power); i++)
            {
                double a = main ? R.range(-Math.PI - down, down) : R.range(0, TAU), d = R.range(0, rad * 0.55), sp = R.range(40, 200) * power;
                ps.spawn(P.FIRE, x + cos(a) * d, y + sin(a) * d, cos(a) * sp, sin(a) * sp * 0.8 - 40, R.range(0.55, 1.15), 0, R.range(rad * 0.22, rad * 0.46), 0, R.chance(0.45) ? PF.SMOKES | PF.BIG : 0);
            }
            for (var i = 0; i < 5; i++)
            {
                double a = R.range(-Math.PI, 0), d = R.range(rad * 0.1, rad * 0.5);
                ps.spawn(P.SMOKE, x + cos(a) * d, y + sin(a) * d, cos(a) * 30, sin(a) * 20 - 30, R.range(0.9, 1.5), ASH, R.range(rad * 0.15, rad * 0.26), R.range(0.06, 0.2), PF.BIG);
            }
            for (var i = 0; i < round(8 * power); i++)
            {
                double a = R.range(-Math.PI, 0), d = R.range(0, rad * 0.7), sp = R.range(15, 90);
                ps.spawn(P.SMOKE, x + cos(a) * d, y + sin(a) * d, cos(a) * sp, sin(a) * sp * 0.6 - 35, R.range(1.8, 2.8), 0, R.range(rad * 0.26, rad * 0.4), R.range(0.12, 0.45), PF.BIG);
            }
            for (var i = 0; i < round(80 * power); i++)
            {
                double a = R.range(0, TAU), sp = R.range(170, main ? 470 : 380);
                ps.spawn(P.SPARK, x, y, cos(a) * sp, sin(a) * sp - 70, R.range(0.2, 0.65));
            }
            for (var i = 0; i < round(30 * power); i++)
            {
                double a = R.range(0, TAU), sp = R.range(30, 150);
                ps.spawn(P.EMBER, x + cos(a) * rad * 0.4, y + sin(a) * rad * 0.4, cos(a) * sp, sin(a) * sp - 75, R.range(1.4, 3), F[3]);
            }
            if (!main) return;
            // burning brands that land and keep the ground on fire
            for (var i = 0; i < 14; i++)
            {
                double a = -Math.PI / 2 + R.range(-1.3, 1.3), sp = R.range(160, 340);
                ps.spawn(P.BRAND, x, y, cos(a) * sp, sin(a) * sp, R.range(0.8, 1.5));
            }
            // the ground's part: dust rolling out along the floor, a dust column, grit and heavy rocks thrown up
            for (var i = 0; i < 18; i++)
            {
                var s = R.sign();
                ps.spawn(P.SMOKE, s * R.range(0, RAD * 0.6), -R.range(1, 6), s * R.range(3, 9) * RAD, -R.range(2, 15), R.range(1.3, 2.2), st.dust, R.range(8, 12), R.range(0, 0.06), PF.BIG);
            }
            for (var i = 0; i < round(EARTH * 12); i++)
                ps.spawn(P.SMOKE, R.range(-0.3, 0.3) * RAD, -R.range(2, RAD * 0.6), R.range(-15, 15), -R.range(60, 190) * EARTH * 0.6, R.range(1.6, 2.6), st.dust, R.range(8, 12), R.range(0, 0.15), PF.BIG);
            var grits = new[] { st.light, st.body, st.body, st.shade };
            for (var i = 0; i < round(EARTH * RAD * 4); i++)
            {
                var u = R.range(-1, 1);
                double a = -Math.PI / 2 + u * 0.55, sp = R.range(5, 15) * RAD * (1 - 0.45 * Math.Abs(u));
                ps.spawn(P.GRIT, u * 0.25 * RAD, -1, cos(a) * sp, sin(a) * sp, R.range(1.4, 2.4), R.pick(grits), R.chance(0.45) ? 2 : 1);
            }
            for (var i = 0; i < 26; i++)
            {
                var big = i < 10;
                var hot = R.chance(0.45);
                var sx = R.sign();
                rocks.add(new Bit { kind = B.CHUNK, x = R.range(-0.4, 0.4) * RAD, y = -4, vx = sx * R.range(30, big ? 120 : 150), vy = -R.range(big ? 280 : 320, big ? 480 : 560), g = 1, drag = 0.3, bounce = 0.3, life = R.range(3.6, 5), a = R.range(0, TAU), va = R.range(-14, 14), s = big ? R.range(2.6, 3.8) : R.range(1.2, 2.4), heat = hot ? R.range(0.6, 1) : 0 });
            }
        }

        public override void update(double dt, Opts o)
        {
            t += dt;
            while (next < BLASTS.Length && t >= BLASTS[next].t) blast(BLASTS[next++]);
            if (t > 0.08) plume.update(dt);
            var S = plume.shape();
            var k = 1 - smooth(2.2, 3.1, t);
            // the column: smoke and fire boil up off the floor into the fireball, dust is drawn in along the ground
            if (t > 0.2 && t < 3.1)
            {
                if (R.chance(8 * k * dt)) ps.spawn(P.SMOKE, R.range(-10, 10), -R.range(1, 6), R.range(-8, 8), -R.range(40, 80), R.range(1.5, 2.3), st.dust, R.range(5, 8), 0, PF.BIG);
                if (t < 1.5 && R.chance(16 * dt)) ps.spawn(P.FIRE, R.range(-6, 6), -R.range(4, 14), R.range(-10, 10), -R.range(90, 150), R.range(0.5, 0.8), 0, R.range(4, 7.5), 0, R.chance(0.5) ? PF.SMOKES | PF.BIG : 0);
                if (t > 0.45 && R.chance(12 * k * dt))
                {
                    var s = R.sign();
                    ps.spawn(P.SMOKE, s * R.range(40, 120), -R.range(1, 4), -s * R.range(10, 30), -R.range(0, 5), R.range(1.3, 1.9), st.dust, R.range(3.5, 5.5), 0, PF.BIG);
                }
            }
            // the fireball sheds embers, then ash drifts down out of the cloud
            if (t > 0.3 && t < 3 && R.chance(10 * plume.hot() * dt))
            {
                var a = R.range(0, TAU);
                ps.spawn(P.EMBER, S.x + cos(a) * (S.ring + S.tube), S.y + sin(a) * S.tube * 0.5, cos(a) * R.range(40, 90), -R.range(10, 60), R.range(1.2, 2.4), F[3]);
            }
            if (t > 1.4 && t < 4.6 && R.chance(7 * dt)) ps.spawn(P.FLAKE, S.x + R.range(-1, 1) * (S.ring + S.tube), S.y + S.tube * 0.6, R.range(-6, 6), R.range(0, 10), R.range(2, 3), R.pick(new[] { SM[1], SM[2], F[2] }), R.range(0.6, 1.2));
            column.update(dt, top(), t > 0.22 && t < 2.5 ? 1 : 0);
            draft(ps, dt, new DraftOpts { x = 0, top = S.y + S.tube * 0.4, w = 9 + 7 * Math.Min(1, t), up = 170, pull = 130, low = 12, reach = 130, k = 1 - smooth(2.5, 3.8, t) });
            for (var i = flashes.Count - 1; i >= 0; i--)
                if ((flashes[i].life -= dt) <= 0) flashes.RemoveAt(i);
            for (var i = rings.Count - 1; i >= 0; i--)
                if ((rings[i].life -= dt) <= 0) rings.RemoveAt(i);
            // rocks: molten ones cool and trail smoke and flame; every hard landing kicks up dust
            // aux: the vertical speed before this step (JS b.pvy); flag: it has kicked up its dust (b.dusted); data: its trail (b.pts)
            foreach (var b in rocks.list) b.aux = b.vy;
            rocks.update(dt);
            for (var i = rocks.list.Count - 1; i >= 0; i--)
            {
                var b = rocks.list[i];
                if (b.x < X0 + 4 || b.x > X1 - 4)
                {
                    rocks.list.RemoveAt(i);
                    continue;
                }
                if (b.heat > 0)
                {
                    b.heat = Math.Max(0, b.heat - dt * 0.3);
                    if (!b.rest && b.heat > 0.25)
                    {
                        var pts = b.data as List<TrailPt>;
                        if (pts == null) b.data = pts = new List<TrailPt>();
                        pts.Add(new TrailPt { x = b.x, y = b.y, t = t });
                        if (R.chance(14 * dt)) ps.spawn(P.FIRE, b.x, b.y, b.vx * 0.1, b.vy * 0.1 - 8, R.range(0.16, 0.3), 0, R.range(1.2, 2.2));
                    }
                    else if (b.rest && R.chance(3 * b.heat * dt)) ps.spawn(P.SMOKE, b.x, b.y - 1, R.range(-3, 3), -R.range(5, 12), R.range(0.8, 1.4), 0, R.range(1.6, 2.6));
                }
                var landed = (b.aux > 0 && b.vy <= 0) || (b.rest && !b.flag);
                if (landed && b.aux > 60)
                {
                    for (var j = 0; j < 2 + round(b.s); j++) ps.spawn(P.DUST, b.x + R.range(-1.5, 1.5), -0.5, R.sign() * R.range(10, 50), -R.range(2, 20), R.range(0.3, 0.7), st.dust, R.range(1.3, 1 + b.s));
                    if (b.heat > 0.5 && !b.flag) blazes.add(b.x, -0.25, R.range(1.2, 2.2), 0.45);
                }
                if (b.rest) b.flag = true;
                if (b.data is List<TrailPt> trailPts)
                    while (trailPts.Count > 0 && t - trailPts[0].t > 0.45) trailPts.RemoveAt(0);
            }
            blazes.update(dt);
            ps.update(dt);
            cull(ps, X0, Y0, X1, Y1);
            lights.update(dt);
        }

        public override void drawBack(Painter p, double tt, Opts o)
        {
            scorch(p, HR, t, 52, 3.4, 1 - smooth(META.duration - 1.6, META.duration - 0.3, t), 3);
            var k = t / 0.6;
            if (k < 1) band(p, 0, 0.5, 132 * ease.outCubic(k), 0.16, Math.Max(1, 6 * (1 - k)), 1.15 - k, RING, FarHalf);
            drawPs(p, ps, "back", FR);
            column.draw(p, top(), FR, SM, 1 - t / 1.4, plume.hot());
            plume.draw(p, FR, SM);
            blazes.drawBack(p);
        }

        public override void draw(Painter p, double tt, Opts o)
        {
            var k = t / 0.6;
            if (k < 1) band(p, 0, 0.5, 132 * ease.outCubic(k), 0.16, Math.Max(1, 6 * (1 - k)), 1.15 - k, RING, NearHalf);
            // the first beat: a white hero frame, a dome of white-hot air that cools into the fire, a flare, a shell of light
            if (t < 0.04)
            {
                dome(p, F, 0, 44, 1);
                p.glow(0, -30, 68, WHITE, 0.6);
            }
            else if (t < 0.11) dome(p, F, 0, 38 - (t - 0.04) * 120, 1 - (t - 0.04) / 0.07);
            foreach (var b in rocks.list)
            {
                if (b.data is List<TrailPt> pts) trail(p, pts, t, FR, SM, 0.45, 0.6 + b.s * 0.3, b.heat);
                rock(p, b, st, FR);
            }
            drawPs(p, ps, "front", FR);
            if (t < 0.24) flare(p, 0, -14, 70 * pow(1 - t / 0.24, 1.4), 1 - t / 0.24, F);
            if (t < 0.5)
            {
                double u = t / 0.5, r = 34 + 80 * ease.outCubic(u);
                p.ring(0, 0, r, Math.Max(1, 3 * (1 - u) + 0.5), u < 0.3 ? F[6] : u < 0.6 ? F[5] : F[3], alphaFn((v, a) => sin(a) > 0 ? 0 : Math.Min(1, (1 - u) * 1.6)));
                glowDome(p, 0, 0, r, 6, F[4], 0.35 * (1 - u));
            }
            foreach (var f in flashes)
            {
                double k2 = f.life / f.max, r = f.r * (0.8 + 0.2 * k2);
                p.circle(f.x, f.y, r + 1.2, F[2]);
                p.circle(f.x, f.y, r, k2 > 0.45 ? F[6] : F[5]);
                p.circle(f.x, f.y, r * 0.6, k2 > 0.45 ? WHITE : F[6]);
            }
            foreach (var rg in rings)
            {
                double k2 = rg.life / rg.max, e = 1 - pow(k2, 3);
                p.ring(rg.x, rg.y, rg.r0 + (rg.r1 - rg.r0) * e, Math.Max(1, rg.thick * k2 + 0.4), rg.c, Math.Min(1, k2 * 1.6));
            }
            // the fireball lights the floor under it while it burns
            double hot = plume.hot(), flash = Math.Max(0, 1 - t / 0.9);
            pool(p, 0, 1, 150, 22, F[3], 0.24 * hot + 0.5 * flash * flash);
            lights.draw(p);
        }
    }
}
