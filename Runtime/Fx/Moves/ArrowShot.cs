// port-of: src/fx/moves/arrow-shot.js@e1c4ae18c7e9234709f936ed31a8790c47f35100
using System.Collections.Generic;
using static PixelFx.Px;

namespace PixelFx.Effects
{
    public sealed class ArrowShot : ChainEffect
    {
        public const string ID = "moves/arrow-shot";

        private const double LOOSE = 0.56, FLY = 0.24, HIT = LOOSE + FLY, TX = 180, SPEED = (TX - 30) / FLY;

        private static readonly Meta META = new Meta
        {
            name = "Arrow shot",
            desc = "He raises the bow, draws to his cheek, holds his breath and looses: the string snaps forward, the arrow crosses the floor and thuds home.",
            tags = new[] { "move", "bow", "arrow", "projectile", "ranged", "one-shot" },
            size = new double[] { 300, 74 },
            origin = new double[] { 38, 66 },
            duration = 1.9,
            loop = false,
            fps = 30,
            bg = "ground",
            actor = 2,
            options = new Opts { ["seed"] = 1.0 },
        };

        public override Meta meta => META;

        private static readonly Pose REST_ = READY.with(Pose.of("weapon", "bow", "sa", -0.4, "fx", 12, "fy", -20, "bx", 6, "by", -17));
        private static readonly Pose AIM = REST_.with(Pose.of("crouch", 3, "lean", 1, "fx", 18, "fy", -28, "sa", 0, "bx", 10, "by", -27, "nocked", true, "ffx", 11, "fbx", -9));
        private static readonly Pose DRAWN = AIM.with(Pose.of("crouch", 4, "lean", -2, "fx", 18, "bx", -3, "by", -29, "pull", true));
        private static readonly Pose LOOSED = AIM.with(Pose.of("crouch", 3, "lean", 2, "fx", 19, "fy", -28, "bx", -9, "by", -32, "nocked", false, "pull", false));

        private static readonly Act ACT = new Act
        {
            target = new TargetSpec { x = TX },
            poses = new List<Key>
            {
                new Key(-0.44, REST_),
                new Key(-0.14, AIM),
                new Key(0.16, DRAWN),
                new Key(LOOSE, DRAWN.with(Pose.of("crouch", 4))),
                new Key(LOOSE + 0.002, LOOSED, "snap"),
                new Key(1.1, LOOSED.with(Pose.of("bx", -6, "by", -25))),
                new Key(1.6, REST_),
                new Key(1.9, REST_),
            },
            hits = new List<Hit> { new Hit { t = HIT, stop = 0.07, shake = 0.12, amp = 2, push = 2.2, straw = 14, y = -28 } },
        };

        public override Act act => ACT;

        private static readonly IReadOnlyList<Cue> CUES = new[]
        {
            new Cue { fx = () => new Arrow(), t = LOOSE, until = HIT, xAt = t => 30 + (t - LOOSE) * SPEED, y = -28 },
            new Cue { fx = () => new HitSpark(), t = HIT, x = TX - 10, opts = new Opts { ["height"] = 30.0 } },
        };

        protected override IReadOnlyList<Cue> cues => CUES;
    }
}
