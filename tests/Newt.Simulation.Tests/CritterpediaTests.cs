using System.Reflection;
using Newt.Game;
using Newt.Simulation;

namespace Newt.Simulation.Tests;

public sealed class CritterpediaTests
{
    private const BindingFlags Private = BindingFlags.Instance | BindingFlags.NonPublic;

    [Fact]
    public void JobsAndLifeStagesDoNotCreateExtraSpeciesOrInflateLifetimeTotals()
    {
        Assert.DoesNotContain(CritterSpecies.ApeWarrior, Critterpedia.Entries);
        Assert.DoesNotContain(CritterSpecies.ApeFarmer, Critterpedia.Entries);
        Assert.DoesNotContain(CritterSpecies.SquidEgg, Critterpedia.Entries);
        Assert.DoesNotContain(CritterSpecies.UndeadWolfDog, Critterpedia.Entries);
        Assert.Contains(CritterSpecies.Lich, Critterpedia.Entries);
        var world = new SimulationWorld(4, 4, Terrain.Plains);
        typeof(SimulationWorld).GetMethod("AddCritterUnchecked", Private)!.Invoke(world,
            [CritterSpecies.Ape, new GridPosition(0, 0), 0, false]);
        foreach (var form in new[] { CritterSpecies.ApeFarmer, CritterSpecies.ApeWarrior, CritterSpecies.ApeTrader,
                     CritterSpecies.ApeTraderSailor, CritterSpecies.Ape, CritterSpecies.ApeFarmer })
            typeof(SimulationWorld).GetMethod("ChangeCritterSpecies", Private)!.Invoke(world, [0, form, true, false]);
        Assert.Equal(1, world.GetBiologicalSpeciesCount(CritterSpecies.Ape));
        Assert.Equal(1, world.GetHistoricalSpeciesCount(CritterSpecies.Ape));
        var found = new PopulationCounts.ClickCycle().Find(world, CritterSpecies.Ape, PopulationCounts.Selection.BiologicalSpecies);
        Assert.NotNull(found);
        Assert.Equal(CritterSpecies.ApeFarmer, found.Value.Species);
        world.RemoveCritterAt(new(0, 0));
        Assert.Equal(0, world.GetBiologicalSpeciesCount(CritterSpecies.Ape));
        Assert.Equal(1, world.GetHistoricalSpeciesCount(CritterSpecies.Ape));
    }

    [Theory]
    [InlineData("ape-warrior-red-veteran.png", CritterSpecies.Ape)]
    [InlineData("ape-sailor-warrior-blue-veteran.png", CritterSpecies.Ape)]
    [InlineData("ape-albino-farmer-sailor.png", CritterSpecies.Ape)]
    [InlineData("sick-ape-albino.png", CritterSpecies.Ape)]
    [InlineData("undead-ape-albino.png", CritterSpecies.UndeadApe)]
    [InlineData("ape-pirate-veteran-yellow.png", CritterSpecies.Ape)]
    [InlineData("vampire-colonist-sailor.png", CritterSpecies.Vampire)]
    [InlineData("wolf-dog.png", CritterSpecies.Dog)]
    [InlineData("undead-wolf-dog.png", CritterSpecies.UndeadDog)]
    [InlineData("undead-wolf.png", CritterSpecies.UndeadWolf)]
    [InlineData("undead-warrior.png", CritterSpecies.UndeadApe)]
    [InlineData("squid_egg.png", CritterSpecies.Squid)]
    [InlineData("ancient-custodian.png", CritterSpecies.Custodian)]
    public void SpriteFilesBelongToTheirSpeciesGallery(string file, CritterSpecies expected) =>
        Assert.Equal(expected, Critterpedia.SpriteSpecies(file));

