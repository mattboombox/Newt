using Newt.Simulation;

namespace Newt.Simulation.Tests;

public sealed class ApeVillageMergingTests
{
    [Fact]
    public void TouchingRivalCulturesGoToWarWithoutPeacefulAllegianceFlips()
    {
        for (ulong seed = 1; seed <= 32; seed++)
        {
            var world = ContactWorld(seed, cultured: true, buildingsTouch: false);
            WarTestSetup.Fund(world);
            world.MergeAdjacentApeVillages();
            Assert.Equal(2, world.ApeVillageCount);
            Assert.Single(world.GetActiveApeWars());
            Assert.Null(world.GetApeOverlord(new(15, 15)));
            Assert.Null(world.GetApeOverlord(new(30, 15)));
        }
    }

    [Theory]
    [InlineData("attacker")]
    [InlineData("defender")]
    [InlineData("draw")]
    [InlineData("stop")]
    [InlineData("surrender")]
    public void UnculturedMergeWarsAlwaysMergeAndKeepTheWinner(string outcome)
    {
        for (ulong seed = 1; seed <= 32; seed++)
        {
            var world = ContactWorld(seed, cultured: false, buildingsTouch: true);
            WarTestSetup.Fund(world);
            world.MergeAdjacentApeVillages();
            var war = world.GetActiveApeWars().SingleOrDefault();
            if (war is null) continue;
            Assert.Equal("Unification War", war.WarType);
            var survivor = outcome == "attacker" ? war.AttackerPosition!.Value :
                outcome == "surrender" ? war.AttackerPosition!.Value :
                outcome == "defender" ? war.DefenderPosition!.Value : new GridPosition(15, 15);
            if (outcome == "surrender") AddResident(world, war.DefenderPosition!.Value, CritterSpecies.ApeFarmer);
            if (outcome == "stop") Assert.True(world.TryStopApeWar(survivor));
            else
            {
                foreach (var side in new[] { true, false })
                    if (outcome == "draw" || side == (outcome == "defender"))
                        foreach (var member in world.GetApeWarParticipants(war.Id, side))
                            world.RemoveCritterAt(member.Position);
                world.AdvanceApeWars();
            }
            Assert.Empty(world.GetActiveApeWars());
            Assert.Equal(1, world.ApeVillageCount);
            Assert.Equal(survivor, world.GetApeStructureVillage(new(15, 15)));
            Assert.Equal(survivor, world.GetApeStructureVillage(new(30, 15)));
            Assert.Null(world.GetApeOverlord(survivor));
            return;
        }
        Assert.Fail("No merge war occurred across deterministic seeds.");
    }

    [Fact]
    public void UnculturedAdjacentVillagesCanMergeWithoutWar()
    {
        for (ulong seed = 1; seed <= 32; seed++)
        {
            var world = ContactWorld(seed, cultured: false, buildingsTouch: true);
            var population = world.CritterCount;
            WarTestSetup.Fund(world);
            world.MergeAdjacentApeVillages();
            if (world.GetActiveApeWars().Count > 0) continue;
            Assert.Equal(1, world.ApeVillageCount);
            Assert.Equal(population, world.CritterCount);
            return;
        }
        Assert.Fail("No peaceful merge occurred across deterministic seeds.");
    }

