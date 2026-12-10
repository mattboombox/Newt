using System.Reflection;
using Newt.Simulation;

namespace Newt.Simulation.Tests;

public sealed class WarRecruitmentTests
{
    [Fact]
    public void GrandWarDeathTollIncludesActiveAndFinishedWarsAndSurvivesHistoryTrimming()
    {
        var world = Create();
        Assert.Equal(0, world.WarDeathToll);
        Assert.True(world.TryStartApeWar(First, Second));
        foreach (var ape in Residents(world, Second).Take(3)) world.RemoveCritterAt(ape.Position);
        Assert.Equal(3, world.WarDeathToll);
        Assert.True(world.TryStopApeWar(First));
        Assert.True(world.TryStartApeWar(First, Second));
        foreach (var ape in Residents(world, First).Take(2)) world.RemoveCritterAt(ape.Position);
        Assert.Equal(5, world.WarDeathToll);
        Assert.True(world.TryStopApeWar(First));
        Assert.Equal(5, world.WarHistory.Sum(entry => entry.Casualties));
        ((List<WarHistoryEntry>)typeof(SimulationWorld).GetField("_warHistory", Private)!.GetValue(world)!).Clear();
        Assert.Equal(5, world.WarDeathToll);
        world.RemoveCritterAt(Residents(world, First).First().Position);
        Assert.Equal(5, world.WarDeathToll);
    }

    [Theory]
    [InlineData(5, 5, false, false)]
    [InlineData(6, 5, false, true)]
    [InlineData(4, 5, true, false)]
    [InlineData(6, 5, true, true)]
    public void AutomaticWarsRequireStrictlyMoreAvailableWarriorsThanDefenderUnemployed(int attackers, int defenders, bool blood, bool starts)
    {
        var world = Create(attackers, defenders);
        Assert.Equal(starts, world.TryStartAutomaticApeWar(First, Second, blood));
        Assert.Equal(starts ? 1 : 0, world.WarHistory.Count);
        if (!starts)
        {
            Assert.Equal(100, world.GetApeVillageWood(First));
            Assert.Equal(100, world.GetApeVillageWealth(First));
        }
    }

    [Theory]
    [InlineData(4, 10, false)]
    [InlineData(10, 4, false)]
    [InlineData(6, 6, true)]
    public void AutomaticWarPotentialRespectsBothRecruitmentResources(int wood, int wealth, bool starts)
    {
        var world = Create(10, 5);
        Field(world, "_apeVillageWood")[Tile(world, First)] = wood;
        Field(world, "_apeVillageWealth")[Tile(world, First)] = wealth;
        Assert.Equal(starts, world.TryStartAutomaticApeWar(First, Second));
        if (!starts)
        {
            Assert.Equal(wood, world.GetApeVillageWood(First));
            Assert.Equal(wealth, world.GetApeVillageWealth(First));
        }
    }

    [Theory]
    [InlineData(8, false)]
    [InlineData(9, true)]
    public void AutomaticWarCountsAffordableVassalRecruits(int vassalWealth, bool starts)
    {
        var world = Create(2, 10);
        var vassal = AddVassal(world);
        Field(world, "_apeVillageWealth")[Tile(world, vassal)] = vassalWealth;
        Assert.Equal(2 + vassalWealth, world.AutomaticWarAttackerPotential(Tile(world, First), Tile(world, Second)));
        Assert.Equal(starts, world.TryStartAutomaticApeWar(First, Second));
        if (starts) Assert.Equal(11, Assert.Single(world.GetActiveApeWars()).Armies.Attacking.Fighters);
    }

