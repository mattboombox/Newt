using System.Reflection;
using Newt.Simulation;

namespace Newt.Simulation.Tests;

public sealed class WarRecruitmentTests
{
    [Theory]
    [InlineData(false, false)]
    [InlineData(true, false)]
    [InlineData(false, true)]
    public void WartimeRecruitsHaveNoOngoingWealthUpkeepEvenAsVeterans(bool blood, bool civil)
    {
        var world = Create(civil ? 80 : 40);
        Field(world, "_apeVillageWealth")[Tile(world, First)] = 20;
        Assert.True(civil ? world.TryStartApeCivilWar(First) : world.TryStartApeWar(First, Second, blood));
        var war = Assert.Single(world.GetActiveApeWars());
        var recruits = world.GetApeWarParticipants(war.Id, true).Concat(world.GetApeWarParticipants(war.Id, false)).ToArray();
        Assert.NotEmpty(recruits);
        foreach (var recruit in recruits)
        {
            Assert.Equal(0, world.GetCritterWealthUpkeep(recruit.Id));
            Field(world, "_warriorCombatKills")[recruit.Id.Value] = 5;
            Assert.True(world.TryGetCritter(recruit.Id, out var veteran));
            Assert.True(veteran.IsVeteranWarrior);
            Assert.Equal(0, world.GetCritterWealthUpkeep(recruit.Id));
        }
        Assert.Equal(0, world.GetApeVillageWages(First));
        Assert.Equal(0, world.GetApeVillageWages(Second));
        Assert.Equal(civil ? 20 : 5, world.GetApeVillageWealth(First));
        world.AdvanceApeWealth();
        Assert.Equal(civil ? 20 : 5, world.GetApeVillageWealth(First));
        Assert.True(world.TryStopApeWar(First));
        Assert.All(recruits, recruit => Assert.Equal(0, world.GetCritterWealthUpkeep(recruit.Id)));
    }

    [Fact]
    public void WarHistoryKeepsOriginalSettlementIdentityAfterDestruction()
    {
        var world = Create();
        var attackerId = world.GetPopulationSettlementId(First);
        var defenderId = world.GetPopulationSettlementId(Second);
        Assert.True(world.TryStartApeWar(First, Second));
        Assert.True(world.TryStopApeWar(First));
        Assert.True(world.RemoveApeStructureAt(Second));
        var entry = Assert.Single(world.WarHistory);
        Assert.Equal(First, entry.AttackerPosition);
        Assert.Equal(Second, entry.DefenderPosition);
        Assert.Equal(attackerId, entry.AttackerSettlementId);
        Assert.Equal(defenderId, entry.DefenderSettlementId);
        Assert.NotEqual(entry.DefenderSettlementId, world.GetPopulationSettlementId(Second));
    }

    private const BindingFlags Private = BindingFlags.Instance | BindingFlags.NonPublic;
    private static readonly GridPosition First = new(10, 10), Second = new(45, 10);
    private static Dictionary<int, int> Field(SimulationWorld world, string name) =>
        (Dictionary<int, int>)typeof(SimulationWorld).GetField(name, Private)!.GetValue(world)!;
    private static int Tile(SimulationWorld world, GridPosition position) => position.Y * world.Width + position.X;
    private static CritterSnapshot[] Residents(SimulationWorld world, GridPosition village) =>
        Enumerable.Range(0, world.CritterCount).Select(world.GetCritter).Where(critter => world.GetApeHomeVillage(critter.Id) == village).ToArray();

    private static SimulationWorld Create(int attackers = 40, int defenders = 40, bool camp = false)
    {
        var world = new SimulationWorld(80, 50, Terrain.Plains, seed: 17)
            { SeasonsEnabled = false, ApeVillageMergingEnabled = false };
        NaturalEvents.SetEnabled(world, false);
        for (var y = 0; y < world.Height; y++)
        for (var x = 0; x < world.Width; x++) world.SetBiome(new(x, y), Biome.Grassland);
        Assert.True(world.TrySpawnTestApeVillage(First));
        Assert.True(camp ? world.TrySpawnBarbarianApeVillage(Second) : world.TrySpawnTestApeVillage(Second));
        while (world.CritterCount > 0) world.RemoveCritterAt(world.GetCritter(0).Position);
        for (var i = 0; i < attackers; i++) Add(world, First, CritterSpecies.Ape);
        for (var i = 0; i < defenders; i++) Add(world, Second, camp ? CritterSpecies.ApeWarrior : CritterSpecies.Ape);
        return world;
    }

