// port-of: src/fx/moves/fireball-throw.js@d65a6201b1e6ca516865e3cbe47ccfc6e7e9d8e5
using System.Collections.Generic;
using static PixelFx.Px;

namespace PixelFx.Effects
{
    public sealed class FireballThrow : ChainEffect
    {
        public const string ID = "moves/fireball-throw";

        private const double THROW = 0.95, FLY = 0.46, HIT = THROW + FLY, SPEED = 340, TX = 190;

        private static readonly Meta META = new Meta
        {
            name = "Fireball throw",
            desc = "He gathers fire in his hand, leans back and hurls it: the ball flies, the target takes it in a blast and comes out charred.",
            tags = new[] { "move", "fire", "spell", "projectile", "explosion", "one-shot" },
            size = new double[] { 356, 244 },
            origin = new double[] { 64, 198 },
            duration = HIT + 5.4,
            loop = false,
            fps = 30,
            bg = "ground",
            actor = 2,
            options = new Opts { ["seed"] = 1.0 },
        };

        public override Meta meta => META;

        private static readonly Pose HOLD = READY.with(Pose.of("x", -3, "crouch", 4, "lean", 2, "fx", 18, "fy", -22, "bx", 11, "by", -17, "ffx", 10, "fbx", -8));
        private static readonly Pose THROWN = READY.with(Pose.of("x", 9, "crouch", 4, "lean", 6, "fx", 19, "fy", -22, "bx", -6, "by", -24, "ffx", 13, "fbx", -10, "toeB", true));
        private static readonly Pose FLINCH = Pose.of("turn", 0.9, "x", 7, "crouch", 5, "lean", -3, "fx", -4, "fy", -36, "bx", 5, "by", -33, "ffx", 4, "fbx", -4);

        private static readonly Act ACT = new Act
        {
            target = new TargetSpec { x = TX },
            poses = new List<Key>
            {
                new Key(-0.42, READY.with(Pose.of("x", -3))),
                new Key(0.08, HOLD.copy()),
                new Key(0.5, HOLD),
                new Key(THROW - 0.03, HOLD.with(Pose.of("crouch", 5, "lean", -2, "fx", 17, "bx", 5, "by", -20))),
                new Key(THROW, THROWN, "snap"),
                new Key(HIT - 0.02, THROWN.with(Pose.of("crouch", 3, "lean", 4))),
                new Key(HIT, FLINCH, "snap"),
                new Key(HIT + 0.7, FLINCH.with(Pose.of("crouch", 3, "lean", -2))),
                new Key(HIT + 1.4, READY.with(Pose.of("x", 4))),
                new Key(HIT + 2.1, READY.with(Pose.of("x", -3))),
                new Key(HIT + 5.4, READY.with(Pose.of("x", -3))),
            },
            hits = new List<Hit>
            {
                new Hit { t = HIT, stop = 0.18, shake = 0.38, amp = 3, push = 3.4, straw = 34, skin = "char" },
                new Hit { t = HIT + 4.8, push = 0, straw = 0, flash = 0, clearSkin = true },
            },
            dust = new List<Dust> { new Dust { t = THROW, x = 13, n = 7, dir = 1 } },
        };

        public override Act act => ACT;

        private static readonly IReadOnlyList<Cue> CUES = new[]
        {
            new Cue { fx = () => new SpellCharge(), t = 0.08, until = THROW, opts = new Opts { ["palette"] = PAL.fire } },
            new Cue { fx = () => new Fireball(), t = THROW, until = HIT, xAt = t => 28 + (t - THROW) * SPEED, y = -22 },
            new Cue { fx = () => new SmallExplosion(), t = HIT, x = TX },
        };

        protected override IReadOnlyList<Cue> cues => CUES;
    }
}