    [Fact]
    public void NaturalWarSelectionConsidersVassalsInsteadOfOnlyLocalUnemployed()
    {
        var world = Create(3, 10);
        for (var i = 0; i < 47; i++) Add(world, First, CritterSpecies.ApeFarmer);
        for (var i = 0; i < 40; i++) Add(world, Second, CritterSpecies.ApeFarmer);
        var vassal = AddVassal(world);
        Field(world, "_apeVillageWealth")[Tile(world, vassal)] = 10;
        NaturalEvents.SetEnabled(world, true);
        typeof(SimulationWorld).GetProperty(nameof(world.Tick))!.SetValue(world, (long)SimulationWorld.VillageWarCooldownTicks);
        var started = false;
        for (var attempt = 0; attempt < 10000 && !started; attempt++)
            started = world.TryStartVillageWar(Tile(world, First));
        Assert.True(started);
        Assert.Equal(13, Assert.Single(world.GetActiveApeWars()).Armies.Attacking.Fighters);
    }

    [Fact]
    public void VassalArmyCanSupportOverlordWithoutSpareRecruitsAtHome()
    {
        var world = Create(0, 5);
        for (var i = 0; i < 6; i++) Add(world, First, CritterSpecies.ApeFarmer);
        var vassal = AddVassal(world);
        Field(world, "_apeVillageWealth")[Tile(world, vassal)] = 6;
        Assert.True(world.TryStartAutomaticApeWar(First, Second));
        Assert.Equal(6, Assert.Single(world.GetActiveApeWars()).Armies.Attacking.Fighters);
        Assert.All(Residents(world, First), ape => Assert.Equal(CritterSpecies.ApeFarmer, ape.Species));
    }

    [Fact]
    public void AutomaticWarCountsBarracksArmyWithoutRecruitmentFunds()
    {
        var world = Create(2, 5);
        for (var i = 0; i < 6; i++)
        {
            var soldier = Add(world, First, CritterSpecies.ApeWarrior);
            ((HashSet<int>)typeof(SimulationWorld).GetField("_barracksWarriors", Private)!.GetValue(world)!).Add(soldier.Value);
        }
        Field(world, "_apeVillageWood")[Tile(world, First)] = 0;
        Field(world, "_apeVillageWealth")[Tile(world, First)] = 0;
        Assert.True(world.TryStartAutomaticApeWar(First, Second));
        Assert.Equal(6, Assert.Single(world.GetActiveApeWars()).Armies.Attacking.Fighters);
    }

    [Theory]
    [InlineData(2, false)]
    [InlineData(3, true)]
    public void AutomaticWarPotentialHonorsBomberWealthExemption(int wood, bool starts)
    {
        var world = Create(10, 2);
        ((Dictionary<int, ApeCulture>)typeof(SimulationWorld).GetField("_apeVillageCultures", Private)!.GetValue(world)!)
            [Tile(world, First)] = ApeCulture.Luddite;
        Field(world, "_apeVillageWood")[Tile(world, First)] = wood;
        Field(world, "_apeVillageWealth")[Tile(world, First)] = 0;
        Assert.Equal(starts, world.TryStartAutomaticApeWar(First, Second));
    }

    [Fact]
    public void PlayerWarToolBypassesAutomaticStrengthRequirement()
    {
        var world = Create(3, 10);
        Assert.False(world.TryStartAutomaticApeWar(First, Second));
        Assert.True(world.TryStartApeWar(First, Second));
    }

    [Fact]
    public void TouchingBorderConquestBypassesAutomaticStrengthRequirement()
    {
        var world = Create(3, 10);
        ((Dictionary<int, ApeCulture>)typeof(SimulationWorld).GetField("_apeVillageCultures", Private)!.GetValue(world)!)
            [Tile(world, First)] = ApeCulture.Monarchy;
        Assert.False(world.TryStartAutomaticApeWar(First, Second));
        var owners = Field(world, "_apeAuxiliaryVillages");
        for (var x = First.X + 1; x < Second.X; x++)
        {
            var tile = Tile(world, new(x, First.Y));
            typeof(SimulationWorld).GetMethod("SetApeStructure", Private)!.Invoke(world, [tile, ApeStructureKind.ResidentialDistrict]);
            owners[tile] = Tile(world, First);
        }
        typeof(SimulationWorld).GetMethod("AdvanceCultureBorderWars", Private)!.Invoke(world, null);
        Assert.True(world.IsApeVillageAtWar(First));
        Assert.Equal("Conquest", Assert.Single(world.GetActiveApeWars()).WarType);
    }

