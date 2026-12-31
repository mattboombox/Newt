using System.Reflection;

namespace Newt.Simulation.Tests;

public sealed class BodySizeDeathNutritionTests
{
    private const BindingFlags Private=BindingFlags.Instance|BindingFlags.NonPublic;

    [Theory]
    [InlineData(CritterSpecies.Plankton,0)]
    [InlineData(CritterSpecies.EarthWorm,1)]
    [InlineData(CritterSpecies.Newt,1)]
    [InlineData(CritterSpecies.Fish,2)]
    [InlineData(CritterSpecies.Deer,2)]
    [InlineData(CritterSpecies.SeaScorpion,2)]
    [InlineData(CritterSpecies.BaleenWhale,4)]
    public void CarcassesHaveHalfFoodValueWithWholeUnitRoundingAndNoPlanktonRemains(CritterSpecies species,int expected)
        =>Assert.Equal(expected,CritterNutritions.GetCarcassFoodEnergy(species));

    [Fact]
    public void PlanktonDeathsLeaveNoCarcassOrDeathNutritionButAreStillEdible()
    {
        var world=new SimulationWorld(3,3,Terrain.Ocean,42);var tile=new GridPosition(1,1);
        var before=world.GetTileNutrition(tile);world.AddCritter(CritterSpecies.Plankton,tile);world.RemoveCritterAt(tile);
        Assert.Equal(before,world.GetTileNutrition(tile));Assert.Equal(0,world.GetCarcassNutrition(tile));
        Assert.True(SimulationWorld.CanEat(CritterSpecies.Fish,CritterSpecies.Plankton));
        Assert.Equal(1,CritterNutritions.Get(CritterSpecies.Plankton).FoodEnergy);
    }

