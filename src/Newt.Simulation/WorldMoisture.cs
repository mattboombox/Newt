namespace Newt.Simulation;

public enum WorldMoisture { None, Low, Normal, High }

public sealed partial class SimulationWorld
{
    public WorldMoisture MoistureLevel { get; internal set; } = WorldMoisture.Normal;
    internal static WorldMoisture AllowedMoisture(WorldMoisture level, TemperatureBand temperature) =>
        temperature is TemperatureBand.Scorching && level > WorldMoisture.Low ? WorldMoisture.Low : level;
    internal static float MoistureSeaLevel(WorldMoisture level) => level switch
    {
        WorldMoisture.None => -1f, WorldMoisture.Low => TerrainClassifier.TrenchElevationThreshold,
        WorldMoisture.High => 0.18f, _ => 0f,
    };
    internal int NaturalRiverBudget => !NaturalSpringsEnabled || !AtmosphereSettings.HasNaturalRivers(Atmosphere) ? 0 :
        (int)(WorldGenerator.GetNaturalSpringTargetCount(Width,Height) * (MoistureLevel switch
        { WorldMoisture.None => 0f, WorldMoisture.Low => 0.33f, WorldMoisture.High => 1.5f, _ => 1f }) /
        (Atmosphere is AtmosphereKind.Thin ? 3 : 1));
    public void SetMoistureLevel(WorldMoisture level)
    {
        if(!Enum.IsDefined(level))throw new ArgumentOutOfRangeException(nameof(level));
        level=AllowedMoisture(level,ConfiguredTemperature);
        if(MoistureLevel==level)return;
        MoistureLevel=level;
        EnableGradualClimateBiomes();
        SeaLevel=MoistureSeaLevel(level);
        HasOceans=level is not WorldMoisture.None && AtmosphereSettings.HasLiquidWater(Atmosphere);
        TerrainClassifier.RebuildLandforms(this);
        Hydrology.RebuildFreshwater(this,gradual:true);
        WorldGenerator.ReconcileNaturalSprings(this);
        RecalculateClimateGlaciers();
    }
}
