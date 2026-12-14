using System.Reflection;
using Newt.Simulation;

namespace Newt.Simulation.Tests;

public sealed class RoyalGuardWarEscortTests
{
    [Theory]
    [InlineData(CritterSpecies.ApeKing, false)]
    [InlineData(CritterSpecies.ApeQueen, false)]
    [InlineData(CritterSpecies.ApeKing, true)]
    [InlineData(CritterSpecies.ApeQueen, true)]
    public void GuardFollowsMonarchInsteadOfWarDestination(CritterSpecies monarchSpecies, bool defending)
    {
        var world = new SimulationWorld(80, 30, Terrain.Plains, seed: 17);
        var home = new GridPosition(30, 10);
        var enemy = new GridPosition(55, 10);
        foreach (var tile in Enumerable.Range(0, 2400))
            world.SetBiome(new(tile % 80, tile / 80), Biome.Grassland);
        Assert.True(world.TrySpawnTestApeVillage(home));
        Assert.True(world.TrySpawnTestApeVillage(enemy));
        foreach (var c in Enumerable.Range(0, world.CritterCount).Select(world.GetCritter).ToArray())
            world.RemoveCritterAt(c.Position);
        const BindingFlags flags = BindingFlags.Instance | BindingFlags.NonPublic;
        var homes = (Dictionary<int, int>)typeof(SimulationWorld).GetField("_apeVillageHomes", flags)!.GetValue(world)!;
        var monarch = world.AddCritter(monarchSpecies, new(10, 10));
        var guard = world.AddCritter(CritterSpecies.ApeRoyalGuard, new(20, 10));
        homes[monarch.Value] = homes[guard.Value] = 830;
        var opponent = world.AddCritter(CritterSpecies.ApeWarrior, enemy);
        homes[opponent.Value] = 855;
        var cultures = (Dictionary<int, ApeCulture>)typeof(SimulationWorld).GetField("_apeVillageCultures", flags)!.GetValue(world)!;
        cultures[830] = ApeCulture.Monarchy;
        Assert.True(WarTestSetup.StartFundedWar(world,defending ? enemy : home, defending ? home : enemy));
        var move = typeof(SimulationWorld).GetMethod("TryMoveWarApe", flags)!;
        var index = Enumerable.Range(0, world.CritterCount).Single(i => world.GetCritter(i).Id == guard);
        move.Invoke(world, [index, null]);
        Assert.True(world.TryGetCritter(guard, out var after));
        Assert.True(after.Position.X < 20);
        for (var turn = 0; turn < 20; turn++) move.Invoke(world, [index, null]);
        Assert.True(world.TryGetCritter(guard, out after));
        Assert.InRange(Math.Abs(after.Position.X - 10) + Math.Abs(after.Position.Y - 10), 1, 2);
        var besideMonarch = after.Position;
        move.Invoke(world, [index, null]);
        Assert.Equal(besideMonarch, world.GetCritter(index).Position);
    }
}
