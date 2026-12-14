using System.Reflection;
using Newt.Simulation;

namespace Newt.Simulation.Tests;

public sealed class ApeCultureTests
{
    [Theory]
    [InlineData(ApeCulture.Luddite)]
    [InlineData(ApeCulture.Monarchy)]
    public void RevolutionCiviliansStayGrayWhileCulturalRolesKeepTheirFaction(ApeCulture culture)
    {
        var world = World();
        Add(world, First, CritterSpecies.ApeWarrior, 12);
        Assert.True(world.TryAssignApeCulture(First, culture, true));
        Add(world, First, CritterSpecies.ApeFarmer, 2);
        Add(world, First, CritterSpecies.ApeLumberjack, 2);
        var civilians = Residents(world, First).Where(ape => ape.Species is CritterSpecies.ApeFarmer or CritterSpecies.ApeLumberjack).ToArray();
        Assert.True(world.TryStartApeCivilWar(First, culturalRevolution: true));
        Assert.All(civilians, ape => Assert.Equal(SettlementFaction.Village, world.GetSettlementMemberFaction(ape.Id)));
        var roles = Residents(world, First).Where(ape => ape.Species is CritterSpecies.ApeLudditePriest or CritterSpecies.ApeKing or
            CritterSpecies.ApeQueen or CritterSpecies.ApeBishop or CritterSpecies.ApeRoyalGuard).ToArray();
        Assert.NotEmpty(roles);
        var faction = culture is ApeCulture.Monarchy ? SettlementFaction.Monarchy : SettlementFaction.Luddite;
        Assert.All(roles, ape => Assert.Equal(faction, world.GetSettlementMemberFaction(ape.Id)));
        Assert.True(world.TryStopApeWar(First));
        Assert.All(civilians, ape => Assert.Equal(faction, world.GetSettlementMemberFaction(ape.Id)));
    }

    [Theory]
    [InlineData(ApeCulture.Luddite)]
    [InlineData(ApeCulture.Monarchy)]
    public void RevolutionRecruitsAllUnemployedApesIncludingLaterArrivalsForFree(ApeCulture culture)
    {
        var world = World();
        Add(world, First, CritterSpecies.Ape, 20);
        Assert.True(world.TryAssignApeCulture(First, culture, true));
        var unemployed = Residents(world, First).Where(ape => ape.Species is CritterSpecies.Ape).ToArray();
        Assert.True(world.TryStartApeCivilWar(First, culturalRevolution: true));
        Assert.All(unemployed, ape => Assert.True(world.TryGetApeWarSide(ape.Id, out _)));
        var original = Residents(world, First).Select(ape => ape.Id).ToHashSet();
        Add(world, First, CritterSpecies.Ape, 4);
        var arrivals = Residents(world, First).Where(ape => !original.Contains(ape.Id)).ToArray();
        world.AdvanceApeWars();
        Assert.Equal(4, arrivals.Length);
        Assert.All(arrivals, ape =>
        {
            Assert.True(world.TryGetCritter(ape.Id, out var recruited));
            Assert.True(recruited.Species is CritterSpecies.ApeWarrior or CritterSpecies.ApeBomber);
            Assert.True(world.TryGetApeWarSide(ape.Id, out _));
        });
        Assert.DoesNotContain(Residents(world, First), ape => ape.Species is CritterSpecies.Ape);
        Assert.All(Assert.Single(world.WarHistory).Villages, village =>
        {
            Assert.Equal(0, village.RecruitmentWood);
            Assert.Equal(0, village.RecruitmentWealth);
        });
    }

