namespace Newt.Simulation.Tests;

public sealed partial class SettlementCommandTests
{
    [Theory]
    [InlineData(CritterSpecies.Ape)]
    [InlineData(CritterSpecies.ApeWarrior)]
    [InlineData(CritterSpecies.ApeFarmer)]
    [InlineData(CritterSpecies.ApeSailor)]
    public void OnlyVillagelessApesGainOrdinaryCarcassScavenging(CritterSpecies species)
    {
        foreach(var housed in new[]{false,true})
        {
            var world=Create();var tile=new GridPosition(20,20);
            world.AddCritter(CritterSpecies.Deer,tile);world.RemoveCritterAt(tile);
            if(species is CritterSpecies.ApeSailor)world.SetTerrain(tile,Terrain.Ocean);
            var id=world.AddCritter(species,tile);
            if(housed)Assert.True(world.TryAssignApeToVillage(id,Home));
            var food=world.GetCarcassNutrition(tile);var energy=world.GetCritter(0).Energy;
            var fed=(bool)typeof(SimulationWorld).GetMethod("TryFeedFromCarcass",Private)!.Invoke(world,[0])!;
            Assert.Equal(!housed,fed);Assert.True(world.TryGetCritter(id,out var ape));
            Assert.Equal(energy+(housed?0:1),ape.Energy);Assert.Equal(food-(housed?0:1),world.GetCarcassNutrition(tile));
        }
    }

    [Fact]
    public void VillagelessApeScavengesOnItsNormalMovementTurn()
    {
        var world=new SimulationWorld(3,3,Terrain.Plains,42){SeasonsEnabled=false,NaturalEventsEnabled=false};
        var tile=new GridPosition(1,1);world.SetTemperature(tile,.5f);
        world.AddCritter(CritterSpecies.Deer,tile);world.RemoveCritterAt(tile);
        var food=world.GetCarcassNutrition(tile);var id=world.AddCritter(CritterSpecies.Ape,tile);var energy=world.GetCritter(0).Energy;
        var due=((long[])typeof(SimulationWorld).GetField("_nextMovementTicks",Private)!.GetValue(world)!)[0];
        while(world.Tick<due)world.AdvanceOneTick();
        Assert.True(world.TryGetCritter(id,out var fed));Assert.Equal(energy+1,fed.Energy);
        Assert.Equal(food-1,world.GetCarcassNutrition(tile));Assert.Null(world.GetApeHomeVillage(id));
    }
}
