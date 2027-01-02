namespace Newt.Simulation;

/// <summary>Builds deterministic, normalized temperature and moisture fields.</summary>
public static class ClimateSystem
{
    public const float GlobalClimateEditStep = 0.05f;
    public const float LavaTemperature = 1.2f;
    private const int Unreachable = int.MaxValue;
    internal const float SeaIceThreshold = 0.16f;
    public const float FreezingThreshold = 0.18f;
    public const float ColdThreshold = 0.33f;
    public const float HotThreshold = 0.67f;
    public const float DryThreshold = 0.33f;
    public const float ParchedThreshold = 0.15f;
    public const float WetThreshold = 0.67f;
    private const float RiverMoistureStrength = 0.45f;
    private const float RiverMoistureReach = 6f;
    private const float LakeMoistureStrength = 0.75f;
    private const float LakeMoistureReach = 8f;

    /// <summary>
    /// Rebuilds temperature from latitude, elevation, the season, and broad seeded variation.
    /// </summary>
    public static void RebuildTemperature(SimulationWorld world)
    {
        ArgumentNullException.ThrowIfNull(world);
        if(world.IsGasGiant)return;

        for (var y = 0; y < world.Height; y++)
        for (var x = 0; x < world.Width; x++)
            RebuildTemperatureAt(world, new(x, y));
    }

    internal static void RebuildTemperatureAt(SimulationWorld world, GridPosition position)
    {
        var x = position.X;
        var y = position.Y;
        if(world.FloatingPlatforms is {} platforms && platforms.Contains(position) &&
            platforms.Settings[platforms.PlatformIndex(position)].Temperature is {} platformTemperature)
        {
            var level=Math.Clamp(Array.IndexOf(WorldTemperatureSettings.Levels,platformTemperature)+world.TemperatureTerraformOffset,
                0,WorldTemperatureSettings.Levels.Length-1);
            var effective=AtmosphereSettings.WarmedTemperature(WorldTemperatureSettings.Levels[level],world.Atmosphere);
            world.SetTemperature(position,WorldTemperatureSettings.Uniform(effective)+world.GetTerraformLocalTemperatureOffset(position));
            return;
        }
        var atmosphereOffset = world.AtmosphereTemperatureOffset;
        var subzero = world.EffectiveTemperature is TemperatureBand.Subzero;
        var rowLatitude = 1 - (y + 0.5f) / world.Height * 2;
        if (world.UniformClimateTemperature is { } uniform)
        {
            var value=uniform + world.GlobalTemperatureOffset+atmosphereOffset+world.GetTerraformLocalTemperatureOffset(position);
            world.SetTemperature(position,subzero?Math.Min(value,FreezingThreshold-0.01f):value);
            return;
        }
        var latitude = world.Body == WorldBody.Planetoid ? SeasonSystem.GetSignedLatitude(world, position) : rowLatitude;
        var latitudeWarmth = 1 - MathF.Abs(latitude);
        // A colder polar baseline lets more sea ice survive peak summer.
        var polarCooling = 0.05f * Math.Max(0, 1 - latitudeWarmth / 0.45f);
        var elevationCooling = Math.Max(0, world.GetElevation(position)) * 0.48f;
        var variation = (FractalNoise(world, x, y, world.Seed ^ 0xA0761D6478BD642FUL) - 0.5f) * 0.18f;
        var baseline = world.Body switch
        {
            WorldBody.RingWorld => GetRingTemperatureNormal(world, x),
            WorldBody.ONeillCylinder => 0.035f + latitudeWarmth * 0.83f,
            _ => 0.06f + latitudeWarmth * 0.98f - polarCooling + SeasonSystem.GetTemperatureOffset(world, latitude),
        };
        var temperature = world.Body is WorldBody.Nexus && world.FloatingPlatforms is null
            ? NexusLayout.Temperature(world, position) + variation * 0.15f + world.GlobalTemperatureOffset
            : baseline - elevationCooling + variation + world.GlobalTemperatureOffset;
        temperature+=atmosphereOffset+world.GetTerraformLocalTemperatureOffset(position);
        world.SetTemperature(position,subzero?Math.Min(temperature,FreezingThreshold-0.01f):temperature);
    }