    [Theory]
    [InlineData(ApeCulture.Luddite, true, true)]
    [InlineData(ApeCulture.Luddite, true, false)]
    [InlineData(ApeCulture.Monarchy, true, true)]
    [InlineData(ApeCulture.Monarchy, true, false)]
    [InlineData(ApeCulture.Luddite, false, true)]
    [InlineData(ApeCulture.Luddite, false, false)]
    [InlineData(ApeCulture.Monarchy, false, true)]
    [InlineData(ApeCulture.Monarchy, false, false)]
    public void RevolutionAttacksCulturelessVillageWhileCivilWarDefendsEstablishedCulture(
        ApeCulture culture, bool revolution, bool cultureWins)
    {
        var w = World();
        Add(w, First, CritterSpecies.ApeWarrior, 12);
        Assert.True(w.TryAssignApeCulture(First, culture, true));
        Assert.True(w.TryStartApeCivilWar(First, culturalRevolution: revolution));
        var active = Assert.Single(w.GetActiveApeWars());
        var label = revolution ? "Cultural Revolution" : "Civil War";
        Assert.Equal(label, active.WarType);
        Assert.Equal(label, Assert.Single(w.WarHistory).Conflict);
        Assert.Equal(revolution ? culture : (ApeCulture?)null, active.Armies.Attacking.Culture);
        Assert.Equal(revolution ? (ApeCulture?)null : culture, active.Armies.Defending.Culture);
        var culturalFaction = culture is ApeCulture.Monarchy ? SettlementFaction.Monarchy : SettlementFaction.Luddite;
        Assert.Equal(revolution ? SettlementFaction.Village : culturalFaction, w.GetSettlementTerritoryFaction(First));
        Assert.Equal(revolution ? SettlementFaction.Village : culturalFaction, w.GetSettlementBuildingFaction(First));
        Assert.StartsWith(revolution ? "Village #" : culture is ApeCulture.Monarchy ? "Kingdom #" : "Sanctum #",
            w.GetApeSettlementName(First));
        var fighters = Residents(w, First).Where(c => w.TryGetApeWarSide(c.Id, out _)).ToArray();
        foreach (var fighter in fighters)
        {
            Assert.True(w.TryGetApeWarSide(fighter.Id, out var attacking));
            var cultured = attacking == revolution;
            Assert.Equal(cultured ? culture is ApeCulture.Monarchy ? SettlementFaction.Monarchy : SettlementFaction.Luddite
                : SettlementFaction.Village, w.GetSettlementMemberFaction(fighter.Id));
            if (fighter.Species is CritterSpecies.ApeWarrior)
                Assert.Equal(cultured, culture is ApeCulture.Luddite
                    ? w.UsesLudditeWarriorAppearance(fighter.Id) : w.UsesMonarchyWarriorAppearance(fighter.Id));
        }
        foreach (var fighter in fighters)
        {
            w.TryGetApeWarSide(fighter.Id, out var attacking);
            if ((attacking == revolution) != cultureWins) w.RemoveCritterAt(fighter.Position);
        }
        w.AdvanceApeWars();
        Assert.False(w.IsApeVillageAtWar(First));
        Assert.Equal(cultureWins ? culture : (ApeCulture?)null, w.GetApeVillageCulture(First));
        Assert.Equal(cultureWins ? culturalFaction : SettlementFaction.Village, w.GetSettlementTerritoryFaction(First));
        Assert.StartsWith(cultureWins ? culture is ApeCulture.Monarchy ? "Kingdom #" : "Sanctum #" : "Village #",
            w.GetApeSettlementName(First));
        Assert.Equal(label, Assert.Single(w.WarHistory).Conflict);
        Assert.NotNull(Assert.Single(w.WarHistory).EndYear);
    }

