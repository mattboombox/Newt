using System.Reflection;
using Newt.Simulation;

namespace Newt.Simulation.Tests;

public sealed class ApeConstructionTests
{
    [Fact]
    public void VillageOnlyStartsAsManySitesAsItHasAvailableBuilders()
    {
        var world = World();
        var workers = new[] { AddWorker(world), AddWorker(world) };
        ((Dictionary<int, int>)typeof(SimulationWorld).GetField("_apeVillageWood", Private)!.GetValue(world)!)[Home(world)] = 30;
        for (var i = 0; i < 2; i++)
            Assert.True(world.TryPurchaseApeStructure(Home(world), ApeStructureKind.ResidentialDistrict));
        Assert.False(world.TryPurchaseApeStructure(Home(world), ApeStructureKind.ResidentialDistrict));
        var sites = world.GetApeVillageConstructions(Village);
        Assert.Equal(2, sites.Length);
        Assert.Equal(2, sites.Select(task => task.Site).Distinct().Count());
        Assert.Equal(2, sites.Count(task => task.Workers == 1));
        Assert.DoesNotContain(sites, task => task.Workers == 0);
        Assert.Equal(10, world.GetApeVillageWood(Village));
        Assert.NotEqual(world.GetApeLumberjackConstruction(workers[0])!.Value.Site,
            world.GetApeLumberjackConstruction(workers[1])!.Value.Site);
        Assert.Equal(workers[0], world.GetApeLumberjackConstruction(workers[0])!.Value.Lumberjack);
        Assert.Equal(workers[1], world.GetApeLumberjackConstruction(workers[1])!.Value.Lumberjack);
        for (var tick = 0; tick < 1500 && world.GetApeVillageConstruction(Village) is not null; tick++)
            Step(world, workers);
        Assert.Empty(world.GetApeVillageConstructions(Village));
        Assert.All(sites, task => Assert.Equal(ApeStructureKind.ResidentialDistrict, world.GetApeStructure(task.Site)));
        Assert.True(world.TryPurchaseApeStructure(Home(world), ApeStructureKind.ResidentialDistrict));
        Assert.Equal(0, world.GetApeVillageWood(Village));
        Assert.Equal(1, Assert.Single(world.GetApeVillageConstructions(Village)).Workers);
    }

    [Fact]
    public void InvalidatingOneSiteOnlyRefundsAndCancelsThatSite()
    {
        var world = World();
        var worker = AddWorker(world);
        var secondWorker = AddWorker(world);
        ((Dictionary<int, int>)typeof(SimulationWorld).GetField("_apeVillageWood", Private)!.GetValue(world)!)[Home(world)] = 30;
        Assert.True(world.TryPurchaseApeStructure(Home(world), ApeStructureKind.ResidentialDistrict));
        Assert.True(world.TryPurchaseApeStructure(Home(world), ApeStructureKind.ResidentialDistrict));
        var sites = world.GetApeVillageConstructions(Village);
        var jobs = (System.Collections.IDictionary)typeof(SimulationWorld).GetField("_apeConstructionJobs", Private)!.GetValue(world)!;
        var invalid = jobs[sites[0].Site.Y * world.Width + sites[0].Site.X]!;
        invalid.GetType().GetField("Identity")!.SetValue(invalid, -1);
        Step(world, [worker, secondWorker]);
        Assert.Null(world.GetApeConstructionSite(sites[0].Site));
        Assert.NotNull(world.GetApeConstructionSite(sites[1].Site));
        Assert.Equal(20, world.GetApeVillageWood(Village));
    }

    [Fact]
    public void ConstructionRequiresTenSecondsOfWorkAfterBuilderArrives()
    {
        var world = World();
        var worker = AddWorker(world);
        Assert.True(world.TryPurchaseApeStructure(Home(world), ApeStructureKind.ResidentialDistrict));
        for (var tick = 0; tick < 300 && world.GetApeVillageConstruction(Village)!.Value.Progress == 0; tick++)
            Step(world, [worker]);
        var site = world.GetApeVillageConstruction(Village)!.Value.Site;
        Assert.Equal(1f / (10 * SimulationWorld.TicksPerSecond), world.GetApeConstructionSite(site)!.Value.Progress);
        for (var tick = 0; tick < 10 * SimulationWorld.TicksPerSecond - 2; tick++) Step(world, [worker], move: false);
        Assert.NotNull(world.GetApeConstructionSite(site));
        Step(world, [worker], move: false);
        Assert.Null(world.GetApeConstructionSite(site));
        Assert.Equal(ApeStructureKind.ResidentialDistrict, world.GetApeStructure(site));
    }

