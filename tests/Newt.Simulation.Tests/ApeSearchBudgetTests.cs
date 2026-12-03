using System.Reflection;
using Newt.Simulation;

namespace Newt.Simulation.Tests;

public sealed class ApeSearchBudgetTests
{
    private const BindingFlags Private = BindingFlags.Instance | BindingFlags.NonPublic;

    [Fact]
    public void NormalMovementSchedulerStartsSettlerAfterRouteCompletes()
    {
        var world = new SimulationWorld(2400, 5, Terrain.Plains, seed: 17);
        var origin = new GridPosition(100, 2);
        var id = world.AddCritter(CritterSpecies.Ape, origin);
        var energies = (int[])typeof(SimulationWorld).GetField("_energy", Private)!.GetValue(world)!;
        energies[0] = 29; // The provisions supplied when a real settler launches.
        var targets = (Dictionary<int, (int OriginVillageTile, int TargetVillageTile)>)typeof(SimulationWorld)
            .GetField("_apeSettlerTargets", Private)!.GetValue(world)!;
        targets[id.Value] = (2 * world.Width + 100, 2 * world.Width + 1300);
        var movement = typeof(SimulationWorld).GetMethod("AdvanceCritterMovements", Private)!;
        for (var tick = 0; tick <= 3 * SimulationWorld.TicksPerSecond && world.GetCritter(0).Position == origin; tick++)
        {
            AdvanceTick(world);
            movement.Invoke(world, null);
        }
        Assert.NotEqual(origin, world.GetCritter(0).Position);
        var searches = (System.Collections.IDictionary)typeof(SimulationWorld)
            .GetField("_apeWorkerSearches", Private)!.GetValue(world)!;
        Assert.Null(searches[id.Value]);
    }

    [Fact]
    public void MovingSettlerCanBacktrackAndFinishMountainDetourWithTinySearchBudget()
    {
        var world = new SimulationWorld(60, 12, Terrain.Plains, seed: 17);
        world.AddCritter(CritterSpecies.Ape, new(10, 2));
        for (var y = 0; y < 10; y++) world.SetTerrain(new(15, y), Terrain.Mountain);
        var move = typeof(SimulationWorld).GetMethod("MoveApeSettlerToward", Private)!;
        for (var turn = 0; turn < 1000; turn++)
        {
            var before = world.GetCritter(0).Position;
            if (Math.Max(Math.Abs(before.X - 20), Math.Abs(before.Y - 2)) <= 1) break;
            AdvanceTick(world);
            typeof(SimulationWorld).GetField("_apePathBudgetTick", Private)!.SetValue(world, world.Tick);
            typeof(SimulationWorld).GetField("_apePathBudgetUsed", Private)!.SetValue(world, 4095);
            move.Invoke(world, [0, 2 * world.Width + 20]);
            var after = world.GetCritter(0).Position;
            Assert.InRange(Math.Abs(after.X - before.X), 0, 1);
            Assert.InRange(Math.Abs(after.Y - before.Y), 0, 1);
            Assert.NotEqual(Terrain.Mountain, world.GetTerrain(after));
        }
        var arrived = world.GetCritter(0).Position;
        Assert.True(Math.Max(Math.Abs(arrived.X - 20), Math.Abs(arrived.Y - 2)) <= 1);
    }

    [Fact]
    public void SettlerMovesDespiteExhaustedWorkerBudget()
    {
        var world = new SimulationWorld(2400, 5, Terrain.Plains, seed: 17);
        world.AddCritter(CritterSpecies.Ape, new(100, 2));
        typeof(SimulationWorld).GetField("_apePathBudgetTick", Private)!.SetValue(world, world.Tick);
        typeof(SimulationWorld).GetField("_apePathBudgetUsed", Private)!.SetValue(world, 4096);
        typeof(SimulationWorld).GetMethod("MoveApeSettlerToward", Private)!.Invoke(world, [0, 2 * world.Width + 1300]);
        Assert.NotEqual(new GridPosition(100, 2), world.GetCritter(0).Position);
        Assert.Equal(4096, typeof(SimulationWorld).GetField("_apePathBudgetUsed", Private)!.GetValue(world));
    }

