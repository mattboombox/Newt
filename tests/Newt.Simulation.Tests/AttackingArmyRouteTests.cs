using System.Reflection;
using Newt.Simulation;

namespace Newt.Simulation.Tests;

public sealed class AttackingArmyRouteTests
{
    private const BindingFlags Private = BindingFlags.Instance | BindingFlags.NonPublic;
    private static readonly GridPosition First = new(10, 10), Second = new(40, 10);
    private static int Tile(SimulationWorld world, GridPosition p) => p.Y * world.Width + p.X;
    private static SimulationWorld World()
    {
        var world = new SimulationWorld(70, 24, Terrain.Plains, seed: 17)
            { SeasonsEnabled = false, ApeVillageMergingEnabled = false };
        NaturalEvents.SetEnabled(world, false);
        for (var y = 0; y < world.Height; y++)
        for (var x = 0; x < world.Width; x++) world.SetBiome(new(x, y), Biome.Grassland);
        Assert.True(world.TrySpawnTestApeVillage(First));
        Assert.True(world.TrySpawnTestApeVillage(Second));
        while (world.CritterCount > 0) world.RemoveCritterAt(world.GetCritter(0).Position);
        return world;
    }
    private static CritterId Soldier(SimulationWorld world, GridPosition position, bool attacking = true)
    {
        var id = world.AddCritter(CritterSpecies.ApeWarrior, position);
        ((Dictionary<int, int>)typeof(SimulationWorld).GetField("_apeVillageHomes", Private)!.GetValue(world)!)
            [id.Value] = Tile(world, attacking ? First : Second);
        return id;
    }
    private static GridPosition? Move(SimulationWorld world, CritterId id)
    {
        var indices = (Dictionary<int, int>)typeof(SimulationWorld).GetField("_critterIndicesById", Private)!.GetValue(world)!;
        return (GridPosition?)typeof(SimulationWorld).GetMethod("TryMoveWarApe", Private)!.Invoke(world, [indices[id.Value], null]);
    }
    private static void BentRoad(SimulationWorld world)
    {
        var path = Enumerable.Range(0, 6).Select(i => new GridPosition(10, 10 - i))
            .Concat(Enumerable.Range(11, 30).Select(x => new GridPosition(x, 5)))
            .Concat(Enumerable.Range(6, 5).Select(y => new GridPosition(40, y))).ToArray();
        var links = (Dictionary<int, HashSet<int>>)typeof(SimulationWorld).GetField("_roadLinks", Private)!.GetValue(world)!;
        for (var i = 1; i < path.Length; i++)
        {
            var first = Tile(world, path[i - 1]); var second = Tile(world, path[i]);
            if (!links.TryGetValue(first, out var a)) links[first] = a = [];
            if (!links.TryGetValue(second, out var b)) links[second] = b = [];
            a.Add(second); b.Add(first);
        }
        ((HashSet<int>)typeof(SimulationWorld).GetField("_roadVillages", Private)!.GetValue(world)!)
            .UnionWith([Tile(world, First), Tile(world, Second)]);
        typeof(SimulationWorld).GetMethod("RebuildRoadConnections", Private)!.Invoke(world, null);
    }

    [Fact]
    public void AttackerFollowsConnectedRoadEvenWhenItInitiallyHeadsAwayFromEnemy()
    {
        var world = World(); BentRoad(world);
        var attacker = Soldier(world, First);
        Soldier(world, Second, false);
        Assert.True(world.TryStartApeWar(First, Second));
        Move(world, attacker);
        Assert.True(world.TryGetCritter(attacker, out var moved));
        Assert.Equal(new GridPosition(10, 9), moved.Position);
        for (var step = 0; step < 5; step++) Move(world, attacker);
        Assert.True(world.TryGetCritter(attacker, out moved));
        Assert.Equal(new GridPosition(11, 5), moved.Position);
    }