    [Fact]
    public void BuildingCostsMatchMaterialAndWealthRules()
    {
        foreach (var kind in Enum.GetValues<ApeStructureKind>())
            Assert.Equal(kind is ApeStructureKind.LumberCamp or ApeStructureKind.Shanty ? 2 : 0, SimulationWorld.GetApeStructureFoodCost(kind));
        Assert.Equal(5, SimulationWorld.GetApeStructureWoodCost(ApeStructureKind.Farm));
        Assert.Equal(5, SimulationWorld.GetApeStructureWoodCost(ApeStructureKind.Orchard));
        Assert.Equal(5, SimulationWorld.GetApeStructureWoodCost(ApeStructureKind.RicePaddy));
        Assert.Equal(5, SimulationWorld.GetApeStructureWoodCost(ApeStructureKind.Aquaculture));
        Assert.Equal(10, SimulationWorld.GetApeStructureWoodCost(ApeStructureKind.Market));
        Assert.Equal(10, SimulationWorld.GetApeStructureWoodCost(ApeStructureKind.ResidentialDistrict));
        Assert.Equal(10, SimulationWorld.GetApeStructureWoodCost(ApeStructureKind.LudditeTemple));
        Assert.Equal(10, SimulationWorld.GetApeStructureWoodCost(ApeStructureKind.Castle));
        Assert.Equal(10, SimulationWorld.GetApeStructureWoodCost(ApeStructureKind.NavalDistrict));
        Assert.Equal(10, SimulationWorld.GetApeStructureWoodCost(ApeStructureKind.MilitaryDistrict));
        Assert.Equal(10, SimulationWorld.GetApeStructureWoodCost(ApeStructureKind.Library));
        Assert.Equal(10, SimulationWorld.GetApeStructureWealthCost(ApeStructureKind.Library));
    }

    [Fact]
    public void LibraryRequiresUpfrontWealthRefundsCancellationAndChargesFlatUpkeep()
    {
        var world = World();
        AddWorker(world);
        var home = Home(world);
        foreach (var position in Positions(world).Where(tile => tile.X >= 30 && tile.Y >= 25 && !world.IsOccupied(tile)).Take(200).ToArray())
            Assert.True(world.TryAssignApeToVillage(world.AddCritter(CritterSpecies.Ape, position), Village));
        world.AddApeVillageWealth(home, 9);
        Assert.False(world.TryPurchaseApeStructure(home, ApeStructureKind.Library));
        world.AddApeVillageWealth(home, 1);
        Assert.True(world.TryPurchaseApeStructure(home, ApeStructureKind.Library));
        Assert.Equal(0, world.GetApeVillageWealth(Village));
        typeof(SimulationWorld).GetMethod("CancelApeConstruction", Private)!.Invoke(world, [home, true, true]);
        Assert.Equal(10, world.GetApeVillageWealth(Village));
        Assert.True(world.TryPurchaseApeStructure(home, ApeStructureKind.Library));
        ConstructionTestSetup.Finish(world, Village);
        Assert.Equal(world.GetApeVillageWages(Village) + 4, world.GetApeVillageWealthUpkeep(Village));
        Assert.True(world.TryAssignApeToVillage(world.AddCritter(CritterSpecies.ApeScholar, new(50, 40)), Village));
        Assert.True(world.TryAssignApeToVillage(world.AddCritter(CritterSpecies.ApeScholar, new(51, 40)), Village));
        Assert.Equal(world.GetApeVillageWages(Village) + 4, world.GetApeVillageWealthUpkeep(Village));
        world.AddApeVillageWealth(home, 50);
        var balance = world.GetApeVillageWealth(Village);
        typeof(SimulationWorld).GetProperty(nameof(world.Tick))!.SetValue(world, (long)SimulationWorld.ApeWealthIntervalTicks);
        world.AdvanceApeWealth();
        Assert.Equal(balance + world.GetApeVillageWealthIncome(Village) - world.GetApeVillageWealthUpkeep(Village),
            world.GetApeVillageWealth(Village));
    }

