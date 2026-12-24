using Newt.Simulation;

namespace Newt.Simulation.Tests;

public sealed class MegaSpiderTests
{
    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    public void FedSpiderReturnsToCollectWebCatchWithoutWaitingForHunger(int missingEnergy)
    {
        var world = new SimulationWorld(25, 1, Terrain.Plains, seed: 205) { SeasonsEnabled = false };
        for (var x = 0; x < world.Width; x++) world.SetBiome(new(x, 0), Biome.Forest);
        var spider = world.AddCritter(CritterSpecies.MegaSpider, new(0, 0));
        GridPosition web = new(10, 0);
        Assert.True(world.TryCreateMegaSpiderWeb(spider, web));
        var prey = world.AddCritter(CritterSpecies.Deer, web);
        const System.Reflection.BindingFlags flags = System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic;
        var food = (Dictionary<int, int>)typeof(SimulationWorld).GetField("_megaSpiderWebFood", flags)!.GetValue(world)!;
        food[web.X] = 3;
        var move = typeof(SimulationWorld).GetMethod("AdvanceCritterMovements", flags)!;
        var clock = typeof(SimulationWorld).GetProperty(nameof(world.Tick))!;
        var nutrition = CritterNutritions.Get(CritterSpecies.MegaSpider);
        for (var attempt = 1; attempt <= 20 && world.TryGetCritter(prey, out _); attempt++)
        {
            SetEnergy(world, 0, nutrition.MaximumEnergy - missingEnergy);
            clock.SetValue(world, (long)attempt * SimulationWorld.GetMovementIntervalTicks(CritterSpecies.MegaSpider));
            move.Invoke(world, null);
        }
        Assert.False(world.TryGetCritter(prey, out _));
        Assert.Equal(3 + CritterNutritions.Get(CritterSpecies.Deer).FoodEnergy, world.GetMegaSpiderWebFood(web));
        Assert.True(world.TryGetCritter(spider, out var owner));
        Assert.Equal(web, owner.Position);
        Assert.Equal(nutrition.MaximumEnergy - missingEnergy, owner.Energy);
    }

    [Fact]
    public void FullSpiderDoesNotHuntUntrappedPrey()
    {
        var world = new SimulationWorld(5, 1, Terrain.Plains);
        for (var x = 0; x < world.Width; x++) world.SetBiome(new(x, 0), Biome.Forest);
        world.AddCritter(CritterSpecies.MegaSpider, new(0, 0));
        var deer = world.AddCritter(CritterSpecies.Deer, new(1, 0));
        SetEnergy(world, 0, CritterNutritions.Get(CritterSpecies.MegaSpider).MaximumEnergy);
        world.CommitEncounter(new(0, 0), new(1, 0));
        Assert.True(world.TryGetCritter(deer, out _));
        Assert.Null(world.FindHunterPrey(0, CritterSpecies.MegaSpider, 6, null));
    }

    [Fact]
    public void WebPlacementAllowsAllOtherTerrainAndStoneAndRemovesWebWhenTerrainBecomesInvalid()
    {
        foreach (var terrain in Enum.GetValues<Terrain>())
        {
            var world = new SimulationWorld(2, 1, Terrain.Plains);
            var owner = world.AddCritter(CritterSpecies.MegaSpider, new(0, 0));
            var web = new GridPosition(1, 0);
            world.SetBiome(web, Biome.Desert);
            world.SetTerrain(web, terrain);
            world.SetSurfaceCover(web, SurfaceCover.Stone, long.MaxValue);
            var allowed = terrain is not (Terrain.Mountain or Terrain.Ice or Terrain.Ocean or
                Terrain.DeepOcean or Terrain.Shallows or Terrain.MegaWall);
            Assert.Equal(allowed, world.TryCreateMegaSpiderWeb(owner, web));
            if (!allowed) continue;
            Assert.Equal(1, world.MegaSpiderWebCount);
            world.SetTerrain(web, Terrain.Mountain);
            Assert.Equal(0, world.MegaSpiderWebCount);
        }
    }

