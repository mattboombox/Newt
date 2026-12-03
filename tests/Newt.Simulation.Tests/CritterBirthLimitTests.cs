using System.Reflection;
using Newt.Simulation;

namespace Newt.Simulation.Tests;

public sealed class CritterBirthLimitTests
{
    private const BindingFlags Private = BindingFlags.Instance | BindingFlags.NonPublic;

    [Theory]
    [InlineData(CritterSpecies.Ape, 1, 3)]
    [InlineData(CritterSpecies.Wolf, 2, 5)]
    [InlineData(CritterSpecies.Therapsid, 2, 5)]
    [InlineData(CritterSpecies.Squid, 2, 5)]
    public void StableIdsGiveVariedLimitsInTheSpeciesRange(CritterSpecies species, int minimum, int maximum)
    {
        var limits = Enumerable.Range(1, 100).Select(id => SimulationWorld.GetCritterBirthLimit(new(id), species)).ToArray();
        Assert.All(limits, limit => Assert.InRange(limit, minimum, maximum));
        Assert.Equal(maximum - minimum + 1, limits.Distinct().Count());
        Assert.Equal(limits, Enumerable.Range(1, 100).Select(id => SimulationWorld.GetCritterBirthLimit(new(id), species)));
        if (species is CritterSpecies.Ape)
            Assert.Equal(limits, Enumerable.Range(1, 100).Select(id => SimulationWorld.GetCritterBirthLimit(new(id), CritterSpecies.ApeWarrior)));
    }

    [Theory]
    [InlineData(CritterSpecies.Ape)]
    [InlineData(CritterSpecies.Therapsid)]
    [InlineData(CritterSpecies.Deer)]
    public void RefeedingCannotBypassPredatorLifetimeLimitButHerbivoresKeepBreeding(CritterSpecies species)
    {
        var world = World();
        CritterId parent;
        if (species is CritterSpecies.Ape)
        {
            Assert.True(world.TrySpawnTestApeVillage(new(10, 10)));
            parent = world.GetCritter(0).Id;
            world.RemoveCritterAt(world.GetCritter(1).Position);
        }
        else parent = world.AddCritter(species, new(10, 10));
        var births = 0;
        for (var attempt = 0; attempt < 9; attempt++)
        {
            Ready(world);
            typeof(SimulationWorld).GetMethod("AdvanceCritterLifecycles", Private)!.Invoke(world, null);
            births += world.CritterCount - 1;
            if (species is CritterSpecies.Ape && attempt == 0)
                typeof(SimulationWorld).GetMethod("ChangeCritterSpecies", Private)!.Invoke(world,
                    [0, CritterSpecies.ApeFarmer, true, true]);
            foreach (var child in Enumerable.Range(0, world.CritterCount).Select(world.GetCritter)
                .Where(critter => critter.Id != parent).ToArray()) world.RemoveCritterAt(child.Position);
        }
        Assert.Equal(species is CritterSpecies.Deer ? 9 : SimulationWorld.GetCritterBirthLimit(parent, species), births);
        Ready(world);
        Assert.True(world.TryGetCritter(parent, out var exhausted));
        Assert.Equal(species is CritterSpecies.Deer, exhausted.CanReproduce);
        Assert.Equal(species is CritterSpecies.Deer ? (int?)null : 0, exhausted.BirthsRemaining);
    }

    [Fact]
    public void BlockedBirthDoesNotConsumeLifetimeBudget()
    {
        var world = World();
        var parent = world.AddCritter(CritterSpecies.Therapsid, new(10, 10));
        for (var y = 9; y <= 11; y++)
        for (var x = 9; x <= 11; x++)
            if (x != 10 || y != 10) world.AddCritter(CritterSpecies.Deer, new(x, y));
        Ready(world);
        typeof(SimulationWorld).GetMethod("AdvanceCritterLifecycles", Private)!.Invoke(world, null);
        var counts = (Dictionary<int, int>)typeof(SimulationWorld).GetField("_critterBirthCounts", Private)!.GetValue(world)!;
        Assert.False(counts.ContainsKey(parent.Value));
        world.RemoveCritterAt(new(9, 10));
        Ready(world);
        typeof(SimulationWorld).GetMethod("AdvanceCritterLifecycles", Private)!.Invoke(world, null);
        Assert.Equal(1, counts[parent.Value]);
    }

    private static SimulationWorld World()
    {
        var world = new SimulationWorld(40, 30, Terrain.Plains) { ApeVillageMergingEnabled = false };
        NaturalEvents.SetEnabled(world, false);
        for (var y = 0; y < world.Height; y++)
        for (var x = 0; x < world.Width; x++) world.SetBiome(new(x, y), Biome.Grassland);
        return world;
    }

    private static void Ready(SimulationWorld world)
    {
        var energies = (int[])typeof(SimulationWorld).GetField("_energy", Private)!.GetValue(world)!;
        energies[0] = CritterNutritions.Get(world.GetCritter(0).Species).ReproductionThreshold;
        Array.Fill((long[])typeof(SimulationWorld).GetField("_nextMetabolismTicks", Private)!.GetValue(world)!, long.MaxValue);
    }
}
