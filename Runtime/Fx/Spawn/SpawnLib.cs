// Shared by the spawn and death effects: the actor's own body as a list of pixels to break up, burn, freeze or
// copy, and the cells just outside it for outlines. Files starting with _ are helpers, not effects.
// port-of: src/fx/spawn/_lib.js@2c26ec1dc73b720071c7f0ccb97e27289a7a54a3
using System;
using System.Collections.Generic;
using static PixelFx.Px;

namespace PixelFx.Effects
{
    public sealed class SpawnBodyPx
    {
        public double x, y;
        public int mx, my, c;
        public bool edge;
        public double key;
        public bool gone;
    }

    public sealed class SpawnBody
    {
        public readonly List<SpawnBodyPx> list;
        public readonly int w, h;
        public readonly double x, y;
        private readonly bool[] mask;
        private readonly SpawnBodyPx[] cells;

        public SpawnBody(List<SpawnBodyPx> list, int w, int h, double x, double y, bool[] mask, SpawnBodyPx[] cells)
        {
            this.list = list;
            this.w = w;
            this.h = h;
            this.x = x;
            this.y = y;
            this.mask = mask;
            this.cells = cells;
        }

        public bool on(int mx, int my) => mx >= 0 && my >= 0 && mx < w && my < h && mask[my * w + mx];
        public SpawnBodyPx cell(int mx, int my) => on(mx, my) ? cells[my * w + mx] : null;
    }

    public sealed class RimCell
    {
        public double x, y;
        public int mx, my;
    }

    public static class SpawnLib
    {
        public static SpawnBody bodyOf(Actor actor, int[] C)
        {
            var m = actor.mask;
            int[] px = actor.pixels;
            var list = new List<SpawnBodyPx>();
            var mask = new bool[m.w * m.h];
            var cells = new SpawnBodyPx[m.w * m.h];
            for (var i = 0; i < mask.Length; i++) mask[i] = m.data[i] != 0;
            bool on(int mx, int my) => mx >= 0 && my >= 0 && mx < m.w && my < m.h && mask[my * m.w + mx];
            for (var my = 0; my < m.h; my++)
                for (var mx = 0; mx < m.w; mx++)
                {
                    if (!on(mx, my)) continue;
                    int own = px != null ? px[my * m.w + mx] : 0;
                    int c = own != 0 ? own : C[Math.Max(1, Math.Min(C.Length - 2, roundi((C.Length - 2) * (0.85 - ((double)my / m.h) * 0.5))))];
                    var b = new SpawnBodyPx
                    {
                        x = actor.x + mx,
                        y = actor.y + my,
                        mx = mx,
                        my = my,
                        c = c,
                        edge = !on(mx - 1, my) || !on(mx + 1, my) || !on(mx, my - 1) || !on(mx, my + 1),
                    };
                    list.Add(b);
                    cells[my * m.w + mx] = b;
                }
            return new SpawnBody(list, m.w, m.h, actor.x, actor.y, mask, cells);
        }

        public static List<RimCell> rimOf(SpawnBody body)
        {
            var @out = new List<RimCell>();
            for (var my = -1; my <= body.h; my++)
                for (var mx = -1; mx <= body.w; mx++)
                    if (!body.on(mx, my) && (body.on(mx - 1, my) || body.on(mx + 1, my) || body.on(mx, my - 1) || body.on(mx, my + 1)))
                        @out.Add(new RimCell { x = body.x + mx, y = body.y + my, mx = mx, my = my });
            return @out;
        }
    }
}
