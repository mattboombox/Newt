namespace Newt.Simulation;

/// <summary>Fixed geometry and engineered climates of the ten-petal Nexus.</summary>
public static class NexusLayout
{
    public const int ArmCount = 10;
    private static readonly float[] Temperatures =
    [
        0.06f, 0.06f, 0.06f, 0.26f, 0.26f, 0.26f, 0.52f, 0.52f, 0.84f, 0.84f,
    ];

    public static GridPosition Center(SimulationWorld world) => new(world.Width / 2, world.Height / 2);
    public static float Radius(SimulationWorld world) => Math.Min(world.Width, world.Height) * 0.46f;

    public static GridPosition ArmPosition(SimulationWorld world, int arm, float distance = 0.72f)
    {
        var angle = arm * MathF.Tau / ArmCount - MathF.PI / 2;
        var center = Center(world);
        return new(center.X + (int)MathF.Round(MathF.Cos(angle) * Radius(world) * distance),
            center.Y + (int)MathF.Round(MathF.Sin(angle) * Radius(world) * distance));
    }

    /// <summary>Airspace over the petals, central opening, and gaps between petals.</summary>
    public static bool ContainsAirspace(SimulationWorld world, GridPosition position)
    {
        if (!world.Contains(position)) return false;
        var center = Center(world);
        var dx = position.X - center.X;
        var dy = position.Y - center.Y;
        var radius = Radius(world);
        return dx * dx + dy * dy <= radius * radius;
    }
    public static bool Contains(SimulationWorld world, GridPosition position)
    {
        if(world.FloatingPlatforms is {} platforms)return platforms.Contains(position);
        if (!world.Contains(position)) return false;
        var center = Center(world);
        var dx = position.X - center.X;
        var dy = position.Y - center.Y;
        var distanceSquared = dx * dx + dy * dy;
        var radius = Radius(world);
        var holeRadius = radius * 0.18f;
        if (distanceSquared < holeRadius * holeRadius) return false;

        var angle = MathF.Atan2(dy, dx) + MathF.PI / 2;
        var edge = radius * (0.68f + 0.32f * MathF.Cos(ArmCount * angle));
        return distanceSquared <= edge * edge;
    }

    internal static bool IsWall(SimulationWorld world, GridPosition position)
    {
        if(world.FloatingPlatforms is {} platforms)return platforms.IsWall(world,position);
        if (!Contains(world, position)) return true;
        for (var dy = -1; dy <= 1; dy++)
        for (var dx = -1; dx <= 1; dx++)
            if (!Contains(world, new(position.X + dx, position.Y + dy))) return true;
        return false;
    }

    internal static float Temperature(SimulationWorld world, GridPosition position)
    {
        var center = Center(world);
        var dx = position.X - center.X;
        var dy = position.Y - center.Y;
        var angle = MathF.Atan2(dy, dx) + MathF.PI / 2;
        var sector = angle * ArmCount / MathF.Tau;
        var cell = (int)MathF.Floor(sector);
        var fraction = sector - MathF.Floor(sector);
        var arm = (cell % ArmCount + ArmCount) % ArmCount;
        // Blend across the full span between petal centers, including the seam.
        var temperature = Temperatures[arm] +
            (Temperatures[(arm + 1) % ArmCount] - Temperatures[arm]) * Smooth(fraction);
        var radius = MathF.Sqrt(dx * dx + dy * dy) / Radius(world);
        return 0.90f + (temperature - 0.90f) * Smooth(Math.Clamp((radius - 0.30f) / 0.35f, 0, 1));
    }

    internal static int ArmIndex(SimulationWorld world, GridPosition position)
    {
        var center = Center(world);
        var angle = MathF.Atan2(position.Y - center.Y, position.X - center.X) + MathF.PI / 2;
        var arm = (int)MathF.Floor(angle * ArmCount / MathF.Tau + 0.5f);
        return (arm % ArmCount + ArmCount) % ArmCount;
    }

    private static float Smooth(float amount) => amount * amount * (3 - 2 * amount);

    internal static void ApplyWalls(SimulationWorld world)
    {
        for (var y = 0; y < world.Height; y++)
        for (var x = 0; x < world.Width; x++)
            if (IsWall(world, new(x, y)))
                world.SetStructuralTerrain(new(x, y), Terrain.MegaWall, SimulationWorld.MegaWallElevation);
    }
}
