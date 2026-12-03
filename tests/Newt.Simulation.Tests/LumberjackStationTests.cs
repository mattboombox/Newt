using System.Reflection;
using Newt.Simulation;

namespace Newt.Simulation.Tests;

public sealed class LumberjackStationTests
{
    [Theory]
    [InlineData(1)]
    [InlineData(12)]
    public void LumberjackReturnsToAndStaysOnAssignedCampInsteadOfHunting(int energy)
    {
        const BindingFlags flags = BindingFlags.Instance | BindingFlags.NonPublic;
        var world = new SimulationWorld(40, 30, Terrain.Plains) { ApeVillageMergingEnabled = false };
        NaturalEvents.SetEnabled(world, false);
        for (var y = 0; y < world.Height; y++)
        for (var x = 0; x < world.Width; x++) world.SetBiome(new(x, y), Biome.Grassland);
        var village = new GridPosition(10, 10);
        Assert.True(world.TrySpawnTestApeVillage(village));
        var home = village.Y * world.Width + village.X;
        Assert.True(world.TryBuildApeStructure(home, ApeStructureKind.LumberCamp));
        var camp = Enumerable.Range(0, world.Width * world.Height).Select(tile => new GridPosition(tile % world.Width, tile / world.Width))
            .Single(position => world.GetApeStructure(position) is ApeStructureKind.LumberCamp);
        var recruit = typeof(SimulationWorld).GetMethod("AdvanceApeLumberjackRecruitment", flags)!;
        recruit.Invoke(world, [home, camp.Y * world.Width + camp.X]);
        typeof(SimulationWorld).GetProperty(nameof(world.Tick))!.SetValue(world, 31L * SimulationWorld.TicksPerSecond);
        recruit.Invoke(world, [home, camp.Y * world.Width + camp.X]);
        var worker = Enumerable.Range(0, world.CritterCount).Single(index => world.GetCritter(index).Species is CritterSpecies.ApeLumberjack);
        ((int[])typeof(SimulationWorld).GetField("_energy", flags)!.GetValue(world)!)[worker] = energy;
        var movement = typeof(SimulationWorld).GetMethod("TryMoveApe", flags)!;
        for (var step = 0; step < 20 && world.GetCritter(worker).Position != camp; step++)
            movement.Invoke(world, [worker, null]);
        Assert.Equal(camp, world.GetCritter(worker).Position);
        var prey = new GridPosition(camp.X + 1, camp.Y);
        world.RemoveCritterAt(prey);
        world.AddCritter(CritterSpecies.Deer, prey);
        for (var step = 0; step < 10; step++)
        {
            Assert.Null(movement.Invoke(world, [worker, null]));
            Assert.Equal(camp, world.GetCritter(worker).Position);
        }
    }
}
