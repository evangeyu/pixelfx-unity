// The fire puffs, sparks and embers are adapted from Sprite Fusion's open-source explosion
// (https://www.spritefusion.com/pixel-art-vfx/explosion), MIT License, Copyright (c) 2026 Hugo Duprez.
// port-of: src/fx/explosions/nuke.js@b06c5b836f1eab8d1a5c4cb7842223221ba1b0b8
using System;
using System.Collections.Generic;
using static PixelFx.Px;
using static PixelFx.Effects.ExplosionsLib;

namespace PixelFx.Effects
{
    public sealed class Nuke : Effect
    {
        public const string ID = "explosions/nuke";

        private static readonly Meta META = new Meta
        {
            name = "Nuke",
            desc = "A blinding white frame, then a fireball lifts on a thin stem into a wide rolling cap that glows from inside; a white skirt flashes and a dust surge sweeps the floor.",
            tags = new[] { "explosion", "nuke", "mushroom", "cloud", "big", "ground", "one-shot" },
            size = new double[] { 400, 320 },
            origin = new double[] { 200, 284 },
            duration = 9,
            loop = false,
            fps = 30,
            bg = "ground",
            options = new Opts { ["palette"] = new[] { "#4a1712", "#c9281f", "#f2561d", "#ff8a2a", "#ffc23d", "#ffe26b", "#fff3a6", "#ffffff" }, ["dust"] = "#8a7466", ["seed"] = 5.0 },
        };

        public override Meta meta => META;

        private const double FLASH = 0.05, LIFT = 0.07;
        private static readonly double[] SKIRT = { 0.55, 1.75 };
        // the cap's smoke: a lit crescent, two mid tones, a dark underside, the darkest hollow
        private static readonly int[] CAP = { hex("#a0918c"), hex("#7c6f6e"), hex("#5f5458"), hex("#40373f"), hex("#271f27") };
        private static readonly Func<double, bool> FarHalf = g => sin(g) < 0, NearHalf = g => sin(g) >= 0;

        private sealed class Veil
        {
            public double a, s, w, e, dx, dy;
        }

        private sealed class Skirt
        {
            public double ph, v, s, w, e, dx, dy;
        }

        private int[] F, FR, DUST, SHOCK;
        private Rng R;
        private int dust;
        private double W, H, OX, OY, X0, X1, Y0, Y1;
        private Particles ps;
        private Lights lights;
        private Plume plume;
        private Column column;
        private Veil[] veil;
        private Skirt[] skirt;
        private double t;
        private bool boomed;

        public override void create(Opts o)
        {
            F = fit(o.colors("palette"), 8);
            FR = fireRamp(F);
            R = new Rng(o.num("seed"));
            Func<double, double> floor = _ => 0;
            dust = o.color("dust");
            DUST = new[] { mix(dust, WHITE, 0.22), dust, mix(dust, hex("#3a3040"), 0.35), mix(dust, hex("#2a2330"), 0.6), mix(dust, hex("#1c1720"), 0.8) };
            W = META.size[0];
            H = META.size[1];
            OX = META.origin[0];
            OY = META.origin[1];
            X0 = -OX + 3;
            X1 = W - OX - 3;
            Y0 = -OY + 3;
            Y1 = H - OY - 3;
            ps = new Particles(new ParticlesOpts { rng = R, ground = floor, sparks = new[] { F[6], F[5], F[3], F[2] } });
            lights = new Lights();
            // a wide, flat cap rolling like a torus: lobes go up the middle, out over the top and curl under at the rim
            plume = new Plume(R, new PlumeOpts
            {
                x = 0, y = -26, rise = 152, tau = 1.7, drift = 3, tube = new double[] { 14, 26 }, ring = new double[] { 4, 46 }, grow = 1.6, n = 50, size = new double[] { 9.5, 14.5 }, swell = 0.45,
                spin = 2.4, spinTau = 2.4, heat = 1.25, cool = 0.42, under = 0.6, tilt = 0.16, squash = 0.48, fade = new double[] { 6.0, 8.3 }, spread = 26,
                style = 1, inner = true, hollow = true, fray = new double[] { 4, 1.6, 6.4 },
            });
            plume.onFray = (x, y, r, ux, uy) => ps.spawn(P.SMOKE, x, y, ux * R.range(10, 26), uy * R.range(4, 12) - R.range(2, 8), R.range(1, 1.7), CAP[R.Int(0, 1)], r * R.range(0.3, 0.45));
            // a thin stem that keeps feeding the cap, then breaks up from the bottom
            column = new Column(R, new ColumnOpts { w = 3.5, foot = 22, speed = 125, size = new double[] { 5.5, 7 }, n = 84, sway = 1.4, style = 1 });
            // the condensation skirt: a veil arching over the cap and a bell flaring round the stem
            veil = new Veil[72];
            for (var i = 0; i < 72; i++) veil[i] = new Veil { a = -Math.PI * ((i + R.range(0.2, 0.8)) / 72), s = R.range(6, 10), w = R.range(0.97, 1.06), e = R.range(0.6, 1.3), dx = R.range(-1, 1), dy = R.range(-1, 0.2) };
            skirt = new Skirt[110];
            for (var i = 0; i < 110; i++) skirt[i] = new Skirt { ph = R.range(0, TAU), v = R.range(0, 1), s = R.range(5, 9), w = R.range(0.9, 1.06), e = R.range(0.6, 1.3), dx = R.range(-1, 1), dy = R.range(-1, 0.4) };
            SHOCK = new[] { DUST[2], DUST[0], F[5], F[7] };
            t = 0;
            boomed = false;
        }

