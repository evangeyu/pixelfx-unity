// port-of: src/fx/moves/rocket-launcher.js@2ac031c97efbfeb715d2b796911b3c0e86bcea23
using System.Collections.Generic;
using static PixelFx.Px;

namespace PixelFx.Effects
{
    public sealed class RocketLauncher : ChainEffect
    {
        public const string ID = "moves/rocket-launcher";

        private const double FIRE = 0.6, FLY = 0.56, HIT = FIRE + FLY, TX = 200, MY = -21, MX = 34;

        private static readonly Meta META = new Meta
        {
            name = "Rocket launcher",
            desc = "He drops to one knee, shoulders the tube and fires: the kick shoves him back along the floor, the rocket crawls out on its jet and the target goes up.",
            tags = new[] { "move", "gun", "rocket", "projectile", "explosion", "one-shot" },
            size = new double[] { 480, 244 },
            origin = new double[] { 178, 198 },
            duration = HIT + 5.4,
            loop = false,
            fps = 30,
            bg = "ground",
            actor = 2,
            options = new Opts { ["seed"] = 1.0 },
        };

        public override Meta meta => META;

        private static readonly Pose REST_ = READY.with(Pose.of("weapon", "launcher", "two", true, "sa", -1, "fx", 9, "fy", -19));
        private static readonly Pose KNEEL = READY.with(Pose.of("weapon", "launcher", "two", true, "sa", 0, "fx", 9, "fy", -17, "crouch", 6, "lean", 2, "ffx", 12, "fbx", -9));
        private static readonly Pose KICKED = KNEEL.with(Pose.of("x", -6, "sa", -0.12, "fx", 4, "fy", -19, "lean", -4, "crouch", 5));

        private static readonly Act ACT = new Act
        {
            target = new TargetSpec { x = TX },
            poses = new List<Key>
            {
                new Key(-0.52, REST_),
                new Key(-0.18, KNEEL),
                new Key(FIRE - 0.001, KNEEL.with(Pose.of("crouch", 7))),
                new Key(FIRE, KICKED, "snap"),
                new Key(FIRE + 0.36, KNEEL.with(Pose.of("x", -6))),
                new Key(HIT + 0.9, KNEEL.with(Pose.of("x", -6, "crouch", 5, "lean", 1))),
                new Key(HIT + 1.5, REST_.with(Pose.of("x", -3))),
                new Key(HIT + 2.2, REST_.with(Pose.of("x", 0))),
                new Key(HIT + 5.4, REST_),
            },
            hits = new List<Hit>
            {
                new Hit { t = FIRE, stop = 0.06, shake = 0.22, amp = 2, target = false },
                new Hit { t = HIT, stop = 0.2, shake = 0.45, amp = 4, push = 3.8, straw = 44, skin = "char" },
                new Hit { t = HIT + 4.8, push = 0, straw = 0, flash = 0, clearSkin = true },
            },
            dust = new List<Dust> { new Dust { t = FIRE, x = -16, n = 10, dir = -1 } },
        };

        public override Act act => ACT;

        private static readonly IReadOnlyList<Cue> CUES = new[]
        {
            new Cue { fx = () => new MuzzleShotgun(), t = FIRE, x = MX, opts = new Opts { ["height"] = -MY } },
            new Cue { fx = () => new Rocket(), t = FIRE, until = HIT, xAt = t => MX + 10 + pow(t - FIRE, 1.5) * ((TX - MX - 16) / pow(FLY, 1.5)), y = MY },
            new Cue { fx = () => new SmallExplosion(), t = HIT, x = TX },
        };

        protected override IReadOnlyList<Cue> cues => CUES;
    }
}
