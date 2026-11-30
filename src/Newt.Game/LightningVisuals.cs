using System.Numerics;

namespace Newt.Game;

internal static class LightningVisuals
{
    internal static float ToolSourceHeight => ThreeDGeometry.ColumnHeight(Newt.Simulation.SimulationWorld.MaximumGroundElevation) + 1f;
    internal const float Lifetime = 0.45f;
    internal static bool CanStrike(CloudKind kind, uint seed) =>
        kind == CloudKind.Moist && WeatherVisuals.Hash(seed) % 12 == 0;
    internal static double NextDelay(uint seed) => 45 + 75 * WeatherVisuals.RandomFraction(seed);
    internal static float Intensity(double age) => age < 0 || age >= Lifetime ? 0 :
        age < 0.05 || age is >= 0.11 and < 0.17 ? 1 : (float)((Lifetime - age) / Lifetime) * 0.4f;

    internal static Vector3[] Bolt(Vector3 source, Vector3 target, uint seed)
    {
        const int segments = 10;
        var points = new Vector3[segments + 1];
        var direction = Vector3.Normalize(target - source);
        var side = Vector3.Cross(direction, Vector3.UnitY);
        if (side.LengthSquared() < 0.0001f) side = Vector3.Cross(direction, Vector3.UnitX);
        side = Vector3.Normalize(side);
        var across = Vector3.Cross(direction, side);
        points[0] = source;
        points[^1] = target;
        for (var i = 1; i < segments; i++)
        {
            var t = i / (float)segments;
            var zig = (i % 2 == 0 ? -1 : 1) * (0.10f + 0.25f * WeatherVisuals.RandomFraction(seed + (uint)i));
            var jitter = (WeatherVisuals.RandomFraction(seed + (uint)i + 31) - 0.5f) * 0.25f;
            points[i] = Vector3.Lerp(source, target, t) + (side * zig + across * jitter) * MathF.Sin(MathF.PI * t);
        }
        return points;
    }
}
