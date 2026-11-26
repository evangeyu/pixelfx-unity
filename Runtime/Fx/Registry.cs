// The ported effects, by pixelfx id (`<category>/<name>`, the JS file's path under src/fx). Each makes a fresh Effect
// object: one per playing instance. Add a line here for every effect you port.
using System;
using System.Collections.Generic;
using PixelFx.Effects;

namespace PixelFx
{
    public static class FxRegistry
    {
        public static readonly Dictionary<string, Func<Effect>> all = new Dictionary<string, Func<Effect>>
        {
            [Fireball.ID] = () => new Fireball(),
            [SmallExplosion.ID] = () => new SmallExplosion(),
            [PlasmaShot.ID] = () => new PlasmaShot(),
            [PlasmaExplosion.ID] = () => new PlasmaExplosion(),
            [GroundSlam.ID] = () => new GroundSlam(),
            [HitSpark.ID] = () => new HitSpark(),
            [HeavyCleave.ID] = () => new HeavyCleave(),
        };

        public static bool has(string id) => all.ContainsKey(id);

        /// <summary>A fresh effect for an id, or null.</summary>
        public static Effect make(string id) => all.TryGetValue(id, out var f) ? f() : null;
    }

    public static partial class Px
    {
        /// <summary>The upstream pixelfx version this port follows (its package.json).</summary>
        public const string PIXELFX_VERSION = "0.3.1";
    }
}
