namespace Newt.Simulation;

public static partial class WorldGenerator
{
    private static SimulationWorld GenerateGasGiant(WorldGenerationOptions options)
    {
        var preset=options.Preset==WorldPreset.PlanetoidHuge?WorldPreset.PlanetoidHuge:WorldPreset.PlanetoidLarge;
        var effective=AtmosphereSettings.WarmedTemperature(options.Temperature,AtmosphereKind.Thick,options.OrbitalColdLevels,options.ArtificialStar?options.ArtificialStarHeat:0);
        var color=GasGiantPalette(options.Seed,effective);
        return new SimulationWorld(preset.Width,preset.Height,Terrain.Atmosphere,options.Seed,surfaceFree:true)
        {
            Body=WorldBody.Planetoid,HasOceans=false,NaturalSpringsEnabled=false,HasArtificialStar=options.ArtificialStar,ArtificialStarHeat=options.ArtificialStarHeat,
            Atmosphere=AtmosphereKind.Thick,Shielding=MagneticShielding.Strong,ExternalMagneticShielding=options.ExternalShielding,LifeLevel=LifeLevel.Sterile,
            SeasonsEnabled=options.SeasonsEnabled,GlobalTemperatureOffset=WorldTemperatureSettings.Offset(options.Temperature),
            OrbitalColdLevels=options.OrbitalColdLevels,MoistureLevel=WorldMoisture.None,
            StoneColor=options.StoneColor??StonePalettes.FromSeed(options.Seed),AtmosphereColor=options.AtmosphereColor??color,StellarRadiation=options.StellarSpectrum??RadiationSpectrum.Solar(options.StellarExposure),
        };
    }
    public static StonePalette GasGiantPalette(ulong seed,TemperatureBand temperature)
    {
        StonePalette[] colors=temperature is TemperatureBand.Subzero or TemperatureBand.Freezing or TemperatureBand.Cold
            ?[StonePalette.BlueGreen,StonePalette.BlueGray,StonePalette.MossGreen,StonePalette.LavenderGray,StonePalette.Slate]
            :[StonePalette.Cream,StonePalette.BuffSandstone,StonePalette.RustRed,StonePalette.OchreGold,StonePalette.DustyPink,StonePalette.Burgundy];
        return colors[seed%(ulong)colors.Length];
    }

}
