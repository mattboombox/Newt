using Newt.Simulation;
using System.Reflection;

namespace Newt.Simulation.Tests;

public sealed class ApeTraderTests
{
    [Fact]
    public void QueuedTraderAndGuardCompleteAfterTrainingWithoutPayingTwice()
    {
        var world=CreateWorld();Assert.True(world.TryPlaceVillageRoad(First));var market=AddMarket(world,First);
        TraderTestSetup.Fund(world,First,units:2);
        Assert.True(world.TryBeginSettlementCommand(First));world.SetSettlementAutoReproduction(false);
        var wood=world.GetApeVillageWood(First);var wealth=world.GetApeVillageWealth(First);
        Assert.True(world.TryQueueSettlementTraining(SettlementRecruitKind.Trader,First,out var reason),reason);
        Assert.Equal(0,world.GetApeMarketTraderCount(market));
        for(var tick=0;tick<SimulationWorld.SettlementTrainingDurationTicks;tick++)world.AdvanceOneTick();
        Assert.Equal(1,world.GetApeMarketTraderCount(market));
        var trader=Enumerable.Range(0,world.CritterCount).Select(world.GetCritter).Single(c=>c.Species is CritterSpecies.ApeTrader);
        Assert.Null(world.GetTraderWarrior(trader.Id));
        Assert.Equal(wood-2,world.GetApeVillageWood(First));Assert.Equal(wealth-1,world.GetApeVillageWealth(First));
        Assert.True(world.TryQueueSettlementTraining(SettlementRecruitKind.TraderGuard,First,out reason),reason);
        for(var tick=0;tick<SimulationWorld.SettlementTrainingDurationTicks;tick++)world.AdvanceOneTick();
        Assert.NotNull(world.GetTraderWarrior(trader.Id));
        Assert.Equal(wood-4,world.GetApeVillageWood(First));Assert.Equal(wealth-2,world.GetApeVillageWealth(First));
    }
    [Fact]
    public void ControlledMarketAndEscortRecruitmentAreSeparatePaidChoicesWithSharedLimits()
    {
        var world=CreateWorld();Assert.True(world.TryPlaceVillageRoad(First));
        var market=AddMarket(world,First);
        TraderTestSetup.Fund(world,First,units:2);
        Assert.True(world.TryBeginSettlementCommand(First));
        var wood=world.GetApeVillageWood(First);var wealth=world.GetApeVillageWealth(First);
        Assert.False(world.TryRecruitApeMarketTrader(market.Y*world.Width+market.X));
        Assert.True(world.TryTrainSettlementUnit(SettlementRecruitKind.Trader,First,out var reason),reason);
        Assert.Equal(wood-SimulationWorld.ApeTraderRecruitmentWoodCost,world.GetApeVillageWood(First));
        Assert.Equal(wealth-SimulationWorld.ApeTraderRecruitmentWealthCost,world.GetApeVillageWealth(First));
        var trader=Enumerable.Range(0,world.CritterCount).Select(world.GetCritter).Single(c=>c.Species is CritterSpecies.ApeTrader);
        Assert.Null(world.GetTraderWarrior(trader.Id));
        Assert.False(world.TryTrainSettlementUnit(SettlementRecruitKind.Trader,First,out _));
        Assert.True(world.TryTrainSettlementUnit(SettlementRecruitKind.TraderGuard,First,out reason),reason);
        Assert.NotNull(world.GetTraderWarrior(trader.Id));
        Assert.Equal(wood-2*SimulationWorld.ApeTraderRecruitmentWoodCost,world.GetApeVillageWood(First));
        Assert.False(world.TryTrainSettlementUnit(SettlementRecruitKind.TraderGuard,First,out _));
    }
    [Fact]
    public void TraderWarriorCatalogCountsAndCameraSelectionTrackTheEscort()
    {
        var world = CreateWorld();
        Assert.True(world.TryPlaceVillageRoad(First));
        var trader = Recruit(world, AddMarket(world, First));
        var guardId = world.GetTraderWarrior(trader.Id)!.Value;
        Assert.Equal(1, world.TraderWarriorCount);
        Assert.Equal(1, world.HistoricalTraderWarriorCount);
        var target = new Newt.Game.PopulationCounts.ClickCycle().Find(world, CritterSpecies.ApeWarrior,
            Newt.Game.PopulationCounts.Selection.TraderWarriors);
        Assert.NotNull(target);
        Assert.Equal(guardId, target.Value.Id);
        world.RemoveCritterAt(target.Value.Position);
        Assert.Equal(0, world.TraderWarriorCount);
        Assert.Equal(1, world.HistoricalTraderWarriorCount);
    }

    [Fact]
    public void DeliveryQuoteCountsTheConnectedSeaRouteBetweenMarkets()
    {
        var world = CreateWorld(sea: true);
        var first = AddMarket(world, First); var second = AddMarket(world, Second);
        var path = (List<int>)typeof(SimulationWorld).GetMethod("FindTraderPath", BindingFlags.Instance | BindingFlags.NonPublic)!
            .Invoke(world, [first.Y * world.Width + first.X, First.Y * world.Width + First.X, -1, false])!;
        Assert.Contains(path, tile => world.GetTerrain(new(tile % world.Width, tile / world.Width)) is Terrain.Ocean);
        var quote = world.GetMarketDeliveryQuote(first, second);
        Assert.NotNull(quote);
        Assert.Equal(path.Count - 1, quote.Value.RouteTiles);
        Assert.Equal((path.Count - 1) / 25, quote.Value.Fee);
    }