    private const BindingFlags Private = BindingFlags.Instance | BindingFlags.NonPublic;
    private static readonly GridPosition Village = new(10, 10);
    private static SimulationWorld World()
    {
        var world = new SimulationWorld(80, 50, Terrain.Plains, seed: 17)
            { ApeVillageMergingEnabled = false, SeasonsEnabled = false };
        NaturalEvents.SetEnabled(world, false);
        for (var y = 0; y < world.Height; y++)
        for (var x = 0; x < world.Width; x++) world.SetBiome(new(x, y), Biome.Grassland);
        Assert.True(world.TrySpawnTestApeVillage(Village));
        Fund(world);
        return world;
    }
    private static int Home(SimulationWorld world) => Village.Y * world.Width + Village.X;
    private static IEnumerable<GridPosition> Positions(SimulationWorld world) => Enumerable.Range(0, world.Width * world.Height)
        .Select(tile => new GridPosition(tile % world.Width, tile / world.Width));
    private static void Fund(SimulationWorld world)
    {
        ((Dictionary<int, int>)typeof(SimulationWorld).GetField("_apeVillageFood", Private)!.GetValue(world)!)[Home(world)] = 16;
        ((Dictionary<int, int>)typeof(SimulationWorld).GetField("_apeVillageWood", Private)!.GetValue(world)!)[Home(world)] = 16;
    }
    private static CritterId AddWorker(SimulationWorld world)
    {
        var before = Positions(world).Where(tile => world.GetApeStructure(tile) is ApeStructureKind.LumberCamp).ToHashSet();
        Assert.True(world.TryBuildApeStructure(Home(world), ApeStructureKind.LumberCamp));
        var camp = Assert.Single(Positions(world), tile => world.GetApeStructure(tile) is ApeStructureKind.LumberCamp && !before.Contains(tile));
        var position = Positions(world).First(tile => tile.X >= 30 && tile.Y >= 25 && !world.IsOccupied(tile));
        var worker = world.AddCritter(CritterSpecies.ApeLumberjack, position);
        Assert.True(world.TryAssignApeToVillage(worker, Village));
        ((Dictionary<int, int>)typeof(SimulationWorld).GetField("_apeLumberjacks", Private)!.GetValue(world)!)[camp.Y * world.Width + camp.X] = worker.Value;
        ((Dictionary<int, int>)typeof(SimulationWorld).GetField("_apeWorkplaces", Private)!.GetValue(world)!)[worker.Value] = camp.Y * world.Width + camp.X;
        return worker;
    }
    private static void Step(SimulationWorld world, IEnumerable<CritterId> workers, bool move = true)
    {
        typeof(SimulationWorld).GetProperty(nameof(world.Tick))!.SetValue(world, world.Tick + 1);
        typeof(SimulationWorld).GetMethod("AdvanceApeConstructionJobs", Private)!.Invoke(world, null);
        if (!move) return;
        foreach (var worker in workers)
        {
            var index = Enumerable.Range(0, world.CritterCount).FirstOrDefault(index => world.GetCritter(index).Id == worker, -1);
            if (index >= 0) typeof(SimulationWorld).GetMethod("TryMoveApe", Private)!.Invoke(world, [index, null]);
        }
    }

    [Fact]
    public void BuilderShovesCritterThatEntersSiteWhileCrewIsTravelling()
    {
        var world = World();
        var worker = AddWorker(world);
        Assert.True(world.TryPurchaseApeStructure(Home(world), ApeStructureKind.ResidentialDistrict));
        var site = world.GetApeVillageConstruction(Village)!.Value.Site;
        world.RemoveCritterAt(site);
        var blocker = world.AddCritter(CritterSpecies.MegaSpider, site);
        Assert.Equal(0, world.GetApeVillageConstruction(Village)!.Value.Progress);
        for (var tick = 0; tick < 400 && world.GetApeVillageConstruction(Village) is not null; tick++) Step(world, [worker]);
        Assert.Null(world.GetApeVillageConstruction(Village));
        Assert.Equal(ApeStructureKind.ResidentialDistrict, world.GetApeStructure(site));
        Assert.True(world.TryGetCritter(blocker, out var displaced));
        Assert.NotEqual(site, displaced.Position);
        Assert.Equal(Terrain.Plains, world.GetTerrain(displaced.Position));
    }

