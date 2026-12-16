using System.Reflection;
using Newt.Simulation;

namespace Newt.Simulation.Tests;

public sealed class AttackingArmyRouteTests
{
    [Fact]
    public void RoadMarchUsesSeveralParallelLanesInsteadOfOneStream()
    {
        var world = World();
        Road(world, Enumerable.Range(10, 31).Select(x => new GridPosition(x, 10)).ToArray());
        var attackers = Enumerable.Range(12, 12).Select(x => Soldier(world, new(x, 10))).ToArray();
        Soldier(world, Second, false);
        Assert.True(WarTestSetup.StartFundedWar(world,First, Second));
        for (var turn = 0; turn < 6; turn++)
        {
            typeof(SimulationWorld).GetProperty(nameof(world.Tick))!.SetValue(world, (long)turn * 3 * SimulationWorld.TicksPerSecond);
            foreach (var id in attackers) Move(world, id);
        }
        var positions = attackers.Select(id => { Assert.True(world.TryGetCritter(id, out var ape)); return ape.Position; }).ToArray();
        Assert.True(positions.Select(position => position.Y).Distinct().Count() >= 3);
        Assert.True(positions.Average(position => position.X) > 20);
        Assert.Equal(positions.Length, positions.Distinct().Count());
    }

    [Fact]
    public void MarchGroupsCanUseRoadAndNavalApproachesInTheSameWar()
    {
        var world = World();
        for (var x = 18; x <= 32; x++)
        for (var y = 6; y < world.Height; y++) world.SetTerrain(new(x, y), Terrain.Ocean);
        BentRoad(world);
        var roadLeader = Soldier(world, First);
        var otherGroups = Enumerable.Range(1, 7).Select(x => Soldier(world, new(x, 19))).ToArray();
        var navalLeader = Soldier(world, new(11, 10));
        Soldier(world, Second, false);
        Assert.True(WarTestSetup.StartFundedWar(world,First, Second));
        Move(world, roadLeader);
        foreach (var id in otherGroups) Move(world, id);
        Move(world, navalLeader);
        GridPosition? roadCrossing = null, navalCrossing = null;
        for (var turn = 1; turn < 20 && (roadCrossing is null || navalCrossing is null); turn++)
        {
            typeof(SimulationWorld).GetProperty(nameof(world.Tick))!.SetValue(world, (long)turn * 3 * SimulationWorld.TicksPerSecond);
            foreach (var id in new[] { roadLeader, navalLeader })
            {
                Move(world, id);
                Assert.True(world.TryGetCritter(id, out var ape));
                if (ape.Position.X < 18) continue;
                if (id == roadLeader) roadCrossing ??= ape.Position;
                else navalCrossing ??= ape.Position;
            }
        }
        Assert.NotNull(roadCrossing);
        Assert.NotNull(navalCrossing);
        Assert.True(roadCrossing.Value.Y <= 7);
        Assert.True(navalCrossing.Value.Y >= 8);
        Assert.Equal(Terrain.Ocean, world.GetTerrain(navalCrossing.Value));
    }

    [Fact]
    public void AttackerInterceptionSharesOneBoundedFrontField()
    {
        var world = World();
        Soldier(world, First);
        Soldier(world, Second, false);
        Assert.True(WarTestSetup.StartFundedWar(world,First, Second));
        var war = ((System.Collections.IDictionary)typeof(SimulationWorld).GetField("_apeWars", Private)!.GetValue(world)!)[Tile(world, First)]!;
        var getFront = typeof(SimulationWorld).GetMethod("GetAttackingFrontDistances", Private)!;
        var front = (Dictionary<int, int>)getFront.Invoke(world, [war])!;
        Assert.All(front.Values, distance => Assert.InRange(distance, 0, 16));
        Assert.True(front.Count < world.Width * world.Height);
        for (var request = 0; request < 100; request++) Assert.Same(front, getFront.Invoke(world, [war]));
    }

