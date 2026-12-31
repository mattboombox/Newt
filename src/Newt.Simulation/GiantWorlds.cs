namespace Newt.Simulation;

public sealed partial class SimulationWorld
{
    // Thick solid worlds and surface-free giants share the cloud renderer.
    public WorldMapType? GiantType=>IsGiant?WorldGenerator.GiantTypeForTemperature(EffectiveTemperature):null;
    public bool IsGiant=>Atmosphere is AtmosphereKind.Thick;
    public int OrbitalColdLevels { get; internal set; }
    public bool HasArtificialStar { get; internal set; }
    public int ArtificialStarHeat { get; internal set; }=1;
    public TemperatureBand EffectiveTemperature=>AtmosphereSettings.WarmedTemperature(ConfiguredTemperature,Atmosphere,OrbitalColdLevels,HasArtificialStar?ArtificialStarHeat:0);
    public void SetOrbitalColdLevels(int levels)
    {
        if(IsShellWorld)levels=0;
        ArgumentOutOfRangeException.ThrowIfNegative(levels);
        if(OrbitalColdLevels==levels)return;
        OrbitalColdLevels=levels;
        if(IsGasGiant){TerrainGeometryChanged?.Invoke(null);return;}
        EnableGradualClimateBiomes();
        TerrainClassifier.RebuildAll(this);
        RecalculateClimateGlaciers();
        TerrainGeometryChanged?.Invoke(null);
    }
    public bool HasMoltenSurface=>!IsGasGiant && EffectiveTemperature is TemperatureBand.Infernal;
    public const float LavaLevel=0f;
    public bool IsMoltenTile(GridPosition tile)=>HasMoltenSurface && GetTerrain(tile) is not Terrain.MegaWall && GetElevation(tile)<LavaLevel;
    internal float AtmosphereTemperatureOffset=>UniformClimateTemperature is null
        ?WorldTemperatureSettings.Offset(EffectiveTemperature)-WorldTemperatureSettings.Offset(ConfiguredTemperature)
        :WorldTemperatureSettings.Uniform(EffectiveTemperature)-WorldTemperatureSettings.Uniform(ConfiguredTemperature);
}

public static partial class WorldGenerator
{
    public static WorldMapType GiantTypeForTemperature(TemperatureBand temperature)=>
        temperature is TemperatureBand.Cold or TemperatureBand.Freezing or TemperatureBand.Subzero
            ?WorldMapType.IceGiant:WorldMapType.GasGiant;
    public static bool IsGiantType(WorldMapType type)=>type is WorldMapType.GasGiant or WorldMapType.IceGiant;
}
