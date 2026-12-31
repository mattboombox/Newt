namespace Newt.Simulation;

public enum AtmosphereKind : byte { Normal, Thin, None, Trace, Thick }

public static class AtmosphereSettings
{
    public static readonly AtmosphereKind[] Levels=[AtmosphereKind.None,AtmosphereKind.Trace,AtmosphereKind.Thin,AtmosphereKind.Normal,AtmosphereKind.Thick];
    public static TemperatureBand WarmedTemperature(TemperatureBand baseline,AtmosphereKind atmosphere,int orbitalColdLevels=0,int artificialHeating=0)
    {
        var levels=WorldTemperatureSettings.Levels;
        var level=Array.IndexOf(levels,baseline);
        // Multiple outer orbits share the Subzero label, but retain their extra cold.
        if(baseline is TemperatureBand.Subzero)level-=Math.Max(0,orbitalColdLevels);
        if(atmosphere is AtmosphereKind.Thick)level++;
        level+=artificialHeating;
        return levels[Math.Clamp(level,0,levels.Length-1)];
    }
    public static LifeLevel AllowedLife(AtmosphereKind atmosphere,LifeLevel requested,WorldMoisture moisture=WorldMoisture.Normal)=>
        (atmosphere is AtmosphereKind.Thick || moisture is WorldMoisture.None) && requested is LifeLevel.Complex?LifeLevel.Simple:requested;
    public static bool HasLiquidWater(AtmosphereKind atmosphere) => atmosphere is AtmosphereKind.Normal or AtmosphereKind.Thin or AtmosphereKind.Thick;
    public static bool HasNaturalRivers(AtmosphereKind atmosphere) => HasLiquidWater(atmosphere);
    public static float SkyStrength(AtmosphereKind atmosphere) => atmosphere switch
    { AtmosphereKind.None=>0,AtmosphereKind.Trace=>0.1f,AtmosphereKind.Thin=>0.3f,_=>1 };
}
