using System.Reflection;
using Newt.Simulation;

namespace Newt.Simulation.Tests;

public sealed class VassalIncomeTests
{
    private const BindingFlags Private = BindingFlags.Instance | BindingFlags.NonPublic;
    private static readonly GridPosition Lord = new(5, 5), Vassal = new(25, 5);
    private static int Tile(SimulationWorld world, GridPosition village) => village.Y * world.Width + village.X;
    private static Dictionary<int, int> Store(SimulationWorld world, string name) =>
        (Dictionary<int, int>)typeof(SimulationWorld).GetField(name, Private)!.GetValue(world)!;
    private static void Build(SimulationWorld world, GridPosition village, GridPosition site, ApeStructureKind kind) =>
        typeof(SimulationWorld).GetMethod("BuildApeStructureAt", Private)!.Invoke(world, [Tile(world, village), Tile(world, site), kind]);
    private static SimulationWorld Create()
    {
        var world = new SimulationWorld(40, 20, Terrain.Plains, seed: 17) { SeasonsEnabled = false, ApeVillageMergingEnabled = false };
        NaturalEvents.SetEnabled(world, false);
        for (var y = 0; y < world.Height; y++)
        for (var x = 0; x < world.Width; x++) world.SetBiome(new(x, y), Biome.Grassland);
        Assert.True(world.TrySpawnTestApeVillage(Lord));
        Assert.True(world.TrySpawnTestApeVillage(Vassal));
        foreach (var village in new[] { Lord, Vassal })
        {
            Build(world, village, new(village.X, 6), ApeStructureKind.Farm);
            Build(world, village, new(village.X, 7), ApeStructureKind.Farm);
            Build(world, village, new(village.X, 8), ApeStructureKind.LumberCamp);
            Store(world, "_apeVillageFood")[Tile(world, village)] = 0;
            Store(world, "_apeVillageWood")[Tile(world, village)] = 0;
            Store(world, "_apeVillageWealth")[Tile(world, village)] = 0;
        }
        Store(world, "_apeOverlords")[Tile(world, Vassal)] = Tile(world, Lord);
        return world;
    }
    private static string StoreName(string resource) => resource switch
    {
        "Food" => "_apeVillageFood", "Wood" => "_apeVillageWood", _ => "_apeVillageWealth",
    };
    private static int Capacity(SimulationWorld world, string resource) => resource switch
    {
        "Food" => world.GetApeVillageFoodCapacity(Lord),
        "Wood" => world.GetApeVillageWoodCapacity(Lord),
        _ => world.GetApeVillageWealthCapacity(Lord),
    };
    private static void Produce(SimulationWorld world, string resource, int amount)
    {
        var type = typeof(SimulationWorld).GetNestedType("VillageIncomeResource", BindingFlags.NonPublic)!;
        typeof(SimulationWorld).GetMethod("DepositVillageIncome", Private)!.Invoke(world,
            [Tile(world, Vassal), amount, Enum.Parse(type, resource)]);
    }

    [Theory]
    [InlineData("Food", 0)] [InlineData("Wood", 0)] [InlineData("Wealth", 0)]
    [InlineData("Food", 1)] [InlineData("Wood", 1)] [InlineData("Wealth", 1)]
    [InlineData("Food", 4)] [InlineData("Wood", 4)] [InlineData("Wealth", 4)]
    public void OverlordReceivesOneThirdOnlyWhereItHasCapacity(string resource, int room)
    {
        var world = Create();
        var stores = Store(world, StoreName(resource));
        var initial = Capacity(world, resource) - room;
        stores[Tile(world, Lord)] = initial;
        Produce(world, resource, 8);
        var taken = Math.Min(2, room);
        Assert.Equal(initial + taken, stores[Tile(world, Lord)]);
        Assert.Equal(8 - taken, stores[Tile(world, Vassal)]);
    }

    [Theory]
    [InlineData("Food")] [InlineData("Wood")] [InlineData("Wealth")]
    public void SingleUnitIncomeSplitsEvenlyOverTimeWithoutTaxingOldStocks(string resource)
    {
        var world = Create();
        var stores = Store(world, StoreName(resource));
        stores[Tile(world, Vassal)] = 10;
        for (var i = 0; i < 6; i++) Produce(world, resource, 1);
        Assert.Equal(2, stores[Tile(world, Lord)]);
        Assert.Equal(14, stores[Tile(world, Vassal)]);
    }

