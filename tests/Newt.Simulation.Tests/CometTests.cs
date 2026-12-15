using Newt.Simulation;
namespace Newt.Simulation.Tests;
public sealed class CometTests
{
    [Theory]
    [InlineData(0f)]
    [InlineData(0.5f)]
    [InlineData(1f)]
    public void ImpactAddsOneMoistureLevelAndLeavesIceInsteadOfLava(float magnitude)
    {
        var world=new SimulationWorld(61,61,Terrain.Plains,73);
        for(var y=0;y<61;y++)for(var x=0;x<61;x++)world.SetElevation(new(x,y),0.2f);
        world.SetMoistureLevel(WorldMoisture.Low);
        var center=new GridPosition(30,30);
        var impact=Impacts.CreateCometImpact(world,center,magnitude);
        Assert.Equal(WorldMoisture.Normal,world.MoistureLevel);
        Assert.Equal(Terrain.Glacier,world.GetTerrain(center));
        Assert.True(world.GetImpactWave(0).IsComet);
        Assert.Equal(0,impact.FragmentCount);
        for(var tick=0;tick<2000 && world.ActiveImpactWaveCount>0;tick++)Impacts.Advance(world);
        Assert.Equal(WorldMoisture.Normal,world.MoistureLevel);
        Assert.Equal(Terrain.Glacier,world.GetTerrain(center));
        Assert.Empty(world.ImpactFragments);
        for(var y=0;y<61;y++)for(var x=0;x<61;x++)Assert.NotEqual(SurfaceCover.Lava,world.GetSurfaceCover(new(x,y)));
        world.SetMoistureLevel(WorldMoisture.High);
        Impacts.CreateCometImpact(world,center,magnitude);
        Assert.Equal(WorldMoisture.High,world.MoistureLevel);
    }
    [Theory]
    [InlineData(AtmosphereKind.None)]
    [InlineData(AtmosphereKind.Trace)]
    [InlineData(AtmosphereKind.Thin)]
    [InlineData(AtmosphereKind.Normal)]
    [InlineData(AtmosphereKind.Thick)]
    public void NoMoistureRejectsRiversAndClearsExistingChannels(AtmosphereKind atmosphere)
    {
        var world=WorldGenerator.Generate(new(new WorldPreset("Test",96,64),42,Moisture:WorldMoisture.Normal));
        Assert.NotEmpty(world.SpringSources);
        world.SetMoistureLevel(WorldMoisture.None);
        world.SetAtmosphere(atmosphere);
        var tile=new GridPosition(30,30);world.SetElevation(tile,0.8f);
        foreach(var origin in new[]{SpringOrigin.Natural,SpringOrigin.Player})
            Assert.Equal(SpringTermination.InvalidSource,Hydrology.StartSpring(world,tile,origin).Termination);
        Assert.False(Hydrology.ShiftNaturalWatershed(world));
        world.WarmUpGeneration();
        Assert.Empty(world.SpringSources);Assert.Equal(0,world.ActiveSpringCount);
        for(var y=0;y<world.Height;y++)for(var x=0;x<world.Width;x++)Assert.Equal(SurfaceWaterKind.None,world.GetSurfaceWater(new(x,y)));
    }
}