    [Fact]
    public void InactiveWorkplacesDoNotConsumeRouteSearchAllowance()
    {
        var world = new SimulationWorld(200, 5, Terrain.Plains, seed: 17);
        world.AddCritter(CritterSpecies.Ape, new(10, 2));
        var workplaces = (Dictionary<int, int>)typeof(SimulationWorld).GetField("_apeWorkplaces", Private)!.GetValue(world)!;
        for (var id = 1000; id < 6000; id++) workplaces[id] = 0;
        var search = typeof(SimulationWorld).GetMethod("FindBudgetedApeWorkerPath", Private)!;
        object?[] args = [0, 2 * world.Width + 10, 2 * world.Width + 90, null, false, true, true];
        Assert.NotNull(search.Invoke(world, args));
        Assert.False((bool)args[4]!);
    }

    [Fact]
    public void ImpossibleSettlementSearchSharesBudgetAcrossAllSettlers()
    {
        var world = new SimulationWorld(288, 192, Terrain.Mountain, seed: 17);
        var search = typeof(SimulationWorld).GetMethod("FindDistantApeVillageSite", Private)!;
        var probes = typeof(SimulationWorld).GetProperty("ApeSettlementSiteProbes", Private)!;
        for (var i = 0; i < 20; i++) Assert.Equal(-1, search.Invoke(world, [i]));
        Assert.Equal(2048L, probes.GetValue(world));
        AdvanceTick(world);
        Assert.Equal(-1, search.Invoke(world, [0]));
        Assert.Equal(2688L, probes.GetValue(world));
    }

    [Fact]
    public void LongSettlerRouteCompletesInOneCall()
    {
        var world = new SimulationWorld(2400, 5, Terrain.Plains, seed: 17);
        world.AddCritter(CritterSpecies.Ape, new(100, 2));
        object?[] args = [0, 2 * world.Width + 100, 2 * world.Width + 1300, null, false, true, false];
        var route = (Queue<int>?)typeof(SimulationWorld).GetMethod("FindBudgetedApeWorkerPath", Private)!.Invoke(world, args);
        Assert.NotNull(route);
        Assert.False((bool)args[4]!);
        Assert.Equal(2 * world.Width + 1300, route.Last());
        Assert.True((long)typeof(SimulationWorld).GetProperty("ApePathExpandedTiles", Private)!.GetValue(world)! > 1024);
    }

    private static void AdvanceTick(SimulationWorld world) =>
        typeof(SimulationWorld).GetProperty(nameof(world.Tick))!.SetValue(world, world.Tick + 1);

    [Fact]
    public void ContinuingWorkerSearchRejectsRouteBlockedByTerrainChange()
    {
        var world = new SimulationWorld(2400, 20, Terrain.Plains, seed: 17);
        world.AddCritter(CritterSpecies.ApeLumberjack, new(100, 10));
        var search = typeof(SimulationWorld).GetMethod("FindBudgetedApeWorkerPath", Private)!;
        var start = 10 * world.Width + 100;
        var target = 10 * world.Width + 1300;
        object?[] initial = [0, start, target, null, false, false, false];
        Assert.Null(search.Invoke(world, initial));
        Assert.True((bool)initial[4]!);
        for (var y = 0; y < world.Height - 1; y++) world.SetTerrain(new(500, y), Terrain.Mountain);
        Queue<int>? route = null;
        for (var turn = 0; turn < 100 && route is null; turn++)
        {
            AdvanceTick(world);
            object?[] args = [0, start, target, null, false, false, false];
            route = (Queue<int>?)search.Invoke(world, args);
            if (route is null) Assert.True((bool)args[4]!);
        }
        Assert.NotNull(route);
        Assert.Equal(target, route.Last());
        Assert.All(route, tile => Assert.NotEqual(Terrain.Mountain,
            world.GetTerrain(new(tile % world.Width, tile / world.Width))));
    }

    [Fact]
    public void WorkerFinishesIncrementalSearchDespiteContinuousDistantBuildingChanges()
    {
        var world = new SimulationWorld(2400, 20, Terrain.Plains, seed: 17);
        world.AddCritter(CritterSpecies.ApeLumberjack, new(100, 10));
        var search = typeof(SimulationWorld).GetMethod("FindBudgetedApeWorkerPath", Private)!;
        var revision = typeof(SimulationWorld).GetField("_transportRevision", Private)!;
        Queue<int>? route = null;
        for (var turn = 0; turn < 100 && route is null; turn++)
        {
            AdvanceTick(world);
            revision.SetValue(world, (long)revision.GetValue(world)! + 1);
            object?[] args = [0, 10 * world.Width + 100, 10 * world.Width + 1300, null, false, false, false];
            route = (Queue<int>?)search.Invoke(world, args);
            if (route is null) Assert.True((bool)args[4]!);
        }
        Assert.NotNull(route);
        Assert.Equal(10 * world.Width + 1300, route.Last());
    }