    [Fact]
    public void MarketRecruitsTraderWithZeroStoredFood()
    {
        var world = CreateWorld();
        Assert.True(world.TryPlaceVillageRoad(First));
        var market = AddMarket(world, First);
        var food = (Dictionary<int, int>)typeof(SimulationWorld).GetField("_apeVillageFood",
            BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(world)!;
        food[First.Y * world.Width + First.X] = 0;
        var wood = (Dictionary<int, int>)typeof(SimulationWorld).GetField("_apeVillageWood",
            BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(world)!;
        var wealth = (Dictionary<int, int>)typeof(SimulationWorld).GetField("_apeVillageWealth",
            BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(world)!;
        wood[First.Y * world.Width + First.X] = 4;
        wealth[First.Y * world.Width + First.X] = 2;
        Assert.True(world.TryRecruitApeMarketTrader(market.Y * world.Width + market.X));
        Assert.Equal(0, world.GetApeVillageFood(First));
        Assert.Equal(1, world.GetApeMarketTraderCount(market));
        Assert.Equal(0, world.GetApeVillageWood(First));
        Assert.Equal(0, world.GetApeVillageWealth(First));
        var trader = Enumerable.Range(0, world.CritterCount).Select(world.GetCritter)
            .Single(critter => critter.Species is CritterSpecies.ApeTrader);
        Assert.NotNull(world.GetTraderWarrior(trader.Id));
    }

    [Theory]
    [InlineData(1, 100, false, false)]
    [InlineData(100, 0, false, false)]
    [InlineData(2, 1, true, false)]
    [InlineData(4, 2, true, true)]
    public void TraderAndEscortEachRequireTwoWoodAndOneWealth(int wood, int wealth, bool recruit, bool escort)
    {
        var world = CreateWorld();
        Assert.True(world.TryPlaceVillageRoad(First));
        var market = AddMarket(world, First);
        const BindingFlags flags = BindingFlags.Instance | BindingFlags.NonPublic;
        var woodStore = (Dictionary<int, int>)typeof(SimulationWorld).GetField("_apeVillageWood", flags)!.GetValue(world)!;
        var wealthStore = (Dictionary<int, int>)typeof(SimulationWorld).GetField("_apeVillageWealth", flags)!.GetValue(world)!;
        var home = First.Y * world.Width + First.X;
        woodStore[home] = wood; wealthStore[home] = wealth;
        Assert.Equal(recruit, world.TryRecruitApeMarketTrader(market.Y * world.Width + market.X));
        var paidUnits = recruit ? escort ? 2 : 1 : 0;
        Assert.Equal(wood - paidUnits * 2, world.GetApeVillageWood(First));
        Assert.Equal(wealth - paidUnits, world.GetApeVillageWealth(First));
        if (recruit)
        {
            var trader = Enumerable.Range(0, world.CritterCount).Select(world.GetCritter)
                .Single(critter => critter.Species is CritterSpecies.ApeTrader);
            Assert.Equal(escort, world.GetTraderWarrior(trader.Id) is not null);
        }
    }

    [Theory]
    [InlineData(Terrain.Hills, SurfaceWaterKind.None)]
    [InlineData(Terrain.Hills, SurfaceWaterKind.FreshwaterLake)]
    [InlineData(Terrain.Mountain, SurfaceWaterKind.River)]
    [InlineData(Terrain.Mountain, SurfaceWaterKind.FreshwaterLake)]
    public void TraderGuardCanSpawnInItsLandAndSailorHabitats(Terrain terrain, SurfaceWaterKind water)
    {
        var world = CreateWorld();
        Assert.True(world.TryPlaceVillageRoad(First));
        var trader = Recruit(world, AddMarket(world, First));
        Assert.True(world.TryGetCritter(world.GetTraderWarrior(trader.Id)!.Value, out var previous));
        world.RemoveCritterAt(previous.Position);
        world.SetTerrain(previous.Position, terrain);
        world.SetSurfaceWater(previous.Position, water);
        var index = Enumerable.Range(0, world.CritterCount).Single(i => world.GetCritter(i).Id == trader.Id);
        TraderTestSetup.Fund(world,First,units:1);
        typeof(SimulationWorld).GetMethod("EnsureTraderWarrior", BindingFlags.Instance | BindingFlags.NonPublic)!
            .Invoke(world, [index]);
        var guard = world.GetTraderWarrior(trader.Id);
        Assert.NotNull(guard);
        Assert.True(world.TryGetCritter(guard.Value, out var spawned));
        Assert.Equal(terrain, world.GetTerrain(spawned.Position));
        Assert.Equal(water, world.GetSurfaceWater(spawned.Position));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void TraderHasOneWarriorWhoFollowsEveryRouteStep(bool sea)
    {
        var world = CreateWorld(sea);
        if (!sea) Assert.True(world.TryPlaceVillageRoad(First));
        var trader = Recruit(world, AddMarket(world, First));
        var guardId = world.GetTraderWarrior(trader.Id)!.Value;
        for (var step = 0; step < 100; step++)
        {
            var previous = trader.Position;
            trader = Move(world, trader);
            Assert.True(world.TryGetCritter(guardId, out var guard));
            Assert.Equal(CritterSpecies.ApeWarrior, guard.Species);
            if (trader.Position != previous) Assert.Equal(previous, guard.Position);
            world.AdvanceApeTraders();
            Assert.Equal(guardId, world.GetTraderWarrior(trader.Id));
            Assert.Equal(trader.Id, world.GetWarriorTrader(guardId));
            Assert.Single(Enumerable.Range(0, world.CritterCount).Select(world.GetCritter),
                c => world.IsTraderWarrior(c.Id));
        }
    }

    [Fact]
    public void TraderWarriorRemembersAttackerAndUsesNormalWarriorDamage()
    {
        var world = CreateWorld();
        Assert.True(world.TryPlaceVillageRoad(First));
        var trader = Recruit(world, AddMarket(world, First));
        var guard = world.GetTraderWarrior(trader.Id)!.Value;
        var attacker = world.AddCritter(CritterSpecies.ApeWarrior, new(30, 15));
        var indices = (Dictionary<int, int>)typeof(SimulationWorld).GetField("_critterIndicesById",
            BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(world)!;
        Assert.DoesNotContain(attacker, world.GetTraderAttackers());
        typeof(SimulationWorld).GetMethod("ApplyCombatDamage", BindingFlags.Instance | BindingFlags.NonPublic)!
            .Invoke(world, [indices[attacker.Value], indices[trader.Id.Value]]);
        var threats = (Dictionary<int, int>)typeof(SimulationWorld).GetField("_traderWarriorThreats",
            BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(world)!;
        Assert.Equal(attacker.Value, threats[guard.Value]);
        Assert.Contains(attacker, world.GetTraderAttackers());
        var damage = typeof(SimulationWorld).GetMethod("GetCombatDamage", BindingFlags.Instance | BindingFlags.NonPublic)!;
        Assert.Equal(damage.Invoke(world, [indices[attacker.Value]]), damage.Invoke(world, [indices[guard.Value]]));
        world.RemoveCritterAt(new(30, 15));
        Assert.DoesNotContain(attacker, world.GetTraderAttackers());
    }

    [Fact]
    public void InfrastructureAttackersIncludePursuitOfTradersAndTheirEscortsOnly()
    {
        var world = CreateWorld();
        Assert.True(world.TryPlaceVillageRoad(First));
        var trader = Recruit(world, AddMarket(world, First));
        var escort = world.GetTraderWarrior(trader.Id)!.Value;
        Assert.True(world.TryGetCritter(escort, out var guard));
        var attacker = world.AddCritter(CritterSpecies.Wolf, new(30, 15));
        var civilian = world.AddCritter(CritterSpecies.Ape, new(31, 15));
        var indices = (Dictionary<int, int>)typeof(SimulationWorld).GetField("_critterIndicesById",
            BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(world)!;
        var targets = (int[])typeof(SimulationWorld).GetField("_preyTargets",
            BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(world)!;
        var index = indices[attacker.Value];
        targets[index] = guard.Position.Y * world.Width + guard.Position.X;
        Assert.Contains(attacker, world.GetTraderAttackers());
        targets[index] = trader.Position.Y * world.Width + trader.Position.X;
        Assert.Contains(attacker, world.GetTraderAttackers());
        targets[index] = 15 * world.Width + 31;
        Assert.DoesNotContain(attacker, world.GetTraderAttackers());
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void StableLandAndSeaNetworksReuseSearchesAndDetectBrokenConnections(bool sea)
    {
        var world = CreateWorld(sea);
        if (!sea)
            Assert.True(world.TryPlaceVillageRoad(First));
        Assert.True(CanTrade(world, First));
        var searches = world.TraderPathSearchCount;
        var builds = world.TraderSettlementBuildCount;
        var infrastructure = world.GetInfrastructureConnections();
        Assert.Equal(sea, infrastructure.Values.Any(connection => connection.Sea != RiverConnection.None));
        Assert.Equal(searches, world.TraderPathSearchCount);
        for (var query = 0; query < 1000; query++)
            Assert.True(CanTrade(world, First));
        Assert.Equal(searches, world.TraderPathSearchCount);
        Assert.Equal(builds, world.TraderSettlementBuildCount);

        if (sea)
            world.SetTerrain(new(20, 8), Terrain.Plains);
        else
            Assert.True(world.RemoveVillageRoadAt(new(20, 10)));
        Assert.False(CanTrade(world, First));
        Assert.True(world.TraderPathSearchCount > searches);
        Assert.True(world.TraderSettlementBuildCount > builds);

        if (sea)
            world.SetTerrain(new(20, 8), Terrain.Ocean);
        else
            Assert.True(world.TryPlaceVillageRoad(First));
        Assert.True(CanTrade(world, First));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void StableTraderJourneysSkipWholeRouteValidationUntilMapChanges(bool sea)
    {
        var world = CreateWorld(sea);
        if (!sea)
            Assert.True(world.TryPlaceVillageRoad(First));
        var trader = Recruit(world, AddMarket(world, First));
        world.AdvanceApeTraders();
        var checks = world.TraderJourneyValidationCount;
        var builds = world.TraderSettlementBuildCount;
        for (var tick = 0; tick < 1000; tick++)
            world.AdvanceApeTraders();
        Assert.Equal(checks, world.TraderJourneyValidationCount);
        Assert.Equal(builds, world.TraderSettlementBuildCount);
        Assert.True(world.TryGetCritter(trader.Id, out _));
        if (sea)
            world.SetTerrain(new(20, 8), Terrain.Plains);
        else
            Assert.True(world.RemoveVillageRoadAt(new(20, 10)));
        world.AdvanceApeTraders();
        Assert.False(world.TryGetCritter(trader.Id, out _));
        Assert.True(world.TraderJourneyValidationCount > checks);
    }

    [Theory]
    [InlineData("cover")]
    [InlineData("water")]
    [InlineData("harbor")]
    [InlineData("village")]
    public void CachedSeaRoutesReactToSurfaceWaterCoverAndBuildingChanges(string change)
    {
        var world = CreateWorld(sea: true);
        var crossing = new GridPosition(20, 8);
        if (change == "water")
        {
            world.SetTerrain(crossing, Terrain.Mountain);
            world.SetSurfaceWater(crossing, SurfaceWaterKind.River);
        }
        Assert.True(CanTrade(world, First));
        switch (change)
        {
            case "cover": world.SetSurfaceCover(crossing, SurfaceCover.Lava, 1000); break;
            case "water": world.ClearFreshwaterForTerrainRebuild(crossing); break;
            case "harbor": Assert.True(world.RemoveApeStructureAt(new(Second.X, Second.Y - 1))); break;
            case "village": Assert.True(world.RemoveApeStructureAt(Second)); break;
        }
        Assert.False(CanTrade(world, First));
    }

    [Fact]
    public void CachedTraderRoutesAreIndependentOfEachJourney()
    {
        var world = CreateWorld(sea: true);
        AddMarket(world, First);
        AddMarket(world, Second);
        var find = typeof(SimulationWorld).GetMethod("FindTraderPath", BindingFlags.Instance | BindingFlags.NonPublic)!;
        var home = AddMarket(world, First);
        var start = home.Y * world.Width + home.X;
        var village = First.Y * world.Width + First.X;
        var first = (List<int>)find.Invoke(world, [start, village, -1, true])!;
        var expected = first.ToArray();
        first.Clear();
        var searches = world.TraderPathSearchCount;
        var second = (List<int>)find.Invoke(world, [start, village, -1, true])!;
        Assert.Equal(expected, second);
        Assert.Equal(searches, world.TraderPathSearchCount);
    }

    [Theory]
    [InlineData(CritterSpecies.ApeTrader, CritterSpecies.Wolf, 1, 12)]
    [InlineData(CritterSpecies.ApeTraderSailor, CritterSpecies.ToothedWhale, 10, 12)]
    [InlineData(CritterSpecies.ApeTrader, CritterSpecies.Vampire, 1, 12)]
    [InlineData(CritterSpecies.ApeTrader, CritterSpecies.Wolf, 10, 1)]
    [InlineData(CritterSpecies.ApeTrader, CritterSpecies.Wolf, 100, 12)]
    [InlineData(CritterSpecies.ApeTrader, CritterSpecies.Wolf, 1, 80)]
    [InlineData(CritterSpecies.ApeTrader, CritterSpecies.Wolf, 1, 14)]
    [InlineData(CritterSpecies.ApeTraderSailor, CritterSpecies.Wolf, 1, 13)]
    public void DamagingTraderStealsOnlyExcessEnergy(
        CritterSpecies traderSpecies, CritterSpecies robberSpecies, int robberEnergy, int traderEnergy)
    {
        var world = new SimulationWorld(5, 5, Terrain.Plains, seed: 17);
        var robberPosition = new GridPosition(1, 1);
        var traderPosition = new GridPosition(2, 1);
        if (robberSpecies is CritterSpecies.ToothedWhale)
            world.SetTerrain(robberPosition, Terrain.Ocean);
        if (traderSpecies is CritterSpecies.ApeTraderSailor)
            world.SetTerrain(traderPosition, Terrain.Ocean);
        world.AddCritter(robberSpecies, robberPosition);
        world.AddCritter(traderSpecies, traderPosition);
        var energies = (int[])typeof(SimulationWorld).GetField("_energy", BindingFlags.Instance | BindingFlags.NonPublic)!
            .GetValue(world)!;
        var maximum = CritterNutritions.Get(robberSpecies).MaximumEnergy;
        energies[0] = Math.Min(robberEnergy, maximum);
        energies[1] = traderEnergy;
        var before = energies[0];

        typeof(SimulationWorld).GetMethod("ApplyCombatDamage", BindingFlags.Instance | BindingFlags.NonPublic)!
            .Invoke(world, new object[] { 0, 1 });

        var damage = traderEnergy - energies[1];
        Assert.True(damage > 0);
        var gained = Math.Min(damage, Math.Max(0, traderEnergy - 12));
        Assert.Equal(Math.Min(maximum, before + gained), energies[0]);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(99)]
    public void TraderCarriesEarningsAndDepositsOnceOnReturningHome(int initialWealth)
    {
        var world = CreateWorld();
        Assert.True(world.TryPlaceVillageRoad(First));
        var trader = Recruit(world, AddMarket(world, First));
        var homes = (Dictionary<int, int>)typeof(SimulationWorld)
            .GetField("_apeVillageHomes", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(world)!;
        for (var i = 0; i < 20; i++)
            homes[world.AddCritter(CritterSpecies.Ape, new(5 + i, 40)).Value] = Second.Y * world.Width + Second.X;
        world.AddApeVillageWealth(Second.Y * world.Width + Second.X, 37);
        var expected = SimulationWorld.GetApeTradeWealthReward(world.GetApeVillageResidentCount(Second));
        trader = Arrive(world, trader, AddMarket(world, Second));
        Assert.Equal(expected, world.GetApeTraderCarriedWealth(trader.Id));
        Assert.Equal(0, world.GetApeVillageWealth(First));
        Assert.Equal(37, world.GetApeVillageWealth(Second));
        trader = Move(world, trader);
        Assert.Equal(expected, world.GetApeTraderCarriedWealth(trader.Id));
        world.AddApeVillageWealth(First.Y * world.Width + First.X, initialWealth);
        trader = Arrive(world, trader, AddMarket(world, First));
        var deposited = Math.Min(expected, SimulationWorld.ApeVillageWealthCapacity - initialWealth);
        Assert.Equal(initialWealth + deposited, world.GetApeVillageWealth(First));
        Assert.Equal(expected - deposited, world.GetApeTraderCarriedWealth(trader.Id));
        Assert.Equal(deposited, world.GetApeTraderDeliveredWealth(trader.Id));
        trader = Move(world, trader);
        Assert.Equal(initialWealth + deposited, world.GetApeVillageWealth(First));
        Assert.Equal(expected - deposited, world.GetApeTraderCarriedWealth(trader.Id));
        Assert.Equal(37, world.GetApeVillageWealth(Second));
    }

    [Theory]
    [InlineData(0, 1)]
    [InlineData(49, 1)]
    [InlineData(50, 2)]
    [InlineData(99, 2)]
    [InlineData(100, 3)]
    [InlineData(1000, 3)]
    public void TradeRewardsGrowSlowlyWithPopulationAndAreCapped(int population, int expected)
    {
        Assert.Equal(expected, SimulationWorld.GetApeTradeWealthReward(population));
    }

    private static readonly GridPosition First = new(10, 10);
    [Theory]
    [InlineData(false, false)]
    [InlineData(true, false)]
    [InlineData(false, true)]
    public void TraderWarriorsStayWithTraderAndNeverJoinVillageWars(bool bloodWar, bool civilWar)
    {
        var world = CreateWorld();
        Assert.True(world.TryPlaceVillageRoad(First));
        var trader = Recruit(world, AddMarket(world, First));
        var guard = world.GetTraderWarrior(trader.Id)!.Value;
        var homes = (Dictionary<int, int>)typeof(SimulationWorld)
            .GetField("_apeVillageHomes", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(world)!;
        // Escorts can acquire a village home while visiting. That must not enlist them.
        homes[guard.Value] = First.Y * world.Width + First.X;
        for (var i = 0; i < 4; i++)
        {
            var id = world.AddCritter(CritterSpecies.ApeWarrior, new(20 + i, 30));
            var village = i < 2 ? First : Second;
            homes[id.Value] = village.Y * world.Width + village.X;
        }
        Assert.True(civilWar ? world.TryStartApeCivilWar(First) : WarTestSetup.StartFundedWar(world,First, Second, bloodWar));
        var war = Assert.Single(world.GetActiveApeWars());
        Assert.Null(world.GetApeWarStatus(guard));
        Assert.False(world.TryGetApeWarSide(guard, out _));
        Assert.DoesNotContain(world.GetApeWarParticipants(war.Id, true), member => member.Id == guard);
        Assert.DoesNotContain(world.GetApeWarParticipants(war.Id, false), member => member.Id == guard);
        Assert.Equal(civilWar ? 2 : 4, war.Armies.Attacking.StartingFighters + war.Armies.Defending.StartingFighters);
        Assert.Equal(guard, world.GetTraderWarrior(trader.Id));
        Assert.Equal(trader.Id, world.GetWarriorTrader(guard));
    }

    private static readonly GridPosition Second = new(30, 10);

    [Fact]
    public void OccupiedMarketCanRecruitTraderOnFirstRoadStep()
    {
        var world = CreateWorld(sea: false);
        var market = AddMarket(world, First);
        AddMarket(world, Second);
        Assert.True(world.TryPlaceVillageRoad(First));
        for (var i = world.CritterCount - 1; i >= 0; i--) world.RemoveCritterAt(world.GetCritter(i).Position);
        world.RemoveCritterAt(market);
        var resident = world.AddCritter(CritterSpecies.Ape, market);
        world.StoreApeVillageFood(First, 10);
        TraderTestSetup.Fund(world,First,units:2);
        Assert.True(world.TryRecruitApeMarketTrader(market.Y * world.Width + market.X));
        Assert.Equal(1, world.GetApeMarketTraderCount(market));
        Assert.True(world.TryGetCritter(resident, out var stillThere));
        Assert.Equal(market, stillThere.Position);
        var trader = Enumerable.Range(0, world.CritterCount).Select(world.GetCritter)
            .Single(critter => critter.Species is CritterSpecies.ApeTrader);
        Assert.NotEqual(market, trader.Position);
        Assert.True(trader.Energy > SimulationWorld.ApeTraderRecruitmentFoodCost);
        Assert.Equal(market, world.GetApeTraderMarket(trader.Id));
    }

    [Fact]
    public void SeaOverlayAndBothTravelDirectionsShareOneHarborToHarborPath()
    {
        var world = CreateWorld(sea: true);
        for (var x = First.X; x <= Second.X; x++) world.SetTerrain(new(x, 7), Terrain.Ocean);
        var firstMarket = AddMarket(world, First);
        var secondMarket = AddMarket(world, Second);
        var find = typeof(SimulationWorld).GetMethod("FindTraderPath", BindingFlags.Instance | BindingFlags.NonPublic)!;
        List<int> Find(GridPosition village, GridPosition market) =>
            (List<int>)find.Invoke(world, [market.Y * world.Width + market.X,
                village.Y * world.Width + village.X, -1, true])!;
        var first = Find(First, firstMarket);
        var second = Find(Second, secondMarket);
        var firstHarbor = 9 * world.Width + First.X;
        var secondHarbor = 9 * world.Width + Second.X;
        var outbound = first.Skip(first.IndexOf(firstHarbor)).Take(first.IndexOf(secondHarbor) - first.IndexOf(firstHarbor) + 1).ToArray();
        var inbound = second.Skip(second.IndexOf(secondHarbor)).Take(second.IndexOf(firstHarbor) - second.IndexOf(secondHarbor) + 1).ToArray();
        Assert.Equal(outbound, inbound.Reverse());
        var original = world.GetInfrastructureConnections().Where(pair => pair.Value.Sea != RiverConnection.None)
            .ToDictionary(pair => pair.Key, pair => pair.Value.Sea);

        // Simulate a second cached search (or old saved journey) taking a valid
        // parallel water lane between the same two docks.
        var alternate = new List<int> { secondHarbor, 8 * world.Width + Second.X };
        for (var x = Second.X; x >= First.X; x--) alternate.Add(7 * world.Width + x);
        alternate.Add(8 * world.Width + First.X);
        alternate.Add(firstHarbor);
        var searches = (System.Collections.IDictionary)typeof(SimulationWorld)
            .GetField("_traderPathSearches", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(world)!;
        foreach (System.Collections.DictionaryEntry entry in searches)
        {
            var key = ((int Start, int Village, bool NearestOnly))entry.Key;
            if (key.Start != secondMarket.Y * world.Width + secondMarket.X) continue;
            var paths = (Dictionary<int, List<int>>)entry.Value!.GetType().GetProperty("Paths")!.GetValue(entry.Value)!;
            var path = paths[First.Y * world.Width + First.X];
            paths[First.Y * world.Width + First.X] = path.Take(path.IndexOf(secondHarbor))
                .Concat(alternate).Concat(path.Skip(path.IndexOf(firstHarbor) + 1)).ToList();
        }
        var overlay = world.GetInfrastructureConnections().Where(pair => pair.Value.Sea != RiverConnection.None)
            .ToDictionary(pair => pair.Key, pair => pair.Value.Sea);
        Assert.Equal(original.Count, overlay.Count);
        foreach (var (tile, connections) in original) Assert.Equal(connections, overlay[tile]);
        Assert.DoesNotContain(overlay.Keys, tile => tile.Y == 7);
        Assert.DoesNotContain(firstMarket, overlay.Keys);
        Assert.DoesNotContain(secondMarket, overlay.Keys);
        Assert.All(overlay.Keys, tile => Assert.True(world.GetTerrain(tile) is Terrain.Shallows or Terrain.Ocean or Terrain.DeepOcean));
        Assert.All(overlay, pair => Assert.Equal(world.GetApeStructure(pair.Key) is ApeStructureKind.NavalDistrict ? 1 : 2,
            System.Numerics.BitOperations.PopCount((uint)pair.Value)));
        var rerouted = Find(Second, secondMarket);
        Assert.Equal(outbound.Reverse(), rerouted.Skip(rerouted.IndexOf(secondHarbor))
            .Take(rerouted.IndexOf(firstHarbor) - rerouted.IndexOf(secondHarbor) + 1));
    }

    [Fact]
    public void BrokenSeaLegDoesNotLeavePartialBlueRoutesAndCanBeReplaced()
    {
        var world = CreateWorld(sea: true);
        for (var x = First.X; x <= Second.X; x++) world.SetTerrain(new(x, 7), Terrain.Ocean);
        var trader = Recruit(world, AddMarket(world, First));
        Assert.Contains(world.GetInfrastructureConnections().Values, connection => connection.Sea != RiverConnection.None);
        world.SetTerrain(new(20, 8), Terrain.Plains);
        // The old journey still exists, but its broken water leg must not be
        // rendered as disconnected fragments on either side of the blockage.
        Assert.True(world.TryGetCritter(trader.Id, out _));
        Assert.DoesNotContain(world.GetInfrastructureConnections().Values, connection => connection.Sea != RiverConnection.None);
        Assert.True(CanTrade(world, First));
        var replacement = world.GetInfrastructureConnections();
        Assert.Contains(replacement, pair => pair.Key.Y == 7 && pair.Value.Sea != RiverConnection.None);
        Assert.Equal(RiverConnection.None, replacement.GetValueOrDefault(new(20, 8)).Sea);
    }

    private static bool CanTrade(SimulationWorld world, GridPosition village)
    {
        var market = Enumerable.Range(0, world.Width * world.Height).Select(tile => new GridPosition(tile % world.Width, tile / world.Width))
            .Where(tile => world.GetApeStructure(tile) is ApeStructureKind.Market && world.GetApeStructureVillage(tile) == village)
            .Select(tile => tile.Y * world.Width + tile.X).DefaultIfEmpty(-1).First();
        return market >= 0 && typeof(SimulationWorld).GetMethod("FindTraderPath", BindingFlags.Instance | BindingFlags.NonPublic)!
            .Invoke(world, [market, village.Y * world.Width + village.X, -1, true]) is not null;
    }

    [Fact]
    public void VillageHasOneHarborAcrossPlayerPlacementAutomaticConstructionAndReplacement()
    {
        var world = CreateWorld(sea: true);
        GridPosition candidate = new(First.X, First.Y + 1);
        world.RemoveCritterAt(candidate);
        world.RemoveApeStructureAt(candidate);
        world.SetTerrain(candidate, Terrain.Shallows);
        Assert.False(world.TryPlaceApeBuilding(candidate, ApeStructureKind.NavalDistrict));
        Assert.False(world.TryBuildApeStructure(First.Y * world.Width + First.X, ApeStructureKind.NavalDistrict));
        Assert.True(world.RemoveApeStructureAt(new(First.X, First.Y - 1)));
        Assert.True(world.TryPlaceApeBuilding(candidate, ApeStructureKind.NavalDistrict));
        Assert.NotEqual(RiverConnection.None, world.GetRoadConnections(candidate));
        Assert.False(world.HasRoadBridge(candidate));
    }

    [Fact]
    public void VillageMergeKeepsOnlyOneHarbor()
    {
        var world = CreateWorld();
        AddHarbor(world, First);
        AddHarbor(world, Second);
        for (var x = First.X + 1; x < Second.X; x++)
        {
            GridPosition tile = new(x, First.Y);
            world.RemoveCritterAt(tile);
            if (world.GetApeStructure(tile) is null)
                Assert.True(world.TryPlaceApeBuilding(tile, ApeStructureKind.ResidentialDistrict));
        }
        world.ApeVillageMergingEnabled = true;
        world.MergeAdjacentApeVillages();
        // Consolidation may first trigger a war; stopping it must still finish the merge.
        foreach (var war in world.GetActiveApeWars())
            Assert.True(world.TryStopApeWar(war.AttackerPosition!.Value));
        Assert.Equal(1, world.ApeVillageCount);
        Assert.Single(Enumerable.Range(0, world.Width * world.Height), tile =>
            world.GetApeStructure(new(tile % world.Width, tile / world.Width)) is ApeStructureKind.NavalDistrict);
    }

    [Fact]
    public void DistantHarborsHaveCityRoadsAndTradersVisitBothDocksBetweenMarkets()
    {
        var world = CreateWorld();
        for (var x = First.X; x <= Second.X; x++) world.SetTerrain(new(x, 13), Terrain.Ocean);
        foreach (var village in new[] { First, Second })
        {
            for (var y = 11; y <= 12; y++)
            {
                GridPosition tile = new(village.X, y);
                world.RemoveCritterAt(tile);
                world.RemoveApeStructureAt(tile);
                Assert.True(world.TryPlaceApeBuilding(tile, ApeStructureKind.ResidentialDistrict));
            }
            GridPosition harbor = new(village.X, 13);
            world.SetTerrain(harbor, Terrain.Shallows);
            Assert.True(world.TryPlaceApeBuilding(harbor, ApeStructureKind.NavalDistrict));
        }
        PopulateSeaTradeVillages(world);
        var home = AddMarket(world, First);
        var destination = AddMarket(world, Second);
        foreach (var village in new[] { First, Second })
        for (var y = village.Y + 1; y <= 13; y++)
            Assert.NotEqual(RiverConnection.None, world.GetRoadConnections(new(village.X, y)));
        Assert.NotEqual(RiverConnection.None, world.GetRoadConnections(home));
        Assert.NotEqual(RiverConnection.None, world.GetRoadConnections(destination));
        var trader = Recruit(world, home);
        Assert.Equal(destination, world.GetApeTraderDestination(trader.Id));
        var visited = new HashSet<GridPosition> { home };
        var transitions = 0;
        for (var step = 0; step < 100 && trader.Position != destination; step++)
        {
            var previous = trader;
            trader = Move(world, trader);
            visited.Add(trader.Position);
            if (previous.Species == trader.Species) continue;
            transitions++;
            var dock = trader.Species is CritterSpecies.ApeTraderSailor ? trader.Position : previous.Position;
            Assert.Equal(ApeStructureKind.NavalDistrict, world.GetApeStructure(dock));
        }
        Assert.Equal(destination, trader.Position);
        Assert.Equal(2, transitions);
        Assert.Contains(new GridPosition(First.X, 13), visited);
        Assert.Contains(new GridPosition(Second.X, 13), visited);
        Assert.NotNull(world.GetTraderWarrior(trader.Id));
        trader = Move(world, trader);
        Assert.Equal(home, world.GetApeTraderDestination(trader.Id));
    }

    [Fact]
    public void NavalTradeRequiresFiftyResidentsAtBothHarborsAndRefreshesCachedRoutes()
    {
        var world = CreateWorld(sea: true);
        GridPosition RemoveResident(GridPosition village)
        {
            var resident = Enumerable.Range(0, world.CritterCount).Select(world.GetCritter)
                .First(critter => critter.Species is CritterSpecies.Ape && world.GetApeHomeVillage(critter.Id) == village);
            world.RemoveCritterAt(resident.Position);
            return resident.Position;
        }
        var firstVacancy = RemoveResident(First);
        var secondVacancy = RemoveResident(Second);
        Assert.Equal(49, world.GetApeVillageResidentCount(First));
        Assert.Equal(49, world.GetApeVillageResidentCount(Second));
        Assert.False(CanTrade(world, First));
        Assert.True(world.TryAssignApeToVillage(world.AddCritter(CritterSpecies.Ape, firstVacancy), First));
        Assert.False(CanTrade(world, First));
        Assert.True(world.TryAssignApeToVillage(world.AddCritter(CritterSpecies.Ape, secondVacancy), Second));
        Assert.True(CanTrade(world, First));
        Assert.True(CanTrade(world, Second));
        RemoveResident(Second);
        Assert.False(CanTrade(world, First));
        Assert.DoesNotContain(world.GetInfrastructureConnections().Values, connection => connection.Sea != RiverConnection.None);
        PopulateSeaTradeVillages(world);
        GridPosition third = new(45, 10);
        Assert.True(world.TrySpawnTestApeVillage(third));
        AddHarbor(world, third);
        for (var x = Second.X; x <= third.X; x++) world.SetTerrain(new(x, 8), Terrain.Ocean);
        Assert.True(CanTrade(world, First));
        Assert.False(CanTrade(world, third));
    }

    [Theory]
    [InlineData(false, false)]
    [InlineData(true, false)]
    [InlineData(false, true)]
    [InlineData(true, true)]
    public void NetworkPurchasesConserveGoodsAndWealthAndPublishCompletedTrades(bool food, bool sea)
    {
        var world = CreateWorld(sea);
        if (!sea) Assert.True(world.TryPlaceVillageRoad(First));
        var first = First.Y * world.Width + First.X;
        var second = Second.Y * world.Width + Second.X;
        var flags = BindingFlags.Instance | BindingFlags.NonPublic;
        Dictionary<int, int> Stores(string name) => (Dictionary<int, int>)typeof(SimulationWorld).GetField(name, flags)!.GetValue(world)!;
        var foods = Stores("_apeVillageFood");
        var woods = Stores("_apeVillageWood");
        var wealth = Stores("_apeVillageWealth");
        if (food)
        {
            for (var tile = 1400; tile < 1420; tile++)
            {
                typeof(SimulationWorld).GetMethod("SetApeStructure", flags)!.Invoke(world, [tile, ApeStructureKind.Farm]);
                Stores("_apeAuxiliaryVillages")[tile] = second;
            }
        }
        foods[first] = world.GetApeVillageFoodCapacity(First);
        foods[second] = world.GetApeVillageFoodCapacity(Second);
        woods[first] = woods[second] = 25;
        var stores = food ? foods : woods;
        var capacity = food ? world.GetApeVillageFoodCapacity(Second) : world.GetApeVillageWoodCapacity(Second);
        stores[first] = 0;
        stores[second] = capacity;
        wealth[first] = 100;
        wealth[second] = 80;
        var trades = new List<MarketTrade>();
        world.MarketTradeCompleted += trades.Add;
        world.AdvanceMarketTrading();
        const int amount = 5;
        Assert.Equal(amount, stores[first]);
        Assert.Equal(capacity - amount, stores[second]);
        Assert.Equal(100 - amount, wealth[first]);
        Assert.Equal(80 + amount, wealth[second]);
        Assert.Equal(amount, trades.Sum(trade => trade.Amount));
        var trade = trades[0];
        Assert.Equal(First, trade.Buyer);
        Assert.Equal(Second, trade.Seller);
        Assert.Equal(food, trade.Food);
        var history = world.MarketHistory[0];
        Assert.Equal(trade, history.Trade);
        Assert.Equal(world.GetApeVillageId(First), history.BuyerId);
        Assert.Equal(world.GetApeVillageId(Second), history.SellerId);
        Assert.Equal(world.GetApeSettlementName(First, includeOverlord: false), history.BuyerName);
        Assert.Equal(world.GetApeSettlementName(Second, includeOverlord: false), history.SellerName);
        Assert.Equal(AddMarket(world, First), trade.BuyerMarket);
        Assert.Equal(2, world.GetMarketNetwork(trade.BuyerMarket)!.Value.Settlements);
        Assert.Equal(world.GetMarketNetwork(trade.BuyerMarket), world.GetMarketNetwork(trade.SellerMarket));
        world.RemoveApeStructureAt(trade.SellerMarket);
        Assert.Equal(1, world.GetMarketNetwork(trade.BuyerMarket)!.Value.Settlements);
    }

    [Theory]
    [InlineData(8, 30, 0, 5)]
    [InlineData(9, 30, 0, 5)]
    [InlineData(100, 4, 0, 0)]
    [InlineData(100, 5, 0, 0)]
    [InlineData(100, 30, 1, 4)]
    [InlineData(100, 30, 2, 3)]
    public void PurchasesRespectWageReserveSellerPlanAndBuyerPlan(int buyerWealth, int sellerWood, int buyerWood, int purchased)
    {
        var world = CreateWorld();
        Assert.True(world.TryPlaceVillageRoad(First));
        var scholar = world.AddCritter(CritterSpecies.ApeScholar, new(5, 5));
        Assert.True(world.TryAssignApeToVillage(scholar, First));
        var first = First.Y * world.Width + First.X;
        var second = Second.Y * world.Width + Second.X;
        var flags = BindingFlags.Instance | BindingFlags.NonPublic;
        Dictionary<int, int> Stores(string name) => (Dictionary<int, int>)typeof(SimulationWorld).GetField(name, flags)!.GetValue(world)!;
        var foods = Stores("_apeVillageFood");
        foods[first] = world.GetApeVillageFoodCapacity(First);
        foods[second] = world.GetApeVillageFoodCapacity(Second);
        var woods = Stores("_apeVillageWood");
        woods[first] = buyerWood;
        woods[second] = sellerWood;
        var wealth = Stores("_apeVillageWealth");
        wealth[first] = buyerWealth;
        wealth[second] = 0;
        world.AdvanceMarketTrading();
        Assert.Equal(buyerWood + purchased, woods[first]);
        Assert.Equal(sellerWood - purchased, woods[second]);
        Assert.Equal(buyerWealth - purchased, wealth[first]);
        Assert.Equal(purchased, wealth[second]);
    }

    [Theory]
    [InlineData(false, 0)]
    [InlineData(true, 100)]
    public void TradesNeedConnectivityAndSellerTreasurySpace(bool connected, int sellerWealth)
    {
        var world = CreateWorld();
        if (connected) Assert.True(world.TryPlaceVillageRoad(First));
        var flags = BindingFlags.Instance | BindingFlags.NonPublic;
        Dictionary<int, int> Stores(string name) => (Dictionary<int, int>)typeof(SimulationWorld).GetField(name, flags)!.GetValue(world)!;
        var first = First.Y * world.Width + First.X;
        var second = Second.Y * world.Width + Second.X;
        Stores("_apeVillageFood")[first] = 0;
        Stores("_apeVillageFood")[second] = world.GetApeVillageFoodCapacity(Second);
        Stores("_apeVillageWood")[first] = 0;
        Stores("_apeVillageWood")[second] = 50;
        Stores("_apeVillageWealth")[first] = 100;
        Stores("_apeVillageWealth")[second] = sellerWealth;
        world.AdvanceMarketTrading();
        Assert.Equal(0, world.GetApeVillageFood(First));
        Assert.Equal(0, world.GetApeVillageWood(First));
        Assert.Equal(100, world.GetApeVillageWealth(First));
        Assert.Empty(world.MarketHistory);
    }

    [Fact]
    public void MarketHistoryKeepsRecentTradesAndHistoricalNamesAfterVillageDestruction()
    {
        var world = CreateWorld();
        Assert.True(world.TryPlaceVillageRoad(First));
        var flags = BindingFlags.Instance | BindingFlags.NonPublic;
        Dictionary<int, int> Stores(string name) => (Dictionary<int, int>)typeof(SimulationWorld).GetField(name, flags)!.GetValue(world)!;
        var first = First.Y * world.Width + First.X;
        var second = Second.Y * world.Width + Second.X;
        Stores("_apeVillageFood")[first] = world.GetApeVillageFoodCapacity(First);
        Stores("_apeVillageFood")[second] = world.GetApeVillageFoodCapacity(Second);
        var name = world.GetApeSettlementName(Second, includeOverlord: false);
        var id = world.GetApeVillageId(Second);
        for (var i = 0; i < SimulationWorld.MarketHistoryCapacity + 3; i++)
        {
            Stores("_apeVillageWood")[first] = 0;
            Stores("_apeVillageWood")[second] = 30;
            Stores("_apeVillageWealth")[first] = 100;
            Stores("_apeVillageWealth")[second] = 0;
            world.AdvanceMarketTrading();
        }
        Assert.Equal(SimulationWorld.MarketHistoryCapacity, world.MarketHistory.Count);
        Assert.Equal(4, world.MarketHistory[0].Sequence);
        Assert.Equal(SimulationWorld.MarketHistoryCapacity + 3, world.MarketHistory[^1].Sequence);
        world.RemoveApeStructureAt(Second);
        Assert.Null(world.GetApeVillageId(Second));
        Assert.Equal(id, world.MarketHistory[^1].SellerId);
        Assert.Equal(name, world.MarketHistory[^1].SellerName);
        Assert.Empty(CreateWorld().MarketHistory);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void LargeVillagesSellStockpilesEvenBelowHalfTheirStorage(bool food)
    {
        var world = CreateWorld();
        Assert.True(world.TryPlaceVillageRoad(First));
        var flags = BindingFlags.Instance | BindingFlags.NonPublic;
        Dictionary<int, int> Stores(string name) => (Dictionary<int, int>)typeof(SimulationWorld).GetField(name, flags)!.GetValue(world)!;
        var first = First.Y * world.Width + First.X;
        var second = Second.Y * world.Width + Second.X;
        var owners = Stores("_apeAuxiliaryVillages");
        for (var i = 0; i < 160; i++)
        {
            var tile = 1500 + i;
            typeof(SimulationWorld).GetMethod("SetApeStructure", flags)!.Invoke(world,
                [tile, i < 100 ? ApeStructureKind.Farm : ApeStructureKind.LumberCamp]);
            owners[tile] = second;
        }
        Stores("_apeVillageFood")[first] = food ? 0 : world.GetApeVillageFoodCapacity(First);
        Stores("_apeVillageWood")[first] = food ? world.GetApeVillageWoodCapacity(First) : 0;
        Stores("_apeVillageFood")[second] = 200;
        Stores("_apeVillageWood")[second] = 200;
        Stores("_apeVillageWealth")[first] = 100;
        Stores("_apeVillageWealth")[second] = 0;
        var capacity = food ? world.GetApeVillageFoodCapacity(Second) : world.GetApeVillageWoodCapacity(Second);
        Assert.True(200 < capacity / 2);
        world.AdvanceMarketTrading();
        var traded = world.MarketHistory[0].Trade;
        Assert.Equal(food, traded.Food);
        var total = world.MarketHistory.Sum(entry => entry.Trade.Amount);
        Assert.True(total > 0);
        Assert.Equal(200 - total, food ? world.GetApeVillageFood(Second) : world.GetApeVillageWood(Second));
    }

    [Fact]
    public void ResourceTargetsProtectPopulationAndPlannedBuildingInsteadOfHalfStorage()
    {
        var world = CreateWorld();
        var targets = world.GetVillageResourceTargets(First);
        Assert.Equal(Math.Min(world.GetApeVillageFoodCapacity(First), 2 *
            (world.GetApeVillageResidentCount(First) + world.GetApeVillageDogCount(First))), targets.FoodReserve);
        Assert.True(targets.FoodSaleReserve >= targets.GrowthFoodTarget);
        Assert.True(targets.WoodSaleReserve > targets.WoodTarget);
        Assert.Equal(2 * world.GetApeVillageWages(First)+2, targets.WealthReserve);
    }

    private static SimulationWorld CreateWorld(bool sea = false, bool markets = true)
    {
        var world = new SimulationWorld(60, 50, Terrain.Plains, seed: 17);
        world.SeasonsEnabled = false;
        world.ApeVillageMergingEnabled = false;
        NaturalEvents.SetEnabled(world, false);
        for (var y = 0; y < world.Height; y++)
            for (var x = 0; x < world.Width; x++)
                world.SetBiome(new(x, y), Biome.Grassland);
        Assert.True(world.TrySpawnTestApeVillage(First));
        Assert.True(world.TrySpawnTestApeVillage(Second));
        if (markets)
        {
            AddMarket(world, First);
            AddMarket(world, Second);
        }
        if (sea)
        {
            AddHarbor(world, First);
            AddHarbor(world, Second);
            for (var x = First.X; x <= Second.X; x++)
                world.SetTerrain(new(x, 8), Terrain.Ocean);
            PopulateSeaTradeVillages(world);
        }
        return world;
    }

    private static void AddHarbor(SimulationWorld world, GridPosition village)
    {
        var harbor = new GridPosition(village.X, village.Y - 1);
        world.RemoveCritterAt(harbor);
        world.RemoveApeStructureAt(harbor);
        world.SetTerrain(harbor, Terrain.Shallows);
        Assert.True(world.TryPlaceApeBuilding(harbor, ApeStructureKind.NavalDistrict));
    }

    [Theory]
    [InlineData(SurfaceWaterKind.River)]
    [InlineData(SurfaceWaterKind.FreshwaterLake)]
    public void NavalTradeUsesFreshwaterHarborsAndConnectedInlandWaterWithoutOceans(SurfaceWaterKind water)
    {
        var world = CreateWorld();
        world.HasOceans = false;
        foreach (var village in new[] { First, Second })
        {
            var harbor = new GridPosition(village.X, village.Y - 1);
            world.RemoveCritterAt(harbor);
            world.RemoveApeStructureAt(harbor);
            world.SetSurfaceWater(harbor, water);
            Assert.True(world.TryPlaceApeBuilding(harbor, ApeStructureKind.NavalDistrict));
        }
        for (var x = First.X; x <= Second.X; x++) world.SetSurfaceWater(new(x, 8), water);
        PopulateSeaTradeVillages(world);
        Assert.True(CanTrade(world, First));
        var trader = Recruit(world, AddMarket(world, First));
        var id = trader.Id;
        var destination = world.GetApeTraderDestination(id)!.Value;
        var sailed = false;
        for (var step = 0; step < 60 && trader.Position != destination; step++)
        {
            trader = Move(world, trader);
            if (trader.Species is CritterSpecies.ApeTraderSailor)
            {
                sailed = true;
                Assert.Equal(water, world.GetSurfaceWater(trader.Position));
            }
        }
        Assert.True(sailed);
        Assert.Equal(id, trader.Id);
        Assert.Equal(destination, trader.Position);
        Assert.Equal(CritterSpecies.ApeTrader, trader.Species);
        Assert.NotNull(world.GetTraderWarrior(id));
        world.SetSurfaceWater(new(20, 8), SurfaceWaterKind.None);
        Assert.False(CanTrade(world, First));
    }

    [Theory]
    [InlineData(Terrain.Plains)]
    [InlineData(Terrain.Hills)]
    [InlineData(Terrain.Mountain)]
    public void SeaRoutesCrossConnectedLakesAndKeepTheirMarketNetwork(Terrain lakeBed)
    {
        var world = CreateWorld(sea: true);
        for (var x = 17; x <= 23; x++)
        {
            world.SetTerrain(new(x, 8), lakeBed);
            world.SetSurfaceWater(new(x, 8), SurfaceWaterKind.FreshwaterLake);
        }
        Assert.True(CanTrade(world, First));
        var trader = Recruit(world, AddMarket(world, First));
        var destination = world.GetApeTraderDestination(trader.Id)!.Value;
        var crossedLake = false;
        for (var step = 0; step < 100 && trader.Position != destination; step++)
        {
            trader = Move(world, trader);
            if (world.GetSurfaceWater(trader.Position) is SurfaceWaterKind.FreshwaterLake)
            {
                crossedLake = true;
                Assert.Equal(CritterSpecies.ApeTraderSailor, trader.Species);
            }
        }
        Assert.True(crossedLake);
        Assert.Equal(destination, trader.Position);
        var lake = new GridPosition(20, 8);
        Assert.NotEqual(RiverConnection.None, world.GetInfrastructureConnections()[lake].Sea);
        Assert.Equal(2, world.GetMarketNetwork(lake)!.Value.Settlements);
    }

    private static void PopulateSeaTradeVillages(SimulationWorld world)
    {
        foreach (var village in new[] { First, Second })
            while (world.GetApeVillageResidentCount(village) < 50)
            {
                var tile = Enumerable.Range(40 * world.Width, 10 * world.Width)
                    .Select(index => new GridPosition(index % world.Width, index / world.Width))
                    .First(position => !world.IsOccupied(position) && world.GetApeStructure(position) is null);
                Assert.True(world.TryAssignApeToVillage(world.AddCritter(CritterSpecies.Ape, tile), village));
            }
    }

    private static GridPosition AddMarket(SimulationWorld world, GridPosition village)
    {
        var existing = Enumerable.Range(0, world.Width * world.Height)
            .Select(tile => new GridPosition(tile % world.Width, tile / world.Width))
            .Where(tile => world.GetApeStructure(tile) is ApeStructureKind.Market && world.GetApeStructureVillage(tile) == village)
            .ToArray();
        if (existing.Length > 0) return existing[0];
        var market = new GridPosition(village.X + (village == First ? -1 : 1), village.Y);
        world.RemoveCritterAt(market);
        world.RemoveApeStructureAt(market);
        Assert.True(world.TryPlaceApeBuilding(market, ApeStructureKind.Market));
        return market;
    }

    private static CritterSnapshot Recruit(SimulationWorld world, GridPosition market)
    {
        foreach (var settlement in world.GetVillagePopulations().Where(snapshot => !snapshot.Barbarian && !snapshot.IsNecropolis))
            AddMarket(world, settlement.Position);
        for (var i = world.CritterCount - 1; i >= 0; i--)
            world.RemoveCritterAt(world.GetCritter(i).Position);
        if (Enumerable.Range(0, world.Width * world.Height).Any(tile =>
            world.GetApeStructure(new(tile % world.Width, tile / world.Width)) is ApeStructureKind.NavalDistrict))
            PopulateSeaTradeVillages(world);
        var village = world.GetApeStructureVillage(market)!.Value;
        TraderTestSetup.Fund(world,village,units:2);
        world.StoreApeVillageFood(village, SimulationWorld.ApeTraderRecruitmentFoodCost);
        Assert.True(world.TryRecruitApeMarketTrader(market.Y * world.Width + market.X));
        return Enumerable.Range(0, world.CritterCount).Select(world.GetCritter)
            .Single(c => c.Species is CritterSpecies.ApeTrader or CritterSpecies.ApeTraderSailor);
    }

    [Fact]
    public void StalledTraderRecoversAfterThirtySecondsWithoutChangingIdentityOrProvisions()
    {
        var world = CreateWorld();
        Assert.True(world.TryPlaceVillageRoad(First));
        var trader = Recruit(world, AddMarket(world, First));
        trader = Arrive(world, trader, First);
        var energy = trader.Energy;
        var market = world.GetApeTraderMarket(trader.Id);
        var destination = world.GetApeTraderDestination(trader.Id);
        world.AddCritter(CritterSpecies.ApeWarrior, new(11, 10));
        SetTick(world, SimulationWorld.ApeTraderStallTicks - 1);
        trader = Move(world, trader);
        Assert.Equal(First, trader.Position);
        SetTick(world, SimulationWorld.ApeTraderStallTicks);
        trader = Move(world, trader);
        Assert.Equal(new GridPosition(12, 10), trader.Position);
        Assert.Equal(energy, trader.Energy);
        Assert.Equal(market, world.GetApeTraderMarket(trader.Id));
        Assert.Equal(destination, world.GetApeTraderDestination(trader.Id));
        Assert.Equal(First, world.GetApeHomeVillage(trader.Id));
        Assert.Equal(1, world.GetApeTraderRecoveryCount(trader.Id));
        Assert.Equal(1, world.ApeTraderRecoveryCount);
    }

    [Fact]
    public void FullyBlockedRecoveryWaitsTenSecondsBeforeRetrying()
    {
        var world = CreateWorld();
        Assert.True(world.TryPlaceVillageRoad(First));
        var trader = Arrive(world, Recruit(world, AddMarket(world, First)), First);
        for (var x = 11; x <= 15; x++) world.AddCritter(CritterSpecies.ApeWarrior, new(x, 10));
        SetTick(world, SimulationWorld.ApeTraderStallTicks);
        trader = Move(world, trader);
        Assert.Equal(First, trader.Position);
        Assert.Equal(0, world.ApeTraderRecoveryCount);
        world.RemoveCritterAt(new(12, 10));
        SetTick(world, SimulationWorld.ApeTraderStallTicks + SimulationWorld.ApeTraderRecoveryRetryTicks - 1);
        trader = Move(world, trader);
        Assert.Equal(First, trader.Position);
        SetTick(world, SimulationWorld.ApeTraderStallTicks + SimulationWorld.ApeTraderRecoveryRetryTicks);
        trader = Move(world, trader);
        Assert.Equal(new GridPosition(12, 10), trader.Position);
    }

    [Fact]
    public void RejoiningSameRouteStepDoesNotResetStallTimer()
    {
        var world = CreateWorld();
        Assert.True(world.TryPlaceVillageRoad(First));
        var trader = Arrive(world, Recruit(world, AddMarket(world, First)), First);
        world.AddCritter(CritterSpecies.ApeWarrior, new(11, 10));
        var indices = (Dictionary<int, int>)typeof(SimulationWorld).GetField("_critterIndicesById",
            BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(world)!;
        for (var time = 100; time < SimulationWorld.ApeTraderStallTicks; time += 100)
        {
            SetTick(world, time);
            typeof(SimulationWorld).GetMethod("MoveCritter", BindingFlags.Instance | BindingFlags.NonPublic)!
                .Invoke(world, [indices[trader.Id.Value], 11 * world.Width + 10, new GridPosition(10, 11), false]);
            trader = Move(world, trader);
            Assert.Equal(First, trader.Position);
        }
        SetTick(world, SimulationWorld.ApeTraderStallTicks);
        trader = Move(world, trader);
        Assert.Equal(new GridPosition(12, 10), trader.Position);
        Assert.Equal(1, world.ApeTraderRecoveryCount);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void StalledTraderWaitsForHarborInsteadOfSkippingEmbarkationOrDisembarkation(bool landing)
    {
        var world = CreateWorld(sea: true);
        var trader = Recruit(world, AddMarket(world, First));
        var flags = BindingFlags.Instance | BindingFlags.NonPublic;
        var journeys = (System.Collections.IDictionary)typeof(SimulationWorld).GetField("_traderJourneys", flags)!.GetValue(world)!;
        var journey = journeys[trader.Id.Value]!;
        var tiles = (List<int>)journey.GetType().GetField("Tiles")!.GetValue(journey)!;
        var harbor = new GridPosition(landing ? Second.X : First.X, 9);
        var harborStep = tiles.IndexOf(harbor.Y * world.Width + harbor.X);
        Assert.True(harborStep > 0 && harborStep + 1 < tiles.Count);
        for (var step = 0; step < harborStep - 1; step++) trader = Move(world, trader);
        var origin = trader.Position;
        var energy = trader.Energy;
        var market = world.GetApeTraderMarket(trader.Id);
        var destination = world.GetApeTraderDestination(trader.Id);
        var blocker = world.AddCritter(CritterSpecies.ApeWarrior, harbor);
        SetTick(world, SimulationWorld.ApeTraderStallTicks - 1);
        trader = Move(world, trader);
        Assert.Equal(origin, trader.Position);
        Assert.Equal(0, world.ApeTraderRecoveryCount);
        SetTick(world, SimulationWorld.ApeTraderStallTicks);
        trader = Move(world, trader);
        Assert.Equal(origin, trader.Position);
        Assert.Equal(0, world.ApeTraderRecoveryCount);
        Assert.True(world.RemoveCritterAt(harbor));
        trader = Move(world, trader);
        Assert.Equal(harbor, trader.Position);
        Assert.Equal(CritterSpecies.ApeTraderSailor, trader.Species);
        trader = Move(world, trader);
        var expected = tiles[harborStep + 1];
        Assert.Equal(new GridPosition(expected % world.Width, expected / world.Width), trader.Position);
        Assert.Equal(0, world.ApeTraderRecoveryCount);
        Assert.True(world.TryGetCritter(trader.Id, out var after));
        Assert.Equal(landing ? CritterSpecies.ApeTrader : CritterSpecies.ApeTraderSailor, after.Species);
        Assert.Equal(1, world.GetCritterCount(after.Species));
        Assert.Equal(0, world.GetCritterCount(landing ? CritterSpecies.ApeTraderSailor : CritterSpecies.ApeTrader));
        Assert.Equal(energy, after.Energy);
        Assert.Equal(market, world.GetApeTraderMarket(trader.Id));
        Assert.Equal(destination, world.GetApeTraderDestination(trader.Id));
        Assert.Equal(First, world.GetApeHomeVillage(trader.Id));
        Assert.False(world.TryGetCritter(blocker, out _));
    }

    private static void SetTick(SimulationWorld world, long tick) =>
        typeof(SimulationWorld).GetProperty(nameof(SimulationWorld.Tick))!.SetValue(world, tick);

    [Fact]
    public void RealForwardProgressRestartsTheThirtySecondTimer()
    {
        var world = CreateWorld();
        Assert.True(world.TryPlaceVillageRoad(First));
        var trader = Arrive(world, Recruit(world, AddMarket(world, First)), First);
        SetTick(world, 500);
        trader = Move(world, trader);
        Assert.Equal(new GridPosition(11, 10), trader.Position);
        world.AddCritter(CritterSpecies.ApeWarrior, new(12, 10));
        SetTick(world, 500 + SimulationWorld.ApeTraderStallTicks - 1);
        trader = Move(world, trader);
        Assert.Equal(new GridPosition(11, 10), trader.Position);
        SetTick(world, 500 + SimulationWorld.ApeTraderStallTicks);
        trader = Move(world, trader);
        Assert.Equal(new GridPosition(13, 10), trader.Position);
    }

    [Fact]
    public void SeaRecoverySkipsReservedTilesAndPreservesSailingForm()
    {
        var world = CreateWorld(sea: true);
        var trader = Recruit(world, AddMarket(world, First));
        var flags = BindingFlags.Instance | BindingFlags.NonPublic;
        var journeys = (System.Collections.IDictionary)typeof(SimulationWorld).GetField("_traderJourneys", flags)!.GetValue(world)!;
        var journey = journeys[trader.Id.Value]!;
        var type = journey.GetType();
        var tiles = (List<int>)type.GetField("Tiles")!.GetValue(journey)!;
        var seaStep = tiles.FindIndex(tile => world.GetTerrain(new(tile % world.Width, tile / world.Width)) == Terrain.Ocean);
        Assert.True(seaStep >= 0);
        for (var i = 0; i < seaStep; i++) trader = Move(world, trader);
        Assert.Equal(CritterSpecies.ApeTraderSailor, trader.Species);
        var energy = trader.Energy;
        var next = tiles[seaStep + 1];
        var reserved = new HashSet<GridPosition> { new(next % world.Width, next / world.Width) };
        SetTick(world, SimulationWorld.ApeTraderStallTicks);
        var indices = (Dictionary<int, int>)typeof(SimulationWorld).GetField("_critterIndicesById", flags)!.GetValue(world)!;
        Assert.True((bool)typeof(SimulationWorld).GetMethod("TryRecoverStalledTrader", flags)!
            .Invoke(world, [indices[trader.Id.Value], journey, reserved])!);
        Assert.True(world.TryGetCritter(trader.Id, out var after));
        Assert.Equal(CritterSpecies.ApeTraderSailor, after.Species);
        Assert.Equal(energy, after.Energy);
        var target = tiles[seaStep + 2];
        Assert.Equal(new GridPosition(target % world.Width, target / world.Width), after.Position);
    }

    [Fact]
    public void UnfundedVillageCannotBuildMarketAutomatically()
    {
        var world = CreateWorld(markets: false);
        ConstructionTestSetup.EnsureLumberjack(world, First);
        PopulateSeaTradeVillages(world);
        var wood = (Dictionary<int, int>)typeof(SimulationWorld)
            .GetField("_apeVillageWood", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(world)!;
        wood[First.Y * world.Width + First.X] = 0;
        world.AdvanceApeTraders();
        Assert.Null(world.GetApeVillageConstruction(First));
        Assert.DoesNotContain(Enumerable.Range(0, world.Width * world.Height)
            .Select(tile => new GridPosition(tile % world.Width, tile / world.Width)),
            tile => world.GetApeStructure(tile) is ApeStructureKind.Market && world.GetApeStructureVillage(tile) == First);
        Assert.Equal(0, world.GetApeVillageWood(First));
    }
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void TradersSurviveShovingEachOtherAndResumeTheirJourneys(bool sea)
    {
        var world = CreateWorld(sea);
        if (!sea)
            Assert.True(world.TryPlaceVillageRoad(First));
        var firstMarket = AddMarket(world, First);
        var secondMarket = AddMarket(world, Second);
        var first = Recruit(world, firstMarket);
        world.StoreApeVillageFood(Second, 3);
        TraderTestSetup.Fund(world,Second,units:2);
        Assert.True(world.TryRecruitApeMarketTrader(secondMarket.Y * world.Width + secondMarket.X));
        var second = Enumerable.Range(0, world.CritterCount).Select(world.GetCritter)
            .Single(critter => critter.Id != first.Id && critter.Species is CritterSpecies.ApeTrader or CritterSpecies.ApeTraderSailor);
        var y = sea ? 8 : 10;
        first = Arrive(world, first, new(19, y));
        second = Arrive(world, second, new(20, y));
        var firstEnergy = first.Energy;
        var secondEnergy = second.Energy;
        first = Move(world, first);
        Assert.Equal(new GridPosition(20, y), first.Position);
        Assert.True(world.TryGetCritter(second.Id, out second));
        Assert.NotEqual(new GridPosition(20, y), second.Position);
        world.AdvanceApeTraders();
        Assert.True(world.TryGetCritter(first.Id, out first));
        Assert.True(world.TryGetCritter(second.Id, out second));
        Assert.Equal(firstEnergy, first.Energy);
        Assert.Equal(secondEnergy, second.Energy);
        var firstArrived = false;
        var secondArrived = false;
        for (var i = 0; i < 100; i++)
        {
            first = Move(world, first);
            second = Move(world, second);
            world.AdvanceApeTraders();
            Assert.True(world.TryGetCritter(first.Id, out first));
            Assert.True(world.TryGetCritter(second.Id, out second));
            firstArrived |= first.Position == secondMarket;
            secondArrived |= second.Position == firstMarket;
            Assert.Equal(firstMarket, world.GetApeTraderMarket(first.Id));
            Assert.Equal(secondMarket, world.GetApeTraderMarket(second.Id));
            foreach (var critter in new[] { first, second })
            {
                Assert.True(world.TryGetCritterAt(critter.Position, out var occupant));
                Assert.Equal(critter.Id, occupant.Id);
            }
        }
        Assert.True(firstArrived);
        Assert.True(secondArrived);
        Assert.Equal(1, world.GetApeMarketTraderCount(firstMarket));
        Assert.Equal(1, world.GetApeMarketTraderCount(secondMarket));
    }
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void ShovedTraderRejoinsRouteWithoutBeingDeleted(bool sea)
    {
        var world = CreateWorld(sea);
        if (!sea)
            Assert.True(world.TryPlaceVillageRoad(First));
        var firstMarket = AddMarket(world, First);
        var secondMarket = AddMarket(world, Second);
        var first = Recruit(world, firstMarket);
        world.StoreApeVillageFood(Second, 3);
        TraderTestSetup.Fund(world,Second,units:2);
        Assert.True(world.TryRecruitApeMarketTrader(secondMarket.Y * world.Width + secondMarket.X));
        var second = Enumerable.Range(0, world.CritterCount).Select(world.GetCritter)
            .Single(critter => critter.Id != first.Id && critter.Species is CritterSpecies.ApeTrader or CritterSpecies.ApeTraderSailor);
        second = Arrive(world, second, firstMarket);
        var y = sea ? 8 : 10;
        second = Arrive(world, second, new(20, y));
        first = Arrive(world, first, new(19, y));
        var energy = second.Energy;
        first = Move(world, first);
        Assert.Equal(new GridPosition(20, y), first.Position);
        Assert.True(world.TryGetCritter(second.Id, out second));
        Assert.NotEqual(new GridPosition(20, y), second.Position);
        Assert.NotEqual(new GridPosition(19, y), second.Position); // Shove, not an exchange.
        foreach (var critter in Enumerable.Range(0, world.CritterCount).Select(world.GetCritter))
        {
            Assert.True(world.TryGetCritterAt(critter.Position, out var occupant));
            Assert.Equal(critter.Id, occupant.Id);
        }
        world.AdvanceApeTraders();
        Assert.True(world.TryGetCritter(second.Id, out second));
        Assert.Equal(energy, second.Energy);
        var arrived = false;
        for (var i = 0; i < 100 && !arrived; i++)
        {
            first = Move(world, first);
            Assert.True(world.TryGetCritter(second.Id, out second));
            arrived |= second.Position == secondMarket;
            second = Move(world, second);
            arrived |= second.Position == secondMarket;
            world.AdvanceApeTraders();
            Assert.True(world.TryGetCritter(first.Id, out first));
            Assert.True(world.TryGetCritter(second.Id, out second));
        }
        Assert.True(arrived);
        Assert.Equal(secondMarket, world.GetApeTraderMarket(second.Id));
    }
    private static CritterSnapshot Move(SimulationWorld world, CritterSnapshot trader)
    {
        world.MoveApeTrader(trader.Id);
        Assert.True(world.TryGetCritter(trader.Id, out trader));
        return trader;
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void TraderDisplacedSeveralTilesRecoversAndKeepsTrading(bool sea)
    {
        var world = CreateWorld(sea);
        if (!sea)
            Assert.True(world.TryPlaceVillageRoad(First));
        else
            for (var y = 4; y <= 8; y++)
                for (var x = 16; x <= 24; x++)
                    world.SetTerrain(new(x, y), Terrain.Ocean);
        var market = AddMarket(world, First);
        var destinationMarket = AddMarket(world, Second);
        var trader = Recruit(world, market);
        trader = Arrive(world, trader, new(20, sea ? 8 : 10));
        var displaced = new GridPosition(20, sea ? 4 : 14);
        var indices = (Dictionary<int, int>)typeof(SimulationWorld)
            .GetField("_critterIndicesById", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(world)!;
        typeof(SimulationWorld).GetMethod("MoveCritter", BindingFlags.Instance | BindingFlags.NonPublic)!
            .Invoke(world, [indices[trader.Id.Value], displaced.Y * world.Width + displaced.X, displaced, false]);
        Assert.True(world.TryGetCritter(trader.Id, out trader));
        for (var trip = 0; trip < 100; trip++)
        {
            trader = Arrive(world, trader, destinationMarket);
            trader = Arrive(world, trader, market);
        }
        Assert.Equal(market, trader.Position);
    }

    private static CritterSnapshot Arrive(SimulationWorld world, CritterSnapshot trader, GridPosition target)
    {
        for (var i = 0; i < 200 && trader.Position != target; i++)
            trader = Move(world, trader);
        Assert.Equal(target, trader.Position);
        return trader;
    }

    [Theory]
    [InlineData(CritterSpecies.ApeTrader)]
    [InlineData(CritterSpecies.ApeTraderSailor)]
    public void TradersCanShoveEverySpeciesExceptMilitaryApes(CritterSpecies trader)
    {
        foreach (var blocker in Enum.GetValues<CritterSpecies>())
            Assert.Equal(blocker is not (CritterSpecies.Sandworm or CritterSpecies.ApeWarrior or CritterSpecies.ApeBomber or CritterSpecies.ApeChieftain or CritterSpecies.ApeKing or CritterSpecies.ApeQueen or CritterSpecies.ApeRoyalGuard),
                SimulationWorld.CanDisplace(trader, blocker));
    }

    [Fact]
    public void TraderPassesCivilianEvenWhenAllSidestepsAreOccupied()
    {
        var world = CreateWorld();
        Assert.True(world.TryPlaceVillageRoad(First));
        var trader = Recruit(world, AddMarket(world, First));
        trader = Arrive(world, trader, First);
        for (var y = 9; y <= 11; y++)
        for (var x = 10; x <= 12; x++)
            if (new GridPosition(x, y) != First)
                world.AddCritter(CritterSpecies.ApeFarmer, new(x, y));
        var count = world.CritterCount;
        trader = Move(world, trader);
        Assert.Equal(new GridPosition(11, 10), trader.Position);
        Assert.Equal(count, world.CritterCount);
        Assert.Equal(count, Enumerable.Range(0, count).Select(i => world.GetCritter(i).Position).Distinct().Count());
        Assert.Contains(Enumerable.Range(0, count).Select(world.GetCritter),
            c => c.Species == CritterSpecies.ApeFarmer && c.Position == First);
        trader = Move(world, trader);
        Assert.Equal(new GridPosition(12, 10), trader.Position);
    }

    [Fact]
    public void MarketTraderShovesFarmersAndFollowsRoad()
    {
        var world = CreateWorld();
        Assert.True(world.TryPlaceVillageRoad(First));
        var market = AddMarket(world, First);
        var trader = Recruit(world, market);
        trader = Arrive(world, trader, First);
        var farmers = Enumerable.Range(11, 5)
            .Select(x => world.AddCritter(CritterSpecies.ApeFarmer, new(x, 10))).ToArray();
        for (var x = 11; x <= 15; x++)
        {
            trader = Move(world, trader);
            Assert.Equal(new GridPosition(x, 10), trader.Position);
        }
        foreach (var id in farmers.Append(trader.Id))
        {
            Assert.True(world.TryGetCritter(id, out var critter));
            Assert.True(world.TryGetCritterAt(critter.Position, out var occupant));
            Assert.Equal(id, occupant.Id);
        }
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void MarketRequiresReachableOtherVillageAndIsLimitedToOne(bool sea)
    {
        var world = CreateWorld(sea);
        Assert.Equal(sea, CanTrade(world, First));
        if (!sea)
        {
            Assert.False(world.TryBuildApeStructure(610, ApeStructureKind.Market));
            Assert.True(world.TryPlaceVillageRoad(First));
        }
        Assert.True(CanTrade(world, First));
        AddMarket(world, First);
        Assert.False(world.CanBuildApeMarket(First));
        Assert.False(world.TryBuildApeStructure(610, ApeStructureKind.Market));
        Assert.False(world.TryPlaceApeBuilding(new(10, 11), ApeStructureKind.Market));
    }

    [Fact]
    public void SingleHarborOrDisconnectedWaterDoesNotUnlockMarket()
    {
        var world = CreateWorld();
        AddHarbor(world, First);
        Assert.False(CanTrade(world, First));
        AddHarbor(world, Second);
        Assert.False(CanTrade(world, First));
        world.AdvanceApeTraders();
        Assert.Equal(0, world.GetCritterCount(CritterSpecies.ApeTraderSailor));
    }

    [Fact]
    public void RoadsAloneDoNotCreateTradersAndOneMarketRecruitsOnlyOne()
    {
        var world = CreateWorld();
        Assert.True(world.TryPlaceVillageRoad(First));
        world.AdvanceApeTraders();
        Assert.Equal(0, world.GetCritterCount(CritterSpecies.ApeTrader));
        var market = AddMarket(world, First);
        var trader = Recruit(world, market);
        trader = Move(world, trader);
        world.StoreApeVillageFood(First, 5);
        Assert.False(world.TryRecruitApeMarketTrader(market.Y * world.Width + market.X));
        Assert.Equal(1, world.GetApeMarketTraderCount(market));
        Assert.Equal(market, world.GetApeTraderMarket(trader.Id));
    }

    [Fact]
    public void MarketConstructionCostsTenWoodAtFiftyResidentsWithoutAConnectedVillage()
    {
        var world = CreateWorld(markets: false);
        ConstructionTestSetup.EnsureLumberjack(world, First);
        PopulateSeaTradeVillages(world);
        var tile = First.Y * world.Width + First.X;
        var wood = (Dictionary<int, int>)typeof(SimulationWorld)
            .GetField("_apeVillageWood", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(world)!;
        wood[tile] = 0;
        var food = world.GetApeVillageFood(First);
        Assert.False(world.TryPurchaseApeStructure(tile, ApeStructureKind.Market));
        wood[tile] = 10;
        Assert.True(world.TryPurchaseApeStructure(tile, ApeStructureKind.Market));
        Assert.Equal(0, world.GetApeVillageWood(First));
        Assert.Equal(food, world.GetApeVillageFood(First));
        Assert.False(world.TryPurchaseApeStructure(tile, ApeStructureKind.Market));
        ConstructionTestSetup.Finish(world, First);
    }

    [Fact]
    public void AutomaticTraderRecruitmentWaitsForInterval()
    {
        var world = CreateWorld();
        Assert.True(world.TryPlaceVillageRoad(First));
        var market = AddMarket(world, First);
        AddMarket(world, Second);
        world.AdvanceApeTraders();
        Assert.Equal(0, world.GetApeMarketTraderCount(market));
        // Keep residents so the village remains alive while its recruitment clock runs.
        for (var tick = 0; tick <= SimulationWorld.ApeMarketRecruitmentIntervalTicks; tick++)
        {
            world.RemoveCritterAt(market);
            world.StoreApeVillageFood(First, 3);
            TraderTestSetup.Fund(world,First,units:2);
            world.AdvanceOneTick();
        }
        Assert.Equal(1, world.GetApeMarketTraderCount(market));
    }

    [Theory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public void TradersVisitDestinationMarketAndReturnFromTheirActualStop(bool sea, bool destinationHasMarket)
    {
        var world = CreateWorld(sea);
        if (!sea)
            Assert.True(world.TryPlaceVillageRoad(First));
        var homeMarket = AddMarket(world, First);
        if (!destinationHasMarket)
        {
            Assert.True(world.RemoveApeStructureAt(AddMarket(world, Second)));
            world.StoreApeVillageFood(First, SimulationWorld.ApeTraderRecruitmentFoodCost);
            if (!sea) Assert.False(world.TryRecruitApeMarketTrader(homeMarket.Y * world.Width + homeMarket.X));
        }
        var stop = AddMarket(world, Second);
        var trader = Recruit(world, homeMarket);
        Assert.Equal(stop, world.GetApeTraderDestination(trader.Id));
        trader = Arrive(world, trader, stop);
        world.AdvanceApeTraders();
        Assert.True(world.TryGetCritter(trader.Id, out trader));
        trader = Move(world, trader);
        Assert.Equal(homeMarket, world.GetApeTraderDestination(trader.Id));
        trader = Arrive(world, trader, homeMarket);
        Assert.Equal(homeMarket, trader.Position);
    }

    [Fact]
    public void SeaTradersCrossOpenWaterDirectly()
    {
        var world = CreateWorld(sea: true);
        for (var y = 2; y <= 8; y++)
            for (var x = First.X; x <= Second.X; x++)
                world.SetTerrain(new(x, y), Terrain.Ocean);
        var trader = Recruit(world, AddMarket(world, First));
        var destination = world.GetApeTraderDestination(trader.Id)!.Value;
        for (var i = 0; i < 50 && trader.Position != destination; i++)
        {
            trader = Move(world, trader);
            Assert.True(trader.Position.Y >= 8, "Open-water crossing wandered away from the harbors.");
        }
        Assert.Equal(destination, trader.Position);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void SeaTradersAvoidDeepOceanWhenAShortDetourExists(bool detour)
    {
        var world = CreateWorld(sea: true);
        for (var x = 17; x <= 23; x++)
            world.SetTerrain(new(x, 8), Terrain.DeepOcean);
        if (detour)
            for (var x = First.X; x <= Second.X; x++)
                world.SetTerrain(new(x, 7), Terrain.Ocean);
        var trader = Recruit(world, AddMarket(world, First));
        var destination = world.GetApeTraderDestination(trader.Id)!.Value;
        var crossedDeepOcean = false;
        for (var i = 0; i < 50 && trader.Position != destination; i++)
        {
            trader = Move(world, trader);
            crossedDeepOcean |= world.GetTerrain(trader.Position) is Terrain.DeepOcean;
        }
        Assert.Equal(destination, trader.Position);
        Assert.Equal(!detour, crossedDeepOcean);
    }

    [Fact]
    public void SameTraderBoardsAndDisembarksPreservingOwnershipAndTradingOnlyAtMarket()
    {
        var world = CreateWorld(sea: true);
        var market = AddMarket(world, First);
        var trader = Recruit(world, market);
        var initialEnergy = trader.Energy;
        var destination = world.GetApeTraderDestination(trader.Id)!.Value;
        var forms = new HashSet<CritterSpecies>();
        for (var i = 0; i < 100 && trader.Position != destination; i++)
        {
            trader = Move(world, trader);
            forms.Add(trader.Species);
            Assert.Equal(initialEnergy, trader.Energy);
            Assert.Equal(market, world.GetApeTraderMarket(trader.Id));
            Assert.Equal(First, world.GetApeHomeVillage(trader.Id));
            Assert.Equal(1, world.GetCritterCount(CritterSpecies.ApeTrader) + world.GetCritterCount(CritterSpecies.ApeTraderSailor));
        }
        Assert.Equal(destination, trader.Position);
        Assert.Equal(CritterSpecies.ApeTrader, trader.Species);
        Assert.Contains(CritterSpecies.ApeTraderSailor, forms);
        Assert.Contains(CritterSpecies.ApeTrader, forms);
    }

    [Fact]
    public void TraderCanContinueFromSeaPortToInlandRoadVillage()
    {
        var world = CreateWorld(sea: true);
        var third = new GridPosition(30, 35);
        Assert.True(world.TrySpawnTestApeVillage(third));
        Assert.True(world.TryPlaceVillageRoad(third));
        var trader = Recruit(world, AddMarket(world, First));
        var visited = new HashSet<GridPosition>();
        for (var i = 0; i < 300; i++)
        {
            trader = Move(world, trader);
            visited.Add(trader.Position);
        }
        Assert.Contains(world.GetApeTraderMarket(trader.Id)!.Value, visited);
        Assert.Contains(AddMarket(world, Second), visited);
        Assert.Contains(AddMarket(world, third), visited);
    }

    [Fact]
    public void DestinationSelectionAvoidsImmediateReturnWhenAnotherVillageIsReachable()
    {
        var world = CreateWorld();
        Assert.True(world.TryPlaceVillageRoad(First));
        var third = new GridPosition(30, 35);
        Assert.True(world.TrySpawnTestApeVillage(third));
        Assert.True(world.TryPlaceVillageRoad(third));
        var trader = Recruit(world, AddMarket(world, First));
        var destination = world.GetApeTraderDestination(trader.Id)!.Value;
        trader = Arrive(world, trader, destination);
        trader = Move(world, trader);
        Assert.NotEqual(First, world.GetApeTraderDestination(trader.Id));
        Assert.NotEqual(destination, world.GetApeTraderDestination(trader.Id));
    }

    [Theory]
    [InlineData(false, 0, 0)]
    [InlineData(true, 0, 0)]
    [InlineData(false, 100, 50)]
    [InlineData(true, 100, 50)]
    [InlineData(false, 0, 50)]
    [InlineData(false, 100, 0)]
    public void TradersVisitWithoutTransferringFoodAndWood(bool sea, int food, int wood)
    {
        var world = CreateWorld(sea);
        if (!sea)
            Assert.True(world.TryPlaceVillageRoad(First));
        var market = AddMarket(world, First);
        var woods = (Dictionary<int, int>)typeof(SimulationWorld)
            .GetField("_apeVillageWood", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(world)!;
        woods[First.Y * world.Width + First.X] = 20;
        var trader = Recruit(world, market);
        Assert.Equal(CritterNutritions.Get(CritterSpecies.Ape).InitialEnergy, trader.Energy);
        Assert.Equal(16, world.GetApeVillageWood(First));
        for (var i = 0; i < 5; i++)
            trader = Move(world, trader);
        var indices = (Dictionary<int, int>)typeof(SimulationWorld)
            .GetField("_critterIndicesById", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(world)!;
        var energies = (int[])typeof(SimulationWorld)
            .GetField("_energy", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(world)!;
        energies[indices[trader.Id.Value]] = 8;
        var foods = (Dictionary<int, int>)typeof(SimulationWorld)
            .GetField("_apeVillageFood", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(world)!;
        foods[Second.Y * world.Width + Second.X] = food;
        woods[Second.Y * world.Width + Second.X] = wood;
        trader = Arrive(world, trader, world.GetApeTraderDestination(trader.Id)!.Value);
        Assert.Equal(8, trader.Energy);
        Assert.Equal(16, world.GetApeVillageWood(First));
        Assert.Equal(food, world.GetApeVillageFood(Second));
        Assert.Equal(wood, world.GetApeVillageWood(Second));
        energies[indices[trader.Id.Value]] = 2;
        foods[First.Y * world.Width + First.X] = 5;
        var feed = typeof(SimulationWorld).GetMethod("TryFeedApeFromVillage",
            BindingFlags.Instance | BindingFlags.NonPublic)!;
        Assert.True((bool)feed.Invoke(world, [indices[trader.Id.Value], CritterNutritions.Get(trader.Species)])!);
        Assert.True(world.TryGetCritter(trader.Id, out trader));
        Assert.Equal(3, trader.Energy);
        Assert.Equal(4, world.GetApeVillageFood(First));
        Assert.Equal(food, world.GetApeVillageFood(Second));
        Assert.Equal(food, world.GetApeVillageFood(Second));
        Assert.Equal(wood, world.GetApeVillageWood(Second));
    }
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void RemovedMarketOrHarborRetiresItsTrader(bool harbor)
    {
        var world = CreateWorld(sea: true);
        var market = AddMarket(world, First);
        var trader = Recruit(world, market);
        world.RemoveApeStructureAt(harbor ? new(30, 9) : market);
        world.AdvanceApeTraders();
        Assert.False(world.TryGetCritter(trader.Id, out _));
        Assert.Equal(0, world.GetApeMarketTraderCount(market));
    }

    [Theory]
    [InlineData(CritterSpecies.ApeTrader, Terrain.Plains)]
    [InlineData(CritterSpecies.ApeTraderSailor, Terrain.Ocean)]
    public void TraderEnergyIsConsumedOverTime(CritterSpecies species, Terrain terrain)
    {
        var world = new SimulationWorld(10, 10, terrain, seed: 17);
        world.SeasonsEnabled = false;
        NaturalEvents.SetEnabled(world, false);
        var id = world.AddCritter(species, new(5, 5));
        var nutrition = CritterNutritions.Get(species);
        Assert.Equal(CritterNutritions.Get(CritterSpecies.Ape).MaximumEnergy, nutrition.MaximumEnergy);
        for (var i = 0; i < nutrition.MetabolismIntervalTicks; i++)
            world.AdvanceOneTick();
        Assert.True(world.TryGetCritter(id, out var trader));
        Assert.Equal(nutrition.InitialEnergy - 1, trader.Energy);
        Assert.False(trader.CanReproduce);
    }
}
