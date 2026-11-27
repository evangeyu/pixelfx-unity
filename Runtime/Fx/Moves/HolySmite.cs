// port-of: src/fx/moves/holy-smite.js@8afbf29ad647f73d7d5c16c59cf9d950c09390f7
using System.Collections.Generic;
using static PixelFx.Px;

namespace PixelFx.Effects
{
    public sealed class HolySmite : ChainEffect
    {
        public const string ID = "moves/holy-smite";

        private const double BOLT = 0.47, TX = 118;

        private static readonly Meta META = new Meta
        {
            name = "Holy smite",
            desc = "Both hands go up and a glint marks the target; he brings them down and a bolt of light drops like a hammer, leaving the target blanched.",
            tags = new[] { "move", "holy", "spell", "strike", "one-shot" },
            size = new double[] { 252, 182 },
            origin = new double[] { 42, 151 },
            duration = 2.8,
            loop = false,
            fps = 30,
            bg = "ground",
            actor = 2,
            options = new Opts { ["seed"] = 1.0 },
        };

        public override Meta meta => META;

        private static readonly Pose UP = Pose.of("turn", 1.15, "crouch", -1, "fx", -7, "fy", -44, "bx", 8, "by", -44, "ffx", -3, "fbx", 4);
        private static readonly Pose DOWN = READY.with(Pose.of("crouch", 5, "lean", 5, "fx", 17, "fy", -29, "bx", 13, "by", -25, "ffx", 12, "fbx", -10, "toeB", true));

        private static readonly Act ACT = new Act
        {
            target = new TargetSpec { x = TX },
            poses = new List<Key>
            {
                new Key(-0.42, READY),
                new Key(-0.04, UP),
                new Key(BOLT - 0.01, UP.with(Pose.of("y", -1))),
                new Key(BOLT, DOWN, "snap"),
                new Key(1.1, DOWN.with(Pose.of("crouch", 3, "lean", 3))),
                new Key(1.7, READY),
                new Key(2.8, READY),
            },
            hits = new List<Hit>
            {
                new Hit { t = BOLT, stop = 0.14, shake = 0.32, amp = 3, push = 2.8, straw = 24, skin = "holy", y = -30 },
                new Hit { t = 2.3, push = 0, straw = 0, flash = 0, clearSkin = true },
            },
            dust = new List<Dust> { new Dust { t = BOLT, x = 14, n = 6, dir = 1 } },
        };

        public override Act act => ACT;

        private static readonly IReadOnlyList<Cue> CUES = new[]
        {
            new Cue { fx = () => new Smite(), t = 0, x = TX },
        };

        protected override IReadOnlyList<Cue> cues => CUES;
    }
}
