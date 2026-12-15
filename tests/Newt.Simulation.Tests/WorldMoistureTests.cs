namespace Newt.Simulation.Tests;

public sealed class WorldMoistureTests
{
    private static SimulationWorld Generate(WorldMoisture moisture,AtmosphereKind atmosphere=AtmosphereKind.Normal,
        TemperatureBand temperature=TemperatureBand.Temperate)=>WorldGenerator.Generate(new(
            new WorldPreset("Test",96,64),42,Moisture:moisture,Atmosphere:atmosphere,Temperature:temperature));
    [Theory]
    [InlineData(WorldMoisture.None)]
    [InlineData(WorldMoisture.VeryLow)]
    [InlineData(WorldMoisture.Low)]
    [InlineData(WorldMoisture.Normal)]
    [InlineData(WorldMoisture.High)]
    public void InfernalForcesNoneAndRejectsAllRiverSources(WorldMoisture requested)
    {
        var world=WorldGenerator.Generate(new(new WorldPreset("Test",96,64),42,MapType:WorldMapType.Marble,
            Temperature:TemperatureBand.Infernal,Moisture:requested));
        AssertDry(world);
        world.SetMoistureLevel(WorldMoisture.High);AssertDry(world);
        var high=Enumerable.Range(0,world.Width*world.Height).Select(i=>new GridPosition(i%world.Width,i/world.Width)).First(p=>world.GetElevation(p)>0);
        Assert.Equal(SpringTermination.InvalidSource,Hydrology.StartSpring(world,high,SpringOrigin.Player).Termination);
        Assert.Equal(SpringTermination.InvalidSource,Hydrology.StartSpring(world,high,SpringOrigin.Natural).Termination);
        world.WarmUpGeneration();AssertDry(world);
    }
    [Fact]
    public void HeatingOrThickeningEvaporatesExistingRiversAndCoolingAllowsRecovery()
    {
        var options=new WorldGenerationOptions(new WorldPreset("Test",96,64),42,MapType:WorldMapType.Marble,Moisture:WorldMoisture.Normal);
        var world=WorldGenerator.Generate(options);
        Assert.NotEmpty(world.SpringSources);
        world.ApplyEnvironmentSettings(options with{Temperature=TemperatureBand.Infernal});AssertDry(world);
        world.ApplyEnvironmentSettings(options);Assert.NotEmpty(world.SpringSources);
        world.ApplyEnvironmentSettings(options with{Temperature=TemperatureBand.Scorching,Moisture=WorldMoisture.Low});
        Assert.Equal(WorldMoisture.Low,world.MoistureLevel);
        world.SetAtmosphere(AtmosphereKind.Thick);AssertDry(world);
        world.SetAtmosphere(AtmosphereKind.Normal);world.SetMoistureLevel(WorldMoisture.Low);
        Assert.Equal(WorldMoisture.Low,world.MoistureLevel);
    }
    private static void AssertDry(SimulationWorld world)
    {
        Assert.Equal(WorldMoisture.None,world.MoistureLevel);
        Assert.False(world.HasOceans);Assert.False(world.NaturalSpringsEnabled);
        Assert.Equal(0,world.ActiveSpringCount);Assert.Empty(world.SpringSources);
        for(var y=0;y<world.Height;y++)for(var x=0;x<world.Width;x++)
            Assert.Equal(SurfaceWaterKind.None,world.GetSurfaceWater(new(x,y)));
    }