    [Theory]
    [InlineData(CritterSpecies.Deer, true)]
    [InlineData(CritterSpecies.Wolf, true)]
    [InlineData(CritterSpecies.Dog, true)]
    [InlineData(CritterSpecies.Ape, true)]
    [InlineData(CritterSpecies.ApeWarrior, true)]
    [InlineData(CritterSpecies.ApeTrader, true)]
    [InlineData(CritterSpecies.UndeadApe, true)]
    [InlineData(CritterSpecies.MegaSpider, false)]
    [InlineData(CritterSpecies.Custodian, false)]
    public void EnteringWebStopsMovementUntilWebIsRemoved(CritterSpecies species, bool caught)
    {
        var world = new SimulationWorld(20, 10, Terrain.Plains, seed: 17) { SeasonsEnabled = false };
        NaturalEvents.SetEnabled(world, false);
        for (var y = 0; y < world.Height; y++)
        for (var x = 0; x < world.Width; x++)
            world.SetBiome(new(x, y), Biome.Forest);
        var owner = world.AddCritter(CritterSpecies.MegaSpider, new(0, 0));
        var web = new GridPosition(10, 5);
        Assert.True(world.TryCreateMegaSpiderWeb(owner, web));
        var visitor = world.AddCritter(species, new(9, 5));
        const System.Reflection.BindingFlags flags = System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic;
        var schedules = (long[])typeof(SimulationWorld).GetField("_nextMovementTicks", flags)!.GetValue(world)!;
        schedules[0] = long.MaxValue; // Leave the visitor alone while checking the trap.
        typeof(SimulationWorld).GetMethod("MoveCritter", flags)!.Invoke(world, [1, web.Y * world.Width + web.X, web, true]);
        Assert.Equal(caught, world.IsCritterCaughtInMegaSpiderWeb(visitor));
        if (caught)
        {
            for (var tick = 0; tick < 2 * SimulationWorld.GetMovementIntervalTicks(species); tick++)
                world.AdvanceOneTick();
            Assert.True(world.TryGetCritter(visitor, out var trapped));
            Assert.Equal(web, trapped.Position);
            Assert.True(world.IsCritterCaughtInMegaSpiderWeb(visitor));
        }
        Assert.True(world.RemoveMegaSpiderWebAt(web));
        Assert.False(world.IsCritterCaughtInMegaSpiderWeb(visitor));
    }

    [Theory]
    [InlineData(CritterSpecies.Lich, false)]
    [InlineData(CritterSpecies.UndeadWarrior, false)]
    [InlineData(CritterSpecies.UndeadApe, true)]
    public void UndeadDietExcludesLichesAndWarriorsButIncludesZombies(CritterSpecies prey, bool canHunt)
    {
        Assert.Equal(canHunt, SimulationWorld.CanEat(CritterSpecies.MegaSpider, prey));
        var world = new SimulationWorld(3, 1, Terrain.Plains);
        world.AddCritter(CritterSpecies.MegaSpider, new(0, 0));
        world.AddCritter(prey, new(1, 0));
        Assert.Equal(canHunt, world.FindHunterPrey(0, CritterSpecies.MegaSpider, 6, null) is not null);
        if (!canHunt)
        {
            var energy = world.GetCritter(1).Energy;
            world.CommitEncounter(new(0, 0), new(1, 0));
            Assert.Equal(energy, world.GetCritter(1).Energy);
        }
    }

