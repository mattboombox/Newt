using System.Reflection;
using Newt.Simulation;

namespace Newt.Simulation.Tests;

public sealed class WolfDenWarTests
{
    private const BindingFlags Private = BindingFlags.Instance | BindingFlags.NonPublic;
    private static readonly GridPosition Village = new(10, 10), Den = new(18, 13);

    private static (SimulationWorld World, CritterId HomeWolf, CritterId TargetWolf, CritterId OtherWolf) Create()
    {
        var world = new SimulationWorld(80, 40, Terrain.Plains, seed: 17)
            { SeasonsEnabled = false, ApeVillageMergingEnabled = false };
        NaturalEvents.SetEnabled(world, false);
        for (var y = 0; y < world.Height; y++)
        for (var x = 0; x < world.Width; x++) world.SetBiome(new(x, y), Biome.Grassland);
        Assert.True(world.TrySpawnTestApeVillage(Village));
        Field(world, "_apeVillageWood")[Village.Y * world.Width + Village.X] = 100;
        Field(world, "_apeVillageWealth")[Village.Y * world.Width + Village.X] = 100;
        Assert.True(world.TryPlaceWolfDen(Den));
        Assert.True(world.TryPlaceWolfDen(new(65, 15)));
        var home = world.AddCritter(CritterSpecies.Wolf, new(19, 13));
        var target = world.AddCritter(CritterSpecies.Wolf, new(50, 30));
        var other = world.AddCritter(CritterSpecies.Wolf, new(60, 30));
        Field(world, "_wolfDenHomes")[home.Value] = Den.Y * world.Width + Den.X;
        Field(world, "_wolfDenTargets")[target.Value] = Den.Y * world.Width + Den.X;
        Field(world, "_wolfDenHomes")[other.Value] = 15 * world.Width + 65;
        Assert.True(world.TryStartApeWar(Village, Den));
        return (world, home, target, other);
    }

    private static Dictionary<int, int> Field(SimulationWorld world, string name) =>
        (Dictionary<int, int>)typeof(SimulationWorld).GetField(name, Private)!.GetValue(world)!;

    [Fact]
    public void DenHoverCountIncludesReturningWolvesWithoutDuplicatesOrDeadReferences()
    {
        var (world, home, _, _) = Create();
        var denTile = Den.Y * world.Width + Den.X;
        Field(world, "_wolfDenTargets")[home.Value] = denTile;
        Field(world, "_wolfDenTargets")[999999] = denTile;
        Assert.Equal(2, world.GetWolfDenAssociatedWolfCount(Den));
        Assert.True(world.TryGetCritter(home, out var wolf));
        Assert.True(world.RemoveCritterAt(wolf.Position));
        Assert.Equal(1, world.GetWolfDenAssociatedWolfCount(Den));
    }

    [Fact]
    public void DefendingChartTargetsAllDenWolvesAndExcludesOtherPacks()
    {
        var (world, home, target, other) = Create();
        var war = Assert.Single(world.GetActiveApeWars());
        var defenders = world.GetApeWarParticipants(war.Id, false);
        Assert.Equal(2, defenders.Count);
        Assert.Contains(defenders, c => c.Id == home);
        Assert.Contains(defenders, c => c.Id == target);
        Assert.DoesNotContain(defenders, c => c.Id == other);
        Assert.All(defenders, c => Assert.Equal(CritterSpecies.Wolf, c.Species));
    }

    [Fact]
    public void SettlementViewShowsWarringDenAndItsWolvesWithoutTerritoryAndHidesThemAfterPeace()
    {
        var (world, home, target, other) = Create();
        Assert.True(world.IsWolfDenAtWar(Den));
        Assert.Equal(SettlementFaction.Wolf, world.GetSettlementBuildingFaction(Den));
        foreach (var id in new[] { home, target })
        {
            Assert.Equal(SettlementFaction.Wolf, world.GetSettlementMemberFaction(id));
            Assert.Equal(Den, world.GetSettlementMemberHome(id));
        }
        Assert.Equal(Den, world.GetSettlementHoverOwner(Den));
        Assert.Equal(SettlementFaction.None, world.GetSettlementMemberFaction(other));
        Assert.Null(world.GetSettlementTerritoryOwner(Den));
        Assert.Null(world.GetSettlementTerritoryOwner(new(Den.X + 1, Den.Y)));
        Assert.True(world.TryStopApeWar(Village));
        Assert.False(world.IsWolfDenAtWar(Den));
        Assert.Equal(SettlementFaction.None, world.GetSettlementBuildingFaction(Den));
        foreach (var id in new[] { home, target })
        {
            Assert.Equal(SettlementFaction.None, world.GetSettlementMemberFaction(id));
            Assert.Null(world.GetSettlementMemberHome(id));
        }
    }

