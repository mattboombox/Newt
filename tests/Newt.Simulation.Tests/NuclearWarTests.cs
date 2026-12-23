using System.Reflection;
using Newt.Simulation;

namespace Newt.Simulation.Tests;

public sealed class NuclearWarTests
{
    private static readonly GridPosition First = new(10, 10), Second = new(35, 10);
    private const BindingFlags Private = BindingFlags.Instance | BindingFlags.NonPublic;

    [Theory]
    [InlineData(3)]
    [InlineData(6)]
    public void SpareMissilesTargetCulturalAndEconomicBuildingsInPriorityOrder(int missileCount)
    {
        var world = CreateWorld();
        var structures = (Dictionary<int, ApeStructureKind>)typeof(SimulationWorld)
            .GetField("_apeStructures", Private)!.GetValue(world)!;
        var owners = (Dictionary<int, int>)typeof(SimulationWorld)
            .GetField("_apeAuxiliaryVillages", Private)!.GetValue(world)!;
        int Index(GridPosition tile) => tile.Y * world.Width + tile.X;
        void Building(GridPosition tile, ApeStructureKind kind, GridPosition home)
        {
            structures[Index(tile)] = kind;
            owners[Index(tile)] = Index(home);
        }
        for (var i = 0; i < missileCount; i++)
            Building(new(6 + i, 8), ApeStructureKind.MilitaryDistrict, First);
        // Deliberately oppose tile order to priority order.
        var targets = new[] { new GridPosition(36, 14), new(36, 13), new(37, 13),
            new(36, 12), new(36, 11), new(36, 8) };
        var kinds = new[] { ApeStructureKind.MilitaryDistrict, ApeStructureKind.Castle,
            ApeStructureKind.LudditeTemple, ApeStructureKind.Market, ApeStructureKind.Library,
            ApeStructureKind.NavalDistrict };
        for (var i = 0; i < targets.Length; i++) Building(targets[i], kinds[i], Second);
        Building(new(34, 8), ApeStructureKind.Farm, Second);
        var launched = new List<NuclearWarMissile>();
        world.NuclearWarMissileLaunched += launched.Add;
        typeof(SimulationWorld).GetMethod("QueueNuclearSalvo", Private)!.Invoke(world,
            [Index(First), Index(Second), 0L]);
        Clock(world, 30);
        Assert.Equal(targets.Take(missileCount), launched.Select(m => m.Target));
        Assert.Equal(missileCount, launched.Select(m => m.Source).Distinct().Count());
    }

    [Theory]
    [InlineData(1, 2, 1)]
    [InlineData(2, 1, 1)]
    [InlineData(2, 2, 2)]
    [InlineData(0, 2, 1)]
    [InlineData(2, 0, 1)]
    public void UnequalDistrictCountsNeverReuseSourceOrTarget(int sources, int targets, int expected)
    {
        var world = CreateWorld();
        foreach (var tile in new[] { new GridPosition(9, 10), new GridPosition(10, 9) }.Take(sources)) District(world, tile);
        foreach (var tile in new[] { new GridPosition(34, 10), new GridPosition(35, 9) }.Take(targets)) District(world, tile);
        var launched = new List<NuclearWarMissile>();
        world.NuclearWarMissileLaunched += launched.Add;
        Assert.True(world.TryStartNuclearWar(First, Second));
        Clock(world, 15);
        Assert.Equal(expected, launched.Count);
        Assert.Equal(expected, launched.Select(m => m.Source).Distinct().Count());
        Assert.Equal(expected, launched.Select(m => m.Target).Distinct().Count());
    }

    [Fact]
    public void DestroyedTargetsDoNotReceiveRepeatedCenterFallbackStrikes()
    {
        var world = CreateWorld();
        District(world, new(9, 10)); District(world, new(10, 9));
        District(world, new(34, 10)); District(world, new(35, 9));
        // Queue the entire volley before any launch, as happens for retaliation.
        typeof(SimulationWorld).GetMethod("QueueNuclearSalvo", Private)!.Invoke(world,
            [First.Y * world.Width + First.X, Second.Y * world.Width + Second.X, 10L]);
        var structures = (Dictionary<int, ApeStructureKind>)typeof(SimulationWorld)
            .GetField("_apeStructures", Private)!.GetValue(world)!;
        structures.Remove(10 * world.Width + 34);
        structures.Remove(9 * world.Width + 35);
        Clock(world, 20);
        Assert.Equal(Second, Assert.Single(world.NuclearWarMissiles).Target);
    }

