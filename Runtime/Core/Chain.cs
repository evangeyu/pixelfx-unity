// Moves: several effects played as one. A cue says which effect, when, where and for how long; a projectile is just an
// effect whose x is a function of time. It's an ordinary effect from the outside: it plays, recolors and exports.
//
// C#: a move derives from ChainEffect and lists its cues; chain(cues, o) is the JS chain(cues)(o). A cue's fx makes a
// fresh effect object for each play (`() => new Fireball()`).
// port-of: src/core/chain.js@c816e89170277c16d2820548c2b31ace6f797e0d
using System;
using System.Collections.Generic;
using static PixelFx.Px;

namespace PixelFx
{
    /// <summary>
    /// One effect in a move: fx, t (when it starts), until (cut it off here), x, y (numbers, or xAt / yAt functions of the
    /// move's time, local space), flip, and any of that effect's options.
    /// </summary>
    public sealed class Cue
    {
        public Func<Effect> fx;
        public double t;
        public double until = double.PositiveInfinity;
        public double x, y;
        public Func<double, double> xAt, yAt;
        public bool flip;
        public Opts opts;
    }

    /// <summary>The state of a playing move: update(dt), draw(p), drawBack(p).</summary>
    public sealed class Chain
    {
        private sealed class Item
        {
            public Cue cue;
            public Opts opts;
            public FxInstance inst;
            public bool over;
        }

        private readonly List<Item> list = new List<Item>();
        private double t;

        public Chain(IReadOnlyList<Cue> cues, Opts o)
        {
            var seed = o.num("seed", 1);
            for (var i = 0; i < cues.Count; i++)
            {
                var opts = cues[i].opts != null ? cues[i].opts.clone() : new Opts();
                opts["seed"] = seed + i;
                list.Add(new Item { cue = cues[i], opts = opts });
            }
        }

        private double atX(Cue c) => c.xAt != null ? c.xAt(t) : c.x;
        private double atY(Cue c) => c.yAt != null ? c.yAt(t) : c.y;

        private void each(Painter p, string layer)
        {
            var frame = p.frame;
            double tx = p.tx, ty = p.ty, sign = p.fx, cs = p.cs, sn = p.sn, fade = p.fade, lightK = p.lightK;
            foreach (var c in list)
            {
                if (c.inst == null || c.over) continue;
                c.inst.options["x"] = tx + sign * atX(c.cue);
                c.inst.options["y"] = ty + atY(c.cue);
                c.inst.options["flip"] = sign < 0 != c.cue.flip;
                c.inst.draw(frame, layer);
            }
            // each one places the painter for itself: put it back for whoever draws next
            p.tx = tx; p.ty = ty; p.fx = sign; p.cs = cs; p.sn = sn; p.fade = fade; p.lightK = lightK;
        }

        public void update(double dt)
        {
            t += dt;
            foreach (var c in list)
            {
                if (c.over || t < c.cue.t) continue;
                if (c.inst == null) c.inst = createFx(c.cue.fx(), c.opts);
                else c.inst.update(dt);
                if (t >= c.cue.until || (c.inst.done() && !c.inst.meta.loop)) c.over = true;
            }
        }

        public void drawBack(Painter p) => each(p, "back");
        public void draw(Painter p) => each(p, "front");
    }

    /// <summary>An effect made of cues (a move). Override cues (built once) and meta.</summary>
    public abstract class ChainEffect : Effect
    {
        private Chain _chain;

        protected abstract IReadOnlyList<Cue> cues { get; }

        public override void create(Opts o) => _chain = chain(cues, o);
        public override void update(double dt, Opts o) => _chain.update(dt);
        public override void draw(Painter p, double t, Opts o) => _chain.draw(p);
        public override void drawBack(Painter p, double t, Opts o) => _chain.drawBack(p);
    }

    public static partial class Px
    {
        /// <summary>The JS chain(cues)(o): a move's state.</summary>
        public static Chain chain(IReadOnlyList<Cue> cues, Opts o) => new Chain(cues, o);

        /// <summary>Reuse an act's keys in a longer move: later by dt, moved along by dx, with anything else laid over each pose.</summary>
        public static List<Key> shiftKeys(IReadOnlyList<Key> keys, double dt, double dx = 0, Pose over = null)
        {
            var o = new List<Key>();
            foreach (var k in keys)
            {
                var pose = k.pose.with(over);
                pose["x"] = k.pose.num("x", 0) + dx;
                o.Add(new Key(k.t + dt, pose, k.how));
            }
            return o;
        }

        /// <summary>The same for hits.</summary>
        public static List<Hit> shiftHits(IReadOnlyList<Hit> hits, double dt)
        {
            var o = new List<Hit>();
            foreach (var h in hits)
            {
                var c = h.copy();
                c.t = h.t + dt;
                o.Add(c);
            }
            return o;
        }
    }
}