    [Fact]
    public void BuilderClearsResidentFromCompletedSiteInsteadOfWaitingIdle()
    {
        var world = World();
        var worker = AddWorker(world);
        Assert.True(world.TryPurchaseApeStructure(Home(world), ApeStructureKind.ResidentialDistrict));
        var site = world.GetApeVillageConstruction(Village)!.Value.Site;
        var jobs = (System.Collections.IDictionary)typeof(SimulationWorld).GetField("_apeConstructionJobs", Private)!.GetValue(world)!;
        var job = jobs.Values.Cast<object>().Single();
        var work = new[] { new GridPosition(site.X + 1, site.Y), new(site.X - 1, site.Y),
            new(site.X, site.Y + 1), new(site.X, site.Y - 1) }.First(tile => !world.IsOccupied(tile));
        var index = Enumerable.Range(0, world.CritterCount).Single(i => world.GetCritter(i).Id == worker);
        typeof(SimulationWorld).GetMethod("MoveCritter", Private)!.Invoke(world, [index, work.Y * world.Width + work.X, work, false]);
        ((Dictionary<int, int>)job.GetType().GetField("Workers")!.GetValue(job)!)[worker.Value] = work.Y * world.Width + work.X;
        world.RemoveCritterAt(site);
        var resident = world.AddCritter(CritterSpecies.Ape, site);
        Assert.True(world.TryAssignApeToVillage(resident, Village));
        job.GetType().GetField("Work")!.SetValue(job, SimulationWorld.ApeConstructionWorkTicks);
        Step(world, [worker]);
        Step(world, [worker]);
        Assert.Equal(ApeStructureKind.ResidentialDistrict, world.GetApeStructure(site));
        Assert.Null(world.GetApeVillageConstruction(Village));
        Assert.True(world.TryGetCritter(resident, out var moved));
        Assert.NotEqual(site, moved.Position);
    }

    [Fact]
    public void ConstructionWorkerRetriesAnotherWorkPositionAfterTerrainRouteFailure()
    {
        var world = World();
        var worker = AddWorker(world);
        Assert.True(world.TryPurchaseApeStructure(Home(world), ApeStructureKind.ResidentialDistrict));
        var jobs = (System.Collections.IDictionary)typeof(SimulationWorld).GetField("_apeConstructionJobs", Private)!.GetValue(world)!;
        var job = jobs.Values.Cast<object>().Single();
        var workers = (Dictionary<int, int>)job.GetType().GetField("Workers")!.GetValue(job)!;
        var originalTarget = workers[worker.Value];
        Assert.True(world.TryGetCritter(worker, out var critter));
        var failures = (Dictionary<int, (int Origin, int Target, CritterSpecies Species, long Revision, long Retry)>)
            typeof(SimulationWorld).GetField("_apeWorkerPathFailures", Private)!.GetValue(world)!;
        var revision = (long)typeof(SimulationWorld).GetField("_transportRevision", Private)!.GetValue(world)!;
        failures[worker.Value] = (critter.Position.Y * world.Width + critter.Position.X, originalTarget,
            CritterSpecies.ApeLumberjack, revision, world.Tick + 10 * SimulationWorld.TicksPerSecond);
        Step(world, [worker]);
        Assert.NotEqual(originalTarget, workers[worker.Value]);
        Assert.False(failures.ContainsKey(worker.Value));
        var site = world.GetApeVillageConstruction(Village)!.Value.Site;
        for (var tick = 0; tick < 400 && world.GetApeVillageConstruction(Village) is not null; tick++) Step(world, [worker]);
        Assert.Equal(ApeStructureKind.ResidentialDistrict, world.GetApeStructure(site));
    }

    [Fact]
    public void DefensiveBloodWarKeepsLumberjackBuildingThroughNormalMovement()
    {
        var world = World();
        var worker = AddWorker(world);
        var enemy = new GridPosition(60, 10);
        Assert.True(world.TrySpawnTestApeVillage(enemy));
        Assert.True(world.TryPurchaseApeStructure(Home(world), ApeStructureKind.ResidentialDistrict));
        var site = world.GetApeVillageConstruction(Village)!.Value.Site;
        Assert.True(world.TryStartApeWar(enemy, Village, bloodWar: true));
        Assert.True(world.TryGetCritter(worker, out var before));
        Assert.Equal(CritterSpecies.ApeLumberjack, before.Species);
        for (var tick = 0; tick < 180 * SimulationWorld.TicksPerSecond && world.GetApeVillageConstruction(Village) is not null; tick++)
        {
            Step(world, [worker], move: false);
            typeof(SimulationWorld).GetMethod("AdvanceCritterMovements", Private)!.Invoke(world, null);
        }
        Assert.True(world.TryGetCritter(worker, out var after));
        Assert.Equal(CritterSpecies.ApeLumberjack, after.Species);
        Assert.NotEqual(before.Position, after.Position);
        Assert.Equal(ApeStructureKind.ResidentialDistrict, world.GetApeStructure(site));
        Assert.Null(world.GetApeVillageConstruction(Village));
    }

