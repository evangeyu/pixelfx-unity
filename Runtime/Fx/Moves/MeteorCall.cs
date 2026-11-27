// port-of: src/fx/moves/meteor-call.js@434a9b5e14c9de8ed7ffa8e7f2b7fa7a35c6d7fe
using System.Collections.Generic;
using static PixelFx.Px;

namespace PixelFx.Effects
{
    public sealed class MeteorCall : ChainEffect
    {
        public const string ID = "moves/meteor-call";

        private const double BOLT = 1.52, HIT = 2.05, TX = 170;

        private static readonly Meta META = new Meta
        {
            name = "Meteor call",
            desc = "A long chant: a circle draws itself round him, it flares, he points, and a burning rock comes down on the target and flattens the scene.",
            tags = new[] { "move", "fire", "spell", "meteor", "ultimate", "one-shot" },
            size = new double[] { 380, 240 },
            origin = new double[] { 92, 212 },
            duration = HIT - 0.62 + 5,
            loop = false,
            fps = 30,
            bg = "ground",
            actor = 2,
            options = new Opts { ["seed"] = 1.0 },
        };

        public override Meta meta => META;

        private static readonly Pose CHANT = Pose.of("turn", 1.1, "crouch", 1, "fx", -1, "fy", -26, "bx", 2, "by", -26, "armsFront", true, "hy", 1, "ffx", -3, "fbx", 4);
        private static readonly Pose UP = Pose.of("turn", 1.15, "crouch", -1, "fx", -7, "fy", -44, "bx", 8, "by", -44, "ffx", -3, "fbx", 4);
        private static readonly Pose POINT = READY.with(Pose.of("crouch", 3, "lean", 5, "fx", 17, "fy", -37, "bx", -6, "by", -24, "ffx", 12, "fbx", -9, "toeB", true));
        private static readonly Pose FLINCH = Pose.of("turn", 0.9, "x", -3, "crouch", 6, "lean", -4, "fx", -4, "fy", -36, "bx", 5, "by", -33, "ffx", 4, "fbx", -4);

        private static readonly Act ACT = new Act
        {
            target = new TargetSpec { x = TX },
            poses = new List<Key>
            {
                new Key(-0.34, READY),
                new Key(0, CHANT),
                new Key(0.75, CHANT.with(Pose.of("crouch", 2))),
                new Key(1.4, UP),
                new Key(BOLT - 0.02, UP.with(Pose.of("y", -1))),
                new Key(BOLT, POINT, "snap"),
                new Key(HIT - 0.02, POINT.with(Pose.of("crouch", 3))),
                new Key(HIT, FLINCH, "snap"),
                new Key(HIT + 0.9, FLINCH.with(Pose.of("crouch", 3, "lean", -2))),
                new Key(HIT + 1.7, READY.with(Pose.of("x", 0))),
                new Key(HIT + 4.3, READY),
            },
            hits = new List<Hit>
            {
                new Hit { t = BOLT, stop = 0.06, shake = 0.16, amp = 2, target = false },
                new Hit { t = HIT, stop = 0.22, shake = 0.55, amp = 4, push = 3.8, straw = 44, skin = "char" },
                new Hit { t = HIT + 3.9, push = 0, straw = 0, flash = 0, clearSkin = true },
            },
        };

        public override Act act => ACT;

        private static readonly IReadOnlyList<Cue> CUES = new[]
        {
            new Cue { fx = () => new MagicCircleCast(), t = 0 },
            new Cue { fx = () => new Meteor(), t = HIT - 0.62, x = TX },
        };

        protected override IReadOnlyList<Cue> cues => CUES;
    }
}
