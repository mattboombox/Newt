using System.Reflection;

namespace Newt.Simulation.Tests;

public sealed class WormTerrainRulesTests
{
    [Theory]
    [InlineData(Biome.Desert,10)]
    [InlineData(Biome.Arid,20)]
    public void SandwormsSpawnAndMoveOnTheirBiomeSchedule(Biome biome,int interval)
    {
        var world=new SimulationWorld(20,3,Terrain.Plains,42){SeasonsEnabled=false,NaturalEventsEnabled=false};
        for(var x=0;x<20;x++)world.SetBiome(new(x,1),biome);
        var worm=world.AddCritter(CritterSpecies.Sandworm,new(10,1));
        for(var tick=1;tick<interval;tick++)world.AdvanceOneTick();
        Assert.True(world.TryGetCritter(worm,out var before));Assert.Equal(new(10,1),before.Position);
        world.AdvanceOneTick();Assert.True(world.TryGetCritter(worm,out var moved));Assert.NotEqual(before.Position,moved.Position);
        for(var tick=1;tick<interval;tick++)world.AdvanceOneTick();
        Assert.True(world.TryGetCritter(worm,out var waiting));Assert.Equal(moved.Position,waiting.Position);
        world.AdvanceOneTick();Assert.True(world.TryGetCritter(worm,out var again));Assert.NotEqual(waiting.Position,again.Position);
    }

    [Theory]
    [InlineData(Terrain.Plains,Biome.None,SurfaceCover.None)]
    [InlineData(Terrain.Plains,Biome.Arctic,SurfaceCover.None)]
    [InlineData(Terrain.Plains,Biome.Grassland,SurfaceCover.Stone)]
    [InlineData(Terrain.Glacier,Biome.Grassland,SurfaceCover.None)]
    [InlineData(Terrain.Ice,Biome.Arctic,SurfaceCover.None)]
    public void ForbiddenTerrainCannotBeBurrowOriginTransitOrDestination(Terrain terrain,Biome biome,SurfaceCover cover)
    {
        foreach(var blockedX in new[]{2,3,4})
        {
            var world=new SimulationWorld(10,3,Terrain.Mountain,42);
            for(var x=2;x<=4;x++){world.SetTerrain(new(x,1),Terrain.Plains);world.SetBiome(new(x,1),Biome.Grassland);}
            var blocked=new GridPosition(blockedX,1);world.SetTerrain(blocked,terrain);world.SetBiome(blocked,biome);
            if(cover is not SurfaceCover.None)world.SetSurfaceCover(blocked,cover,long.MaxValue);
            Assert.True(world.TrySpawnCritter(CritterSpecies.EarthWorm,new(2,1)));var burrows=0;
            world.EarthWormBurrowed+=(_,_,_)=>burrows++;
            // Occupied intermediate soil leaves only the far endpoint available.
            if(blockedX!=2)world.AddCritter(CritterSpecies.Custodian,new(3,1));
            typeof(SimulationWorld).GetMethod("TryMoveEarthWorm",BindingFlags.Instance|BindingFlags.NonPublic)!.Invoke(world,[0,null]);
            Assert.Equal(0,burrows);
        }
    }
}