    [Theory]
    [InlineData(Biome.None)]
    [InlineData(Biome.Grassland)]
    [InlineData(Biome.Desert)]
    [InlineData(Biome.Savannah)]
    [InlineData(Biome.Bog)]
    [InlineData(Biome.Tundra)]
    [InlineData(Biome.Arctic)]
    public void ChangingBiomePreservesWebsAndIceStillPreventsThem(Biome biome)
    {
        var world = new SimulationWorld(2, 1, Terrain.Plains, seed: 301);
        for (var tile = 0; tile < world.Width * world.Height; tile++)
            world.SetBiome(new GridPosition(tile % world.Width, tile / world.Width), Biome.Forest);
        var position = new GridPosition(0, 0);
        var spider = world.AddCritter(CritterSpecies.MegaSpider, position);
        Assert.True(world.TryCreateMegaSpiderWeb(spider, position));
        world.SetBiome(position, biome);
        Assert.Equal(1, world.MegaSpiderWebCount);
        Assert.True(world.RemoveMegaSpiderWebAt(position));
        Assert.True(world.TryCreateMegaSpiderWeb(spider, position));
        world.SetTerrain(new GridPosition(1, 0), Terrain.Ice);
        Assert.False(world.TryCreateMegaSpiderWeb(spider, new GridPosition(1, 0)));
    }

    [Theory]
    [InlineData(Biome.Swamp)]
    [InlineData(Biome.Jungle)]
    [InlineData(Biome.Forest)]
    [InlineData(Biome.Taiga)]
    public void WebsCanBeCreatedInSupportedBiomes(Biome biome)
    {
        var world = new SimulationWorld(1, 1, Terrain.Plains, seed: 303);
        for (var tile = 0; tile < world.Width * world.Height; tile++)
            world.SetBiome(new GridPosition(tile % world.Width, tile / world.Width), Biome.Forest);
        var position = new GridPosition(0, 0);
        world.SetBiome(position, biome);
        var spider = world.AddCritter(CritterSpecies.MegaSpider, position);
        Assert.True(world.TryCreateMegaSpiderWeb(spider, position));
        Assert.Equal(1, world.MegaSpiderWebCount);
    }

    [Fact]
    public void SpidersOnlyCannibalizeWhenHungryAndOtherPreyIsAbsent()
    {
        var world = new SimulationWorld(3, 1, Terrain.Plains, seed: 302);
        for (var tile = 0; tile < world.Width * world.Height; tile++)
            world.SetBiome(new GridPosition(tile % world.Width, tile / world.Width), Biome.Forest);
        world.SeasonsEnabled = false;
        world.AddCritter(CritterSpecies.MegaSpider, new GridPosition(0, 0));
        world.AddCritter(CritterSpecies.MegaSpider, new GridPosition(1, 0));
        var nutrition = CritterNutritions.Get(CritterSpecies.MegaSpider);
        SetEnergy(world, 0, nutrition.MaximumEnergy);
        Assert.Null(world.FindHunterPrey(0, CritterSpecies.MegaSpider, 6, null));
        SetEnergy(world, 0, nutrition.InitialEnergy);
        Assert.NotNull(world.FindHunterPrey(0, CritterSpecies.MegaSpider, 6, null));
        var empty = Enumerable.Range(0, 3).Select(x => new GridPosition(x, 0))
            .Single(position => !world.IsOccupied(position));
        Assert.True(world.TrySpawnCritter(CritterSpecies.BaleenWhale, empty));
        Assert.Equal(empty, world.FindHunterPrey(0, CritterSpecies.MegaSpider, 6, null));
        world.RemoveCritterAt(empty);
        AdvanceUntil(world, () => world.GetCritterCount(CritterSpecies.MegaSpider) == 1);
    }

    [Fact]
    public void MegaSpiderEvolvesFromSeaScorpionAndDevolvesBack()
    {
        Assert.Equal(1, CritterEvolution.GetEvolvedSpeciesCount(CritterSpecies.SeaScorpion));
        Assert.True(CritterEvolution.TryGetEvolvedSpecies(
            CritterSpecies.SeaScorpion,
            out var evolved));
        Assert.Equal(CritterSpecies.MegaSpider, evolved);
        Assert.True(CritterEvolution.TryGetDevolvedSpecies(evolved, out var devolved));
        Assert.Equal(CritterSpecies.SeaScorpion, devolved);
    }

