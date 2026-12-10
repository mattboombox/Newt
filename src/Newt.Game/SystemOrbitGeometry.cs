using System.Numerics;

namespace Newt.Game;

/// <summary>Shared orbital coordinates for the system diagram and in-world sky.</summary>
internal static class SystemOrbitGeometry
{
    internal static float Angle(float initialAngle, int slot, double seconds) =>
        initialAngle + (float)(seconds * 0.035 / (slot + 1));

    internal static Vector3 Position(float initialAngle, int slot, double seconds)
    {
        var angle = Angle(initialAngle, slot, seconds);
        var radius = slot + 1;
        return new Vector3(MathF.Cos(angle) * radius, 0, MathF.Sin(angle) * radius);
    }
}
