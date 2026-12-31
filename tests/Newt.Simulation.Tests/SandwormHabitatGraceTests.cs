using System.Reflection;

namespace Newt.Simulation.Tests;

public sealed class SandwormHabitatGraceTests
{
    private static (SimulationWorld World,CritterId Id) Create(bool move)
    {
        var world=new SimulationWorld(40,5,Terrain.Plains,42){SeasonsEnabled=false,NaturalEventsEnabled=false};
        for(var y=0;y<5;y++)for(var x=0;x<40;x++)world.SetBiome(new(x,y),Biome.Grassland);
        world.SetBiome(new(5,2),Biome.Desert);world.SetBiome(new(4,2),Biome.Desert);
        var id=world.AddCritter(CritterSpecies.Sandworm,new(5,2));
        if(!move)((long[])typeof(SimulationWorld).GetField("_nextMovementTicks",BindingFlags.Instance|BindingFlags.NonPublic)!.GetValue(world)!)[0]=long.MaxValue;
        return (world,id);
    }

    [Theory]
    [InlineData(Biome.Desert)]
    [InlineData(Biome.Arid)]
    public void StrandedWormCanCrossOtherLandAndRecoverItsWholeBody(Biome habitat)
    {
        var (world,id)=Create(true);
        world.SetBiome(new(5,2),Biome.Grassland);world.SetBiome(new(4,2),Biome.Grassland);
        for(var y=1;y<=3;y++)for(var x=12;x<=20;x++)world.SetBiome(new(x,y),habitat);
        for(var tick=0;tick<2*SimulationWorld.SandwormUnsuitableTerrainGraceTicks;tick++)world.AdvanceOneTick();
        Assert.True(world.TryGetCritter(id,out var survived));Assert.Equal(habitat,world.GetBiome(survived.Position));
        for(var y=0;y<5;y++)for(var x=0;x<40;x++)
            if(world.TryGetSandwormSegment(new(x,y),out var segment) && segment.Worm==id)
                Assert.Equal(habitat,world.GetBiome(new(x,y)));
    }

    [Fact]
    public void ReturningToSuitableTerrainResetsTheExposureTimer()
    {
        var (world,id)=Create(false);world.SetBiome(new(5,2),Biome.Grassland);
        for(var tick=0;tick<SimulationWorld.SandwormUnsuitableTerrainGraceTicks/2;tick++)world.AdvanceOneTick();
        world.SetBiome(new(5,2),Biome.Desert);world.AdvanceOneTick();
        world.SetBiome(new(5,2),Biome.Grassland);
        for(var tick=0;tick<SimulationWorld.SandwormUnsuitableTerrainGraceTicks-1;tick++)world.AdvanceOneTick();
        Assert.True(world.TryGetCritter(id,out _));world.AdvanceOneTick();Assert.False(world.TryGetCritter(id,out _));
    }
}
