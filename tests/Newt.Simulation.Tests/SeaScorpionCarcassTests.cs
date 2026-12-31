using System.Reflection;

namespace Newt.Simulation.Tests;

public sealed class SeaScorpionCarcassTests
{
    private const BindingFlags Private=BindingFlags.Instance|BindingFlags.NonPublic;
    private static readonly GridPosition Tile=new(1,1);

    [Fact]
    public void ASeaScorpionCarcassOnlySuppliesTwoEnergyToAnotherScorpion()
    {
        var world=new SimulationWorld(3,3,Terrain.Ocean,42);
        world.AddCritter(CritterSpecies.SeaScorpion,Tile);world.RemoveCritterAt(Tile);
        Assert.Equal(2,world.GetCarcassNutrition(Tile));
        world.AddCritter(CritterSpecies.SeaScorpion,Tile);var before=world.GetCritter(0).Energy;
        var feed=typeof(SimulationWorld).GetMethod("TryFeedFromCarcass",Private)!;
        Assert.True((bool)feed.Invoke(world,[0])!);Assert.True((bool)feed.Invoke(world,[0])!);
        Assert.False((bool)feed.Invoke(world,[0])!);
        Assert.Equal(before+2,world.GetCritter(0).Energy);Assert.Equal(0,world.GetCarcassNutrition(Tile));
        Assert.False(world.GetCritter(0).CanReproduce);
    }

    [Theory]
    [InlineData(CritterSpecies.Fish,Terrain.Ocean,false)]
    [InlineData(CritterSpecies.BaleenWhale,Terrain.Ocean,false)]
    [InlineData(CritterSpecies.Deer,Terrain.Ice,true)]
    public void SeaScorpionsEatOrdinaryLargeAndFrozenCarcassesOnMovementTurns(CritterSpecies prey,Terrain terrain,bool frozen)
    {
        var world=new SimulationWorld(3,3,terrain,42){SeasonsEnabled=false,NaturalEventsEnabled=false};
        world.SetTemperature(Tile,frozen?.1f:.5f);world.AddCritter(prey,Tile);world.RemoveCritterAt(Tile);
        var food=world.GetCarcassNutrition(Tile);Assert.Equal(CritterNutritions.GetCarcassFoodEnergy(prey),food);
        Assert.Equal(frozen,world.HasFrozenCritterRemains(Tile));
        var scorpion=world.AddCritter(CritterSpecies.SeaScorpion,Tile);var energy=world.GetCritter(0).Energy;
        for(var tick=0;tick<SimulationWorld.GetMovementIntervalTicks(CritterSpecies.SeaScorpion);tick++)world.AdvanceOneTick();
        Assert.True(world.TryGetCritter(scorpion,out var fed));Assert.Equal(energy+1,fed.Energy);
        Assert.Equal(food-1,world.GetCarcassNutrition(Tile));Assert.False(world.HasFrozenCritterRemains(Tile));
    }

    [Fact]
    public void ScavengingStopsWhenFullAndConsumesExactlyOneUnitPerBite()
    {
        var world=new SimulationWorld(3,3,Terrain.Ocean,42);world.AddCritter(CritterSpecies.Fish,Tile);world.RemoveCritterAt(Tile);
        world.AddCritter(CritterSpecies.SeaScorpion,Tile);
        var energy=(int[])typeof(SimulationWorld).GetField("_energy",Private)!.GetValue(world)!;
        var feed=typeof(SimulationWorld).GetMethod("TryFeedFromCarcass",Private)!;
        energy[0]=CritterNutritions.Get(CritterSpecies.SeaScorpion).MaximumEnergy;
        Assert.False((bool)feed.Invoke(world,[0])!);
        var food=world.GetCarcassNutrition(Tile);
        for(var left=food-1;left>=0;left--)
        {
            energy[0]=1;Assert.True((bool)feed.Invoke(world,[0])!);
            Assert.Equal(2,energy[0]);Assert.Equal(left,world.GetCarcassNutrition(Tile));
        }
        Assert.False((bool)feed.Invoke(world,[0])!);
    }
}
