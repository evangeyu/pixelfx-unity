// Shared by the explosion effects.
// Ported so far: cull. Not yet: OUTLINE, stone, fireRamp, fireBall, drawPs, draft, fadeEdges, pool, haze, heatRamp, scorch,
// rock, glowDome, trail, drawDirt, crater, dome, lobe, Plume, Column.
// port-of: src/fx/explosions/_lib.js@5fef53c22ad77b63afd0cfe30da073b820670484
namespace PixelFx.Effects
{
    public static class ExplosionsLib
    {
        /// <summary>Drop particles that leave the box (local px), so nothing is drawn past the canvas.</summary>
        public static void cull(Particles ps, double x0, double y0, double x1, double y1)
        {
            var L = ps.list;
            for (var i = L.Count - 1; i >= 0; i--)
            {
                var q = L[i];
                if (q.x < x0 || q.x > x1 || q.y < y0 || q.y > y1) L.RemoveAt(i);
            }
        }
    }
}
