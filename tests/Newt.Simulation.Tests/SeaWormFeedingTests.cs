using System.Reflection;

namespace Newt.Simulation.Tests;

public sealed class SeaWormFeedingTests
{
    [Theory]
    [InlineData(Terrain.DeepOcean,true)]
    [InlineData(Terrain.Shallows,false)]
    public void SeaWormsEatPlanktonWhenNoTerrainMealIsAvailable(Terrain terrain,bool eatsPlankton)
    {
        var world=new SimulationWorld(3,1,terrain,42){SeasonsEnabled=false,NaturalEventsEnabled=false};
        world.SetTemperature(new(0,0),.5f);
        var worm=world.AddCritter(CritterSpecies.Worm,new(0,0));var plankton=world.AddCritter(CritterSpecies.Plankton,new(1,0));
        var initial=world.GetCritter(0).Energy;
        ((long[])typeof(SimulationWorld).GetField("_nextMovementTicks",BindingFlags.Instance|BindingFlags.NonPublic)!.GetValue(world)!)[1]=long.MaxValue;
        for(var tick=0;tick<SimulationWorld.GetMovementIntervalTicks(CritterSpecies.Worm);tick++)world.AdvanceOneTick();
        Assert.Equal(!eatsPlankton,world.TryGetCritter(plankton,out _));
        Assert.True(world.TryGetCritter(worm,out var fed));Assert.Equal(initial+1,fed.Energy);
    }

    [Fact]
    public void NewPreyDoesNotExpandOtherWormDietsOrSeaWormPrey()
    {
        Assert.True(SimulationWorld.CanEat(CritterSpecies.Worm,CritterSpecies.Plankton));
        Assert.False(SimulationWorld.CanEat(CritterSpecies.Trilobite,CritterSpecies.Plankton));
        Assert.False(SimulationWorld.CanEat(CritterSpecies.EarthWorm,CritterSpecies.Plankton));
        Assert.False(SimulationWorld.CanEat(CritterSpecies.Worm,CritterSpecies.Jellyfish));
    }
}
