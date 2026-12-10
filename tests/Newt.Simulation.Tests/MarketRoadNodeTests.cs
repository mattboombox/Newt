using System.Reflection;
using Newt.Simulation;

namespace Newt.Simulation.Tests;

public sealed class MarketRoadNodeTests
{
    [Theory]
    [InlineData(0.05f, false)]
    [InlineData(0.08f, false)]
    [InlineData(0.10f, true)]
    [InlineData(0.50f, true)]
    public void HarborRaisesShallowsOnlyWhenSubmergedByMoreThanAThirdOfSprite(float depth, bool raised)
    {
        var world = World();
        var harbor = new GridPosition(22, 20);
        world.SetTerrain(harbor, Terrain.Shallows);
        world.SetElevation(harbor, world.SeaLevel - depth);
        typeof(SimulationWorld).GetMethod("SetApeStructure", Private)!.Invoke(world,
            [harbor.Y * world.Width + harbor.X, ApeStructureKind.NavalDistrict]);
        Assert.Equal(world.SeaLevel - (raised ? 0.025f : depth), world.GetElevation(harbor), 5);
        Assert.Equal(Terrain.Shallows, world.GetTerrain(harbor));
    }

    private const BindingFlags Private = BindingFlags.Instance | BindingFlags.NonPublic;
    private static SimulationWorld World()
    {
        var world = new SimulationWorld(80, 50, Terrain.Plains, seed: 17)
            { SeasonsEnabled = false, ApeVillageMergingEnabled = false };
        NaturalEvents.SetEnabled(world, false);
        for (var y = 0; y < world.Height; y++)
        for (var x = 0; x < world.Width; x++) world.SetBiome(new(x, y), Biome.Grassland);
        return world;
    }

    private static Dictionary<int, HashSet<int>> Roads(SimulationWorld world) =>
        (Dictionary<int, HashSet<int>>)typeof(SimulationWorld).GetField("_roadLinks", Private)!.GetValue(world)!;

    private static HashSet<(int, int)> Edges(SimulationWorld world) => Roads(world)
        .SelectMany(pair => pair.Value.Where(next => next > pair.Key).Select(next => (pair.Key, next))).ToHashSet();

    private static void Place(SimulationWorld world, GridPosition tile, ApeStructureKind kind)
    {
        world.RemoveCritterAt(tile);
        world.RemoveApeStructureAt(tile);
        Assert.True(world.TryPlaceApeBuilding(tile, kind));
    }

    [Fact]
    public void FailedRoadAttemptRetriesWithoutAnotherPopulationMilestone()
    {
        var world = World();
        GridPosition first = new(20, 20), second = new(45, 20);
        TransportTestSetup.SpawnMarketVillage(world, new(19, 20), first);
        TransportTestSetup.SpawnMarketVillage(world, new(46, 20), second);
        foreach (var village in new[] { first, second })
            while (world.GetApeVillageResidentCount(village) < 50)
            {
                var free = Positions(world).First(tile => tile.Y >= 40 && tile.X is not (0 or 32) && !world.IsOccupied(tile));
                Assert.True(world.TryAssignApeToVillage(world.AddCritter(CritterSpecies.Ape, free), village));
            }
        for (var y = 0; y < world.Height; y++)
        {
            world.SetTerrain(new(0, y), Terrain.MegaWall);
            world.SetTerrain(new(32, y), Terrain.MegaWall);
        }
        var check = typeof(SimulationWorld).GetMethod("CheckVillageRoadPopulation", Private)!;
        var tile = first.Y * world.Width + first.X;
        check.Invoke(world, [tile, 200]);
        Assert.Equal(0, world.VillageRoadCount);
        for (var y = 0; y < world.Height; y++) world.SetTerrain(new(32, y), Terrain.Plains);
        typeof(SimulationWorld).GetProperty(nameof(world.Tick))!.SetValue(world, 31L * SimulationWorld.TicksPerSecond);
        check.Invoke(world, [tile, 200]);
        Assert.True(world.VillageRoadCount > 0);
    }

    [Fact]
    public void FiftiethResidentUnlocksMarketButConstructionRequiresFourWood()
    {
        var world = World();
        GridPosition village = new(20, 20);
        Assert.True(world.TrySpawnTestApeVillage(village));
        ConstructionTestSetup.EnsureLumberjack(world, village);
        void AddResident()
        {
            var position = Enumerable.Range(40 * world.Width, 10 * world.Width)
                .Select(tile => new GridPosition(tile % world.Width, tile / world.Width))
                .First(tile => !world.IsOccupied(tile));
            Assert.True(world.TryAssignApeToVillage(world.AddCritter(CritterSpecies.Ape, position), village));
        }
        while (world.GetApeVillageResidentCount(village) < 49) AddResident();
        var index = village.Y * world.Width + village.X;
        foreach (var field in new[] { "_apeVillageFood", "_apeVillageWood" })
            ((Dictionary<int, int>)typeof(SimulationWorld).GetField(field, Private)!.GetValue(world)!)[index] = 0;
        world.AdvanceApeTraders();
        Assert.DoesNotContain(Positions(world), tile => world.GetApeStructure(tile) is ApeStructureKind.Market);
        AddResident();
        world.AdvanceApeTraders();
        Assert.Null(world.GetApeVillageConstruction(village));
        Assert.True(world.CanBuildApeMarket(village));
        ((Dictionary<int, int>)typeof(SimulationWorld).GetField("_apeVillageWood", Private)!.GetValue(world)!)[index] = 4;
        Assert.True(world.TryPurchaseApeStructure(index, ApeStructureKind.Market));
        Assert.Equal(ApeStructureKind.Market, world.GetApeVillageConstruction(village)!.Value.Structure);
        ConstructionTestSetup.Finish(world, village);
        var market = Assert.Single(Positions(world), tile => world.GetApeStructure(tile) is ApeStructureKind.Market);
        Assert.Equal(village, world.GetApeStructureVillage(market));
        Assert.Equal(0, world.GetApeVillageFood(village));
        Assert.Equal(0, world.GetApeVillageWood(village));
        Assert.Equal(RiverConnection.None, world.GetRoadConnections(village));
        Assert.Equal(0, world.VillageRoadCount);
    }

