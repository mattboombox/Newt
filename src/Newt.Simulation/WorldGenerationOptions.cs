namespace Newt.Simulation;

/// <summary>Inputs required to reproduce a generated world.</summary>
public readonly record struct WorldGenerationOptions(
    WorldPreset Preset,
    ulong Seed,
    double LandFraction = 0.38,
    WorldMapType MapType = WorldMapType.Continents,
    WorldMapShape? Shape = null,
    bool SeasonsEnabled = true,
    TemperatureBand Temperature = TemperatureBand.Temperate,
    bool UniformClimate = false,
    AtmosphereKind Atmosphere = AtmosphereKind.Normal,
    MagneticShielding Shielding = MagneticShielding.Strong,
    int StellarExposure = 40,
    LifeLevel LifeLevel = LifeLevel.Complex,
    StonePalette? StoneColor = null,
    ulong? MixedStoneSeed = null,
    WorldMoisture Moisture = WorldMoisture.Normal,
    int OrbitalColdLevels = 0,
    StonePalette? AtmosphereColor = null,
    RadiationSpectrum? StellarSpectrum = null,
    MagneticShielding ExternalShielding = MagneticShielding.None,
    bool ArtificialStar = false,
    int ArtificialStarHeat = 1,
    bool GasGiantPlatforms = false,
    WorldMapType PlatformMapType = WorldMapType.Continents,
    IReadOnlyList<FloatingPlatformSettings>? PlatformSettings = null);
