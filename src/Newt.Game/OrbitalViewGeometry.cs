using System.Numerics;

namespace Newt.Game;

internal static class OrbitalViewGeometry
{
    // Clip before dividing by W so an orbit crossing behind the camera cannot
    // produce an inverted line across the entire screen.
    internal static bool ClipSegment(Vector4 from, Vector4 to, out Vector2 start, out Vector2 end)
    {
        var lower = 0f; var upper = 1f;
        // Celestial paths can be beyond the terrain far plane, just like sky images.
        for (var plane = 0; plane < 5; plane++)
        {
            static float Distance(Vector4 p, int side) => side switch
            {
                0 => p.X + p.W, 1 => p.W - p.X,
                2 => p.Y + p.W, 3 => p.W - p.Y,
                _ => p.Z,
            };
            var a = Distance(from, plane); var b = Distance(to, plane);
            if (a < 0 && b < 0) { start = end = default; return false; }
            if (a >= 0 && b >= 0) continue;
            var intersection = a / (a - b);
            if (a < 0) lower = Math.Max(lower, intersection);
            else upper = Math.Min(upper, intersection);
            if (lower > upper) { start = end = default; return false; }
        }
        var first = Vector4.Lerp(from, to, lower); var last = Vector4.Lerp(from, to, upper);
        if (first.W <= 0.00001f || last.W <= 0.00001f) { start = end = default; return false; }
        start = new Vector2(first.X, first.Y) / first.W;
        end = new Vector2(last.X, last.Y) / last.W;
        return true;
    }
}
