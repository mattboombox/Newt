using System.Reflection;
using Newt.Simulation;

namespace Newt.Simulation.Tests;

public sealed class LichEscortRecallTests
{
    private const BindingFlags Private = BindingFlags.Instance | BindingFlags.NonPublic;
    private static SimulationWorld World() => new(60, 40, Terrain.Plains, seed: 17);
    private static void Move(SimulationWorld world, CritterId id, GridPosition tile)
    {
        var index = Enumerable.Range(0, world.CritterCount).Single(i => world.GetCritter(i).Id == id);
        Assert.True((bool)typeof(SimulationWorld).GetMethod("MoveCritter", Private)!
            .Invoke(world, [index, tile.Y * world.Width + tile.X, tile, false])!);
    }
    private static void Tick(SimulationWorld world, long tick) =>
        typeof(SimulationWorld).GetProperty(nameof(world.Tick))!.SetValue(world, tick);

    [Fact]
    public void DistantEscortsRecallWithArrivalEffectsAndRespectCooldown()
    {
        var world = World();
        var lich = world.AddCritter(CritterSpecies.Lich, new(5, 5));
        var escorts = world.GetLichEscort(lich);
        Move(world, lich, new(30, 20));
        var arrivals = new List<GridPosition>();
        world.CritterTeleported += arrivals.Add;
        world.AdvanceLichEscortRecall();
        Assert.Equal(4, arrivals.Count);
        Assert.Equal(4, arrivals.Distinct().Count());
        Assert.Equal(0, world.ActiveImpactWaveCount);
        foreach (var id in escorts)
        {
            Assert.True(world.TryGetCritter(id, out var member));
            Assert.InRange(Math.Abs(member.Position.X - 30) + Math.Abs(member.Position.Y - 20), 1, 6);
            Assert.Contains(member.Position, arrivals);
            Assert.True(world.TryGetCritterAt(member.Position, out var occupant));
            Assert.Equal(id, occupant.Id);
        }
        Move(world, lich, new(5, 5));
        arrivals.Clear();
        Tick(world, SimulationWorld.LichEscortRecallCooldownTicks - SimulationWorld.TicksPerSecond);
        world.AdvanceLichEscortRecall();
        Assert.Empty(arrivals);
        Tick(world, SimulationWorld.LichEscortRecallCooldownTicks);
        world.AdvanceLichEscortRecall();
        Assert.Equal(4, arrivals.Count);
    }

    [Fact]
    public void OneNearbyEscortPreventsRecallAndNoEscortsCreatesNothing()
    {
        var world = World();
        var lich = world.AddCritter(CritterSpecies.Lich, new(5, 5));
        var escorts = world.GetLichEscort(lich);
        Move(world, lich, new(30, 20));
        Move(world, escorts[0], new(31, 20));
        var arrivals = new List<GridPosition>();
        world.CritterTeleported += arrivals.Add;
        world.AdvanceLichEscortRecall();
        Assert.Empty(arrivals);
        foreach (var id in escorts)
            if (world.TryGetCritter(id, out var member)) world.RemoveCritterAt(member.Position);
        var before = world.CritterCount;
        world.AdvanceLichEscortRecall();
        Assert.Equal(before, world.CritterCount);
        Assert.Empty(arrivals);
    }

    [Fact]
    public void BlockedRecallDoesNotOverwriteOccupantsOrConsumeCooldown()
    {
        var world = World();
        var lich = world.AddCritter(CritterSpecies.Lich, new(5, 5));
        Move(world, lich, new(30, 20));
        for (var y = 17; y <= 23; y++)
        for (var x = 27; x <= 33; x++)
            if (x != 30 || y != 20) world.SetTerrain(new(x, y), Terrain.MegaWall);
        var arrivals = new List<GridPosition>();
        world.CritterTeleported += arrivals.Add;
        world.AdvanceLichEscortRecall();
        Assert.Empty(arrivals);
        world.SetTerrain(new(31, 20), Terrain.Plains);
        var blocker = world.AddCritter(CritterSpecies.Deer, new(31, 20));
        world.AdvanceLichEscortRecall();
        Assert.Empty(arrivals);
        Assert.True(world.TryGetCritter(blocker, out var deer));
        Assert.Equal(new GridPosition(31, 20), deer.Position);
        world.RemoveCritterAt(deer.Position);
        world.AdvanceLichEscortRecall();
        Assert.Equal(new GridPosition(31, 20), Assert.Single(arrivals));
    }
}