    [Fact]
    public void ShantyUpgradeStartsAndCompletesWithWoodAndZeroStoredFood()
    {
        var world = World();
        var worker = AddWorker(world);
        Assert.True(world.TryPurchaseApeStructure(Home(world), ApeStructureKind.Shanty));
        var shanty = Positions(world).First(tile => world.GetApeStructure(tile) is ApeStructureKind.Shanty);
        ((Dictionary<int, int>)typeof(SimulationWorld).GetField("_apeVillageFood", Private)!.GetValue(world)!)[Home(world)] = 0;
        ((Dictionary<int, int>)typeof(SimulationWorld).GetField("_apeVillageWood", Private)!.GetValue(world)!)[Home(world)] = 11;
        Assert.True((bool)typeof(SimulationWorld).GetMethod("TryUpgradeApeShanty", Private)!.Invoke(world, [Home(world)])!);
        Assert.Equal(0, world.GetApeVillageFood(Village));
        Assert.Equal(1, world.GetApeVillageWood(Village));
        Assert.Equal(shanty, world.GetApeVillageConstruction(Village)!.Value.Site);
        for (var tick = 0; tick < 600 && world.GetApeVillageConstruction(Village) is not null; tick++)
            Step(world, [worker]);
        Assert.Equal(ApeStructureKind.ResidentialDistrict, world.GetApeStructure(shanty));
        Assert.Equal(0, world.GetApeVillageFood(Village));
    }

    [Fact]
    public void VillageManagementPlansShantyUpgradeWithEnoughWood()
    {
        var world = World();
        var worker = AddWorker(world);
        Assert.True(world.TryPurchaseApeStructure(Home(world), ApeStructureKind.Shanty));
        var shanty = Positions(world).First(tile => world.GetApeStructure(tile) is ApeStructureKind.Shanty);
        // Keep the shanty needed, so normal surplus-housing cleanup does not remove it.
        while (world.GetApeVillageResidentCount(Village) <= world.GetApeVillagePopulationCapacity(Village))
        {
            var position = Positions(world).First(tile => tile.Y >= 30 && !world.IsOccupied(tile));
            Assert.True(world.TryAssignApeToVillage(world.AddCritter(CritterSpecies.Ape, position), Village));
        }
        ((Dictionary<int, int>)typeof(SimulationWorld).GetField("_apeVillageWood", Private)!.GetValue(world)!)[Home(world)] = 11;
        // Suppress emergency food construction to isolate the housing plan.
        typeof(SimulationWorld).GetMethod("SetApeStructure", Private)!.Invoke(world, [3000, ApeStructureKind.Farm]);
        ((Dictionary<int, int>)typeof(SimulationWorld).GetField("_apeAuxiliaryVillages", Private)!.GetValue(world)!)[3000] = Home(world);
        typeof(SimulationWorld).GetMethod("AdvanceApeVillages", Private)!.Invoke(world, null);
        var task = world.GetApeVillageConstruction(Village)!.Value;
        Assert.Equal(shanty, task.Site);
        Assert.Equal(ApeStructureKind.ResidentialDistrict, task.Structure);
        Assert.Null(world.GetApeStructure(shanty));
        Assert.NotNull(world.GetApeLumberjackConstruction(worker));
        Assert.Equal(1, world.GetApeVillageWood(Village));
    }

    [Theory]
    [InlineData(3, true)]
    [InlineData(11, false)]
    public void AutomaticShantyUpgradeRequiresConstructionCostAndLumberjack(int wood, bool withWorker)
    {
        var world = World();
        if (withWorker) AddWorker(world);
        Assert.True(world.TryPurchaseApeStructure(Home(world), ApeStructureKind.Shanty));
        ((Dictionary<int, int>)typeof(SimulationWorld).GetField("_apeVillageWood", Private)!.GetValue(world)!)[Home(world)] = wood;
        Assert.False((bool)typeof(SimulationWorld).GetMethod("TryUpgradeApeShanty", Private)!.Invoke(world, [Home(world)])!);
        Assert.Null(world.GetApeVillageConstruction(Village));
        Assert.Contains(Positions(world), tile => world.GetApeStructure(tile) is ApeStructureKind.Shanty);
    }