    [Fact]
    public void FirstReproductionBuildsOneWebInsteadOfProducingOffspring()
    {
        var world = CreateFedSpiderWorld(seed: 201);

        AdvanceUntil(world, () => world.MegaSpiderWebCount == 1);

        Assert.Equal(1, world.GetCritterCount(CritterSpecies.MegaSpider));
        Assert.Single(FindWebs(world));
        Assert.Equal(1, world.GetMegaSpiderWebAssociatedSpiderCount(FindWebs(world).Single()));
    }

    [Fact]
    public void RemovedWebIsRebuiltAtTheNextReproduction()
    {
        var world = CreateFedSpiderWorld(seed: 202);
        AdvanceUntil(world, () => world.MegaSpiderWebCount == 1);
        var firstWeb = FindWebs(world).Single();
        Assert.True(world.RemoveMegaSpiderWebAt(firstWeb));
        Assert.Equal(0, world.MegaSpiderWebCount);

        SetEnergy(world, 0, CritterNutritions.Get(CritterSpecies.MegaSpider).ReproductionThreshold);
        AdvanceUntil(world, () => world.MegaSpiderWebCount == 1);

        Assert.Equal(1, world.GetCritterCount(CritterSpecies.MegaSpider));
        Assert.Equal(1, world.MegaSpiderWebCount);
    }

    [Fact]
    public void WebIsRemovedAsSoonAsItsSpiderDies()
    {
        var world = CreateFedSpiderWorld(seed: 203);
        AdvanceUntil(world, () => world.MegaSpiderWebCount == 1);
        var spider = Enumerable.Range(0, world.CritterCount)
            .Select(world.GetCritter)
            .Single(critter => critter.Species is CritterSpecies.MegaSpider);

        Assert.True(world.RemoveCritterAt(spider.Position));

        Assert.Equal(0, world.MegaSpiderWebCount);
    }

    [Fact]
    public void WebsAllowRiversButExcludeLakesAndMarineWater()
    {
        var world = new SimulationWorld(5, 1, Terrain.Plains, seed: 204);
        for (var tile = 0; tile < world.Width * world.Height; tile++)
            world.SetBiome(new GridPosition(tile % world.Width, tile / world.Width), Biome.Forest);
        world.SetTerrain(new GridPosition(1, 0), Terrain.Shallows);
        world.SetTerrain(new GridPosition(2, 0), Terrain.Ocean);
        world.SetSurfaceWater(new GridPosition(3, 0), SurfaceWaterKind.River);
        world.SetSurfaceWater(new GridPosition(4, 0), SurfaceWaterKind.FreshwaterLake);
        var spiderId = world.AddCritter(CritterSpecies.MegaSpider, new GridPosition(0, 0));

        Assert.True(world.TryCreateMegaSpiderWeb(spiderId, new GridPosition(0, 0)));
        Assert.True(world.RemoveMegaSpiderWebAt(new GridPosition(0, 0)));
        Assert.False(world.TryCreateMegaSpiderWeb(spiderId, new GridPosition(1, 0)));
        Assert.False(world.TryCreateMegaSpiderWeb(spiderId, new GridPosition(2, 0)));
        Assert.True(world.TryCreateMegaSpiderWeb(spiderId, new GridPosition(3, 0)));
        Assert.True(world.RemoveMegaSpiderWebAt(new GridPosition(3, 0)));
        Assert.False(world.TryCreateMegaSpiderWeb(spiderId, new GridPosition(4, 0)));
    }