        private double top()
        {
            var S = plume.shape();
            return S.y + S.tube * 0.3;
        }

        private void boom()
        {
            lights.add(0, -60, 150, F[4], 0.7, 1.6);
            // the fireball's first fire, sparks and embers
            for (var i = 0; i < 26; i++)
            {
                double a = R.range(-Math.PI, 0), d = R.range(4, 22), sp = R.range(40, 160);
                ps.spawn(P.FIRE, cos(a) * d, -26 + sin(a) * d, cos(a) * sp, sin(a) * sp * 0.7 - 30, R.range(0.6, 1.1), 0, R.range(7, 12), 0, R.chance(0.5) ? PF.SMOKES | PF.BIG : 0);
            }
            for (var i = 0; i < 90; i++)
            {
                double a = R.range(-Math.PI - 0.3, 0.3), sp = R.range(200, 420);
                ps.spawn(P.SPARK, cos(a) * 18, -26 + sin(a) * 18, cos(a) * sp, sin(a) * sp - 60, R.range(0.3, 0.8));
            }
            for (var i = 0; i < 50; i++)
            {
                double a = R.range(-Math.PI, 0), sp = R.range(30, 140);
                ps.spawn(P.EMBER, cos(a) * 20, -26 + sin(a) * 20, cos(a) * sp, sin(a) * sp - 60, R.range(1.6, 3.4), F[3]);
            }
            // the base surge: dust thrown out along the floor in every direction, racing to the edges; a slower ring behind
            for (var i = 0; i < 120; i++)
            {
                var slow = i >= 92;
                var a = R.range(0, TAU);
                double c = cos(a), s = sin(a), sp = slow ? R.range(110, 200) : R.range(240, 440);
                ps.spawn(P.SMOKE, c * 14, s * 14 * 0.16 - R.range(1, 3), c * sp, s * sp * (s > 0 ? 0.06 : 0.14) - R.range(0, slow ? 6 : 3), R.range(1.8, 3), dust, slow ? R.range(8, 11) : R.range(5, 9), R.range(0.05, 0.2));
            }
            var grits = new[] { DUST[0], DUST[1], DUST[2] };
            for (var i = 0; i < 40; i++)
            {
                var u = R.range(-1, 1);
                double a = -Math.PI / 2 + u * 0.7, sp = R.range(150, 380) * (1 - 0.4 * Math.Abs(u));
                ps.spawn(P.GRIT, u * 12, -1, cos(a) * sp, sin(a) * sp, R.range(1.2, 2), R.pick(grits), R.chance(0.4) ? 2 : 1);
            }
        }

