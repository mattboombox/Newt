using System.Reflection;
using Newt.Game;

namespace Newt.Simulation.Tests;

public sealed class BarbarianCatalogTests
{
    [Fact]
    public void BarbarianEntriesCountUniqueIndividualsAndKeepHistoryAfterDeath()
    {
        var world = new SimulationWorld(24, 24, Terrain.Plains, 42) { NaturalEventsEnabled = false };
        for (var y = 0; y < world.Height; y++)
        for (var x = 0; x < world.Width; x++) world.SetBiome(new(x, y), Biome.Grassland);
        GridPosition camp = new(12, 12);
        Assert.True(world.TrySpawnBarbarianApeVillage(camp));
        Assert.Equal(9, world.BarbarianWarriorCount);
        Assert.Equal(1, world.BarbarianChieftainCount);
        Assert.Equal(9, world.HistoricalBarbarianWarriorCount);
        Assert.Equal(1, world.HistoricalBarbarianChieftainCount);
        var cycle = new PopulationCounts.ClickCycle();
        var fighter = cycle.Find(world, CritterSpecies.ApeWarrior, PopulationCounts.Selection.BarbarianWarriors)!.Value;
        var chief = cycle.Find(world, CritterSpecies.ApeChieftain, PopulationCounts.Selection.BarbarianChiefs)!.Value;
        Assert.True(world.IsBarbarianWarrior(fighter.Id));
        Assert.Equal(CritterSpecies.ApeChieftain, chief.Species);
        var setHome = typeof(SimulationWorld).GetMethod("SetApeVillageHome", BindingFlags.Instance | BindingFlags.NonPublic)!;
        for (var i = 0; i < 3; i++) setHome.Invoke(world, [fighter.Id.Value, camp.Y * world.Width + camp.X]);
        Assert.Equal(9, world.BarbarianWarriorCount);
        Assert.Equal(9, world.HistoricalBarbarianWarriorCount);
        world.RemoveCritterAt(fighter.Position);
        world.RemoveCritterAt(chief.Position);
        Assert.Equal(8, world.BarbarianWarriorCount);
        Assert.Equal(0, world.BarbarianChieftainCount);
        Assert.Equal(9, world.HistoricalBarbarianWarriorCount);
        Assert.Equal(1, world.HistoricalBarbarianChieftainCount);
        world.RemoveApeStructureAt(camp);
        Assert.Equal(0, world.BarbarianWarriorCount);
        Assert.Equal(0, world.BarbarianChieftainCount);
        Assert.Equal(9, world.HistoricalBarbarianWarriorCount);
    }
}
