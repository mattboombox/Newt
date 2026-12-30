using System.Reflection;
using Xunit.Abstractions;

namespace Newt.Simulation.Tests;

public sealed class NaturalMutationHabitatTests(ITestOutputHelper output)
{
    private const BindingFlags Private=BindingFlags.Instance|BindingFlags.NonPublic;

    public static IEnumerable<object[]> MutatingParents()
    {
        foreach(var species in Enum.GetValues<CritterSpecies>())
            if(CritterEvolution.GetEvolvedSpeciesCount(species)>0)
                foreach(var terrain in new[]{Terrain.Ocean,Terrain.Mountain})
                    foreach(var biome in new[]{Biome.Desert,Biome.Arctic,Biome.Jungle})
                        yield return [species,terrain,biome];
    }

    [Theory]
    [MemberData(nameof(MutatingParents))]
    public void EveryNaturalMutationBranchCanBeBornWithoutAnOffspringHabitatOrDietFilter(CritterSpecies parent,Terrain terrain,Biome biome)
    {
        var expected=new HashSet<CritterSpecies>();
        for(var branch=0;branch<CritterEvolution.GetEvolvedSpeciesCount(parent);branch++)
        {Assert.True(CritterEvolution.TryGetEvolvedSpecies(parent,branch,out var species));expected.Add(species);}
        var born=new HashSet<CritterSpecies>();
        for(ulong seed=1;seed<=64 && born.Count<expected.Count;seed++)
        {
            var world=new SimulationWorld(1,2,Terrain.Plains,seed){SeasonsEnabled=false,NaturalEventsEnabled=false};
            // Normal reproduction still needs a viable parent. Only the newborn's
            // terrain/biome is deliberately varied independently of its species.
            var canLive=typeof(SimulationWorld).GetMethod("CanLiveOn",Private)!;
            var viable=false;
            foreach(var candidate in new[]{Terrain.Plains,Terrain.Shallows,Terrain.Ocean,Terrain.Ice})
            {
                world.SetTerrain(new(0,0),candidate);
                if((bool)canLive.Invoke(world,[parent,0])!){viable=true;break;}
            }
            Assert.True(viable,$"No parent habitat for {parent}");
            world.SetTerrain(new(0,1),terrain);world.SetBiome(new(0,1),biome);
            var id=world.AddCritter(parent,new(0,0));
            ((int[])typeof(SimulationWorld).GetField("_energy",Private)!.GetValue(world)!)[0]=CritterNutritions.Get(parent).MaximumEnergy;
            world.AdjustEvolutionChance(CritterEvolution.MaximumChanceSteps);
            world.AdvanceOneTick();
            Assert.True(world.TryGetCritterAt(new(0,1),out var child),$"{parent} produced no child on {terrain}/{biome}");
            Assert.Contains(child.Species,expected);born.Add(child.Species);
            Assert.Equal(1,world.GetHistoricalCritterCount(child.Species));
            Assert.True(world.TryGetCritter(id,out _));
        }
        Assert.True(expected.SetEquals(born),$"Missing {string.Join(", ",expected.Except(born))} from {parent} on {terrain}/{biome}");
    }

    [Fact]
    public void DefaultEvolutionSettingsProduceEarthWormBirthsFromSeaWormsInOpenOcean()
    {
        var earth=0;var fish=0;var nautilus=0;
        for(ulong seed=1;seed<=10000;seed++)
        {
            var world=new SimulationWorld(1,2,Terrain.Ocean,seed){SeasonsEnabled=false,NaturalEventsEnabled=false};
            world.SetBiome(new(0,1),Biome.Desert);
            world.AddCritter(CritterSpecies.Worm,new(0,0));
            ((int[])typeof(SimulationWorld).GetField("_energy",Private)!.GetValue(world)!)[0]=CritterNutritions.Get(CritterSpecies.Worm).MaximumEnergy;
            world.AdvanceOneTick();
            earth+=world.GetCritterCount(CritterSpecies.EarthWorm);
            fish+=world.GetCritterCount(CritterSpecies.Fish);
            nautilus+=world.GetCritterCount(CritterSpecies.Nautilus);
        }
        output.WriteLine($"10,000 actual Sea Worm births at default evolution settings: {earth} Earth Worm, {fish} Fish, {nautilus} Nautilus mutations.");
        Assert.True(earth>0);Assert.True(fish>0);Assert.True(nautilus>0);
    }

    [Fact]
    public void AnOffshoreEarthWormMutationIsBornAndRecordedEvenIfItLaterStarves()
    {
        SimulationWorld? ocean=null;CritterId mutant=default;
        for(ulong seed=1;seed<=40 && ocean is null;seed++)
        {
            var world=new SimulationWorld(1,2,Terrain.Ocean,seed){SeasonsEnabled=false,NaturalEventsEnabled=false};
            world.AddCritter(CritterSpecies.Worm,new(0,0));
            ((int[])typeof(SimulationWorld).GetField("_energy",Private)!.GetValue(world)!)[0]=CritterNutritions.Get(CritterSpecies.Worm).MaximumEnergy;
            world.AdjustEvolutionChance(CritterEvolution.MaximumChanceSteps);world.AdvanceOneTick();
            if(!world.TryGetCritterAt(new(0,1),out var child) || child.Species is not CritterSpecies.EarthWorm)continue;
            ocean=world;mutant=child.Id;world.RemoveCritterAt(new(0,0));
        }
        Assert.NotNull(ocean);Assert.True(ocean.TryGetCritter(mutant,out _));
        Assert.Equal(1,ocean.GetHistoricalCritterCount(CritterSpecies.EarthWorm));
        var lifetime=(CritterNutritions.Get(CritterSpecies.EarthWorm).InitialEnergy*CritterNutrition.MetabolismIntervalSeconds+5)*SimulationWorld.TicksPerSecond;
        for(var tick=0;tick<lifetime;tick++)ocean.AdvanceOneTick();
        Assert.False(ocean.TryGetCritter(mutant,out _));
        Assert.Equal(1,ocean.GetHistoricalCritterCount(CritterSpecies.EarthWorm));
    }
}
