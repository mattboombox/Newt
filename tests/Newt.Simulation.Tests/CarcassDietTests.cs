using System.Reflection;

namespace Newt.Simulation.Tests;

public sealed class CarcassDietTests
{
    private const BindingFlags Private=BindingFlags.Instance|BindingFlags.NonPublic;
    public static IEnumerable<object[]> DietCases()
    {
        CritterSpecies[] allowed=[CritterSpecies.Worm,CritterSpecies.EarthWorm,CritterSpecies.Crab,CritterSpecies.Trilobite,
            CritterSpecies.Nautilus,CritterSpecies.Fish,CritterSpecies.Squid,CritterSpecies.Newt,CritterSpecies.Snail,
            CritterSpecies.MegaSlug,CritterSpecies.SeaScorpion,CritterSpecies.Therapsid,CritterSpecies.Wolf,CritterSpecies.Dog,
            CritterSpecies.MegaSpider,CritterSpecies.MegaToad,CritterSpecies.Monkey,CritterSpecies.Ape,CritterSpecies.ApeTrader];
        CritterSpecies[] excluded=[CritterSpecies.Plankton,CritterSpecies.Jellyfish,CritterSpecies.Deer,CritterSpecies.Elk,
            CritterSpecies.Goat,CritterSpecies.Gazelle,CritterSpecies.BaleenWhale,CritterSpecies.ToothedWhale,
            CritterSpecies.Custodian,CritterSpecies.Lich,CritterSpecies.Vampire,CritterSpecies.UndeadApe,CritterSpecies.UndeadDog,
            CritterSpecies.UndeadWolf,CritterSpecies.UndeadWolfDog,CritterSpecies.UndeadWarrior,CritterSpecies.UndeadBeast,
            CritterSpecies.SquidEgg,CritterSpecies.Sandworm];
        foreach(var species in allowed)yield return [species,true];
        foreach(var species in excluded)yield return [species,false];
    }

    [Theory]
    [MemberData(nameof(DietCases))]
    public void SameDietAppliesToOrdinaryFrozenAndLargeCarcasses(CritterSpecies species,bool allowed)
    {
        Assert.Equal(allowed,SimulationWorld.CanEatCarcasses(species));
        foreach(var kind in new[]{"ordinary","frozen","large"})
        {
            var world=new SimulationWorld(3,3,Terrain.Plains,42){SeasonsEnabled=false,NaturalEventsEnabled=false};
            var tile=new GridPosition(1,1);
            world.SetTemperature(tile,kind=="frozen"?.1f:.5f);
            if(kind=="large")world.SetTerrain(tile,Terrain.Ocean);
            world.AddCritter(kind=="large"?CritterSpecies.BaleenWhale:CritterSpecies.Deer,tile);world.RemoveCritterAt(tile);
            world.SetTerrain(tile,Terrain.Plains);
            for(var y=0;y<3;y++)for(var x=0;x<3;x++)world.SetBiome(new(x,y),Biome.Desert);
            var food=world.GetCarcassNutrition(tile);
            // Player placement isolates feeding eligibility from locomotion.
            Assert.True(world.TrySpawnCritter(species,tile));
            ((int[])typeof(SimulationWorld).GetField("_energy",Private)!.GetValue(world)!)[0]=1;
            var fed=(bool)typeof(SimulationWorld).GetMethod("TryFeedFromCarcass",Private)!.Invoke(world,[0])!;
            Assert.Equal(allowed,fed);Assert.Equal(allowed?2:1,world.GetCritter(0).Energy);
            Assert.Equal(food-(allowed?1:0),world.GetCarcassNutrition(tile));
            Assert.Equal(kind=="frozen" && !allowed,world.HasFrozenCritterRemains(tile));
        }
    }

    [Theory]
    [InlineData(CritterSpecies.Deer)]
    [InlineData(CritterSpecies.Elk)]
    [InlineData(CritterSpecies.Goat)]
    [InlineData(CritterSpecies.Gazelle)]
    public void GrazersCanEatTheirNormalPlantsWithoutTouchingACarcassOnTheSameTile(CritterSpecies species)
    {
        var world=new SimulationWorld(3,3,Terrain.Plains,42);var tile=new GridPosition(1,1);world.SetBiome(tile,Biome.Grassland);
        world.AddCritter(CritterSpecies.Deer,tile);world.RemoveCritterAt(tile);
        var remains=world.GetCarcassNutrition(tile);var natural=world.GetTileNutrition(tile)-remains;
        var consume=typeof(SimulationWorld).GetMethod("TryConsumeEnvironmentalNutrition",Private)!;
        for(var food=0;food<natural;food++)Assert.True((bool)consume.Invoke(world,[species,4])!);
        Assert.False((bool)consume.Invoke(world,[species,4])!);Assert.Equal(remains,world.GetCarcassNutrition(tile));
    }
}
