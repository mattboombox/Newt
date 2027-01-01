namespace Newt.Simulation.Tests;

public sealed class WorldGenerationProgressTests
{
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task ProgressReportsRealStagesWithoutChangingSeededGeneration(bool platforms)
    {
        var options=new WorldGenerationOptions(new("Test",96,64),5,Shape:WorldMapShape.Planetoid,
            MapType:platforms?WorldMapType.GasGiant:WorldMapType.Continents,GasGiantPlatforms:platforms,StellarExposure:0);
        var expected=WorldGenerator.Generate(options);var reports=new List<WorldGenerationProgress>();
        var actual=await Task.Run(()=>WorldGenerator.Generate(options,reports.Add));
        Assert.NotEmpty(reports);Assert.Equal(0,reports[0].Fraction);Assert.Equal(1,reports[^1].Fraction);
        for(var i=1;i<reports.Count;i++)Assert.InRange(reports[i].Fraction,reports[i-1].Fraction,1);
        if(platforms)Assert.Equal(actual.FloatingPlatforms!.Centers.Count,reports.Count(p=>p.Label.StartsWith("Generating platform ")));
        Assert.Equal(expected.CritterCount,actual.CritterCount);
        for(var y=0;y<actual.Height;y++)for(var x=0;x<actual.Width;x++)
        {
            var tile=new GridPosition(x,y);
            Assert.Equal(expected.GetElevation(tile),actual.GetElevation(tile));
            Assert.Equal(expected.GetTerrain(tile),actual.GetTerrain(tile));
            Assert.Equal(expected.GetBiome(tile),actual.GetBiome(tile));
            Assert.Equal(expected.GetMoisture(tile),actual.GetMoisture(tile));
        }
    }
    [Fact]
    public void WarmupProgressCompletesWithoutChangingTickCount()
    {
        var world=WorldGenerator.Generate(new(new("Test",48,32),7,LifeLevel:LifeLevel.Sterile));
        var reports=new List<float>();world.WarmUpGeneration(reports.Add);
        Assert.Equal(1,reports[^1]);Assert.Equal(SimulationWorld.GenerationWarmupSeconds*SimulationWorld.TicksPerSecond,world.Tick);
        Assert.Equal(reports.Order(),reports);
    }
    [Fact]
    public void PreparedTerrainTransitionMatchesSynchronousGeneration()
    {
        var options=new WorldGenerationOptions(new("Test",48,32),7,Shape:WorldMapShape.Board,LifeLevel:LifeLevel.Sterile);
        var expected=WorldGenerator.Generate(options);var actual=WorldGenerator.Generate(options);
        var replacement=options with{Seed=8,MapType=WorldMapType.Archipelago};
        expected.BeginMapTypeTransition(replacement);
        actual.BeginMapTypeTransition(replacement,WorldGenerator.Generate(replacement));
        while(expected.IsMapTypeTransitioning){expected.AdvanceMapTypeTransition();actual.AdvanceMapTypeTransition();}
        Assert.False(actual.IsMapTypeTransitioning);
        for(var y=0;y<actual.Height;y++)for(var x=0;x<actual.Width;x++)
        {
            var tile=new GridPosition(x,y);
            Assert.Equal(expected.GetElevation(tile),actual.GetElevation(tile));
            Assert.Equal(expected.GetBiome(tile),actual.GetBiome(tile));
        }
    }
}