    [Fact]
    public void CrowdedRaidKeepsFightingAndEndsWithoutManualCasualties()
    {
        var world = World();
        ((HashSet<int>)typeof(SimulationWorld).GetField("_barbarianVillageTiles", Private)!.GetValue(world)!)
            .Add(Tile(world, First));
        for (var y = 5; y < 13; y++)
        for (var x = 0; x < 8; x++)
        {
            Soldier(world, new(6 + x, y));
            Soldier(world, new(36 + x, y), false);
        }
        var originalCount = world.CritterCount;
        var energies = (int[])typeof(SimulationWorld).GetField("_energy", Private)!.GetValue(world)!;
        Array.Fill(energies, 12);
        Assert.True(world.TryStartBarbarianRaid(Tile(world, First)));
        var move = typeof(SimulationWorld).GetMethod("AdvanceCritterMovements", Private)!;
        for (var turn = 1; turn <= 1000 && world.IsApeVillageAtWar(First); turn++)
        {
            typeof(SimulationWorld).GetProperty(nameof(world.Tick))!.SetValue(world, (long)turn * 3 * SimulationWorld.TicksPerSecond);
            move.Invoke(world, null);
            world.AdvanceApeWars();
        }
        Assert.True(world.CritterCount < originalCount);
        Assert.False(world.IsApeVillageAtWar(First));
        Assert.Empty(world.GetActiveApeWars());
    }

    [Fact]
    public void EnemyBirthTruceDoesNotFreezeWarCombat()
    {
        var world = World();
        var attacker = Soldier(world, new(20, 10));
        var defender = Soldier(world, new(21, 10), false);
        Assert.True(WarTestSetup.StartFundedWar(world,First, Second));
        var truces = (Dictionary<int, (CritterSpecies ParentSpecies, long UntilTick)>)typeof(SimulationWorld)
            .GetField("_reproductionTruces", Private)!.GetValue(world)!;
        truces[attacker.Value] = (CritterSpecies.ApeWarrior, long.MaxValue);
        truces[defender.Value] = (CritterSpecies.ApeWarrior, long.MaxValue);
        var before = world.GetCritter(0).Energy + world.GetCritter(1).Energy;
        world.CommitEncounter(new(20, 10), new(21, 10));
        Assert.True(world.CritterCount < 2 || world.GetCritter(0).Energy + world.GetCritter(1).Energy < before);
    }

    [Fact]
    public void AttackerTakesPersistentDetourAroundCrowdThatRequiresMovingAwayFirst()
    {
        var world = World();
        var attacker = Soldier(world, new(20, 10));
        Soldier(world, Second, false);
        // These large neutral critters cannot be shoved. The opening lies behind the army.
        for (var y = 5; y <= 15; y++) world.AddCritter(CritterSpecies.MegaToad, new(21, y));
        world.AddCritter(CritterSpecies.MegaToad, new(20, 5));
        world.AddCritter(CritterSpecies.MegaToad, new(20, 15));
        Assert.True(WarTestSetup.StartFundedWar(world,First, Second));
        for (var step = 0; step < 20; step++) Move(world, attacker);
        Assert.True(world.TryGetCritter(attacker, out var advanced));
        Assert.True(advanced.Position.X > 21);
        Assert.Equal(15, world.CritterCount);
    }

    private const BindingFlags Private = BindingFlags.Instance | BindingFlags.NonPublic;
    private static readonly GridPosition First = new(10, 10), Second = new(40, 10);
    private static int Tile(SimulationWorld world, GridPosition p) => p.Y * world.Width + p.X;
    private static SimulationWorld World(bool defendingCamp = false)
    {
        var world = new SimulationWorld(70, 24, Terrain.Plains, seed: 17)
            { SeasonsEnabled = false, ApeVillageMergingEnabled = false };
        NaturalEvents.SetEnabled(world, false);
        for (var y = 0; y < world.Height; y++)
        for (var x = 0; x < world.Width; x++) world.SetBiome(new(x, y), Biome.Grassland);
        Assert.True(world.TrySpawnTestApeVillage(First));
        Assert.True(defendingCamp ? world.TrySpawnBarbarianApeVillage(Second) : world.TrySpawnTestApeVillage(Second));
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
        Road(world, path);
    }
    private static void Road(SimulationWorld world, GridPosition[] path)
    {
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
        Assert.True(WarTestSetup.StartFundedWar(world,First, Second));
        Move(world, attacker);
        Assert.True(world.TryGetCritter(attacker, out var moved));
        Assert.Equal(9, moved.Position.Y);
        Assert.InRange(moved.Position.X, 10, 11);
        for (var step = 0; step < 5; step++) Move(world, attacker);
        Assert.True(world.TryGetCritter(attacker, out moved));
        Assert.True(moved.Position.X > 11);
        Assert.InRange(moved.Position.Y, 3, 7);
    }