    [Fact]
    public void DistrictsLaunchOneToOneVolleyWithStaggerAndBloodWarRules()
    {
        var world = CreateWorld();
        var sources = new[] { new GridPosition(9, 10), new GridPosition(10, 9) };
        var targets = new[] { new GridPosition(34, 10), new GridPosition(35, 9) };
        foreach (var tile in sources.Concat(targets)) District(world, tile);
        var launches = new List<NuclearWarMissile>();
        world.NuclearWarMissileLaunched += launches.Add;
        Assert.True(world.TryStartNuclearWar(First, Second));
        Assert.Equal("Nuclear War", Assert.Single(world.GetActiveApeWars()).WarType);
        Assert.Equal("Nuclear War", Assert.Single(world.WarHistory).Conflict);
        Assert.Single(launches);
        for (var tick = 1; tick <= 15; tick++) Clock(world, tick);
        Assert.Equal(2, launches.Count);
        Assert.Equal(new long[] { 0, 5 }, launches.Select(m => m.LaunchTick));
        Assert.Equal(2, launches.Select(m => m.Source).Distinct().Count());
        Assert.Equal(2, launches.Select(m => m.Target).Distinct().Count());
        Assert.All(launches, m => { Assert.Contains(m.Source, sources); Assert.Contains(m.Target, targets); });
        Clock(world, 140);
        Assert.True(world.GetNuclearContamination(targets[0]) >= 28);
        Assert.True(world.GetNuclearContamination(targets[1]) >= 28);
    }

    [Fact]
    public void NoDistrictsFallBackToVillageCentersAndOneMegatonImpact()
    {
        var world = CreateWorld();
        Assert.True(world.TryStartNuclearWar(First, Second));
        var missile = Assert.Single(world.NuclearWarMissiles);
        Assert.Equal(First, missile.Source);
        Assert.Equal(Second, missile.Target);
        Assert.Equal(0, world.GetNuclearContamination(Second));
        Clock(world, missile.ImpactTick);
        Assert.Equal(28, world.GetNuclearContamination(Second));
        Assert.Equal(Biome.None, world.GetBiome(Second));
    }

    [Fact]
    public void DestroyedDistrictFallsBackToCenterBeforeItsLaunch()
    {
        var world = CreateWorld();
        District(world, new(9, 10)); District(world, new(10, 9));
        District(world, new(34, 10)); District(world, new(35, 9));
        var launched = new List<NuclearWarMissile>();
        world.NuclearWarMissileLaunched += launched.Add;
        Assert.True(world.TryStartNuclearWar(First, Second));
        var structures = (Dictionary<int, ApeStructureKind>)typeof(SimulationWorld)
            .GetField("_apeStructures", Private)!.GetValue(world)!;
        structures.Remove(10 * world.Width + 9);
        Clock(world, 5);
        Assert.Equal(First, launched[1].Source);
    }

    [Fact]
    public void CampTargetReceivesOneMissileRegardlessOfAttackingDistrictCount()
    {
        var world = CreateWorld(defenderCamp: true);
        District(world, new(9, 10)); District(world, new(10, 9));
        var launched = new List<NuclearWarMissile>();
        world.NuclearWarMissileLaunched += launched.Add;
        Assert.True(world.TryStartNuclearWar(First, Second));
        for (var tick = 1; tick < 20; tick++) Clock(world, tick);
        Assert.Equal(Second, Assert.Single(launched).Target);
    }

    [Fact]
    public void BarbarianBomberDeathDetonatesOnceWithoutMissileOrOrdinaryBomb()
    {
        var world = CreateWorld(attackerCamp: true);
        var explosions = new List<GridPosition>();
        var ordinaryBombs = 0;
        world.NuclearWarDetonated += explosions.Add;
        world.BomberDetonated += _ => ordinaryBombs++;
        Assert.True(world.TryStartNuclearWar(First, Second));
        var bomber = Assert.Single(Critters(world), c => c.IsNuclearBomber);
        Assert.Equal(CritterSpecies.ApeBomber, bomber.Species);
        Assert.True(world.IsBarbarianApe(bomber.Id));
        Assert.True(world.TryGetApeWarSide(bomber.Id, out var attacking));
        Assert.True(attacking);
        Assert.Empty(world.NuclearWarMissiles);
        Assert.True(world.RemoveCritterAt(bomber.Position));
        world.AdvanceOneTick();
        Assert.Equal(bomber.Position, Assert.Single(explosions));
        Assert.Equal(28, world.GetNuclearContamination(bomber.Position));
        world.AdvanceOneTick();
        Assert.Single(explosions);
        Assert.Equal(0, ordinaryBombs);
    }

    [Fact]
    public void BarbarianBomberWalksToDestinationAndIsConsumed()
    {
        var world = CreateWorld(attackerCamp: true);
        Assert.True(world.TryStartNuclearWar(First, Second));
        var bomber = Assert.Single(Critters(world), c => c.IsNuclearBomber);
        // Isolate marching from the ordinary army's combat and metabolism.
        var move = typeof(SimulationWorld).GetMethod("TryMoveNuclearBomber", Private)!;
        var exploded = new List<GridPosition>();
        world.NuclearWarDetonated += exploded.Add;
        for (var step = 0; step < 100 && exploded.Count == 0; step++)
        {
            var index = Enumerable.Range(0, world.CritterCount).Single(i => world.GetCritter(i).Id == bomber.Id);
            move.Invoke(world, [index]);
            Clock(world, step + 1);
        }
        var tile = Assert.Single(exploded);
        Assert.InRange(Math.Abs(tile.X - Second.X) + Math.Abs(tile.Y - Second.Y), 0, 2);
        Assert.False(world.TryGetCritter(bomber.Id, out _));
    }