    [Fact]
    public void ResidentialUpgradeReplacesShantyWithConstructionUntilCrewFinishes()
    {
        var world = World();
        var worker = AddWorker(world);
        Assert.True(world.TryPurchaseApeStructure(Home(world), ApeStructureKind.Shanty));
        var shanty = Positions(world).First(tile => world.GetApeStructure(tile) is ApeStructureKind.Shanty);
        Assert.True(world.TryPurchaseApeStructure(Home(world), ApeStructureKind.ResidentialDistrict));
        Assert.Equal(shanty, world.GetApeVillageConstruction(Village)!.Value.Site);
        Assert.Null(world.GetApeStructure(shanty));
        Assert.Equal(ApeStructureKind.ResidentialDistrict, world.GetApeConstructionSite(shanty)!.Value.Structure);
        for (var tick = 0; tick < 400 && world.GetApeVillageConstruction(Village) is not null; tick++) Step(world, [worker]);
        Assert.Null(world.GetApeVillageConstruction(Village));
        Assert.Equal(ApeStructureKind.ResidentialDistrict, world.GetApeStructure(shanty));
    }

    [Fact]
    public void CancelledShantyUpgradeLeavesRuins()
    {
        var world = World();
        AddWorker(world);
        Assert.True(world.TryPurchaseApeStructure(Home(world), ApeStructureKind.Shanty));
        Assert.True(world.TryPurchaseApeStructure(Home(world), ApeStructureKind.ResidentialDistrict));
        var site = world.GetApeVillageConstruction(Village)!.Value.Site;
        typeof(SimulationWorld).GetMethod("CancelApeConstruction", Private)!.Invoke(world, [Home(world), true, true]);
        Assert.Equal(ApeStructureKind.Ruin, world.GetApeStructure(site));
        Assert.Null(world.GetApeConstructionSite(site));
    }

    [Fact]
    public void WorkerTravelsToReservedSiteBuildsOverTimeAndReturnsToCamp()
    {
        var world = World();
        var worker = AddWorker(world);
        var workplaceTile = ((Dictionary<int, int>)typeof(SimulationWorld).GetField("_apeWorkplaces", Private)!.GetValue(world)!)[worker.Value];
        var workplace = new GridPosition(workplaceTile % world.Width, workplaceTile / world.Width);
        var wood = world.GetApeVillageWood(Village);
        Assert.True(world.TryPurchaseApeStructure(Home(world), ApeStructureKind.MilitaryDistrict));
        var task = world.GetApeVillageConstruction(Village)!.Value;
        Assert.Equal(1, task.Workers);
        Assert.Equal(0, task.Progress);
        Assert.Null(world.GetApeStructure(task.Site));
        Assert.False(world.TryPlaceApeBuilding(task.Site, ApeStructureKind.ResidentialDistrict));
        Assert.False(world.TryPurchaseApeStructure(Home(world), ApeStructureKind.MilitaryDistrict));
        Assert.Equal(wood - SimulationWorld.GetApeStructureWoodCost(ApeStructureKind.MilitaryDistrict), world.GetApeVillageWood(Village));
        for (var tick = 0; tick < 10; tick++) Step(world, [worker], move: false);
        Assert.Equal(0, world.GetApeVillageConstruction(Village)!.Value.Progress);
        for (var tick = 0; tick < 150 && world.GetApeVillageConstruction(Village)!.Value.Progress == 0; tick++) Step(world, [worker]);
        Assert.InRange(world.GetApeVillageConstruction(Village)!.Value.Progress, 0.001f, 0.99f);
        Assert.Null(world.GetApeStructure(task.Site));
        for (var tick = 0; tick < 200 && world.GetApeVillageConstruction(Village) is not null; tick++) Step(world, [worker]);
        Assert.Null(world.GetApeVillageConstruction(Village));
        Assert.Equal(ApeStructureKind.MilitaryDistrict, world.GetApeStructure(task.Site));
        Assert.Null(world.GetApeLumberjackConstruction(worker));
        for (var tick = 0; tick < 100; tick++) Step(world, [worker]);
        Assert.True(world.TryGetCritter(worker, out var returned));
        Assert.Equal(workplace, returned.Position);
    }

