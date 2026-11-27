// port-of: src/fx/moves/sword-combo.js@4a0fbb1dad7d3c3fd063370c8cbcc01b84f981a7
using System.Collections.Generic;
using static PixelFx.Px;

namespace PixelFx.Effects
{
    public sealed class SwordCombo : ChainEffect
    {
        public const string ID = "moves/sword-combo";

        private const double A = 0, B = 0.5, C = 1.04, STEP = 10, FINISH = C + 0.335;

        private static readonly Meta META = new Meta
        {
            name = "Sword combo",
            desc = "Three strokes walking forward: a slash, a crossing double cut, and a two-handed cleave into the floor that throws the target about.",
            tags = new[] { "move", "melee", "sword", "combo", "one-shot" },
            size = new double[] { 264, 150 },
            origin = new double[] { 72, 130 },
            duration = FINISH + 1.6,
            loop = false,
            fps = 30,
            bg = "ground",
            actor = 2,
            options = new Opts { ["seed"] = 1.0 },
        };

        public override Meta meta => META;

        private static readonly Pose STAND_ = READY.with(Pose.of("weapon", "sword", "fx", 11, "fy", -15, "sa", 0.38));

        private static readonly Act ACT = BuildAct();
        private static Act BuildAct()
        {
            var slashAct = new SwordSlash().act;
            var doubleAct = new DoubleSlash().act;
            var cleaveAct = new HeavyCleave().act;

            var poses = new List<Key>();
            poses.AddRange(shiftKeys(slashAct.poses.FindAll(k => k.t <= 0.3), A));
            poses.AddRange(shiftKeys(doubleAct.poses.FindAll(k => k.t <= 0.27 && k.t >= -0.14), B, STEP));
            poses.AddRange(shiftKeys(cleaveAct.poses.FindAll(k => k.t >= -0.3), C, STEP * 2, Pose.of("weapon", "sword")));
            poses.Add(new Key(FINISH + 1.6, STAND_.with(Pose.of("x", STEP * 2 - 4))));

            var hits = new List<Hit>();
            hits.AddRange(shiftHits(slashAct.hits, A));
            hits.AddRange(shiftHits(doubleAct.hits, B));
            hits.AddRange(shiftHits(cleaveAct.hits, C));

            var dust = new List<Dust>();
            foreach (var d in slashAct.dust) dust.Add(new Dust { t = d.t + A, x = d.x, n = d.n, dir = d.dir, c = d.c });
            foreach (var d in cleaveAct.dust) dust.Add(new Dust { t = d.t + C, x = d.x + STEP * 2, n = d.n, dir = d.dir, c = d.c });

            return new Act { target = new TargetSpec { x = 118 }, poses = poses, hits = hits, dust = dust };
        }

        public override Act act => ACT;

        private static readonly IReadOnlyList<Cue> CUES = new[]
        {
            new Cue { fx = () => new SwordSlash(), t = A },
            new Cue { fx = () => new DoubleSlash(), t = B, x = STEP },
            new Cue { fx = () => new HeavyCleave(), t = C, x = STEP * 2 },
        };

        protected override IReadOnlyList<Cue> cues => CUES;
    }
}