    /// <summary>
    /// Rebuilds moisture and biome after physical terrain and surface water are known.
    /// </summary>
    public static void RebuildMoistureAndBiomes(SimulationWorld world)
    {
        ArgumentNullException.ThrowIfNull(world);
        if(world.IsGasGiant)return;

        var oceanDistance = CalculateDistances(world, DistanceSource.Saltwater);
        var riverDistance = CalculateDistances(world, DistanceSource.River);
        var lakeDistance = CalculateDistances(world, DistanceSource.Lake);

        for (var y = 0; y < world.Height; y++)
        {
            for (var x = 0; x < world.Width; x++)
            {
                var position = new GridPosition(x, y);
                var index = y * world.Width + x;
                var oceanInfluence = DistanceInfluence(oceanDistance[index], strength: 0.54f, reach: 11f);
                var riverInfluence = DistanceInfluence(
                    riverDistance[index],
                    RiverMoistureStrength,
                    RiverMoistureReach);
                var lakeInfluence = DistanceInfluence(
                    lakeDistance[index],
                    LakeMoistureStrength,
                    LakeMoistureReach);
                var elevationPenalty = Math.Max(0, world.GetElevation(position)) * 0.18f;
                var variation = (FractalNoise(world, x, y, world.Seed ^ 0xE7037ED1A0B428DBUL) - 0.5f) * 0.28f;
                var moisture = 0.08f + oceanInfluence + riverInfluence + lakeInfluence + variation - elevationPenalty +
                    world.GlobalMoistureOffset;
                if (world.Atmosphere is AtmosphereKind.Thin)
                    moisture = 0.02f + DistanceInfluence(oceanDistance[index], 0.54f, 4f) +
                        (riverInfluence + lakeInfluence) * 0.45f + variation * 0.35f - elevationPenalty + world.GlobalMoistureOffset;
                if(world.FloatingPlatforms is {} platforms)moisture=platforms.AdjustMoisture(position,moisture);
                if (world.Atmosphere is (AtmosphereKind.None or AtmosphereKind.Trace)) moisture = 0;
                world.SetMoisture(position, moisture);

                var terrain = world.GetTerrain(position);
                var biome = IsSubmerged(terrain)
                    ? Biome.None
                    : ClassifyBiomeForTerrain(
                        terrain,
                        world.GetTemperature(position),
                        world.GetMoisture(position));
                world.SetClimateBiome(position, FilterBiomeForLife(world, position, biome));
            }
        }
    }

    /// <summary>
    /// Reclassifies biomes after a temperature-only change without rebuilding
    /// the unchanged ocean, river, and lake distance fields.
    /// </summary>
    internal static void RebuildBiomesFromCurrentMoisture(SimulationWorld world)
    {
        for (var y = 0; y < world.Height; y++)
        {
            for (var x = 0; x < world.Width; x++)
            {
                var position = new GridPosition(x, y);
                var terrain = world.GetTerrain(position);
                var biome = IsSubmerged(terrain)
                    ? Biome.None
                    : ClassifyBiomeForTerrain(
                        terrain,
                        world.GetTemperature(position),
                        world.GetMoisture(position));
                world.SetClimateBiome(position, FilterBiomeForLife(world, position, biome));
            }
        }
    }

    internal static void RebuildBiomeAt(SimulationWorld world, GridPosition position)
        => world.SetBiome(position, GetClimateBiome(world, position));

    internal static Biome GetClimateBiome(SimulationWorld world, GridPosition position)
    {
        var terrain = world.GetTerrain(position);
        var biome = IsSubmerged(terrain)
            ? Biome.None
            : ClassifyBiomeForTerrain(
                terrain,
                world.GetTemperature(position),
                world.GetMoisture(position));
        return FilterBiomeForLife(world, position, biome);
    }

