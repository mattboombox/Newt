using System.Reflection;
using Newt.Simulation;

namespace Newt.Simulation.Tests;

public sealed class CrossHabitatEvolutionTests
{
    [Fact]
    public void MutantFishDoNotPreferWaterWhileOrdinaryFishBreedingStillDoes()
    {
        var landMutants=0;
        for(ulong seed=1;seed<=64;seed++)
        foreach(var parentSpecies in new[]{CritterSpecies.Worm,CritterSpecies.Fish})
        {
            var world=new SimulationWorld(3,3,Terrain.Plains,seed);
            world.SetTerrain(new(1,1),Terrain.Shallows);world.SetTerrain(new(0,0),Terrain.Ocean);
            world.AddCritter(parentSpecies,new(1,1));
            var tile=(GridPosition?)typeof(SimulationWorld).GetMethod("FindBirthPosition",BindingFlags.Instance|BindingFlags.NonPublic)!
                .Invoke(world,[0,CritterSpecies.Fish,new HashSet<GridPosition>()]);
            Assert.NotNull(tile);
            if(parentSpecies is CritterSpecies.Fish)Assert.Equal(new(0,0),tile);
            else if(world.GetTerrain(tile.Value) is Terrain.Plains)landMutants++;
        }
        Assert.True(landMutants>0);
    }

    [Theory]
    [InlineData(CritterSpecies.Worm,CritterSpecies.EarthWorm,Terrain.Ocean)]
    [InlineData(CritterSpecies.SeaScorpion,CritterSpecies.MegaSpider,Terrain.Ocean)]
    [InlineData(CritterSpecies.Therapsid,CritterSpecies.ToothedWhale,Terrain.Plains)]
    public void MutantsAreBornEvenWhenEveryFreeTileIsUnsuitable(CritterSpecies species,CritterSpecies mutant,Terrain terrain)
    {
        var births=0;
        for(ulong seed=1;seed<=40;seed++)
        {
            var world=new SimulationWorld(1,2,terrain,seed){SeasonsEnabled=false,NaturalEventsEnabled=false};
            world.AdjustEvolutionChance(CritterEvolution.MaximumChanceSteps);
            var parent=world.AddCritter(species,new(0,0));var nutrition=CritterNutritions.Get(species);
            ((int[])typeof(SimulationWorld).GetField("_energy",BindingFlags.Instance|BindingFlags.NonPublic)!.GetValue(world)!)[0]=nutrition.MaximumEnergy;
            world.AdvanceOneTick();
            if(!world.TryGetCritterAt(new(0,1),out var child) || child.Species!=mutant)continue;
            births++;Assert.True(world.TryGetCritter(parent,out var after));
            Assert.Equal(nutrition.MaximumEnergy-nutrition.ReproductionCost,after.Energy);
        }
        Assert.True(births>0);
    }

    [Theory]
    [InlineData(Terrain.Ocean)]
    [InlineData(Terrain.Plains)]
    [InlineData(Terrain.Mountain)]
    public void DesertConversionDoesNotRequireSuitableTerrainForTheNewTail(Terrain tailTerrain)
    {
        var world=new SimulationWorld(1,2,Terrain.Plains,42){SeasonsEnabled=false,NaturalEventsEnabled=false};
        world.SetBiome(new(0,0),Biome.Desert);world.SetTerrain(new(0,1),tailTerrain);
        var id=world.AddCritter(CritterSpecies.EarthWorm,new(0,0));
        var convert=typeof(SimulationWorld).GetMethod("TryConvertDesertWorm",BindingFlags.Instance|BindingFlags.NonPublic)!;
        var converted=false;
        for(var attempt=0;attempt<10000 && !converted;attempt++)converted=(bool)convert.Invoke(world,[0])!;
        Assert.True(converted);Assert.True(world.TryGetCritter(id,out var worm));Assert.Equal(CritterSpecies.Sandworm,worm.Species);
        Assert.True(world.TryGetSandwormSegment(new(0,1),out var segment));Assert.Equal(id,segment.Worm);
        // Mutation ignores terrain, but the new animal gets time to recover.
        typeof(SimulationWorld).GetMethod("AdvanceSandworms",BindingFlags.Instance|BindingFlags.NonPublic)!.Invoke(world,null);
        Assert.True(world.TryGetCritter(id,out _));
        for(var tick=0;tick<SimulationWorld.SandwormUnsuitableTerrainGraceTicks;tick++)world.AdvanceOneTick();
        Assert.False(world.TryGetCritter(id,out _));
    }

