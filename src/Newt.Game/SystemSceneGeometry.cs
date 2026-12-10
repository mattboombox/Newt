using System.Numerics;

namespace Newt.Game;

internal static class SystemSceneGeometry
{
    internal const float WorldRadius = 0.12f;
    internal const float SunRadius = 0.06f;
    internal static float SkyMagnification(float verticalScale) =>
        Math.Max(1, MathF.Abs(verticalScale) * MathF.Tan(MathF.PI / 8));
    internal static float ImagePixels(float radius, float depth, float verticalScale, int height) =>
        MathF.Abs(verticalScale) * height * radius / Math.Max(0.01f, depth);

    internal static (Vector3 Eye, Vector3 Up) OverviewCamera(float yaw, float pitch, float aspect)
    {
        var distance = 12 / Math.Max(0.3f, Math.Min(1, aspect));
        return (new Vector3(MathF.Sin(yaw) * MathF.Cos(pitch), MathF.Sin(pitch), MathF.Cos(yaw) * MathF.Cos(pitch)) * distance,
            new Vector3(-MathF.Sin(yaw) * MathF.Sin(pitch), MathF.Cos(pitch), -MathF.Cos(yaw) * MathF.Sin(pitch)));
    }

    internal static Vector3 RotateBetween(Vector3 from, Vector3 to, float amount)
    {
        from = Vector3.Normalize(from); to = Vector3.Normalize(to);
        var dot = Math.Clamp(Vector3.Dot(from, to), -1, 1);
        Quaternion rotation;
        if (dot < -0.9999f)
        {
            var axis = Vector3.Normalize(Vector3.Cross(from, MathF.Abs(from.Y) < 0.9f ? Vector3.UnitY : Vector3.UnitX));
            rotation = Quaternion.CreateFromAxisAngle(axis, MathF.PI);
        }
        else rotation = Quaternion.Normalize(new Quaternion(Vector3.Cross(from, to), 1 + dot));
        return Vector3.Transform(from, Quaternion.Slerp(Quaternion.Identity, rotation, amount));
    }

    internal static Vector3 TravelEye(Vector3 start, Vector3 end, Vector3 worldCenter, float amount)
    {
        if (amount <= 0) return start;
        if (amount >= 1) return end;
        var from = start - worldCenter; var to = end - worldCenter;
        var radius = MathF.Exp(float.Lerp(MathF.Log(Math.Max(0.1f, from.Length())), MathF.Log(Math.Max(0.1f, to.Length())), amount));
        return worldCenter + RotateBetween(from, to, amount) * radius;
    }
}