    internal static Biome ClassifyBiomeForTerrain(
        Terrain terrain,
        float temperature,
        float moisture)
    {
        if(terrain is Terrain.Atmosphere)return Biome.None;
        var biome = ClassifyBiome(temperature, moisture);
        return terrain is Terrain.Hills or Terrain.Highlands or Terrain.Mountain ? biome switch
        {
            Biome.Swamp => Biome.Forest,
            Biome.Bog => Biome.Taiga,
            _ => biome,
        } : biome;
    }

    private static Biome FilterBiomeForLife(
        SimulationWorld world,
        GridPosition position,
        Biome biome)
    {
        if(world.FloatingPlatforms is {} platforms && (!platforms.Contains(position) || platforms.IsBridge(position)))return Biome.None;
        // Stone is represented ecologically by the absence of a biome. The
        // surface cover remains only as transient recovery-timer metadata for
        // impacts and cooled lava.
        if(world.HasMoltenSurface)return Biome.None;
        // Desert and Arctic are physical, nutrition-free surfaces. Arctic also
        // requires world moisture; neither needs a living ecosystem.
        if(world.GetTerrain(position) is Terrain.Glacier && LifeSystem.SupportsNonlivingBiome(world,Biome.Arctic))return Biome.Arctic;
        if(LifeSystem.SupportsNonlivingBiome(world,biome) && world.GetTerrain(position) is not Terrain.Glacier &&
            world.GetSurfaceCover(position) is not SurfaceCover.Stone)return biome;
        if(world.LifeLevel is not LifeLevel.Complex || world.IsTerraformBiomePending(position))return Biome.None;
        if (world.GetTerrain(position) is Terrain.Glacier) return Biome.Arctic;
        if (world.Atmosphere is (AtmosphereKind.None or AtmosphereKind.Trace))
            return biome is Biome.Arctic ? Biome.Arctic : Biome.None;
        if (world.GetSurfaceCover(position) is SurfaceCover.Stone)
        {
            return Biome.None;
        }

        biome=RadiationSystem.FilterBiome(world,position,biome);
        if ((world.LifeEnabled && !world.IsLifeRecoveryPending(position)) ||
            biome is Biome.Desert ||
            biome is Biome.Arctic)
        {
            return biome;
        }

        return Biome.None;
    }

    internal static Biome ClassifyBiome(float temperature, float moisture)
    {
        var temperatureBand = ClassifyTemperature(temperature);
        var moistureBand = ClassifyMoisture(moisture);
        if (moistureBand is MoistureBand.Parched) return temperatureBand switch
        {
            TemperatureBand.Hot => Biome.Desert,
            TemperatureBand.Freezing => Biome.Arctic,
            _ => Biome.None,
        };
        if (temperatureBand is TemperatureBand.Freezing)
        {
            return Biome.Arctic;
        }

        if (temperatureBand is TemperatureBand.Cold)
        {
            return moistureBand switch
            {
                MoistureBand.Dry => Biome.Tundra,
                MoistureBand.Wet => Biome.Bog,
                _ => Biome.Taiga,
            };
        }

        if (temperatureBand is TemperatureBand.Temperate)
        {
            return moistureBand switch
            {
                MoistureBand.Dry => Biome.Grassland,
                MoistureBand.Wet => Biome.Swamp,
                _ => Biome.Forest,
            };
        }

        return moistureBand switch
        {
            MoistureBand.Dry => Biome.Arid,
            MoistureBand.Wet => Biome.Jungle,
            _ => Biome.Savannah,
        };
    }

    internal static TemperatureBand ClassifyTemperature(float temperature)
    {
        if (temperature < FreezingThreshold)
        {
            return TemperatureBand.Freezing;
        }

        if (temperature < ColdThreshold)
        {
            return TemperatureBand.Cold;
        }

        return temperature < HotThreshold ? TemperatureBand.Temperate : TemperatureBand.Hot;
    }