    private static CritterId Add(SimulationWorld world, GridPosition village, CritterSpecies species)
    {
        var position = Enumerable.Range(1600, 2000).Select(tile => new GridPosition(tile % world.Width, tile / world.Width))
            .First(position => !world.IsOccupied(position));
        var id = world.AddCritter(species, position);
        Assert.True(world.TryAssignApeToVillage(id, village));
        return id;
    }

    [Theory]
    [InlineData(false, 0, 25, 0)]
    [InlineData(false, 5, 30, 0)]
    [InlineData(true, 20, 40, 5)]
    [InlineData(true, 0, 25, 0)]
    public void AttackersPayAfterTwentyFiveRecruitsWhileDefendersAreFree(bool blood, int wealth, int army, int remaining)
    {
        var world = Create();
        Field(world, "_apeVillageWealth")[Tile(world, First)] = wealth;
        Assert.True(world.TryStartApeWar(First, Second, blood));
        var war = Assert.Single(world.GetActiveApeWars());
        Assert.Equal(army, war.Armies.Attacking.Fighters);
        Assert.Equal(40, war.Armies.Defending.Fighters);
        Assert.Equal(remaining, world.GetApeVillageWealth(First));
        Assert.Equal(0, world.GetApeVillageWealth(Second));
    }

    [Fact]
    public void ReinforcementsDoNotResetTheFreeAllowance()
    {
        var world = Create();
        Assert.True(world.TryStartApeWar(First, Second));
        Assert.Equal(25, Assert.Single(world.GetActiveApeWars()).Armies.Attacking.Fighters);
        Field(world, "_apeVillageWealth")[Tile(world, First)] = 3;
        world.AdvanceApeWars();
        Assert.Equal(28, Assert.Single(world.GetActiveApeWars()).Armies.Attacking.Fighters);
        Assert.Equal(0, world.GetApeVillageWealth(First));
    }

    [Fact]
    public void AttackingVassalsShareFreeAllowanceAndPayFromTheirOwnTreasury()
    {
        var world = Create(18);
        var vassal = AddVassal(world);
        Field(world, "_apeVillageWealth")[Tile(world, vassal)] = 5;
        Assert.True(world.TryStartApeWar(First, Second));
        Assert.Equal(30, Assert.Single(world.GetActiveApeWars()).Armies.Attacking.Fighters);
        Assert.Equal(12, Residents(world, vassal).Count(critter => critter.Species is CritterSpecies.ApeWarrior));
        Assert.Equal(0, world.GetApeVillageWealth(vassal));
    }

    [Fact]
    public void AttackingVassalsCannotBypassCampAssaultCapOrSpendOnRejectedRecruits()
    {
        var world = Create(40, 5, camp: true);
        var vassal = AddVassal(world);
        Field(world, "_apeVillageWealth")[Tile(world, vassal)] = 100;
        Assert.True(world.TryStartApeWar(First, Second));
        Assert.Equal(10, Assert.Single(world.GetActiveApeWars()).Armies.Attacking.Fighters);
        Assert.Equal(100, world.GetApeVillageWealth(vassal));
        Assert.All(Residents(world, vassal), critter => Assert.Equal(CritterSpecies.Ape, critter.Species));
    }

    private static GridPosition AddVassal(SimulationWorld world)
    {
        var vassal = new GridPosition(30, 35);
        Assert.True(world.TrySpawnTestApeVillage(vassal));
        while (Residents(world, vassal).Length < 20) Add(world, vassal, CritterSpecies.Ape);
        Field(world, "_apeOverlords")[Tile(world, vassal)] = Tile(world, First);
        return vassal;
    }