        public override void update(double dt, Opts o)
        {
            t += dt;
            if (!boomed && t >= LIFT)
            {
                boomed = true;
                boom();
            }
            if (t >= LIFT) plume.update(dt);
            var S = plume.shape();
            var hot = plume.hot();
            column.update(dt, top(), t > 0.35 && t < 4.9 ? 1 : 0);
            // afterwinds: dust drawn in along the floor and up the stem
            if (t > 0.9 && t < 4.6 && R.chance(9 * dt))
            {
                var s = R.sign();
                ps.spawn(P.VAPOUR, s * R.range(50, 160), -R.range(2, 6), -s * R.range(20, 45), -R.range(0, 6), R.range(1.2, 1.8), DUST[1], R.range(5, 8));
            }
            if (t > 0.3 && t < 3.4 && R.chance(14 * hot * dt))
            {
                var a = R.range(0, TAU);
                ps.spawn(P.EMBER, S.x + cos(a) * (S.ring + S.tube), S.y + sin(a) * S.tube * 0.5, cos(a) * R.range(30, 80), -R.range(10, 50), R.range(1.4, 2.6), F[3]);
            }
            draft(ps, dt, new DraftOpts { x = 0, top = S.y + S.tube * 0.3, w = 9, up = 160, pull = 120, low = 14, reach = 170, k = 1 - smooth(4.4, 5.4, t) });
            ps.update(dt);
            cull(ps, X0, Y0, X1, Y1);
            fadeEdges(ps, X0, X1, 34, Y1);
            lights.update(dt);
        }

        public override void drawBack(Painter p, double tt, Opts o)
        {
            if (t < FLASH) return;
            var S = plume.shape();
            // the ground shock: a ring racing out along the floor ahead of the dust (far half)
            var k = (t - LIFT) / 0.8;
            if (k > 0 && k < 1) band(p, 0, 0.5, 196 * ease.outCubic(k), 0.16, Math.Max(1, 5 * (1 - k)), 1.15 - k, SHOCK, FarHalf);
            drawPs(p, ps, "back", FR);
            skirtDraw(p, t, S, veil, skirt, true);
            plume.draw(p, FR, CAP);
            // the dark hollow under the cap where the stem goes in, its heart still warm while the inside glows
            double E = plume.ember(), gone = smooth(plume.o.fade[0], plume.o.fade[1] - 0.6, t - LIFT);
            if (gone < 1)
            {
                double hy = S.y + S.tube * 0.42, rx = S.ring * 0.7 + 5, ry = S.tube * 0.28 + 2;
                haze(p, 0, hy, rx, ry, colorFn(d => d < 0.55 * E ? mix(CAP[4], FR[d < 0.3 * E ? 5 : 6], 0.75 * E) : CAP[4]), alphaFn(d => (d < 0.6 ? 0.8 : d < 0.85 ? 0.5 : 0.22) * (1 - gone)));
            }
            column.draw(p, top(), FR, DUST, clamp(1 - t / 1.8), E * 0.8);
            skirtDraw(p, t, S, veil, skirt, false);
            pool(p, 0, 1, 140, 16, F[3], 0.3 * plume.hot());
        }