    internal static MoistureBand ClassifyMoisture(float moisture)
    {
        if (moisture < ParchedThreshold) return MoistureBand.Parched;
        if (moisture < DryThreshold)
        {
            return MoistureBand.Dry;
        }

        return moisture < WetThreshold ? MoistureBand.Normal : MoistureBand.Wet;
    }

    public static void AdjustGlobalTemperature(SimulationWorld world, float amount)
    {
        ValidateGlobalAdjustment(world, amount);
        world.EnableGradualClimateBiomes();
        var previous=world.ConfiguredTemperature;
        world.GlobalTemperatureOffset = Math.Clamp(
            world.GlobalTemperatureOffset + amount,
            SimulationWorld.MinimumGlobalClimateOffset,
            SimulationWorld.MaximumGlobalClimateOffset);
        if(world.IsGasGiant)return;
        world.NotifyTerraformTemperatureChange(previous);
        TerrainClassifier.RebuildAll(world);
        WorldGenerator.ReconcileNaturalSprings(world);
        world.RecalculateClimateGlaciers();
    }

    public static void AdjustGlobalMoisture(SimulationWorld world, float amount)
    {
        ValidateGlobalAdjustment(world, amount);
        world.EnableGradualClimateBiomes();
        world.GlobalMoistureOffset = Math.Clamp(
            world.GlobalMoistureOffset + amount,
            SimulationWorld.MinimumGlobalClimateOffset,
            SimulationWorld.MaximumGlobalClimateOffset);
        RebuildMoistureAndBiomes(world);
    }

    private static void ValidateGlobalAdjustment(SimulationWorld world, float amount)
    {
        ArgumentNullException.ThrowIfNull(world);
        if (amount == 0 || !float.IsFinite(amount))
        {
            throw new ArgumentOutOfRangeException(nameof(amount));
        }
    }

    private static int[] CalculateDistances(SimulationWorld world, DistanceSource source)
    {
        var distances = new int[checked(world.Width * world.Height)];
        Array.Fill(distances, Unreachable);
        var frontier = new Queue<int>();

        for (var y = 0; y < world.Height; y++)
        {
            for (var x = 0; x < world.Width; x++)
            {
                var position = new GridPosition(x, y);
                if (!IsSource(world, position, source))
                {
                    continue;
                }

                var index = y * world.Width + x;
                distances[index] = 0;
                frontier.Enqueue(index);
            }
        }

        while (frontier.TryDequeue(out var index))
        {
            var x = index % world.Width;
            var y = index / world.Width;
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
                    var neighbor = PlanetoidLayout.Offset(new(x, y), dx, dy, size);
                    TryVisit(neighbor.X, neighbor.Y);
                }
            }
            TryVisit((x + 1) % world.Width, y);
            TryVisit((x - 1 + world.Width) % world.Width, y);
            if (y > 0)
            {
                TryVisit(x, y - 1);
            }
            if (y + 1 < world.Height)
            {
                TryVisit(x, y + 1);
            }

