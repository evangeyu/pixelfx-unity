// port-of: src/fx/moves/ground-pound.js@5b8414e5deea0c57deae3ac3ac5817f6b368371c
using System.Collections.Generic;
using static PixelFx.Px;

namespace PixelFx.Effects
{
    public sealed class GroundPound : ChainEffect
    {
        public const string ID = "moves/ground-pound";

        private const double LAND = 0.62, TX = 80;

        private static readonly Meta META = new Meta
        {
            name = "Ground pound",
            desc = "He coils, leaps out of frame height, hangs, and comes down like a rock: the floor cracks, shock waves race out and throw the target about as they pass.",
            tags = new[] { "move", "impact", "jump", "landing", "shockwave", "one-shot" },
            size = new double[] { 304, 204 },
            origin = new double[] { 152, 168 },
            duration = LAND + 3.2,
            loop = false,
            fps = 30,
            bg = "ground",
            actor = 2,
            options = new Opts { ["seed"] = 1.0 },
        };

        public override Meta meta => META;

        private static readonly Pose COIL = READY.with(Pose.of("crouch", 8, "lean", 4, "fx", -6, "fy", -14, "bx", 3, "by", -14, "ffx", 8, "fbx", -8));
        private static readonly Pose AIR = Pose.of("turn", 0.8, "crouch", -1, "fx", -9, "fy", -44, "bx", 10, "by", -44, "ffx", 6, "ffy", -8, "fbx", -3, "fby", -3, "toeB", true);
        private static readonly Pose TOP = AIR.with(Pose.of("y", -62, "fx", -10, "fy", -20, "bx", 11, "by", -20, "ffx", 7, "ffy", -10, "fbx", -4, "fby", -10));
        private static readonly Pose DOWN = Pose.of("turn", 0.8, "y", -8, "crouch", 0, "fx", -5, "fy", -40, "bx", 6, "by", -40, "ffx", 3, "ffy", -3, "fbx", -3, "fby", -3, "ghost", 1);
        private static readonly Pose HERO_ = Pose.of("y", 0, "crouch", 8, "lean", 5, "fx", 13, "fy", -8, "bx", -6, "by", -23, "ffx", 11, "fbx", -10);

        private static readonly Act ACT = new Act
        {
            target = new TargetSpec { x = TX },
            poses = new List<Key>
            {
                new Key(-0.5, READY),
                new Key(-0.16, COIL),
                new Key(0, COIL.with(Pose.of("crouch", 7))),
                new Key(0.03, AIR.with(Pose.of("y", -10, "ghost", 1)), "snap"),
                new Key(0.26, TOP.with(Pose.of("y", -60)), "out"),
                new Key(0.42, TOP),
                new Key(LAND - 0.005, DOWN.with(Pose.of("y", -4)), "in"),
                new Key(LAND, HERO_, "snap"),
                new Key(LAND + 0.8, HERO_.with(Pose.of("crouch", 6))),
                new Key(LAND + 1.3, HERO_.with(Pose.of("crouch", 5, "lean", 3, "fx", 13, "fy", -15, "bx", -5, "by", -20))),
                new Key(LAND + 1.8, READY),
                new Key(LAND + 3.2, READY),
            },
            hits = new List<Hit>
            {
                new Hit { t = LAND, stop = 0.2, shake = 0.5, amp = 4, target = false },
                new Hit { t = LAND + 0.14, stop = 0.04, push = 3, straw = 26, y = -8 },
                new Hit { t = LAND + 0.44, push = -1.6, straw = 8, y = -8, flash = 0 },
            },
            dust = new List<Dust> { new Dust { t = 0.03, x = 0, n = 8 } },
        };

        public override Act act => ACT;

        private static readonly IReadOnlyList<Cue> CUES = new[]
        {
            new Cue { fx = () => new GroundSlam(), t = LAND },
        };

        protected override IReadOnlyList<Cue> cues => CUES;
    }
}
