namespace Newt.Simulation;

/// <summary>Derives physical terrain from elevation and the climate fields.</summary>
public static class TerrainClassifier
{
    internal static void RefreshImpactLandform(SimulationWorld world, GridPosition position)
    {
        var wet = world.Atmosphere is not (AtmosphereKind.None or AtmosphereKind.Trace) && world.HasOceans && world.GetElevation(position) < world.SeaLevel &&
            (world.GetTerrain(position) is Terrain.Ocean or Terrain.DeepOcean or Terrain.Shallows or Terrain.Ice ||
                new GridPosition[] { new(0, -1), new(1, 0), new(0, 1), new(-1, 0) }
                    .Select(direction => world.OffsetTile(position, direction)).Where(world.Contains)
                    .Any(tile => world.GetTerrain(tile) is Terrain.Ocean or Terrain.DeepOcean or Terrain.Shallows or Terrain.Ice));
        world.SetTerrain(position, wet ? ClassifyOcean(world.SeaLevel - world.GetElevation(position), world.IceSurfaceTemperature(position))
            : ClassifyDryLand(world.GetElevation(position)));
    }
    internal static bool CanRefreshVolcanicTileLocally(SimulationWorld world, GridPosition tile)
    {
        if (world.GetElevation(tile) <= world.SeaLevel ||
            world.GetTerrain(tile) is Terrain.Beach or Terrain.Glacier or Terrain.Ice or Terrain.Ocean or Terrain.DeepOcean or Terrain.Shallows)
            return false;
        ReadOnlySpan<GridPosition> directions = [new(1,0), new(-1,0), new(0,1), new(0,-1)];
        foreach (var delta in directions)
        {
            var neighbor = world.OffsetTile(tile, delta);
            if (world.Contains(neighbor) && (world.GetElevation(neighbor) <= world.SeaLevel ||
                world.GetSurfaceWater(neighbor) is not SurfaceWaterKind.None)) return false;
        }
        return true;
    }

    internal static void RefreshVolcanicTile(SimulationWorld world, GridPosition tile)
        => world.SetClimateTerrain(tile, ClassifyDryLand(world.GetElevation(tile)));

    public const float TrenchElevationThreshold = -0.45f;
    public const float HillsElevationThreshold = 0.34f;
    public const float MountainElevationThreshold = 0.65f;
    public const float HighlandsElevationThreshold = 0.495f; // Midpoint of the former hills band.
    public const float DeepOceanDepthThreshold = 0.20f;

    /// <summary>Rebuilds climate, terrain, coastlines, and biome surfaces.</summary>
    public static void RebuildAll(SimulationWorld world)
    {
        ArgumentNullException.ThrowIfNull(world);
        if(world.IsGasGiant)return;
        RebuildLandforms(world);
        ClimateSystem.RebuildMoistureAndBiomes(world);
    }

    /// <summary>Rebuilds physical terrain without using the current freshwater layout.</summary>
    internal static void RebuildLandforms(SimulationWorld world)
    {
        ArgumentNullException.ThrowIfNull(world);
        if(world.IsGasGiant)return;
        ClimateSystem.RebuildTemperature(world);
        RebuildLandformsFromCurrentTemperature(world);
    }

    /// <summary>Rebuilds physical terrain after temperature has already been refreshed.</summary>
    internal static void RebuildLandformsFromCurrentTemperature(SimulationWorld world)
    {
        ArgumentNullException.ThrowIfNull(world);
        if(world.IsGasGiant)return;

        var ocean = FindOceanConnectedTiles(world);

        for (var y = 0; y < world.Height; y++)
        {
            for (var x = 0; x < world.Width; x++)
            {
                var position = new GridPosition(x, y);
                var index = y * world.Width + x;
                if (ocean[index])
                {
                    // Saltwater replaces freshwater, including frozen lake overlays.
                    world.ClearFreshwaterForTerrainRebuild(position, keepRiverInlets: true);
                }
                world.SetGlacierOceanCoverage(position,ocean[index] && world.GetTerrain(position) is Terrain.Glacier);
                // Preserve the ground ice while allowing connected ocean water above it.
                world.SetClimateTerrain(position, world.GetTerrain(position) is Terrain.Glacier ? Terrain.Glacier
                    : ocean[index] ? ClassifyOcean(world.SeaLevel - world.GetElevation(position), world.IceSurfaceTemperature(position))
                    : ClassifyDryLand(world.GetElevation(position)));
            }
        }

        ApplyMegaWalls(world);
        AddCoasts(world);
        world.RevalidateApeStructures();
    }

    internal static void ApplyMegaWalls(SimulationWorld world)
    {
        if(world.FloatingPlatforms is {} platforms){platforms.ApplyWalls(world);return;}
        if(world.IsShellWorld){ShellWorldLayout.ApplyOpenings(world);return;}
        if (world.Body is WorldBody.Nexus)
        {
            NexusLayout.ApplyWalls(world);
            return;
        }
        if (!world.IsRingHabitat)
        {
            return;
        }

        for (var x = 0; x < world.Width; x++)
        {
            world.SetStructuralTerrain(
                new GridPosition(x, 0),
                Terrain.MegaWall,
                SimulationWorld.MegaWallElevation);
            world.SetStructuralTerrain(
                new GridPosition(x, world.Height - 1),
                Terrain.MegaWall,
                SimulationWorld.MegaWallElevation);
        }
        if(world.Body is WorldBody.ONeillCylinder)
        {
            var depth=(int)MathF.Ceiling(CylinderShieldLayout.BeamHalfWidth(world.Width))+1;
            foreach(var y in Enumerable.Range(0,Math.Min(depth,world.Height))
                .Concat(Enumerable.Range(Math.Max(0,world.Height-depth),Math.Min(depth,world.Height))).Distinct())
            for(var x=0;x<world.Width;x++)
            {
                var tile=new GridPosition(x,y);
                if(CylinderShieldLayout.IsSupportTile(world,tile))
                    world.SetStructuralTerrain(tile,Terrain.MegaWall,SimulationWorld.MegaWallElevation);
            }
        }
    }

