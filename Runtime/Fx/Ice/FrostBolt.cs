// A frost bolt for hgame's Mage (Ice Bolt): a faceted ice crystal spinning on its flight axis, a twisting wake of frost
// frost, chips of ice glinting as they shed. Facing right, flying along +x; the origin is the crystal's heart.
// new in C#, not in pixelfx
using System;
using static PixelFx.Px;

namespace PixelFx.Effects
{
    public sealed class FrostBolt : Effect
    {
        public const string ID = "ice/frost-bolt";

        private static readonly Meta META = new Meta
        {
            name = "Frost bolt",
            desc = "A frost bolt flying right: a faceted ice crystal spinning on its axis around a cold white heart, two ribbons of frost twisted into its wake, ice chips glinting as they shed.",
            tags = new[] { "ice", "frost", "bolt", "projectile", "directional", "magic", "loop" },
            size = new double[] { 96, 40 },
            origin = new double[] { 74, 20 },
            duration = 0.6,
            loop = true,
            fps = 30,
            bg = "dark",
            options = new Opts
            {
                ["palette"] = new[] { "#0c1430", "#162c5c", "#1f4f94", "#2f7fcc", "#58b4ec", "#9bdcff", "#d8f4ff", "#ffffff" },
                ["length"] = 46.0,
                ["spin"] = 1.0,
                ["seed"] = 3.0,
            },
        };

        public override Meta meta => META;

        private static readonly double D = META.duration;
        private const double NOSE = 13, TAIL = -8, GIRTH = 6, SIDES = 6;
        // how fast the bolt outruns the air it twists (px/s): sets how tightly the wake coils
        private const double V = 60;

        public override void draw(Painter p, double t, Opts o)
        {
            var C = fit(o.colors("palette"), 8);
            double S = o.num("seed"), L = o.num("length"), spin = Math.Round(o.num("spin")), ph = t / D;
            var th = TAU * spin * ph;

            p.glowLine(-L * 0.5, 0, 2, 0, 4, C[4], 0.2);
            p.glow(1, 0, 10, C[5], 0.3 + 0.06 * sin(TAU * 2 * ph));

            wake(p, C, t, L, spin, false);
            crystal(p, C, th);
            wake(p, C, t, L, spin, true);
            chips(p, C, t, S, L);
        }

        // the wake: two ribbons of frost twisted into the air by the spinning crystal. The helix stays where it was laid
        // while the bolt outruns it, so a point s px behind the tail was laid s / V seconds ago at the angle the crystal
        // had then; the far halves first, the near halves over the crystal's tail
        private static void wake(Painter p, int[] C, double t, double L, double spin, bool near)
        {
            for (var k = 0; k < 2; k++)
            {
                double x0 = 0, y0 = 0;
                var was = false;
                for (double s = 0; s <= L; s++)
                {
                    var u = s / L;
                    var a = TAU * spin * (t - s / V) / D + k * Math.PI;
                    var R = 1.5 + 4.5 * Math.Sqrt(u);
                    double x = TAIL + 2 - s, y = R * cos(a);
                    var front = sin(a) > 0;
                    if (front == near && was)
                    {
                        var c = near ? at(C, 0.95 - 0.5 * u) : at(C, 0.5 - 0.2 * u);
                        p.line(x0, y0, x, y, c, pow(1 - u, 1.3) * (near ? 0.95 : 0.45));
                    }
                    x0 = x;
                    y0 = y;
                    was = true;
                }
            }
        }

        // chips of ice shed off the girdle: they fall behind, tumble and glint as they catch the light
        private static void chips(Painter p, int[] C, double t, double S, double L)
        {
            cycle(t, D, 6, S + 2, r => r.range(0.3, 0.5), (age, life, r, i) =>
            {
                var u = age / life;
                double vx = r.range(50, 95), vy = r.range(-14, 14);
                double x = TAIL + 1 - vx * age, y = r.range(-3, 3) + vy * age + 26 * age * age;
                if (x < -L - 4) return;
                var tw = sin(TAU * (age * r.range(5, 8) + r.next()));
                if (u < 0.4 && tw > 0.85) sparkle(p, x, y, 1, C[7], C[5], 0.3);
                else p.dot(x, y, tw > 0 ? C[7] : C[5], 1 - u * 0.6);
            });
        }

        // the crystal: a six-sided bipyramid round the flight axis (nose and tail points, a hexagonal girdle at x = 0),
        // turning by th. Only the faces turned to us are drawn, each split at the girdle into a nose and a tail facet and
        // lit from the upper left; a dark rim round the silhouette, lit upper edges, a white nose and a cold heart
        private static void crystal(Painter p, int[] C, double th)
        {
            var step = TAU / SIDES;
            double top = 0, bottom = 0;
            for (var k = 0; k < SIDES; k++)
            {
                var y = GIRTH * cos(th + k * step);
                top = Math.Min(top, y);
                bottom = Math.Max(bottom, y);
            }
            p.poly(new[] { new[] { NOSE + 1, 0.0 }, new[] { 0.0, top - 1 }, new[] { TAIL - 1, 0.0 }, new[] { 0.0, bottom + 1 } }, C[1]);
            double lx = -0.5, ly = -0.7, lz = 0.5;
            for (var k = 0; k < SIDES; k++)
            {
                double a0 = th + k * step, a1 = a0 + step, m = a0 + step / 2;
                double ny = cos(m), nz = sin(m);
                if (nz <= 0.02) continue;
                double y0 = GIRTH * cos(a0), y1 = GIRTH * cos(a1);
                foreach (var nose in new[] { true, false })
                {
                    var nx = nose ? 0.5 : -0.5;
                    var d = (nx * lx + ny * ly + nz * lz) / Math.Sqrt(nx * nx + 1);
                    var tone = (int)clamp(Math.Round(2.6 + d * 4), 1, 5);
                    p.tri(nose ? NOSE : TAIL, 0, 0, y0, 0, y1, C[tone]);
                }
            }
            // the edge turned straight at us: a ridge of light that rolls round as the crystal turns
            double best = -2, ridge = 0;
            for (var k = 0; k < SIDES; k++)
            {
                var z = sin(th + k * step);
                if (z > best)
                {
                    best = z;
                    ridge = GIRTH * cos(th + k * step);
                }
            }
            p.line(TAIL + 2, 0, 0, ridge, C[6], 0.85);
            p.line(0, ridge, NOSE - 2, 0, WHITE, 0.85);
            // the upper silhouette catches the light; the girdle glints where it crests
            p.line(TAIL, 0, 0, top, C[6]);
            p.line(0, top, NOSE, 0, C[7]);
            p.dot(0, top, WHITE);
            p.dot(NOSE, 0, WHITE);
            p.dot(NOSE + 1, 0, C[6], 0.7);
            p.disc(1, 0, 1.6, C[7], 0.55);
        }
    }
}
