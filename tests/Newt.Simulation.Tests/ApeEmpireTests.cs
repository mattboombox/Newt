using System.Reflection;
using Newt.Game;
using Newt.Simulation;

namespace Newt.Simulation.Tests;

public sealed class ApeEmpireTests
{
    private static readonly GridPosition Lord = new(20, 30), Vassal = new(60, 30), Rival = new(100, 30), Other = new(140, 30);
    private const BindingFlags Private = BindingFlags.Instance | BindingFlags.NonPublic;
    private static int Tile(SimulationWorld w, GridPosition p) => p.Y * w.Width + p.X;
    private static IEnumerable<CritterSnapshot> Residents(SimulationWorld w, GridPosition home) =>
        Enumerable.Range(0, w.CritterCount).Select(w.GetCritter).Where(c => w.GetApeHomeVillage(c.Id) == home).ToArray();
    private static SimulationWorld World(ulong seed = 17)
    {
        var w = new SimulationWorld(160, 70, Terrain.Plains, seed) { SeasonsEnabled = false, ApeVillageMergingEnabled = false };
        NaturalEvents.SetEnabled(w, false);
        for (var y = 0; y < w.Height; y++)
        for (var x = 0; x < w.Width; x++) w.SetBiome(new(x, y), Biome.Grassland);
        foreach (var home in new[] { Lord, Vassal, Rival, Other })
        {
            Assert.True(w.TrySpawnTestApeVillage(home));
            Add(w, home, 12);
            ((Dictionary<int, int>)typeof(SimulationWorld).GetField("_apeVillageWood", Private)!.GetValue(w)!)[Tile(w, home)] = 100;
            ((Dictionary<int, int>)typeof(SimulationWorld).GetField("_apeVillageWealth", Private)!.GetValue(w)!)[Tile(w, home)] = 100;
        }
        return w;
    }
    private static void Add(SimulationWorld w, GridPosition home, int count)
    {
        for (var dy = -8; dy <= 8 && count > 0; dy++)
        for (var dx = -8; dx <= 8 && count > 0; dx++)
        {
            var p = new GridPosition(home.X + dx, home.Y + dy);
            if (w.IsOccupied(p) || w.GetApeStructure(p) is not null) continue;
            var id = w.AddCritter(CritterSpecies.Ape, p);
            Assert.True(w.TryAssignApeToVillage(id, home));
            count--;
        }
        Assert.Equal(0, count);
    }
    private static void FormEmpire(SimulationWorld w, ApeCulture culture = ApeCulture.Monarchy)
    {
        Assert.True(w.TryAssignApeCulture(Lord, culture, true));
        Assert.True(w.TryEstablishVassalage(Tile(w, Lord), Tile(w, Vassal)));
    }
    private static void DefeatCivilSide(SimulationWorld w, GridPosition home, bool attacking)
    {
        foreach (var c in Residents(w, home).Where(c => w.TryGetApeWarSide(c.Id, out var side) && side == attacking).ToArray())
            w.RemoveCritterAt(c.Position);
    }

    [Fact]
    public void RivalClaimsOnExistingVassalsStartOneEmpireWarWithoutFlippingThem()
    {
        var w = World(); FormEmpire(w);
        Assert.True(w.TryAssignApeCulture(Rival, ApeCulture.Luddite, true));
        Assert.True(w.TryEstablishVassalage(Tile(w, Rival), Tile(w, Other)));
        Assert.False(w.TryEstablishVassalage(Tile(w, Rival), Tile(w, Vassal)));
        var war = Assert.Single(w.GetActiveApeWars());
        for (var attempt = 0; attempt < 32; attempt++)
        {
            Assert.False(w.TryEstablishVassalage(Tile(w, Lord), Tile(w, Other)));
            Assert.False(w.TryEstablishVassalage(Tile(w, Rival), Tile(w, Vassal)));
            Assert.Equal(war.Id, Assert.Single(w.GetActiveApeWars()).Id);
            Assert.Equal(Lord, w.GetApeOverlord(Vassal));
            Assert.Equal(Rival, w.GetApeOverlord(Other));
        }
        foreach (var village in new[] { Lord, Vassal, Rival, Other }) Assert.True(w.IsApeVillageAtWar(village));
    }

