// port-of: src/fx/moves/pistol-shots.js@c735d9726d214b98a0e209652823d290d52c4f22
using System.Collections.Generic;
using static PixelFx.Px;

namespace PixelFx.Effects
{
    public sealed class PistolShots : ChainEffect
    {
        public const string ID = "moves/pistol-shots";

        private const double FLY = 0.12, TX = 180, BY = -32, MX = 28;
        private static readonly double[] SHOTS = { 0.14, 0.42, 0.7 };

        private static readonly Meta META = new Meta
        {
            name = "Pistol shots",
            desc = "Three aimed shots: the gun kicks up each time and settles, tracers cross the floor, and the target staggers under each hit.",
            tags = new[] { "move", "gun", "pistol", "projectile", "ranged", "one-shot" },
            size = new double[] { 378, 76 },
            origin = new double[] { 111, 72 },
            duration = 2.6,
            loop = false,
            fps = 30,
            bg = "ground",
            actor = 2,
            options = new Opts { ["seed"] = 1.0 },
        };

        public override Meta meta => META;

        private static readonly Pose REST_ = READY.with(Pose.of("weapon", "pistol", "sa", 0.9, "fx", 10, "fy", -17, "bx", 7, "by", -16));
        private static readonly Pose AIM = REST_.with(Pose.of("crouch", 3, "lean", 2, "fx", 18, "fy", -28, "sa", 0, "bx", 12, "by", -25, "ffx", 11, "fbx", -9));
        private static readonly Pose KICK = AIM.with(Pose.of("lean", 0, "fx", 16, "fy", -33, "sa", -0.45, "by", -28));

        private static readonly Act ACT = BuildAct();
        private static Act BuildAct()
        {
            var poses = new List<Key> { new Key(-0.36, REST_), new Key(-0.06, AIM) };
            foreach (var t in SHOTS)
            {
                poses.Add(new Key(t, AIM));
                poses.Add(new Key(t + 0.001, KICK, "snap"));
                poses.Add(new Key(t + 0.14, AIM));
            }
            poses.Add(new Key(1.2, AIM.with(Pose.of("crouch", 1))));
            poses.Add(new Key(1.7, REST_));
            poses.Add(new Key(2.6, REST_));

            var hits = new List<Hit>();
            for (var i = 0; i < SHOTS.Length; i++)
            {
                var t = SHOTS[i];
                hits.Add(new Hit { t = t + FLY, stop = i == 2 ? 0.08 : 0.04, shake = 0.1, amp = 1 + (i == 2 ? 1 : 0), push = i % 2 != 0 ? -1.8 : 2, straw = 10, y = -30 });
            }
            return new Act { target = new TargetSpec { x = TX }, poses = poses, hits = hits };
        }

        public override Act act => ACT;

        private static readonly IReadOnlyList<Cue> CUES = BuildCues();
        private static IReadOnlyList<Cue> BuildCues()
        {
            var list = new List<Cue>();
            foreach (var t in SHOTS)
            {
                var t0 = t;
                list.Add(new Cue { fx = () => new MuzzlePistol(), t = t0, x = MX, opts = new Opts { ["height"] = -BY } });
                list.Add(new Cue { fx = () => new BulletTracer(), t = t0, until = t0 + FLY, xAt = u => MX + 4 + (u - t0) * ((TX - MX - 14) / FLY), y = BY });
                list.Add(new Cue { fx = () => new HitSpark(), t = t0 + FLY, x = TX - 10, opts = new Opts { ["height"] = 28.0 } });
            }
            return list;
        }

        protected override IReadOnlyList<Cue> cues => CUES;
    }
}
