namespace Newt.Simulation;

/// <summary>Advances a simple axial season cycle and applies it to temperature.</summary>
public static class SeasonSystem
{
    public const int CycleSeconds = 1440;
    public const int ClimateRefreshSeconds = 60;
    public const float EquatorialBand = 0.17f;
    public const float PolarTemperatureAmplitude = 0.12f;
    public const int TicksPerYear = CycleSeconds * SimulationWorld.TicksPerSecond;
    // Seasonal temperature changes are gradual; refreshing the whole climate
    // every sixty seconds avoids repeated map-wide work without visible stepping.
    internal const int ClimateRefreshTicks =
        ClimateRefreshSeconds * SimulationWorld.TicksPerSecond;
    internal const int ClimateRefreshStageSpacingTicks = SimulationWorld.TicksPerSecond;

    /// <summary>Align a rotating world's climate with its physical orbit, without changing tile coordinates.</summary>
    public static void AlignWithOrbit(SimulationWorld world, double orbitAngle, double periodSeconds, bool refreshClimate = false)
    {
        ArgumentNullException.ThrowIfNull(world);
        if (world.IsRingHabitat || world.Body is WorldBody.Nexus) return;
        if (!double.IsFinite(orbitAngle) || !double.IsFinite(periodSeconds) || periodSeconds <= 0)
            throw new ArgumentOutOfRangeException(nameof(periodSeconds));
        // North leans toward canonical -X: angle zero is northern midsummer.
        world.OrbitalSeasonPhase = ((orbitAngle / Math.Tau + 0.25) % 1 + 1) % 1;
        world.OrbitalSeasonPeriodSeconds = periodSeconds;
        if (refreshClimate && world.SeasonsEnabled && !world.IsGasGiant) TerrainClassifier.RebuildAll(world);
    }

    public static void SetEnabled(SimulationWorld world, bool enabled)
    {
        ArgumentNullException.ThrowIfNull(world);
        if (world.IsRingHabitat || world.Body is WorldBody.Nexus)
        {
            enabled = false;
        }
        if (world.SeasonsEnabled == enabled)
        {
            return;
        }

        world.EnableGradualClimateBiomes();
        world.SeasonsEnabled = enabled;
        if(!world.IsGasGiant)TerrainClassifier.RebuildAll(world);
    }

    public static Season GetSeason(SimulationWorld world, GridPosition position)
    {
        ArgumentNullException.ThrowIfNull(world);
        if (!world.Contains(position))
        {
            throw new ArgumentOutOfRangeException(nameof(position));
        }

        var signedLatitude = GetSignedLatitude(world, position);
        if (!world.SeasonsEnabled || Math.Abs(signedLatitude) <= EquatorialBand)
        {
            return Season.PermanentSummer;
        }

        var phase = GetCyclePhase(world);
        if (signedLatitude < 0)
        {
            phase = (phase + 0.5f) % 1f;
        }

        return phase switch
        {
            < 0.125f or >= 0.875f => Season.Spring,
            < 0.375f => Season.Summer,
            < 0.625f => Season.Fall,
            _ => Season.Winter,
        };
    }

    /// <summary>Returns the signed temperature contribution from the current season.</summary>
    public static float GetTemperatureChange(SimulationWorld world, GridPosition position)
    {
        ArgumentNullException.ThrowIfNull(world);
        if (!world.Contains(position))
        {
            throw new ArgumentOutOfRangeException(nameof(position));
        }

        return GetTemperatureOffset(world, GetSignedLatitude(world, position));
    }

    /// <summary>Moisture is intentionally not changed by the simple seasonal model.</summary>
    public static float GetMoistureChange(SimulationWorld world, GridPosition position)
    {
        ArgumentNullException.ThrowIfNull(world);
        if (!world.Contains(position))
        {
            throw new ArgumentOutOfRangeException(nameof(position));
        }

        return 0;
    }

    internal static float GetTemperatureOffset(SimulationWorld world, float signedLatitude)
    {
        var hemisphere = signedLatitude >= 0 ? 1f : -1f;
        return MathF.Sin(GetCyclePhase(world) * MathF.Tau) * hemisphere *
            GetSummerTemperatureOffset(world,signedLatitude);
    }

    internal static float GetSummerTemperatureOffset(SimulationWorld world, float signedLatitude)
    {
        if (world.IsGasGiant || !world.SeasonsEnabled || world.UniformClimateTemperature is not null) return 0;
        var distanceFromEquatorialBand = Math.Max(0, Math.Abs(signedLatitude) - EquatorialBand);
        var influence = distanceFromEquatorialBand / (1 - EquatorialBand);
        influence = influence * influence * (3 - 2 * influence);
        return influence * PolarTemperatureAmplitude;
    }

    internal static void Advance(SimulationWorld world)
    {
        if (!world.SeasonsEnabled)
        {
            return;
        }

        world.SeasonTick++;
        if (world.OrbitalSeasonPhase is { } phase)
            world.OrbitalSeasonPhase = (phase + 1 / (world.OrbitalSeasonPeriodSeconds * SimulationWorld.TicksPerSecond)) % 1;
        if(world.IsGasGiant)return;
        // Inner orbits have shorter seasons, so do not let the old one-minute
        // refresh interval lag behind an entire season. Keep the staged rebuild.
        var refreshTicks = world.OrbitalSeasonPhase is not null
            ? Math.Min(ClimateRefreshTicks, Math.Max(3 * SimulationWorld.TicksPerSecond,
                (int)(world.OrbitalSeasonPeriodSeconds * SimulationWorld.TicksPerSecond / 24)))
            : ClimateRefreshTicks;
        if (world.SeasonTick < refreshTicks)
        {
            return;
        }

        // Keep the stages far enough apart to land on separate rendered frames at
        // high simulation rates, while completing the transition in two seconds.
        switch (world.SeasonTick % refreshTicks)
        {
            case 0:
                ClimateSystem.RebuildTemperature(world);
                break;
            case ClimateRefreshStageSpacingTicks:
                TerrainClassifier.RebuildLandformsFromCurrentTemperature(world);
                break;
            case 2 * ClimateRefreshStageSpacingTicks:
                ClimateSystem.RebuildBiomesFromCurrentMoisture(world);
                break;
        }
    }

    private static float GetCyclePhase(SimulationWorld world) =>
        (float)(world.OrbitalSeasonPhase is { } phase
            ? phase : (world.SeasonTick % TicksPerYear) / (double)TicksPerYear);

    internal static float GetSignedLatitude(SimulationWorld world, GridPosition position)
    {
        if (world.Body != WorldBody.Planetoid) return 1 - (position.Y + 0.5f) / world.Height * 2;
        var size = PlanetoidLayout.FaceSize(world.Width);
        var face = PlanetoidLayout.FaceAt(position.X, position.Y, size);
        var north = PlanetoidLayout.Direction(position.X + 0.5f, position.Y + 0.5f, size, face).Y;
        return MathF.Asin(Math.Clamp(north, -1f, 1f)) * (2 / MathF.PI);
    }
}