    [Fact]
    public void ExtraLumberjacksDoNotAccelerateOneSite()
    {
        int Finish(int count)
        {
            var world = World();
            var workers = Enumerable.Range(0, count).Select(_ => AddWorker(world)).ToArray();
            Assert.True(world.TryPurchaseApeStructure(Home(world), ApeStructureKind.MilitaryDistrict));
            Assert.Equal(1, world.GetApeVillageConstruction(Village)!.Value.Workers);
            var ticks = 0;
            while (world.GetApeVillageConstruction(Village) is not null && ticks++ < 400) Step(world, workers);
            Assert.Null(world.GetApeVillageConstruction(Village));
            return ticks;
        }
        Assert.InRange(Math.Abs(Finish(1) - Finish(2)), 0, 1);
    }

    [Fact]
    public void InvalidSiteCancelsAndRefundsReservedMaterials()
    {
        var world = World();
        var worker = AddWorker(world);
        var wood = world.GetApeVillageWood(Village);
        Assert.True(world.TryPurchaseApeStructure(Home(world), ApeStructureKind.MilitaryDistrict));
        var site = world.GetApeVillageConstruction(Village)!.Value.Site;
        world.SetTerrain(site, Terrain.Mountain);
        Step(world, [worker]);
        Assert.Null(world.GetApeVillageConstruction(Village));
        Assert.Null(world.GetApeConstructionSite(site));
        Assert.Null(world.GetApeLumberjackConstruction(worker));
        Assert.Equal(wood, world.GetApeVillageWood(Village));
    }

    [Fact]
    public void LostWorkerIsReplacedWithoutChargingForTheProjectAgain()
    {
        var world = World();
        var worker = AddWorker(world);
        Assert.True(world.TryPurchaseApeStructure(Home(world), ApeStructureKind.MilitaryDistrict));
        var site = world.GetApeVillageConstruction(Village)!.Value.Site;
        var wood = world.GetApeVillageWood(Village);
        Assert.True(world.TryGetCritter(worker, out var previous));
        world.RemoveCritterAt(previous.Position);
        Step(world, []);
        Assert.Equal(0, world.GetApeVillageConstruction(Village)!.Value.Workers);
        var replacement = AddWorker(world);
        Step(world, [replacement]);
        Assert.Equal(site, world.GetApeLumberjackConstruction(replacement)!.Value.Site);
        Assert.Equal(wood, world.GetApeVillageWood(Village));
        for (var tick = 0; tick < 400 && world.GetApeVillageConstruction(Village) is not null; tick++) Step(world, [replacement]);
        Assert.Equal(ApeStructureKind.MilitaryDistrict, world.GetApeStructure(site));
    }

    [Fact]
    public void LumberProductionPausesWhileItsWorkerIsAssignedToConstruction()
    {
        var world = World();
        var worker = AddWorker(world);
        var camp = ((Dictionary<int, int>)typeof(SimulationWorld).GetField("_apeWorkplaces", Private)!.GetValue(world)!)[worker.Value];
        Assert.True(world.TryPurchaseApeStructure(Home(world), ApeStructureKind.MilitaryDistrict));
        var wood = world.GetApeVillageWood(Village);
        typeof(SimulationWorld).GetProperty(nameof(world.Tick))!.SetValue(world, 1000L);
        typeof(SimulationWorld).GetMethod("AdvanceApeLumberCamp", Private)!.Invoke(world, [Home(world), camp]);
        Assert.Equal(wood, world.GetApeVillageWood(Village));
    }

    [Fact]
    public void EarlyFarmsAndFirstLumberCampBuildWithoutLumberjacks()
    {
        var world = World();
        Assert.True(world.TryPurchaseApeStructure(Home(world), ApeStructureKind.Farm));
        Assert.True(world.TryPurchaseApeStructure(Home(world), ApeStructureKind.LumberCamp));
        Assert.Null(world.GetApeVillageConstruction(Village));
        Assert.False(world.TryPurchaseApeStructure(Home(world), ApeStructureKind.MilitaryDistrict));
    }

    [Fact]
    public void FarmsUseConstructionCrewOnceLumberjacksExistAndShantiesStayImmediate()
    {
        var world = World();
        AddWorker(world);
        Assert.True(world.TryPurchaseApeStructure(Home(world), ApeStructureKind.Farm));
        Assert.Equal(ApeStructureKind.Farm, world.GetApeVillageConstruction(Village)!.Value.Structure);
        Assert.True(world.TryPurchaseApeStructure(Home(world), ApeStructureKind.Shanty));
        Assert.Contains(Positions(world), tile => world.GetApeStructure(tile) is ApeStructureKind.Shanty);
    }

