namespace Newt.Simulation;

public enum AtmosphereKind : byte { Normal, Thin, None, Trace }

public static class AtmosphereSettings
{
    public static bool HasLiquidWater(AtmosphereKind atmosphere) => atmosphere is AtmosphereKind.Normal or AtmosphereKind.Thin;
    public static bool HasNaturalRivers(AtmosphereKind atmosphere) => HasLiquidWater(atmosphere);
    public static float SkyStrength(AtmosphereKind atmosphere) => atmosphere switch
    { AtmosphereKind.None=>0,AtmosphereKind.Trace=>0.1f,AtmosphereKind.Thin=>0.3f,_=>1 };
}
