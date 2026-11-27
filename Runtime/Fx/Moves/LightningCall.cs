// port-of: src/fx/moves/lightning-call.js@c931c21461aa00a1a0f56ddef5edcd47d819ab55
using System.Collections.Generic;
using static PixelFx.Px;

namespace PixelFx.Effects
{
    public sealed class LightningCall : ChainEffect
    {
        public const string ID = "moves/lightning-call";

        private const double BOLT = 0.76, TX = 130;

        private static readonly Meta META = new Meta
        {
            name = "Lightning call",
            desc = "An arm goes up, a sigil lights under the target, and on the downswing a thick bolt comes down on it; the target jolts through the aftershocks.",
            tags = new[] { "move", "lightning", "spell", "strike", "one-shot" },
            size = new double[] { 290, 266 },
            origin = new double[] { 42, 231 },
            duration = 3,
            loop = false,
            fps = 30,
            bg = "ground",
            actor = 2,
            options = new Opts { ["seed"] = 1.0 },
        };

        public override Meta meta => META;

        private static readonly Pose UP = READY.with(Pose.of("crouch", 1, "lean", -2, "fx", 2, "fy", -44, "bx", 8, "by", -19, "ffx", 7, "fbx", -5));
        private static readonly Pose DOWN = READY.with(Pose.of("crouch", 5, "lean", 5, "fx", 18, "fy", -27, "bx", -7, "by", -24, "ffx", 12, "fbx", -10, "toeB", true));

        private static readonly Act ACT = new Act
        {
            target = new TargetSpec { x = TX },
            poses = new List<Key>
            {
                new Key(0, READY),
                new Key(0.26, UP),
                new Key(BOLT - 0.04, UP.with(Pose.of("y", -1, "crouch", -1))),
                new Key(BOLT, DOWN, "snap"),
                new Key(1.4, DOWN.with(Pose.of("crouch", 3, "lean", 4))),
                new Key(2, READY),
                new Key(3, READY),
            },
            hits = new List<Hit>
            {
                new Hit { t = BOLT, stop = 0.14, shake = 0.32, amp = 3, push = 2.8, straw = 24, skin = "shock", shiver = 1.2 },
                new Hit { t = 1.04, stop = 0.03, push = 1.2, straw = 8 },
                new Hit { t = 1.26, stop = 0.03, push = -1, straw = 6 },
                new Hit { t = 2.5, push = 0, straw = 0, flash = 0, clearSkin = true },
            },
            dust = new List<Dust> { new Dust { t = BOLT, x = 14, n = 6, dir = 1 } },
        };

        public override Act act => ACT;

        private static readonly IReadOnlyList<Cue> CUES = new[]
        {
            new Cue { fx = () => new LightningStrike(), t = 0, x = TX },
        };

        protected override IReadOnlyList<Cue> cues => CUES;
    }
}
