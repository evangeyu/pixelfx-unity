// port-of: src/fx/moves/dash-strike.js@9d2c7d8aeb053fd4afc94a78bae03725912b3580
using System.Collections.Generic;
using static PixelFx.Px;

namespace PixelFx.Effects
{
    public sealed class DashStrike : ChainEffect
    {
        public const string ID = "moves/dash-strike";

        private const double CUT = 0.16, HIT = CUT + 0.06, AT = 116, TX = 176;

        private static readonly Meta META = new Meta
        {
            name = "Dash strike",
            desc = "A crouch, then he's across the floor in a blur of after-images and already cutting: a critical hit, a beat, and he hops back to where he started.",
            tags = new[] { "move", "melee", "sword", "dash", "crit", "one-shot" },
            size = new double[] { 372, 156 },
            origin = new double[] { 66, 136 },
            duration = 2.3,
            loop = false,
            fps = 30,
            bg = "ground",
            actor = 2,
            options = new Opts { ["seed"] = 1.0 },
        };

        public override Meta meta => META;

        private static readonly Pose GUARD = READY.with(Pose.of("weapon", "sword", "fx", 12, "fy", -21, "sa", -0.85));
        private static readonly Pose LOW = GUARD.with(Pose.of("crouch", 6, "lean", 6, "fx", -3, "fy", -17, "sa", 3.05, "bx", 9, "by", -23, "ffx", 11, "fbx", -10));
        private static readonly Pose COCK = GUARD.with(Pose.of("x", AT - 4, "crouch", 3, "lean", -2, "fx", -7, "fy", -35, "sa", -2.65, "bx", 9, "by", -25, "armsFront", true, "ffx", 9, "fbx", -7));
        private static readonly Pose CUT_ = GUARD.with(Pose.of("x", AT, "crouch", 2, "lean", 3, "fx", 16, "fy", -37, "sa", -1.45, "bx", -7, "by", -24, "ffx", 11, "fbx", -10));
        private static readonly Pose DOWN = GUARD.with(Pose.of("x", AT + 2, "crouch", 5, "lean", 5, "fx", 20, "fy", -21, "sa", 0.62, "bx", -9, "by", -24, "ffx", 13, "fbx", -10, "toeB", true));
        private static readonly Pose HOP = GUARD.with(Pose.of("y", -14, "crouch", 0, "lean", -3, "fx", 13, "fy", -31, "sa", -0.9, "bx", -8, "by", -28, "ffx", 6, "ffy", -8, "fbx", -6, "fby", -6, "ghost", 1));

        private static readonly Act ACT = new Act
        {
            target = new TargetSpec { x = TX },
            poses = new List<Key>
            {
                new Key(-0.5, GUARD.with(Pose.of("x", 0))),
                new Key(-0.16, LOW.with(Pose.of("x", -2))),
                new Key(-0.01, LOW.with(Pose.of("x", -3, "crouch", 6))),
                new Key(0, LOW.with(Pose.of("x", 8, "ghost", 1)), "snap"),
                new Key(0.14, LOW.with(Pose.of("x", AT - 6, "ghost", 1)), "line"),
                new Key(0.145, COCK, "snap"),
                new Key(CUT, CUT_, "snap"),
                new Key(HIT, DOWN, "snap"),
                new Key(0.75, DOWN.with(Pose.of("crouch", 4, "lean", 4))),
                new Key(1.25, GUARD.with(Pose.of("x", AT + 2))),
                new Key(1.32, GUARD.with(Pose.of("x", AT + 2, "crouch", 5, "lean", -2)), "snap"),
                new Key(1.4, HOP.with(Pose.of("x", AT - 28)), "snap"),
                new Key(1.6, HOP.with(Pose.of("x", 22, "y", -18)), "line"),
                new Key(1.74, GUARD.with(Pose.of("x", 0, "y", 0, "crouch", 5)), "line"),
                new Key(2.2, GUARD.with(Pose.of("x", 0))),
            },
            hits = new List<Hit> { new Hit { t = HIT, stop = 0.17, shake = 0.26, amp = 3, push = 3.4, straw = 32 } },
            dust = new List<Dust>
            {
                new Dust { t = 0, x = 0, n = 8, dir = -1 },
                new Dust { t = 0.14, x = AT - 6, n = 7 },
                new Dust { t = 1.74, x = 0, n = 6 },
            },
        };

        public override Act act => ACT;

        private static readonly IReadOnlyList<Cue> CUES = new[]
        {
            new Cue { fx = () => new SwordSlash(), t = CUT, x = AT },
            new Cue { fx = () => new CritHit(), t = HIT, x = TX - 10, opts = new Opts { ["height"] = 28.0 } },
        };

        protected override IReadOnlyList<Cue> cues => CUES;
    }
}