    [Fact]
    public void DesertIsStillRequiredButWaterDoesNotVetoTheMutation()
    {
        var world=new SimulationWorld(1,2,Terrain.Ocean,42);
        Assert.True(world.TrySpawnCritter(CritterSpecies.EarthWorm,new(0,0)));
        var id=world.GetCritter(0).Id;
        var convert=typeof(SimulationWorld).GetMethod("TryConvertDesertWorm",BindingFlags.Instance|BindingFlags.NonPublic)!;
        for(var attempt=0;attempt<1000;attempt++)Assert.False((bool)convert.Invoke(world,[0])!);
        // A player-edited desert biome on water still triggers a doomed mutation.
        world.SetBiome(new(0,0),Biome.Desert);
        var changed=false;
        for(var attempt=0;attempt<10000 && !changed;attempt++)changed=(bool)convert.Invoke(world,[0])!;
        Assert.True(changed);Assert.True(world.TryGetCritter(id,out var mutant));Assert.Equal(CritterSpecies.Sandworm,mutant.Species);
    }

    [Fact]
    public void MutationBirthPositionsStillRespectOccupancyAndReservations()
    {
        var world=new SimulationWorld(2,1,Terrain.Plains,42);
        world.AddCritter(CritterSpecies.Custodian,new(0,0));
        var find=typeof(SimulationWorld).GetMethod("FindBirthPosition",BindingFlags.Instance|BindingFlags.NonPublic)!;
        Assert.Null(find.Invoke(world,[0,CritterSpecies.Fish,new HashSet<GridPosition>{new(1,0)}]));
        world.AddCritter(CritterSpecies.Deer,new(1,0));
        Assert.Null(find.Invoke(world,[0,CritterSpecies.Fish,new HashSet<GridPosition>()]));
    }
    [Theory]
    [InlineData(Terrain.Plains)]
    [InlineData(Terrain.Ocean)]
    public void EverySpeciesCanHaveABirthPositionOutsideItsHabitat(Terrain terrain)
    {
        foreach (var species in Enum.GetValues<CritterSpecies>())
        {
            var world = new SimulationWorld(1, 2, terrain, seed: 17);
            world.AddCritter(CritterSpecies.Custodian, new(0, 0));
            var position = (GridPosition?)typeof(SimulationWorld)
                .GetMethod("FindBirthPosition", BindingFlags.Instance | BindingFlags.NonPublic)!
                .Invoke(world, [0, species, new HashSet<GridPosition>()]);
            Assert.Equal(new GridPosition(0, 1), position);
        }
    }

    [Theory]
    [InlineData(Terrain.Plains, true)]
    [InlineData(Terrain.Ocean, true)]
    [InlineData(Terrain.Plains, false)]
    [InlineData(Terrain.Ocean, false)]
    public void EveryEvolutionAndDevolutionIgnoresCurrentHabitat(Terrain terrain, bool evolve)
    {
        foreach (var species in Enum.GetValues<CritterSpecies>())
        {
            var world = new SimulationWorld(3, 2, terrain, seed: 17);
            var position = new GridPosition(0, 0);
            if (species is CritterSpecies.Sandworm)
            {
                foreach (var tile in new[] { position, new GridPosition(0, 1) })
                {
                    world.SetTerrain(tile, Terrain.Plains);
                    world.SetBiome(tile, Biome.Desert);
                }
            }
            Assert.True(world.TrySpawnCritter(species, position));
            world.SetTerrain(position, terrain);
            var original = world.GetCritter(0).Species;
            if (evolve && CritterEvolution.GetEvolvedSpeciesCount(original) > 0)
            {
                Assert.True(world.TryEvolveCritterAt(position), original.ToString());
                Assert.Equal(position, world.GetCritter(0).Position);
                Assert.NotEqual(original, world.GetCritter(0).Species);
            }
            if (!evolve && CritterEvolution.TryGetDevolvedSpecies(original, out var ancestor))
            {
                Assert.True(world.TryDevolveCritterAt(position), original.ToString());
                Assert.Equal(ancestor, world.GetCritter(0).Species);
            }
        }
    }

    [Fact]
    public void TherapsidsGiveBirthToWhalesOnLandAndPayReproductionCost()
    {
        var whaleBirths = 0;
        for (ulong seed = 1; seed <= 40; seed++)
        {
            var world = new SimulationWorld(1, 2, Terrain.Plains, seed);
            world.SeasonsEnabled = false;
            NaturalEvents.SetEnabled(world, false);
            world.AdjustEvolutionChance(CritterEvolution.MaximumChanceSteps);
            var parent = world.AddCritter(CritterSpecies.Therapsid, new(0, 0));
            var nutrition = CritterNutritions.Get(CritterSpecies.Therapsid);
            var energies = (int[])typeof(SimulationWorld)
                .GetField("_energy", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(world)!;
            energies[0] = nutrition.MaximumEnergy;
            world.AdvanceOneTick();
            Assert.Equal(2, world.CritterCount);
            Assert.True(world.TryGetCritter(parent, out var after));
            Assert.Equal(nutrition.MaximumEnergy - nutrition.ReproductionCost, after.Energy);
            whaleBirths += world.GetCritterCount(CritterSpecies.ToothedWhale);
        }
        Assert.True(whaleBirths > 0);
    }
}