            void TryVisit(int neighborX, int neighborY)
            {
                var neighborIndex = neighborY * world.Width + neighborX;
                if (distances[neighborIndex] != Unreachable)
                {
                    return;
                }

                distances[neighborIndex] = distances[index] + 1;
                frontier.Enqueue(neighborIndex);
            }
        }

        return distances;
    }

    private static bool IsSource(SimulationWorld world, GridPosition position, DistanceSource source) => source switch
    {
        DistanceSource.Saltwater => world.GetSurfaceTerrain(position) is
            Terrain.DeepOcean or Terrain.Ocean or Terrain.Shallows or Terrain.Ice,
        DistanceSource.River => world.GetSurfaceWater(position) is SurfaceWaterKind.River,
        DistanceSource.Lake => world.GetSurfaceWater(position) is SurfaceWaterKind.FreshwaterLake,
        _ => false,
    };

    private static float DistanceInfluence(int distance, float strength, float reach) =>
        distance == Unreachable ? 0 : strength * MathF.Exp(-distance / reach);

    private static float GetEngineeredClimatePhase(int coordinate, int length) =>
        (coordinate + 0.5f) / (length / 2f) * MathF.Tau;

    internal static float GetRingTemperatureNormal(SimulationWorld world, int coordinate)
    {
        var phase = GetEngineeredClimatePhase(coordinate, world.Width);
        var seedPhase = (world.Seed % 10_000) / 10_000f * MathF.Tau;
        // Extend the cold trough below the sea-ice threshold even after seeded
        // variation, without changing the warm half of each climate cycle.
        var coldZone = Math.Max(0f, -MathF.Sin(phase + seedPhase));
        return 0.49f + MathF.Sin(phase + seedPhase) * 0.30f +
            MathF.Sin(phase * 2 - seedPhase * 0.5f) * 0.08f - coldZone * coldZone * 0.25f;
    }

    private static bool IsSubmerged(Terrain terrain) => terrain is
        Terrain.DeepOcean or Terrain.Ocean or Terrain.Shallows or Terrain.Ice;

    private static float FractalNoise(SimulationWorld world, int x, int y, ulong seed)
    {
        if (world.Body == WorldBody.Planetoid)
        {
            // Adjacent points on the globe can be far apart in the cube atlas.
            var size = PlanetoidLayout.FaceSize(world.Width);
            var direction = PlanetoidLayout.Direction(x + 0.5f, y + 0.5f, size,
                PlanetoidLayout.FaceAt(x, y, size));
            var radius = size * (2f / MathF.PI);
            var broadGlobe = WorldGenerator.GlobeNoise(direction * (radius / 32), seed);
            var regionalGlobe = WorldGenerator.GlobeNoise(direction * (radius / 13), seed ^ 0x8EBC6AF09C88C6E3UL);
            return (float)(0.5 + (broadGlobe * 0.68 + regionalGlobe * 0.32) * 0.5);
        }

        var broad = ValueNoise(world.Width, x, y, seed, scale: 32);
        var regional = ValueNoise(world.Width, x, y, seed ^ 0x8EBC6AF09C88C6E3UL, scale: 13);
        return broad * 0.68f + regional * 0.32f;
    }

    private static float ValueNoise(int worldWidth, int x, int y, ulong seed, int scale)
    {
        var horizontalCells = Math.Max(1, (int)Math.Ceiling(worldWidth / (double)scale));
        var continuousX = x * horizontalCells / (float)worldWidth;
        var cellX = (int)MathF.Floor(continuousX);
        var cellY = y / scale;
        var fractionX = Smooth(continuousX - cellX);
        var fractionY = Smooth((y % scale) / (float)scale);
        var nextCellX = (cellX + 1) % horizontalCells;

        var northWest = HashToUnit(seed, cellX, cellY);
        var northEast = HashToUnit(seed, nextCellX, cellY);
        var southWest = HashToUnit(seed, cellX, cellY + 1);
        var southEast = HashToUnit(seed, nextCellX, cellY + 1);
        var north = Lerp(northWest, northEast, fractionX);
        var south = Lerp(southWest, southEast, fractionX);
        return Lerp(north, south, fractionY);
    }

    private static float HashToUnit(ulong seed, int x, int y)
    {
        var value = seed;
        value ^= (ulong)(uint)x * 0x9E3779B185EBCA87UL;
        value ^= (ulong)(uint)y * 0xC2B2AE3D27D4EB4FUL;
        value ^= value >> 30;
        value *= 0xBF58476D1CE4E5B9UL;
        value ^= value >> 27;
        value *= 0x94D049BB133111EBUL;
        value ^= value >> 31;
        return (value >> 40) * (1f / (1 << 24));
    }

    private static float Smooth(float value) => value * value * (3 - 2 * value);

    private static float Lerp(float start, float end, float amount) => start + (end - start) * amount;

    private enum DistanceSource : byte
    {
        Saltwater,
        River,
        Lake,
    }
}

