namespace Newt.Simulation;

public sealed partial class SimulationWorld
{
    /// <summary>The surface-free gas world below this separate engineered habitat.</summary>
    public SimulationWorld? GasGiantHost { get; internal set; }
    public FloatingPlatformLayout? FloatingPlatforms { get; internal set; }
    public bool IsAtmosphericTile(GridPosition tile)=>IsGasGiant || FloatingPlatforms is {} platforms && !platforms.Contains(tile);
}

public static partial class WorldGenerator
{
    private static SimulationWorld GenerateGasGiantPlatforms(WorldGenerationOptions options,Action<WorldGenerationProgress>? progress=null)
    {
        if(options.PlatformMapType is not (WorldMapType.Continents or WorldMapType.Archipelago or WorldMapType.Pangaea or WorldMapType.Marble))
            throw new ArgumentException("Floating platforms require a procedural terrain map.",nameof(options));
        var host=GenerateGasGiant(options with{GasGiantPlatforms=false});
        var temperature=AtmosphereSettings.WarmedTemperature(options.Temperature,options.Atmosphere,options.OrbitalColdLevels);
        var settings=(options.PlatformSettings?.ToArray()??Enumerable.Repeat(new FloatingPlatformSettings(options.PlatformMapType,options.Moisture),FloatingPlatformLayout.CountForSeed(options.Seed)).ToArray())
            .Select(choice=>choice with{Moisture=SimulationWorld.AllowedMoisture(choice.Moisture,
                choice.Temperature is {} local?AtmosphereSettings.WarmedTemperature(local,options.Atmosphere):temperature)}).ToArray();
        progress?.Invoke(new(.08f,"Arranging platforms and bridges"));
        var layout=new FloatingPlatformLayout(options.Preset.Width,options.Preset.Height,options.Seed,options.PlatformMapType,settings);
        settings=layout.Settings.ToArray();
        var wet=settings.Any(choice=>choice.Moisture is not WorldMoisture.None) && AtmosphereSettings.HasLiquidWater(options.Atmosphere);
        var habitat=new SimulationWorld(options.Preset.Width,options.Preset.Height,Terrain.Plains,options.Seed)
        {
            GasGiantHost=host,FloatingPlatforms=layout,Body=WorldBody.Planetoid,SeasonsEnabled=false,
            Atmosphere=options.Atmosphere,Shielding=options.Shielding,ExternalMagneticShielding=options.ExternalShielding,
            StellarRadiation=options.StellarSpectrum??RadiationSpectrum.Solar(options.StellarExposure),
            LifeLevel=options.LifeLevel,MoistureLevel=wet?WorldMoisture.Normal:WorldMoisture.None,
            HasOceans=wet,SeaLevel=0,NaturalSpringsEnabled=wet,
            StoneColor=options.StoneColor??StonePalettes.FromSeed(options.Seed),
            AtmosphereColor=options.AtmosphereColor??host.AtmosphereColor,
            GlobalTemperatureOffset=options.UniformClimate?0:WorldTemperatureSettings.Offset(options.Temperature),
        };
        if(options.UniformClimate)habitat.UniformClimateTemperature=WorldTemperatureSettings.Uniform(options.Temperature);
        habitat.SetMixedStoneSeed(options.MixedStoneSeed??0);
        var span=(int)MathF.Ceiling(layout.PlatformRadius*2)+4;
        var sources=new SimulationWorld[settings.Length];
        for(var platform=0;platform<settings.Length;platform++)
        {
            progress?.Invoke(new(.12f+.56f*platform/settings.Length,$"Generating platform {platform+1} / {settings.Length}"));
            var choice=settings[platform];
            sources[platform]=Generate(options with{Preset=new("Platform",span,span),MapType=choice.MapType,Shape=WorldMapShape.Board,
                Seed=options.Seed^((ulong)(platform+1)*0x9E3779B97F4A7C15UL),Moisture=choice.Moisture,
                Temperature=choice.Temperature??options.Temperature,UniformClimate=choice.Temperature is not null || options.UniformClimate,
                OrbitalColdLevels=choice.Temperature is null?options.OrbitalColdLevels:0,
                GasGiantPlatforms=false,ArtificialStar=false,PlatformSettings=null});
        }
        for(var y=0;y<habitat.Height;y++)for(var x=0;x<habitat.Width;x++)
        {
            if(x==0 && y%32==0)progress?.Invoke(new(.7f+.08f*y/habitat.Height,"Fitting terrain to platforms"));
            var tile=new GridPosition(x,y);
            if(habitat.FloatingPlatforms.IsBridge(tile))habitat.SetStructuralTerrain(tile,Terrain.Plains,FloatingPlatformLayout.BridgeDeckElevation);
            else if(layout.Contains(tile))
            {
                var platform=layout.PlatformIndex(tile);var source=sources[platform];
                habitat.SetElevation(tile,source.GetElevation(layout.SourcePosition(tile,platform,span))-source.SeaLevel);
            }
        }
        progress?.Invoke(new(.8f,"Blending bridges and building walls"));
        layout.BlendBridgeApproaches(habitat);
        progress?.Invoke(new(.84f,"Building platform climates"));
        TerrainClassifier.ApplyMegaWalls(habitat);SelectOceanSeeds(habitat,true);TerrainClassifier.RebuildAll(habitat);
        progress?.Invoke(new(.9f,"Creating springs and rivers"));
        if(wet)StartNaturalSprings(habitat,options.Seed);
        for(var i=habitat.CritterCount-1;i>=0;i--)
        {
            var critter=habitat.GetCritter(i);
            if(!NexusLayout.Contains(habitat,critter.Position) || habitat.GetTerrain(critter.Position) is Terrain.MegaWall)
                habitat.RemoveCritterAt(critter.Position);
        }
        progress?.Invoke(new(.97f,"Finishing habitats"));
        habitat.InitializeFullTileNutrition();
        if(habitat.LifeLevel is not LifeLevel.Sterile)habitat.EnablePlanktonRecovery();
        return habitat;
    }
}
