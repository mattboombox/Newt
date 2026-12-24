namespace Newt.Simulation.Tests;

public sealed class GiantWorldTests
{
    [Theory]
    [InlineData(LifeLevel.Sterile,LifeLevel.Sterile)]
    [InlineData(LifeLevel.Simple,LifeLevel.Simple)]
    [InlineData(LifeLevel.Complex,LifeLevel.Simple)]
    public void ThickAtmosphereAllowsSterileOrSimpleButNoLivingLandBiomes(LifeLevel requested,LifeLevel expected)
    {
        var world=WorldGenerator.Generate(new(new WorldPreset("Test",96,64),42,
            MapType:WorldMapType.Marble,Temperature:TemperatureBand.Cold,Atmosphere:AtmosphereKind.Thick,LifeLevel:requested));
        Assert.Equal(expected,world.LifeLevel);
        ClimateSystem.RebuildMoistureAndBiomes(world);
        for(var y=0;y<world.Height;y++)for(var x=0;x<world.Width;x++)
        {
            var tile=new GridPosition(x,y);
            if(world.GetSurfaceWater(tile) is SurfaceWaterKind.None)
                Assert.Contains(world.GetBiome(tile), new[] { Biome.None, Biome.Desert, Biome.Arctic });
        }
        if(expected is LifeLevel.Sterile)Assert.Equal(0,world.CritterCount);
    }
    [Fact]
    public void ThickeningCapsLifeAndRemovingCloudsDoesNotAutomaticallyRestoreComplexLife()
    {
        var world=WorldGenerator.Generate(new(new WorldPreset("Test",96,64),42,MapType:WorldMapType.Marble));
        Assert.Equal(LifeLevel.Complex,world.LifeLevel);
        Assert.True(world.TrySpawnCritter(CritterSpecies.Custodian,new(20,20)));
        var count=world.CritterCount;
        world.SetAtmosphere(AtmosphereKind.Thick);
        Assert.Equal(LifeLevel.Simple,world.LifeLevel);Assert.True(world.CritterCount>=count);
        Assert.Contains(Enumerable.Range(0,world.CritterCount).Select(world.GetCritter),critter=>critter.Species is CritterSpecies.Custodian);
        LifeSystem.SetLevel(world,LifeLevel.Complex);Assert.Equal(LifeLevel.Simple,world.LifeLevel);
        Assert.False(world.TryPlaceTerraformBuilding(new(20,20),TerraformBuildingKind.Terraformer));
        world.SetAtmosphere(AtmosphereKind.Normal);Assert.Equal(LifeLevel.Simple,world.LifeLevel);
        LifeSystem.SetLevel(world,LifeLevel.Complex);Assert.Equal(LifeLevel.Complex,world.LifeLevel);
    }

    [Theory]
    [InlineData(0,TemperatureBand.Freezing)]
    [InlineData(1,TemperatureBand.Subzero)]
    [InlineData(2,TemperatureBand.Subzero)]
    [InlineData(3,TemperatureBand.Subzero)]
    public void DistantSubzeroWorldRetainsItsExtraCold(int coldLevels,TemperatureBand expected)
    {
        var options=new WorldGenerationOptions(new WorldPreset("Test",96,64),42,MapType:WorldMapType.Marble,
            Temperature:TemperatureBand.Subzero,Atmosphere:AtmosphereKind.Thick,LifeLevel:LifeLevel.Sterile,OrbitalColdLevels:coldLevels);
        var world=WorldGenerator.Generate(options);
        Assert.Equal(expected,world.EffectiveTemperature);
        world.SetAtmosphere(AtmosphereKind.Normal);world.SetAtmosphere(AtmosphereKind.Thick);
        Assert.Equal(expected,world.EffectiveTemperature);
        if(coldLevels>0)
        {
            for(var y=0;y<world.Height;y++)for(var x=0;x<world.Width;x++)
                Assert.True(world.GetTemperature(new(x,y))<ClimateSystem.FreezingThreshold);
        }
        world.ApplyEnvironmentSettings(options with{StoneColor=StonePalette.Cream});
        Assert.Equal(coldLevels,world.OrbitalColdLevels);Assert.Equal(expected,world.EffectiveTemperature);
        world.SetOrbitalColdLevels(0);
        Assert.Equal(TemperatureBand.Freezing,world.EffectiveTemperature);
    }