    [Theory]
    [InlineData(CritterSpecies.Plankton,Terrain.Ocean)]
    [InlineData(CritterSpecies.EarthWorm,Terrain.Plains)]
    [InlineData(CritterSpecies.Crab,Terrain.Ocean)]
    [InlineData(CritterSpecies.Newt,Terrain.Plains)]
    [InlineData(CritterSpecies.Fish,Terrain.Ocean)]
    [InlineData(CritterSpecies.Deer,Terrain.Plains)]
    [InlineData(CritterSpecies.BaleenWhale,Terrain.Ocean)]
    public void UneatenDeathsLeaveTheirCarcassValueInWarmAndFreezingTiles(CritterSpecies species,Terrain terrain)
    {
        foreach(var cold in new[]{false,true})
        {
            var world=new SimulationWorld(3,3,terrain,42){SeasonsEnabled=false,NaturalEventsEnabled=false};
            var tile=new GridPosition(1,1);world.SetTemperature(tile,cold?.1f:.5f);
            var before=world.GetTileNutrition(tile);world.AddCritter(species,tile);
            Assert.True(world.RemoveCritterAt(tile));
            Assert.Equal(before+CritterNutritions.GetCarcassFoodEnergy(species),world.GetTileNutrition(tile));
            Assert.Equal(CritterNutritions.GetCarcassFoodEnergy(species),world.GetCarcassNutrition(tile));
        }
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void StarvationAndFrozenDeathDoNotDoubleDeposit(bool cold)
    {
        var world=new SimulationWorld(3,3,Terrain.Plains,42){SeasonsEnabled=false,NaturalEventsEnabled=false};
        var tile=new GridPosition(1,1);world.SetTemperature(tile,cold?.1f:.5f);world.SetBiome(tile,Biome.Grassland);
        var before=world.GetTileNutrition(tile);world.AddCritter(CritterSpecies.Deer,tile);
        ((int[])typeof(SimulationWorld).GetField("_energy",Private)!.GetValue(world)!)[0]=0;
        world.AdvanceOneTick();
        Assert.Equal(before+CritterNutritions.GetCarcassFoodEnergy(CritterSpecies.Deer),world.GetTileNutrition(tile));
        world.AdvanceOneTick();Assert.Equal(before+CritterNutritions.GetCarcassFoodEnergy(CritterSpecies.Deer),world.GetTileNutrition(tile));
    }

    [Fact]
    public void MovingAHeldCritterBetweenWorldsDoesNotLeaveADeathDeposit()
    {
        var source=new SimulationWorld(4,4,Terrain.Plains,42);var destination=new SimulationWorld(4,4,Terrain.Plains,43);
        var tile=new GridPosition(1,1);var id=source.AddCritter(CritterSpecies.Deer,tile);
        var before=source.GetTileNutrition(tile);Assert.True(source.TryPickUpCritter(tile,out _));
        Assert.True(source.TryTransferHeldCritterTo(destination,id,tile,out _,ignoreEnvironment:true));
        Assert.Equal(before,source.GetTileNutrition(tile));
    }

    [Fact]
    public void ConsumedWhaleDoesNotAlsoLeaveACarcass()
    {
        var world=new SimulationWorld(4,4,Terrain.Ocean,42);var tile=new GridPosition(1,1);
        world.AddCritter(CritterSpecies.BaleenWhale,tile);var before=world.GetTileNutrition(tile);
        var id=world.GetCritter(0).Id;
        Assert.True((bool)typeof(SimulationWorld).GetMethod("RemoveConsumedCritter",Private)!.Invoke(world,[id])!);
        Assert.Equal(before,world.GetTileNutrition(tile));Assert.Equal(0,world.GetWhaleFallNutrition(tile));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void SegmentedWormLeavesOneCarcassValueInTotalUnlessConsumed(bool consumed)
    {
        var world=new SimulationWorld(12,3,Terrain.Plains,42);
        var tiles=Enumerable.Range(2,6).Select(x=>world.Width+x).ToList();
        var id=(CritterId)typeof(SimulationWorld).GetMethod("AddSandworm",Private)!.Invoke(world,[tiles,0])!;
        if(consumed)typeof(SimulationWorld).GetMethod("RemoveConsumedCritter",Private)!.Invoke(world,[id]);
        else world.RemoveCritterAt(new(2,1));
        Assert.Equal(consumed?0:CritterNutritions.GetCarcassFoodEnergy(CritterSpecies.Sandworm),
            Enumerable.Range(2,6).Sum(x=>world.GetWhaleFallNutrition(new(x,1))));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void OrdinaryCarcassDisappearsWhenItsLastNutritionIsConsumed(bool frozen)
    {
        var world=new SimulationWorld(3,3,Terrain.Plains,42){SeasonsEnabled=false};var tile=new GridPosition(1,1);
        world.SetTemperature(tile,frozen?.1f:.5f);world.AddCritter(CritterSpecies.Deer,tile);world.RemoveCritterAt(tile);
        var food=CritterNutritions.GetCarcassFoodEnergy(CritterSpecies.Deer);
        Assert.Equal(food,world.GetCarcassNutrition(tile));Assert.Equal(frozen,world.HasFrozenCritterRemains(tile));
        var consume=typeof(SimulationWorld).GetMethod("TryConsumeEnvironmentalNutrition",Private)!;
        for(var remaining=food-1;remaining>=0;remaining--)
        {
            Assert.True((bool)consume.Invoke(world,[CritterSpecies.EarthWorm,world.Width+1])!);
            Assert.Equal(remaining,world.GetCarcassNutrition(tile));Assert.False(world.HasFrozenCritterRemains(tile));
        }
    }

    [Fact]
    public void OrdinaryNutritionIsNotMistakenForACorpseAndCarcassesDoNotAddFoodTwice()
    {
        var world=new SimulationWorld(3,3,Terrain.Plains,42);var tile=new GridPosition(1,1);
        typeof(SimulationWorld).GetMethod("DepositTileNutrition",Private)!.Invoke(world,[world.Width+1]);
        Assert.Equal(0,world.GetCarcassNutrition(tile));var before=world.GetTileNutrition(tile);
        world.AddCritter(CritterSpecies.Deer,tile);world.RemoveCritterAt(tile);
        var food=CritterNutritions.GetCarcassFoodEnergy(CritterSpecies.Deer);
        Assert.Equal(food,world.GetCarcassNutrition(tile));Assert.Equal(before+food,world.GetTileNutrition(tile));
    }
}