    [Fact]
    public void ExistingSoldiersDoNotUseTheFreeRecruitmentAllowance()
    {
        var world = Create(25);
        for (var i = 0; i < 30; i++) Add(world, First, CritterSpecies.ApeWarrior);
        Assert.True(world.TryStartApeWar(First, Second));
        Assert.Equal(55, Assert.Single(world.GetActiveApeWars()).Armies.Attacking.Fighters);
        Assert.Equal(0, world.GetApeVillageWealth(First));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void CivilWarsDoNotChargeRecruitment(bool revolution)
    {
        var world = Create(80);
        Field(world, "_apeVillageWealth")[Tile(world, First)] = 20;
        Assert.True(world.TryStartApeCivilWar(First, culturalRevolution: revolution));
        var war = Assert.Single(world.GetActiveApeWars());
        Assert.Equal(80, war.Armies.Attacking.Fighters + war.Armies.Defending.Fighters);
        Assert.Equal(20, world.GetApeVillageWealth(First));
    }

    [Theory]
    [InlineData(false, false, 25)]
    [InlineData(false, true, 40)]
    [InlineData(true, true, 40)]
    public void LudditeJihadRequiresScholarsAndMakesRecruitmentFree(bool blood, bool scholars, int army)
    {
        var world = Create();
        ((Dictionary<int, ApeCulture>)typeof(SimulationWorld).GetField("_apeVillageCultures", Private)!.GetValue(world)!)
            [Tile(world, First)] = ApeCulture.Luddite;
        if (scholars) Add(world, Second, CritterSpecies.ApeScholar);
        Assert.True(world.TryStartApeWar(First, Second, blood));
        var war = Assert.Single(world.GetActiveApeWars());
        Assert.Equal(scholars, war.WarType.Contains("Jihad"));
        Assert.Equal(army, war.Armies.Attacking.StartingFighters);
        Assert.Equal(0, world.GetApeVillageWealth(First));
    }

    [Fact]
    public void CampAssaultCapsExistingSoldiersAndNewRecruitsAtDoubleDefenders()
    {
        var world = Create(40, 5, camp: true);
        for (var i = 0; i < 20; i++) Add(world, First, CritterSpecies.ApeWarrior);
        Field(world, "_apeVillageWealth")[Tile(world, First)] = 100;
        Assert.True(world.TryStartApeWar(First, Second));
        var war = Assert.Single(world.GetActiveApeWars());
        Assert.Equal(10, war.Armies.Attacking.StartingFighters);
        Assert.Equal(10, world.GetApeWarParticipants(war.Id, true).Count);
        Assert.Equal(100, world.GetApeVillageWealth(First));
        world.AdvanceApeWars();
        Assert.Equal(10, Assert.Single(world.GetActiveApeWars()).Armies.Attacking.StartingFighters);
    }

    [Fact]
    public void PredatorCullCapsAttackersAtDoubleWolves()
    {
        var world = Create();
        var den = new GridPosition(16, 10);
        Assert.True(world.TryPlaceWolfDen(den));
        Field(world, "_wolfDenCharges")[Tile(world, den)] = 0;
        foreach (var wolf in Enumerable.Range(0, world.CritterCount).Select(world.GetCritter)
            .Where(critter => critter.Species is CritterSpecies.Wolf).ToArray()) world.RemoveCritterAt(wolf.Position);
        for (var i = 0; i < 2; i++)
        {
            var wolf = world.AddCritter(CritterSpecies.Wolf, new(16 + i, 11));
            Field(world, "_wolfDenHomes")[wolf.Value] = Tile(world, den);
        }
        Field(world, "_apeVillageWealth")[Tile(world, First)] = 100;
        Assert.True(world.TryStartApeWar(First, den));
        var war = Assert.Single(world.GetActiveApeWars());
        Assert.Equal(4, war.Armies.Attacking.Fighters);
        Assert.Equal(100, world.GetApeVillageWealth(First));
        world.AdvanceApeWars();
        Assert.Equal(4, Assert.Single(world.GetActiveApeWars()).Armies.Attacking.StartingFighters);
    }
}