    [Fact]
    public void FullFoodStoreDoesNotBlockWoodTributeAndDoesNotAccumulateDebt()
    {
        var world = Create();
        var food = Store(world, "_apeVillageFood");
        food[Tile(world, Lord)] = world.GetApeVillageFoodCapacity(Lord);
        Produce(world, "Food", 1);
        Produce(world, "Wood", 3);
        Assert.Equal(1, food[Tile(world, Vassal)]);
        Assert.Equal(1, world.GetApeVillageWood(Lord));
        food[Tile(world, Lord)] = 0;
        Produce(world, "Food", 1);
        Assert.Equal(0, food[Tile(world, Lord)]);
        Assert.Equal(2, food[Tile(world, Vassal)]);
    }

    [Theory]
    [InlineData("Food")] [InlineData("Wood")] [InlineData("Wealth")]
    public void FullProducerStillSendsNewIncomeShareWithoutRemovingStoredResources(string resource)
    {
        var world = Create();
        var stores = Store(world, StoreName(resource));
        var capacity = Capacity(world, resource);
        stores[Tile(world, Vassal)] = capacity;
        Produce(world, resource, 8);
        Assert.Equal(2, stores[Tile(world, Lord)]);
        Assert.Equal(capacity, stores[Tile(world, Vassal)]);
    }

    [Fact]
    public void MinuteIncomeCreditsOverlordOwnIncomeBeforeTributeThenPaysUpkeep()
    {
        var world = Create();
        Build(world, Lord, new(6, 5), ApeStructureKind.Market);
        Build(world, Vassal, new(26, 5), ApeStructureKind.Market);
        Build(world, Vassal, new(26, 6), ApeStructureKind.ResidentialDistrict);
        Build(world, Vassal, new(26, 7), ApeStructureKind.ResidentialDistrict);
        Store(world, "_apeVillageWealth")[Tile(world, Lord)] = 98;
        world.AdvanceApeWealth();
        Assert.Equal(100, world.GetApeVillageWealth(Lord));
        Assert.Equal(4, world.GetApeVillageWealth(Vassal));
    }

    [Fact]
    public void FarmAndCampHarvestsActuallyPayTribute()
    {
        var world = Create();
        var apes = Enumerable.Range(0, world.CritterCount).Select(world.GetCritter)
            .Where(ape => world.GetApeHomeVillage(ape.Id) == Vassal).ToArray();
        var farm = Tile(world, new(Vassal.X, 6));
        var camp = Tile(world, new(Vassal.X, 8));
        typeof(SimulationWorld).GetMethod("AssignApeFarmer", Private)!.Invoke(world, [apes[0].Id.Value, farm]);
        typeof(SimulationWorld).GetMethod("AssignApeLumberjack", Private)!.Invoke(world, [apes[1].Id.Value, camp]);
        for (var harvest = 1; harvest <= 3; harvest++)
        {
            typeof(SimulationWorld).GetProperty(nameof(world.Tick))!.SetValue(world, (long)harvest * 15 * SimulationWorld.TicksPerSecond);
            typeof(SimulationWorld).GetMethod("AdvanceApeFoodDistrict", Private)!.Invoke(world, [Tile(world, Vassal), farm, ApeStructureKind.Farm]);
        }
        Assert.Equal(1, world.GetApeVillageFood(Lord));
        Assert.Equal(2, world.GetApeVillageFood(Vassal));
        typeof(SimulationWorld).GetProperty(nameof(world.Tick))!.SetValue(world, 240L * SimulationWorld.TicksPerSecond);
        typeof(SimulationWorld).GetMethod("AdvanceApeLumberCamp", Private)!.Invoke(world, [Tile(world, Vassal), camp]);
        Assert.Equal(1, world.GetApeVillageWood(Lord));
        Assert.Equal(3, world.GetApeVillageWood(Vassal));
    }
}
