namespace Newt.Simulation.Tests;

public sealed class ArtificialStarTests
{
    [Theory]
    [InlineData(WorldMapShape.Board)]
    [InlineData(WorldMapShape.Planetoid)]
    public void StarWarmsOneCategoryWithoutChangingBaseAndCanBeRemoved(WorldMapShape shape)
    {
        var preset=shape is WorldMapShape.Planetoid?WorldPreset.PlanetoidSmall:WorldPreset.Micro;
        var options=new WorldGenerationOptions(preset,42,Shape:shape,SeasonsEnabled:false,
            Temperature:TemperatureBand.Cold,LifeLevel:LifeLevel.Sterile);
        var world=WorldGenerator.Generate(options);
        var tile=Enumerable.Range(0,world.Height).SelectMany(y=>Enumerable.Range(0,world.Width)
            .Select(x=>new GridPosition(x,y))).First(t=>world.GetTemperature(t) is >.05f and <.7f && world.GetSurfaceCover(t) is not SurfaceCover.Lava);
        var before=world.GetTemperature(tile);
        world.ApplyEnvironmentSettings(options with{ArtificialStar=true});
        Assert.True(world.HasArtificialStar);
        Assert.Equal(TemperatureBand.Cold,world.ConfiguredTemperature);
        Assert.Equal(TemperatureBand.Temperate,world.EffectiveTemperature);
        Assert.True(world.GetTemperature(tile)>before);
        world.ApplyEnvironmentSettings(options with{ArtificialStar=true});
        Assert.Equal(TemperatureBand.Temperate,world.EffectiveTemperature);
        world.ApplyEnvironmentSettings(options);
        Assert.False(world.HasArtificialStar);
        Assert.Equal(TemperatureBand.Cold,world.EffectiveTemperature);
        Assert.Equal(before,world.GetTemperature(tile),4);
    }

    [Fact]
    public void GeneratedStarStacksWithAtmosphereAndSurvivesClimateRebuild()
    {
        var world=WorldGenerator.Generate(new(WorldPreset.Micro,42,Shape:WorldMapShape.Board,
            Temperature:TemperatureBand.Cold,Atmosphere:AtmosphereKind.Thick,ArtificialStar:true));
        Assert.True(world.HasArtificialStar);
        Assert.Equal(TemperatureBand.Hot,world.EffectiveTemperature);
        ClimateSystem.RebuildTemperature(world);
        Assert.Equal(TemperatureBand.Hot,world.EffectiveTemperature);
    }

    [Fact]
    public void SubzeroHeatingIsOneStepEvenInOuterOrbitsAndCapsAtInfernal()
    {
        Assert.Equal(TemperatureBand.Freezing,AtmosphereSettings.WarmedTemperature(TemperatureBand.Subzero,AtmosphereKind.Normal,2,1));
        Assert.Equal(TemperatureBand.Freezing,AtmosphereSettings.WarmedTemperature(TemperatureBand.Subzero,AtmosphereKind.Normal,0,1));
        Assert.Equal(TemperatureBand.Infernal,AtmosphereSettings.WarmedTemperature(TemperatureBand.Infernal,AtmosphereKind.Thick,0,1));
    }

    [Theory]
    [InlineData(1,TemperatureBand.Freezing)]
    [InlineData(2,TemperatureBand.Cold)]
    [InlineData(3,TemperatureBand.Temperate)]
    [InlineData(4,TemperatureBand.Hot)]
    public void StarHeatLevelsWarmAndCanBeEditedWithoutChangingTheBase(int heat,TemperatureBand expected)
    {
        var options=new WorldGenerationOptions(WorldPreset.Micro,42,Shape:WorldMapShape.Board,
            Temperature:TemperatureBand.Subzero,OrbitalColdLevels:100,ArtificialStar:true,ArtificialStarHeat:heat);
        var world=WorldGenerator.Generate(options);
        Assert.Equal(expected,world.EffectiveTemperature);
        Assert.Equal(heat,world.ArtificialStarHeat);
        world.ApplyEnvironmentSettings(options with{ArtificialStarHeat=1});
        Assert.Equal(TemperatureBand.Freezing,world.EffectiveTemperature);
        Assert.Equal(TemperatureBand.Subzero,world.ConfiguredTemperature);
    }

    [Fact]
    public void EngineeredHabitatCannotAcquireAnOrbitingStar()
    {
        var world=WorldGenerator.Generate(new(WorldPreset.Ring,42,Shape:WorldMapShape.RingWorld,ArtificialStar:true));
        Assert.False(world.HasArtificialStar);
    }

    [Fact]
    public void GasGiantStarDoesNotAllocateTerrain()
    {
        var world=WorldGenerator.Generate(new(WorldPreset.PlanetoidLarge,42,Shape:WorldMapShape.Planetoid,
            MapType:WorldMapType.IceGiant,Temperature:TemperatureBand.Cold,ArtificialStar:true));
        Assert.True(world.IsGasGiant);
        Assert.True(world.HasArtificialStar);
        Assert.Equal(TemperatureBand.Hot,world.EffectiveTemperature);
    }
}