    [Theory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public void RivalEmpireBorderContactsMobilizeBothRealmsAndKeepOneWar(bool firstVassal, bool secondVassal)
    {
        var w = World(); FormEmpire(w);
        Assert.True(w.TryAssignApeCulture(Rival, ApeCulture.Luddite, true));
        Assert.True(w.TryEstablishVassalage(Tile(w, Rival), Tile(w, Other)));
        var first = firstVassal ? Vassal : Lord;
        var second = secondVassal ? Other : Rival;
        var border = new GridPosition(second.X - 2, second.Y);
        var tile = Tile(w, border);
        typeof(SimulationWorld).GetMethod("SetApeStructure", Private)!.Invoke(w, [tile, ApeStructureKind.Farm]);
        ((Dictionary<int, int>)typeof(SimulationWorld).GetField("_apeAuxiliaryVillages", Private)!.GetValue(w)!)[tile] = Tile(w, first);
        typeof(SimulationWorld).GetMethod("AdvanceCultureBorderWars", Private)!.Invoke(w, null);
        var war = Assert.Single(w.GetActiveApeWars());
        Assert.Contains(war.AttackerPosition!.Value, new[] { Lord, Rival });
        Assert.Contains(war.DefenderPosition!.Value, new[] { Lord, Rival });
        var members = w.GetApeWarParticipants(war.Id, true).Concat(w.GetApeWarParticipants(war.Id, false)).ToArray();
        foreach (var village in new[] { Lord, Vassal, Rival, Other })
        {
            Assert.True(w.IsApeVillageAtWar(village));
            Assert.Contains(members, member => w.GetApeHomeVillage(member.Id) == village);
        }
        for (var secondTick = 1; secondTick <= 32; secondTick++)
        {
            typeof(SimulationWorld).GetProperty(nameof(w.Tick))!.SetValue(w, (long)secondTick * SimulationWorld.TicksPerSecond);
            typeof(SimulationWorld).GetMethod("AdvanceCultureBorderWars", Private)!.Invoke(w, null);
            Assert.Equal(war.Id, Assert.Single(w.GetActiveApeWars()).Id);
            Assert.Equal(Lord, w.GetApeOverlord(Vassal));
            Assert.Equal(Rival, w.GetApeOverlord(Other));
        }
    }

    [Fact]
    public void VassalArmiesCanCarryEmpireWarEvenWhenTheRulersHaveNoFighters()
    {
        var w = World(); FormEmpire(w);
        Assert.True(w.TryAssignApeCulture(Rival, ApeCulture.Luddite, true));
        Assert.True(w.TryEstablishVassalage(Tile(w, Rival), Tile(w, Other)));
        foreach (var root in new[] { Lord, Rival })
            foreach (var member in Residents(w, root).ToArray()) w.RemoveCritterAt(member.Position);
        Assert.True(w.TryStartApeWar(Vassal, Other));
        var war = Assert.Single(w.GetActiveApeWars());
        w.AdvanceApeWars();
        Assert.Equal(war.Id, Assert.Single(w.GetActiveApeWars()).Id);
        Assert.Contains(w.GetApeWarParticipants(war.Id, true), c => w.GetApeHomeVillage(c.Id) == Vassal);
        Assert.Contains(w.GetApeWarParticipants(war.Id, false), c => w.GetApeHomeVillage(c.Id) == Other);
    }

    [Fact]
    public void WarChartNamesOmitOverlordWhileHoverNamesKeepIt()
    {
        var w = World(); FormEmpire(w);
        Assert.True(w.TryStartApeWar(Vassal, Rival));
        var war = Assert.Single(w.GetActiveApeWars());
        Assert.Equal($"Barony #{w.GetApeVillageId(Vassal)}", war.Attacker);
        Assert.Contains($"(vassal of #{w.GetApeVillageId(Lord)})", w.GetApeSettlementName(Vassal));
    }

    [Fact]
    public void CivilWarNamesDistinguishNewCulturesAndVassalRebellions()
    {
        var plain = World();
        Assert.True(plain.TryStartApeCivilWar(Rival));
        Assert.Equal("Civil War", Assert.Single(plain.GetActiveApeWars()).WarType);

        var revolution = World();
        Assert.True(revolution.TryAssignApeCulture(Lord, ApeCulture.Monarchy, true));
        Assert.True(revolution.TryStartApeCivilWar(Lord, culturalRevolution: true));
        var culturalWar = Assert.Single(revolution.GetActiveApeWars());
        Assert.Equal("Cultural Revolution", culturalWar.WarType);
        Assert.True(culturalWar.IsCivilWar);
        Assert.Equal(ApeCulture.Monarchy, culturalWar.Armies.Attacking.Culture);
        Assert.Null(culturalWar.Armies.Defending.Culture);

        var rebellion = World(); FormEmpire(rebellion);
        Assert.True(rebellion.TryStartApeCivilWar(Vassal));
        Assert.Equal("Rebellion", Assert.Single(rebellion.GetActiveApeWars()).WarType);
    }

    [Fact]
    public void CulturedBorderWarIgnoresUnemployedRecruitComparison()
    {
        var w = World();
        Assert.True(w.TryAssignApeCulture(Lord, ApeCulture.Monarchy, true));
        Add(w, Rival, 20); // The uncultured neighbor has more potential recruits.
        var border = new GridPosition(Rival.X - 2, Rival.Y);
        var tile = Tile(w, border);
        typeof(SimulationWorld).GetMethod("SetApeStructure", Private)!.Invoke(w, [tile, ApeStructureKind.Farm]);
        ((Dictionary<int, int>)typeof(SimulationWorld).GetField("_apeAuxiliaryVillages", Private)!.GetValue(w)!)[tile] = Tile(w, Lord);
        typeof(SimulationWorld).GetMethod("AdvanceCultureBorderWars", Private)!.Invoke(w, null);
        Assert.True(w.IsApeVillageAtWar(Lord));
        Assert.True(w.IsApeVillageAtWar(Rival));
    }

    [Fact]
    public void VassalHoverPopulationExcludesOverlordAndOtherVassals()
    {
        var w = World(); FormEmpire(w);
        Assert.True(w.TryEstablishVassalage(Tile(w, Lord), Tile(w, Other)));
        Assert.Equal(Residents(w, Vassal).Count(), w.GetSettlementPopulation(Vassal));
        Assert.Equal(Vassal, w.GetSettlementHoverOwner(Vassal));
    }

    [Theory]
    [InlineData(ApeCulture.Monarchy)]
    [InlineData(ApeCulture.Luddite)]
    public void VassalCivilWarCallsOverlordAndSiblingVassalsAndRestoresTheirRoles(ApeCulture culture)
    {
        var w = World(); FormEmpire(w, culture);
        Assert.True(w.TryEstablishVassalage(Tile(w, Lord), Tile(w, Other)));
        Assert.True(w.TryStartApeCivilWar(Vassal));
        var war = Assert.Single(w.GetActiveApeWars());
        Assert.NotEmpty(w.GetApeWarParticipants(war.Id, true));
        foreach (var home in new[] { Lord, Other })
        {
            Assert.True(w.IsApeVillageAtWar(home));
            Assert.Contains(w.GetApeWarParticipants(war.Id, false), c => w.GetApeHomeVillage(c.Id) == home);
            Assert.DoesNotContain(w.GetApeWarParticipants(war.Id, true), c => w.GetApeHomeVillage(c.Id) == home);
        }
        Assert.True(w.TryStopApeWar(Vassal));
        foreach (var home in new[] { Lord, Vassal, Other }) Assert.False(w.IsApeVillageAtWar(home));
        Assert.Equal(Lord, w.GetApeOverlord(Vassal));
    }

    [Fact]
    public void VassalCivilWarDoesNotCallAlliesWhenLocalDefendersAlreadyOutnumberRebelsTwoToOne()
    {
        var w = World(); FormEmpire(w, ApeCulture.Luddite);
        foreach (var c in Residents(w, Vassal).Where(c => c.Species == CritterSpecies.Ape).Skip(2).ToArray())
            w.RemoveCritterAt(c.Position);
        if (!Residents(w, Vassal).Any(c => c.Species == CritterSpecies.ApeChieftain))
        {
            var chief = w.AddCritter(CritterSpecies.ApeChieftain, new(50, 10));
            Assert.True(w.TryAssignApeToVillage(chief, Vassal));
        }
        Assert.True(w.TryStartApeCivilWar(Vassal));
        var war = Assert.Single(w.GetActiveApeWars());
        Assert.True(war.Armies.Defending.Fighters >= war.Armies.Attacking.Fighters * 2);
        Assert.False(w.IsApeVillageAtWar(Lord));
    }

    [Fact]
    public void NaturalCivilWarCanStartInVassalAndMobilizeItsEmpire()
    {
        for (ulong seed = 1; seed <= 32; seed++)
        {
            var w = World(seed); FormEmpire(w); Add(w, Vassal, 100);
            NaturalEvents.SetEnabled(w, true);
            typeof(SimulationWorld).GetProperty(nameof(SimulationWorld.Tick))!
                .SetValue(w, (long)SimulationWorld.VillageWarCooldownTicks);
            for (var attempt = 0; attempt < 5000; attempt++)
            {
                if (!w.TryStartVillageWar(Tile(w, Vassal))) continue;
                if (w.GetActiveApeWars().SingleOrDefault() is not { WarType: "Rebellion" }) break;
                Assert.True(w.IsApeVillageAtWar(Vassal));
                Assert.True(w.IsApeVillageAtWar(Lord));
                return;
            }
        }
        Assert.Fail("No natural vassal civil war occurred across the deterministic seeds.");
    }

    [Fact]
    public void VassalRebelVictoryReleasesOnlyTheRebellingSettlement()
    {
        var w = World(); FormEmpire(w);
        Assert.True(w.TryEstablishVassalage(Tile(w, Lord), Tile(w, Other)));
        Assert.True(w.TryStartApeCivilWar(Vassal));
        var war = Assert.Single(w.GetActiveApeWars());
        foreach (var c in w.GetApeWarParticipants(war.Id, false)) w.RemoveCritterAt(c.Position);
        typeof(SimulationWorld).GetMethod("AdvanceApeWars", Private)!.Invoke(w, null);
        Assert.Null(w.GetApeOverlord(Vassal));
        Assert.Null(w.GetApeVillageCulture(Vassal));
        Assert.Equal(ApeCulture.Monarchy, w.GetApeVillageCulture(Lord));
        Assert.Equal(Lord, w.GetApeOverlord(Other));
        Assert.Empty(w.GetActiveApeWars());
    }

    [Fact]
    public void CultureIsUniqueAndMonarchyVassalsHaveBaronBishopAndNoRoyalUnits()
    {
        var w = World(); FormEmpire(w);
        Assert.False(w.TryAssignApeCulture(Rival, ApeCulture.Monarchy, true));
        Assert.True(w.TryAssignApeCulture(Rival, ApeCulture.Luddite, true));
        Assert.Equal(Lord, w.GetApeOverlord(Vassal));
        Assert.Equal(ApeCulture.Monarchy, w.GetApeVillageCulture(Vassal));
        Assert.Single(Residents(w, Vassal), c => c.Species == CritterSpecies.ApeBishop);
        Assert.DoesNotContain(Residents(w, Vassal), c => c.Species is CritterSpecies.ApeKing or CritterSpecies.ApeQueen or CritterSpecies.ApeRoyalGuard);
        typeof(SimulationWorld).GetMethod("TryRecruitApeChieftain", Private)!.Invoke(w, [Tile(w, Vassal)]);
        for (var i = 0; i < 31 * SimulationWorld.TicksPerSecond; i++)
        {
            // Keep this focused on recruitment rather than world movement and hunger.
            typeof(SimulationWorld).GetField("<Tick>k__BackingField", Private)!.SetValue(w, (long)i);
            typeof(SimulationWorld).GetMethod("TryRecruitApeChieftain", Private)!.Invoke(w, [Tile(w, Vassal)]);
        }
        var baron = Assert.Single(Residents(w, Vassal), c => w.IsApeBaron(c.Id));
        Assert.Equal(CritterSpecies.ApeChieftain, baron.Species);
        var barbarians = w.GetBarbarianPopulationBySpecies();
        var barons = PopulationCounts.BaronTotal(w);
        Assert.True(barons > 0);
        Assert.Equal(w.GetCritterCount(CritterSpecies.ApeChieftain),
            PopulationCounts.DetailedSpeciesTotal(w, CritterSpecies.ApeChieftain, barbarians) +
            barbarians[(int)CritterSpecies.ApeChieftain] + barons);
        Assert.True(w.IsApeBaron(PopulationCounts.FindCritter(w, CritterSpecies.ApeChieftain,
            PopulationCounts.Selection.Barons)!.Value.Id));
        var chief = PopulationCounts.FindCritter(w, CritterSpecies.ApeChieftain);
        Assert.True(chief is null || !w.IsApeBaron(chief.Value.Id));
        Assert.False(w.TryEstablishVassalage(Tile(w, Vassal), Tile(w, Other)));
        Assert.False(w.TryStartApeWar(Lord, Vassal));
    }

    [Fact]
    public void LudditeVassalsRecruitThreePriestsAndBombers()
    {
        var w = World(); FormEmpire(w, ApeCulture.Luddite);
        Assert.Equal(3, Residents(w, Vassal).Count(c => c.Species == CritterSpecies.ApeLudditePriest));
        Assert.True(w.TryStartApeWar(Lord, Rival));
        Assert.Contains(Residents(w, Vassal), c => c.Species == CritterSpecies.ApeBomber);
    }

    [Fact]
    public void CivilWarAttackersAreCulturelessAndGrayWhileDefendersKeepTheirCulture()
    {
        var w = World(); FormEmpire(w);
        Assert.True(w.TryStartApeCivilWar(Lord));
        var war = Assert.Single(w.GetActiveApeWars());
        var attackers = w.GetApeWarParticipants(war.Id, true);
        Assert.NotEmpty(attackers);
        Assert.Null(war.Armies.Attacking.Culture);
        foreach (var member in attackers)
        {
            Assert.True(w.IsCulturelessCivilWarAttacker(member.Id));
            Assert.Equal(SettlementFaction.Village, w.GetSettlementMemberFaction(member.Id));
        }
        foreach (var member in w.GetApeWarParticipants(war.Id, false))
        {
            Assert.False(w.IsCulturelessCivilWarAttacker(member.Id));
            Assert.Equal(SettlementFaction.Monarchy, w.GetSettlementMemberFaction(member.Id));
        }
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void OverlordWarsMobilizeBothRealmsAndRecognizeCoalitionEnemies(bool blood)
    {
        var w = World(); FormEmpire(w);
        Assert.True(w.TryAssignApeCulture(Rival, ApeCulture.Luddite, true));
        Assert.True(w.TryEstablishVassalage(Tile(w, Rival), Tile(w, Other)));
        Assert.True(w.TryStartApeWar(Lord, Rival, blood));
        var ally = Residents(w, Vassal).First(c => c.Species == CritterSpecies.ApeWarrior);
        var enemy = Residents(w, Other).First(c => c.Species is CritterSpecies.ApeWarrior or CritterSpecies.ApeBomber);
        Assert.True(w.TryGetApeWarSide(ally.Id, out var attacking)); Assert.True(attacking);
        Assert.True(w.TryGetApeWarSide(enemy.Id, out attacking)); Assert.False(attacking);
        int Index(CritterId id) => Enumerable.Range(0, w.CritterCount).Single(i => w.GetCritter(i).Id == id);
        Assert.True((bool)typeof(SimulationWorld).GetMethod("CanTargetWarApe", Private)!.Invoke(w, [Index(ally.Id), Index(enemy.Id)])!);
        Assert.True(w.TryStopApeWar(Vassal));
        foreach (var home in new[] { Lord, Vassal, Rival, Other }) Assert.False(w.IsApeVillageAtWar(home));
    }

    [Fact]
    public void VassalLocalWarsMobilizeOverlordButNotSibling()
    {
        var w = World(); FormEmpire(w);
        Assert.True(w.TryEstablishVassalage(Tile(w, Lord), Tile(w, Other)));
        Assert.True(w.TryStartApeWar(Vassal, Rival));
        Assert.True(w.IsApeVillageAtWar(Lord)); Assert.False(w.IsApeVillageAtWar(Other));
        Assert.True(w.IsApeVillageAtWar(Vassal));
    }

    [Theory]
    [InlineData(false, ApeCulture.Monarchy)]
    [InlineData(true, ApeCulture.Monarchy)]
    [InlineData(false, ApeCulture.Luddite)]
    [InlineData(true, ApeCulture.Luddite)]
    public void VassalIndependentVictoryAddsDefeatedSettlementToOverlordsEmpire(bool defending, ApeCulture culture)
    {
        var w = World(); FormEmpire(w, culture);
        Assert.True(w.TryStartApeWar(defending ? Rival : Vassal, defending ? Vassal : Rival));
        Assert.True(w.IsApeVillageAtWar(Lord));
        foreach (var member in Residents(w, Rival).Where(c =>
            c.Species is CritterSpecies.ApeWarrior or CritterSpecies.ApeRoyalGuard or CritterSpecies.ApeBomber).ToArray())
            w.RemoveCritterAt(member.Position);

        w.AdvanceApeWars();

        Assert.False(w.IsApeVillageAtWar(Vassal));
        Assert.Equal(Lord, w.GetApeOverlord(Vassal));
        Assert.Equal(Lord, w.GetApeOverlord(Rival));
        Assert.Empty(w.GetApeVassals(Vassal));
        Assert.Equal(culture, w.GetApeVillageCulture(Rival));
        Assert.Equal(ApeStructureKind.Village, w.GetApeStructure(Rival));
        Assert.False(w.TryStartApeWar(Vassal, Rival));
    }

    [Fact]
    public void RaidsAndRetaliationStayLocalAndCampsCannotBecomeVassalsOrOverlords()
    {
        var w = World(); FormEmpire(w);
        var camp = new GridPosition(100, 55);
        Assert.True(w.TrySpawnBarbarianApeVillage(camp));
        Assert.False(w.TryEstablishVassalage(Tile(w, camp), Tile(w, Rival)));
        Assert.False(w.TryEstablishVassalage(Tile(w, Lord), Tile(w, camp)));
        Assert.True(w.TryStartApeWar(camp, Lord, true));
        Assert.False(w.IsApeVillageAtWar(Vassal));
        Assert.True(w.TryStopApeWar(camp));
        Assert.True(w.TryStartApeWar(Lord, camp, true));
        Assert.False(w.IsApeVillageAtWar(Vassal));
    }

    [Fact]
    public void ConqueredOverlordReleasesItsVassalsAndBecomesVassal()
    {
        var w = World(); FormEmpire(w);
        Assert.True(w.TryAssignApeCulture(Rival, ApeCulture.Luddite, true));
        Assert.True(w.TryEstablishVassalage(Tile(w, Rival), Tile(w, Other)));
        Assert.True(w.TryStartApeWar(Lord, Rival));
        foreach (var home in new[] { Rival, Other })
            foreach (var c in Residents(w, home).Where(c => c.Species is CritterSpecies.ApeWarrior or CritterSpecies.ApeRoyalGuard or CritterSpecies.ApeBomber).ToArray())
                w.RemoveCritterAt(c.Position);
        w.AdvanceApeWars();
        Assert.Equal(Lord, w.GetApeOverlord(Rival));
        Assert.Null(w.GetApeOverlord(Other));
        Assert.Null(w.GetApeVillageCulture(Other));
        Assert.Equal(ApeCulture.Monarchy, w.GetApeVillageCulture(Rival));
        Assert.Equal(ApeStructureKind.Village, w.GetApeStructure(Rival));
        Assert.True(w.TryAssignApeCulture(Other, ApeCulture.Luddite, true));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void LosingOverlordCivilWarStartsOnlyLargestVassalsSuccessionWar(bool defendersWin)
    {
            var w = World(); FormEmpire(w);
            Assert.True(w.TryEstablishVassalage(Tile(w, Lord), Tile(w, Other)));
            Add(w, Other, 12);
            Assert.True(w.TryStartApeCivilWar(Lord));
            DefeatCivilSide(w, Lord, attacking: false);
            w.AdvanceApeWars();
            Assert.Null(w.GetApeOverlord(Vassal)); Assert.Null(w.GetApeOverlord(Other));
            Assert.False(w.IsApeVillageAtWar(Vassal));
            Assert.Null(w.GetApeVillageCulture(Vassal));
            Assert.Equal(SettlementFaction.Village, w.GetSettlementBuildingFaction(Vassal));
            Assert.True(w.IsApeVillageAtWar(Other));
            Assert.Equal("Succession War", Assert.Single(w.GetActiveApeWars()).WarType);
            Assert.Equal(SettlementFaction.Monarchy, w.GetSettlementBuildingFaction(Other));
            Assert.False(w.TryAssignApeCulture(Rival, ApeCulture.Monarchy, true));
            DefeatCivilSide(w, Other, attacking: defendersWin);
            w.AdvanceApeWars();
            Assert.Equal(defendersWin ? ApeCulture.Monarchy : (ApeCulture?)null, w.GetApeVillageCulture(Other));
            Assert.Null(w.GetApeVillageCulture(Vassal));
            Assert.Null(w.GetApeVillageCulture(Lord));
    }

    [Fact]
    public void OverlordAlreadySupportingVassalCannotStartAnotherWar()
    {
        var w = World(); FormEmpire(w);
        Assert.True(w.TryStartApeWar(Vassal, Rival));
        Assert.False(w.TryStartApeWar(Lord, Other));
        Assert.True(w.IsApeVillageAtWar(Lord));
        Assert.True(w.IsApeVillageAtWar(Vassal));
        Assert.False(w.IsApeVillageAtWar(Other));
        Assert.True(w.IsApeVillageAtWar(Rival));
    }

    [Fact]
    public void DestroyingAVassalDoesNotEndItsOverlordsWar()
    {
        var w = World(); FormEmpire(w);
        Assert.True(w.TryStartApeWar(Lord, Rival));
        Assert.True(w.RemoveApeStructureAt(Vassal));
        Assert.True(w.IsApeVillageAtWar(Lord));
        Assert.True(w.IsApeVillageAtWar(Rival));
        Assert.False(w.IsApeVillageAtWar(Vassal));
        Assert.Empty(w.GetApeVassals(Lord));
    }

    [Fact]
    public void OverlordDefendersWinningCivilWarKeepCultureAndVassals()
    {
        var w = World(); FormEmpire(w);
        Assert.True(w.TryStartApeCivilWar(Lord));
        Assert.False(w.IsApeVillageAtWar(Vassal));
        DefeatCivilSide(w, Lord, attacking: true);
        w.AdvanceApeWars();
        Assert.Equal(ApeCulture.Monarchy, w.GetApeVillageCulture(Lord));
        Assert.Equal(Lord, w.GetApeOverlord(Vassal));
    }

    [Fact]
    public void NecropolisHasUndeadColorAndMembersAndJoinsNoEmpire()
    {
        var w = World(); FormEmpire(w);
        var necropolis = new GridPosition(100, 55);
        Assert.True(w.TryPlaceNecropolis(necropolis));
        Assert.Equal(SettlementFaction.Necropolis, w.GetSettlementTerritoryFaction(necropolis));
        Assert.False(w.TryEstablishVassalage(Tile(w, Lord), Tile(w, necropolis)));
        Assert.False(w.TryEstablishVassalage(Tile(w, necropolis), Tile(w, Rival)));
        var lich = w.GetNecropolis(necropolis)!.Lich;
        Assert.Equal(SettlementFaction.Necropolis, w.GetSettlementMemberFaction(lich));
        Assert.Equal(necropolis, w.GetSettlementMemberHome(lich));
        Assert.Equal(((byte)195, (byte)215, (byte)125), MapViewScale.TileColor(MapView.Economy, w, necropolis));
        Assert.True(w.TryStartApeWar(Lord, necropolis));
        var undeadWar = Assert.Single(w.GetActiveApeWars());
        Assert.Contains(w.GetApeWarParticipants(undeadWar.Id, false), member => member.Id == lich);
        Assert.Contains(w.GetApeWarParticipants(undeadWar.Id, false), member => member.Species is CritterSpecies.UndeadWarrior);
        Assert.True(w.IsApeVillageAtWar(Vassal));
        Assert.True(w.TryStopApeWar(necropolis));
        Assert.False(w.IsApeVillageAtWar(Vassal));
    }

    [Fact]
    public void HoveringMembersAwayFromTerritoryIdentifiesTheirOwnVillageRatherThanTheirOverlord()
    {
        var w = World(); FormEmpire(w);
        var member = Residents(w, Vassal).First(c => w.GetSettlementTerritoryOwner(c.Position) is null);
        Assert.Equal(Vassal, w.GetSettlementMemberHome(member.Id));
        Assert.Equal(Vassal, w.GetSettlementHoverOwner(member.Position));
        Assert.Equal(Rival, w.GetSettlementHoverOwner(Residents(w, Rival).First().Position));
        Assert.Null(w.GetSettlementHoverOwner(new(-1, 0)));
        Assert.Null(w.GetSettlementHoverOwner(new(0, 69)));
    }

    [Fact]
    public void TerritoryEdgesSeparateTouchingSettlementsEvenWithTheSameColor()
    {
        var w = World();
        // Gray shades repeat after sixteen identities; borders must still distinguish owners.
        var ids = (Dictionary<int, int>)typeof(SimulationWorld).GetField("_apeVillageIds", Private)!.GetValue(w)!;
        ids[Tile(w, Vassal)] = ids[Tile(w, Lord)] + 16;
        var building = new GridPosition(Lord.X + 2, Lord.Y);
        var buildingTile = Tile(w, building);
        typeof(SimulationWorld).GetMethod("SetApeStructure", Private)!.Invoke(w, [buildingTile, ApeStructureKind.Farm]);
        ((Dictionary<int, int>)typeof(SimulationWorld).GetField("_apeAuxiliaryVillages", Private)!.GetValue(w)!)
            [buildingTile] = Tile(w, Vassal);
        var touchingTile = new GridPosition(Lord.X + 1, Lord.Y);
        Assert.Equal(MapViewScale.TileColor(MapView.Economy, w, touchingTile), MapViewScale.TileColor(MapView.Economy, w, building));
        Assert.Equal(RiverConnection.East, w.GetSettlementTerritoryEdges(touchingTile));
        Assert.Equal(RiverConnection.West, w.GetSettlementTerritoryEdges(building));
        Assert.Equal(RiverConnection.None, w.GetSettlementTerritoryEdges(Lord));
        Assert.Equal(RiverConnection.None, w.GetSettlementTerritoryEdges(new(0, 69)));
    }

    [Fact]
    public void SettlementTerritoryOnlyCoversFootprintAndItsEightNeighborsIncludingWrappedEdge()
    {
        var w = new SimulationWorld(40, 14, Terrain.Plains, seed: 17);
        for (var y = 0; y < w.Height; y++)
        for (var x = 0; x < w.Width; x++) w.SetBiome(new(x, y), Biome.Grassland);
        var home = new GridPosition(0, 6);
        Assert.True(w.TrySpawnTestApeVillage(home));
        var claimed = 0;
        for (var y = 0; y < w.Height; y++)
        for (var x = 0; x < w.Width; x++)
        {
            var immediate = (x is 0 or 1 or 39) && Math.Abs(y - home.Y) <= 1;
            Assert.Equal(immediate ? SettlementFaction.Village : SettlementFaction.None,
                w.GetSettlementTerritoryFaction(new(x, y)));
            Assert.Equal(immediate ? home : (GridPosition?)null, w.GetSettlementTerritoryOwner(new(x, y)));
            if (immediate) claimed++;
        }
        Assert.Equal(9, claimed);
        Assert.Equal(RiverConnection.None, w.GetSettlementTerritoryEdges(home));
        Assert.Equal(RiverConnection.West, w.GetSettlementTerritoryEdges(new(39, home.Y)));
        Assert.Null(w.GetSettlementTerritoryOwner(new(-1, 6)));
        Assert.True(w.RemoveApeStructureAt(home));
        Assert.Null(w.GetSettlementTerritoryOwner(home));
    }

    [Fact]
    public void RuinsDoNotClaimTheirFootprintOrSpreadSettlementTerritory()
    {
        var w = World();
        var ruin = new GridPosition(40, 10);
        var tile = Tile(w, ruin);
        typeof(SimulationWorld).GetMethod("SetApeStructure", Private)!.Invoke(w, [tile, ApeStructureKind.Ruin]);
        // Even a leftover ownership entry must not turn rubble into a territory source.
        ((Dictionary<int, int>)typeof(SimulationWorld).GetField("_apeAuxiliaryVillages", Private)!.GetValue(w)!)[tile] = Tile(w, Lord);
        for (var dy = -1; dy <= 1; dy++)
        for (var dx = -1; dx <= 1; dx++)
        {
            var position = new GridPosition(ruin.X + dx, ruin.Y + dy);
            Assert.Null(w.GetSettlementTerritoryOwner(position));
            Assert.Equal(SettlementFaction.None, w.GetSettlementTerritoryFaction(position));
        }
        Assert.Equal(ApeStructureKind.Ruin, w.GetApeStructure(ruin));
    }

    [Fact]
    public void MegaWallsNeverReceiveSettlementTerritoryAndTerrainEditsRefreshOwnership()
    {
        var w = World(); FormEmpire(w);
        var perimeter = new GridPosition(Vassal.X + 1, Vassal.Y + 1);
        Assert.Equal(Vassal, w.GetSettlementTerritoryOwner(perimeter));
        w.SetTerrain(perimeter, Terrain.MegaWall);
        Assert.Null(w.GetSettlementTerritoryOwner(perimeter));
        Assert.Equal(SettlementFaction.None, w.GetSettlementTerritoryFaction(perimeter));
        Assert.NotEqual(MapViewScale.SettlementColor(SettlementFaction.Monarchy),
            MapViewScale.TileColor(MapView.Economy, w, perimeter));
        w.SetTerrain(perimeter, Terrain.Plains);
        Assert.Equal(Vassal, w.GetSettlementTerritoryOwner(perimeter));
    }

    [Fact]
    public void BarbarianCampTerritoriesKeepDistinctColorsWhenAnotherCampIsRemoved()
    {
        var w = World();
        var first = new GridPosition(20, 55);
        var second = new GridPosition(60, 55);
        Assert.True(w.TrySpawnBarbarianApeVillage(first));
        Assert.True(w.TrySpawnBarbarianApeVillage(second));
        var color = MapViewScale.TileColor(MapView.Economy, w, first);
        Assert.NotEqual(color, MapViewScale.TileColor(MapView.Economy, w, second));
        Assert.Equal(color, MapViewScale.TileColor(MapView.Economy, w, new(first.X + 1, first.Y)));
        Assert.Equal(color, MapViewScale.SettlementColor(SettlementFaction.Barbarian, w.GetApeVillageId(first)!.Value));
        Assert.True(w.RemoveApeStructureAt(second));
        Assert.Equal(color, MapViewScale.TileColor(MapView.Economy, w, first));
    }

    [Fact]
    public void SettlementViewColorsBuildingsTerritoryAndMembersByOverlord()
    {
        var w = World(); FormEmpire(w);
        Assert.Equal(SettlementFaction.Monarchy, w.GetSettlementBuildingFaction(Vassal));
        Assert.Equal(SettlementFaction.Monarchy, w.GetSettlementTerritoryFaction(new(Vassal.X + 1, Vassal.Y)));
        Assert.Equal(Vassal, w.GetSettlementTerritoryOwner(new(Vassal.X + 1, Vassal.Y)));
        Assert.Equal(MapViewScale.SettlementColor(SettlementFaction.Monarchy), MapViewScale.TileColor(MapView.Economy, w, Vassal));
        foreach (var c in Residents(w, Vassal)) Assert.Equal(SettlementFaction.Monarchy, w.GetSettlementMemberFaction(c.Id));
        Assert.Equal(SettlementFaction.Village, w.GetSettlementBuildingFaction(Rival));
        Assert.True(w.RemoveApeStructureAt(Lord));
        Assert.Null(w.GetApeOverlord(Vassal));
        Assert.Equal(SettlementFaction.Village, w.GetSettlementTerritoryFaction(Vassal));
    }
}
