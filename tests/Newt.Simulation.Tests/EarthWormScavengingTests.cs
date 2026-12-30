using System.Reflection;

namespace Newt.Simulation.Tests;

public sealed class EarthWormScavengingTests
{
    private const BindingFlags Private=BindingFlags.Instance|BindingFlags.NonPublic;
    private static object? Invoke(SimulationWorld world,string method,params object?[] args)=>
        typeof(SimulationWorld).GetMethod(method,Private)!.Invoke(world,args);
    private static void LeaveRemains(SimulationWorld world,GridPosition tile)
    {
        var deer=world.AddCritter(CritterSpecies.Deer,tile);
        var index=Enumerable.Range(0,world.CritterCount).Single(i=>world.GetCritter(i).Id==deer);
        ((int[])typeof(SimulationWorld).GetField("_energy",Private)!.GetValue(world)!)[index]=0;
        world.AdvanceOneTick();Assert.False(world.TryGetCritter(deer,out _));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void StaysToFinishDepositedMealsAndBurrowsAfterTheLastBite(bool startsFull)
    {
        var world=new SimulationWorld(20,3,Terrain.Plains,42){SeasonsEnabled=false,NaturalEventsEnabled=false};
        for(var y=0;y<world.Height;y++)for(var x=0;x<world.Width;x++)world.SetBiome(new(x,y),Biome.Grassland);
        var tile=new GridPosition(10,1);
        for(var i=0;i<3;i++)LeaveRemains(world,tile);
        var worm=world.AddCritter(CritterSpecies.EarthWorm,tile);
        var energy=(int[])typeof(SimulationWorld).GetField("_energy",Private)!.GetValue(world)!;
        var deposits=(byte[])typeof(SimulationWorld).GetField("_depositedTileNutrition",Private)!.GetValue(world)!;
        var index=tile.Y*world.Width+tile.X;var meals=deposits[index];var digs=0;
        Assert.True(meals>1);world.EarthWormBurrowed+=(_,_,_)=>digs++;
        energy[0]=startsFull?CritterNutritions.Get(CritterSpecies.EarthWorm).MaximumEnergy:1;
        if(startsFull)
        {
            Invoke(world,"TryMoveEarthWorm",0,null);
            Assert.True(world.TryGetCritter(worm,out var waiting));Assert.Equal(tile,waiting.Position);
            Assert.Equal(meals,deposits[index]);Assert.Equal(0,digs);
        }
        for(var remaining=meals;remaining>0;remaining--)
        {
            energy[0]=CritterNutritions.Get(CritterSpecies.EarthWorm).MaximumEnergy-1; // Normal hunger/reproduction makes room for another bite.
            Invoke(world,"TryMoveEarthWorm",0,null);
            Assert.Equal(remaining-1,deposits[index]);Assert.Equal(CritterNutritions.Get(CritterSpecies.EarthWorm).MaximumEnergy,energy[0]);
            Assert.True(world.TryGetCritter(worm,out var current));
            if(remaining>1){Assert.Equal(tile,current.Position);Assert.Equal(0,digs);}
            else{Assert.NotEqual(tile,current.Position);Assert.Equal(1,digs);}
        }
    }

    [Theory]
    [InlineData(SurfaceWaterKind.None)]
    [InlineData(SurfaceWaterKind.River)]
    [InlineData(SurfaceWaterKind.FreshwaterLake)]
    public void WormsAlreadyInWaterFinishItsDepositsBeforeEscaping(SurfaceWaterKind water)
    {
        var world=new SimulationWorld(12,3,Terrain.Plains,42){SeasonsEnabled=false,NaturalEventsEnabled=false};
        for(var y=0;y<world.Height;y++)for(var x=0;x<world.Width;x++)world.SetBiome(new(x,y),Biome.Grassland);
        var tile=new GridPosition(5,1);
        if(water is SurfaceWaterKind.None)world.SetTerrain(tile,Terrain.Ocean);else world.SetSurfaceWater(tile,water);
        for(var i=0;i<3;i++)
        {
            Assert.True(world.TrySpawnCritter(CritterSpecies.Fish,tile));
            ((int[])typeof(SimulationWorld).GetField("_energy",Private)!.GetValue(world)!)[0]=0;
            world.AdvanceOneTick();Assert.Equal(0,world.CritterCount);
        }
        Assert.True(world.TrySpawnCritter(CritterSpecies.EarthWorm,tile));var worm=world.GetCritter(0).Id;
        var deposits=(byte[])typeof(SimulationWorld).GetField("_depositedTileNutrition",Private)!.GetValue(world)!;
        var index=tile.Y*world.Width+tile.X;var meals=deposits[index];Assert.True(meals>1);
        for(var remaining=meals;remaining>0;remaining--)
        {
            ((int[])typeof(SimulationWorld).GetField("_energy",Private)!.GetValue(world)!)[0]=CritterNutritions.Get(CritterSpecies.EarthWorm).MaximumEnergy-1;
            Invoke(world,"TryMoveEarthWorm",0,null);
            Assert.Equal(remaining-1,deposits[index]);Assert.True(world.TryGetCritter(worm,out var current));
            if(remaining>1)Assert.Equal(tile,current.Position);
            else{Assert.NotEqual(tile,current.Position);Assert.Equal(SurfaceWaterKind.None,world.GetSurfaceWater(current.Position));}
        }
        Assert.False((bool)Invoke(world,"TryConsumeEnvironmentalNutrition",CritterSpecies.EarthWorm,index)!);
    }

    [Theory]
    [InlineData(1)]
    [InlineData(7)]
    public void BurrowingPrefersDeathDepositsOverNaturalJungleFoodEvenWhenFull(int energy)
    {
        var world=new SimulationWorld(32,3,Terrain.Plains,42){SeasonsEnabled=false,NaturalEventsEnabled=false};
        for(var y=0;y<world.Height;y++)for(var x=0;x<world.Width;x++)world.SetBiome(new(x,y),Biome.Grassland);
        for(var y=0;y<3;y++)for(var x=0;x<32;x++)world.SetBiome(new(x,y),Biome.Jungle);
        var remains=new GridPosition(18,1);world.SetBiome(remains,Biome.Desert);LeaveRemains(world,remains);
        var worm=world.AddCritter(CritterSpecies.EarthWorm,new(10,1));
        ((int[])typeof(SimulationWorld).GetField("_energy",Private)!.GetValue(world)!)[0]=energy;
        Invoke(world,"TryMoveEarthWorm",0,null);
        Assert.True(world.TryGetCritter(worm,out var moved));Assert.Equal(remains,moved.Position);
        if(energy<CritterNutritions.Get(CritterSpecies.EarthWorm).MaximumEnergy)
        {
            var nutrition=world.GetTileNutrition(remains);var before=moved.Energy;
            Assert.True((bool)Invoke(world,"TryFeedFromTerrain",0)!);
            Assert.True(world.TryGetCritter(worm,out var fed));Assert.Equal(before+1,fed.Energy);
            Assert.Equal(nutrition-1,world.GetTileNutrition(remains));
        }
    }

    [Fact]
    public void UnderwaterWormPrefersBeachRemainsAndCanEatThemWithoutGainingBeachForage()
    {
        var world=new SimulationWorld(16,3,Terrain.Mountain,42){SeasonsEnabled=false,NaturalEventsEnabled=false};
        var remains=new GridPosition(5,1);world.SetTerrain(remains,Terrain.Beach);LeaveRemains(world,remains);
        world.SetTerrain(new(6,1),Terrain.Plains);world.SetBiome(new(6,1),Biome.Grassland);world.SetBiome(new(6,1),Biome.Jungle);
        for(var x=2;x<=4;x++)world.SetTerrain(new(x,1),Terrain.Ocean);
        Assert.True(world.TrySpawnCritter(CritterSpecies.EarthWorm,new(2,1)));var worm=world.GetCritter(0).Id;
        Invoke(world,"TryMoveEarthWorm",0,null);
        Assert.True(world.TryGetCritter(worm,out var moved));Assert.Equal(remains,moved.Position);
        var deposits=(byte[])typeof(SimulationWorld).GetField("_depositedTileNutrition",Private)!.GetValue(world)!;
        var tile=remains.Y*world.Width+remains.X;var before=deposits[tile];
        Assert.True((bool)Invoke(world,"TryFeedFromTerrain",0)!);Assert.Equal(before-1,deposits[tile]);
        deposits[tile]=0;
        Assert.False((bool)Invoke(world,"TryFeedFromTerrain",0)!);
    }

    [Fact]
    public void RemainsDoNotMakeLandWormsCrossWater()
    {
        var world=new SimulationWorld(12,3,Terrain.Mountain,42){SeasonsEnabled=false,NaturalEventsEnabled=false};
        var start=new GridPosition(2,1);var remains=new GridPosition(4,1);
        world.SetTerrain(start,Terrain.Plains);world.SetBiome(start,Biome.Grassland);world.SetTerrain(new(3,1),Terrain.Ocean);world.SetTerrain(remains,Terrain.Plains);world.SetBiome(remains,Biome.Grassland);
        LeaveRemains(world,remains);var worm=world.AddCritter(CritterSpecies.EarthWorm,start);
        Invoke(world,"TryMoveEarthWorm",0,null);
        Assert.True(world.TryGetCritter(worm,out var stayed));Assert.Equal(start,stayed.Position);
    }

    [Fact]
    public void ExplicitCommandDestinationStillTakesPriorityOverRemains()
    {
        var world=new SimulationWorld(16,3,Terrain.Mountain,42){SeasonsEnabled=false,NaturalEventsEnabled=false};
        var remains=new GridPosition(5,1);var destination=new GridPosition(6,1);
        world.SetTerrain(remains,Terrain.Plains);world.SetBiome(remains,Biome.Grassland);world.SetTerrain(destination,Terrain.Plains);world.SetBiome(destination,Biome.Grassland);LeaveRemains(world,remains);
        for(var x=2;x<=4;x++)world.SetTerrain(new(x,1),Terrain.Ocean);
        Assert.True(world.TrySpawnCritter(CritterSpecies.EarthWorm,new(2,1)));var worm=world.GetCritter(0).Id;
        Assert.True(world.TryBeginCritterCommand(worm));Assert.Equal(1,world.OrderSettlementUnits([worm],destination));
        for(var tick=0;tick<SimulationWorld.GetMovementIntervalTicks(CritterSpecies.EarthWorm);tick++)world.AdvanceOneTick();
        Assert.True(world.TryGetCritter(worm,out var moved));Assert.Equal(destination,moved.Position);
    }
}
