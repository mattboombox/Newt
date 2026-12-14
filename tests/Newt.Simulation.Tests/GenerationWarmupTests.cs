namespace Newt.Simulation.Tests;

public sealed class GenerationWarmupTests
{
    [Theory]
    [InlineData(LifeLevel.Sterile)]
    [InlineData(LifeLevel.Simple)]
    [InlineData(LifeLevel.Complex)]
    public void WarmupRunsFiveSecondsAndFinishesPendingBiomes(LifeLevel life)
    {
        var world=WorldGenerator.Generate(new(new WorldPreset("Test",96,64),42,
            LifeLevel:life,Moisture:WorldMoisture.High));
        world.WarmUpGeneration();
        Assert.Equal(SimulationWorld.GenerationWarmupSeconds*SimulationWorld.TicksPerSecond,world.Tick);
        var expected=new Dictionary<GridPosition,Biome>();
        for(var y=0;y<world.Height;y++)for(var x=0;x<world.Width;x++)
        {
            var tile=new GridPosition(x,y);
            expected[tile]=world.GetBiome(tile);
        }
        ClimateSystem.RebuildMoistureAndBiomes(world);
        Assert.All(expected,pair=>Assert.Equal(pair.Value,world.GetBiome(pair.Key)));
        Assert.Equal(life,world.LifeLevel);
        if(life is LifeLevel.Sterile)Assert.Equal(0,world.CritterCount);
    }
}
