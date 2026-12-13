using Newt.Simulation;

namespace Newt.Simulation.Tests;

public sealed class RadiationDamageTests
{
    private static SimulationWorld World(int radiation,CritterSpecies species)
    {
        var world=new SimulationWorld(1,1,Terrain.Plains,42){SeasonsEnabled=false};
        NaturalEvents.SetEnabled(world,false);
        world.SetTemperature(new(0,0),0.6f);
        world.SetMoisture(new(0,0),0.5f);
        world.AddCritter(species,new(0,0));
        world.AddNuclearContamination(new(0,0),radiation);
        return world;
    }
    [Theory]
    [InlineData(41,5)]
    [InlineData(100,2)]
    public void HazardousRadiationDamagesOnScheduleWithDistinctFlash(int radiation,int seconds)
    {
        var exposed=World(radiation,CritterSpecies.Deer);
        var safe=World(40,CritterSpecies.Deer);
        for(var tick=0;tick<seconds*SimulationWorld.TicksPerSecond-1;tick++)
        {exposed.AdvanceOneTick();safe.AdvanceOneTick();}
        Assert.Equal(safe.GetCritter(0).Energy,exposed.GetCritter(0).Energy);
        exposed.AdvanceOneTick();safe.AdvanceOneTick();
        var critter=exposed.GetCritter(0);
        Assert.Equal(safe.GetCritter(0).Energy-1,critter.Energy);
        Assert.True(critter.IsRadiationDamageFlashing);
        Assert.True(critter.IsDamageFlashing);
        Assert.False(critter.IsSicknessDamageFlashing);
    }
    [Theory]
    [InlineData(CritterSpecies.UndeadApe)]
    [InlineData(CritterSpecies.UndeadDog)]
    [InlineData(CritterSpecies.UndeadWarrior)]
    [InlineData(CritterSpecies.UndeadBeast)]
    [InlineData(CritterSpecies.Lich)]
    [InlineData(CritterSpecies.Vampire)]
    [InlineData(CritterSpecies.Custodian)]
    public void UndeadAndCustodiansDoNotTakeRadiationDamage(CritterSpecies species)
    {
        var exposed=World(100,species);var safe=World(40,species);
        for(var tick=0;tick<5*SimulationWorld.TicksPerSecond;tick++)
        {exposed.AdvanceOneTick();safe.AdvanceOneTick();}
        Assert.Equal(safe.GetCritter(0).Energy,exposed.GetCritter(0).Energy);
        Assert.False(exposed.GetCritter(0).IsRadiationDamageFlashing);
    }
}