    private static bool[] FindOceanConnectedTiles(SimulationWorld world)
    {
        var connected = new bool[checked(world.Width * world.Height)];
        if (!world.HasOceans || world.Atmosphere is (AtmosphereKind.None or AtmosphereKind.Trace))
        {
            return connected;
        }

        var frontier = new Queue<GridPosition>();

        TryVisit(world.OceanSeed.X, world.OceanSeed.Y);
        foreach (var seed in world.AdditionalOceanSeeds)
        {
            TryVisit(seed.X, seed.Y);
        }

        while (frontier.TryDequeue(out var current))
        {
            if (world.Body == WorldBody.Planetoid)
            {
                var size = PlanetoidLayout.FaceSize(world.Width);
                VisitOffset(1, 0);
                VisitOffset(-1, 0);
                VisitOffset(0, 1);
                VisitOffset(0, -1);
                continue;

                void VisitOffset(int dx, int dy)
                {
                    var neighbor = PlanetoidLayout.Offset(current, dx, dy, size);
                    TryVisit(neighbor.X, neighbor.Y);
                }
            }
            TryVisit((current.X + 1) % world.Width, current.Y);
            TryVisit((current.X - 1 + world.Width) % world.Width, current.Y);
            if (current.Y > 0)
            {
                TryVisit(current.X, current.Y - 1);
            }
            if (current.Y + 1 < world.Height)
            {
                TryVisit(current.X, current.Y + 1);
            }
        }

        return connected;

        void TryVisit(int x, int y)
        {
            var index = y * world.Width + x;
            if (connected[index] || world.GetElevation(new GridPosition(x, y)) > world.SeaLevel)
            {
                return;
            }

            connected[index] = true;
            frontier.Enqueue(new GridPosition(x, y));
        }
    }

    internal static Terrain ClassifyOcean(float depth, float temperature)
    {
        if (temperature < ClimateSystem.SeaIceThreshold)
        {
            return Terrain.Ice;
        }

        if (depth > DeepOceanDepthThreshold)
        {
            return Terrain.DeepOcean;
        }

        return Terrain.Ocean;
    }

    private static Terrain ClassifyDryLand(float elevation)
    {
        if (elevation < TrenchElevationThreshold)
        {
            return Terrain.Trench;
        }

        if (elevation < -0.20f)
        {
            return Terrain.Canyon;
        }

        if (elevation <= 0)
        {
            return Terrain.Lowlands;
        }

        if (elevation > MountainElevationThreshold)
        {
            return Terrain.Mountain;
        }

        if (elevation > HighlandsElevationThreshold)
        {
            return Terrain.Highlands;
        }

        if (elevation > HillsElevationThreshold)
        {
            return Terrain.Hills;
        }

        return Terrain.Plains;
    }

    private static void AddCoasts(SimulationWorld world)
    {
        var replacements = new List<(GridPosition Position, Terrain Terrain)>();
        for (var y = 0; y < world.Height; y++)
        {
            for (var x = 0; x < world.Width; x++)
            {
                var position = new GridPosition(x, y);
                var terrain = world.GetTerrain(position);
                if (terrain is Terrain.Ocean or Terrain.DeepOcean && HasAdjacentLand(world, position))
                {
                    replacements.Add((position, Terrain.Shallows));
                }
                else if (IsLand(terrain) && HasAdjacentWater(world, position))
                {
                    replacements.Add((position, Terrain.Beach));
                }
            }
        }

        foreach (var replacement in replacements)
        {
            world.SetClimateTerrain(replacement.Position, replacement.Terrain);
        }
    }

    private static bool HasAdjacentLand(SimulationWorld world, GridPosition position) =>
        HasAdjacent(world, position, IsLand);

    private static bool HasAdjacentWater(SimulationWorld world, GridPosition position) =>
        HasAdjacent(world, position, terrain => terrain is Terrain.Ocean or Terrain.DeepOcean or Terrain.Ice);

    private static bool HasAdjacent(SimulationWorld world, GridPosition position, Func<Terrain, bool> predicate)
    {
        ReadOnlySpan<GridPosition> directions = [new(1, 0), new(-1, 0), new(0, 1), new(0, -1)];
        foreach (var direction in directions)
        {
            if (world.Body == WorldBody.Planetoid)
            {
                var neighbor = PlanetoidLayout.Offset(position, direction.X, direction.Y, PlanetoidLayout.FaceSize(world.Width));
                if (predicate(world.GetTerrain(neighbor))) return true;
                continue;
            }
            var y = position.Y + direction.Y;
            if (y < 0 || y >= world.Height)
            {
                continue;
            }

            var x = (position.X + direction.X + world.Width) % world.Width;
            if (predicate(world.GetTerrain(new GridPosition(x, y))))
            {
                return true;
            }
        }

        return false;
    }

    private static bool IsLand(Terrain terrain) => terrain is
        Terrain.Plains or Terrain.Hills or Terrain.Highlands or Terrain.Mountain or Terrain.Beach or
        Terrain.Lowlands or Terrain.Canyon or Terrain.Trench;
}