    [Theory]
    [InlineData(TemperatureBand.Subzero,TemperatureBand.Freezing)]
    [InlineData(TemperatureBand.Freezing,TemperatureBand.Cold)]
    [InlineData(TemperatureBand.Cold,TemperatureBand.Temperate)]
    [InlineData(TemperatureBand.Temperate,TemperatureBand.Hot)]
    [InlineData(TemperatureBand.Hot,TemperatureBand.Scorching)]
    [InlineData(TemperatureBand.Scorching,TemperatureBand.Infernal)]
    [InlineData(TemperatureBand.Infernal,TemperatureBand.Infernal)]
    public void ThickAirWarmsExactlyOneLevelWithoutStacking(TemperatureBand baseline,TemperatureBand warmed)
    {
        var world=WorldGenerator.Generate(new(new WorldPreset("Test",96,64),42,
            MapType:WorldMapType.Marble,Temperature:baseline,Atmosphere:AtmosphereKind.Thick,LifeLevel:LifeLevel.Sterile));
        Assert.Equal(baseline,world.ConfiguredTemperature);Assert.Equal(warmed,world.EffectiveTemperature);
        var offset=world.GlobalTemperatureOffset;
        for(var pass=0;pass<3;pass++)
        {
            world.SetAtmosphere(AtmosphereKind.Normal);
            Assert.Equal(baseline,world.EffectiveTemperature);
            world.SetAtmosphere(AtmosphereKind.Thick);
            Assert.Equal(warmed,world.EffectiveTemperature);Assert.Equal(offset,world.GlobalTemperatureOffset);
        }
    }
    [Fact]
    public void ThickWorldKeepsMarbleReliefAndIndependentLifeSettings()
    {
        var options=new WorldGenerationOptions(new WorldPreset("Test",96,64),42,MapType:WorldMapType.Marble,
            Temperature:TemperatureBand.Cold,Atmosphere:AtmosphereKind.Thick,LifeLevel:LifeLevel.Simple);
        var world=WorldGenerator.Generate(options);
        Assert.Equal(96,world.Width);Assert.Equal(LifeLevel.Simple,world.LifeLevel);
        Assert.True(world.NaturalSpringsEnabled);
        var heights=Enumerable.Range(0,world.Width*world.Height).Select(i=>world.GetElevation(new(i%world.Width,i/world.Width))).ToArray();
        Assert.True(heights.Max()-heights.Min()>0.15f);
        world.SetAtmosphere(AtmosphereKind.Normal);
        Assert.False(world.IsGiant);Assert.Equal(LifeLevel.Simple,world.LifeLevel);
        Assert.Equal(heights,Enumerable.Range(0,world.Width*world.Height).Select(i=>world.GetElevation(new(i%world.Width,i/world.Width))).ToArray());
    }
    [Fact]
    public void ThickAtmospherePreservesBuildingsAndCritters()
    {
        var world=new SimulationWorld(12,8,Terrain.Plains,42);
        Assert.True(world.TryPlaceTeleporter(new(2,2)));
        Assert.True(world.TrySpawnCritter(CritterSpecies.Ape,new(4,4)));
        var count=world.CritterCount;
        world.SetAtmosphere(AtmosphereKind.Thick);world.SetAtmosphere(AtmosphereKind.Normal);
        Assert.True(world.HasTeleporter(new(2,2)));Assert.Equal(count,world.CritterCount);
    }
    [Fact]
    public void HotWorldReachesScorchingWithoutBecomingMoltenWhenAirThickens()
    {
        var world=WorldGenerator.Generate(new(new WorldPreset("Test",96,64),42,MapType:WorldMapType.Marble,
            Temperature:TemperatureBand.Hot,Atmosphere:AtmosphereKind.Normal,LifeLevel:LifeLevel.Sterile));
        var tile=new GridPosition(20,20);
        for(var change=0;change<3;change++)
        {
            world.SetAtmosphere(AtmosphereKind.Thick);
            Assert.Equal(TemperatureBand.Scorching,world.EffectiveTemperature);
            Assert.False(world.HasMoltenSurface);
            Assert.NotEqual(SurfaceCover.Lava,world.GetSurfaceCover(tile));
            Assert.NotEqual(ClimateSystem.LavaTemperature,world.GetTemperature(tile));
            world.SetAtmosphere(AtmosphereKind.Normal);
        }
    }