    [Theory]
    [InlineData(SurfaceWaterKind.River)]
    [InlineData(SurfaceWaterKind.FreshwaterLake)]
    public void LumberjackCanBuildHarborWhileStandingOnTheWaterSite(SurfaceWaterKind water)
    {
        var world = World();
        var worker = AddWorker(world);
        var site = new[] { new GridPosition(11, 10), new(9, 10), new(10, 11), new(10, 9) }
            .First(tile => world.GetApeStructure(tile) is not ApeStructureKind.LumberCamp);
        world.RemoveCritterAt(site);
        world.RemoveApeStructureAt(site);
        world.SetTerrain(site, Terrain.Mountain);
        world.SetSurfaceWater(site, water);
        Assert.True(world.TryPurchaseApeStructure(Home(world), ApeStructureKind.NavalDistrict));
        Assert.Equal(site, world.GetApeVillageConstruction(Village)!.Value.Site);
        // Exercise the water work position rather than the optional shore slots.
        var jobs = (System.Collections.IDictionary)typeof(SimulationWorld).GetField("_apeConstructionJobs", Private)!.GetValue(world)!;
        var job = jobs.Values.Cast<object>().Single();
        var slots = (Dictionary<int, int>)job.GetType().GetField("Workers")!.GetValue(job)!;
        slots[worker.Value] = site.Y * world.Width + site.X;
        var workedOnWater = false;
        for (var tick = 0; tick < 400 && world.GetApeVillageConstruction(Village) is not null; tick++)
        {
            Step(world, [worker]);
            if (world.TryGetCritter(worker, out var travelling)) workedOnWater |= travelling.Position == site;
        }
        Assert.Equal(ApeStructureKind.NavalDistrict, world.GetApeStructure(site));
        Assert.True(world.TryGetCritter(worker, out _));
        Assert.True(workedOnWater);
    }

    [Theory]
    [InlineData(ApeCulture.Monarchy, ApeStructureKind.Castle, false)]
    [InlineData(ApeCulture.Luddite, ApeStructureKind.LudditeTemple, false)]
    [InlineData(ApeCulture.Luddite, ApeStructureKind.LudditeTemple, true)]
    public void AutomaticCultureBuildingsAreConstructedBeforeCultureActivates(ApeCulture culture, ApeStructureKind building, bool replacesLibrary)
    {
        var world = World();
        var worker = AddWorker(world);
        var library = new[] { new GridPosition(11, 10), new(9, 10), new(10, 11), new(10, 9) }
            .First(tile => world.GetApeStructure(tile) is not ApeStructureKind.LumberCamp);
        if (replacesLibrary)
        {
            world.RemoveCritterAt(library);
            world.RemoveApeStructureAt(library);
            Assert.True(world.TryPlaceApeBuilding(library, ApeStructureKind.Library));
        }
        while (world.GetApeVillageResidentCount(Village) < SimulationWorld.ApeCulturePopulationThreshold)
        {
            var position = Positions(world).First(tile => tile.Y >= 30 && !world.IsOccupied(tile));
            Assert.True(world.TryAssignApeToVillage(world.AddCritter(CritterSpecies.Ape, position), Village));
        }
        ((Dictionary<int, ApeCulture>)typeof(SimulationWorld).GetField("_apeVillageCultureChoices", Private)!.GetValue(world)!)[Home(world)] = culture;
        var wood = (Dictionary<int, int>)typeof(SimulationWorld).GetField("_apeVillageWood", Private)!.GetValue(world)!;
        wood[Home(world)] = 9;
        Assert.False(world.TryDevelopApeCulture(Home(world)));
        Assert.Null(world.GetApeVillageConstruction(Village));
        wood[Home(world)] = 10;
        Assert.False(world.TryDevelopApeCulture(Home(world)));
        Assert.Equal(0, world.GetApeVillageWood(Village));
        var task = world.GetApeVillageConstruction(Village)!.Value;
        Assert.Equal(building, task.Structure);
        if (replacesLibrary)
        {
            Assert.Equal(library, task.Site);
            Assert.Equal(ApeStructureKind.Library, world.GetApeStructure(library));
        }
        Assert.Null(world.GetApeVillageCulture(Village));
        for (var tick = 0; tick < 400 && world.GetApeVillageConstruction(Village) is not null; tick++) Step(world, [worker]);
        Assert.Equal(building, world.GetApeStructure(task.Site));
        Assert.Equal(culture, world.GetApeVillageCulture(Village));
    }
}

