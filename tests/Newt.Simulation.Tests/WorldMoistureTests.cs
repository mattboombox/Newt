namespace Newt.Simulation.Tests;

public sealed class WorldMoistureTests
{
    private static SimulationWorld Generate(WorldMoisture moisture,AtmosphereKind atmosphere=AtmosphereKind.Normal,
        TemperatureBand temperature=TemperatureBand.Temperate)=>WorldGenerator.Generate(new(
            new WorldPreset("Test",96,64),42,Moisture:moisture,Atmosphere:atmosphere,Temperature:temperature));
    [Fact]
    public void MoistureRaisesSeasAndRiverBudgetWithoutChangingTileMoistureOffset()
    {
        var worlds=Enum.GetValues<WorldMoisture>().Select(level=>Generate(level)).ToArray();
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
}