    [Fact]
    public void WebTrapsPreyAndOwnerReturnsToStoreItAsFood()
    {
        var world = new SimulationWorld(9, 1, Terrain.Plains, seed: 205);
        for (var tile = 0; tile < world.Width * world.Height; tile++)
            world.SetBiome(new GridPosition(tile % world.Width, tile / world.Width), Biome.Forest);
        world.SeasonsEnabled = false;
        var spiderId = world.AddCritter(CritterSpecies.MegaSpider, new GridPosition(0, 0));
        var web = new GridPosition(4, 0);
        Assert.True(world.TryCreateMegaSpiderWeb(spiderId, web));
        var preyId = world.AddCritter(CritterSpecies.Deer, web);

        for (var tick = 0; tick < 3 * SimulationWorld.GetMovementIntervalTicks(CritterSpecies.Deer); tick++)
        {
            Assert.True(world.TryGetCritter(preyId, out var prey));
            Assert.Equal(web, prey.Position);
            Assert.True(world.IsCritterCaughtInMegaSpiderWeb(preyId));
            world.AdvanceOneTick();
        }

        AdvanceUntil(world, () => !world.TryGetCritter(preyId, out _));

        Assert.Equal((int)CritterBodySize.Large, world.GetMegaSpiderWebFood(web));
        Assert.True(world.TryGetCritter(spiderId, out var spider));
        Assert.Equal(web, spider.Position);
    }

    [Fact]
    public void MegaSpidersAreImmuneToWebsAndCanEatEachOther()
    {
        var world = new SimulationWorld(2, 1, Terrain.Plains, seed: 206);
        for (var tile = 0; tile < world.Width * world.Height; tile++)
            world.SetBiome(new GridPosition(tile % world.Width, tile / world.Width), Biome.Forest);
        var ownerId = world.AddCritter(CritterSpecies.MegaSpider, new GridPosition(0, 0));
        var web = new GridPosition(1, 0);
        Assert.True(world.TryCreateMegaSpiderWeb(ownerId, web));
        var visitingSpiderId = world.AddCritter(CritterSpecies.MegaSpider, web);

        Assert.False(world.IsCritterCaughtInMegaSpiderWeb(visitingSpiderId));
        Assert.True(SimulationWorld.CanEat(
            CritterSpecies.MegaSpider,
            CritterSpecies.MegaSpider));
        Assert.All(
            Enum.GetValues<CritterSpecies>().Where(prey => prey is not CritterSpecies.MegaSpider),
            prey => Assert.Equal(
                prey is not (CritterSpecies.Lich or CritterSpecies.UndeadWarrior or CritterSpecies.UndeadBeast or CritterSpecies.Custodian),
                SimulationWorld.CanEat(CritterSpecies.MegaSpider, prey)));
    }

    [Theory]
    [InlineData(CritterSpecies.Ape)]
    [InlineData(CritterSpecies.ApeSailor)]
    [InlineData(CritterSpecies.ApeWarrior)]
    [InlineData(CritterSpecies.ApeChieftain)]
    [InlineData(CritterSpecies.Wolf)]
    [InlineData(CritterSpecies.MegaToad)]
    [InlineData(CritterSpecies.Therapsid)]
    public void LivingApesAndPredatorsAreCaughtInMegaSpiderWebs(CritterSpecies species)
    {
        var world = new SimulationWorld(2, 1, Terrain.Beach, seed: 2202);
        for (var tile = 0; tile < world.Width * world.Height; tile++)
            world.SetBiome(new GridPosition(tile % world.Width, tile / world.Width), Biome.Forest);
        var ownerId = world.AddCritter(CritterSpecies.MegaSpider, new GridPosition(0, 0));
        var web = new GridPosition(1, 0);
        Assert.True(world.TryCreateMegaSpiderWeb(ownerId, web));

        var apeId = world.AddCritter(species, web);

        Assert.True(world.IsCritterCaughtInMegaSpiderWeb(apeId));
    }

