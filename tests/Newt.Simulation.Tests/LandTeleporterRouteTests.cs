using System.Reflection;
using Newt.Simulation;

namespace Newt.Simulation.Tests;

public sealed class LandTeleporterRouteTests
{
    private const BindingFlags Private = BindingFlags.Instance | BindingFlags.NonPublic;
    private static readonly GridPosition First = new(8, 15), Second = new(48, 15);
    private static readonly GridPosition Entry = new(14, 15), Exit = new(42, 15);
    private static int Tile(SimulationWorld world, GridPosition p) => p.Y * world.Width + p.X;
    private static SimulationWorld World()
    {
        var world = new SimulationWorld(64, 30, Terrain.Ocean, seed: 17)
            { SeasonsEnabled = false, ApeVillageMergingEnabled = false };
        NaturalEvents.SetEnabled(world, false);
        for (var y = 3; y < 27; y++)
        foreach (var x in Enumerable.Range(2, 14).Concat(Enumerable.Range(40, 16)))
        {
            world.SetTerrain(new(x, y), Terrain.Plains);
            world.SetBiome(new(x, y), Biome.Grassland);
        }
        Assert.True(world.TrySpawnTestApeVillage(First));
        Assert.True(world.TrySpawnTestApeVillage(Second));
        Assert.True(world.TryPlaceTeleporter(Entry));
        Assert.True(world.TryPlaceTeleporter(Exit));
        return world;
    }
    private static CritterSnapshot Snapshot(SimulationWorld world, CritterId id)
    { Assert.True(world.TryGetCritter(id, out var critter)); return critter; }
    private static void ClearCritters(SimulationWorld world)
    { while (world.CritterCount > 0) world.RemoveCritterAt(world.GetCritter(0).Position); }
    private static GridPosition Market(SimulationWorld world, GridPosition village) =>
        Enumerable.Range(0, world.Width * world.Height).Select(tile => new GridPosition(tile % world.Width, tile / world.Width))
            .Single(p => world.GetApeStructure(p) is ApeStructureKind.Market && world.GetApeStructureVillage(p) == village);
    private static CritterId Trader(SimulationWorld world)
    {
        Assert.True(world.TryConnectVillageRoad(First, Second, out _));
        ClearCritters(world);
        world.StoreApeVillageFood(First, 10);
        Assert.True(world.TryRecruitApeMarketTrader(Tile(world, Market(world, First))));
        return Enumerable.Range(0, world.CritterCount).Select(world.GetCritter)
            .Single(c => c.Species is CritterSpecies.ApeTrader).Id;
    }

    [Fact]
    public void RoadsUseVirtualLandPortalLinksAndTraderEscortsArriveTogether()
    {
        var world = World();
        Assert.True(world.TryPlaceTeleporter(new(42, 8))); // A different exit must not be selected randomly.
        var trader = Trader(world);
        var guard = world.GetTraderWarrior(trader)!.Value;
        var arrivals = new List<GridPosition>();
        world.CritterTeleported += arrivals.Add;
        for (var step = 0; step < 100 && arrivals.Count == 0; step++) world.MoveApeTrader(trader);
        Assert.Equal(Exit, Snapshot(world, trader).Position);
        Assert.Equal(2, arrivals.Count);
        Assert.Contains(Exit, arrivals);
        var escort = Snapshot(world, guard).Position;
        Assert.InRange(Math.Abs(escort.X - Exit.X) + Math.Abs(escort.Y - Exit.Y), 1, 2);
        Assert.Contains(escort, arrivals);
        for (var x = 16; x < 40; x++) Assert.Equal(RiverConnection.None, world.GetRoadConnections(new(x, 15)));
        var destination = Market(world, Second);
        for (var step = 0; step < 100 && Snapshot(world, trader).Position != destination; step++) world.MoveApeTrader(trader);
        Assert.Equal(destination, Snapshot(world, trader).Position);
        Assert.True(world.GetApeTraderCarriedWealth(trader) > 0);
    }

