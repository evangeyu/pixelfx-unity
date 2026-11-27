using System;
using System.Collections.Generic;
using Newtonsoft.Json.Linq;
using NUnit.Framework;
using static PixelFx.Px;
using static PixelFx.Tests.Fixture;

namespace PixelFx.Tests
{
    /// <summary>
    /// The rig against its reference renders (core.json's rig cases): each pose, rendered by posed() in the same order in a
    /// fresh cache, must give the same pixel list: about the same count (1%) and box (1 px), and with PFX_GOLDEN_STRICT=1 the
    /// same SHA-1 of every column (exact on the platform the data was frozen on).
    /// </summary>
    public class RigTests
    {
        internal static Pose PoseOf(JObject q)
        {
            var p = new Pose();
            foreach (var kv in q)
            {
                var v = kv.Value;
                p[kv.Key] = v.Type switch
                {
                    JTokenType.Boolean => (object)(bool)v,
                    JTokenType.String => (string)v,
                    _ => D(v),
                };
            }
            return p;
        }

        private static string Sha1Of<T>(T[] a, Func<T, int> f)
        {
            var b = new int[a.Length];
            for (var i = 0; i < a.Length; i++) b[i] = f(a[i]);
            return PainterTests.Sha1(b);
        }

        [Test]
        public void PosesMatchJs()
        {
            var ck = new Checks();
            Rig.clearCache();
            var cases = (JArray)Core["rig"];
            Assert.That(cases.Count, Is.GreaterThan(0), "rig cases in core.json");
            var n = 0;
            foreach (var c in cases)
            {
                var q = PoseOf((JObject)c["q"]);
                var name = $"#{n++} {c["q"].ToString(Newtonsoft.Json.Formatting.None)}";
                var r = posed(q);
                var box = Ints(c["box"]);
                ck.That(Math.Abs(r.n - I(c["n"])) <= Math.Max(2, I(c["n"]) / 100), $"{name}: n {r.n}, want {I(c["n"])}");
                ck.That(Math.Abs(r.x0 - box[0]) <= 1 && Math.Abs(r.y0 - box[1]) <= 1 && Math.Abs(r.x1 - box[2]) <= 1 && Math.Abs(r.y1 - box[3]) <= 1, $"{name}: box [{r.x0}, {r.y0}, {r.x1}, {r.y1}], want [{string.Join(", ", box)}]");
                if (!GoldenTests.Strict) continue;
                ck.That(Sha1Of(r.xs, v => v) == (string)c["xs"], $"{name}: xs");
                ck.That(Sha1Of(r.ys, v => v) == (string)c["ys"], $"{name}: ys");
                ck.That(PainterTests.Sha1(r.color) == (string)c["color"], $"{name}: color");
                ck.That(Sha1Of(r.src, v => v) == (string)c["src"], $"{name}: src");
                ck.That(Sha1Of(r.ink, v => v) == (string)c["ink"], $"{name}: ink");
            }
            ck.Done();
        }

        [Test]
        public void LerpPoseKeepsJsValueKinds()
        {
            var a = Pose.of("fx", 0, "ghost", 1, "weapon", "sword");
            var b = Pose.of("fx", 10, "two", true, "weapon", "spear", "pull", 1);
            var m = lerpPose(a, b, 0.5);
            Assert.That(m["fx"], Is.EqualTo(5.0));
            Assert.That(m["ghost"], Is.EqualTo(1.0), "a number carries over");
            Assert.That(m["two"], Is.Null, "a flag changes at the later key");
            Assert.That(m["weapon"], Is.EqualTo("sword"), "a name changes at the later key");
            Assert.That(m["pull"], Is.EqualTo(1.0), "a number the earlier pose lacks is taken");
            Assert.That(m["crouch"], Is.EqualTo(0.0));
        }

        private sealed class Swing : Effect
        {
            private static readonly Meta META = new Meta
            {
                name = "Test swing", duration = 0.6, size = new double[] { 96, 64 }, origin = new double[] { 32, 56 }, actor = 2,
                options = new Opts { ["palette"] = new[] { "#203060", "#4070c0", "#80b0ff", "#e0f0ff" }, ["seed"] = 3.0 },
            };

            private static readonly Act ACT = new Act
            {
                poses = new List<Key>
                {
                    new Key(-0.3, READY),
                    new Key(-0.1, Pose.of("crouch", 4, "fx", -6, "fy", -34, "bx", 9, "by", -25, "weapon", "sword", "sa", -2.4, "ghost", 1), "out"),
                    new Key(0.1, Pose.of("crouch", 5, "lean", 5, "fx", 18, "fy", -20, "bx", -8, "by", -24, "weapon", "sword", "sa", 0.4, "toeB", true), "out"),
                    new Key(0.6, READY),
                },
                hits = new List<Hit> { new Hit { t = 0.1, stop = 0.05, shake = 0.15, skin = "ice" } },
                dust = new List<Dust> { new Dust { t = 0.1, x = 10 } },
                target = new TargetSpec { x = 40 },
            };

            private readonly bool _onBody;

            public Swing(bool onBody) => _onBody = onBody;

            public override Meta meta => META;
            public override Act act => _onBody ? new Act { poses = ACT.poses, hits = ACT.hits, dust = ACT.dust, target = ACT.target, onBody = true } : ACT;

            public override void draw(Painter p, double t, Opts o)
            {
                var R = o.colors("palette");
                p.arc(0, -16, 22, 4, -1.2, -1.2 + t * 6, colorFn((u, v) => at(R, v)));
                p.glow(0, -16, 10, R[2], 0.4);
            }
        }

        [Test]
        public void ActsPlayAndDraw([Values(false, true)] bool onBody)
        {
            var a = createAct(new Swing(onBody), new Opts { ["x"] = 32.0, ["y"] = 56.0 });
            var hits = 0;
            a.onHit = _ => hits++;
            var f = createFrame(96, 64);
            var drawn = 0;
            for (var i = 0; i < 40 && !a.done(); i++)
            {
                a.update(1.0 / 30);
                clearFrame(f);
                a.draw(f);
                foreach (var c in f.color)
                    if (c != 0) drawn++;
            }
            Assert.That(hits, Is.EqualTo(1));
            Assert.That(a.done(), Is.True);
            Assert.That(drawn, Is.GreaterThan(0));
            var timing = actTiming(new Swing(onBody));
            Assert.That(timing.windup, Is.EqualTo(0.3).Within(1e-12));
            var box = actBounds(new Swing(onBody));
            Assert.That(box.x1, Is.GreaterThanOrEqualTo(40 + 36), "the target fits");
        }
    }
}