        public override void draw(Painter p, double tt, Opts o)
        {
            // the blinding frame: a white-hot core in a wash of white light that fades out before the canvas edges
            if (t < FLASH)
            {
                wash(p, OX, OY, W, H, 0, -40, WHITE, 1.6);
                p.circle(0, -40, 64, WHITE);
                return;
            }
            var k = (t - LIFT) / 0.8;
            if (k > 0 && k < 1) band(p, 0, 0.5, 196 * ease.outCubic(k), 0.16, Math.Max(1, 5 * (1 - k)), 1.15 - k, SHOCK, NearHalf);
            // out of the white: a crisp white-hot sphere, cooling into the fireball
            var f = (t - FLASH) / 0.13;
            if (f < 1)
            {
                var r = 22 + 8 * f;
                p.circle(0, -26, r + 1.5, F[2]);
                p.circle(0, -26, r, f < 0.5 ? F[6] : F[5]);
                p.circle(0, -26, r * 0.62, f < 0.5 ? WHITE : F[6]);
            }
            drawPs(p, ps, "front", FR);
            // the shock in the air: a thin bright shell racing out from the fireball, cut off by the floor and the canvas
            var u = (t - FLASH) / 0.7;
            if (u < 1)
            {
                double r = 30 + 250 * ease.outCubic(u), cy = -26;
                bool out_(double a) => cy + sin(a) * r > 0 || Math.Abs(cos(a) * r) > OX - 3 || cy + sin(a) * r < 3 - OY;
                p.ring(0, cy, r, Math.Max(1, 2.5 * (1 - u)), u < 0.3 ? WHITE : F[6], alphaFn((v, a) => out_(a) ? 0 : 1.1 - u));
                glowDome(p, 0, cy, r, 7, F[5], 0.3 * (1 - u), new[] { 3 - OX, 3 - OY, W - OX - 4, 0 });
            }
            // the light of it: everything washed white, falling away fast, then the fireball's own warm light
            var w = exp(-(t - FLASH) / 0.13);
            if (w > 0.02) wash(p, OX, OY, W, H, 0, -40, WHITE, 0.9 * w);
            lights.draw(p);
        }

        // light over most of the canvas, brightest near (cx, cy), falling to nothing just inside the canvas edges so it
        // never shows the canvas as a box
        private static void wash(Painter p, double OX, double OY, double W, double H, double cx, double cy, int c, double k)
        {
            double rx = Math.Min(OX + cx, W - OX - cx) - 4, up = OY + cy - 4, down = H - OY - cy - 4;
            p.shade(-OX, -OY, W - OX - 1, H - OY - 1, (x, y, out_) =>
            {
                var d = hypot((x - cx) / rx, (y - cy) / (y < cy ? up : down));
                out_.l = c;
                out_.k = k * (1 - smooth(0, 1, d));
                return 0;
            });
        }

        // the condensation skirt: a white veil that flashes over the cap and a bell that flares round the stem, edged with a
        // crisp white rim, then evaporates into wisps that drift apart and thin; far half behind the cloud, near in front
        private static void skirtDraw(Painter p, double t, (double x, double y, double tube, double ring, double g) S, Veil[] veil, Skirt[] skirt, bool back)
        {
            var u = (t - SKIRT[0]) / (SKIRT[1] - SKIRT[0]);
            if (u <= 0 || u >= 1) return;
            double a = Math.Min(1, u / 0.06) * pow(1 - u, 1.5) * 0.6, capR = (S.ring + S.tube) * 1.1, y0 = S.y + S.tube * 0.3, y1 = S.y * 0.55;
            if (!back)
            {
                foreach (var q in veil)
                {
                    double ev = u * u * q.e, R = capR * q.w * (1 + ev * 0.2);
                    p.disc(cos(q.a) * R + q.dx * ev * 10, S.y + sin(q.a) * (S.tube * 1.15 + 6) * q.w + q.dy * ev * 8, q.s * (1 - 0.5 * u), WHITE, a * 0.38);
                }
            }
            foreach (var q in skirt)
            {
                var z = sin(q.ph);
                if ((z < 0) != back) continue;
                double R = lerp(capR * 0.82, 13, pow(q.v, 0.6)) * q.w, ev = u * u * q.e;
                double x = cos(q.ph) * R * (1 + ev * 0.25) + q.dx * ev * 10, y = lerp(y0, y1, q.v) + z * R * 0.18 + q.dy * ev * 8;
                p.disc(x, y, q.s * (1 - 0.55 * u), WHITE, a * (back ? 0.3 : 0.55) * (1 - q.v * 0.3));
            }
            // the bell's crisp lower edge, dithering away as it evaporates
            if (u < 0.7)
            {
                double R = 13 * 1.25, k = 1 - u / 0.7;
                for (var i = 0; i < 64; i++)
                {
                    double g = (i / 64.0) * TAU, z = sin(g);
                    if ((z < 0) != back) continue;
                    p.dot(cos(g) * R * (1 + u * 0.6), y1 + 2 + z * R * 0.22, WHITE, k * (back ? 0.6 : 1));
                }
            }
        }
    }
}
