using Newt.Simulation;

namespace Newt.Simulation.Tests;

public sealed class AtmosphereDamageTests
{
    private static SimulationWorld World(AtmosphereKind atmosphere,CritterSpecies species,Terrain terrain)
    {
        var world=new SimulationWorld(1,1,terrain,42){Atmosphere=atmosphere,SeasonsEnabled=false,StellarRadiationExposure=0};
        NaturalEvents.SetEnabled(world,false);
        world.SetTemperature(new(0,0),0.6f);world.SetMoisture(new(0,0),0.5f);
        world.AddCritter(species,new(0,0));return world;
    }
    [Theory]
    [InlineData(AtmosphereKind.None)]
    [InlineData(AtmosphereKind.Trace)]
    [InlineData(AtmosphereKind.Thin)]
    public void AtmosphereDamageUsesSameFiveSecondScheduleAndGreenHazardFlash(AtmosphereKind atmosphere)
    {
        var exposed=World(atmosphere,CritterSpecies.Deer,Terrain.Plains);
        var safe=World(AtmosphereKind.Normal,CritterSpecies.Deer,Terrain.Plains);
        for(var tick=0;tick<5*SimulationWorld.TicksPerSecond-1;tick++)
        {exposed.AdvanceOneTick();safe.AdvanceOneTick();}
        Assert.Equal(safe.GetCritter(0).Energy,exposed.GetCritter(0).Energy);
        exposed.AdvanceOneTick();safe.AdvanceOneTick();
        Assert.Equal(safe.GetCritter(0).Energy-1,exposed.GetCritter(0).Energy);
        Assert.True(exposed.GetCritter(0).IsAtmosphereDamageFlashing);
        Assert.False(exposed.GetCritter(0).IsSicknessDamageFlashing);
    }
    [Theory]
    [InlineData(CritterSpecies.Fish)]
    [InlineData(CritterSpecies.Jellyfish)]
    [InlineData(CritterSpecies.Trilobite)]
    [InlineData(CritterSpecies.Nautilus)]
    [InlineData(CritterSpecies.Crab)]
    public void AquaticNonMammalsAreSafeInThinButNotNone(CritterSpecies species)
    {
        var thin=World(AtmosphereKind.Thin,species,Terrain.Shallows);
        var none=World(AtmosphereKind.None,species,Terrain.Shallows);
        for(var tick=0;tick<5*SimulationWorld.TicksPerSecond;tick++)
        {thin.AdvanceOneTick();none.AdvanceOneTick();}
        Assert.Equal(thin.GetCritter(0).Energy-1,none.GetCritter(0).Energy);
        Assert.False(thin.GetCritter(0).IsAtmosphereDamageFlashing);
        Assert.True(none.GetCritter(0).IsAtmosphereDamageFlashing);
        var trace=World(AtmosphereKind.Trace,species,Terrain.Shallows);
        for(var traceTick=0;traceTick<5*SimulationWorld.TicksPerSecond;traceTick++)trace.AdvanceOneTick();
        Assert.True(trace.GetCritter(0).IsAtmosphereDamageFlashing);
        Assert.False(SimulationWorld.IsThinAtmosphereImmune(CritterSpecies.BaleenWhale));
        Assert.False(SimulationWorld.IsThinAtmosphereImmune(CritterSpecies.ToothedWhale));
    }
    [Theory]
    [InlineData(CritterSpecies.UndeadApe)]
    [InlineData(CritterSpecies.UndeadDog)]
    [InlineData(CritterSpecies.UndeadWarrior)]
    [InlineData(CritterSpecies.UndeadBeast)]
    [InlineData(CritterSpecies.Lich)]
    [InlineData(CritterSpecies.Vampire)]
    [InlineData(CritterSpecies.Custodian)]
    public void UndeadAndCustodiansIgnoreBothAtmosphereHazards(CritterSpecies species)
    {
        var normal=World(AtmosphereKind.Normal,species,Terrain.Plains);
        var thin=World(AtmosphereKind.Thin,species,Terrain.Plains);
        var none=World(AtmosphereKind.None,species,Terrain.Plains);
        for(var tick=0;tick<5*SimulationWorld.TicksPerSecond;tick++)
        {normal.AdvanceOneTick();thin.AdvanceOneTick();none.AdvanceOneTick();}
        Assert.Equal(normal.GetCritter(0).Energy,thin.GetCritter(0).Energy);
        Assert.Equal(normal.GetCritter(0).Energy,none.GetCritter(0).Energy);
        Assert.False(none.GetCritter(0).IsAtmosphereDamageFlashing);
    }
}