    [Fact]
    public void UndeadApesAreCaughtInMegaSpiderWebs()
    {
        var world = new SimulationWorld(2, 1, Terrain.Beach, seed: 2204);
        for (var tile = 0; tile < world.Width * world.Height; tile++)
            world.SetBiome(new GridPosition(tile % world.Width, tile / world.Width), Biome.Forest);
        var ownerId = world.AddCritter(CritterSpecies.MegaSpider, new GridPosition(0, 0));
        var web = new GridPosition(1, 0);
        Assert.True(world.TryCreateMegaSpiderWeb(ownerId, web));

        var undeadId = world.AddCritter(CritterSpecies.UndeadApe, web);

        Assert.True(world.IsCritterCaughtInMegaSpiderWeb(undeadId));
    }

    [Fact]
    public void StoredWebFoodRaisesEnergyBeyondMetabolismReplacement()
    {
        var world = new SimulationWorld(2, 1, Terrain.Plains, seed: 207);
        for (var tile = 0; tile < world.Width * world.Height; tile++)
            world.SetBiome(new GridPosition(tile % world.Width, tile / world.Width), Biome.Forest);
        world.SeasonsEnabled = false;
        var spiderId = world.AddCritter(CritterSpecies.MegaSpider, new GridPosition(0, 0));
        var web = new GridPosition(1, 0);
        Assert.True(world.TryCreateMegaSpiderWeb(spiderId, web));
        var preyId = world.AddCritter(CritterSpecies.Deer, web);
        AdvanceUntil(world, () => !world.TryGetCritter(preyId, out _));
        var foodAfterCapture = world.GetMegaSpiderWebFood(web)!.Value;
        var energyAfterCapture = world.GetCritter(0).Energy;

        for (var tick = 0;
            tick < CritterNutritions.Get(CritterSpecies.MegaSpider).MetabolismIntervalTicks;
            tick++)
        {
            world.AdvanceOneTick();
        }

        Assert.True(world.GetMegaSpiderWebFood(web) < foodAfterCapture);
        Assert.True(world.GetCritter(0).Energy > energyAfterCapture ||
            world.GetCritterCount(CritterSpecies.MegaSpider) > 1);
    }

    [Fact]
    public void ReturningSpiderShovesABlockerInsteadOfSharingItsTile()
    {
        var world = new SimulationWorld(7, 1, Terrain.Plains, seed: 208);
        for (var tile = 0; tile < world.Width * world.Height; tile++)
            world.SetBiome(new GridPosition(tile % world.Width, tile / world.Width), Biome.Forest);
        world.SeasonsEnabled = false;
        var spiderId = world.AddCritter(CritterSpecies.MegaSpider, new GridPosition(0, 0));
        var blockerId = world.AddCritter(CritterSpecies.Newt, new GridPosition(1, 0));
        var web = new GridPosition(3, 0);
        Assert.True(world.TryCreateMegaSpiderWeb(spiderId, web));
        var preyId = world.AddCritter(CritterSpecies.Deer, web);

        AdvanceUntil(world, () =>
            world.TryGetCritter(spiderId, out var spider) && spider.Position != new GridPosition(0, 0));

        Assert.True(world.TryGetCritter(spiderId, out var movedSpider));
        Assert.True(world.TryGetCritter(blockerId, out var movedBlocker));
        Assert.True(world.TryGetCritter(preyId, out var trappedPrey));
        Assert.NotEqual(movedSpider.Position, movedBlocker.Position);
        Assert.NotEqual(movedSpider.Position, trappedPrey.Position);
        Assert.Equal(
            world.CritterCount,
            Enumerable.Range(0, world.CritterCount)
                .Select(world.GetCritter)
                .Select(critter => critter.Position)
                .Distinct()
                .Count());
    }

