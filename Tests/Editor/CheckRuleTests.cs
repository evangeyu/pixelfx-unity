using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using NUnit.Framework;
using static PixelFx.Px;

namespace PixelFx.Tests
{
    /// <summary>
    /// The checker catches what check.mjs catches: each rule against a small effect that breaks it (and a clean one that
    /// passes everything), so the rules stay alive now that the JS checker is gone.
    /// </summary>
    public class CheckRuleTests
    {
        private static Meta meta(double duration = 0.5, bool loop = false, string desc = "a test effect that breaks one rule") =>
            new Meta { name = "test", desc = desc, tags = new[] { "test" }, size = new double[] { 32, 32 }, origin = new double[] { 16, 16 }, duration = duration, loop = loop, fps = 10 };

        /// <summary>A dot that shrinks away: breaks nothing.</summary>
        private sealed class Clean : Effect
        {
            public override Meta meta => CheckRuleTests.meta();
            public override void draw(Painter p, double t, Opts o)
            {
                if (t >= meta.duration) return;
                p.circle(0, 0, 6 * (1 - t / meta.duration), WHITE);
            }
        }

        private sealed class Spills : Effect
        {
            public override Meta meta => CheckRuleTests.meta();
            public override void draw(Painter p, double t, Opts o)
            {
                if (t < meta.duration) p.circle(0, 0, 22, WHITE);
            }
        }

        private sealed class NotEmptyAtEnd : Effect
        {
            public override Meta meta => CheckRuleTests.meta();
            public override void draw(Painter p, double t, Opts o) => p.circle(0, 0, 4, WHITE);
        }

        private sealed class Seam : Effect
        {
            public override Meta meta => CheckRuleTests.meta(2, true);
            public override void draw(Painter p, double t, Opts o) => p.rect(-14, -14, 1 + 26 * (t / meta.duration), 28, WHITE);
        }

        private sealed class Nothing : Effect
        {
            public override Meta meta => CheckRuleTests.meta();
            public override void draw(Painter p, double t, Opts o) { }
        }

        private sealed class Slow : Effect
        {
            public override Meta meta => CheckRuleTests.meta();
            public override void draw(Painter p, double t, Opts o)
            {
                var sw = Stopwatch.StartNew();
                while (sw.Elapsed.TotalMilliseconds < 5) { }
                if (t < meta.duration) p.circle(0, 0, 3, WHITE);
            }
        }

        private static int _calls;

        /// <summary>A simulation that draws from state outside its seed.</summary>
        private sealed class Drifts : Effect
        {
            private double _x;
            public override Meta meta => CheckRuleTests.meta();
            public override void create(Opts o) => _x = (_calls++ % 5) - 2;
            public override void draw(Painter p, double t, Opts o)
            {
                if (t < meta.duration) p.circle(_x, 0, 3, WHITE);
            }
        }

        /// <summary>No palette in its meta (so nothing resamples one it is given), and a fixed step of it.</summary>
        private sealed class ShortPalette : Effect
        {
            public override Meta meta => CheckRuleTests.meta();
            public override void draw(Painter p, double t, Opts o)
            {
                var R = o.colors("palette") ?? ramp(PAL.fire);
                if (t < meta.duration) p.circle(0, 0, 3, R[6]);
            }
        }

        private sealed class BadMeta : Effect
        {
            public override Meta meta
            {
                get
                {
                    var m = CheckRuleTests.meta(desc: "short");
                    m.options = new Opts { ["flip"] = true };
                    return m;
                }
            }

            public override void draw(Painter p, double t, Opts o)
            {
                if (t < meta.duration) p.circle(0, 0, 3, WHITE);
            }
        }

        private sealed class BadAct : Effect
        {
            private static readonly Act ACT = new Act
            {
                poses = new List<Key> { new Key(-0.2, Pose.of("crouch", 2)), new Key(0.3, Pose.of("elbow", 4)) },
                hits = new List<Hit> { new Hit { t = 2 } },
            };

            public override Meta meta => CheckRuleTests.meta();
            public override Act act => ACT;
            public override void draw(Painter p, double t, Opts o)
            {
                if (t < meta.duration) p.circle(0, 0, 3, WHITE);
            }
        }

        private static CheckReport run(Effect e, string source = null) => Check.run("test/" + e.GetType().Name, () => (Effect)System.Activator.CreateInstance(e.GetType(), true), source);

        private static void has(List<string> list, string part, CheckReport r) =>
            Assert.That(list.Any(s => s.Contains(part)), $"expected \"{part}\" in:\n{r}");

        [Test]
        public void CleanEffectPasses()
        {
            var r = run(new Clean());
            Assert.That(r.errors, Is.Empty, r.ToString());
            Assert.That(r.notes, Is.Empty, r.ToString());
        }

        [Test]
        public void DrawingPastTheCanvas()
        {
            var r = run(new Spills());
            has(r.notes, "drawn outside the 32x32 canvas", r);
        }

        [Test]
        public void OneShotThatDoesNotEndEmpty()
        {
            var r = run(new NotEmptyAtEnd());
            has(r.notes, "still drawn at t = duration", r);
        }

        [Test]
        public void LoopSeam()
        {
            var r = run(new Seam());
            has(r.notes, "loop seam", r);
        }

        [Test]
        public void UnseededRandomness()
        {
            foreach (var src in new[] { "var r = new System.Random(3);", "x = UnityEngine.Random.value;", "var s = DateTime.Now.Ticks;", "Random.Range(0, 1)" })
            {
                var r = run(new Clean(), src);
                has(r.errors, "unseeded randomness", r);
            }
            Assert.That(run(new Clean(), "var R = rng(o.num(\"seed\")); R.next();").errors, Is.Empty);
        }

        [Test]
        public void SlowFrames()
        {
            var r = run(new Slow());
            has(r.notes, "slow:", r);
        }

        [Test]
        public void DrawsNothing()
        {
            var r = run(new Nothing());
            has(r.errors, "draws nothing", r);
        }

        [Test]
        public void NotDeterministic()
        {
            var r = run(new Drifts());
            has(r.errors, "not deterministic", r);
        }

        [Test]
        public void IndexesPastAShortPalette()
        {
            var r = run(new ShortPalette());
            has(r.errors, "4-step palette", r);
        }

        [Test]
        public void BadMetaAndReservedOptions()
        {
            var r = run(new BadMeta());
            has(r.errors, "meta.desc", r);
            has(r.errors, "reserved", r);
        }

        [Test]
        public void ActErrors()
        {
            var r = run(new BadAct());
            has(r.errors, "unknown pose field \"elbow\"", r);
            has(r.errors, "act hit at 2 is outside the act", r);
        }
    }
}