    [Fact]
    public void ScorchingThickWorldIsMoltenAndCoolingRevealsExistingGround()
    {
        var options=new WorldGenerationOptions(new WorldPreset("Test",96,64),42,MapType:WorldMapType.Marble,
            Temperature:TemperatureBand.Scorching,Atmosphere:AtmosphereKind.Thick,LifeLevel:LifeLevel.Sterile);
        var world=WorldGenerator.Generate(options);
        var tile=Enumerable.Range(0,world.Width*world.Height).Select(i=>new GridPosition(i%world.Width,i/world.Width)).First(world.IsMoltenTile);
        var height=world.GetElevation(tile);
        Assert.True(world.HasMoltenSurface);Assert.Equal(SurfaceCover.Lava,world.GetSurfaceCover(tile));
        Assert.Equal(ClimateSystem.LavaTemperature,world.GetTemperature(tile));
        world.SetAtmosphere(AtmosphereKind.Normal);
        Assert.False(world.HasMoltenSurface);Assert.Equal(SurfaceCover.None,world.GetSurfaceCover(tile));
        Assert.Equal(height,world.GetElevation(tile));
    }
    [Fact]
    public void InfernalLavaFillsBelowItsLevelAndLeavesHighStoneExposed()
    {
        var world=new SimulationWorld(12,8,Terrain.Plains,42){GlobalTemperatureOffset=WorldTemperatureSettings.Offset(TemperatureBand.Infernal)};
        var low=new GridPosition(3,3);var high=new GridPosition(4,3);
        world.SetElevation(low,-0.2f);world.SetElevation(high,0.15f);
        TerrainClassifier.RebuildAll(world);
        Assert.Equal(TemperatureBand.Infernal,world.EffectiveTemperature);
        Assert.Equal(SurfaceCover.Lava,world.GetSurfaceCover(low));
        Assert.Equal(SurfaceCover.None,world.GetSurfaceCover(high));
        Assert.True(world.IsMoltenTile(low));Assert.False(world.IsMoltenTile(high));
        Assert.Equal(-0.2f,world.GetElevation(low));Assert.Equal(0.15f,world.GetElevation(high));
        Assert.Equal(Biome.None,world.GetBiome(high));
    }

    [Fact]
    public void AtmosphereGeneratorCanReachThickAndRemovingItReversesTheChange()
    {
        var world=new SimulationWorld(12,8,Terrain.Plains,42);
        Assert.True(world.TryPlaceTerraformBuilding(new(2,2),TerraformBuildingKind.AtmosphereGenerator));
        Assert.Equal(AtmosphereKind.Thick,world.Atmosphere);
        Assert.False(world.TryPlaceTerraformBuilding(new(3,2),TerraformBuildingKind.AtmosphereGenerator));
        Assert.True(world.RemoveTerraformBuilding(new(2,2)));
        Assert.Equal(AtmosphereKind.Normal,world.Atmosphere);
    }
}