    [Fact]
    public void UnificationWarsBypassAutomaticStrengthRequirement()
    {
        var observed = false;
        for (ulong seed = 1; seed <= 12 && !observed; seed++)
        {
            var world = Create(3, 10, seed: seed);
            Assert.False(world.TryStartAutomaticApeWar(First, Second));
            for (var x = First.X + 1; x < Second.X; x++)
            {
                var tile = Tile(world, new(x, First.Y));
                typeof(SimulationWorld).GetMethod("SetApeStructure", Private)!.Invoke(world, [tile, ApeStructureKind.ResidentialDistrict]);
                Field(world, "_apeAuxiliaryVillages")[tile] = Tile(world, First);
            }
            world.ApeVillageMergingEnabled = true;
            world.MergeAdjacentApeVillages();
            if (world.GetActiveApeWars().Count == 0) continue;
            Assert.Equal("Unification War", Assert.Single(world.GetActiveApeWars()).WarType);
            observed = true;
        }
        Assert.True(observed);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void HistoryRecordsOnlySpoilsThatFitEvenWhenSeizedAfterArchiving(bool archivedFirst)
    {
        var world = Create();
        Assert.True(world.TryStartApeWar(First, Second));
        var wars = (System.Collections.IDictionary)typeof(SimulationWorld).GetField("_apeWars", Private)!.GetValue(world)!;
        var war = wars[Tile(world, First)]!;
        if (archivedFirst) Assert.True(world.TryStopApeWar(First));
        Field(world, "_apeVillageFood")[Tile(world, First)] = world.GetApeVillageFoodCapacity(First) - 2;
        Field(world, "_apeVillageWood")[Tile(world, First)] = world.GetApeVillageWoodCapacity(First) - 3;
        Field(world, "_apeVillageWealth")[Tile(world, First)] = world.GetApeVillageWealthCapacity(First) - 4;
        foreach (var field in new[] { "_apeVillageFood", "_apeVillageWood", "_apeVillageWealth" })
            Field(world, field)[Tile(world, Second)] = 10;
        var seize = typeof(SimulationWorld).GetMethod("SeizeWarResources", Private)!;
        seize.Invoke(world, [war, Tile(world, First), Tile(world, Second)]);
        seize.Invoke(world, [war, Tile(world, First), Tile(world, Second)]);
        if (!archivedFirst) Assert.True(world.TryStopApeWar(First));
        var entry = Assert.Single(world.WarHistory);
        var winner = Assert.Single(entry.Villages, village => village.Attacking);
        var loser = Assert.Single(entry.Villages, village => !village.Attacking);
        Assert.Equal(2, winner.GainedFood);
        Assert.Equal(3, winner.GainedWood);
        Assert.Equal(4, winner.GainedWealth);
        Assert.Equal(0, loser.GainedFood + loser.GainedWood + loser.GainedWealth);
        Assert.Equal("Stopped", entry.Result);
        Assert.NotNull(entry.EndYear);
    }

    [Fact]
    public void HistoryPreservesVillageParticipationLossesAndActualRecruitmentSpending()
    {
        var world = Create();
        Assert.True(world.TryStartApeWar(First, Second));
        var casualty = Residents(world, Second).First();
        world.RemoveCritterAt(casualty.Position);
        Add(world, First, CritterSpecies.Ape);
        world.AdvanceApeWars();
        Assert.True(world.TryStopApeWar(First));
        var entry = Assert.Single(world.WarHistory);
        var attacker = Assert.Single(entry.Villages, village => village.Attacking);
        var defender = Assert.Single(entry.Villages, village => !village.Attacking);
        Assert.Equal(41, attacker.Participants);
        Assert.Equal(41, attacker.RecruitmentWood);
        Assert.Equal(41, attacker.RecruitmentWealth);
        Assert.Equal(0, attacker.Casualties);
        Assert.Equal(40, defender.Participants);
        Assert.Equal(40, defender.RecruitmentWood);
        Assert.Equal(40, defender.RecruitmentWealth);
        Assert.Equal(1, defender.Casualties);
        Assert.Equal(1, entry.Casualties);
        Assert.True(world.RemoveApeStructureAt(Second));
        Assert.Equal(defender, Assert.Single(Assert.Single(world.WarHistory).Villages, village => !village.Attacking));
    }

    [Fact]
    public void HistoryUpdatesUnificationLabelAssignedAfterWarStarts()
    {
        var world = Create();
        Assert.True(world.TryStartApeWar(First, Second));
        var wars = (System.Collections.IDictionary)typeof(SimulationWorld).GetField("_apeWars", Private)!.GetValue(world)!;
        var war = wars[Tile(world, First)]!;
        war.GetType().GetField("MergeOnEnd")!.SetValue(war, true);
        Assert.Equal("Unification War", Assert.Single(world.WarHistory).Conflict);
        Assert.True(world.TryStopApeWar(First));
        Assert.Equal("Unification War", Assert.Single(world.WarHistory).Conflict);
        Assert.Equal("Unified", Assert.Single(world.WarHistory).Result);
        Assert.All(Assert.Single(world.WarHistory).Villages,
            village => Assert.Equal(0, village.GainedFood + village.GainedWood + village.GainedWealth));
    }

    [Fact]
    public void HistoryIncludesOverlordAndVassalSpendingSeparately()
    {
        var world = Create();
        var vassal = AddVassal(world);
        Field(world, "_apeVillageWealth")[Tile(world, vassal)] = 5;
        Assert.True(world.TryStartApeWar(vassal, Second));
        Assert.True(world.TryStopApeWar(vassal));
        var villages = Assert.Single(world.WarHistory).Villages;
        Assert.Equal(3, villages.Count);
        Assert.Equal(40, Assert.Single(villages, village => village.Position == First).RecruitmentWealth);
        Assert.Equal(5, Assert.Single(villages, village => village.Position == vassal).RecruitmentWealth);
        Assert.Equal(40, Assert.Single(villages, village => village.Position == Second).RecruitmentWealth);
    }

    [Fact]
    public void HistoryRecordsBomberDiscountAndFreeCivilWarRecruits()
    {
        var world = Create();
        ((Dictionary<int, ApeCulture>)typeof(SimulationWorld).GetField("_apeVillageCultures", Private)!.GetValue(world)!)
            [Tile(world, First)] = ApeCulture.Luddite;
        Assert.True(world.TryStartApeWar(First, Second));
        Assert.True(world.TryStopApeWar(First));
        var attacker = Assert.Single(Assert.Single(world.WarHistory).Villages, village => village.Attacking);
        Assert.Equal(40, attacker.RecruitmentWood);
        Assert.Equal(30, attacker.RecruitmentWealth);
        var civil = Create(80);
        Assert.True(civil.TryStartApeCivilWar(First));
        Assert.True(civil.TryStopApeWar(First));
        var rows = Assert.Single(civil.WarHistory).Villages;
        Assert.Equal(80, rows.Sum(village => village.Participants));
        Assert.All(rows, village =>
        {
            Assert.Equal(0, village.RecruitmentWood);
            Assert.Equal(0, village.RecruitmentWealth);
        });
    }

    [Theory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public void OverlordJoinsImpoverishedVassalsWarOnItsSide(bool vassalAttacks, bool blood)
    {
        var world = Create();
        var vassal = AddVassal(world);
        Field(world, "_apeVillageWealth")[Tile(world, vassal)] = 0;
        Assert.True(vassalAttacks ? world.TryStartApeWar(vassal, Second, blood) :
            world.TryStartApeWar(Second, vassal, blood));
        var war = Assert.Single(world.GetActiveApeWars());
        Assert.Equal(vassalAttacks ? vassal : Second, war.AttackerPosition);
        Assert.Equal(vassalAttacks ? Second : vassal, war.DefenderPosition);
        Assert.True(world.IsApeVillageAtWar(First));
        var reinforcements = Residents(world, First);
        Assert.Equal(40, reinforcements.Length);
        Assert.All(reinforcements, ape =>
        {
            Assert.Equal(CritterSpecies.ApeWarrior, ape.Species);
            Assert.True(world.TryGetApeWarSide(ape.Id, out var attacking));
            Assert.Equal(vassalAttacks, attacking);
        });
        Assert.Equal(60, world.GetApeVillageWealth(First));
        Assert.Equal(60, world.GetApeVillageWood(First));
        Assert.All(Residents(world, vassal), ape => Assert.Equal(CritterSpecies.Ape, ape.Species));
        Assert.True(world.TryStopApeWar(vassal));
        Assert.False(world.IsApeVillageAtWar(First));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void DefendingLeviesStopWhenEitherResourceRunsOut(bool blood)
    {
        var world = Create();
        Field(world, "_apeVillageWood")[Tile(world, Second)] = 3;
        Field(world, "_apeVillageWealth")[Tile(world, Second)] = 20;
        Assert.True(world.TryStartApeWar(First, Second, blood));
        Assert.Equal(3, Residents(world, Second).Count(ape => ape.Species is CritterSpecies.ApeWarrior));
        Assert.Equal(0, world.GetApeVillageWood(Second));
        Assert.Equal(17, world.GetApeVillageWealth(Second));
        Field(world, "_apeVillageWood")[Tile(world, Second)] = 20;
        Field(world, "_apeVillageWealth")[Tile(world, Second)] = 0;
        world.AdvanceApeWars();
        Assert.Equal(3, Residents(world, Second).Count(ape => ape.Species is CritterSpecies.ApeWarrior));
        Assert.Equal(20, world.GetApeVillageWood(Second));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void BombersCanBeRecruitedWithoutWealthOnEitherSide(bool defending)
    {
        var world = Create();
        var home = defending ? Second : First;
        ((Dictionary<int, ApeCulture>)typeof(SimulationWorld).GetField("_apeVillageCultures", Private)!.GetValue(world)!)
            [Tile(world, home)] = ApeCulture.Luddite;
        Field(world, "_apeVillageWealth")[Tile(world, home)] = 0;
        Assert.True(world.TryStartApeWar(First, Second));
        Assert.Equal(10, Residents(world, home).Count(ape => ape.Species is CritterSpecies.ApeBomber));
        Assert.DoesNotContain(Residents(world, home), ape => ape.Species is CritterSpecies.ApeWarrior);
        Assert.Equal(90, world.GetApeVillageWood(home));
        Assert.Equal(0, world.GetApeVillageWealth(home));
        world.AdvanceApeWars();
        Assert.Equal(90, world.GetApeVillageWood(home));
    }

    [Fact]
    public void BarbarianCampArmyDoesNotPayRecruitmentCosts()
    {
        var world = Create(40, 10, camp: true);
        Field(world, "_apeVillageWood")[Tile(world, Second)] = 0;
        Field(world, "_apeVillageWealth")[Tile(world, Second)] = 0;
        Assert.True(world.TryStartApeWar(Second, First, bloodWar: true));
        Assert.Equal(10, Assert.Single(world.GetActiveApeWars()).Armies.Attacking.Fighters);
        Assert.Equal(0, world.GetApeVillageWood(Second));
        Assert.Equal(0, world.GetApeVillageWealth(Second));
    }

    [Fact]
    public void OverlordDefendsVassalAgainstBarbarianRaid()
    {
        var world = Create(40, 10, camp: true);
        var vassal = AddVassal(world);
        Assert.True(world.TryStartApeWar(Second, vassal, bloodWar: true));
        Assert.True(world.IsApeVillageAtWar(First));
        Assert.All(Residents(world, First), ape =>
        {
            Assert.True(world.TryGetApeWarSide(ape.Id, out var attacking));
            Assert.False(attacking);
        });
        Assert.Equal(60, world.GetApeVillageWealth(First));
        Assert.Equal(60, world.GetApeVillageWood(First));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void BarracksDefendersJoinWithoutPayingAgain(bool blood)
    {
        var world = Create();
        var guard = Add(world, Second, CritterSpecies.ApeWarrior);
        ((HashSet<int>)typeof(SimulationWorld).GetField("_barracksWarriors", Private)!.GetValue(world)!).Add(guard.Value);
        Field(world, "_apeVillageWealth")[Tile(world, Second)] = 0;
        Field(world, "_apeVillageWood")[Tile(world, Second)] = 0;
        Assert.True(world.TryStartApeWar(First, Second, blood));
        Assert.True(world.TryGetApeWarSide(guard, out var attacking));
        Assert.False(attacking);
        Assert.Equal(0, world.GetApeVillageWealth(Second));
        Assert.Equal(0, world.GetApeVillageWood(Second));
    }

    [Theory]
    [InlineData(0, 20, 0, 0, 20)]
    [InlineData(1, 20, 1, 0, 19)]
    [InlineData(6, 20, 6, 0, 14)]
    [InlineData(40, 0, 0, 40, 0)]
    public void PaidWarRecruitsRequireBothWoodAndWealth(int wood, int wealth, int army, int remainingWood, int remainingWealth)
    {
        var world = Create();
        Field(world, "_apeVillageWood")[Tile(world, First)] = wood;
        Field(world, "_apeVillageWealth")[Tile(world, First)] = wealth;
        Assert.True(world.TryStartApeWar(First, Second));
        Assert.Equal(army, Assert.Single(world.GetActiveApeWars()).Armies.Attacking.Fighters);
        Assert.Equal(remainingWood, world.GetApeVillageWood(First));
        Assert.Equal(remainingWealth, world.GetApeVillageWealth(First));
    }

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
        Assert.Equal(civil ? 20 : 0, world.GetApeVillageWealth(First));
        world.AdvanceApeWealth();
        Assert.Equal(civil ? 20 : 0, world.GetApeVillageWealth(First));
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

    private static SimulationWorld Create(int attackers = 40, int defenders = 40, bool camp = false, ulong seed = 17)
    {
        var world = new SimulationWorld(80, 50, Terrain.Plains, seed: seed)
            { SeasonsEnabled = false, ApeVillageMergingEnabled = false };
        NaturalEvents.SetEnabled(world, false);
        for (var y = 0; y < world.Height; y++)
        for (var x = 0; x < world.Width; x++) world.SetBiome(new(x, y), Biome.Grassland);
        Assert.True(world.TrySpawnTestApeVillage(First));
        Assert.True(camp ? world.TrySpawnBarbarianApeVillage(Second) : world.TrySpawnTestApeVillage(Second));
        while (world.CritterCount > 0) world.RemoveCritterAt(world.GetCritter(0).Position);
        for (var i = 0; i < attackers; i++) Add(world, First, CritterSpecies.Ape);
        for (var i = 0; i < defenders; i++) Add(world, Second, camp ? CritterSpecies.ApeWarrior : CritterSpecies.Ape);
        Field(world, "_apeVillageWood")[Tile(world, First)] = 100;
        Field(world, "_apeVillageWood")[Tile(world, Second)] = 100;
        Field(world, "_apeVillageWealth")[Tile(world, First)] = 100;
        Field(world, "_apeVillageWealth")[Tile(world, Second)] = 100;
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
    [InlineData(false, 0, 0, 0)]
    [InlineData(false, 5, 5, 0)]
    [InlineData(true, 20, 20, 0)]
    [InlineData(true, 0, 0, 0)]
    public void BothSidesPayFromTheFirstRecruit(bool blood, int wealth, int army, int remaining)
    {
        var world = Create();
        Field(world, "_apeVillageWealth")[Tile(world, First)] = wealth;
        Assert.True(world.TryStartApeWar(First, Second, blood));
        var war = Assert.Single(world.GetActiveApeWars());
        Assert.Equal(army, war.Armies.Attacking.Fighters);
        Assert.Equal(40, war.Armies.Defending.Fighters);
        Assert.Equal(remaining, world.GetApeVillageWealth(First));
        Assert.Equal(60, world.GetApeVillageWealth(Second));
    }

    [Fact]
    public void ReinforcementsPayForEachNewRecruit()
    {
        var world = Create();
        Field(world, "_apeVillageWealth")[Tile(world, First)] = 0;
        Assert.True(world.TryStartApeWar(First, Second));
        Assert.Equal(0, Assert.Single(world.GetActiveApeWars()).Armies.Attacking.Fighters);
        Field(world, "_apeVillageWealth")[Tile(world, First)] = 3;
        world.AdvanceApeWars();
        Assert.Equal(3, Assert.Single(world.GetActiveApeWars()).Armies.Attacking.Fighters);
        Assert.Equal(0, world.GetApeVillageWealth(First));
    }

    [Fact]
    public void AttackingVassalsPayFromTheirOwnTreasury()
    {
        var world = Create(18);
        var vassal = AddVassal(world);
        Field(world, "_apeVillageWealth")[Tile(world, vassal)] = 5;
        Assert.True(world.TryStartApeWar(First, Second));
        Assert.Equal(23, Assert.Single(world.GetActiveApeWars()).Armies.Attacking.Fighters);
        Assert.Equal(5, Residents(world, vassal).Count(critter => critter.Species is CritterSpecies.ApeWarrior));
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
        Field(world, "_apeVillageWood")[Tile(world, vassal)] = 100;
        return vassal;
    }

    [Fact]
    public void BarracksSoldiersDoNotPayAgainToJoinWar()
    {
        var world = Create(25);
        for (var i = 0; i < 30; i++)
        {
            var id = Add(world, First, CritterSpecies.ApeWarrior);
            ((HashSet<int>)typeof(SimulationWorld).GetField("_barracksWarriors", Private)!.GetValue(world)!).Add(id.Value);
        }
        Field(world, "_apeVillageWealth")[Tile(world, First)] = 0;
        Assert.True(world.TryStartApeWar(First, Second));
        Assert.Equal(30, Assert.Single(world.GetActiveApeWars()).Armies.Attacking.Fighters);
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
    [InlineData(false, false, 40)]
    [InlineData(false, true, 40)]
    [InlineData(true, true, 40)]
    public void JihadChargesWoodAndWealthExceptBomberWealth(bool blood, bool scholars, int army)
    {
        var world = Create();
        ((Dictionary<int, ApeCulture>)typeof(SimulationWorld).GetField("_apeVillageCultures", Private)!.GetValue(world)!)
            [Tile(world, First)] = ApeCulture.Luddite;
        if (scholars) Add(world, Second, CritterSpecies.ApeScholar);
        Assert.True(world.TryStartApeWar(First, Second, blood));
        var war = Assert.Single(world.GetActiveApeWars());
        Assert.Equal(scholars, war.WarType.Contains("Jihad"));
        Assert.Equal(army, war.Armies.Attacking.StartingFighters);
        Assert.Equal(70, world.GetApeVillageWealth(First));
        Assert.Equal(60, world.GetApeVillageWood(First));
    }

    [Fact]
    public void CampAssaultCapsExistingSoldiersAndNewRecruitsAtDoubleDefenders()
    {
        var world = Create(40, 5, camp: true);
        for (var i = 0; i < 20; i++)
        {
            var id = Add(world, First, CritterSpecies.ApeWarrior);
            ((HashSet<int>)typeof(SimulationWorld).GetField("_barracksWarriors", Private)!.GetValue(world)!).Add(id.Value);
        }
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
        Assert.Equal(96, world.GetApeVillageWealth(First));
        world.AdvanceApeWars();
        Assert.Equal(4, Assert.Single(world.GetActiveApeWars()).Armies.Attacking.StartingFighters);
    }
}

