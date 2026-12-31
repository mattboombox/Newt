namespace Newt.Simulation;

public sealed partial class SimulationWorld
{
    public void SetStoneColor(StonePalette palette)
    {
        if(!Enum.IsDefined(palette))throw new ArgumentOutOfRangeException(nameof(palette));
        palette=StonePalettes.Normalize(palette);
        if(StoneColor==palette)return;
        StoneColor=palette;TerrainGeometryChanged?.Invoke(null);
    }

    /// <summary>Apply environmental edits without replacing terrain, residents or buildings.</summary>
    public void ApplyEnvironmentSettings(WorldGenerationOptions options)
    {
        if(options.ArtificialStarHeat is <1 or >4)throw new ArgumentOutOfRangeException(nameof(options));
        if(!Enum.IsDefined(options.Temperature)||!Enum.IsDefined(options.Atmosphere)||
            !Enum.IsDefined(options.Shielding)||!Enum.IsDefined(options.LifeLevel))throw new ArgumentOutOfRangeException(nameof(options));
        ArgumentOutOfRangeException.ThrowIfNegative(options.OrbitalColdLevels);
        ArgumentOutOfRangeException.ThrowIfNegative(options.StellarExposure);
        if(IsShellWorld)options=options with{OrbitalColdLevels=0};
        SetExternalMagneticShielding(options.ExternalShielding);
        if(options.AtmosphereColor is {} atmospherePalette)SetAtmosphereColor(atmospherePalette);
        if(IsGasGiant)
        {
            HasArtificialStar=options.ArtificialStar;
            ArtificialStarHeat=options.ArtificialStarHeat;
            if(options.StoneColor is {} gasPalette)SetStoneColor(gasPalette);
            GlobalTemperatureOffset=WorldTemperatureSettings.Offset(options.Temperature);
            OrbitalColdLevels=options.OrbitalColdLevels;SeasonsEnabled=options.SeasonsEnabled;
            ConfigureRadiation(options.StellarSpectrum??RadiationSpectrum.Solar(options.StellarExposure),(MagneticShielding)Math.Clamp(2+TerraformNet(1),0,2));
            TerrainGeometryChanged?.Invoke(null);
            return;
        }
        if(options.MixedStoneSeed is {} mixedSeed)SetMixedStoneSeed(mixedSeed);
        if(options.StoneColor is {} palette)SetStoneColor(palette);
        var previousLife=LifeLevel;var previousAtmosphere=Atmosphere;
        ArgumentOutOfRangeException.ThrowIfNegative(options.OrbitalColdLevels);
        var coldChanged=OrbitalColdLevels!=options.OrbitalColdLevels;
        OrbitalColdLevels=options.OrbitalColdLevels;
        var uniform=options.UniformClimate && (IsRingHabitat || IsShellWorld || Body is WorldBody.Nexus);
        var artificialStar=options.ArtificialStar && !IsShellWorld && options.Shape is WorldMapShape.Planetoid or WorldMapShape.Board;
        var climateChanged=coldChanged || artificialStar!=HasArtificialStar || artificialStar && ArtificialStarHeat!=options.ArtificialStarHeat || uniform!=(UniformClimateTemperature is not null) || ConfiguredTemperature!=options.Temperature;
        HasArtificialStar=artificialStar;
        ArtificialStarHeat=options.ArtificialStarHeat;
        if(climateChanged)
        {
            var previous=ConfiguredTemperature;
            UniformClimateTemperature=uniform?WorldTemperatureSettings.Uniform(options.Temperature):null;
            GlobalTemperatureOffset=uniform?0:WorldTemperatureSettings.Offset(options.Temperature);
            NotifyTerraformTemperatureChange(previous);
        }
        var seasons=options.SeasonsEnabled && !IsRingHabitat && !IsShellWorld && Body is not WorldBody.Nexus;
        climateChanged|=seasons!=SeasonsEnabled;SeasonsEnabled=seasons;
        SetMoistureLevel(AllowedMoisture(options.Moisture,AtmosphereSettings.WarmedTemperature(options.Temperature,options.Atmosphere,options.OrbitalColdLevels,HasArtificialStar?ArtificialStarHeat:0)));
        if(Atmosphere!=options.Atmosphere)SetAtmosphere(options.Atmosphere);
        if(Shielding!=options.Shielding)
        {
            if(_terraformBases[1] is {} baseline)
                _terraformBases[1]=Math.Clamp(baseline+(int)options.Shielding-(int)Shielding,0,2);
            ConfigureRadiation(StellarRadiation,options.Shielding);
        }
        if(options.LifeLevel!=previousLife && (Atmosphere==previousAtmosphere || AtmosphereSettings.HasLiquidWater(Atmosphere)))
            LifeSystem.SetLevel(this,options.LifeLevel);
        if(climateChanged)
        {
            EnableGradualClimateBiomes();TerrainClassifier.RebuildAll(this);
            WorldGenerator.ReconcileNaturalSprings(this);RecalculateClimateGlaciers();
        }
    }
}