    [Fact]
    public void AttackRoadPreferenceIsInvalidatedWhenRoadIsRemoved()
    {
        var world = World(); BentRoad(world);
        var attacker = Soldier(world, First);
        Soldier(world, Second, false);
        Assert.True(world.TryStartApeWar(First, Second));
        var war = ((System.Collections.IDictionary)typeof(SimulationWorld).GetField("_apeWars", Private)!.GetValue(world)!)
            [Tile(world, First)]!;
        var routes = typeof(SimulationWorld).GetMethod("GetAttackingRoadDistances", Private)!;
        Assert.NotNull(routes.Invoke(world, [war]));
        Assert.True(world.RemoveVillageRoadAt(new(10, 7)));
        Assert.Null(routes.Invoke(world, [war]));
        Move(world, attacker);
        Assert.True(world.TryGetCritter(attacker, out var moved));
        Assert.Equal(11, moved.Position.X);
    }

    [Fact]
    public void NearbyEnemyAcrossMountainWallDoesNotTrapAttackerInStraightLineChase()
    {
        var world = World();
        var attacker = Soldier(world, new(13, 10));
        Soldier(world, new(17, 10), false);
        for (var y = 5; y <= 15; y++) world.SetTerrain(new(15, y), Terrain.Mountain);
        Assert.True(world.TryStartApeWar(First, Second));
        var roundedWall = false;
        var reachedEnemy = false;
        for (var step = 0; step < 35; step++)
        {
            reachedEnemy = Move(world, attacker) is not null;
            Assert.True(world.TryGetCritter(attacker, out var moved));
            roundedWall |= moved.Position.Y < 5 || moved.Position.Y > 15;
            if (reachedEnemy) break;
        }
        Assert.True(roundedWall);
        Assert.True(reachedEnemy);
    }

    [Fact]
    public void AttackersFavorLessCrowdedForwardLanes()
    {
        var world = World();
        var attacker = Soldier(world, new(15, 10));
        Soldier(world, new(17, 9)); Soldier(world, new(17, 10)); Soldier(world, new(17, 11));
        Soldier(world, new(16, 8)); Soldier(world, Second, false);
        Assert.True(world.TryStartApeWar(First, Second));
        Move(world, attacker);
        Assert.True(world.TryGetCritter(attacker, out var moved));
        Assert.Equal(new GridPosition(16, 11), moved.Position);
    }

    [Fact]
    public void AttackingArmyUsesRoadTunnelThroughMountainRange()
    {
        var world = World();
        for (var y = 0; y < world.Height; y++)
        {
            for (var x = 25; x <= 27; x++) world.SetTerrain(new(x, y), Terrain.Mountain);
            world.SetTerrain(new(60, y), Terrain.Ocean);
        }
        Assert.True(world.TryConnectVillageRoad(First, Second, out _));
        Assert.Equal(1, world.RoadTunnelCount);
        var attacker = Soldier(world, new(24, 10));
        Soldier(world, Second, false);
        Assert.True(world.TryStartApeWar(First, Second));
        Move(world, attacker);
        Assert.True(world.TryGetCritter(attacker, out var moved));
        Assert.Equal(new GridPosition(28, 10), moved.Position);
    }

    [Fact]
    public void DefenderDoesNotUseNewAttackingRoutes()
    {
        var world = World(); BentRoad(world);
        Soldier(world, First);
        var defender = Soldier(world, Second, false);
        Assert.True(world.TryStartApeWar(First, Second));
        Move(world, defender);
        var war = ((System.Collections.IDictionary)typeof(SimulationWorld).GetField("_apeWars", Private)!.GetValue(world)!)
            [Tile(world, First)]!;
        Assert.Null(war.GetType().GetField("AttackRoadDistances")!.GetValue(war));
        Assert.Empty((System.Collections.IDictionary)war.GetType().GetField("AttackInterceptDistances")!.GetValue(war)!);
    }
}