    [Fact]
    public void WalkingOntoDenDoesNotWinAndArmyPursuesDistantSurvivingWolf()
    {
        var (world, home, target, _) = Create();
        var soldier = Enumerable.Range(0, world.CritterCount).Select(world.GetCritter)
            .First(c => c.Species == CritterSpecies.ApeWarrior);
        var index = Field(world, "_critterIndicesById")[soldier.Id.Value];
        typeof(SimulationWorld).GetMethod("MoveCritter", Private)!
            .Invoke(world, [index, Den.Y * world.Width + Den.X, Den, false]);
        var move = typeof(SimulationWorld).GetMethod("TryMoveWarApe", Private)!;
        move.Invoke(world, [index, null]);
        Assert.Single(world.GetActiveApeWars());
        Assert.NotNull(world.GetWolfDenCharges(Den));
        Assert.True(world.TryGetCritter(home, out var nearby));
        Assert.True(world.RemoveCritterAt(nearby.Position));
        world.AdvanceApeWars();
        // Walking beside a charged den can release an additional defending wolf.
        var war = Assert.Single(world.GetActiveApeWars());
        foreach (var wolf in world.GetApeWarParticipants(war.Id, false).Where(c => c.Id != target))
            Assert.True(world.RemoveCritterAt(wolf.Position));
        world.AdvanceApeWars();
        Assert.True(world.TryGetCritter(target, out var distant));
        var reached = false;
        for (var step = 0; step < 80; step++)
        {
            index = Field(world, "_critterIndicesById")[soldier.Id.Value];
            if (move.Invoke(world, [index, null]) is not GridPosition prey) continue;
            Assert.Equal(distant.Position, prey);
            reached = true;
            break;
        }
        Assert.True(reached);
        Assert.Single(world.GetActiveApeWars());
    }

    [Fact]
    public void VictoryRequiresEveryDefendingWolfAndRestoresLevies()
    {
        var (world, home, target, other) = Create();
        Assert.True(world.TryGetCritter(home, out var first));
        Assert.True(world.RemoveCritterAt(first.Position));
        world.AdvanceApeWars();
        Assert.Equal(1, Assert.Single(world.GetActiveApeWars()).Armies.Defending.Fighters);
        Assert.NotNull(world.GetWolfDenCharges(Den));
        Assert.True(world.TryGetCritter(target, out var last));
        Assert.True(world.RemoveCritterAt(last.Position));
        world.AdvanceApeWars();
        Assert.Empty(world.GetActiveApeWars());
        Assert.Null(world.GetWolfDenCharges(Den));
        Assert.True(world.TryGetCritter(other, out _));
        Assert.Equal(2, world.GetCritterCount(CritterSpecies.Ape));
        Assert.Equal(0, world.GetCritterCount(CritterSpecies.ApeWarrior));
    }

    [Fact]
    public void NewPackMembersRemainTargetsAndCameraChoicesAfterDenDestruction()
    {
        var (world, home, target, _) = Create();
        var joined = world.AddCritter(CritterSpecies.Wolf, new(40, 30));
        Field(world, "_wolfDenTargets")[joined.Value] = Den.Y * world.Width + Den.X;
        Assert.True(world.RemoveWolfDenAt(Den));
        world.AdvanceApeWars();
        var war = Assert.Single(world.GetActiveApeWars());
        Assert.Equal(3, war.Armies.Defending.Fighters);
        Assert.Equal(3, world.GetApeWarParticipants(war.Id, false).Count);
        foreach (var id in new[] { home, target })
        {
            Assert.True(world.TryGetCritter(id, out var wolf));
            Assert.True(world.RemoveCritterAt(wolf.Position));
        }
        world.AdvanceApeWars();
        war = Assert.Single(world.GetActiveApeWars());
        Assert.Equal(joined, Assert.Single(world.GetApeWarParticipants(war.Id, false)).Id);
    }
}