    [Fact]
    public void UndeadFormASeparateTreeWithoutLivingAncestors()
    {
        Assert.Null(Critterpedia.Parent(CritterSpecies.UndeadApe));
        foreach (var species in Critterpedia.Entries.Where(Critterpedia.IsUndead))
        {
            var current = species;
            while (Critterpedia.Parent(current) is { } parent)
            {
                Assert.True(Critterpedia.IsUndead(parent));
                current = parent;
            }
            Assert.Equal(CritterSpecies.UndeadApe, current);
        }
        Assert.True(Critterpedia.Nodes.Where(n => Critterpedia.IsUndead(n.Species)).Min(n => n.Row) >
            Critterpedia.Nodes.Where(n => !Critterpedia.IsUndead(n.Species)).Max(n => n.Row));
    }

    [Fact]
    public void TreeContainsEverySpeciesExactlyOnceWithoutCycles()
    {
        Assert.Equal(Critterpedia.Entries.Order(), Critterpedia.Nodes.Select(n => n.Species).Order());
        foreach (var species in Critterpedia.Entries)
        {
            var seen = new HashSet<CritterSpecies> { species };
            var current = species;
            while (Critterpedia.Parent(current) is { } parent)
            {
                Assert.True(seen.Add(parent), $"Cycle at {species}");
                current = parent;
            }
            Assert.True(SimulationWorld.GetSpeciesMovementSeconds(Critterpedia.BaseSpecies(species)) > 0);
            Assert.False(string.IsNullOrWhiteSpace(Critterpedia.Traits(species)));
        }
        Assert.True((int)Critterpedia.Species.Max() < 64);
    }

    [Fact]
    public void HistoryRetainsDeadIndividualsAndSeparatesWorlds()
    {
        var world = new SimulationWorld(3, 3, Terrain.Plains);
        world.AddCritter(CritterSpecies.Deer, new(0, 0));
        world.AddCritter(CritterSpecies.Deer, new(1, 0));
        Assert.Equal(2, world.GetHistoricalCritterCount(CritterSpecies.Deer));
        typeof(SimulationWorld).GetMethod("RemoveCritterAt", Private)!.Invoke(world, [new GridPosition(0, 0)]);
        Assert.Equal(1, world.GetCritterCount(CritterSpecies.Deer));
        Assert.Equal(2, world.GetHistoricalCritterCount(CritterSpecies.Deer));
        world.AddCritter(CritterSpecies.Deer, new(0, 0));
        Assert.Equal(3, world.GetHistoricalCritterCount(CritterSpecies.Deer));
        Assert.Equal(0, new SimulationWorld(3, 3, Terrain.Plains).GetHistoricalCritterCount(CritterSpecies.Deer));
    }

    [Fact]
    public void RepeatedTransformationsCountAnIndividualOnlyOnceInEachForm()
    {
        var world = new SimulationWorld(3, 3, Terrain.Plains);
        world.AddCritter(CritterSpecies.Deer, new(0, 0));
        Assert.True(world.TryEvolveCritterAt(new(0, 0)));
        Assert.True(world.TryDevolveCritterAt(new(0, 0)));
        Assert.True(world.TryEvolveCritterAt(new(0, 0)));
        Assert.Equal(1, world.GetHistoricalCritterCount(CritterSpecies.Deer));
        Assert.Equal(1, world.GetHistoricalCritterCount(CritterSpecies.Elk));
    }

    [Fact]
    public void ExactSpeciesCameraSelectionDoesNotMergeTraderTravelForms()
    {
        var world = new SimulationWorld(4, 4, Terrain.Plains);
        typeof(SimulationWorld).GetMethod("AddCritterUnchecked", Private)!.Invoke(world,
            [CritterSpecies.ApeTraderSailor, new GridPosition(0, 0), 0, false]);
        typeof(SimulationWorld).GetMethod("AddCritterUnchecked", Private)!.Invoke(world,
            [CritterSpecies.ApeTrader, new GridPosition(1, 0), 1, false]);
        var target = new PopulationCounts.ClickCycle().Find(world, CritterSpecies.ApeTraderSailor, PopulationCounts.Selection.ExactSpecies);
        Assert.NotNull(target);
        Assert.Equal(CritterSpecies.ApeTraderSailor, target.Value.Species);
    }
}