    [Fact]
    public void RetaliationIsDelayedAndUsesOneCoinFlipPerWar()
    {
        var retaliations = 0;
        for (ulong seed = 1; seed <= 32; seed++)
        {
            var world = CreateWorld(seed: seed);
            var launched = new List<NuclearWarMissile>();
            world.NuclearWarMissileLaunched += launched.Add;
            Assert.True(world.TryStartNuclearWar(First, Second));
            Clock(world, 79);
            Assert.Single(launched);
            Clock(world, 80);
            if (launched.Count == 2)
            {
                retaliations++;
                Assert.Equal(Second, launched[1].Source);
                Assert.Equal(First, launched[1].Target);
                Assert.Equal(80, launched[1].LaunchTick);
            }
        }
        Assert.InRange(retaliations, 8, 24);
    }

    [Fact]
    public void OrdinaryAndFailedWarsNeverQueueNuclearAttacks()
    {
        var world = CreateWorld();
        Assert.False(world.TryStartNuclearWar(First, First));
        Assert.Empty(world.WarHistory);
        Assert.True(world.TryStartApeWar(First, Second, bloodWar: true));
        for (var tick = 1; tick < 100; tick++) Clock(world, tick);
        Assert.Empty(world.NuclearWarMissiles);
        Assert.DoesNotContain(Critters(world), c => c.IsNuclearBomber);
        Assert.Equal(0, world.GetNuclearContamination(Second));
    }

    [Fact]
    public void LichTargetReceivesOneMissileAndCannotInitiateNuclearWar()
    {
        var world = CreateWorld();
        District(world, new(9, 10)); District(world, new(10, 9));
        var tile = new GridPosition(50, 10);
        world.AddCritter(CritterSpecies.Lich, tile);
        Assert.False(world.TryStartNuclearWar(tile, First));
        Assert.True(world.TryStartNuclearWar(First, tile));
        Clock(world, 15);
        Assert.Equal(tile, Assert.Single(world.NuclearWarMissiles).Target);
    }

    [Fact]
    public void CrowdedCampSpawnsBomberOutsideItsOccupiedImmediateNeighbors()
    {
        var world = CreateWorld(attackerCamp: true);
        foreach (var tile in new[] { First, new(9, 9), new(10, 9), new(11, 9), new(9, 10),
                     new(11, 10), new(9, 11), new(10, 11), new GridPosition(11, 11) })
            if (!world.TryGetCritterAt(tile, out _)) world.AddCritter(CritterSpecies.Ape, tile);
        Assert.True(world.TryStartNuclearWar(First, Second));
        Assert.Single(Critters(world), c => c.IsNuclearBomber);
    }

    private static void Clock(SimulationWorld world, long tick)
    {
        typeof(SimulationWorld).GetProperty(nameof(SimulationWorld.Tick))!.SetValue(world, tick);
        typeof(SimulationWorld).GetMethod("AdvanceNuclearWars", Private)!.Invoke(world, null);
    }

    private static void District(SimulationWorld world, GridPosition tile) =>
        Assert.True(world.TryPlaceApeBuilding(tile, ApeStructureKind.MilitaryDistrict));

    private static IEnumerable<CritterSnapshot> Critters(SimulationWorld world) =>
        Enumerable.Range(0, world.CritterCount).Select(world.GetCritter);

    private static SimulationWorld CreateWorld(bool attackerCamp = false, bool defenderCamp = false, ulong seed = 17)
    {
        var world = new SimulationWorld(60, 35, Terrain.Plains, seed);
        world.ApeVillageMergingEnabled = false;
        NaturalEvents.SetEnabled(world, false);
        for (var y = 0; y < world.Height; y++)
            for (var x = 0; x < world.Width; x++) world.SetBiome(new(x, y), Biome.Grassland);
        Assert.True(attackerCamp ? world.TrySpawnBarbarianApeVillage(First) : world.TrySpawnTestApeVillage(First));
        Assert.True(defenderCamp ? world.TrySpawnBarbarianApeVillage(Second) : world.TrySpawnTestApeVillage(Second));
        for (var i = world.CritterCount - 1; i >= 0; i--) world.RemoveCritterAt(world.GetCritter(i).Position);
        foreach (var village in new[] { First, Second })
            for (var i = 0; i < 8; i++)
            {
                var id = world.AddCritter(CritterSpecies.ApeWarrior, new(village.X + 2 + i % 4, village.Y + 2 + i / 4));
                Assert.True(world.TryAssignApeToVillage(id, village));
            }
        WarTestSetup.Fund(world);
        return world;
    }
}