    [Fact]
    public void BlockedOrRemovedPortalWaitsWithoutLosingTraderOrEscort()
    {
        var world = World();
        var trader = Trader(world);
        var guard = world.GetTraderWarrior(trader)!.Value;
        for (var step = 0; step < 100 && Snapshot(world, trader).Position != Entry; step++) world.MoveApeTrader(trader);
        Assert.Equal(Entry, Snapshot(world, trader).Position);
        var blocker = world.AddCritter(CritterSpecies.Deer, Exit);
        world.MoveApeTrader(trader);
        Assert.Equal(Entry, Snapshot(world, trader).Position);
        Assert.Equal(Exit, Snapshot(world, blocker).Position);
        Assert.True(world.RemoveTeleporterAt(Exit));
        world.AdvanceApeTraders();
        Assert.Equal(Entry, Snapshot(world, trader).Position);
        Assert.Equal(guard, world.GetTraderWarrior(trader));
        world.RemoveCritterAt(Exit);
        Assert.True(world.TryPlaceTeleporter(Exit));
        world.AdvanceApeTraders();
        world.MoveApeTrader(trader);
        Assert.Equal(Exit, Snapshot(world, trader).Position);
    }

    [Fact]
    public void EscortWithoutALandingTileKeepsBothTravelersAtTheSource()
    {
        var world = World();
        var trader = Trader(world);
        var guard = world.GetTraderWarrior(trader)!.Value;
        for (var step = 0; step < 100 && Snapshot(world, trader).Position != Entry; step++) world.MoveApeTrader(trader);
        var oldGuardPosition = Snapshot(world, guard).Position;
        for (var dy = -1; dy <= 1; dy++)
        for (var dx = -1; dx <= 1; dx++)
            if (dx != 0 || dy != 0) world.AddCritter(CritterSpecies.Deer, new(Exit.X + dx, Exit.Y + dy));
        var arrivals = new List<GridPosition>();
        world.CritterTeleported += arrivals.Add;
        world.MoveApeTrader(trader);
        Assert.Equal(Entry, Snapshot(world, trader).Position);
        Assert.Equal(oldGuardPosition, Snapshot(world, guard).Position);
        Assert.Empty(arrivals);
        world.RemoveCritterAt(new(Exit.X - 1, Exit.Y));
        world.MoveApeTrader(trader);
        Assert.Equal(Exit, Snapshot(world, trader).Position);
        Assert.Equal(2, arrivals.Count);
    }

    [Fact]
    public void WarRoutesChoosePortalsWithoutAttackingAcrossTheTeleportGap()
    {
        var world = World();
        ClearCritters(world);
        var attacker = world.AddCritter(CritterSpecies.ApeWarrior, Entry);
        var defender = world.AddCritter(CritterSpecies.ApeWarrior, Exit);
        var homes = (Dictionary<int, int>)typeof(SimulationWorld).GetField("_apeVillageHomes", Private)!.GetValue(world)!;
        homes[attacker.Value] = Tile(world, First);
        homes[defender.Value] = Tile(world, Second);
        Assert.True(world.TryStartApeWar(First, Second));
        var index = Enumerable.Range(0, world.CritterCount).Single(i => world.GetCritter(i).Id == attacker);
        var move = typeof(SimulationWorld).GetMethod("TryMoveWarApe", Private)!;
        var before = Snapshot(world, defender).Energy;
        Assert.Null(move.Invoke(world, [index, null]));
        Assert.Equal(before, Snapshot(world, defender).Energy);
        Assert.NotEqual(Exit, Snapshot(world, attacker).Position);
        world.RemoveCritterAt(Exit);
        Assert.True((bool)typeof(SimulationWorld).GetMethod("MoveCritter", Private)!
            .Invoke(world, [index, Tile(world, Entry), Entry, false])!);
        var arrivals = new List<GridPosition>();
        world.CritterTeleported += arrivals.Add;
        Assert.Null(move.Invoke(world, [index, null]));
        Assert.Equal(Exit, Snapshot(world, attacker).Position);
        Assert.Equal(Exit, Assert.Single(arrivals));
    }

    [Fact]
    public void OceanTeleportersAreExcludedFromLandRouting()
    {
        var world = World();
        world.SetTerrain(Exit, Terrain.Ocean);
        var destinations = (IEnumerable<int>)typeof(SimulationWorld).GetMethod("LandTeleporterDestinations", Private)!
            .Invoke(world, [Tile(world, Entry)])!;
        Assert.Empty(destinations);
        Assert.False(world.TryConnectVillageRoad(First, Second, out _));
    }
}