    [Fact]
    public void AttackRoadPreferenceIsInvalidatedWhenRoadIsRemoved()
    {
        var world = World(); BentRoad(world);
        var attacker = Soldier(world, First);
        Soldier(world, Second, false);
        Assert.True(WarTestSetup.StartFundedWar(world,First, Second));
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
        Assert.True(WarTestSetup.StartFundedWar(world,First, Second));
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
        Assert.True(WarTestSetup.StartFundedWar(world,First, Second));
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
        var entrance=Enumerable.Range(0,world.Width*world.Height)
            .Select(i=>new GridPosition(i%world.Width,i/world.Width)).SelectMany(world.GetRoadTunnelEntrances)
            .Single(mouth=>mouth.Road.X<25);
        var attacker = Soldier(world, entrance.Road);
        Soldier(world, Second, false);
        Assert.True(WarTestSetup.StartFundedWar(world,First, Second));
        Move(world, attacker);
        Assert.True(world.TryGetCritter(attacker, out var moved));
        Assert.Equal(entrance.Exit, moved.Position);
    }

    [Fact]
    public void DefenderDoesNotUseNewAttackingRoutes()
    {
        var world = World(); BentRoad(world);
        Soldier(world, First);
        var defender = Soldier(world, Second, false);
        Assert.True(WarTestSetup.StartFundedWar(world,First, Second));
        Move(world, defender);
        var war = ((System.Collections.IDictionary)typeof(SimulationWorld).GetField("_apeWars", Private)!.GetValue(world)!)
            [Tile(world, First)]!;
        Assert.Null(war.GetType().GetField("AttackRoadDistances")!.GetValue(war));
        Assert.Null(war.GetType().GetField("DefenderAdvanceDistances")!.GetValue(war));
        Assert.Empty((System.Collections.IDictionary)war.GetType().GetField("AttackFrontDistances")!.GetValue(war)!);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void LoneDefenderPatrolsHomeForVillagesAndCamps(bool camp)
    {
        var world = World(camp);
        Soldier(world, First);
        var defender = Soldier(world, Second, false);
        Assert.True(WarTestSetup.StartFundedWar(world,First, Second));
        for (var step = 0; step < 8; step++) Move(world, defender);
        Assert.True(world.TryGetCritter(defender, out var moved));
        Assert.InRange(moved.Position.X, Second.X - 4, Second.X + 4);
        var war = ((System.Collections.IDictionary)typeof(SimulationWorld).GetField("_apeWars", Private)!.GetValue(world)!)
            [Tile(world, First)]!;
        var advance = war.GetType().GetField("DefenderAdvanceDistances")!.GetValue(war);
        Assert.Null(advance);
        Assert.True(world.TryGetApeWarSide(defender, out var attacking));
        Assert.False(attacking);
    }

    [Fact]
    public void DefendersPatrolHomeInsteadOfChasingDistantArmyAroundMountains()
    {
        var world = World();
        Soldier(world, First);
        var defender = Soldier(world, Second, false);
        for (var y = 4; y <= 18; y++) world.SetTerrain(new(30, y), Terrain.Mountain);
        Assert.True(WarTestSetup.StartFundedWar(world,First, Second));
        for (var step = 0; step < 30; step++) Move(world, defender);
        Assert.True(world.TryGetCritter(defender, out var moved));
        Assert.InRange(moved.Position.X, Second.X - 4, Second.X + 4);
    }

    [Fact]
    public void DefensiveRingRotatesAndRedistributesSurvivorsAfterCasualties()
    {
        var world = World();
        Soldier(world, First);
        var defenders = Enumerable.Range(5, 8).Select(y => Soldier(world, new(38, y), false)).ToArray();
        Assert.True(WarTestSetup.StartFundedWar(world,First, Second));
        foreach (var defender in defenders) Move(world, defender);
        var targets = (Dictionary<int, int>)typeof(SimulationWorld).GetField("_warriorPatrolTargets", Private)!.GetValue(world)!;
        var war = ((System.Collections.IDictionary)typeof(SimulationWorld).GetField("_apeWars", Private)!.GetValue(world)!)
            [Tile(world, First)]!;
        var advancing = (HashSet<int>)war.GetType().GetField("AdvancingDefenders")!.GetValue(war)!;
        var patrollers = defenders.Where(id => !advancing.Contains(id.Value)).ToArray();
        Assert.Equal(4, patrollers.Length);
        var original = patrollers.ToDictionary(id => id, id => targets[id.Value]);
        typeof(SimulationWorld).GetProperty(nameof(world.Tick))!.SetValue(world, 3L * SimulationWorld.TicksPerSecond);
        foreach (var defender in defenders) Move(world, defender);
        Assert.All(patrollers, id => Assert.NotEqual(original[id], targets[id.Value]));
        foreach (var defender in patrollers.Take(2))
        {
            Assert.True(world.TryGetCritter(defender, out var casualty));
            world.RemoveCritterAt(casualty.Position);
        }
        typeof(SimulationWorld).GetProperty(nameof(world.Tick))!.SetValue(world, 4L * SimulationWorld.TicksPerSecond);
        foreach (var defender in defenders.Where(id => world.TryGetCritter(id, out _))) Move(world, defender);
        var ranks = (Dictionary<int, int>)war.GetType().GetField("DefenderRingRanks")!.GetValue(war)!;
        Assert.Equal(3, advancing.Count);
        Assert.Equal(3, ranks.Count);
        Assert.Equal(new[] { 0, 1, 2 }, ranks.Values.Order());
        Assert.All(ranks.Keys, id => Assert.DoesNotContain(id, advancing));
        var perimeter = (int[])typeof(SimulationWorld).GetMethod("GetVillagePerimeter", Private)!.Invoke(world, [Tile(world, Second)])!;
        var slots = ranks.Keys.Select(id => Array.IndexOf(perimeter, targets[id])).Order().ToArray();
        for (var i = 0; i < slots.Length; i++)
        {
            var gap = (slots[(i + 1) % slots.Length] - slots[i] + perimeter.Length) % perimeter.Length;
            Assert.InRange(gap, perimeter.Length / 3, (perimeter.Length + 2) / 3);
        }
    }

    [Fact]
    public void AttackersApproachWhileHalfTheDefendersRemainNearHome()
    {
        var world = World();
        var attackers = Enumerable.Range(5, 12).Select(y => Soldier(world, new(12, y))).ToArray();
        var defenders = Enumerable.Range(5, 12).Select(y => Soldier(world, new(38, y), false)).ToArray();
        Assert.True(WarTestSetup.StartFundedWar(world,First, Second));
        for (var step = 0; step < 18; step++)
        {
            typeof(SimulationWorld).GetProperty(nameof(world.Tick))!.SetValue(world, (long)step * SimulationWorld.TicksPerSecond);
            foreach (var id in attackers.Concat(defenders)) Move(world, id);
        }
        GridPosition Position(CritterId id)
        {
            Assert.True(world.TryGetCritter(id, out var critter));
            return critter.Position;
        }
        var red = attackers.Select(Position).ToArray();
        var war = ((System.Collections.IDictionary)typeof(SimulationWorld).GetField("_apeWars", Private)!.GetValue(world)!)
            [Tile(world, First)]!;
        var advancing = (HashSet<int>)war.GetType().GetField("AdvancingDefenders")!.GetValue(war)!;
        Assert.Equal(6, advancing.Count);
        var blue = defenders.Where(id => !advancing.Contains(id.Value)).Select(Position).ToArray();
        Assert.All(blue, position => Assert.InRange(position.X, Second.X - 4, Second.X + 4));
        Assert.True(defenders.Where(id => advancing.Contains(id.Value)).Select(Position).Average(position => position.X) < Second.X - 4);
        Assert.True(red.Average(position => position.X) > 20);
    }
}