    [Fact]
    public void OrdinaryWorkerRoutesShareOneTickBudget()
    {
        var world = new SimulationWorld(2400, 20, Terrain.Plains, seed: 17);
        var search = typeof(SimulationWorld).GetMethod("FindBudgetedApeWorkerPath", Private)!;
        for (var index = 0; index < 8; index++)
        {
            world.AddCritter(CritterSpecies.Ape, new(100, index + 2));
            object?[] args = [index, (index + 2) * world.Width + 100,
                (index + 2) * world.Width + 1300, null, false, false, false];
            Assert.Null(search.Invoke(world, args));
            Assert.True((bool)args[4]!);
        }
        var expanded = (long)typeof(SimulationWorld).GetProperty("ApePathExpandedTiles", Private)!.GetValue(world)!;
        Assert.InRange(expanded, 1, 4096);
    }

    [Fact]
    public void DistantCrowdDoesNotMakeSettlerRouteUnreachable()
    {
        var world = new SimulationWorld(40, 10, Terrain.Plains, seed: 17);
        world.AddCritter(CritterSpecies.Ape, new(2, 5));
        for (var y = 0; y < world.Height; y++)
            world.AddCritter(CritterSpecies.ApeTrader, new(10, y));
        var search = typeof(SimulationWorld).GetMethod("FindBudgetedApeWorkerPath", Private)!;
        object?[] args = [0, 5 * world.Width + 2, 5 * world.Width + 20, null, false, true, false];
        var route = (Queue<int>?)search.Invoke(world, args);
        Assert.NotNull(route);
        Assert.Equal(5 * world.Width + 20, route.Last());
    }

    [Fact]
    public void EverySettlerGetsSearchWorkDuringABusyTurn()
    {
        var world = new SimulationWorld(2400, 20, Terrain.Plains, seed: 17);
        var targets = (Dictionary<int, (int OriginVillageTile, int TargetVillageTile)>)typeof(SimulationWorld)
            .GetField("_apeSettlerTargets", Private)!.GetValue(world)!;
        for (var index = 0; index < 12; index++)
        {
            var id = world.AddCritter(CritterSpecies.Ape, new(100, index + 2));
            targets[id.Value] = (0, (index + 2) * world.Width + 1300);
        }
        var expanded = typeof(SimulationWorld).GetProperty("ApePathExpandedTiles", Private)!;
        var move = typeof(SimulationWorld).GetMethod("MoveApeSettlerToward", Private)!;
        for (var index = 0; index < 12; index++)
        {
            var before = (long)expanded.GetValue(world)!;
            move.Invoke(world, [index, (index + 2) * world.Width + 1300]);
            Assert.True((long)expanded.GetValue(world)! > before, $"Settler {index} was starved of search work.");
        }
        Assert.True((long)expanded.GetValue(world)! > 4096);
    }

    [Fact]
    public void AdjacentCrowdDoesNotMakeSettlerTerrainRouteUnreachable()
    {
        var world = new SimulationWorld(40, 10, Terrain.Plains, seed: 17);
        world.AddCritter(CritterSpecies.Ape, new(2, 5));
        foreach (var tile in new[] { new GridPosition(1, 5), new(3, 5), new(2, 4), new(2, 6) })
            world.AddCritter(CritterSpecies.ApeTrader, tile);
        var search = typeof(SimulationWorld).GetMethod("FindBudgetedApeWorkerPath", Private)!;
        object?[] args = [0, 5 * world.Width + 2, 5 * world.Width + 20, null, false, true, false];
        var route = (Queue<int>?)search.Invoke(world, args);
        Assert.NotNull(route);
        Assert.Equal(5 * world.Width + 20, route.Last());
    }

    [Fact]
    public void ChangingDestinationOccupancyKeepsCompletedSettlerRoute()
    {
        var world = new SimulationWorld(2400, 5, Terrain.Plains, seed: 17);
        var id = world.AddCritter(CritterSpecies.Ape, new(100, 2));
        var move = typeof(SimulationWorld).GetMethod("MoveApeSettlerToward", Private)!;
        var target = 2 * world.Width + 1300;
        move.Invoke(world, [0, target]);
        var routes = (Dictionary<int, (int, Queue<int>)>)typeof(SimulationWorld).GetField("_apeSettlerPaths", Private)!.GetValue(world)!;
        var route = routes[id.Value].Item2;
        world.AddCritter(CritterSpecies.Monkey, new(1300, 2));
        AdvanceTick(world);
        move.Invoke(world, [0, target]);
        Assert.Same(route, routes[id.Value].Item2);
    }
}