    [Fact]
    public void ExistingCultureSurvivesPopulationDipAndRegrowthWithoutAnotherEvent()
    {
        var w = World();
        Assert.True(w.TryAssignApeCulture(First, ApeCulture.Monarchy, ignorePopulationRequirement: true));
        var tile = Tile(w, First);
        Assert.False(w.TryDevelopApeCulture(tile));
        Add(w, First, CritterSpecies.Ape, 250 - Residents(w, First).Length);
        Assert.False(w.TryDevelopApeCulture(tile));
        Assert.Equal(ApeCulture.Monarchy, w.GetApeVillageCulture(First));
        Assert.False(w.IsApeVillageAtWar(First));
        w.RemoveCritterAt(Residents(w, First).Last().Position);
        Assert.False(w.TryDevelopApeCulture(tile));
        Add(w, First, CritterSpecies.Ape, 1);
        Assert.False(w.TryDevelopApeCulture(tile));
        Assert.Equal(ApeCulture.Monarchy, w.GetApeVillageCulture(First));
        Assert.False(w.IsApeVillageAtWar(First));
    }
    private static readonly GridPosition First = new(15, 15), Second = new(35, 15);
    private static SimulationWorld World(ulong seed = 17)
    {
        var world = new SimulationWorld(80, 40, Terrain.Plains, seed) { ApeVillageMergingEnabled = false, SeasonsEnabled = false, HasOceans=false };
        NaturalEvents.SetEnabled(world, false);
        foreach (var p in Positions(world)) world.SetBiome(p, Biome.Grassland);
        Assert.True(world.TrySpawnTestApeVillage(First));
        Add(world, First, CritterSpecies.Ape, 1);
        return world;
    }
    private static IEnumerable<GridPosition> Positions(SimulationWorld w) => Enumerable.Range(0, w.Width * w.Height)
        .Select(i => new GridPosition(i % w.Width, i / w.Width));
    private static CritterSnapshot[] Residents(SimulationWorld w, GridPosition village) =>
        Enumerable.Range(0, w.CritterCount).Select(w.GetCritter).Where(c => w.GetApeHomeVillage(c.Id) == village).ToArray();
    private static int Tile(SimulationWorld w, GridPosition p) => p.Y * w.Width + p.X;
    private static Dictionary<int, int> Homes(SimulationWorld w) =>
        (Dictionary<int, int>)typeof(SimulationWorld).GetField("_apeVillageHomes", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(w)!;
    private static void Add(SimulationWorld w, GridPosition village, CritterSpecies species, int count)
    {
        foreach (var p in Positions(w).Where(p => !w.IsOccupied(p) && w.GetApeStructure(p) is null).Take(count).ToArray())
            Homes(w)[w.AddCritter(species, p).Value] = Tile(w, village);
    }
    private static void Convert(SimulationWorld w, GridPosition village) => Assert.True(w.TryAssignApeCulture(village, ApeCulture.Luddite, true));

    [Fact]
    public void ManualConversionRecruitsThreeExistingApesKeepsChiefAndStripsResearch()
    {
        var w = World();
        Add(w, First, CritterSpecies.ApeChieftain, 1);
        var chief = Residents(w, First).Single(c => c.Species == CritterSpecies.ApeChieftain).Id;
        Assert.Contains(Positions(w), p => w.TryPlaceApeBuilding(p, ApeStructureKind.Library));
        LegacyApeResearch.Seed(w, Tile(w, First));
        Assert.False(w.TryAssignApeCulture(First, ApeCulture.Luddite));
        var before = w.CritterCount;
        var recruits = Residents(w, First).Where(c => c.Species == CritterSpecies.Ape).Select(c => c.Id).ToHashSet();
        Convert(w, First);
        Assert.Equal(before, w.CritterCount);
        Assert.All(Residents(w, First).Where(c => c.Species == CritterSpecies.ApeLudditePriest),
            c => Assert.Contains(c.Id, recruits));
        Assert.Equal(ApeCulture.Luddite, w.GetApeVillageCulture(First));
        Assert.Equal(3, Residents(w, First).Count(c => c.Species == CritterSpecies.ApeLudditePriest));
        Assert.True(w.TryGetCritter(chief, out var retained));
        Assert.Equal(CritterSpecies.ApeChieftain, retained.Species);
        Assert.Single(Positions(w), p => w.GetApeStructure(p) == ApeStructureKind.LudditeTemple);
        Assert.DoesNotContain(Positions(w), p => w.GetApeStructure(p) == ApeStructureKind.Library);
        Assert.Empty(w.GetApeVillageTechnologies(First));
        Assert.False(w.TryResearchApeTechnology(Tile(w, First), ApeTechnology.Aquaculture));
        Assert.False(w.TryPlaceApeBuilding(First, ApeStructureKind.Library));
        Assert.False(w.TryBuildApeStructure(Tile(w, First), ApeStructureKind.Library));
        Assert.False(w.TryAssignApeCulture(First, ApeCulture.Luddite, true));
    }

    [Fact]
    public void CultureChoiceOccursAt250WithoutNaturalEventsOrMinuteBoundary()
    {
        var w = World();
        ConstructionTestSetup.EnsureLumberjack(w, First);
        Add(w, First, CritterSpecies.Ape, 249 - Residents(w, First).Length);
        for (var i = 0; i < 10; i++) Assert.False(w.TryDevelopApeCulture(Tile(w, First)));
        var completed = (HashSet<int>)typeof(SimulationWorld).GetField("_apeVillageCultureChoicesCompleted", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(w)!;
        Assert.DoesNotContain(Tile(w, First), completed);
        Add(w, First, CritterSpecies.Ape, 1);
        typeof(SimulationWorld).GetProperty(nameof(w.Tick))!.SetValue(w, 1L);
        w.TryDevelopApeCulture(Tile(w, First));
        ConstructionTestSetup.Finish(w, First);
        Assert.Contains(Tile(w, First), completed);
        var culture = w.GetApeVillageCulture(First);
        for (var i = 0; i < 10; i++) Assert.False(w.TryDevelopApeCulture(Tile(w, First)));
        Assert.Equal(culture, w.GetApeVillageCulture(First));
    }

    [Fact]
    public void MilestoneAlwaysChoosesCultureAndCanStartCivilWar()
    {
        var observed = new HashSet<ApeCulture?>();
        var warOutcomes = new HashSet<bool>();
        for (ulong seed = 1; seed <= 64; seed++)
        {
            var w = World(seed);
            ConstructionTestSetup.EnsureLumberjack(w, First);
            Add(w, First, CritterSpecies.Ape, 250 - Residents(w, First).Length);
            var population = w.CritterCount;
            ((Dictionary<int, int>)typeof(SimulationWorld).GetField("_apeVillageWood", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(w)!)[Tile(w, First)] = 10;
            w.TryDevelopApeCulture(Tile(w, First));
            ConstructionTestSetup.Finish(w, First);
            var culture = w.GetApeVillageCulture(First);
            var chosen=((Dictionary<int,ApeCulture>)typeof(SimulationWorld).GetField("_apeVillageCultureChoices",BindingFlags.Instance|BindingFlags.NonPublic)!.GetValue(w)!)[Tile(w,First)];
            observed.Add(chosen);
            Assert.Equal(population, w.CritterCount);
            var war = Residents(w, First).Any(c => w.TryGetApeWarSide(c.Id, out _));
            Assert.Equal(chosen,culture);
            if(war && Assert.Single(w.GetActiveApeWars()).WarType=="Cultural Revolution")
                Assert.Equal(SettlementFaction.Village,w.GetSettlementTerritoryFaction(First));
            warOutcomes.Add(war);
            if (war)
            {
                Assert.Contains(Residents(w, First), c => w.TryGetApeWarSide(c.Id, out var red) && !red);
                Assert.True(w.TryStopApeWar(First));
            }
            typeof(SimulationWorld).GetMethod("RemoveApeCulture", BindingFlags.Instance | BindingFlags.NonPublic)!.Invoke(w, [Tile(w, First)]);
            Assert.False(w.TryDevelopApeCulture(Tile(w, First)));
            Assert.Null(w.GetApeVillageCulture(First));
        }
        Assert.DoesNotContain(null, observed);
        Assert.Contains(ApeCulture.Luddite, observed);
        Assert.Contains(ApeCulture.Monarchy, observed);
        Assert.Contains(true, warOutcomes);
        Assert.Contains(false, warOutcomes);
    }

    [Theory]
    [InlineData(ApeCulture.Monarchy)]
    [InlineData(ApeCulture.Luddite)]
    public void CrowdedVillageDevelopsCultureByRecruitingResidentsWithoutEmptySpawnTiles(ApeCulture culture)
    {
        var w = World();
        var definition = ApeCultures.Get(culture);
        var site = (int)typeof(SimulationWorld)
            .GetMethod("FindApeConstructionSite", BindingFlags.Instance | BindingFlags.NonPublic)!
            .Invoke(w, [Tile(w, First), definition.Building])!;
        Assert.True(site >= 0);
        // Leave only the construction site free: cultural roles need residents, not spawn space.
        foreach (var p in Positions(w).Where(p => Tile(w, p) != site && !w.IsOccupied(p)).ToArray())
            Homes(w)[w.AddCritter(CritterSpecies.Ape, p).Value] = Tile(w, First);
        var population = w.CritterCount;

        Assert.True(w.TryAssignApeCulture(First, culture));

        Assert.Equal(culture, w.GetApeVillageCulture(First));
        Assert.Equal(population, w.CritterCount);
        Assert.Equal(definition.Building, w.GetApeStructure(new(site % w.Width, site / w.Width)));
        foreach (var unit in definition.Units)
            Assert.Equal(unit.Count, Residents(w, First).Count(c => c.Species == unit.Species));
        if (culture == ApeCulture.Monarchy)
            Assert.Single(Residents(w, First), c => c.Species is CritterSpecies.ApeKing or CritterSpecies.ApeQueen);
    }

    [Theory]
    [InlineData(1, 1)]
    [InlineData(4, 1)]
    [InlineData(5, 2)]
    public void WarBombersRoundUpAndRestoreWarriorsOnPeace(int count, int bombers)
    {
        var w = World();
        Assert.True(w.TrySpawnTestApeVillage(Second));
        foreach (var c in Residents(w, First)) w.RemoveCritterAt(c.Position);
        Add(w, First, CritterSpecies.ApeWarrior, count);
        Add(w, First, CritterSpecies.Ape, 3);
        Convert(w, First);
        Assert.True(WarTestSetup.StartFundedWar(w,First, Second));
        Assert.Equal(bombers, Residents(w, First).Count(c => c.Species == CritterSpecies.ApeBomber));
        Assert.All(Residents(w, First).Where(c => c.Species == CritterSpecies.ApeWarrior), c => Assert.True(w.UsesLudditeWarriorAppearance(c.Id)));
        Assert.True(w.TryStopApeWar(First));
        Assert.DoesNotContain(Residents(w, First), c => c.Species == CritterSpecies.ApeBomber);
        Assert.Equal(count, Residents(w, First).Count(c => c.Species == CritterSpecies.ApeWarrior));
        Assert.Equal(3, Residents(w, First).Count(c => c.Species == CritterSpecies.ApeLudditePriest));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void CivilWarCultureFollowsBlueDefendersOutcome(bool blueWins)
    {
        var w = World();
        Add(w, First, CritterSpecies.ApeWarrior, 10);
        Convert(w, First);
        Assert.True(w.TryStartApeCivilWar(First));
        var fighters = Residents(w, First).Where(c => w.TryGetApeWarSide(c.Id, out _)).ToArray();
        Assert.DoesNotContain(fighters, c => c.Species == CritterSpecies.ApeLudditePriest);
        var blue = fighters.Where(c => w.TryGetApeWarSide(c.Id, out var red) && !red).ToArray();
        var blueWarriors = blue.Count(c => c.Species is CritterSpecies.ApeWarrior or CritterSpecies.ApeBomber);
        Assert.Equal((blueWarriors + 3) / 4, blue.Count(c => c.Species == CritterSpecies.ApeBomber));
        Assert.All(fighters.Where(c => c.Species == CritterSpecies.ApeWarrior), c =>
        {
            w.TryGetApeWarSide(c.Id, out var red);
            Assert.Equal(!red, w.UsesLudditeWarriorAppearance(c.Id));
        });
        foreach (var c in fighters.Where(c => { w.TryGetApeWarSide(c.Id, out var red); return red == blueWins; })) w.RemoveCritterAt(c.Position);
        w.AdvanceApeWars();
        Assert.False(w.IsApeVillageAtWar(First));
        Assert.Equal(blueWins ? ApeCulture.Luddite : (ApeCulture?)null, w.GetApeVillageCulture(First));
        Assert.Equal(blueWins ? 3 : 0, Residents(w, First).Count(c => c.Species == CritterSpecies.ApeLudditePriest));
        Assert.Equal(blueWins ? 1 : 0, Positions(w).Count(p => w.GetApeStructure(p) == ApeStructureKind.LudditeTemple));
        if (!blueWins) Assert.False(w.TryResearchApeTechnology(Tile(w, First), ApeTechnology.Aquaculture));
    }

    [Theory]
    [InlineData(CritterSpecies.ApeWarrior, false)]
    [InlineData(CritterSpecies.ApeTrader, false)]
    [InlineData(CritterSpecies.Therapsid, false)]
    [InlineData(CritterSpecies.ApeWarrior, true)]
    [InlineData(CritterSpecies.ApeTrader, true)]
    [InlineData(CritterSpecies.Therapsid, true)]
    public void BomberDiesFromFullReflectionWheneverItLandsAHit(CritterSpecies opponent, bool bomberDefends)
    {
        var sawBomberHit = false;
        var sawOpponentHit = false;
        for (ulong seed = 1; seed <= 40; seed++)
        {
            var w = new SimulationWorld(2, 1, Terrain.Plains, seed);
            var bomberPosition = new GridPosition(0, 0);
            var opponentPosition = new GridPosition(1, 0);
            var bomber = w.AddCritter(CritterSpecies.ApeBomber, bomberPosition);
            var target = w.AddCritter(opponent, opponentPosition);
            var targetEnergy = w.GetCritter(1).Energy;
            var bomberEnergy = CritterNutritions.Get(CritterSpecies.ApeBomber).MaximumEnergy;
            var energy = (int[])typeof(SimulationWorld).GetField("_energy",
                BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(w)!;
            energy[0] = bomberEnergy;
            var bomberDamage = w.GetCritterCombatDamage(bomber);
            var opponentDamage = w.GetCritterCombatDamage(target);
            typeof(SimulationWorld).GetMethod("CommitMutualPredatorCombat", BindingFlags.Instance | BindingFlags.NonPublic)!
                .Invoke(w, bomberDefends ? [opponentPosition, bomberPosition] : [bomberPosition, opponentPosition]);
            var targetRemaining = w.TryGetCritter(target, out var after) ? after.Energy : 0;
            if (targetRemaining < targetEnergy)
            {
                sawBomberHit = true;
                Assert.Equal(Math.Max(0, targetEnergy - bomberDamage), targetRemaining);
                Assert.False(w.TryGetCritter(bomber, out _));
            }
            else
            {
                sawOpponentHit = true;
                Assert.Equal(targetEnergy, targetRemaining);
                Assert.True(w.TryGetCritter(bomber, out var survivor));
                Assert.Equal(bomberEnergy - opponentDamage, survivor.Energy);
            }
        }
        Assert.True(sawBomberHit);
        Assert.True(sawOpponentHit);
    }

    [Theory]
    [InlineData(CritterSpecies.Ape, true, false)]
    [InlineData(CritterSpecies.Ape, false, true)]
    [InlineData(CritterSpecies.UndeadApe, false, false)]
    [InlineData(CritterSpecies.UndeadWarrior, false, false)]
    [InlineData(CritterSpecies.Lich, false, false)]
    [InlineData(CritterSpecies.ApeWarrior, false, false)]
    [InlineData(CritterSpecies.ApeChieftain, false, false)]
    public void TempleCannotSpawnLudditesOrRecruitIneligibleResidents(CritterSpecies species, bool sick, bool employed)
    {
        var w = World();
        foreach (var resident in Residents(w, First)) w.RemoveCritterAt(resident.Position);
        Add(w, First, species, 1);
        var candidate = Assert.Single(Residents(w, First));
        if (sick) Assert.True(w.TryInfectApeAt(candidate.Position, PlagueKind.Plague, (candidate.Id.Value + 1) % 2));
        if (employed)
        {
            var workplaces = (Dictionary<int, int>)typeof(SimulationWorld)
                .GetField("_apeWorkplaces", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(w)!;
            workplaces[candidate.Id.Value] = Tile(w, First);
        }
        var population = w.CritterCount;
        Convert(w, First);
        typeof(SimulationWorld).GetMethod("RecruitApeCultureUnits", BindingFlags.Instance | BindingFlags.NonPublic)!
            .Invoke(w, [Tile(w, First)]);
        Assert.Equal(population, w.CritterCount);
        Assert.Equal(0, w.GetCritterCount(CritterSpecies.ApeLudditePriest));
        Assert.True(w.TryGetCritter(candidate.Id, out var unchanged));
        Assert.Equal(species, unchanged.Species);
        Add(w, First, CritterSpecies.Ape, 1);
        var recruit = Residents(w, First).Single(c => c.Id != candidate.Id);
        typeof(SimulationWorld).GetMethod("RecruitApeCultureUnits", BindingFlags.Instance | BindingFlags.NonPublic)!
            .Invoke(w, [Tile(w, First)]);
        var luddite = Assert.Single(Residents(w, First), c => c.Species == CritterSpecies.ApeLudditePriest);
        Assert.Equal(recruit.Id, luddite.Id);
        Assert.Equal(population + 1, w.CritterCount);
    }

    [Fact]
    public void TempleRecruitsReplacementPriestsWithoutDuplicates()
    {
        // Keep a spare civilian for the village's essential first lumberjack.
        var w = World(); Add(w, First, CritterSpecies.Ape, 2); Convert(w, First);
        var priest = Residents(w, First).First(c => c.Species == CritterSpecies.ApeLudditePriest);
        w.RemoveCritterAt(priest.Position);
        for (var i = 0; i < 2 * SimulationWorld.TicksPerSecond; i++) w.AdvanceOneTick();
        Assert.Equal(3, Residents(w, First).Count(c => c.Species == CritterSpecies.ApeLudditePriest));
    }

    [Fact]
    public void BombersAttackEnemyVillagersThroughRegularWarCombat()
    {
        var w = World(); Assert.True(w.TrySpawnTestApeVillage(Second));
        Add(w, First, CritterSpecies.ApeWarrior, 1); Convert(w, First);
        Assert.True(WarTestSetup.StartFundedWar(w,First, Second, true));
        var bomber = Residents(w, First).Single(c => c.Species == CritterSpecies.ApeBomber);
        var victim = Residents(w, Second).First(c => c.Species == CritterSpecies.ApeWarrior);
        // Give the bomber room to take a counterhit before its own hit spends its reserve.
        var energy = (int[])typeof(SimulationWorld).GetField("_energy",
            BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(w)!;
        var reserve = CritterNutritions.Get(CritterSpecies.ApeWarrior).MaximumEnergy;
        energy[Enumerable.Range(0, w.CritterCount).Single(i => w.GetCritter(i).Id == bomber.Id)] = reserve;
        energy[Enumerable.Range(0, w.CritterCount).Single(i => w.GetCritter(i).Id == victim.Id)] = reserve;
        var hit = false;
        for (var i = 0; i < 50 && w.TryGetCritter(bomber.Id, out _) && w.TryGetCritter(victim.Id, out _); i++)
        {
            w.CommitEncounter(bomber.Position, victim.Position);
            if (!w.TryGetCritter(victim.Id, out _)) hit = true;
        }
        Assert.True(hit);
        Assert.False(w.TryGetCritter(bomber.Id, out _));
    }

    [Fact]
    public void LudditeVillageMobilizesBombersAgainstLich()
    {
        var w = World(); Add(w, First, CritterSpecies.ApeWarrior, 4); Convert(w, First);
        w.AddCritter(CritterSpecies.Lich, Second);
        Assert.True(WarTestSetup.StartFundedWar(w,Second, First));
        Assert.Contains(Residents(w, First), c => c.Species == CritterSpecies.ApeBomber);
        Assert.True(w.TryStopApeWar(First));
        Assert.DoesNotContain(Residents(w, First), c => c.Species == CritterSpecies.ApeBomber);
    }

    [Fact]
    public void VassalMergeKeepsLudditeCultureAndRemovesIncomingTechnologyAndScholars()
    {
        var w = World(); Assert.True(w.TrySpawnTestApeVillage(Second));
        Add(w, First, CritterSpecies.ApeScholar, 2);
        LegacyApeResearch.Seed(w, Tile(w, First));
        Convert(w, Second);
        Assert.True(w.TryEstablishVassalage(Tile(w,Second),Tile(w,First)));
        for(var x=First.X+1;x<Second.X;x++)
        {var site=new GridPosition(x,First.Y);if(w.GetApeStructure(site) is null){w.RemoveCritterAt(site);Assert.True(w.TryPlaceApeBuilding(site,ApeStructureKind.ResidentialDistrict));}}
        WarTestSetup.Fund(w);
        for (var i = 0; i < 1500 && w.ApeVillageCount > 1; i++)
        {
            Assert.True(w.TryBuildApeStructure(Tile(w, First), ApeStructureKind.ResidentialDistrict));
            w.ApeVillageMergingEnabled = true; w.MergeAdjacentApeVillages();
        }
        Assert.Equal(1, w.ApeVillageCount);
        Assert.Equal(Second, w.GetApeStructureVillage(First));
        Assert.Equal(ApeCulture.Luddite, w.GetApeVillageCulture(Second));
        Assert.Empty(w.GetApeVillageTechnologies(Second));
        Assert.DoesNotContain(Residents(w, Second), c => c.Species == CritterSpecies.ApeScholar);
        Assert.Equal(3, Residents(w, Second).Count(c => c.Species == CritterSpecies.ApeLudditePriest));
    }

    [Fact]
    public void TempleDestructionDemotesPriestsAndReleasesTechnologyRestrictions()
    {
        var w = World(); Convert(w, First);
        var temple = Positions(w).Single(p => w.GetApeStructure(p) == ApeStructureKind.LudditeTemple);
        Assert.True(w.RemoveApeStructureAt(temple));
        Assert.Null(w.GetApeVillageCulture(First));
        Assert.DoesNotContain(Residents(w, First), c => c.Species == CritterSpecies.ApeLudditePriest);
        Assert.Contains(Positions(w), p => w.TryPlaceApeBuilding(p, ApeStructureKind.Library));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void TouchingCulturesFightAndWinnerVassalizesVillage(bool attackerWins)
    {
        var w = World(); Assert.True(w.TrySpawnTestApeVillage(Second));
        Add(w, Second, CritterSpecies.Ape, 1);
        Add(w, First, CritterSpecies.ApeWarrior, 5); Add(w, Second, CritterSpecies.ApeWarrior, 5);
        Convert(w, First);
        Assert.True(w.TryAssignApeCulture(Second, ApeCulture.Monarchy, true));
        for(var x=First.X+1;x<Second.X;x++)
        {var site=new GridPosition(x,First.Y);if(w.GetApeStructure(site) is null){w.RemoveCritterAt(site);Assert.True(w.TryPlaceApeBuilding(site,ApeStructureKind.ResidentialDistrict));}}
        WarTestSetup.Fund(w);
        for (var i = 0; i < 1500; i++)
        {
            w.TryBuildApeStructure(Tile(w, First), ApeStructureKind.ResidentialDistrict);
            // Stop once the merge scan starts a war.
            w.ApeVillageMergingEnabled = true; w.MergeAdjacentApeVillages();
            if (w.IsApeVillageAtWar(First)) break;
        }
        Assert.True(w.IsApeVillageAtWar(First)); Assert.Equal(2, w.ApeVillageCount);
        var war = ((System.Collections.IDictionary)typeof(SimulationWorld).GetField("_apeWars", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(w)!)[Tile(w, First)]!;
        Assert.False((bool)war.GetType().GetField("BloodWar")!.GetValue(war)!);
        Assert.Equal("Conquest",Assert.Single(w.GetActiveApeWars()).WarType);
        var attacker = (int)war.GetType().GetField("Attacker")!.GetValue(war)!;
        var winner = (Tile(w, First) == attacker) == attackerWins ? First : Second;
        var loser = winner == First ? Second : First;
        foreach (var c in Residents(w, loser)) w.RemoveCritterAt(c.Position);
        w.AdvanceApeWars();
        Assert.Equal(2, w.ApeVillageCount);
        Assert.Equal(loser, w.GetApeStructureVillage(loser));
        Assert.Equal(winner, w.GetApeOverlord(loser));
        Assert.Equal(w.GetApeVillageCulture(winner), w.GetApeVillageCulture(loser));
        var building = ApeCultures.Get(w.GetApeVillageCulture(winner)!.Value).Building;
        Assert.Single(Positions(w), p => w.GetApeStructure(p) == building);
    }
}