    [Fact]
    public void HarborPathStaysStableDuringExpansionAndReplacesObsoleteSegmentsWhenBlocked()
    {
        var world = World();
        GridPosition village = new(20, 20), market = new(18, 20), harbor = new(22, 20), shore = new(21, 20);
        Assert.True(world.TrySpawnTestApeVillage(village));
        Place(world, new(19, 20), ApeStructureKind.ResidentialDistrict);
        Place(world, market, ApeStructureKind.Market);
        Place(world, shore, ApeStructureKind.ResidentialDistrict);
        world.SetTerrain(harbor, Terrain.Shallows);
        Place(world, harbor, ApeStructureKind.NavalDistrict);
        world.GetInfrastructureConnections();
        var original = Edges(world);
        Assert.NotEmpty(original);
        for (var x = 18; x <= 22; x++)
        {
            Place(world, new(x, 19), ApeStructureKind.ResidentialDistrict);
            world.GetInfrastructureConnections();
            Assert.True(original.SetEquals(Edges(world)));
        }
        world.SetTerrain(shore, Terrain.Mountain);
        world.GetInfrastructureConnections();
        Assert.Equal(RiverConnection.None, world.GetRoadConnections(shore));
        Assert.Equal(RiverConnection.None, world.GetRoadConnections(village));
        Assert.NotEqual(RiverConnection.None, world.GetRoadConnections(market));
        Assert.NotEqual(RiverConnection.None, world.GetRoadConnections(harbor));
        Assert.Equal(Roads(world).Count - 1, Edges(world).Count);
        var replacement = Edges(world);
        world.GetInfrastructureConnections();
        Assert.True(replacement.SetEquals(Edges(world)));
    }

    [Fact]
    public void LegacyCenterRoadLoopsAreReplacedWithMarketNetwork()
    {
        var world = World();
        GridPosition first = new(10, 10), second = new(30, 10), firstMarket = new(9, 10), secondMarket = new(31, 10);
        Assert.True(world.TrySpawnTestApeVillage(first));
        Assert.True(world.TrySpawnTestApeVillage(second));
        TransportTestSetup.PlaceMarket(world, first, firstMarket);
        TransportTestSetup.PlaceMarket(world, second, secondMarket);
        var add = typeof(SimulationWorld).GetMethod("AddRoadPath", Private)!;
        add.Invoke(world, [Enumerable.Range(10, 21).Select(x => 10 * world.Width + x).ToList(), false]);
        add.Invoke(world, [new List<int> { 10 * world.Width + 10, 11 * world.Width + 10,
            11 * world.Width + 11, 10 * world.Width + 11 }, false]);
        var villages = (HashSet<int>)typeof(SimulationWorld).GetField("_roadVillages", Private)!.GetValue(world)!;
        villages.UnionWith([10 * world.Width + 10, 10 * world.Width + 30]);
        world.GetInfrastructureConnections();
        Assert.Equal(1, world.VillageRoadCount);
        Assert.Equal(RiverConnection.None, world.GetRoadConnections(new(10, 11)));
        Assert.Equal(RiverConnection.None, world.GetRoadConnections(new(11, 11)));
        Assert.NotEqual(RiverConnection.None, world.GetRoadConnections(firstMarket));
        Assert.NotEqual(RiverConnection.None, world.GetRoadConnections(secondMarket));
        Assert.Equal(Roads(world).Count - 1, Edges(world).Count);
        var normalized = Edges(world);
        world.GetInfrastructureConnections();
        Assert.True(normalized.SetEquals(Edges(world)));
    }

    [Fact]
    public void RemovingHarborKeepsRoadEdgesSharedWithInterVillageNetwork()
    {
        var world = World();
        GridPosition first = new(20, 20), second = new(45, 20), harbor = new(22, 20);
        Assert.True(world.TrySpawnTestApeVillage(first));
        Assert.True(world.TrySpawnTestApeVillage(second));
        Place(world, new(19, 20), ApeStructureKind.ResidentialDistrict);
        Place(world, new(18, 20), ApeStructureKind.Market);
        Place(world, new(21, 20), ApeStructureKind.ResidentialDistrict);
        world.SetTerrain(harbor, Terrain.Shallows);
        Place(world, harbor, ApeStructureKind.NavalDistrict);
        TransportTestSetup.PlaceMarket(world, second, new(46, 20));
        world.GetInfrastructureConnections();
        var local = Edges(world);
        Assert.True(world.TryConnectVillageRoad(first, second, out _));
        var interVillage = ((HashSet<(int First, int Second)>)typeof(SimulationWorld)
            .GetField("_interVillageRoadEdges", Private)!.GetValue(world)!).ToHashSet();
        Assert.NotEmpty(local.Intersect(interVillage));
        Assert.True(world.RemoveApeStructureAt(harbor));
        world.GetInfrastructureConnections();
        Assert.Equal(1, world.VillageRoadCount);
        Assert.True(interVillage.IsSubsetOf(Edges(world)));
    }

    private static IEnumerable<GridPosition> Positions(SimulationWorld world) =>
        Enumerable.Range(0, world.Width * world.Height).Select(tile => new GridPosition(tile % world.Width, tile / world.Width));
}
