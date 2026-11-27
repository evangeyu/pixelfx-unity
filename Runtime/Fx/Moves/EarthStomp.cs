// port-of: src/fx/moves/earth-stomp.js@a4353ca12e4f51b6c6f0cb1f1e5978cbe6c0c877
using System.Collections.Generic;
using static PixelFx.Px;

namespace PixelFx.Effects
{
    public sealed class EarthStomp : ChainEffect
    {
        public const string ID = "moves/earth-stomp";

        private const double STOMP = 0.06, RAM = STOMP + 0.43, TX = 112;

        private static readonly Meta META = new Meta
        {
            name = "Earth stomp",
            desc = "A knee comes up, the boot slams down, the floor heaves under the target and a stone spike rams up through it.",
            tags = new[] { "move", "earth", "spell", "stomp", "one-shot" },
            size = new double[] { 290, 142 },
            origin = new double[] { 50, 128 },
            duration = STOMP + 3.4,
            loop = false,
            fps = 30,
            bg = "ground",
            actor = 2,
            options = new Opts { ["seed"] = 1.0 },
        };

        public override Meta meta => META;

        private static readonly Pose KNEE = READY.with(Pose.of("crouch", 1, "lean", -3, "fx", 3, "fy", -34, "bx", 11, "by", -30, "ffx", 9, "ffy", -15, "fbx", -5));
        private static readonly Pose SLAM = READY.with(Pose.of("crouch", 7, "lean", 3, "fx", 14, "fy", -14, "bx", -5, "by", -18, "ffx", 11, "fbx", -9));

        private static readonly Act ACT = new Act
        {
            target = new TargetSpec { x = TX },
            poses = new List<Key>
            {
                new Key(-0.5, READY),
                new Key(-0.14, KNEE),
                new Key(STOMP - 0.005, KNEE.with(Pose.of("ffy", -17))),
                new Key(STOMP, SLAM, "snap"),
                new Key(RAM + 0.5, SLAM.with(Pose.of("crouch", 5))),
                new Key(RAM + 1.1, READY),
                new Key(STOMP + 3.4, READY),
            },
            hits = new List<Hit>
            {
                new Hit { t = STOMP, stop = 0.1, shake = 0.2, amp = 3, target = false },
                new Hit { t = RAM, stop = 0.14, shake = 0.28, amp = 3, push = -3.2, straw = 30, y = -10 },
            },
            dust = new List<Dust> { new Dust { t = STOMP, x = 11, n = 9 } },
        };

        public override Act act => ACT;

        private static readonly IReadOnlyList<Cue> CUES = new[]
        {
            new Cue { fx = () => new EarthSpike(), t = STOMP, x = TX },
        };

        protected override IReadOnlyList<Cue> cues => CUES;
    }
}
