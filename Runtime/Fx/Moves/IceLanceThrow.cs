// port-of: src/fx/moves/ice-lance-throw.js@08361a8fd7dc4188445161a1cf07b32b01f85825
using System.Collections.Generic;
using static PixelFx.Px;

namespace PixelFx.Effects
{
    public sealed class IceLanceThrow : ChainEffect
    {
        public const string ID = "moves/ice-lance-throw";

        private const double THROW = 0.8, FLY = 0.34, HIT = THROW + FLY, TX = 170, SPEED = (TX - 34) / FLY;

        private static readonly Meta META = new Meta
        {
            name = "Ice lance throw",
            desc = "Frost gathers into a spear in his hand, he throws it like a javelin, and the target ices over in a burst of snowflakes and shivers.",
            tags = new[] { "move", "ice", "spell", "projectile", "one-shot" },
            size = new double[] { 310, 136 },
            origin = new double[] { 86, 134 },
            duration = HIT + 3.2,
            loop = false,
            fps = 30,
            bg = "ground",
            actor = 2,
            options = new Opts { ["seed"] = 1.0 },
        };

        public override Meta meta => META;

        private static readonly Pose HOLD = READY.with(Pose.of("x", -3, "crouch", 4, "lean", 2, "fx", 18, "fy", -22, "bx", 11, "by", -17, "ffx", 10, "fbx", -8));
        private static readonly Pose THROWN = READY.with(Pose.of("x", 9, "crouch", 4, "lean", 6, "fx", 19, "fy", -24, "bx", -6, "by", -24, "ffx", 13, "fbx", -10, "toeB", true));

        private static readonly Act ACT = new Act
        {
            target = new TargetSpec { x = TX },
            poses = new List<Key>
            {
                new Key(-0.4, READY.with(Pose.of("x", -3))),
                new Key(0.06, HOLD.copy()),
                new Key(THROW - 0.2, HOLD),
                new Key(THROW - 0.03, HOLD.with(Pose.of("crouch", 5, "lean", -2, "fx", 17, "bx", 5, "by", -20))),
                new Key(THROW, THROWN, "snap"),
                new Key(HIT + 0.3, THROWN.with(Pose.of("crouch", 3, "lean", 4))),
                new Key(HIT + 0.9, READY.with(Pose.of("x", -3))),
                new Key(HIT + 3.2, READY.with(Pose.of("x", -3))),
            },
            hits = new List<Hit>
            {
                new Hit { t = HIT, stop = 0.13, shake = 0.2, amp = 2, push = 2.4, straw = 12, skin = "ice", shiver = 1.4, y = -26 },
                new Hit { t = 2.75, push = 0.3, straw = 0, flash = 0, clearSkin = true },
            },
            dust = new List<Dust> { new Dust { t = THROW, x = 13, n = 6, dir = 1, c = "#d8f2ff" } },
        };

        public override Act act => ACT;

        private static readonly IReadOnlyList<Cue> CUES = new[]
        {
            new Cue { fx = () => new SpellCharge(), t = 0.06, until = THROW, opts = new Opts { ["palette"] = PAL.ice } },
            new Cue { fx = () => new IceLance(), t = THROW, until = HIT, xAt = t => 34 + (t - THROW) * SPEED, y = -24 },
            new Cue { fx = () => new SnowflakeBurst(), t = HIT, x = TX, y = -26 },
        };

        protected override IReadOnlyList<Cue> cues => CUES;
    }
}