    [Fact]
    public void MoistureRaisesSeasAndRiverBudgetWithoutChangingTileMoistureOffset()
    {
        var worlds=WorldMoistureSettings.Levels.Select(level=>Generate(level)).ToArray();
        for(var i=1;i<worlds.Length;i++)
        {
            Assert.True(worlds[i].SeaLevel>worlds[i-1].SeaLevel);
            Assert.True(worlds[i].NaturalRiverBudget>worlds[i-1].NaturalRiverBudget);
        }
        Assert.All(worlds,w=>Assert.Equal(0,w.GlobalMoistureOffset));
        Assert.False(worlds[0].HasOceans);
        Assert.DoesNotContain(worlds[0].SpringSources,s=>s.Origin is SpringOrigin.Natural);
    }
    [Fact]
    public void ThinAtmosphereStillReducesRivers()
    {
        Assert.Equal(Generate(WorldMoisture.High).NaturalRiverBudget/3,
            Generate(WorldMoisture.High,AtmosphereKind.Thin).NaturalRiverBudget);
        Assert.Equal(0,Generate(WorldMoisture.High,AtmosphereKind.Trace).NaturalRiverBudget);
    }
    [Theory]
    [InlineData(WorldMoisture.Normal)]
    [InlineData(WorldMoisture.High)]
    public void ScorchingWorldsCannotHaveAbundantWater(WorldMoisture requested)
    {
        var w=Generate(requested,temperature:TemperatureBand.Scorching);
        Assert.Equal(WorldMoisture.Low,w.MoistureLevel);
        w.SetMoistureLevel(WorldMoisture.High);
        Assert.Equal(WorldMoisture.Low,w.MoistureLevel);
    }
    [Fact]
    public void EditingMoisturePreservesResidentsAndTerrainElevations()
    {
        var w=Generate(WorldMoisture.Normal);
        var count=w.CritterCount;var tile=new GridPosition(20,20);var elevation=w.GetElevation(tile);
        w.SetMoistureLevel(WorldMoisture.High);
        Assert.Equal(count,w.CritterCount);Assert.Equal(elevation,w.GetElevation(tile));
        w.SetMoistureLevel(WorldMoisture.None);
        w.SetAtmosphere(AtmosphereKind.Thin);
        Assert.False(w.HasOceans);Assert.Equal(0,w.NaturalRiverBudget);
    }

    [Fact]
    public void VeryLowHasDeeperSeasAndFewerHeadwatersThanLow()
    {
        var veryLow=Generate(WorldMoisture.VeryLow);
        var low=Generate(WorldMoisture.Low);
        Assert.Equal(WorldMoisture.VeryLow,veryLow.MoistureLevel);
        Assert.Equal(-0.7f,veryLow.SeaLevel);
        Assert.True(veryLow.SeaLevel<low.SeaLevel);
        Assert.InRange(veryLow.NaturalRiverBudget,1,low.NaturalRiverBudget-1);
        Assert.True(veryLow.SpringSources.Count(source=>source.Origin is SpringOrigin.Natural)<
            low.SpringSources.Count(source=>source.Origin is SpringOrigin.Natural));
        Assert.Equal(0,veryLow.GlobalMoistureOffset);
        var scorched=Generate(WorldMoisture.VeryLow,temperature:TemperatureBand.Scorching);
        Assert.Equal(WorldMoisture.VeryLow,scorched.MoistureLevel);
    }

    [Fact]
    public void MoistureControlsAndCometsFollowClimateOrderWithoutRenumberingExistingLevels()
    {
        Assert.Equal(0,(int)WorldMoisture.None);Assert.Equal(1,(int)WorldMoisture.Low);
        Assert.Equal(2,(int)WorldMoisture.Normal);Assert.Equal(3,(int)WorldMoisture.High);
        Assert.Equal(WorldMoisture.VeryLow,WorldMoistureSettings.Step(WorldMoisture.None,1));
        Assert.Equal(WorldMoisture.VeryLow,WorldMoistureSettings.Step(WorldMoisture.Low,-1));
        Assert.Equal(WorldMoisture.None,WorldMoistureSettings.Step(WorldMoisture.High,1,wrap:true));
        Assert.Equal(WorldMoisture.High,WorldMoistureSettings.Step(WorldMoisture.High,1));
        var world=new SimulationWorld(24,20,Terrain.Plains,42);
        world.SetMoistureLevel(WorldMoisture.None);
        foreach(var expected in WorldMoistureSettings.Levels.Skip(1))
        {
            Impacts.CreateCometImpact(world,new(12,10),0);
            Assert.Equal(expected,world.MoistureLevel);
        }
    }
}

