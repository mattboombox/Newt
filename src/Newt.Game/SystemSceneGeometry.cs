using System.Numerics;
using Newt.Simulation;

namespace Newt.Game;

internal static class SystemSceneGeometry
{
    internal const float WorldRadius = 0.12f;
    internal const float SunRadius = 0.06f;
    internal static float ReferenceWorldRadius => PhysicalWorldRadius(WorldMapShape.Planetoid, WorldPreset.PlanetoidStandard);
    internal static WorldPreset StandardPreset(WorldMapShape shape) => shape switch
    {
        WorldMapShape.Planetoid or WorldMapShape.ShellWorld => WorldPreset.PlanetoidStandard,
        WorldMapShape.RingWorld => WorldPreset.Ring,
        WorldMapShape.ONeillCylinder => WorldPreset.ONeillCylinder,
        WorldMapShape.Nexus => WorldPreset.Nexus,
        _ => WorldPreset.Standard,
    };

    internal static float PhysicalWorldRadius(WorldMapShape shape, WorldPreset preset)
    {
        if(shape is WorldMapShape.ShellWorld)return preset.Width/3f*2/MathF.PI+1;
        if (shape is WorldMapShape.Planetoid) return preset.Width / 3f * 2 / MathF.PI + 14;
        if (shape is WorldMapShape.RingWorld or WorldMapShape.ONeillCylinder)
        {
            var radius = preset.Width / MathF.Tau + 14;
            return MathF.Sqrt(radius * radius + preset.Height * (float)preset.Height / 4);
        }
        var lift = shape is WorldMapShape.Nexus ? Math.Min(preset.Width, preset.Height) * 0.46f * 0.08f : 0;
        return MathF.Sqrt(preset.Width * (float)preset.Width + preset.Height * (float)preset.Height + lift * lift) / 2 + 14;
    }
    internal static float WorldImageScale(WorldMapShape shape, WorldPreset preset) =>
        PhysicalWorldRadius(shape, preset) / ReferenceWorldRadius;
    internal static float VisitDuration(float travelDistance,float worldRadius)=>
        Math.Clamp(travelDistance/Math.Max(1,worldRadius*12),0.18f,1.8f);
    internal static float SkyMagnification(float verticalScale) =>
        Math.Max(1, MathF.Abs(verticalScale) * MathF.Tan(MathF.PI / 8));
    internal static float ImagePixels(float radius, float depth, float verticalScale, int height) =>
        MathF.Abs(verticalScale) * height * radius / Math.Max(0.01f, depth);

    internal static (Vector3 Eye, Vector3 Up) OverviewCamera(float yaw, float pitch, float aspect)
    {
        var distance = SystemOrbitGeometry.OverviewDistance / Math.Max(0.3f, Math.Min(1, aspect));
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