    [Fact]
    public void MegaSpiderFightsWolfInsteadOfEatingItOutright()
    {
        var world = new SimulationWorld(1, 2, Terrain.Plains, seed: 209);
        for (var tile = 0; tile < world.Width * world.Height; tile++)
            world.SetBiome(new GridPosition(tile % world.Width, tile / world.Width), Biome.Forest);
        world.SeasonsEnabled = false;
        var spiderPosition = new GridPosition(0, 0);
        var wolfPosition = new GridPosition(0, 1);
        var spider = world.AddCritter(CritterSpecies.MegaSpider, spiderPosition);
        var wolf = world.AddCritter(CritterSpecies.Wolf, wolfPosition);
        var spiderDamage = world.GetCritterCombatDamage(spider);
        var wolfDamage = world.GetCritterCombatDamage(wolf);
        // Let both creatures survive a hit so the test can observe the exchange.
        SetEnergy(world, 0, wolfDamage + 1);
        SetEnergy(world, 1, spiderDamage + 1);

        world.CommitEncounter(spiderPosition, wolfPosition);

        Assert.True(world.TryGetCritter(spider, out var spiderAfter));
        Assert.True(world.TryGetCritter(wolf, out var wolfAfter));
        Assert.Contains((spiderAfter.Energy, wolfAfter.Energy), new[]
        {
            (1, spiderDamage + 1),
            (wolfDamage + 1, 1),
        });
    }

    [Theory]
    [InlineData(CritterSpecies.Wolf)]
    [InlineData(CritterSpecies.ToothedWhale)]
    [InlineData(CritterSpecies.SeaScorpion)]
    [InlineData(CritterSpecies.MegaToad)]
    [InlineData(CritterSpecies.Squid)]
    [InlineData(CritterSpecies.Therapsid)]
    [InlineData(CritterSpecies.Ape)]
    public void MegaSpiderTargetsThatFightBackAreRecognizedAsPredators(CritterSpecies species)
    {
        Assert.True(SimulationWorld.IsPredator(species));
    }

    private static SimulationWorld CreateFedSpiderWorld(ulong seed)
    {
        var world = new SimulationWorld(4, 1, Terrain.Plains, seed);
        for (var tile = 0; tile < world.Width * world.Height; tile++)
            world.SetBiome(new GridPosition(tile % world.Width, tile / world.Width), Biome.Forest);
        world.SeasonsEnabled = false;
        world.AdjustEvolutionChance(-CritterEvolution.MaximumChanceSteps);
        world.AddCritter(CritterSpecies.MegaSpider, new GridPosition(0, 0));
        // Feed noncombat prey directly so this fixture tests web reproduction.
        AddPreyNearSpider(world, 3);
        return world;
    }

    private static void AddPreyNearSpider(SimulationWorld world, int count)
    {
        var spider = Enumerable.Range(0, world.CritterCount)
            .Select(world.GetCritter)
            .Single(critter => critter.Species is CritterSpecies.MegaSpider);
        for (var offset = 1; offset < world.Width && count > 0; offset++)
        {
            var position = new GridPosition((spider.Position.X + offset) % world.Width, spider.Position.Y);
            if (!world.IsOccupied(position))
            {
                Assert.True(world.TrySpawnCritter(CritterSpecies.Monkey, position));
                world.CommitEncounter(spider.Position, position);
                spider = world.GetCritter(0);
                count--;
            }
        }
        Assert.Equal(0, count);
    }

    private static GridPosition[] FindWebs(SimulationWorld world) =>
        Enumerable.Range(0, world.Width)
            .Select(x => new GridPosition(x, 0))
            .Where(position => world.GetMegaSpiderWebFood(position) is not null)
            .ToArray();

    private static void SetEnergy(SimulationWorld world, int index, int amount)
    {
        var energy = (int[])typeof(SimulationWorld).GetField("_energy",
            System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)!.GetValue(world)!;
        energy[index] = amount;
    }

    private static void AdvanceUntil(SimulationWorld world, Func<bool> condition)
    {
        for (var tick = 0; tick < 10_000 && !condition(); tick++)
        {
            world.AdvanceOneTick();
        }
        Assert.True(condition());
    }
}
