namespace Newt.Simulation;

public enum WorldMoisture { None, Low, Normal, High, VeryLow }

public static class WorldMoistureSettings
{
    // Keep persisted enum identities; use climate order when cycling or stepping.
    public static readonly WorldMoisture[] Levels=[WorldMoisture.None,WorldMoisture.VeryLow,WorldMoisture.Low,WorldMoisture.Normal,WorldMoisture.High];
    public static WorldMoisture Step(WorldMoisture level,int change,bool wrap=false)
    {
        var index=Array.IndexOf(Levels,level);
        if(index<0)throw new ArgumentOutOfRangeException(nameof(level));
        var next=(long)index+change;
        return Levels[wrap?(int)((next%Levels.Length+Levels.Length)%Levels.Length):(int)Math.Clamp(next,0,Levels.Length-1)];
    }
    public static string Name(WorldMoisture level)=>level is WorldMoisture.VeryLow?"Very Low":level.ToString();
}

public sealed partial class SimulationWorld
{
    private WorldMoisture _moistureLevel=WorldMoisture.Normal;
    public WorldMoisture MoistureLevel {get=>IsGasGiant?WorldMoisture.None:_moistureLevel;internal set=>_moistureLevel=IsGasGiant?WorldMoisture.None:value;}
    internal static WorldMoisture AllowedMoisture(WorldMoisture level, TemperatureBand temperature) =>
        temperature is TemperatureBand.Infernal?WorldMoisture.None:
        temperature is TemperatureBand.Scorching && level is WorldMoisture.Normal or WorldMoisture.High?WorldMoisture.Low:level;
    internal static float MoistureSeaLevel(WorldMoisture level) => level switch
    {
        WorldMoisture.None => -1f, WorldMoisture.VeryLow => -0.7f, WorldMoisture.Low => TerrainClassifier.TrenchElevationThreshold,
        WorldMoisture.High => 0.18f, _ => 0f,
    };
    internal int NaturalRiverBudget => HasMoltenSurface || !NaturalSpringsEnabled || !AtmosphereSettings.HasNaturalRivers(Atmosphere) ? 0 :
        (int)(WorldGenerator.GetNaturalSpringTargetCount(Width,Height) * (MoistureLevel switch
        { WorldMoisture.None => 0f, WorldMoisture.VeryLow => 0.1f, WorldMoisture.Low => 0.33f, WorldMoisture.High => 1.5f, _ => 1f }) /
        (Atmosphere is AtmosphereKind.Thin ? 3 : 1));
    public void SetMoistureLevel(WorldMoisture level)
    {
        if(IsGasGiant)return;
        if(!Enum.IsDefined(level))throw new ArgumentOutOfRangeException(nameof(level));
        level=AllowedMoisture(level,EffectiveTemperature);
        if(MoistureLevel==level && !HasMoltenSurface)return;
        var previousLife=LifeLevel;
        MoistureLevel=level;
        if(level is WorldMoisture.None && previousLife is LifeLevel.Complex)
            LifeSystem.SetLevel(this,LifeLevel.Simple,seedPlankton:false);
        EnableGradualClimateBiomes();
        SeaLevel=MoistureSeaLevel(level);
        HasOceans=level is not WorldMoisture.None && AtmosphereSettings.HasLiquidWater(Atmosphere);
        NaturalSpringsEnabled=level is not WorldMoisture.None && !HasMoltenSurface && AtmosphereSettings.HasNaturalRivers(Atmosphere);
        if(HasMoltenSurface || level is WorldMoisture.None)
        {
            RemoveSpringSources(SpringSources.Select(source=>source.Position).ToHashSet());
            ClearFreshwater();
        }
        TerrainClassifier.RebuildLandforms(this);
        Hydrology.RebuildFreshwater(this,gradual:true);
        WorldGenerator.ReconcileNaturalSprings(this);
        RecalculateClimateGlaciers();
    }
}