    private static SimulationWorld ContactWorld(ulong seed, bool cultured, bool buildingsTouch)
    {
        var world = CreateWorld(seed);
        GridPosition first = new(15, 15), second = new(30, 15);
        Assert.True(world.TrySpawnTestApeVillage(first));
        Assert.True(world.TrySpawnTestApeVillage(second));
        AddResident(world, first, CritterSpecies.ApeWarrior);
        AddResident(world, second, CritterSpecies.ApeWarrior);
        if (cultured)
        {
            Assert.True(world.TryAssignApeCulture(first, ApeCulture.Monarchy, true));
            Assert.True(world.TryAssignApeCulture(second, ApeCulture.Luddite, true));
        }
        PlaceHousingLine(world, 16, buildingsTouch ? 29 : 27);
        return world;
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void WartimeContactAndMergeCallsPreserveArmySides(bool blood)
    {
        var world = CreateWorld();
        GridPosition first = new(15, 15), second = new(30, 15);
        Assert.True(world.TrySpawnTestApeVillage(first));
        Assert.True(world.TrySpawnTestApeVillage(second));
        AddResident(world, first, CritterSpecies.ApeWarrior);
        AddResident(world, second, CritterSpecies.ApeWarrior);
        Assert.True(WarTestSetup.StartFundedWar(world,first, second, blood));
        var soldiers = Enumerable.Range(0, world.CritterCount).Select(world.GetCritter)
            .Where(critter => critter.Species is CritterSpecies.ApeWarrior)
            .Select(critter => (critter.Id, Home: world.GetApeHomeVillage(critter.Id))).ToArray();
        GrowUntilTouching(world, first, second);
        WarTestSetup.Fund(world);
        world.MergeAdjacentApeVillages();
        // Also protect direct merge callers, which do not go through the adjacency guard.
        typeof(SimulationWorld).GetMethod("MergeApeVillageInto",
            System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)!
            .Invoke(world, [Tile(world, first), Tile(world, second)]);
        Assert.Equal(2, world.ApeVillageCount);
        Assert.Single(world.GetActiveApeWars());
        foreach (var soldier in soldiers)
        {
            Assert.Equal(soldier.Home, world.GetApeHomeVillage(soldier.Id));
            Assert.True(world.TryGetApeWarSide(soldier.Id, out var attacking));
            Assert.Equal(soldier.Home == first, attacking);
        }
        Assert.True(world.TryStopApeWar(first));
        CompleteAdjacentMerges(world);
        Assert.Equal(1, world.ApeVillageCount);
        Assert.Empty(world.GetActiveApeWars());
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    [InlineData(false, true)]
    [InlineData(true, true)]
    public void KingdomDeclaresWarOnCulturelessVillageWithTouchingBorders(bool kingdomIsOlder, bool staleCheck = false)
    {
        var world = CreateWorld();
        GridPosition older = new(15, 15), newer = new(30, 15);
        Assert.True(world.TrySpawnTestApeVillage(older));
        Assert.True(world.TrySpawnTestApeVillage(newer));
        WarTestSetup.Fund(world);
        world.MergeAdjacentApeVillages(); // Cache the initial, separate settlements.
        var kingdom = kingdomIsOlder ? older : newer;
        var village = kingdomIsOlder ? newer : older;
        Assert.True(world.TryAssignApeCulture(kingdom, ApeCulture.Monarchy, ignorePopulationRequirement: true));
        AddResident(world, kingdom, CritterSpecies.Ape);
        // Establish direct contact without relying on random expansion direction.
        for (var x = 16; x < 30; x++)
        {
            GridPosition site = new(x, 15);
            if (world.GetApeStructure(site) is not null) continue;
            world.RemoveCritterAt(site);
            Assert.True(world.TryPlaceApeBuilding(site, ApeStructureKind.ResidentialDistrict));
        }
        Assert.False(world.IsApeVillageAtWar(kingdom));
        Assert.False(world.IsApeVillageAtWar(village));
        if (staleCheck)
        {
            const System.Reflection.BindingFlags flags = System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic;
            typeof(SimulationWorld).GetField("_apeVillageMergeCheckNeeded", flags)!.SetValue(world, false);
            WarTestSetup.Fund(world);
            world.MergeAdjacentApeVillages();
            Assert.Equal(2, world.ApeVillageCount);
            typeof(SimulationWorld).GetProperty(nameof(world.Tick))!.SetValue(world, 5L * SimulationWorld.TicksPerSecond);
        }
        WarTestSetup.Fund(world);
        world.MergeAdjacentApeVillages();
        Assert.Equal(2, world.ApeVillageCount);
        var war = Assert.Single(world.GetActiveApeWars());
        Assert.Equal(kingdom, war.AttackerPosition);
        Assert.Equal(village, war.DefenderPosition);
        Assert.Equal(ApeCulture.Monarchy, world.GetApeVillageCulture(kingdom));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void TerritoryBordersTriggerWarBeforeBuildingsTouchEvenWithMergingDisabled(bool merging)
    {
        var world = CreateWorld();
        world.ApeVillageMergingEnabled = merging;
        var first = new GridPosition(15, 15);
        var second = new GridPosition(30, 15);
        Assert.True(world.TrySpawnTestApeVillage(first));
        Assert.True(world.TrySpawnTestApeVillage(second));
        Assert.True(world.TryAssignApeCulture(first, ApeCulture.Monarchy, true));
        AddResident(world, first, CritterSpecies.Ape);
        PlaceHousingLine(world, 16, 22);
        PlaceHousingLine(world, 29, 25);
        Assert.Null(world.GetApeStructure(new(23, 15)));
        Assert.Null(world.GetApeStructure(new(24, 15)));
        Assert.Equal(first, world.GetSettlementTerritoryOwner(new(23, 15)));
        Assert.Equal(second, world.GetSettlementTerritoryOwner(new(24, 15)));

        WarTestSetup.Fund(world);
        world.MergeAdjacentApeVillages();

        var war = Assert.Single(world.GetActiveApeWars());
        Assert.Equal(first, war.AttackerPosition);
        Assert.Equal(second, war.DefenderPosition);
        Assert.Equal("Conquest", war.WarType);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void VassalMergesPeacefullyIntoOverlordAndKeepsOverlordsIdentity(bool lordIsOlder)
    {
        var world = CreateWorld();
        var first = new GridPosition(15, 15);
        var second = new GridPosition(30, 15);
        Assert.True(world.TrySpawnTestApeVillage(first));
        Assert.True(world.TrySpawnTestApeVillage(second));
        var lord = lordIsOlder ? first : second;
        var vassal = lordIsOlder ? second : first;
        Assert.True(world.TryAssignApeCulture(lord, ApeCulture.Monarchy, true));
        Assert.True(world.TryEstablishVassalage(Tile(world, lord), Tile(world, vassal)));
        var identity = world.GetApeVillageId(lord);
        var residents = world.GetApeVillageResidentCount(lord) + world.GetApeVillageResidentCount(vassal);
        PlaceHousingLine(world, 16, 29);

        WarTestSetup.Fund(world);
        world.MergeAdjacentApeVillages();

        Assert.Equal(1, world.ApeVillageCount);
        Assert.Equal(identity, world.GetApeVillageId(lord));
        Assert.Equal(lord, world.GetApeStructureVillage(vassal));
        Assert.Equal(residents, world.GetApeVillageResidentCount(lord));
        Assert.Equal(ApeCulture.Monarchy, world.GetApeVillageCulture(lord));
        Assert.Empty(world.GetApeVassals(lord));
        Assert.Null(world.GetApeOverlord(lord));
        Assert.Empty(world.GetActiveApeWars());
    }

    private static void PlaceHousingLine(SimulationWorld world, int first, int last)
    {
        foreach (var x in Enumerable.Range(Math.Min(first, last), Math.Abs(last - first) + 1)
            .OrderBy(x => first <= last ? x : -x))
        {
            var tile = new GridPosition(x, 15);
            world.RemoveCritterAt(tile);
            if (world.GetApeStructure(tile) is null)
                Assert.True(world.TryPlaceApeBuilding(tile, ApeStructureKind.ResidentialDistrict));
        }
    }

    [Fact]
    public void TouchingVillagesCombineResidentsDogsResearchAndUniqueBuildings()
    {
        var world = CreateWorld();
        // Found the right-hand village first to verify identity is not chosen by tile order.
        var older = new GridPosition(30, 15);
        var newer = new GridPosition(15, 15);
        Assert.True(world.TrySpawnTestApeVillage(older));
        Assert.True(world.TrySpawnTestApeVillage(newer));
        var identity = world.GetApeVillageId(older);
        foreach (var village in new[] { older, newer })
        {
            while (world.GetApeVillagePopulationCapacity(village) < 205)
                Assert.True(world.TryBuildApeStructure(Tile(world, village), ApeStructureKind.ResidentialDistrict));
            AddResident(world, village, CritterSpecies.ApeChieftain);
            AddResident(world, village, CritterSpecies.ApeScholar);
            AddResident(world, village, CritterSpecies.ApeScholar);
            while (world.GetApeVillageResidentCount(village) < 200)
                AddResident(world, village, CritterSpecies.Ape);
            Assert.True(world.TryBuildApeStructure(Tile(world, village), ApeStructureKind.Library));
            var killer = Enumerable.Range(0, world.CritterCount).First(index =>
                world.GetApeHomeVillage(world.GetCritter(index).Id) == village);
            for (var attempt = 0; attempt < 1000 && world.GetApeVillageDogCount(village) == 0; attempt++)
                world.TryRecruitDogFromWolfKill(killer);
            Assert.Equal(1, world.GetApeVillageDogCount(village));
            world.StoreApeVillageFood(village, 1);
        }
        LegacyApeResearch.Seed(world, Tile(world, newer));
        GrowUntilTouching(world, older, newer);
        var residents = world.CritterCount;
        var buildings = Positions(world).Where(position => world.GetApeStructure(position) is not null).ToArray();
        var housing = world.GetApeVillagePopulationCapacity(older) + world.GetApeVillagePopulationCapacity(newer);
        var food = world.GetApeVillageFood(older) + world.GetApeVillageFood(newer);
        var wood = world.GetApeVillageWood(older) + world.GetApeVillageWood(newer);

        WarTestSetup.Fund(world);
        world.MergeAdjacentApeVillages();

        Assert.Equal(1, world.ApeVillageCount);
        Assert.Equal(identity, world.GetApeVillageId(newer));
        Assert.Equal(ApeStructureKind.ResidentialDistrict, world.GetApeStructure(newer));
        Assert.Equal(residents, world.CritterCount);
        Assert.All(Enumerable.Range(0, world.CritterCount), index =>
            Assert.Equal(older, world.GetApeHomeVillage(world.GetCritter(index).Id)));
        Assert.All(buildings, position => Assert.Equal(older, world.GetApeStructureVillage(position)));
        Assert.Single(buildings, position => world.GetApeStructure(position) is ApeStructureKind.Library);
        Assert.Equal(1, world.GetApeVillageChieftainCount(older));
        Assert.Equal(1, world.GetApeVillageWarriorCount(older));
        Assert.Equal(2, world.GetApeVillageScholarCount(older));
        Assert.Equal(2, world.GetApeVillageDogCount(older));
        Assert.True(world.HasApeTechnology(Tile(world, older), ApeTechnology.Aquaculture));
        Assert.Empty(world.GetApeVillageTechnologies(newer));
        Assert.Equal(housing + 1, world.GetApeVillagePopulationCapacity(older));
        Assert.Equal(Math.Min(food, world.GetApeVillageFoodCapacity(older)), world.GetApeVillageFood(older));
        Assert.Equal(Math.Min(wood, world.GetApeVillageWoodCapacity(older)), world.GetApeVillageWood(older));
        Assert.False(world.TryBuildApeStructure(Tile(world, older), ApeStructureKind.Library));
        WarTestSetup.Fund(world);
        world.MergeAdjacentApeVillages();
        Assert.Equal(1, world.ApeVillageCount);
    }

    [Fact]
    public void SeparateVillagesStaySeparateAndSwitchCanDisableThenEnableMerging()
    {
        var world = CreateWorld();
        var first = new GridPosition(15, 15);
        var second = new GridPosition(30, 15);
        Assert.True(world.TrySpawnTestApeVillage(first));
        Assert.True(world.TrySpawnTestApeVillage(second));
        WarTestSetup.Fund(world);
        world.MergeAdjacentApeVillages();
        Assert.Equal(2, world.ApeVillageCount);
        world.ApeVillageMergingEnabled = false;
        GrowUntilTouching(world, first, second);
        WarTestSetup.Fund(world);
        world.MergeAdjacentApeVillages();
        Assert.Equal(2, world.ApeVillageCount);
        world.ApeVillageMergingEnabled = true;
        world.AdvanceOneTick();
        CompleteAdjacentMerges(world);
        Assert.Equal(1, world.ApeVillageCount);
    }

    [Fact]
    public void BarbarianCampDoesNotMergeWithTouchingApeBuildings()
    {
        var world = CreateWorld();
        var village = new GridPosition(15, 15);
        var camp = new GridPosition(30, 15);
        Assert.True(world.TrySpawnTestApeVillage(village));
        Assert.True(world.TrySpawnBarbarianApeVillage(camp));
        // Camp guards initially occupy all neighboring tiles; leave room for a building to touch it.
        var guard = Enumerable.Range(0, world.CritterCount).Select(world.GetCritter).First(critter =>
            critter.Position != camp && Math.Abs(critter.Position.X - camp.X) <= 1 &&
            Math.Abs(critter.Position.Y - camp.Y) <= 1);
        Assert.True(world.RemoveCritterAt(guard.Position));
        AddResident(world, camp, CritterSpecies.ApeWarrior);
        GrowUntilTouching(world, village, camp);
        WarTestSetup.Fund(world);
        world.MergeAdjacentApeVillages();
        Assert.Equal(2, world.ApeVillageCount);
        Assert.True(world.IsBarbarianVillage(camp));
        Assert.Equal(10, world.GetApeVillageResidentCount(camp));
        Assert.Equal(2, world.GetApeVillageResidentCount(village));
    }

    [Fact]
    public void TouchingChainMergesAfterAnyWarsAcrossWorldSeam()
    {
        var world = CreateWorld();
        var first = new GridPosition(4, 15);
        var second = new GridPosition(69, 15);
        var third = new GridPosition(54, 15);
        Assert.True(world.TrySpawnTestApeVillage(first));
        Assert.True(world.TrySpawnTestApeVillage(second));
        Assert.True(world.TrySpawnTestApeVillage(third));
        GrowUntilTouching(world, first, second);
        GrowUntilTouching(world, second, third);
        CompleteAdjacentMerges(world);
        Assert.Equal(1, world.ApeVillageCount);
        Assert.Equal(first, world.GetApeStructureVillage(second));
        Assert.Equal(first, world.GetApeStructureVillage(third));
        Assert.Equal(6, world.GetApeVillageResidentCount(first));
    }

    [Fact]
    public void VillagesTouchingAcrossPlanetoidFacesMerge()
    {
        const int faceSize = 24;
        var world = new SimulationWorld(3 * faceSize, 2 * faceSize, Terrain.Plains, seed: 17)
        {
            Body = WorldBody.Planetoid,
        };
        foreach (var position in Positions(world))
            world.SetBiome(position, Biome.Grassland);

        var first = new GridPosition(faceSize / 2, 0);
        var second = PlanetoidLayout.Offset(first, 0, -1, faceSize);
        Assert.True(Math.Abs(first.X - second.X) + Math.Abs(first.Y - second.Y) > 12);
        // Force an adjacent pair for the merge check, bypassing natural spacing.
        world.Body = WorldBody.Terrarium;
        Assert.True(world.TrySpawnTestApeVillage(first));
        Assert.True(world.TrySpawnTestApeVillage(second));
        world.Body = WorldBody.Planetoid;

        CompleteAdjacentMerges(world);

        Assert.Equal(1, world.ApeVillageCount);
        Assert.Equal(first, world.GetApeStructureVillage(second));
        Assert.Equal(ApeStructureKind.ResidentialDistrict, world.GetApeStructure(second));
        Assert.Equal(4, world.GetApeVillageResidentCount(first));
    }

    [Fact]
    public void VillageCentersCannotBePlacedInShallows()
    {
        var world = CreateWorld();
        var first = new GridPosition(30, 15);
        var second = new GridPosition(15, 15);
        world.SetTerrain(second, Terrain.Shallows);
        Assert.True(world.TrySpawnTestApeVillage(first));
        Assert.False(world.TrySpawnTestApeVillage(second));
        Assert.False(world.TrySpawnBarbarianApeVillage(second));
        Assert.Equal(1, world.ApeVillageCount);
        Assert.Null(world.GetApeStructure(second));
        Assert.Null(world.GetApeStructureVillage(second));
        Assert.Equal(2, world.GetApeVillageResidentCount(first));
    }

    private static void CompleteAdjacentMerges(SimulationWorld world)
    {
        for (var attempt = 0; attempt < 10 && world.ApeVillageCount > 1; attempt++)
        {
            WarTestSetup.Fund(world);
            world.MergeAdjacentApeVillages();
            foreach (var war in world.GetActiveApeWars())
                Assert.True(world.TryStopApeWar(war.AttackerPosition!.Value));
        }
    }

    private static SimulationWorld CreateWorld(ulong seed = 17)
    {
        var world = new SimulationWorld(80, 40, Terrain.Plains, seed: seed);
        world.SeasonsEnabled = false;
        NaturalEvents.SetEnabled(world, false);
        foreach (var position in Positions(world))
            world.SetBiome(position, Biome.Grassland);
        return world;
    }

    private static int Tile(SimulationWorld world, GridPosition position) => position.Y * world.Width + position.X;

    private static IEnumerable<GridPosition> Positions(SimulationWorld world) =>
        Enumerable.Range(0, world.Width * world.Height).Select(tile => new GridPosition(tile % world.Width, tile / world.Width));

    private static void AddResident(SimulationWorld world, GridPosition village, CritterSpecies species)
    {
        var position = Positions(world).First(position => !world.IsOccupied(position) && world.GetApeStructure(position) is null);
        var id = world.AddCritter(species, position);
        Assert.True(world.TryAssignApeToVillage(id, village));
    }

    private static void GrowUntilTouching(SimulationWorld world, GridPosition first, GridPosition second)
    {
        for (var attempt = 0; attempt < 1500; attempt++)
        {
            var firstBuildings = Positions(world).Where(position => world.GetApeStructureVillage(position) == first).ToArray();
            var secondBuildings = Positions(world).Where(position => world.GetApeStructureVillage(position) == second).ToHashSet();
            if (firstBuildings.Any(position => Enumerable.Range(-1, 3).Any(dx =>
                    Enumerable.Range(-1, 3).Any(dy => (dx != 0 || dy != 0) && secondBuildings.Contains(
                        new GridPosition((position.X + dx + world.Width) % world.Width, position.Y + dy))))))
                return;
            Assert.True(world.TryBuildApeStructure(Tile(world, first), ApeStructureKind.ResidentialDistrict));
        }
        Assert.Fail("Village buildings never touched.");
    }
}
